using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Text.Json;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Tiny11Builder.Core;

public interface IOfflineRegistry
{
    void Apply(string mountDirectory, BuildRecipe recipe, Action<string> log);
    void ApplySetupBypass(string mountDirectory, Action<string> log);
}

[SupportedOSPlatform("windows")]
public sealed class OfflineRegistry : IOfflineRegistry
{
    public void Apply(string mountDirectory, BuildRecipe recipe, Action<string> log)
    {
        ImageOperations.RequireOwnedMount(mountDirectory);
        using var privileges = new ImageOperations.PrivilegeScope("SeBackupPrivilege", "SeRestorePrivilege");
        using var softwareHive = Load(Path.Combine(mountDirectory, @"Windows\System32\config\SOFTWARE"));
        using var userHive = Load(Path.Combine(mountDirectory, @"Users\Default\NTUSER.DAT"));
        using var systemHive = Load(Path.Combine(mountDirectory, @"Windows\System32\config\SYSTEM"));
        var software = softwareHive.Root;
        var user = userHive.Root;
        var system = systemHive.Root;
        int current;
        using (var select = system.OpenSubKey("Select"))
            current = select?.GetValue("Current") is int c && c is > 0 and < 1000 ? c : 1;
        var controlSet = $"ControlSet{current:D3}";
        // Catalog order decides conflicts, so a later group always overrides an earlier one deterministically.
        var selected = CleanupCatalog.Options.Where(option => recipe.SelectedOptions.Contains(option.Id))
            .Select(option => option.Id).ToArray();
        var values = selected.SelectMany(PolicyCatalog.ForOption).ToArray();
        foreach (var value in values.Where(value => value.Hive != PolicyHive.DefaultUser))
            Set(value.Hive == PolicyHive.Software ? software : system,
                value.Key.Replace("{ControlSet}", controlSet, StringComparison.Ordinal), value.Name, value.Value, log);
        var hiddenPages = selected.SelectMany(PolicyCatalog.HiddenSettingsPages).Distinct(StringComparer.Ordinal).ToArray();
        if (hiddenPages.Length > 0)
            Set(software, @"Microsoft\Windows\CurrentVersion\Policies\Explorer", "SettingsPageVisibility",
                "hide:" + string.Join(';', hiddenPages), log);
        ApplyToEveryUser(mountDirectory, user, values.Where(value => value.Hive == PolicyHive.DefaultUser).ToArray(), log);
        if (recipe.Flavor == BuildFlavor.Core)
        {
            foreach (var control in system.GetSubKeyNames().Where(key =>
                         System.Text.RegularExpressions.Regex.IsMatch(key, @"^ControlSet\d{3}$")))
            {
                using var services = OpenWriteKey(system, control + @"\Services");
                var names = services.GetSubKeyNames().ToHashSet(StringComparer.OrdinalIgnoreCase);
                // Defender services are left alone here: the Defender and Windows Security group owns them.
                foreach (var name in new[] { "wuauserv", "UsoSvc", "WaaSMedicSvc" })
                {
                    if (!names.Contains(name)) { log($"Not present in {control}: service {name}"); continue; }
                    Set(system, $@"{control}\Services\{name}", "Start", 4, log);
                    log($"Core: disabled service {control}\\{name}");
                }
            }
            Set(software, @"Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", 1, log);
            Set(software, @"Policies\Microsoft\Windows\WindowsUpdate", "DisableWindowsUpdateAccess", 1, log);
        }
    }

    // Settings meant for every user go to the default profile and to any profile the image already carries.
    private static void ApplyToEveryUser(string mount, RegistryKey defaultUser, IReadOnlyList<PolicyValue> values, Action<string> log)
    {
        if (values.Count == 0) return;
        foreach (var value in values) Set(defaultUser, value.Key, value.Name, value.Value, log);
        var users = Path.Combine(mount, "Users");
        if (!Directory.Exists(users)) return;
        foreach (var directory in Directory.EnumerateDirectories(users).Order(StringComparer.Ordinal))
        {
            var profile = Path.GetFileName(directory);
            if (profile is "Default" or "Public" or "All Users" or "Default User") continue;
            var hivePath = Path.Combine(directory, "NTUSER.DAT");
            if (!File.Exists(hivePath)) continue;
            try
            {
                using var profileHive = Load(hivePath);
                foreach (var value in values) Set(profileHive.Root, value.Key, value.Name, value.Value, log);
                log($"Per-user settings applied to existing profile: {profile}");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or InvalidDataException)
            {
                log($"Existing profile {profile} was skipped: {error.Message}");
            }
        }
    }

    public void ApplySetupBypass(string mountDirectory, Action<string> log)
    {
        ImageOperations.RequireOwnedMount(mountDirectory);
        using var privileges = new ImageOperations.PrivilegeScope("SeBackupPrivilege", "SeRestorePrivilege");
        using var systemHive = Load(Path.Combine(mountDirectory, @"Windows\System32\config\SYSTEM"));
        var system = systemHive.Root;
        foreach (var value in PolicyCatalog.ForOption("hardware-bypass").Where(v => v.Hive == PolicyHive.System))
            Set(system, value.Key, value.Name, value.Value, log);
    }

    private const int AccessDenied = 5;

    private static void Set(RegistryKey root, string path, string name, object value, Action<string> log)
    {
        // A service that this build does not carry cannot be disabled; creating the key would only invent one.
        if (path.Contains(@"\Services\", StringComparison.OrdinalIgnoreCase) && !KeyExists(root, path))
        {
            log($"Service not in this image: {path} (left alone)");
            return;
        }
        try
        {
            WriteValue(root, path, name, value);
        }
        catch (Win32Exception error) when (error.NativeErrorCode == AccessDenied)
        {
            // Real images leave some keys owned by TrustedInstaller with Administrators read-only. Take the DACL for
            // this one write and put it back, so the finished image keeps exactly the access rules it shipped with.
            try
            {
                using var repair = SecurityOverride.Take(root, path, log);
                WriteValue(root, path, name, value);
            }
            catch (Exception retry) when (retry is not OperationCanceledException)
            {
                log($"Warning: skipped {path}\\{name}. The image protects this key and it was left unchanged.");
                return;
            }
        }
        catch (UnauthorizedAccessException error)
        {
            throw new UnauthorizedAccessException($"Cannot write or verify offline registry value {root.Name}\\{path}\\{name}.", error);
        }
        log($"Policy written: {path}\\{name} = {value}");
    }

    private static bool KeyExists(RegistryKey root, string path)
    {
        using var key = root.OpenSubKey(path);
        return key is not null;
    }

    private static void WriteValue(RegistryKey root, string path, string name, object value)
    {
        using var key = OpenWriteKey(root, path);
        var bytes = value is int number ? BitConverter.GetBytes(number) :
            System.Text.Encoding.Unicode.GetBytes((string)value + "\0");
        var type = value is int ? 4 : 1;
        var code = RegSetValueEx(key.Handle, name, 0, type, bytes, bytes.Length);
        if (code != 0) throw new Win32Exception(code, $"Cannot set offline registry value {path}\\{name}.");
        if (!Equals(key.GetValue(name), value)) throw new IOException($"Offline registry verification failed: {path}\\{name}");
    }

    internal static OfflineHive Load(string path, bool writable = true) => new(path, writable);

    internal static RegistryKey OpenWriteKey(RegistryKey root, string path)
    {
        using var privileges = new ImageOperations.PrivilegeScope("SeBackupPrivilege", "SeRestorePrivilege");
        var code = RegCreateKeyEx(root.Handle, path, 0, IntPtr.Zero, 4, 0xF003F, IntPtr.Zero, out var handle, out _);
        if (code != 0) throw new Win32Exception(code, $"Cannot open protected offline registry key: {path}");
        return RegistryKey.FromHandle(handle, RegistryView.Default);
    }

    internal static void DeleteKeyTree(RegistryKey parent, string name)
    {
        using (var child = OpenWriteKey(parent, name))
        {
            var descriptor = new RawSecurityDescriptor("O:BAG:BAD:(A;CI;KA;;;BA)");
            var bytes = new byte[descriptor.BinaryLength];
            descriptor.GetBinaryForm(bytes, 0);
            var code = RegSetKeySecurity(child.Handle, 5, bytes);
            if (code != 0) throw new Win32Exception(code, $"Cannot take control of protected offline key: {name}");
            foreach (var subkey in child.GetSubKeyNames()) DeleteKeyTree(child, subkey);
        }
        parent.DeleteSubKey(name, throwOnMissingSubKey: true);
    }

    /// <summary>Grants one write access to a protected offline key and restores the image's own DACL afterwards.</summary>
    private sealed class SecurityOverride : IDisposable
    {
        private const int Dacl = 4;
        private const int WriteDac = 0x00040000;
        private const int ReadControl = 0x00020000;
        private const int InsufficientBuffer = 122;
        private readonly RegistryKey key;
        private readonly byte[] original;
        private readonly Action<string> log;

        private SecurityOverride(RegistryKey key, byte[] original, Action<string> log)
        {
            this.key = key;
            this.original = original;
            this.log = log;
        }

        public static SecurityOverride Take(RegistryKey root, string path, Action<string> log)
        {
            using var privileges = new ImageOperations.PrivilegeScope("SeRestorePrivilege", "SeTakeOwnershipPrivilege", "SeBackupPrivilege");
            var segments = path.Split('\\');
            for (var length = segments.Length; length > 0; length--)
            {
                var candidate = string.Join('\\', segments[..length]);
                var code = RegOpenKeyEx(root.Handle, candidate, 0, WriteDac | ReadControl, out var handle);
                if (code != 0)
                {
                    handle?.Dispose();
                    continue;
                }
                var key = RegistryKey.FromHandle(handle);
                try
                {
                    var original = ReadDacl(key);
                    var open = new RawSecurityDescriptor("O:BAG:BAD:(A;OICI;KA;;;BA)(A;OICI;KA;;;SY)");
                    var bytes = new byte[open.BinaryLength];
                    open.GetBinaryForm(bytes, 0);
                    var set = RegSetKeySecurity(key.Handle, Dacl, bytes);
                    if (set != 0) throw new Win32Exception(set, $"Cannot take control of {candidate} for one write.");
                    log($"Took the security descriptor of {candidate} for one write; the image's own rules are restored afterwards.");
                    return new SecurityOverride(key, original, log);
                }
                catch
                {
                    key.Dispose();
                    throw;
                }
            }
            throw new Win32Exception(AccessDenied, $"Cannot open {path} with write-DAC access.");
        }

        public void Dispose()
        {
            var code = RegSetKeySecurity(key.Handle, Dacl, original);
            if (code != 0) log($"Warning: the original security descriptor of {key.Name} could not be restored (error {code}).");
            key.Dispose();
        }

        private static byte[] ReadDacl(RegistryKey key)
        {
            var size = 0;
            var probe = RegGetKeySecurity(key.Handle, Dacl, null, ref size);
            if (probe != InsufficientBuffer) throw new Win32Exception(probe, "Cannot read the security descriptor of an offline key.");
            var buffer = new byte[size];
            var code = RegGetKeySecurity(key.Handle, Dacl, buffer, ref size);
            if (code != 0) throw new Win32Exception(code, "Cannot read the security descriptor of an offline key.");
            return buffer;
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegOpenKeyExW")]
    private static extern int RegOpenKeyEx(SafeRegistryHandle key, string subkey, int options, int desired, out SafeRegistryHandle result);
    [DllImport("advapi32.dll")]
    private static extern int RegGetKeySecurity(SafeRegistryHandle key, int info, byte[]? descriptor, ref int size);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegCreateKeyExW")]
    private static extern int RegCreateKeyEx(SafeRegistryHandle root, string subkey, int reserved,
        IntPtr keyClass, int options, int desired, IntPtr security, out SafeRegistryHandle result, out int disposition);
    [DllImport("advapi32.dll")]
    private static extern int RegSetKeySecurity(SafeRegistryHandle key, int info, byte[] descriptor);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegSetValueExW")]
    private static extern int RegSetValueEx(SafeRegistryHandle key, string name, int reserved, int type, byte[] data, int size);
}

[SupportedOSPlatform("windows")]
internal sealed class OfflineHive : IDisposable
{
    private static readonly IntPtr LocalMachine = new(unchecked((int)0x80000002));
    private readonly string name = "Tiny11Builder_Offline_" + Guid.NewGuid().ToString("N");
    private readonly string journal;
    private bool unloaded;
    public RegistryKey Root { get; }

    public OfflineHive(string path, bool writable)
    {
        path = PathSafety.Full(path);
        PathSafety.RejectReparsePoints(Path.GetDirectoryName(path)!);
        if (!File.Exists(path)) throw new FileNotFoundException("The offline registry hive is missing.", path);
        var job = Path.GetDirectoryName(path);
        while (job is not null && !File.Exists(Path.Combine(job, "job.json"))) job = Path.GetDirectoryName(job);
        if (job is null || !Path.GetFileName(job).StartsWith("tiny11-", StringComparison.Ordinal) ||
            !Guid.TryParseExact(Path.GetFileName(job)[7..], "N", out _))
            throw new InvalidDataException("The offline hive must belong to a tiny11 image job.");
        ImageFileAccess.ValidateFile(path);
        journal = Path.Combine(job, name + ".hive.json");
        File.WriteAllText(journal, JsonSerializer.Serialize(new HiveMount(name, path), JsonDefaults.Options));
        using var privileges = new ImageOperations.PrivilegeScope("SeBackupPrivilege", "SeRestorePrivilege");
        var code = RegLoadKey(LocalMachine, name, path);
        if (code != 0)
        {
            File.Delete(journal);
            throw new Win32Exception(code, $"Cannot load offline hive (error {code}): {path}");
        }
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            Root = machine.OpenSubKey(name, writable) ?? throw new IOException("Cannot open the temporary offline hive mount.");
        }
        catch
        {
            var unload = RegUnLoadKey(LocalMachine, name);
            if (unload != 0) throw new Win32Exception(unload, $"Cannot unload temporary offline hive {name}.");
            File.Delete(journal);
            throw;
        }
    }

    public void Dispose()
    {
        if (unloaded) return;
        Unload();
        File.Delete(journal);
    }

    private void Unload()
    {
        if (unloaded) return;
        Root.Dispose();
        using var privileges = new ImageOperations.PrivilegeScope("SeBackupPrivilege", "SeRestorePrivilege");
        var code = RegUnLoadKey(LocalMachine, name);
        if (code != 0) throw new Win32Exception(code, $"Cannot unload temporary offline hive {name} (error {code}). Recovery is required.");
        unloaded = true;
    }

    public static void RecoverJob(string directory)
    {
        using var privileges = new ImageOperations.PrivilegeScope("SeBackupPrivilege", "SeRestorePrivilege");
        foreach (var file in Directory.EnumerateFiles(directory, "Tiny11Builder_Offline_*.hive.json"))
        {
            PathSafety.RejectReparsePoints(file);
            var state = JsonSerializer.Deserialize<HiveMount>(File.ReadAllText(file), JsonDefaults.Options) ??
                throw new InvalidDataException("Invalid offline hive recovery journal.");
            const string prefix = "Tiny11Builder_Offline_";
            if (!state.Name.StartsWith(prefix, StringComparison.Ordinal) ||
                !Guid.TryParseExact(state.Name[prefix.Length..], "N", out _) ||
                !PathSafety.IsInside(state.Path, directory) ||
                Path.GetFileName(file) != state.Name + ".hive.json")
                throw new InvalidDataException("Offline hive recovery journal does not belong to this job.");
            var code = RegUnLoadKey(LocalMachine, state.Name);
            if (code is not (0 or 2 or 3))
                throw new Win32Exception(code, $"Cannot unload interrupted offline hive {state.Name}.");
            File.Delete(file);
        }
    }

    private sealed record HiveMount(string Name, string Path);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegLoadKeyW")]
    private static extern int RegLoadKey(IntPtr key, string subkey, string file);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegUnLoadKeyW")]
    private static extern int RegUnLoadKey(IntPtr key, string subkey);
}
