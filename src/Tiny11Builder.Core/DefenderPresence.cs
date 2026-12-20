namespace Tiny11Builder.Core;

/// <summary>
/// What a specific Windows 11 image actually carries for Defender. The package identity, the payload directories
/// and the app folder all move between builds, so the build reports what it found instead of assuming one layout.
/// </summary>
public sealed record DefenderPresence(
    IReadOnlyList<string> Packages,
    IReadOnlyList<string> Files,
    IReadOnlyList<string> AppDirectories)
{
    private static readonly string[] PayloadPaths =
    [
        @"Windows\System32\MsMpEng.exe",
        @"Windows\System32\MpDefenderCoreService.exe",
        @"Windows\System32\MpSvc.dll",
        @"Windows\System32\SecurityHealthService.exe",
        @"Windows\System32\SecurityHealthSystray.exe",
        @"Windows\System32\drivers\WdFilter.sys",
        @"Windows\System32\SecurityHealth",
        @"Program Files\Windows Defender",
        @"Program Files\Windows Defender Advanced Threat Protection",
        @"Program Files (x86)\Windows Defender",
        @"ProgramData\Microsoft\Windows Defender",
    ];

    /// <summary>Which of the layouts Windows 11 21H2 through 26H2 use the image actually carries.</summary>
    private static readonly (string Name, string Relative)[] Layouts =
    [
        ("platform", @"ProgramData\Microsoft\Windows Defender\Platform"),
        ("program-files", @"Program Files\Windows Defender"),
        ("system32", @"Windows\System32\MsMpEng.exe"),
    ];

    public bool IsPresent => Packages.Count > 0 || Files.Count > 0 || AppDirectories.Count > 0;

    /// <summary>The layouts this image matches, so a build that moves Defender again shows up as an unexpected list.</summary>
    public IReadOnlyList<string> LayoutMatches { get; init; } = [];

    public static DefenderPresence Probe(string mount, IEnumerable<ImageInventoryItem> inventory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mount);
        var packages = inventory
            .Where(item => item.Kind == ImageItemKind.Package &&
                           item.Identity.Contains("Defender", StringComparison.OrdinalIgnoreCase))
            .Select(item => $"{item.Identity} ({item.Detail})")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var files = PayloadPaths
            .Where(relative => Directory.Exists(Path.Combine(mount, relative)) || File.Exists(Path.Combine(mount, relative)))
            .ToArray();
        var apps = Path.Combine(mount, @"Windows\SystemApps");
        var directories = Directory.Exists(apps)
            ? Directory.EnumerateDirectories(apps)
                .Select(Path.GetFileName)
                .Where(name => name is not null && name.StartsWith("Microsoft.SecHealthUI_", StringComparison.OrdinalIgnoreCase))
                .Select(name => name!)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToArray()
            : [];
        var layouts = Layouts
            .Where(item => Directory.Exists(Path.Combine(mount, item.Relative)) || File.Exists(Path.Combine(mount, item.Relative)))
            .Select(item => item.Name)
            .ToArray();
        return new(packages, files, directories) { LayoutMatches = layouts };
    }

    public string Describe() =>
        $"Defender presence: packages=[{Join(Packages)}] payload=[{Join(Files)}] security app=[{Join(AppDirectories)}] " +
        $"layout=[{Join(LayoutMatches)}]";

    private static string Join(IReadOnlyList<string> values) => values.Count == 0 ? "none" : string.Join(", ", values);
}
