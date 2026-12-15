using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Optimize.Catalogs;

public static class PrivacyOptimizationsCatalog
{
    public const string FeatureId = FeatureIds.Privacy;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "security-uac-level",
            Display = Display.Of(LocKey.Setting.SecurityUacLevel.Text, LocKey.SettingGroup.Security, FluentIcons.ShieldPerson),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "ConsentPromptBehaviorAdmin"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "PromptOnSecureDesktop"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.SecurityUacLevel.Option0,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ConsentPromptBehaviorAdmin"] = Of(1),
                        ["PromptOnSecureDesktop"] = Of(1),
                    },
                },
                new()
                {
                    Label = LocKey.Setting.SecurityUacLevel.Option1,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ConsentPromptBehaviorAdmin"] = Of(2),
                        ["PromptOnSecureDesktop"] = Of(1),
                    },
                },
                new()
                {
                    // Recommended is the Windows default. "Never notify" (0/0) elevates everything
                    // silently, which is what #743 objected to - it stays available, we just stop
                    // applying it for people who press Apply Recommended.
                    Label = LocKey.Setting.SecurityUacLevel.Option2,
                    Roles = [StateRole.WindowsDefault, StateRole.Recommended],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ConsentPromptBehaviorAdmin"] = Of(5),
                        ["PromptOnSecureDesktop"] = Of(1),
                    },
                },
                new()
                {
                    Label = LocKey.Setting.SecurityUacLevel.Option3,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ConsentPromptBehaviorAdmin"] = Of(5),
                        ["PromptOnSecureDesktop"] = Of(0),
                    },
                },
                new()
                {
                    Label = LocKey.Setting.SecurityUacLevel.Option4,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ConsentPromptBehaviorAdmin"] = Of(0),
                        ["PromptOnSecureDesktop"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "security-workplace-join-messages",
            Display = Display.Of(LocKey.Setting.SecurityWorkplaceJoinMessages.Text, LocKey.SettingGroup.Security, FluentIcons.Building),
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WorkplaceJoin", @"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WorkplaceJoin"], "BlockAADWorkplaceJoin"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["BlockAADWorkplaceJoin"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["BlockAADWorkplaceJoin"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "security-bitlocker-auto-encryption",
            Display = Display.Of(LocKey.Setting.SecurityBitlockerAutoEncryption.Text, LocKey.SettingGroup.Security, FluentIcons.LockClosedKey, preference: true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["PreventDeviceEncryption"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["PreventDeviceEncryption"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "security-wpbt-execution",
            Display = Display.Of(LocKey.Setting.SecurityWpbtExecution.Text, LocKey.SettingGroup.Security, FluentIcons.DeveloperBoard, "26.09.30", true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DisableWpbtExecution"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["DisableWpbtExecution"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "security-wifi-sense",
            Display = Display.Of(LocKey.Setting.SecurityWifiSense.Text, LocKey.SettingGroup.Security, FluentIcons.WiFiOff),
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\Software\Microsoft\PolicyManager\default\WiFi\AllowWiFiHotSpotReporting", @"HKEY_LOCAL_MACHINE\Software\Microsoft\PolicyManager\default\WiFi\AllowAutoConnectToWiFiSenseHotspots"], "Value"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["Value"] = Of(1) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Value"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "security-automatic-maintenance",
            Display = Display.Of(LocKey.Setting.SecurityAutomaticMaintenance.Text, LocKey.SettingGroup.Security, FluentIcons.WrenchSettings),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "MaintenanceDisabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["MaintenanceDisabled"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["MaintenanceDisabled"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "security-error-reporting",
            Display = Display.Of(LocKey.Setting.SecurityErrorReporting.Text, LocKey.SettingGroup.Security, FluentIcons.Bug),
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", @"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting"], "Disabled"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Disabled"] = Of(0).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Disabled"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "security-remote-assistance",
            Display = Display.Of(LocKey.Setting.SecurityRemoteAssistance.Text, LocKey.SettingGroup.Security, FluentIcons.DesktopCursor),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["fAllowToGetHelp"] = Of(1) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["fAllowToGetHelp"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "security-smart-app-control",
            Display = Display.Of(LocKey.Setting.SecuritySmartAppControl.Text, LocKey.SettingGroup.Security, FluentIcons.ShieldCheckmark, "26.04.01", true),
            Availability = new() { Builds = [BuildRange.Between(22621, int.MaxValue)] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\CI\Policy", "VerifiedAndReputablePolicyState")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.SecuritySmartAppControl.Option0,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["VerifiedAndReputablePolicyState"] = Of(0) },
                },
                new() { Label = LocKey.Setting.SecuritySmartAppControl.Option1, Set = new Dictionary<string, StateValue> { ["VerifiedAndReputablePolicyState"] = Of(1) } },
                new()
                {
                    Label = LocKey.Setting.SecuritySmartAppControl.Option2,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["VerifiedAndReputablePolicyState"] = Of(2).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "security-developer-mode",
            Display = Display.Of(LocKey.Setting.SecurityDeveloperMode.Text, LocKey.SettingGroup.Security, FluentIcons.Braces, "26.04.08", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\AppModelUnlock", "AllowDevelopmentWithoutDevLicense")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["AllowDevelopmentWithoutDevLicense"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AllowDevelopmentWithoutDevLicense"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["AllowDevelopmentWithoutDevLicense"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "security-powershell-execution-policy",
            Display = Display.Of(LocKey.Setting.SecurityPowershellExecutionPolicy.Text, LocKey.SettingGroup.Security, FluentIcons.WindowConsole, "26.04.08", true),
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell", @"HKEY_LOCAL_MACHINE\Software\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell"], "ExecutionPolicy", RegistryValueKind.String),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.SecurityPowershellExecutionPolicy.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ExecutionPolicy"] = Of("Restricted").OrAbsent() },
                },
                new() { Label = LocKey.Setting.SecurityPowershellExecutionPolicy.Option1, Set = new Dictionary<string, StateValue> { ["ExecutionPolicy"] = Of("AllSigned") } },
                new()
                {
                    Label = LocKey.Setting.SecurityPowershellExecutionPolicy.Option2,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["ExecutionPolicy"] = Of("RemoteSigned") },
                },
                new() { Label = LocKey.Setting.SecurityPowershellExecutionPolicy.Option3, Set = new Dictionary<string, StateValue> { ["ExecutionPolicy"] = Of("Unrestricted") } },
                new() { Label = LocKey.Setting.SecurityPowershellExecutionPolicy.Option4, Set = new Dictionary<string, StateValue> { ["ExecutionPolicy"] = Of("Bypass") } },
            ],
        },
        new()
        {
            Id = "security-app-install-source",
            Display = Display.Of(LocKey.Setting.SecurityAppInstallSource.Text, LocKey.SettingGroup.Security, FluentIcons.ShieldCheckmark, "26.11.17"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer", "AicEnabled", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.SecurityAppInstallSource.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["AicEnabled"] = Of("Anywhere").OrAbsent() },
                },
                new() { Label = LocKey.Setting.SecurityAppInstallSource.Option1, Set = new Dictionary<string, StateValue> { ["AicEnabled"] = Of("Recommendations") } },
                new() { Label = LocKey.Setting.SecurityAppInstallSource.Option2, Set = new Dictionary<string, StateValue> { ["AicEnabled"] = Of("PreferStore") } },
                new() { Label = LocKey.Setting.SecurityAppInstallSource.Option3, Set = new Dictionary<string, StateValue> { ["AicEnabled"] = Of("StoreOnly") } },
            ],
        },
        new()
        {
            Id = "privacy-ads-promotional-master",
            Display = Display.Of(LocKey.Setting.PrivacyAdsPromotionalMaster.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.WindowAdOff, crossGroupChildSettings: new Dictionary<string, LocKey>
                {
                    ["privacy-rotating-lock-screen"] = LocKey.Setting.PrivacyAdsPromotionalMaster.ChildSpotlight,
                    ["privacy-lock-screen-overlay"] = LocKey.Setting.PrivacyAdsPromotionalMaster.ChildFunFactsTips,
                    ["privacy-settings-content"] = LocKey.Setting.PrivacyAdsPromotionalMaster.ChildSuggestedContent,
                    ["privacy-timeline-suggestions"] = LocKey.Setting.PrivacyAdsPromotionalMaster.ChildTimelineSuggestions,
                    ["notifications-welcome-experience"] = LocKey.Setting.PrivacyAdsPromotionalMaster.ChildWelcomeExperience,
                    ["notifications-tips-suggestions"] = LocKey.Setting.PrivacyAdsPromotionalMaster.ChildTipsSuggestions,
                    ["notifications-system-pane-suggestions"] = LocKey.Setting.PrivacyAdsPromotionalMaster.ChildNotificationCenterSuggestions,
                    ["start-show-suggestions"] = LocKey.Setting.PrivacyAdsPromotionalMaster.ChildStartSuggestions,
                }),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Winhance\Settings", "AdsPromotionalContentMode")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.PrivacyAdsPromotionalMaster.Option0,
                    Set = new Dictionary<string, StateValue> { ["AdsPromotionalContentMode"] = Of(0) },
                    Controls = new Dictionary<string, LocKey>
                    {
                        ["privacy-content-delivery-allowed"] = LocKey.Common.Enabled,
                        ["privacy-subscribed-content"] = LocKey.Common.Enabled,
                        ["privacy-feature-management"] = LocKey.Common.Enabled,
                        ["privacy-soft-landing"] = LocKey.Common.Enabled,
                        ["privacy-oem-preinstalled-apps"] = LocKey.Common.Enabled,
                        ["privacy-preinstalled-apps"] = LocKey.Common.Enabled,
                        ["privacy-preinstalled-apps-ever"] = LocKey.Common.Enabled,
                        ["privacy-silent-installed-apps"] = LocKey.Common.Enabled,
                        ["privacy-rotating-lock-screen"] = LocKey.Common.Enabled,
                        ["privacy-lock-screen-overlay"] = LocKey.Common.Enabled,
                        ["privacy-settings-content"] = LocKey.Common.Enabled,
                        ["privacy-timeline-suggestions"] = LocKey.Common.Enabled,
                        ["notifications-welcome-experience"] = LocKey.Common.Enabled,
                        ["notifications-tips-suggestions"] = LocKey.Common.Enabled,
                        ["notifications-system-pane-suggestions"] = LocKey.Common.Enabled,
                        ["start-show-suggestions"] = LocKey.Common.Enabled,
                    },
                },
                new()
                {
                    Label = LocKey.Setting.PrivacyAdsPromotionalMaster.Option1,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["AdsPromotionalContentMode"] = Of(1) },
                    Controls = new Dictionary<string, LocKey>
                    {
                        ["privacy-content-delivery-allowed"] = LocKey.Common.Disabled,
                        ["privacy-subscribed-content"] = LocKey.Common.Disabled,
                        ["privacy-feature-management"] = LocKey.Common.Disabled,
                        ["privacy-soft-landing"] = LocKey.Common.Disabled,
                        ["privacy-oem-preinstalled-apps"] = LocKey.Common.Disabled,
                        ["privacy-preinstalled-apps"] = LocKey.Common.Disabled,
                        ["privacy-preinstalled-apps-ever"] = LocKey.Common.Disabled,
                        ["privacy-silent-installed-apps"] = LocKey.Common.Disabled,
                        ["privacy-rotating-lock-screen"] = LocKey.Common.Disabled,
                        ["privacy-lock-screen-overlay"] = LocKey.Common.Disabled,
                        ["privacy-settings-content"] = LocKey.Common.Disabled,
                        ["privacy-timeline-suggestions"] = LocKey.Common.Disabled,
                        ["notifications-welcome-experience"] = LocKey.Common.Disabled,
                        ["notifications-tips-suggestions"] = LocKey.Common.Disabled,
                        ["notifications-system-pane-suggestions"] = LocKey.Common.Disabled,
                        ["start-show-suggestions"] = LocKey.Common.Disabled,
                    },
                },
                new()
                {
                    Label = LocKey.Setting.PrivacyAdsPromotionalMaster.Option2,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["AdsPromotionalContentMode"] = Of(2).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "privacy-content-delivery-allowed",
            Display = Display.Of(LocKey.Setting.PrivacyContentDeliveryAllowed.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.Box),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "ContentDeliveryAllowed")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ContentDeliveryAllowed"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ContentDeliveryAllowed"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-subscribed-content",
            Display = Display.Of(LocKey.Setting.PrivacySubscribedContent.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.BookmarkMultiple),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContentEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SubscribedContentEnabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SubscribedContentEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-feature-management",
            Display = Display.Of(LocKey.Setting.PrivacyFeatureManagement.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.DesktopArrowDown),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "FeatureManagementEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["FeatureManagementEnabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["FeatureManagementEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-soft-landing",
            Display = Display.Of(LocKey.Setting.PrivacySoftLanding.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.Lightbulb),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SoftLandingEnabled"] = Of(1) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["SoftLandingEnabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-oem-preinstalled-apps",
            Display = Display.Of(LocKey.Setting.PrivacyOemPreinstalledApps.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.Box),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "OemPreInstalledAppsEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["OemPreInstalledAppsEnabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["OemPreInstalledAppsEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-preinstalled-apps",
            Display = Display.Of(LocKey.Setting.PrivacyPreinstalledApps.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.AppsAddIn),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["PreInstalledAppsEnabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["PreInstalledAppsEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-preinstalled-apps-ever",
            Display = Display.Of(LocKey.Setting.PrivacyPreinstalledAppsEver.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.ClipboardClock),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEverEnabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["PreInstalledAppsEverEnabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["PreInstalledAppsEverEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-silent-installed-apps",
            Display = Display.Of(LocKey.Setting.PrivacySilentInstalledApps.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.ArrowDownload),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SilentInstalledAppsEnabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SilentInstalledAppsEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-share-suggested-apps",
            Display = Display.Of(LocKey.Setting.PrivacyShareSuggestedApps.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.ShareAndroid, "26.11.17"),
            // The September 2026 update (26100.9445 and 26200.9445) brought this to 24H2 and 25H2.
            Availability = new()
            {
                Builds =
                [
                    new BuildRange(new WinBuild(26100, 9445), new WinBuild(26100, int.MaxValue)),
                    new BuildRange(new WinBuild(26200, 9445), new WinBuild(26200, int.MaxValue)),
                    new BuildRange(new WinBuild(26300), new WinBuild(int.MaxValue, int.MaxValue)),
                ],
            },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CDP", "EnablePromotionalAppsForShare")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["EnablePromotionalAppsForShare"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["EnablePromotionalAppsForShare"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-get-started",
            Display = Display.Of(LocKey.Setting.PrivacyGetStarted.Text, LocKey.SettingGroup.ContentDeliveryAdvertising, FluentIcons.Rocket, "26.11.17"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableGetStarted")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableGetStarted"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["DisableGetStarted"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "privacy-lock-screen",
            Display = Display.Of(LocKey.Setting.PrivacyLockScreen.Text, LocKey.SettingGroup.LockScreen, FluentIcons.LockClosed, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", "DisableLockWorkstation")],
            States =
            [
                new()
                {
                    // Recommended is the Windows default. Disabling this takes Win+L away entirely (#749).
                    // Of(0) is the right write, not a leftover: every clean-install probe in docs/probe-data
                    // has DisableLockWorkstation PRESENT at 0, so writing it restores what Windows ships.
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault, StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["DisableLockWorkstation"] = Of(0) },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["DisableLockWorkstation"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "privacy-rotating-lock-screen",
            Display = Display.Of(LocKey.Setting.PrivacyRotatingLockScreen.Text, LocKey.SettingGroup.LockScreen, FluentIcons.ImageCircle),
            UiParentId = "privacy-lock-screen",
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenEnabled"),
                // Windows reads this as the Spotlight subscription itself: at 0 the lock screen drops to Picture even with
                // RotatingLockScreenEnabled at 1 (#788), so turning Spotlight on must write it back.
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338387Enabled") { ApplyOnly = true },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Links = [new Link("start-recommended-section", LinkKind.Requires, LocKey.Setting.StartRecommendedSection.Option0)],
                    Set = new Dictionary<string, StateValue> { ["RotatingLockScreenEnabled"] = Of(1), ["SubscribedContent-338387Enabled"] = Of(1) },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["RotatingLockScreenEnabled"] = Of(0), ["SubscribedContent-338387Enabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-lock-screen-overlay",
            Display = Display.Of(LocKey.Setting.PrivacyLockScreenOverlay.Text, LocKey.SettingGroup.LockScreen, FluentIcons.Lightbulb),
            UiParentId = "privacy-lock-screen",
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenOverlayEnabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["RotatingLockScreenOverlayEnabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["RotatingLockScreenOverlayEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-show-lock-screen",
            Display = Display.Of(LocKey.Setting.PrivacyShowLockScreen.Text, LocKey.SettingGroup.LockScreen, FluentIcons.LockClosedKey, "26.12.15", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Personalization", "NoLockScreen")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["NoLockScreen"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["NoLockScreen"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["NoLockScreen"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "privacy-advertising-id",
            Display = Display.Of(LocKey.Setting.PrivacyAdvertisingId.Text, LocKey.SettingGroup.General, FluentIcons.WindowAd),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CPSS\Store\AdvertisingInfo", "Value") { ApplyOnly = true },
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo"], "DisabledByGroupPolicy"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Enabled"] = Of(1).OrAbsent(),
                        ["Value"] = Of(1),
                        ["DisabledByGroupPolicy"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Enabled"] = Of(0),
                        ["Value"] = Of(0),
                        ["DisabledByGroupPolicy"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-language-list",
            Display = Display.Of(LocKey.Setting.PrivacyLanguageList.Text, LocKey.SettingGroup.General, FluentIcons.Translate),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International\User Profile", "HttpAcceptLanguageOptOut")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["HttpAcceptLanguageOptOut"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["HttpAcceptLanguageOptOut"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-app-launch-tracking",
            Display = Display.Of(LocKey.Setting.PrivacyAppLaunchTracking.Text, LocKey.SettingGroup.General, FluentIcons.AppsListDetail),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start_TrackProgs"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Start_TrackProgs"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-settings-content",
            Display = Display.Of(LocKey.Setting.PrivacySettingsContent.Text, LocKey.SettingGroup.General, FluentIcons.StarSettings),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338393Enabled"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353694Enabled"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353696Enabled"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Links = [new Link("start-recommended-section", LinkKind.Requires, LocKey.Setting.StartRecommendedSection.Option0)],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["SubscribedContent-338393Enabled"] = Absent,
                        ["SubscribedContent-353694Enabled"] = Absent,
                        ["SubscribedContent-353696Enabled"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["SubscribedContent-338393Enabled"] = Of(0),
                        ["SubscribedContent-353694Enabled"] = Of(0),
                        ["SubscribedContent-353696Enabled"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-settings-home",
            Display = Display.Of(LocKey.Setting.PrivacySettingsHome.Text, LocKey.SettingGroup.General, FluentIcons.Home, "26.10.15", true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { Restart = new RestartProcess("SystemSettings") },
            // The "Settings Page Visibility" policy: one "hide:" list for every hidden page, so only "home" is ours.
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "SettingsPageVisibility", RegistryValueKind.String) { ListItem = "home", ListPrefix = "hide:" },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["SettingsPageVisibility"] = Of(false).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["SettingsPageVisibility"] = Of(true) } },
            ],
        },
        new()
        {
            Id = "privacy-settings-notifications",
            Display = Display.Of(LocKey.Setting.PrivacySettingsNotifications.Text, LocKey.SettingGroup.General, FluentIcons.AlertBadge),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\SystemSettings\AccountNotifications", "EnableAccountNotifications")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["EnableAccountNotifications"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["EnableAccountNotifications"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-speech-recognition",
            Display = Display.Of(LocKey.Setting.PrivacySpeechRecognition.Text, LocKey.SettingGroup.Speech, FluentIcons.MicSync),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted"),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\InputPersonalization", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\InputPersonalization"], "AllowInputPersonalization"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["HasAccepted"] = Of(1), ["AllowInputPersonalization"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["HasAccepted"] = Of(0).OrAbsent(),
                        ["AllowInputPersonalization"] = Absent,
                    },
                    ResetSet = new Dictionary<string, StateValue>
                    {
                        ["HasAccepted"] = Absent,
                        ["AllowInputPersonalization"] = Absent,
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-narrator-online-services",
            Display = Display.Of(LocKey.Setting.PrivacyNarratorOnlineServices.Text, LocKey.SettingGroup.Speech, FluentIcons.CloudWords),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Narrator\NoRoam", "OnlineServicesEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["OnlineServicesEnabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["OnlineServicesEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-narrator-scripting",
            Display = Display.Of(LocKey.Setting.PrivacyNarratorScripting.Text, LocKey.SettingGroup.Speech, FluentIcons.Script),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Narrator\NoRoam", "ScriptingEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ScriptingEnabled"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ScriptingEnabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-inking-typing-dictionary",
            Display = Display.Of(LocKey.Setting.PrivacyInkingTypingDictionary.Text, LocKey.SettingGroup.InkingAndTypingPersonalization, FluentIcons.BookDefault),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CPSS\Store\InkingAndTypingPersonalization", "Value") { Overrides = true },
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection") { ApplyOnly = true },
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts") { ApplyOnly = true },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Value"] = Of(1),
                        ["AcceptedPrivacyPolicy"] = Of(1),
                        ["RestrictImplicitTextCollection"] = Of(0),
                        ["HarvestContacts"] = Of(1),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Value"] = Of(0),
                        ["AcceptedPrivacyPolicy"] = Of(0),
                        ["RestrictImplicitTextCollection"] = Of(1),
                        ["HarvestContacts"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-diagnostics",
            Display = Display.Of(LocKey.Setting.PrivacyDiagnostics.Text, LocKey.SettingGroup.DiagnosticsFeedback, FluentIcons.PulseSquare),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack", "ShowedToastAtLevel"),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\DataCollection", @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DataCollection"], "AllowTelemetry"),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection"], "MaxTelemetryAllowed") { ApplyOnly = true },
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\AppCompat", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\AppCompat"], "AITEnable"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ShowedToastAtLevel"] = Of(3).OrAbsent(),
                        ["AllowTelemetry"] = Of(3),
                        ["MaxTelemetryAllowed"] = Of(3),
                        ["AITEnable"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ShowedToastAtLevel"] = Of(1).OrAbsent(),
                        ["AllowTelemetry"] = OneOf(1, 0),
                        ["MaxTelemetryAllowed"] = OneOf(1, 0),
                        ["AITEnable"] = Of(0).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-improve-inking-typing",
            Display = Display.Of(LocKey.Setting.PrivacyImproveInkingTyping.Text, LocKey.SettingGroup.DiagnosticsFeedback, FluentIcons.PenSparkle),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Input\TIPC", "Enabled"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CPSS\Store\ImproveInkingAndTyping", "Value"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Links = [new Link("privacy-diagnostics", LinkKind.Requires, LocKey.Common.Enabled)],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Enabled"] = Of(1).OrAbsent(),
                        ["Value"] = Of(1).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Enabled"] = Of(0),
                        ["Value"] = Of(0).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-tailored-experiences",
            Display = Display.Of(LocKey.Setting.PrivacyTailoredExperiences.Text, LocKey.SettingGroup.DiagnosticsFeedback, FluentIcons.PersonSettings),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled"),
                new RegTarget([@"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\CloudContent", @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows\CloudContent"], "DisableTailoredExperiencesWithDiagnosticData"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["TailoredExperiencesWithDiagnosticDataEnabled"] = OneOf(1, 2),
                        ["DisableTailoredExperiencesWithDiagnosticData"] = Of(0).OrAbsent(),
                    },
                    ResetSet = new Dictionary<string, StateValue> { ["DisableTailoredExperiencesWithDiagnosticData"] = Absent },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["TailoredExperiencesWithDiagnosticDataEnabled"] = Of(0),
                        ["DisableTailoredExperiencesWithDiagnosticData"] = Absent,
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-feedback-frequency",
            Display = Display.Of(LocKey.Setting.PrivacyFeedbackFrequency.Text, LocKey.SettingGroup.DiagnosticsFeedback, FluentIcons.PersonFeedback),
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\DataCollection", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DataCollection"], "DoNotShowFeedbackNotifications"),
                new RegTarget(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["DoNotShowFeedbackNotifications"] = Absent,
                        ["NumberOfSIUFInPeriod"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["DoNotShowFeedbackNotifications"] = Of(1),
                        ["NumberOfSIUFInPeriod"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-activity-history",
            Display = Display.Of(LocKey.Setting.PrivacyActivityHistory.Text, LocKey.SettingGroup.ActivityHistory, FluentIcons.Timeline),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\System", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\System"], "PublishUserActivities"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["PublishUserActivities"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["PublishUserActivities"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-timeline-suggestions",
            Display = Display.Of(LocKey.Setting.PrivacyTimelineSuggestions.Text, LocKey.SettingGroup.ActivityHistory, FluentIcons.Timeline),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353698Enabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SubscribedContent-353698Enabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SubscribedContent-353698Enabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-search-history",
            Display = Display.Of(LocKey.Setting.PrivacySearchHistory.Text, LocKey.SettingGroup.SearchPermissions, FluentIcons.SearchVisual),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["IsDeviceSearchHistoryEnabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsDeviceSearchHistoryEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-search-highlights",
            Display = Display.Of(LocKey.Setting.PrivacySearchHighlights.Text, LocKey.SettingGroup.SearchPermissions, FluentIcons.SearchSparkle),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["IsDynamicSearchBoxEnabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsDynamicSearchBoxEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-search-store-suggestions",
            Display = Display.Of(LocKey.Setting.PrivacySearchStoreSuggestions.Text, LocKey.SettingGroup.SearchPermissions, FluentIcons.StoreMicrosoft, "26.11.17"),
            // The September 2026 update (26100.9445 and 26200.9445) brought this to 24H2 and 25H2.
            Availability = new()
            {
                Builds =
                [
                    new BuildRange(new WinBuild(26100, 9445), new WinBuild(26100, int.MaxValue)),
                    new BuildRange(new WinBuild(26200, 9445), new WinBuild(26200, int.MaxValue)),
                    new BuildRange(new WinBuild(26300), new WinBuild(int.MaxValue, int.MaxValue)),
                ],
            },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsStoreSuggestionsEnabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["IsStoreSuggestionsEnabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsStoreSuggestionsEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-search-msa-cloud",
            Display = Display.Of(LocKey.Setting.PrivacySearchMsaCloud.Text, LocKey.SettingGroup.SearchPermissions, FluentIcons.GlobeSearch),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsMSACloudSearchEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["IsMSACloudSearchEnabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsMSACloudSearchEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-search-aad-cloud",
            Display = Display.Of(LocKey.Setting.PrivacySearchAadCloud.Text, LocKey.SettingGroup.SearchPermissions, FluentIcons.BriefcaseSearch),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsAADCloudSearchEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["IsAADCloudSearchEnabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsAADCloudSearchEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-allow-cortana",
            Display = Display.Of(LocKey.Setting.PrivacyAllowCortana.Text, LocKey.SettingGroup.SearchPermissions, FluentIcons.BotSparkle),
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Windows Search", @"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\Windows Search"], "AllowCortana"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AllowCortana"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["AllowCortana"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-location-services",
            Display = Display.Of(LocKey.Setting.PrivacyLocationServices.Text, LocKey.SettingGroup.AppPermissions, FluentIcons.Location),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", RegistryValueKind.String),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors"], "DisableLocation"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Value"] = Of("Allow").OrAbsent(),
                        ["DisableLocation"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Value"] = Of("Deny"),
                        ["DisableLocation"] = Absent,
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-camera-access",
            Display = Display.Of(LocKey.Setting.PrivacyCameraAccess.Text, LocKey.SettingGroup.AppPermissions, FluentIcons.Camera, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam", "Value", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Value"] = Of("Allow").OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["Value"] = Of("Deny") } },
            ],
        },
        new()
        {
            Id = "privacy-microphone-access",
            Display = Display.Of(LocKey.Setting.PrivacyMicrophoneAccess.Text, LocKey.SettingGroup.AppPermissions, FluentIcons.Mic, preference: true),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone", "Value", RegistryValueKind.String),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Value"] = Of("Allow").OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["Value"] = Of("Deny") } },
            ],
        },
        new()
        {
            Id = "privacy-account-info-access",
            Display = Display.Of(LocKey.Setting.PrivacyAccountInfoAccess.Text, LocKey.SettingGroup.AppPermissions, FluentIcons.PersonInfo),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\userAccountInformation", "Value", RegistryValueKind.String),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Value"] = Of("Allow").OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Value"] = Of("Deny") } },
            ],
        },
        new()
        {
            Id = "privacy-app-diagnostic-access",
            Display = Display.Of(LocKey.Setting.PrivacyAppDiagnosticAccess.Text, LocKey.SettingGroup.AppPermissions, FluentIcons.Stethoscope),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\appDiagnostics", "Value", RegistryValueKind.String),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Value"] = Of("Allow").OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Value"] = Of("Deny") } },
            ],
        },
        new()
        {
            Id = "privacy-onedrive-auto-backup",
            Display = Display.Of(LocKey.Setting.PrivacyOnedriveAutoBackup.Text, LocKey.SettingGroup.AppPermissions, FluentIcons.CloudOff, preference: true),
            Targets = [new RegTarget([@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\OneDrive", @"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\OneDrive"], "KFMBlockOptIn")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["KFMBlockOptIn"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["KFMBlockOptIn"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "privacy-turn-off-copilot",
            Display = Display.Of(LocKey.Setting.PrivacyTurnOffCopilot.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.Bot, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\WindowsCopilot", @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows\WindowsCopilot"], "TurnOffWindowsCopilot"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["TurnOffWindowsCopilot"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["TurnOffWindowsCopilot"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-ai-data-analysis",
            Display = Display.Of(LocKey.Setting.PrivacyDisableAiDataAnalysis.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.BrainCircuit, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableAIDataAnalysis"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableAIDataAnalysis"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-block-recall-enablement",
            Display = Display.Of(LocKey.Setting.PrivacyBlockRecallEnablement.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.DismissCircle, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AllowRecallEnablement"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AllowRecallEnablement"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-recall-snapshots",
            Display = Display.Of(LocKey.Setting.PrivacyDisableRecallSnapshots.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.CameraOff, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "TurnOffSavingSnapshots")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["TurnOffSavingSnapshots"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["TurnOffSavingSnapshots"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-click-to-do",
            Display = Display.Of(LocKey.Setting.PrivacyDisableClickToDo.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.CursorClick, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableClickToDo"] = Of(0).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["DisableClickToDo"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "privacy-disable-settings-agent",
            Display = Display.Of(LocKey.Setting.PrivacyDisableSettingsAgent.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.SettingsChat, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableSettingsAgent")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableSettingsAgent"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableSettingsAgent"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-agent-connectors",
            Display = Display.Of(LocKey.Setting.PrivacyDisableAgentConnectors.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.Connector, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAgentConnectors")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableAgentConnectors"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableAgentConnectors"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-agent-workspaces",
            Display = Display.Of(LocKey.Setting.PrivacyDisableAgentWorkspaces.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.Desktop, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAgentWorkspaces")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableAgentWorkspaces"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableAgentWorkspaces"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-remote-agent-connectors",
            Display = Display.Of(LocKey.Setting.PrivacyDisableRemoteAgentConnectors.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.PlugDisconnected, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableRemoteAgentConnectors")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DisableRemoteAgentConnectors"] = Of(0).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableRemoteAgentConnectors"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-copilot-hardware-key",
            Display = Display.Of(LocKey.Setting.PrivacyDisableCopilotHardwareKey.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.Keyboard, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\CopilotKey", "SetCopilotHardwareKey", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SetCopilotHardwareKey"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SetCopilotHardwareKey"] = Of("") },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-copilot-runtime",
            Display = Display.Of(LocKey.Setting.PrivacyDisableCopilotRuntime.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.Bot, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowCopilotRuntime")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AllowCopilotRuntime"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AllowCopilotRuntime"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-copilot-unavailable",
            Display = Display.Of(LocKey.Setting.PrivacyCopilotUnavailable.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.Bot, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Copilot", "IsCopilotAvailable")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["IsCopilotAvailable"] = Absent },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsCopilotAvailable"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-bing-chat",
            Display = Display.Of(LocKey.Setting.PrivacyDisableBingChat.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.ChatDismiss, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Copilot\BingChat", "IsUserEligible")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["IsUserEligible"] = Absent },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsUserEligible"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-deny-generative-ai-access",
            Display = Display.Of(LocKey.Setting.PrivacyDenyGenerativeAiAccess.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.ShieldLock, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\generativeAI", "Value", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessGenerativeAI"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Value"] = Of("Allow").OrAbsent(),
                        ["LetAppsAccessGenerativeAI"] = Of(0).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Value"] = Of("Deny"),
                        ["LetAppsAccessGenerativeAI"] = Of(2),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-deny-system-ai-models",
            Display = Display.Of(LocKey.Setting.PrivacyDenySystemAiModels.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.ShieldLock, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\systemAIModels", "Value", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessSystemAIModels"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\systemAIModels", "RecordUsageData"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Value"] = Of("Allow").OrAbsent(),
                        ["LetAppsAccessSystemAIModels"] = Of(0).OrAbsent(),
                        ["RecordUsageData"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Value"] = Of("Deny"),
                        ["LetAppsAccessSystemAIModels"] = Of(2),
                        ["RecordUsageData"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-deny-copilot-microphone",
            Display = Display.Of(LocKey.Setting.PrivacyDenyCopilotMicrophone.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.MicOff, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\Microsoft.Copilot_8wekyb3d8bbwe", @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\Microsoft.MicrosoftOfficeHub_8wekyb3d8bbwe"], "Value", RegistryValueKind.String),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Value"] = OneOf("Allow", "Prompt").OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Value"] = Of("Deny") } },
            ],
        },
        new()
        {
            Id = "privacy-disable-paint-ai-image-creator",
            Display = Display.Of(LocKey.Setting.PrivacyDisablePaintAiImageCreator.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.ImageOff, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Paint", "DisableImageCreator")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableImageCreator"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableImageCreator"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-paint-ai-cocreator",
            Display = Display.Of(LocKey.Setting.PrivacyDisablePaintAiCocreator.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.Color, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Paint", "DisableCocreator")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableCocreator"] = Of(0).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["DisableCocreator"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "privacy-notepad-ai-features",
            Display = Display.Of(LocKey.Setting.PrivacyNotepadAiFeatures.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.NotepadEdit, "26.09.30"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableAIFeatures"] = Of(0).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["DisableAIFeatures"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "privacy-disable-paint-generative-fill",
            Display = Display.Of(LocKey.Setting.PrivacyDisablePaintGenerativeFill.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.PaintBucket, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Paint", "DisableGenerativeFill")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableGenerativeFill"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableGenerativeFill"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-paint-generative-erase",
            Display = Display.Of(LocKey.Setting.PrivacyDisablePaintGenerativeErase.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.Eraser, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Paint", "DisableGenerativeErase")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableGenerativeErase"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableGenerativeErase"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-paint-remove-background",
            Display = Display.Of(LocKey.Setting.PrivacyDisablePaintRemoveBackground.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.ImageDismiss, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Paint", "DisableRemoveBackground")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableRemoveBackground"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableRemoveBackground"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-disable-input-insights",
            Display = Display.Of(LocKey.Setting.PrivacyDisableInputInsights.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.KeyboardOff, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\input\Settings", "InsightsEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["InsightsEnabled"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["InsightsEnabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-disable-copilot-nudges",
            Display = Display.Of(LocKey.Setting.PrivacyDisableCopilotNudges.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.AlertOff, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotNudges")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowCopilotNudges"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowCopilotNudges"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-disable-consumer-ai-content",
            Display = Display.Of(LocKey.Setting.PrivacyDisableConsumerAiContent.Text, LocKey.SettingGroup.WindowsAI, FluentIcons.PersonProhibited, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableConsumerAccountStateContent")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DisableConsumerAccountStateContent"] = Of(0).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableConsumerAccountStateContent"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-copilot-cdp-page-context",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeCopilotCdpPageContext.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.GlobeProhibited, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "CopilotCDPPageContext")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["CopilotCDPPageContext"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["CopilotCDPPageContext"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-copilot-page-context",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeCopilotPageContext.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.Eye, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "CopilotPageContext")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["CopilotPageContext"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["CopilotPageContext"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-edge-copilot-sidebar",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeCopilotSidebar.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.PanelRight, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "HubsSidebarEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["HubsSidebarEnabled"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["HubsSidebarEnabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-edge-entra-copilot",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeEntraCopilot.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.ShieldDismiss, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "EdgeEntraCopilotPageContext")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["EdgeEntraCopilotPageContext"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["EdgeEntraCopilotPageContext"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-m365-copilot-icon",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeM365CopilotIcon.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.ChatOff, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "Microsoft365CopilotChatIconEnabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Microsoft365CopilotChatIconEnabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Microsoft365CopilotChatIconEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-ai-history-search",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeAiHistorySearch.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.History, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "EdgeHistoryAISearchEnabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["EdgeHistoryAISearchEnabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["EdgeHistoryAISearchEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-inline-compose",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeInlineCompose.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.PenOff, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "ComposeInlineEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ComposeInlineEnabled"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ComposeInlineEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-local-ai-model",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeLocalAiModel.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.BrainCircuit, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "GenAILocalFoundationalModelSettings")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["GenAILocalFoundationalModelSettings"] = Of(0).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["GenAILocalFoundationalModelSettings"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-builtin-ai-apis",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeBuiltinAiApis.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.Braces, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "BuiltInAIAPIsEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["BuiltInAIAPIsEnabled"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["BuiltInAIAPIsEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-ai-themes",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeAiThemes.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.Color, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "AIGenThemesEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AIGenThemesEnabled"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["AIGenThemesEnabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-edge-devtools-ai",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeDevtoolsAi.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.WindowDevTools, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "DevToolsGenAiSettings")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DevToolsGenAiSettings"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DevToolsGenAiSettings"] = Of(2) },
                },
            ],
        },
        new()
        {
            Id = "privacy-edge-share-history-copilot",
            Display = Display.Of(LocKey.Setting.PrivacyEdgeShareHistoryCopilot.Text, LocKey.SettingGroup.MicrosoftEdgeAI, FluentIcons.ChatHistory, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "ShareBrowsingHistoryWithCopilotSearchAllowed")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ShareBrowsingHistoryWithCopilotSearchAllowed"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShareBrowsingHistoryWithCopilotSearchAllowed"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-office-ai-training",
            Display = Display.Of(LocKey.Setting.PrivacyOfficeAiTraining.Text, LocKey.SettingGroup.MicrosoftOfficeAI, FluentIcons.HatGraduation, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Policies\Microsoft\office\16.0\common\ai\training", "optionalconnectedexperiencesenabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["optionalconnectedexperiencesenabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["optionalconnectedexperiencesenabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "privacy-office-connected-services",
            Display = Display.Of(LocKey.Setting.PrivacyOfficeConnectedServices.Text, LocKey.SettingGroup.MicrosoftOfficeAI, FluentIcons.CloudOff, "26.04.10"),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Policies\Microsoft\office\16.0\common\privacy", "controllerconnectedservicesenabled"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Policies\Microsoft\office\16.0\common\privacy", "usercontentdisabled"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["controllerconnectedservicesenabled"] = Of(0).OrAbsent(),
                        ["usercontentdisabled"] = Of(0).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["controllerconnectedservicesenabled"] = Of(2),
                        ["usercontentdisabled"] = Of(2),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-word-copilot",
            Display = Display.Of(LocKey.Setting.PrivacyWordCopilot.Text, LocKey.SettingGroup.MicrosoftOfficeAI, FluentIcons.DocumentWord, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Office\16.0\Word\Options", "EnableCopilot")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["EnableCopilot"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["EnableCopilot"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-excel-copilot",
            Display = Display.Of(LocKey.Setting.PrivacyExcelCopilot.Text, LocKey.SettingGroup.MicrosoftOfficeAI, FluentIcons.DocumentTable, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Office\16.0\Excel\Options", "EnableCopilot")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["EnableCopilot"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["EnableCopilot"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "privacy-onenote-copilot",
            Display = Display.Of(LocKey.Setting.PrivacyOnenoteCopilot.Text, LocKey.SettingGroup.MicrosoftOfficeAI, FluentIcons.Notebook, "26.04.10"),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Office\16.0\OneNote\Options\Other", "EnableCopilot"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Office\16.0\OneNote\Options\Other", "EnableCopilotNotebooks"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Office\16.0\OneNote\Options\Other", "EnableCopilotSkittle"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["EnableCopilot"] = Absent,
                        ["EnableCopilotNotebooks"] = Absent,
                        ["EnableCopilotSkittle"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["EnableCopilot"] = Of(0),
                        ["EnableCopilotNotebooks"] = Of(0),
                        ["EnableCopilotSkittle"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "privacy-office-content-safety-ai",
            Display = Display.Of(LocKey.Setting.PrivacyOfficeContentSafetyAi.Text, LocKey.SettingGroup.MicrosoftOfficeAI, FluentIcons.ShieldCheckmark, "26.04.10"),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Policies\Microsoft\office\16.0\common\ai", "contentsafetyserviceenabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["contentsafetyserviceenabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["contentsafetyserviceenabled"] = Of(0) },
                },
            ],
        },
    ];
}
