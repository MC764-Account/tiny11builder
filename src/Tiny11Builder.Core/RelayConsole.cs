using System.Globalization;
using System.Security.Cryptography;

namespace Tiny11Builder.Core;

/// <summary>How the job's mount directory looks right now.</summary>
public enum RelayMountKind { Unmounted, MountedWritable, MountedReadOnly, MountedOtherImage }

/// <summary>The job's own entry of DISM /Get-MountedWimInfo, reduced to what a relay needs.</summary>
public sealed record RelayMountInfo(RelayMountKind Kind, string? MountDirectory, string? ImageFile);

/// <summary>
/// A cheap identity of the working image: its size, its timestamp, and a hash of its first and last few MiB.
/// A whole-image hash would read gigabytes every time the relay prompt is answered, and the point is only to tell
/// "somebody wrote this image since we saved it" from "nobody did".
/// </summary>
public sealed record RelayFingerprint(long Length, long ModifiedTicks, string Head, string Tail)
{
    public bool Matches(RelayFingerprint other) =>
        Length == other.Length && ModifiedTicks == other.ModifiedTicks &&
        string.Equals(Head, other.Head, StringComparison.Ordinal) && string.Equals(Tail, other.Tail, StringComparison.Ordinal);
}

/// <summary>
/// The maintenance end of a relay: mounts, unmounts, and answers "is the image still mounted, and did anybody write it".
/// The window drives the mount/unmount buttons with it while the prompt is open; the engine calls it once the user
/// finally continues, so the decision never rests on what the prompt happened to see.
/// </summary>
public sealed class RelayConsole(DismClient dism, string mountDirectory, string workingImagePath, string jobDirectory,
    Action<string>? log = null)
{
    private const int SampleBytes = 4 << 20;
    private const string JournalName = "relay.state";

    public string MountDirectory { get; } = mountDirectory;
    public string WorkingImagePath { get; } = workingImagePath;
    public string JournalPath { get; } = Path.Combine(jobDirectory, JournalName);

    public async Task<RelayMountInfo> InspectAsync(CancellationToken token) =>
        Inspect(await dism.RunAsync(token, "/Get-MountedWimInfo").ConfigureAwait(false));

    /// <summary>Reads the mount list DISM prints and picks out this job's own mount directory.</summary>
    public RelayMountInfo Inspect(string text) => Classify(text, MountDirectory, WorkingImagePath);

    /// <summary>Which of the listed mounts is this job's own, and whether it can be committed as its work.</summary>
    public static RelayMountInfo Classify(string text, string mountDirectory, string workingImagePath)
    {
        var entry = ParseMounts(text).FirstOrDefault(item => SamePath(item.MountDirectory, mountDirectory));
        if (entry.MountDirectory is null) return new(RelayMountKind.Unmounted, null, null);
        if (!entry.Writable) return new(RelayMountKind.MountedReadOnly, entry.MountDirectory, entry.ImageFile);
        var kind = SamePath(entry.ImageFile, workingImagePath) ? RelayMountKind.MountedWritable : RelayMountKind.MountedOtherImage;
        return new(kind, entry.MountDirectory, entry.ImageFile);
    }

    /// <summary>Reads the mount blocks of DISM /Get-MountedWimInfo. A block without a mount directory is ignored.</summary>
    public static IReadOnlyList<(string MountDirectory, string? ImageFile, bool Writable)> ParseMounts(string text)
    {
        var mounts = new List<(string, string?, bool)>();
        string? directory = null, imageFile = null;
        var writable = true;
        void Keep()
        {
            if (directory is null) return;
            mounts.Add((directory, imageFile, writable));
            directory = null;
            imageFile = null;
            writable = true;
        }
        foreach (var raw in text.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var line = raw.Trim();
            if (line.Length == 0) { Keep(); continue; }
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0) continue;
            var key = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            if (key.Equals("Mount Dir", StringComparison.OrdinalIgnoreCase)) { Keep(); directory = value; }
            else if (key.Equals("Image File", StringComparison.OrdinalIgnoreCase)) imageFile = value;
            else if (key.Equals("Mounted Read/Write", StringComparison.OrdinalIgnoreCase))
                writable = value.Equals("Yes", StringComparison.OrdinalIgnoreCase);
        }
        Keep();
        return mounts;
    }

    /// <summary>Unmounts the job's own mount. Saved with /Commit, or thrown away with /Discard.</summary>
    public async Task UnmountAsync(bool commit, CancellationToken token)
    {
        log?.Invoke(commit
            ? $"Relay: unmounting {MountDirectory} and saving its changes."
            : $"Relay: unmounting {MountDirectory} without saving its changes.");
        if (commit)
            await dism.RunAsync(token, "/Unmount-Image", $"/MountDir:{MountDirectory}", "/Commit", "/CheckIntegrity").ConfigureAwait(false);
        else
            await dism.RunAsync(token, "/Unmount-Image", $"/MountDir:{MountDirectory}", "/Discard").ConfigureAwait(false);
    }

    /// <summary>Mounts the working image again at the same directory, writable, so another tool can keep working.</summary>
    public async Task MountAsync(CancellationToken token)
    {
        log?.Invoke($"Relay: mounting {WorkingImagePath} again at {MountDirectory}.");
        Directory.CreateDirectory(MountDirectory);
        var index = ReadJournal()?.Index ?? 1;
        await dism.RunAsync(token, "/Mount-Image", $"/ImageFile:{WorkingImagePath}", $"/Index:{index.ToString(CultureInfo.InvariantCulture)}",
            $"/MountDir:{MountDirectory}", "/CheckIntegrity").ConfigureAwait(false);
    }

    public async Task<RelayFingerprint> FingerprintAsync(CancellationToken token)
    {
        var file = new FileInfo(WorkingImagePath);
        if (!file.Exists) throw new InvalidDataException($"The working image is missing: {WorkingImagePath}");
        var head = await HashRangeAsync(0, Math.Min(SampleBytes, file.Length), token).ConfigureAwait(false);
        var tail = await HashRangeAsync(Math.Max(0, file.Length - SampleBytes), Math.Min(SampleBytes, file.Length), token).ConfigureAwait(false);
        return new(file.Length, file.LastWriteTimeUtc.Ticks, head, tail);
    }

    /// <summary>Records the state of the image as it was saved, so a later unmount can be told apart from a rewrite.</summary>
    public async Task RecordAsync(CancellationToken token)
    {
        try
        {
            var fingerprint = await FingerprintAsync(token).ConfigureAwait(false);
            var text = string.Join(Environment.NewLine,
                $"mount={MountDirectory}", $"image={WorkingImagePath}", "index=1",
                $"length={fingerprint.Length.ToString(CultureInfo.InvariantCulture)}",
                $"ticks={fingerprint.ModifiedTicks.ToString(CultureInfo.InvariantCulture)}",
                $"head={fingerprint.Head}", $"tail={fingerprint.Tail}");
            await File.WriteAllTextAsync(JournalPath, text, token).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log?.Invoke($"Relay: the saved-image record could not be written, so a rewrite cannot be told apart: {error.Message}");
        }
    }

    public RelayRecord? ReadJournal()
    {
        try
        {
            if (!File.Exists(JournalPath)) return null;
            var values = File.ReadAllLines(JournalPath)
                .Select(line => line.Split('=', 2))
                .Where(pair => pair.Length == 2)
                .ToDictionary(pair => pair[0].Trim(), pair => pair[1].Trim(), StringComparer.OrdinalIgnoreCase);
            if (!values.TryGetValue("length", out var lengthText) || !values.TryGetValue("ticks", out var ticksText) ||
                !values.TryGetValue("head", out var head) || !values.TryGetValue("tail", out var tail)) return null;
            if (!long.TryParse(lengthText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var length) ||
                !long.TryParse(ticksText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)) return null;
            var index = values.TryGetValue("index", out var indexText) &&
                int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 1;
            return new RelayRecord(index, new RelayFingerprint(length, ticks, head, tail));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// What has to happen before the build may compress. Returns true when the image had to be mounted again, which
    /// sends the build back to the relay prompt so the other tool can work on the files it just lost.
    /// </summary>
    public async Task<bool> SettleAsync(bool unmountedHere, CancellationToken token)
    {
        var mount = await InspectAsync(token).ConfigureAwait(false);
        switch (mount.Kind)
        {
            case RelayMountKind.MountedWritable:
                await UnmountAsync(true, token).ConfigureAwait(false);
                return false;
            case RelayMountKind.MountedReadOnly:
            case RelayMountKind.MountedOtherImage:
                // Another tool left this directory holding something we cannot commit as our own work: let it go and
                // hand the same directory back, mounted from our image, rather than compressing a foreign mount.
                log?.Invoke($"Relay: {MountDirectory} holds {mount.ImageFile ?? "another mount"}, so it is released and mounted again.");
                await UnmountAsync(false, token).ConfigureAwait(false);
                await MountAsync(token).ConfigureAwait(false);
                return true;
            default:
                var recorded = ReadJournal();
                if (recorded is null || unmountedHere) return false;
                if (!File.Exists(WorkingImagePath))
                    throw new InvalidDataException($"The working image is gone: {WorkingImagePath}. The build cannot be " +
                        "compressed from it. Keep the job folder and the working image next to the mount while the relay runs.");
                var current = await FingerprintAsync(token).ConfigureAwait(false);
                if (!recorded.Fingerprint.Matches(current)) return false;
                // Nobody wrote the image after it was unmounted, so whatever the other tool did was thrown away.
                // Mount it again and go back to the prompt instead of compressing an image that lost that work.
                log?.Invoke("Relay: the image was unmounted but nothing was written to it, so it is mounted again.");
                await MountAsync(token).ConfigureAwait(false);
                return true;
        }
    }

    private async Task<string> HashRangeAsync(long offset, long count, CancellationToken token)
    {
        await using var stream = new FileStream(WorkingImagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
            1 << 20, FileOptions.Asynchronous | FileOptions.SequentialScan);
        stream.Seek(offset, SeekOrigin.Begin);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[(int)Math.Min(count == 0 ? 1 : count, 1 << 20)];
        var remaining = count;
        while (remaining > 0)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), token).ConfigureAwait(false);
            if (read == 0) break;
            hash.AppendData(buffer, 0, read);
            remaining -= read;
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static bool SamePath(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        try
        {
            static string Normalize(string path) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}

/// <summary>What the saved-image record holds: the image index to mount again, and the state it was saved in.</summary>
public sealed record RelayRecord(int Index, RelayFingerprint Fingerprint);
