using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Optimize.Catalogs;

public static class UpdateOptimizationsCatalog
{
    public const string FeatureId = FeatureIds.Update;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "updates-policy-mode",
            // Detection is not registry-expressible (Disabled and Paused both write NoAutoUpdate=1/AUOptions=1, and
            // Disabled is enforced by a filesystem DLL rename), so a custom detector ranks them. Labels must equal the
            // States below.
            Detector = new UpdatePolicyDetector(
                LocKey.Setting.UpdatesPolicyMode.Option0,
                LocKey.Setting.UpdatesPolicyMode.Option1,
                LocKey.Setting.UpdatesPolicyMode.Option2,
                LocKey.Setting.UpdatesPolicyMode.Option3,
                LocKey.Setting.UpdatesPolicyMode.Option4),
            Display = Display.Of(LocKey.Setting.UpdatesPolicyMode.Text, LocKey.SettingGroup.UpdatePolicy, FluentIcons.DocumentMultipleSync, preference: true),
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"], "NoAutoUpdate"),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"], "AUOptions"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "BranchReadinessLevel"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "DeferFeatureUpdates"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "DeferFeatureUpdatesPeriodInDays"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "DeferQualityUpdates"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "DeferQualityUpdatesPeriodInDays"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseFeatureUpdatesStartTime", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseFeatureUpdatesEndTime", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseQualityUpdatesStartTime", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseQualityUpdatesEndTime", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesStartTime", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesExpiryTime", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PausedQualityDate", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PausedFeatureDate", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "FlightSettingsMaxPauseDays"),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"], "NoAUShutdownOption"),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"], "AlwaysAutoRebootAtScheduledTime"),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"], "AutoInstallMinorUpdates"),
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"], "UseWUServer"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PausedFeatureStatus"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PausedQualityStatus"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.UpdatesPolicyMode.Option0,
                    Tooltip = LocKey.Setting.UpdatesPolicyMode.OptionTooltip0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NoAutoUpdate"] = Absent,
                        ["AUOptions"] = Absent,
                        ["BranchReadinessLevel"] = Absent,
                        ["DeferFeatureUpdates"] = Absent,
                        ["DeferFeatureUpdatesPeriodInDays"] = Absent,
                        ["DeferQualityUpdates"] = Absent,
                        ["DeferQualityUpdatesPeriodInDays"] = Absent,
                        ["PauseFeatureUpdatesStartTime"] = Absent,
                        ["PauseFeatureUpdatesEndTime"] = Absent,
                        ["PauseQualityUpdatesStartTime"] = Absent,
                        ["PauseQualityUpdatesEndTime"] = Absent,
                        ["PauseUpdatesStartTime"] = Absent,
                        ["PauseUpdatesExpiryTime"] = Absent,
                        ["PausedQualityDate"] = Absent,
                        ["PausedFeatureDate"] = Absent,
                        ["FlightSettingsMaxPauseDays"] = Absent,
                        ["NoAUShutdownOption"] = Absent,
                        ["AlwaysAutoRebootAtScheduledTime"] = Absent,
                        ["AutoInstallMinorUpdates"] = Absent,
                        ["UseWUServer"] = Absent,
                        ["PausedFeatureStatus"] = Absent,
                        ["PausedQualityStatus"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Setting.UpdatesPolicyMode.Option1,
                    Tooltip = LocKey.Setting.UpdatesPolicyMode.OptionTooltip1,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NoAutoUpdate"] = Absent,
                        ["AUOptions"] = Of(2),
                        ["BranchReadinessLevel"] = Of(20),
                        ["DeferFeatureUpdates"] = Of(1),
                        ["DeferFeatureUpdatesPeriodInDays"] = Of(365),
                        ["DeferQualityUpdates"] = Of(1),
                        ["DeferQualityUpdatesPeriodInDays"] = Of(7),
                        ["PauseFeatureUpdatesStartTime"] = Absent,
                        ["PauseFeatureUpdatesEndTime"] = Absent,
                        ["PauseQualityUpdatesStartTime"] = Absent,
                        ["PauseQualityUpdatesEndTime"] = Absent,
                        ["PauseUpdatesStartTime"] = Absent,
                        ["PauseUpdatesExpiryTime"] = Absent,
                        ["PausedQualityDate"] = Absent,
                        ["PausedFeatureDate"] = Absent,
                        ["FlightSettingsMaxPauseDays"] = Absent,
                        ["NoAUShutdownOption"] = Absent,
                        ["AlwaysAutoRebootAtScheduledTime"] = Absent,
                        ["AutoInstallMinorUpdates"] = Absent,
                        ["UseWUServer"] = Absent,
                        ["PausedFeatureStatus"] = Absent,
                        ["PausedQualityStatus"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Setting.UpdatesPolicyMode.Option2,
                    Tooltip = LocKey.Setting.UpdatesPolicyMode.OptionTooltip2,
                    RiskWarning = LocKey.Setting.UpdatesPolicyMode.OptionWarning2,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NoAutoUpdate"] = Of(1),
                        ["AUOptions"] = Of(1),
                        ["BranchReadinessLevel"] = Absent,
                        ["DeferFeatureUpdates"] = Absent,
                        ["DeferFeatureUpdatesPeriodInDays"] = Absent,
                        ["DeferQualityUpdates"] = Absent,
                        ["DeferQualityUpdatesPeriodInDays"] = Absent,
                        ["PauseFeatureUpdatesStartTime"] = Of("2025-01-01T00:00:00Z"),
                        ["PauseFeatureUpdatesEndTime"] = Of("2051-12-31T00:00:00Z"),
                        ["PauseQualityUpdatesStartTime"] = Of("2025-01-01T00:00:00Z"),
                        ["PauseQualityUpdatesEndTime"] = Of("2051-12-31T00:00:00Z"),
                        ["PauseUpdatesStartTime"] = Of("2025-01-01T00:00:00Z"),
                        ["PauseUpdatesExpiryTime"] = Of("2051-12-31T00:00:00Z"),
                        ["PausedQualityDate"] = Of("2025-01-01T00:00:00Z"),
                        ["PausedFeatureDate"] = Of("2025-01-01T00:00:00Z"),
                        ["FlightSettingsMaxPauseDays"] = Of(10023),
                        ["NoAUShutdownOption"] = Of(1),
                        ["AlwaysAutoRebootAtScheduledTime"] = Of(0),
                        ["AutoInstallMinorUpdates"] = Of(0),
                        ["UseWUServer"] = Of(0),
                        ["PausedFeatureStatus"] = Of(1),
                        ["PausedQualityStatus"] = Of(1),
                    },
                },
                new()
                {
                    Label = LocKey.Setting.UpdatesPolicyMode.Option3,
                    Tooltip = LocKey.Setting.UpdatesPolicyMode.OptionTooltip3,
                    RiskWarning = LocKey.Setting.UpdatesPolicyMode.OptionWarning3,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NoAutoUpdate"] = Of(1),
                        ["AUOptions"] = Of(1),
                        ["BranchReadinessLevel"] = Absent,
                        ["DeferFeatureUpdates"] = Absent,
                        ["DeferFeatureUpdatesPeriodInDays"] = Absent,
                        ["DeferQualityUpdates"] = Absent,
                        ["DeferQualityUpdatesPeriodInDays"] = Absent,
                        ["PauseFeatureUpdatesStartTime"] = Absent,
                        ["PauseFeatureUpdatesEndTime"] = Absent,
                        ["PauseQualityUpdatesStartTime"] = Absent,
                        ["PauseQualityUpdatesEndTime"] = Absent,
                        ["PauseUpdatesStartTime"] = Absent,
                        ["PauseUpdatesExpiryTime"] = Absent,
                        ["PausedQualityDate"] = Absent,
                        ["PausedFeatureDate"] = Absent,
                        ["FlightSettingsMaxPauseDays"] = Absent,
                        ["NoAUShutdownOption"] = Absent,
                        ["AlwaysAutoRebootAtScheduledTime"] = Absent,
                        ["AutoInstallMinorUpdates"] = Absent,
                        ["UseWUServer"] = Of(0),
                        ["PausedFeatureStatus"] = Absent,
                        ["PausedQualityStatus"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Setting.UpdatesPolicyMode.Option4,
                    Tooltip = LocKey.Setting.UpdatesPolicyMode.OptionTooltip4,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NoAutoUpdate"] = Absent,
                        ["AUOptions"] = Of(2),
                        ["BranchReadinessLevel"] = Absent,
                        ["DeferFeatureUpdates"] = Absent,
                        ["DeferFeatureUpdatesPeriodInDays"] = Absent,
                        ["DeferQualityUpdates"] = Absent,
                        ["DeferQualityUpdatesPeriodInDays"] = Absent,
                        ["PauseFeatureUpdatesStartTime"] = Absent,
                        ["PauseFeatureUpdatesEndTime"] = Absent,
                        ["PauseQualityUpdatesStartTime"] = Absent,
                        ["PauseQualityUpdatesEndTime"] = Absent,
                        ["PauseUpdatesStartTime"] = Absent,
                        ["PauseUpdatesExpiryTime"] = Absent,
                        ["PausedQualityDate"] = Absent,
                        ["PausedFeatureDate"] = Absent,
                        ["FlightSettingsMaxPauseDays"] = Absent,
                        ["NoAUShutdownOption"] = Absent,
                        ["AlwaysAutoRebootAtScheduledTime"] = Absent,
                        ["AutoInstallMinorUpdates"] = Absent,
                        ["UseWUServer"] = Absent,
                        ["PausedFeatureStatus"] = Absent,
                        ["PausedQualityStatus"] = Absent,
                    },
                },
            ],
        },
        new()
        {
            Id = "updates-delivery-optimization",
            Display = Display.Of(LocKey.Setting.UpdatesDeliveryOptimization.Text, LocKey.SettingGroup.DeliveryStore, FluentIcons.ShareAndroid),
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization"], "DODownloadMode"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.UpdatesDeliveryOptimization.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DODownloadMode"] = Absent },
                },
                new() { Label = LocKey.Setting.UpdatesDeliveryOptimization.Option1, Set = new Dictionary<string, StateValue> { ["DODownloadMode"] = Of(1) } },
                new() { Label = LocKey.Setting.UpdatesDeliveryOptimization.Option2, Set = new Dictionary<string, StateValue> { ["DODownloadMode"] = Of(3) } },
                new() { Label = LocKey.ServiceOption.Disabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["DODownloadMode"] = Of(99) } },
            ],
        },
        new()
        {
            Id = "updates-store-auto-download",
            Display = Display.Of(LocKey.Setting.UpdatesStoreAutoDownload.Text, LocKey.SettingGroup.DeliveryStore, FluentIcons.StoreMicrosoft),
            Targets = [new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\WindowsStore", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\WindowsStore"], "AutoDownload")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AutoDownload"] = Of(4).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["AutoDownload"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "updates-latest-updates",
            Display = Display.Of(LocKey.Setting.UpdatesLatestUpdates.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.Megaphone),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "IsContinuousInnovationOptedIn")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["IsContinuousInnovationOptedIn"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsContinuousInnovationOptedIn"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "updates-other-products",
            Display = Display.Of(LocKey.Setting.UpdatesOtherProducts.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.ArrowSync, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\WindowsUpdate\UX\Settings", "AllowMUUpdateService")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["AllowMUUpdateService"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AllowMUUpdateService"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["AllowMUUpdateService"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "updates-restart-asap",
            Display = Display.Of(LocKey.Setting.UpdatesRestartAsap.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.ArrowClockwise),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\WindowsUpdate\UX\Settings", "IsExpedited")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["IsExpedited"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IsExpedited"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "updates-restart-options",
            Display = Display.Of(LocKey.Setting.UpdatesRestartOptions.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.ArrowSyncOff),
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"], "NoAutoRebootWithLoggedOnUsers"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["NoAutoRebootWithLoggedOnUsers"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["NoAutoRebootWithLoggedOnUsers"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "updates-notification-level",
            Display = Display.Of(LocKey.Setting.UpdatesNotificationLevel.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.Alert, preference: true),
            // "Display options for update notifications" (WindowsUpdate.admx) writes THREE values and the names
            // are not interchangeable: the <policy> element's own valueName is the 0/1 enabled FLAG, the <enum>
            // child carries the 0/1/2 LEVEL, and the <boolean> child is the active-hours box. Writing the level
            // into the flag yields a policy that reads as configured and suppresses nothing. class="Machine", so
            // HKLM only; the HKCU copy older builds wrote is kept purely so we can delete it again.
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "SetUpdateNotificationLevel"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "UpdateNotificationLevel"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "NoUpdateNotificationsDuringActiveHours") { ApplyOnly = true },
                new RegTarget("LegacyHkcuNotificationLevel", [@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"], "SetUpdateNotificationLevel") { ApplyOnly = true },
            ],
            // No IsFallback: a machine still carrying the old malformed SetUpdateNotificationLevel=2 matches no
            // state and honestly reads Custom; a fallback would claim it sits at the Windows default. Every state
            // must carry an entry for EVERY target - a missing key is silently skipped by the detection engine and
            // produces a false match, and nothing gates that.
            States =
            [
                new()
                {
                    Label = LocKey.Setting.UpdatesNotificationLevel.Option0,
                    Roles = [StateRole.WindowsDefault, StateRole.Recommended],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["SetUpdateNotificationLevel"] = Absent,
                        ["UpdateNotificationLevel"] = Absent,
                        ["NoUpdateNotificationsDuringActiveHours"] = Absent,
                        ["LegacyHkcuNotificationLevel"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Setting.UpdatesNotificationLevel.Option1,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["SetUpdateNotificationLevel"] = Of(1),
                        ["UpdateNotificationLevel"] = Of(1),
                        ["NoUpdateNotificationsDuringActiveHours"] = Of(0).OrAbsent(),
                        ["LegacyHkcuNotificationLevel"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Setting.UpdatesNotificationLevel.Option2,
                    RiskWarning = LocKey.Setting.UpdatesNotificationLevel.OptionWarning2,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["SetUpdateNotificationLevel"] = Of(1),
                        ["UpdateNotificationLevel"] = Of(2),
                        ["NoUpdateNotificationsDuringActiveHours"] = Of(0).OrAbsent(),
                        ["LegacyHkcuNotificationLevel"] = Absent,
                    },
                },
            ],
        },
        new()
        {
            Id = "updates-restart-notification",
            Display = Display.Of(LocKey.Setting.UpdatesRestartNotification.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.ArrowCounterclockwiseInfo, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\WindowsUpdate\UX\Settings", "RestartNotificationsAllowed2")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["RestartNotificationsAllowed2"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["RestartNotificationsAllowed2"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["RestartNotificationsAllowed2"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "updates-metered-connection",
            Display = Display.Of(LocKey.Setting.UpdatesMeteredConnection.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.DataUsage),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "AllowAutoWindowsUpdateDownloadOverMeteredNetwork")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["AllowAutoWindowsUpdateDownloadOverMeteredNetwork"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AllowAutoWindowsUpdateDownloadOverMeteredNetwork"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "updates-driver-controls",
            Display = Display.Of(LocKey.Setting.UpdatesDriverControls.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.BoxDismiss, preference: true),
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"], "ExcludeWUDriversInQualityUpdate"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ExcludeWUDriversInQualityUpdate"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ExcludeWUDriversInQualityUpdate"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "updates-driver-coinstallers",
            Display = Display.Of(LocKey.Setting.UpdatesDriverCoinstallers.Text, LocKey.SettingGroup.UpdateBehavior, FluentIcons.BoxDismiss, "25.04.08", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer", "DisableCoInstallers")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DisableCoInstallers"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableCoInstallers"] = Of(1) },
                },
            ],
        },
    ];
}
