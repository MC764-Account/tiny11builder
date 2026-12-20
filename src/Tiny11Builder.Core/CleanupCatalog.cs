namespace Tiny11Builder.Core;

public static class CleanupCatalog
{
    public static IReadOnlyList<CleanupOption> Options { get; } =
    [
        // First in the list and never preselected: the original Core script removes the Defender client package, and
        // this group does the same on request. Neither preset selects it.
                new("defender", "Defender and Windows Security",
            "Remove whichever Defender client package this build carries, stop its services and real-time protection, delete the Windows Security app files, and hide its notifications and Settings page. The log lists what the image actually has, so the same switch works on every Windows 11 build. Updates may restore protection.",
            "Security", OptionKind.Package, false, false,
            ["Windows-Defender-Client-Package~31bf3856ad364e35", "Microsoft-Windows-Defender-Client-Package~31bf3856ad364e35",
             "Windows-Defender-Package~31bf3856ad364e35"]),
        new("defender-extra", "Defender packages beyond the client",
            "Also remove the Defender group-policy, Application Guard inbox and Sense client packages when this build carries them.",
            "Security", OptionKind.Package, false, false,
            ["Windows-Defender-Group-Policy-Package~31bf3856ad364e35",
             "Windows-Defender-ApplicationGuard-Inbox-Package~31bf3856ad364e35",
             "Microsoft-Windows-SenseClient-Package~31bf3856ad364e35"]) { CustomOnly = true },
        NativePayloadOptions.Option("defender-engine", "Delete the Defender engine files",
            "Delete the Defender engine, its drivers and the Security Health payload from disk, which is what makes removal complete. The servicing baseline Defender relies on goes with it, so Windows Update can no longer repair Defender and the image is test-only. Choose Defender and Windows Security as well.",
            "Security"),

        App("copilot-app", "Copilot apps", "Remove preinstalled Copilot apps. Keep shared runtimes and shell components.", true, true,
            "Microsoft.Copilot", "Microsoft.Windows.Copilot", "Microsoft.549981C3F5F10"),
        App("outlook", "New Outlook and Mail", "Remove Outlook and the retired Mail / Calendar apps.", true, true,
            "Microsoft.OutlookForWindows", "microsoft.windowscommunicationsapps"),
        App("teams", "Teams", "Remove personal Teams clients.", true, true, "MSTeams", "MicrosoftTeams", "Microsoft.Windows.Teams"),
        App("xbox", "Xbox and gaming overlays", "Remove Xbox apps and Game Bar. Gaming sign-in and recording may be unavailable.", true, true,
            "Microsoft.GamingApp", "Microsoft.XboxApp", "Microsoft.Xbox.TCUI", "Microsoft.XboxGameOverlay",
            "Microsoft.XboxGamingOverlay", "Microsoft.XboxIdentityProvider", "Microsoft.XboxSpeechToTextOverlay"),
        App("news-weather", "News, weather and Bing apps", "Remove packaged feed apps; local Windows Search is preserved.", true, true,
            "Microsoft.BingNews", "Microsoft.BingWeather", "Microsoft.BingSearch"),
        App("office-promos", "Microsoft 365 promotions", "Remove Office Hub and Office push-notification promotional apps.", true, true,
            "Microsoft.MicrosoftOfficeHub", "Microsoft.OfficePushNotificationUtility"),
        App("clipchamp", "Clipchamp", "Remove the bundled video editor.", true, true, "Clipchamp.Clipchamp"),
        App("solitaire", "Solitaire", "Remove bundled games.", true, true, "Microsoft.MicrosoftSolitaireCollection"),
        App("phone", "Phone Link and cross-device apps", "Remove phone integration apps. Cross-device features may stop working.", true, true,
            "Microsoft.YourPhone", "Microsoft.Windows.CrossDevice"),
        App("feedback", "Feedback, tips and help", "Remove Feedback Hub, Get Help, and introductory apps.", true, true,
            "Microsoft.WindowsFeedbackHub", "Microsoft.GetHelp", "Microsoft.Getstarted"),
        App("devhome", "Dev Home and Power Automate", "Remove Dev Home and Power Automate Desktop.", true, true,
            "Microsoft.Windows.DevHome", "Microsoft.PowerAutomateDesktop"),
        App("social", "People, To Do, Family and Skype", "Remove optional organizer and communication apps.", true, true,
            "Microsoft.People", "Microsoft.Todos", "Microsoft.SkypeApp", "MicrosoftCorporationII.MicrosoftFamily"),
        App("maps", "Maps and Mixed Reality", "Remove retired Maps and Mixed Reality clients.", true, true,
            "Microsoft.WindowsMaps", "Microsoft.MixedReality.Portal"),
        App("media", "Media Player and Movies", "Remove bundled media playback apps; codecs and shared frameworks remain.", false, true,
            "Microsoft.ZuneMusic", "Microsoft.ZuneVideo"),
        App("utilities", "Clock, Recorder and Sticky Notes", "Remove optional personal utilities.", false, true,
            "Microsoft.WindowsAlarms", "Microsoft.WindowsSoundRecorder", "Microsoft.MicrosoftStickyNotes"),
        App("quickassist", "Quick Assist", "Remove Microsoft's remote-assistance client.", false, true, "MicrosoftCorporationII.QuickAssist"),
        App("paint", "Paint, 3D Viewer and OneNote", "Remove Paint, 3D Viewer and OneNote. Leave unchecked to keep them.", false, false,
            "Microsoft.Paint", "Microsoft.MSPaint", "Microsoft.Microsoft3DViewer", "Microsoft.Office.OneNote"),
        App("camera", "Camera", "Remove the Camera app, not camera drivers.", false, false, "Microsoft.WindowsCamera"),
        App("terminal", "Windows Terminal", "Remove Terminal. PowerShell and Command Prompt remain.", false, false, "Microsoft.WindowsTerminal"),
        App("oem", "OEM promotional apps", "Remove Intel management status and Dolby promotional applications, not drivers.", false, false,
            "AppUp.IntelManagementandSecurityStatus", "DolbyLaboratories.DolbyAccess", "DolbyLaboratories.DolbyDigitalPlusDecoderOEM"),
        new("edge-files", "Remove Edge and WebView2", "Delete Edge and WebView2 files. Apps that require WebView2 may stop working. Updates may reinstall Edge.",
            "Advanced / original builder", OptionKind.File, false, false, []),
        new("onedrive-files", "Remove OneDrive setup binaries", "Remove both architecture-specific OneDrive installers from the offline image.",
            "Advanced / original builder", OptionKind.File, false, false, []),
        new("language-extras", "Speech, OCR and handwriting payloads", "Remove optional language capabilities in every image language; retain basic language support.",
            "Optional features", OptionKind.Capability, false, false,
            ["Language.Handwriting", "Language.OCR", "Language.Speech", "Language.TextToSpeech"]),
        new("legacy-capabilities", "Retired accessories and wallpaper payloads", "Remove WordPad, Steps Recorder, Math Recognizer, legacy Media Player and extended wallpapers where installed.",
            "Optional features", OptionKind.Capability, false, true,
            ["Microsoft.Windows.WordPad", "App.StepsRecorder", "MathRecognizer", "Media.WindowsMediaPlayer", "Microsoft.Windows.Wallpaper.Extended"]),
        Feature("xps", "XPS printing", "Disable optional XPS printing and remove its payload.", false, true, "Printing-XPSServices-Features"),
        Feature("workfolders", "Work Folders", "Disable enterprise Work Folders sync and remove its payload.", false, true, "WorkFolders-Client"),
        Feature("legacy", "Legacy Internet Explorer", "Disable the retired Internet Explorer optional feature where present.", true, true,
            "Internet-Explorer-Optional-amd64", "Internet-Explorer-Optional-arm64"),
        Feature("recall-feature", "Recall optional feature", "Disable and remove Recall's payload only if this image exposes it to DISM.", true, true, "Recall"),
        Policy("ads", "Ads, recommendations and sponsored apps", "Suppress consumer content, Settings suggestions, Explorer promotions and welcome tips.", true, true),
        Policy("privacy", "Optional diagnostics and personalization", "Keep required diagnostic data. Disable advertising ID, personalized suggestions and input collection.", true, true),
        Policy("copilot", "Disable Copilot and Recall", "Apply policies to disable Copilot and Recall. Support varies by build and edition.", true, true),
        Policy("widgets", "Widgets and taskbar feeds", "Disable Widgets by policy and hide its taskbar entry.", true, true),
        Policy("search", "Web search and search highlights", "Turn off web suggestions, cloud search and dynamic search highlights; keep local search.", true, true),
        Policy("onedrive", "OneDrive sync and backup prompts", "Disable OneDrive sync by policy. OneDrive binaries are retained; use this only if you do not need sync.", true, true),
        Policy("edge", "Edge first-run and promotional UI", "Suppress first-run, sidebar and recommendations. Preserve Edge and WebView2 for app compatibility.", true, true),
        Policy("oobe", "Setup privacy and finish-setting-up nags", "Suppress privacy setup and post-sign-in setup suggestions without creating accounts or accepting the EULA.", true, true),
        Policy("cleanup", "Component cleanup", "Regular mode preserves servicing. Core additionally resets the update base before its irreversible component pruning.", true, true),
        Policy("hardware-bypass", "Bypass setup hardware requirements", "Set CPU, RAM, TPM, storage and Secure Boot bypass values in setup and Windows. Unsupported hardware may not work.", false, false),
        Policy("reserved-storage", "Disable reserved storage", "Stop reserving disk space for updates. This can leave less space available during servicing.", false, false),
        Policy("device-encryption", "Disable automatic device encryption", "Prevent automatic BitLocker device encryption; do not use if you require encryption by default.", false, false),
        // A standalone group: the Tiny11 and Tiny11 Core presets keep their current Defender behaviour.
        Policy("clean-taskbar", "Clean taskbar", "Hide the taskbar search box and the Task View button for every user, including new profiles.", true, true),
        Policy("recent-recommendations", "Recent items and suggestions off", "Clear the File Explorer privacy switches and the recent apps, files and tips switches, hide the navigation pane's Home and Gallery entries, hide the Settings home page, and open File Explorer at This PC.", true, true),
        Policy("privacy-lockdown", "Privacy lockdown", "Send no diagnostic data and turn off error reporting, activity history, advertising ID, input personalization, app-launch tracking, speech-model downloads, website access to the language list, device search history, cloud search and Settings suggestions. Location, camera and other app permissions stay unchanged. Every value is one these pages still honor in 24H2 and later.", true, true),
        Policy("updates-off", "Disable updates by policy", "Group Policy only: turn off automatic updates, remove access to all Windows Update features, and stop Store app auto-updates. Update services and files stay intact so the change can be reverted.", true, true),
        NativePayloadOptions.Option("remove-wow64", "32-bit application support", "Remove SysWOW64 and 32-bit shared files. 32-bit applications will not work."),
        NativePayloadOptions.Option("remove-desktop-netfx", "Desktop .NET Framework", "Remove desktop .NET payloads and native-image caches. Managed applications may stop working."),
        NativePayloadOptions.Option("remove-ime-files", "IME input methods", "Remove Asian-language input-method payloads. Keep this group unchecked if you need those input methods."),
        NativePayloadOptions.Option("remove-speech-files", "Speech engines", "Remove speech, OCR and text-to-speech files directly. Voice input, screen-reading voices and OCR may stop working."),
        NativePayloadOptions.Option("remove-print-drivers", "Printer and scanner driver payloads", "Remove matching printer/scanner driver-store folders. Storage, USB, display and network drivers are not selected."),
        NativePayloadOptions.Option("remove-extra-media", "Wallpapers, sounds and help", "Remove bundled wallpapers, system sounds, help files and optional cursor artwork.")
    ];

    private static CleanupOption App(string id, string title, string description, bool balanced, bool minimal, params string[] targets)
        => new(id, title, description, "Bundled apps", OptionKind.App, balanced, minimal, targets);
    private static CleanupOption Feature(string id, string title, string description, bool balanced, bool minimal, params string[] targets)
        => new(id, title, description, "Optional features", OptionKind.Feature, balanced, minimal, targets);
    private static CleanupOption Policy(string id, string title, string description, bool balanced, bool minimal)
        => new(id, title, description, "Windows settings", OptionKind.Policy, balanced, minimal, []);

    public static string[] ForPreset(CleanupPreset preset) => Options.Where(o => !o.CustomOnly)
        .Where(o => preset switch
        {
            CleanupPreset.Balanced => o.Balanced,
            CleanupPreset.Minimal => o.Minimal,
            // The original script keeps Defender, so its group stays out of this preset too, like the
            // extra language and payload groups.
            CleanupPreset.Original => o.Id is not ("language-extras" or "legacy-capabilities" or "defender"),
            _ => false
        })
        .Select(o => o.Id).ToArray();

    public static string[] ForMode(BuildMode mode) => mode switch
    {
        BuildMode.Tiny11 => ForPreset(CleanupPreset.Original),
        BuildMode.Tiny11Core => Options.Where(o => o.Minimal || o.Id is
            "language-extras" or "edge-files" or "onedrive-files" or
            "hardware-bypass" or "reserved-storage" or "device-encryption")
            .Select(o => o.Id).ToArray(),
        BuildMode.Custom => [],
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    public static BuildMode ModeForRecipe(BuildRecipe recipe)
    {
        if (recipe.Mode is { } mode) return mode;
        var preset = recipe.Flavor == BuildFlavor.Core ? BuildMode.Tiny11Core : BuildMode.Tiny11;
        return !recipe.ShrinkBootImage && recipe.ExpertActions.Length == 0 && recipe.IsoSizeLimitBytes is null &&
            recipe.SelectedOptions.ToHashSet(StringComparer.Ordinal).SetEquals(ForMode(preset))
            ? preset : BuildMode.Custom;
    }

    // Package identities change between Windows 11 builds (the prefix, the servicing stack tag and the language
    // suffix all move), so a target is a prefix, or a glob when it carries an asterisk.
    public static bool MatchesPackage(string identity, string target)
    {
        if (!target.Contains('*', StringComparison.Ordinal))
            return identity.StartsWith(target, StringComparison.OrdinalIgnoreCase);
        var pattern = "^" + System.Text.RegularExpressions.Regex.Escape(target).Replace("\\*", ".*", StringComparison.Ordinal);
        return System.Text.RegularExpressions.Regex.IsMatch(identity, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    public static bool MatchesApp(CleanupOption option, ProvisionedApp app) =>
        option.Kind == OptionKind.App && option.Targets.Any(target =>
            app.DisplayName.Equals(target, StringComparison.OrdinalIgnoreCase) &&
            app.PackageName.StartsWith(target + "_", StringComparison.OrdinalIgnoreCase));
}
