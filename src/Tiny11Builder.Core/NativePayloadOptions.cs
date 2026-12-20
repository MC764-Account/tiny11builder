namespace Tiny11Builder.Core;

internal static class NativePayloadOptions
{
    private static readonly IReadOnlyDictionary<string, string[]> Paths = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["remove-wow64"] = [@"Windows\SysWOW64", @"Windows\SysArm32", @"Program Files (x86)\Common Files"],
        ["remove-desktop-netfx"] = [@"Windows\Microsoft.NET", @"Windows\assembly", @"Program Files\Reference Assemblies",
            @"Program Files (x86)\Reference Assemblies"],
        ["remove-ime-files"] = [@"Windows\IME", @"Windows\System32\IME", @"Windows\System32\InputMethod"],
        ["remove-speech-files"] = [@"Windows\Speech", @"Windows\Speech_OneCore", @"Windows\OCR"],
        ["remove-print-drivers"] = [],
        ["remove-extra-media"] = [@"Windows\Web", @"Windows\Media", @"Windows\Help", @"Windows\Cursors"],
        // Defender moved its payload between builds. These are the locations Windows 11 21H2 through 26H2 have used:
        // System32 (early builds), Program Files\Windows Defender (22H2 onward) and the live platform and definitions
        // under ProgramData (22H2 onward). Missing targets are skipped, so one list serves every build.
        ["defender-engine"] =
        [
            @"Program Files\Windows Defender", @"Program Files\Windows Defender Advanced Threat Protection",
            @"Program Files (x86)\Windows Defender", @"ProgramData\Microsoft\Windows Defender",
            @"Windows\System32\SecurityHealth", @"Windows\System32\SecurityHealthService.exe",
            @"Windows\System32\SecurityHealthSystray.exe", @"Windows\System32\MsMpEng.exe",
            @"Windows\System32\MpDefenderCoreService.exe", @"Windows\System32\MpSvc.dll",
            @"Windows\System32\MpClient.dll", @"Windows\System32\MpOAV.dll",
            @"Windows\System32\drivers\WdFilter.sys", @"Windows\System32\drivers\WdNisDrv.sys",
            @"Windows\System32\drivers\WdBoot.sys", @"Windows\System32\drivers\WdDevFlt.sys"
        ]
    };

    public static CleanupOption Option(string id, string title, string description, string category = "Advanced / original builder") =>
        new(id, title, description, category, OptionKind.File, false, false, Paths[id]) { CustomOnly = true };

    public static bool IsSelected(string id) => Paths.ContainsKey(id);

    public static IReadOnlyList<string> Resolve(string mount, IReadOnlyList<string> selected)
    {
        var result = selected.Where(Paths.ContainsKey).SelectMany(id => Paths[id]).ToList();
        if (selected.Contains("remove-print-drivers"))
        {
            var root = Path.Combine(mount, @"Windows\System32\DriverStore\FileRepository");
            if (Directory.Exists(root))
            {
                PathSafety.RejectReparsePoints(root);
                foreach (var directory in Directory.EnumerateDirectories(root))
                {
                    var name = Path.GetFileName(directory);
                    if (new[] { "prn", "scan", "mfd" }.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                        result.Add(Path.GetRelativePath(mount, directory));
                }
            }
        }
        return result;
    }
}
