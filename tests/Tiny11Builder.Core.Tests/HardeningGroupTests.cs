using System.Runtime.Versioning;
using System.Xml.Linq;
using Tiny11Builder.Core;
using Xunit;

namespace Tiny11Builder.Core.Tests;

[SupportedOSPlatform("windows")]
public sealed class HardeningGroupTests
{
    private static IReadOnlyList<PolicyValue> Values(string id) => PolicyCatalog.ForOption(id);

    [Theory]
    [InlineData(BuildMode.Tiny11)]
    [InlineData(BuildMode.Tiny11Core)]
    public void Policy_hardening_groups_are_part_of_both_presets(BuildMode mode)
    {
        var selected = CleanupCatalog.ForMode(mode);
        foreach (var id in new[] { "clean-taskbar", "recent-recommendations", "privacy-lockdown", "updates-off" })
            Assert.Contains(id, selected);
    }

    [Theory]
    [InlineData(BuildMode.Tiny11)]
    [InlineData(BuildMode.Tiny11Core)]
    [InlineData(BuildMode.Custom)]
    public void Defender_is_first_in_the_list_and_never_preselected(BuildMode mode)
    {
        var defender = CleanupCatalog.Options[0];
        Assert.Equal("defender", defender.Id);
        Assert.Equal("Security", defender.Category);
        Assert.Equal(OptionKind.Package, defender.Kind);
        Assert.Equal(["Windows-Defender-Client-Package~31bf3856ad364e35", "Microsoft-Windows-Defender-Client-Package~31bf3856ad364e35",
            "Windows-Defender-Package~31bf3856ad364e35"], defender.Targets);
        Assert.DoesNotContain("defender", CleanupCatalog.ForMode(mode));
    }

    [Fact]
    public void Defender_group_disables_services_and_hides_security_pages_without_deleting_the_engine()
    {
        var values = Values("defender");
        Assert.Contains(values, value => value.Hive == PolicyHive.Software &&
            value.Key == @"Policies\Microsoft\Windows Defender" && value.Name == "DisableAntiSpyware" && Equals(value.Value, 1));
        Assert.Contains(values, value => value.Hive == PolicyHive.System &&
            value.Key == @"{ControlSet}\Services\WinDefend" && value.Name == "Start" && Equals(value.Value, 4));
        Assert.Contains(values, value => value.Name == "DisableRealtimeMonitoring" && Equals(value.Value, 1));
        Assert.Equal(["virus", "windowsdefender"], PolicyCatalog.HiddenSettingsPages("defender"));
    }

    [Fact]
    public void Clean_taskbar_hides_search_and_task_view_for_every_profile()
    {
        var values = Values("clean-taskbar");
        Assert.Equal(2, values.Count);
        Assert.All(values, value => Assert.Equal(PolicyHive.DefaultUser, value.Hive));
        Assert.Contains(values, value => value.Key == @"Software\Microsoft\Windows\CurrentVersion\Search" &&
            value.Name == "SearchboxTaskbarMode" && Equals(value.Value, 0));
        Assert.Contains(values, value => value.Key == @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" &&
            value.Name == "ShowTaskViewButton" && Equals(value.Value, 0));
    }

    [Fact]
    public void Recent_items_group_clears_explorer_privacy_pins_home_and_gallery_out_and_opens_this_pc()
    {
        var values = Values("recent-recommendations");
        Assert.Contains(values, value => value.Name == "LaunchTo" && Equals(value.Value, 1));
        foreach (var name in new[] { "Start_TrackDocs", "Start_TrackProgs", "ShowRecent", "ShowFrequent" })
            Assert.Contains(values, value => value.Name == name && Equals(value.Value, 0));
        foreach (var clsid in new[] { "{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "{f874310e-b6b7-47dc-bc84-b9e6b38f5903}" })
        {
            Assert.Contains(values, value => value.Hive == PolicyHive.DefaultUser &&
                value.Key == $@"Software\Classes\CLSID\{clsid}" &&
                value.Name == "System.IsPinnedToNameSpaceTree" && Equals(value.Value, 0));
        }
        Assert.Equal(["home"], PolicyCatalog.HiddenSettingsPages("recent-recommendations"));
        // Every switch in this group is a per-user preference, so no machine-wide value is needed.
        Assert.All(values, value => Assert.Equal(PolicyHive.DefaultUser, value.Hive));
    }

    [Fact]
    public void Privacy_lockdown_sends_no_telemetry_and_leaves_app_permissions_alone()
    {
        var values = Values("privacy-lockdown");
        Assert.Contains(values, value => value.Name == "AllowTelemetry" && Equals(value.Value, 0));
        Assert.Contains(values, value => value.Name == "LimitDiagnosticLogCollection" && Equals(value.Value, 1));
        Assert.Contains(values, value => value.Name == "Disabled" &&
            value.Key == @"Policies\Microsoft\Windows\Windows Error Reporting");
        Assert.Contains(values, value => value.Hive == PolicyHive.System &&
            value.Key == @"{ControlSet}\Services\DiagTrack" && Equals(value.Value, 4));
        Assert.Contains(values, value => value.Name == "Start_TrackProgs" && Equals(value.Value, 0));
        // Privacy pages that 24H2 and later still show.
        Assert.Contains(values, value => value.Hive == PolicyHive.DefaultUser &&
            value.Key == @"Control Panel\International\User Profile" &&
            value.Name == "HttpAcceptLanguageOptOut" && Equals(value.Value, 1));
        foreach (var name in new[] { "IsDeviceSearchHistoryEnabled", "IsMSACloudSearchEnabled", "IsAADCloudSearchEnabled" })
            Assert.Contains(values, value => value.Key == @"Software\Microsoft\Windows\CurrentVersion\SearchSettings" &&
                value.Name == name && Equals(value.Value, 0));
        Assert.Contains(values, value => value.Key == @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" &&
            value.Name == "SubscribedContent-338393Enabled" && Equals(value.Value, 0));
        Assert.Contains(values, value => value.Hive == PolicyHive.Software &&
            value.Key == @"Policies\Microsoft\Windows\CloudContent" && value.Name == "DisableWindowsConsumerFeatures");
        Assert.Contains(values, value => value.Hive == PolicyHive.Software &&
            value.Key == @"Policies\Microsoft\Windows\AdvertisingInfo" && value.Name == "DisabledByGroupPolicy");
        Assert.DoesNotContain(values, value => value.Key.Contains("CapabilityAccessManager", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(values, value => value.Name is "DisableLocation" or "DisableCamera");
    }

    [Fact]
    public void Update_group_is_policy_only_and_covers_both_store_switches()
    {
        var values = Values("updates-off");
        Assert.All(values, value => Assert.Equal(PolicyHive.Software, value.Hive));
        Assert.Contains(values, value => value.Key == @"Policies\Microsoft\Windows\WindowsUpdate\AU" &&
            value.Name == "NoAutoUpdate" && Equals(value.Value, 1));
        Assert.Contains(values, value => value.Key == @"Policies\Microsoft\Windows\WindowsUpdate" &&
            value.Name == "DisableWindowsUpdateAccess" && Equals(value.Value, 1));
        Assert.Contains(values, value => value.Key == @"Policies\Microsoft\Windows\WindowsUpdate" &&
            value.Name == "SetDisableUXWUAccess" && Equals(value.Value, 1));
        Assert.Contains(values, value => value.Key == @"Policies\Microsoft\WindowsStore" &&
            value.Name == "AutoDownload" && Equals(value.Value, 2));
        Assert.Contains(values, value => value.Key == @"Policies\Microsoft\WindowsStore" &&
            value.Name == "AutoDownloadWin8" && Equals(value.Value, 2));
        // Update services stay intact so the policy can be reverted.
        Assert.DoesNotContain(values, value => value.Key.Contains(@"\Services\", StringComparison.Ordinal));
    }

    [Fact]
    public void Local_account_uses_the_answer_file_and_keeps_the_local_user_page()
    {
        var text = UnattendBuilder.Create(new WindowsImage(1, "Windows 11 Pro", "", "x64",
            new Version(10, 0, 22631, 1), "Professional", "Client", 1), new() { PreferLocalAccount = true });
        var xml = XDocument.Parse(text);
        XNamespace ns = "urn:schemas-microsoft-com:unattend";
        var oobe = xml.Descendants(ns + "OOBE").Single();
        Assert.Equal("true", oobe.Element(ns + "HideOnlineAccountScreens")!.Value);
        Assert.Equal("true", oobe.Element(ns + "HideWirelessSetupInOOBE")!.Value);
        Assert.Equal("false", oobe.Element(ns + "HideLocalAccountScreen")!.Value);
        Assert.Empty(xml.Descendants(ns + "UserAccounts"));
        Assert.Empty(xml.Descendants(ns + "AutoLogon"));

        var disabled = UnattendBuilder.Create(new WindowsImage(1, "Windows 11 Pro", "", "x64",
            new Version(10, 0, 22631, 1), "Professional", "Client", 1), new());
        Assert.Empty(XDocument.Parse(disabled).Descendants(ns + "HideOnlineAccountScreens"));
    }

    [Theory]
    [InlineData("Windows-Defender-Client-Package~31bf3856ad364e35~amd64~~10.0.26100.1", "Windows-Defender-Client-Package~31bf3856ad364e35", true)]
    [InlineData("Microsoft-Windows-Defender-Client-Package~31bf3856ad364e35~amd64~~10.0.22621.1", "Microsoft-Windows-Defender-Client-Package~31bf3856ad364e35", true)]
    [InlineData("Windows-Defender-Client-Package~31bf3856ad364e35~amd64~~10.0.26100.1", "Windows-Defender-*-Package~31bf3856ad364e35", true)]
    [InlineData("Windows-Defender-Group-Policy-Package~31bf3856ad364e35", "Windows-Defender-Package~31bf3856ad364e35", false)]
    [InlineData("Microsoft-Windows-SenseClient-Package~31bf3856ad364e35", "Windows-Defender-Client-Package~31bf3856ad364e35", false)]
    public void Package_targets_cover_the_identity_shapes_Windows_11_builds_use(string identity, string target, bool expected) =>
        Assert.Equal(expected, CleanupCatalog.MatchesPackage(identity, target));

    [Fact]
    public void Defender_presence_reports_what_the_image_carries()
    {
        var root = Path.Combine(Path.GetTempPath(), "tiny11-defender-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, @"Windows\System32"));
        File.WriteAllText(Path.Combine(root, @"Windows\System32\MsMpEng.exe"), "payload");
        try
        {
            var presence = DefenderPresence.Probe(root,
            [
                new(ImageItemKind.Package, "Windows-Defender-Client-Package~31bf3856ad364e35~amd64~~10.0.26100.1", "Installed", true),
                new(ImageItemKind.Package, "Microsoft-Windows-Foo-Package~31bf3856ad364e35", "Installed", true),
            ]);
            Assert.Single(presence.Packages);
            Assert.Contains(@"Windows\System32\MsMpEng.exe", presence.Files);
            Assert.True(presence.IsPresent);
            Assert.Contains("Windows-Defender-Client-Package", presence.Describe());
            Assert.Contains("system32", presence.LayoutMatches);
            Assert.Contains("layout=[system32]", presence.Describe());

            var empty = DefenderPresence.Probe(Path.Combine(root, "nowhere"), []);
            Assert.False(empty.IsPresent);
            Assert.Contains("packages=[none]", empty.Describe());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void The_aggressive_Defender_options_are_custom_only()
    {
        foreach (var id in new[] { "defender-extra", "defender-engine" })
        {
            var option = CleanupCatalog.Options.Single(item => item.Id == id);
            Assert.True(option.CustomOnly);
            Assert.Equal("Security", option.Category);
            Assert.DoesNotContain(id, CleanupCatalog.ForMode(BuildMode.Tiny11));
            Assert.DoesNotContain(id, CleanupCatalog.ForMode(BuildMode.Tiny11Core));
        }
        var engine = CleanupCatalog.Options.Single(item => item.Id == "defender-engine");
        Assert.Equal(OptionKind.File, engine.Kind);
        Assert.True(NativePayloadOptions.IsSelected("defender-engine"));
        Assert.Contains(@"Program Files\Windows Defender", engine.Targets);
        // One list must cover every Windows 11 layout from 21H2 through 26H2.
        Assert.Contains(@"ProgramData\Microsoft\Windows Defender", engine.Targets);
        Assert.Contains(@"Program Files (x86)\Windows Defender", engine.Targets);
        Assert.Contains(@"Windows\System32\MsMpEng.exe", engine.Targets);
    }
}
