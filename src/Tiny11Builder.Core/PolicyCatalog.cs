namespace Tiny11Builder.Core;

public static class PolicyCatalog
{
    public static IReadOnlyList<PolicyValue> ForOption(string id)
    {
        var values = new List<PolicyValue>();
        void Machine(string key, string name, object value) => values.Add(new(PolicyHive.Software, key, name, value));
        void User(string key, string name, object value) => values.Add(new(PolicyHive.DefaultUser, key, name, value));
        const string cloud = @"Policies\Microsoft\Windows\CloudContent";
        const string userCloud = @"Software\Policies\Microsoft\Windows\CloudContent";
        const string content = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        const string advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        switch (id)
        {
            case "ads":
                foreach (var name in new[] { "DisableWindowsConsumerFeatures", "DisableConsumerAccountStateContent", "DisableCloudOptimizedContent" })
                    Machine(cloud, name, 1);
                foreach (var name in new[] { "DisableWindowsSpotlightFeatures", "DisableThirdPartySuggestions", "DisableTailoredExperiencesWithDiagnosticData" })
                    User(userCloud, name, 1);
                foreach (var name in new[]
                {
                    "ContentDeliveryAllowed", "OemPreInstalledAppsEnabled", "PreInstalledAppsEnabled",
                    "SilentInstalledAppsEnabled", "SoftLandingEnabled", "SubscribedContentEnabled", "SystemPaneSuggestionsEnabled",
                    "SubscribedContent-310093Enabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled",
                    "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled"
                }) User(content, name, 0);
                User(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", 0);
                Machine(@"Policies\Microsoft\PushToInstall", "DisablePushToInstall", 1);
                Machine(@"Policies\Microsoft\Teams", "DisableInstallation", 1);
                Machine(@"Policies\Microsoft\Windows\Windows Mail", "PreventRun", 1);
                break;
            case "privacy":
                Machine(@"Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1);
                Machine(@"Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", 1);
                User(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0);
                User(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0);
                User(@"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0);
                User(@"Software\Microsoft\Input\TIPC", "Enabled", 0);
                User(@"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1);
                User(@"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1);
                User(@"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0);
                break;
            case "copilot":
                Machine(@"Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1);
                User(@"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1);
                Machine(@"Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1);
                User(@"Software\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1);
                User(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", 0);
                break;
            case "widgets":
                Machine(@"Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0);
                break;
            case "search":
                User(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1);
                Machine(@"Policies\Microsoft\Windows\Windows Search", "AllowCloudSearch", 0);
                Machine(@"Policies\Microsoft\Windows\Windows Search", "EnableDynamicContentInWSB", 0);
                break;
            case "onedrive":
                Machine(@"Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", 1);
                break;
            case "edge":
                foreach (var name in new[] { "HideFirstRunExperience" }) Machine(@"Policies\Microsoft\Edge", name, 1);
                foreach (var name in new[] { "HubsSidebarEnabled", "ShowRecommendationsEnabled", "UserFeedbackAllowed", "SpotlightExperiencesAndRecommendationsEnabled" })
                    Machine(@"Policies\Microsoft\Edge", name, 0);
                break;
            case "oobe":
                Machine(@"Policies\Microsoft\Windows\OOBE", "DisablePrivacyExperience", 1);
                User(@"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0);
                User(content, "SubscribedContent-310093Enabled", 0);
                User(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", 0);
                Machine(@"Policies\Microsoft\Windows\Windows Chat", "ChatIcon", 3);
                break;
            case "hardware-bypass":
                foreach (var name in new[] { "BypassCPUCheck", "BypassRAMCheck", "BypassSecureBootCheck", "BypassStorageCheck", "BypassTPMCheck" })
                    values.Add(new(PolicyHive.System, @"Setup\LabConfig", name, 1));
                values.Add(new(PolicyHive.System, @"Setup\MoSetup", "AllowUpgradesWithUnsupportedTPMOrCPU", 1));
                User(@"Control Panel\UnsupportedHardwareNotificationCache", "SV1", 0);
                User(@"Control Panel\UnsupportedHardwareNotificationCache", "SV2", 0);
                break;
            case "reserved-storage":
                Machine(@"Microsoft\Windows\CurrentVersion\ReserveManager", "ShippedWithReserves", 0);
                break;
            case "device-encryption":
                values.Add(new(PolicyHive.System, @"{ControlSet}\Control\BitLocker", "PreventDeviceEncryption", 1));
                break;
            case "defender":
                foreach (var name in new[] { "DisableAntiSpyware", "DisableAntiVirus" })
                    Machine(@"Policies\Microsoft\Windows Defender", name, 1);
                foreach (var name in new[] { "DisableRealtimeMonitoring", "DisableBehaviorMonitoring", "DisableIOAVProtection", "DisableScriptScanning" })
                    Machine(@"Policies\Microsoft\Windows Defender\Real-Time Protection", name, 1);
                foreach (var name in new[] { "DisableNotifications", "DisableEnhancedNotifications" })
                    Machine(@"Policies\Microsoft\Windows Defender Security Center\Notifications", name, 1);
                Machine(@"Policies\Microsoft\Windows Defender\Spynet", "SpynetReporting", 0);
                Machine(@"Policies\Microsoft\Windows Defender\Spynet", "SubmitSamplesConsent", 2);
                // Services and drivers only: the engine payload stays on disk so servicing never breaks.
                foreach (var service in new[] { "WinDefend", "WdNisSvc", "WdFilter", "WdNisDrv", "Sense", "SecurityHealthService", "MsSecFlt" })
                    values.Add(new(PolicyHive.System, $@"{{ControlSet}}\Services\{service}", "Start", 4));
                break;
            case "clean-taskbar":
                User(@"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 0);
                User(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 0);
                break;
            case "recent-recommendations":
                foreach (var name in new[] { "Start_TrackDocs", "Start_TrackProgs", "ShowRecent", "ShowFrequent" })
                    User(advanced, name, 0);
                // This PC instead of the recommended Home page.
                User(advanced, "LaunchTo", 1);
                // Home and Gallery are navigation-pane entries; a per-user class registration pins them out of it.
                foreach (var clsid in new[] { "{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "{f874310e-b6b7-47dc-bc84-b9e6b38f5903}" })
                    User($@"Software\Classes\CLSID\{clsid}", "System.IsPinnedToNameSpaceTree", 0);
                // Start menu tips and account-based recommendations.
                User(advanced, "Start_IrisRecommendations", 0);
                foreach (var name in new[]
                {
                    "ContentDeliveryAllowed", "SilentInstalledAppsEnabled", "SoftLandingEnabled", "SystemPaneSuggestionsEnabled",
                    "SubscribedContent-310093Enabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled",
                    "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled"
                }) User(content, name, 0);
                User(@"Software\Policies\Microsoft\Windows\CloudContent", "DisableWindowsSpotlightFeatures", 1);
                User(@"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0);
                User(advanced, "ShowSyncProviderNotifications", 0);
                break;
            case "privacy-lockdown":
                foreach (var name in new[] { "AllowTelemetry", "AllowDeviceNameInTelemetry" })
                    Machine(@"Policies\Microsoft\Windows\DataCollection", name, 0);
                foreach (var name in new[] { "DoNotShowFeedbackNotifications", "LimitDiagnosticLogCollection", "LimitDumpCollection", "DisableOneSettingsDownloads" })
                    Machine(@"Policies\Microsoft\Windows\DataCollection", name, 1);
                Machine(@"Policies\Microsoft\Windows\Windows Error Reporting", "Disabled", 1);
                Machine(@"Microsoft\Windows\Windows Error Reporting", "Disabled", 1);
                Machine(@"Microsoft\Windows\Windows Error Reporting", "DontSendAdditionalData", 1);
                Machine(@"Policies\Microsoft\SQMClient\Windows", "CEIPEnable", 0);
                foreach (var name in new[] { "DisableUAR", "DisableInventory", "DisablePCA", "DisableAITracking" })
                    Machine(@"Policies\Microsoft\Windows\AppCompat", name, 1);
                foreach (var name in new[] { "EnableActivityFeed", "PublishUserActivities", "UploadUserActivities", "AllowCrossDeviceClipboard" })
                    Machine(@"Policies\Microsoft\Windows\System", name, 0);
                Machine(@"Policies\Microsoft\InputPersonalization", "AllowInputPersonalization", 0);
                User(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0);
                User(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0);
                User(@"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0);
                foreach (var name in new[] { "RestrictImplicitInkCollection", "RestrictImplicitTextCollection" })
                    User(@"Software\Microsoft\InputPersonalization", name, 1);
                User(@"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0);
                User(@"Software\Microsoft\Input\TIPC", "Enabled", 0);
                User(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0);
                // The privacy pages that Windows 11 24H2 and later still show: language-list access,
                // search history and cloud search, plus the Settings suggestion switches.
                User(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1);
                foreach (var name in new[] { "IsDeviceSearchHistoryEnabled", "IsMSACloudSearchEnabled", "IsAADCloudSearchEnabled" })
                    User(@"Software\Microsoft\Windows\CurrentVersion\SearchSettings", name, 0);
                foreach (var name in new[]
                {
                    "SoftLandingEnabled", "SystemPaneSuggestionsEnabled", "SubscribedContent-338388Enabled",
                    "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled"
                }) User(content, name, 0);
                Machine(@"Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1);
                Machine(@"Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", 1);
                // App-launch tracking and speech-model downloads stay off; app permissions such as location and camera are untouched.
                User(advanced, "Start_TrackProgs", 0);
                Machine(@"Policies\Microsoft\Speech", "AllowSpeechModelUpdate", 0);
                // Telemetry and push services only; nothing is deleted, so the image stays serviceable.
                foreach (var service in new[] { "DiagTrack", "dmwappushservice" })
                    values.Add(new(PolicyHive.System, $@"{{ControlSet}}\Services\{service}", "Start", 4));
                break;
            case "updates-off":
                // Group Policy values only: switching them back restores normal update behaviour.
                Machine(@"Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", 1);
                Machine(@"Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", 1);
                Machine(@"Policies\Microsoft\Windows\WindowsUpdate", "DisableWindowsUpdateAccess", 1);
                Machine(@"Policies\Microsoft\Windows\WindowsUpdate", "SetDisableUXWUAccess", 1);
                Machine(@"Policies\Microsoft\WindowsStore", "AutoDownload", 2);
                Machine(@"Policies\Microsoft\WindowsStore", "AutoDownloadWin8", 2);
                break;
        }
        return values;
    }

    // SettingsPageVisibility is a single string, so every selected option contributes its pages to one value.
    public static string[] HiddenSettingsPages(string id) => id switch
    {
        "defender" => ["virus", "windowsdefender"],
        "recent-recommendations" => ["home"],
        _ => []
    };
}
