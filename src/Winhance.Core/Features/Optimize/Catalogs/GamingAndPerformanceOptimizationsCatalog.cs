using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Optimize.Catalogs;

public static class GamingAndPerformanceOptimizationsCatalog
{
    public const string FeatureId = FeatureIds.GamingPerformance;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "gaming-game-mode",
            Display = Display.Of(LocKey.Setting.GamingGameMode.Text, icon: FluentIcons.TopSpeed),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["AutoGameModeEnabled"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["AutoGameModeEnabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "gaming-performance-explorer-mouse-precision",
            Display = Display.Of(LocKey.Setting.GamingPerformanceExplorerMousePrecision.Text, icon: FluentIcons.Cursor, preference: true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Mouse", "MouseSpeed", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["MouseSpeed"] = Of("1") } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["MouseSpeed"] = Of("0") } },
            ],
        },
        new()
        {
            Id = "gaming-performance-mouse-hover-time",
            Display = Display.Of(LocKey.Setting.GamingPerformanceMouseHoverTime.Text, icon: FluentIcons.CursorHover, addedIn: "26.04.03", preference: true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Mouse", "MouseHoverTime", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceMouseHoverTime.Option0,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["MouseHoverTime"] = Of("1") },
                },
                new() { Label = LocKey.Setting.GamingPerformanceMouseHoverTime.Option1, Set = new Dictionary<string, StateValue> { ["MouseHoverTime"] = Of("10") } },
                new() { Label = LocKey.Setting.GamingPerformanceMouseHoverTime.Option2, Set = new Dictionary<string, StateValue> { ["MouseHoverTime"] = Of("50") } },
                new() { Label = LocKey.Setting.GamingPerformanceMouseHoverTime.Option3, Set = new Dictionary<string, StateValue> { ["MouseHoverTime"] = Of("100") } },
                new() { Label = LocKey.Setting.GamingPerformanceMouseHoverTime.Option4, Set = new Dictionary<string, StateValue> { ["MouseHoverTime"] = Of("200") } },
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceMouseHoverTime.Option5,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["MouseHoverTime"] = Of("400").OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "gaming-performance-autostart-delay",
            Display = Display.Of(LocKey.Setting.GamingPerformanceAutostartDelay.Text, icon: FluentIcons.HourglassHalf, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec")],
            Numeric = new()
            {
                Min = 0,
                Max = 60000,
                Units = "Milliseconds",
                Recommended = [new ContextValue(PowerContext.Always, 0)],
                WindowsDefault = [new ContextValue(PowerContext.Always, 10000)],
            },
        },
        new()
        {
            Id = "gaming-background-apps",
            Display = Display.Of(LocKey.Setting.GamingBackgroundApps.Text, icon: FluentIcons.Apps, addedIn: "26.04.08", preference: true),
            Targets = [ new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy"], "LetAppsRunInBackground") ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.GamingBackgroundApps.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["LetAppsRunInBackground"] = Absent },
                },
                new() { Label = LocKey.Setting.GamingBackgroundApps.Option1, Set = new Dictionary<string, StateValue> { ["LetAppsRunInBackground"] = Of(1) } },
                new()
                {
                    Label = LocKey.Setting.GamingBackgroundApps.Option2,
                    RiskWarning = LocKey.Setting.GamingBackgroundApps.OptionWarning2,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["LetAppsRunInBackground"] = Of(2) },
                },
            ],
        },
        new()
        {
            Id = "gaming-storage-sense",
            Display = Display.Of(LocKey.Setting.GamingStorageSense.Text, icon: FluentIcons.HardDrive, preference: true),
            Targets = [ new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\StorageSense", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\StorageSense"], "AllowStorageSenseGlobal") ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AllowStorageSenseGlobal"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AllowStorageSenseGlobal"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "gaming-storage-sense-temporary-files",
            Display = Display.Of(LocKey.Setting.GamingStorageSenseTemporaryFiles.Text, icon: FluentIcons.Delete, addedIn: "26.11.24", preference: true),
            UiParentId = "gaming-storage-sense",
            EnabledWhen = new("gaming-storage-sense", [LocKey.Common.Enabled]),
            Availability = new() { Builds = [BuildRange.Between(26300, int.MaxValue)] },
            Targets = [new RegTarget("TemporaryFiles", [@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy"], "04")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["TemporaryFiles"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["TemporaryFiles"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "gaming-storage-sense-frequency",
            Display = Display.Of(LocKey.Setting.GamingStorageSenseFrequency.Text, icon: FluentIcons.CalendarClock, addedIn: "26.11.17", preference: true),
            UiParentId = "gaming-storage-sense",
            EnabledWhen = new("gaming-storage-sense", [LocKey.Common.Enabled]),
            Targets = [new RegTarget("Cadence", [@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy"], "2048")],
            States =
            [
                new() { Label = LocKey.Setting.GamingStorageSenseFrequency.Option0, Set = new Dictionary<string, StateValue> { ["Cadence"] = Of(1) } },
                new() { Label = LocKey.Setting.GamingStorageSenseFrequency.Option1, Set = new Dictionary<string, StateValue> { ["Cadence"] = Of(7) } },
                new() { Label = LocKey.Setting.GamingStorageSenseFrequency.Option2, Set = new Dictionary<string, StateValue> { ["Cadence"] = Of(30) } },
                new()
                {
                    Label = LocKey.Setting.GamingStorageSenseFrequency.Option3,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Cadence"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "gaming-storage-sense-recycle-bin",
            Display = Display.Of(LocKey.Setting.GamingStorageSenseRecycleBin.Text, icon: FluentIcons.Delete, addedIn: "26.11.17", preference: true),
            UiParentId = "gaming-storage-sense",
            EnabledWhen = new("gaming-storage-sense", [LocKey.Common.Enabled]),
            Targets =
            [
                new RegTarget("Enable", [@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy"], "08"),
                new RegTarget("Days", [@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy"], "256"),
            ],
            States =
            [
                new() { Label = LocKey.Setting.GamingStorageSenseRecycleBin.Option0, Set = new Dictionary<string, StateValue> { ["Enable"] = Of(0), ["Days"] = Of(0) } },
                new() { Label = LocKey.Setting.GamingStorageSenseRecycleBin.Option1, Set = new Dictionary<string, StateValue> { ["Enable"] = Of(1), ["Days"] = Of(1) } },
                new() { Label = LocKey.Setting.GamingStorageSenseRecycleBin.Option2, Set = new Dictionary<string, StateValue> { ["Enable"] = Of(1), ["Days"] = Of(14) } },
                new()
                {
                    Label = LocKey.Setting.GamingStorageSenseRecycleBin.Option3,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Enable"] = Of(1).OrAbsent(),
                        ["Days"] = Of(30).OrAbsent(),
                    },
                },
                new() { Label = LocKey.Setting.GamingStorageSenseRecycleBin.Option4, Set = new Dictionary<string, StateValue> { ["Enable"] = Of(1), ["Days"] = Of(60) } },
            ],
        },
        new()
        {
            Id = "gaming-storage-sense-downloads",
            Display = Display.Of(LocKey.Setting.GamingStorageSenseDownloads.Text, icon: FluentIcons.ArrowDownload, addedIn: "26.11.17", preference: true),
            UiParentId = "gaming-storage-sense",
            EnabledWhen = new("gaming-storage-sense", [LocKey.Common.Enabled]),
            Targets =
            [
                new RegTarget("Enable", [@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy"], "32"),
                new RegTarget("Days", [@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy"], "512"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.GamingStorageSenseDownloads.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Enable"] = Of(0).OrAbsent(),
                        ["Days"] = Of(0).OrAbsent(),
                    },
                },
                new() { Label = LocKey.Setting.GamingStorageSenseDownloads.Option1, Set = new Dictionary<string, StateValue> { ["Enable"] = Of(1), ["Days"] = Of(1) } },
                new() { Label = LocKey.Setting.GamingStorageSenseDownloads.Option2, Set = new Dictionary<string, StateValue> { ["Enable"] = Of(1), ["Days"] = Of(14) } },
                new() { Label = LocKey.Setting.GamingStorageSenseDownloads.Option3, Set = new Dictionary<string, StateValue> { ["Enable"] = Of(1), ["Days"] = Of(30) } },
                new() { Label = LocKey.Setting.GamingStorageSenseDownloads.Option4, Set = new Dictionary<string, StateValue> { ["Enable"] = Of(1), ["Days"] = Of(60) } },
            ],
        },
        new()
        {
            Id = "gaming-archive-apps",
            Display = Display.Of(LocKey.Setting.GamingArchiveApps.Text, icon: FluentIcons.FolderZip, addedIn: "26.11.17", preference: true),
            // The policy, not the Settings toggle: Settings stores the choice per user SID under HKLM.
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Appx", "AllowAutomaticAppArchiving")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AllowAutomaticAppArchiving"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["AllowAutomaticAppArchiving"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "gaming-performance-explorer-search",
            Display = Display.Of(LocKey.Setting.GamingPerformanceExplorerSearch.Text, icon: FluentIcons.FolderSearch),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Search\Preferences", "WholeFileSystem")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["WholeFileSystem"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["WholeFileSystem"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["WholeFileSystem"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "gaming-performance-search-webview2",
            Display = Display.Of(LocKey.Setting.GamingPerformanceSearchWebview2.Text, icon: FluentIcons.GlobeSearch, addedIn: "26.04.03"),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260", "EnabledState"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260", "EnabledStateOptions"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260", "Variant"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260", "VariantPayload"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260", "VariantPayloadKind"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["EnabledState"] = Of(2).OrAbsent(),
                        ["EnabledStateOptions"] = Absent,
                        ["Variant"] = Absent,
                        ["VariantPayload"] = Absent,
                        ["VariantPayloadKind"] = Absent,
                    },
                    ResetSet = new Dictionary<string, StateValue> { ["EnabledState"] = Absent },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["EnabledState"] = Of(1),
                        ["EnabledStateOptions"] = Of(0),
                        ["Variant"] = Of(0),
                        ["VariantPayload"] = Of(0),
                        ["VariantPayloadKind"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "gaming-performance-wallpaper-compression",
            Display = Display.Of(LocKey.Setting.GamingPerformanceWallpaperCompression.Text, icon: FluentIcons.ResizeImage),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "JPEGImportQuality")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["JPEGImportQuality"] = Of(0).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["JPEGImportQuality"] = Of(100) },
                },
            ],
        },
        new()
        {
            Id = "gaming-performance-explorer-menu-show-delay",
            Display = Display.Of(LocKey.Setting.GamingPerformanceExplorerMenuShowDelay.Text, icon: FluentIcons.LineHorizontal3, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "MenuShowDelay", RegistryValueKind.String)],
            Numeric = new()
            {
                Min = 0,
                Max = 4000,
                Units = "Milliseconds",
                Recommended = [new ContextValue(PowerContext.Always, 0)],
                WindowsDefault = [new ContextValue(PowerContext.Always, 400)],
            },
        },
        new()
        {
            Id = "gaming-explorer-alt-tab-filter",
            Display = Display.Of(LocKey.Setting.GamingExplorerAltTabFilter.Text, icon: FluentIcons.Grid, preference: true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget("MultiTaskingAltTabFilter10", [@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"], "MultiTaskingAltTabFilter") { AppliesTo = [BuildRange.Windows10] },
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MultiTaskingAltTabFilter") { AppliesTo = [BuildRange.Windows11] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.GamingExplorerAltTabFilter.Option0,
                    Set = new Dictionary<string, StateValue> { ["MultiTaskingAltTabFilter10"] = Of(0), ["MultiTaskingAltTabFilter"] = Of(0) },
                },
                new()
                {
                    Label = LocKey.Setting.GamingExplorerAltTabFilter.Option1,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["MultiTaskingAltTabFilter10"] = Of(1).OrAbsent(), ["MultiTaskingAltTabFilter"] = Of(1) },
                    ResetSet = new Dictionary<string, StateValue> { ["MultiTaskingAltTabFilter10"] = Absent },
                },
                new()
                {
                    Label = LocKey.Setting.GamingExplorerAltTabFilter.Option2,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    Set = new Dictionary<string, StateValue> { ["MultiTaskingAltTabFilter10"] = Of(2), ["MultiTaskingAltTabFilter"] = Of(2).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["MultiTaskingAltTabFilter"] = Absent },
                },
                new()
                {
                    Label = LocKey.Setting.GamingExplorerAltTabFilter.Option3,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["MultiTaskingAltTabFilter10"] = Of(3), ["MultiTaskingAltTabFilter"] = Of(3) },
                },
            ],
        },
        new()
        {
            Id = "system-restore-protection",
            Display = Display.Of(LocKey.Setting.SystemRestoreProtection.Text, icon: FluentIcons.History, addedIn: "26.05.13", preference: true),
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Effects = [new ScriptEffect(@"Enable-ComputerRestore -Drive 'C:\'", RunContext.System)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Effects = [new ScriptEffect(@"Disable-ComputerRestore -Drive 'C:\'", RunContext.System)],
                },
            ],
            Detector = new SystemRestoreDetector(LocKey.Common.Enabled, LocKey.Common.Disabled),
        },
        new()
        {
            Id = "system-detailed-bsod",
            Display = Display.Of(LocKey.Setting.SystemDetailedBsod.Text, icon: FluentIcons.ErrorCircle, addedIn: "26.12.11", preference: true),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\CrashControl", "DisableEmoticon"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["DisplayParameters"] = Of(1), ["DisableEmoticon"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault, StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisplayParameters"] = Of(0).OrAbsent(), ["DisableEmoticon"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["DisplayParameters"] = Absent, ["DisableEmoticon"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "system-verbose-logon-status",
            Display = Display.Of(LocKey.Setting.SystemVerboseLogonStatus.Text, icon: FluentIcons.TextBulletList, addedIn: "26.12.11", preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["VerboseStatus"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault, StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["VerboseStatus"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["VerboseStatus"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "gaming-win32-priority",
            Display = Display.Of(LocKey.Setting.GamingWin32Priority.Text, LocKey.SettingGroup.Processor, FluentIcons.Window),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\System\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.GamingWin32Priority.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    // Clean installs ship Win32PrioritySeparation=2 (all three clean-install fixtures),
                    // which System Properties renders as "Programs"; 0x26 (38) is the dialog's own write
                    // when Programs is picked. Both mean Programs. Write payload stays 38 (first value).
                    Set = new Dictionary<string, StateValue> { ["Win32PrioritySeparation"] = OneOf(38, 2) },
                },
                new() { Label = LocKey.Setting.GamingWin32Priority.Option1, Set = new Dictionary<string, StateValue> { ["Win32PrioritySeparation"] = Of(24) } },
            ],
        },
        new()
        {
            Id = "gaming-system-responsiveness",
            Display = Display.Of(LocKey.Setting.GamingSystemResponsiveness.Text, LocKey.SettingGroup.Processor, FluentIcons.TopSpeed),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["SystemResponsiveness"] = Of(10) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SystemResponsiveness"] = Of(20) },
                },
            ],
        },
        new()
        {
            Id = "gaming-cpu-priority",
            Display = Display.Of(LocKey.Setting.GamingCpuPriority.Text, LocKey.SettingGroup.Processor, FluentIcons.DeveloperBoard),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Priority"] = Of(6) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.WindowsDefault], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Priority"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-scheduling-category",
            Display = Display.Of(LocKey.Setting.GamingSchedulingCategory.Text, LocKey.SettingGroup.Processor, FluentIcons.CalendarClock),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Scheduling Category", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Scheduling Category"] = Of("High") } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Scheduling Category"] = Of("Medium") },
                },
            ],
        },
        new()
        {
            Id = "gaming-performance-svchost-split-threshold",
            Display = Display.Of(LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Text, LocKey.SettingGroup.Processor, FluentIcons.BranchCompare, "25.04.03", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(3670016).OrAbsent() },
                },
                new() { Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option1, Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(4194304) } },
                new() { Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option2, Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(6291456) } },
                new() { Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option3, Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(8388608) } },
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option4,
                    Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(12582912) },
                },
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option5,
                    Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(16777216) },
                },
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option6,
                    Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(25165824) },
                },
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option7,
                    Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(33554432) },
                },
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option8,
                    Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(67108864) },
                },
                new()
                {
                    Label = LocKey.Setting.GamingPerformanceSvchostSplitThreshold.Option9,
                    Set = new Dictionary<string, StateValue> { ["SvcHostSplitThresholdInKB"] = Of(134217728) },
                },
            ],
        },
        new()
        {
            Id = "gaming-gpu-priority",
            Display = Display.Of(LocKey.Setting.GamingGpuPriority.Text, LocKey.SettingGroup.Graphics, FluentIcons.Ram),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "GPU Priority")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended, StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["GPU Priority"] = Of(8) } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["GPU Priority"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-gpu-scheduling",
            Display = Display.Of(LocKey.Setting.GamingGpuScheduling.Text, LocKey.SettingGroup.Graphics, FluentIcons.DeveloperBoardLightning),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\System\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["HwSchMode"] = Of(2).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["HwSchMode"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "gaming-directx-flip-model",
            Display = Display.Of(LocKey.Setting.GamingDirectxFlipModel.Text, LocKey.SettingGroup.Graphics, FluentIcons.WindowSettings),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", RegistryValueKind.String) { CompositeStringKey = "SwapEffectUpgradeEnable" }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DirectXUserGlobalSettings"] = Of("1").OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["DirectXUserGlobalSettings"] = Of("0") } },
            ],
        },
        new()
        {
            Id = "gaming-directx-vrr-optimizations",
            Display = Display.Of(LocKey.Setting.GamingDirectxVrrOptimizations.Text, LocKey.SettingGroup.Graphics, FluentIcons.DesktopPulse, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", RegistryValueKind.String) { CompositeStringKey = "VRROptimizeEnable" }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DirectXUserGlobalSettings"] = Of("1").OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["DirectXUserGlobalSettings"] = Of("0") } },
            ],
        },
        new()
        {
            Id = "gaming-directx-auto-hdr",
            Display = Display.Of(LocKey.Setting.GamingDirectxAutoHdr.Text, LocKey.SettingGroup.Graphics, FluentIcons.Hdr, preference: true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", RegistryValueKind.String) { CompositeStringKey = "AutoHDREnable" }],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["DirectXUserGlobalSettings"] = Of("1") } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DirectXUserGlobalSettings"] = Of("0") },
                },
            ],
        },
        new()
        {
            Id = "gaming-nvidia-sharpening",
            Display = Display.Of(LocKey.Setting.GamingNvidiaSharpening.Text, LocKey.SettingGroup.Graphics, FluentIcons.PhotoFilter, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\NVIDIA Corporation\Global\FTS", "EnableGR535")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["EnableGR535"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["EnableGR535"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["EnableGR535"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "gaming-fullscreen-optimizations",
            Display = Display.Of(LocKey.Setting.GamingFullscreenOptimizations.Text, LocKey.SettingGroup.Graphics, FluentIcons.FullScreenMaximize),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\System\GameConfigStore", "GameDVR_FSEBehaviorMode"),
                new RegTarget(@"HKEY_CURRENT_USER\System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode"),
            ],
            States =
            [
                new()
                {
                    // Windows only honors GameDVR_FSEBehaviorMode when GameDVR_HonorUserFSEBehaviorMode is 1.
                    // Clean installs ship FSEBehaviorMode=2 with Honor=0 (verified 2026-07-23), so the Honor
                    // flag is the deciding signal: 0/absent = optimizations active (the Windows default).
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["GameDVR_FSEBehaviorMode"] = OneOf(2, 0).OrAbsent(),
                        ["GameDVR_HonorUserFSEBehaviorMode"] = Of(0).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["GameDVR_FSEBehaviorMode"] = Of(2),
                        ["GameDVR_HonorUserFSEBehaviorMode"] = Of(1),
                    },
                },
            ],
        },
        new()
        {
            Id = "gaming-performance-desktop-composition",
            Display = Display.Of(LocKey.Setting.GamingPerformanceDesktopComposition.Text, LocKey.SettingGroup.Graphics, FluentIcons.LayoutColumnTwoSplitRight),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "CompositionPolicy")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["CompositionPolicy"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["CompositionPolicy"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "gaming-auto-color-management",
            Display = Display.Of(LocKey.Setting.GamingAutoColorManagement.Text, LocKey.SettingGroup.Graphics, FluentIcons.Color, "26.03.27", true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\MonitorDataStore", "AutoColorManagementEnabled") { PerMonitor = true }],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["AutoColorManagementEnabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AutoColorManagementEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "gaming-disable-mpo",
            Display = Display.Of(LocKey.Setting.GamingDisableMpo.Text, LocKey.SettingGroup.Graphics, FluentIcons.Layer, "26.04.03", true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["OverlayTestMode"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["OverlayTestMode"] = Of(5) } },
            ],
        },
        new()
        {
            Id = "gaming-disable-all-overlays",
            Display = Display.Of(LocKey.Setting.GamingDisableAllOverlays.Text, LocKey.SettingGroup.Graphics, FluentIcons.Layer, "26.05.08", true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "DisableOverlays")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DisableOverlays"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["DisableOverlays"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "gaming-disable-mpo-min-fps",
            Display = Display.Of(LocKey.Setting.GamingDisableMpoMinFps.Text, LocKey.SettingGroup.Graphics, FluentIcons.Layer, "26.04.03", true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\Dwm", "OverlayMinFPS")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["OverlayMinFPS"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["OverlayMinFPS"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "gaming-network-throttling",
            Display = Display.Of(LocKey.Setting.GamingNetworkThrottling.Text, LocKey.SettingGroup.Network, FluentIcons.Gauge, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["NetworkThrottlingIndex"] = Of(10) },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["NetworkThrottlingIndex"] = Of(-1) } },
            ],
        },
        new()
        {
            Id = "gaming-nagle-algorithm",
            Display = Display.Of(LocKey.Setting.GamingNagleAlgorithm.Text, LocKey.SettingGroup.Network, FluentIcons.ArrowSwap, preference: true),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", "TcpAckFrequency") { PerNetworkInterface = true },
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", "TCPNoDelay") { PerNetworkInterface = true },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["TcpAckFrequency"] = Absent,
                        ["TCPNoDelay"] = Absent,
                    },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["TcpAckFrequency"] = Of(1), ["TCPNoDelay"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "gaming-dns-server",
            Display = Display.Of(LocKey.Setting.GamingDnsServer.Text, LocKey.SettingGroup.Network, FluentIcons.Server, "26.04.08", true),
            Targets =
            [
                new DnsTarget("primary", DnsSlot.Preferred),
                new DnsTarget("primaryDoh", DnsSlot.Preferred, DnsPart.Encryption),
                new DnsTarget("primaryTemplate", DnsSlot.Preferred, DnsPart.Template),
                new DnsTarget("primaryFallback", DnsSlot.Preferred, DnsPart.Fallback),
                new DnsTarget("secondary", DnsSlot.Alternate),
                new DnsTarget("secondaryDoh", DnsSlot.Alternate, DnsPart.Encryption),
                new DnsTarget("secondaryTemplate", DnsSlot.Alternate, DnsPart.Template),
                new DnsTarget("secondaryFallback", DnsSlot.Alternate, DnsPart.Fallback),
                new DnsTarget("primary6", DnsSlot.Preferred6),
                new DnsTarget("primary6Doh", DnsSlot.Preferred6, DnsPart.Encryption),
                new DnsTarget("primary6Template", DnsSlot.Preferred6, DnsPart.Template),
                new DnsTarget("primary6Fallback", DnsSlot.Preferred6, DnsPart.Fallback),
                new DnsTarget("secondary6", DnsSlot.Alternate6),
                new DnsTarget("secondary6Doh", DnsSlot.Alternate6, DnsPart.Encryption),
                new DnsTarget("secondary6Template", DnsSlot.Alternate6, DnsPart.Template),
                new DnsTarget("secondary6Fallback", DnsSlot.Alternate6, DnsPart.Fallback),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.GamingDnsServer.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["primary"] = StateValue.Absent, ["secondary"] = StateValue.Absent, ["primary6"] = StateValue.Absent, ["secondary6"] = StateValue.Absent },
                },
                new()
                {
                    Label = LocKey.Setting.GamingDnsServer.Option1,
                    Set = new Dictionary<string, StateValue> { ["primary"] = StateValue.Of("1.1.1.1"), ["secondary"] = StateValue.Of("1.0.0.1"), ["primary6"] = StateValue.Absent, ["secondary6"] = StateValue.Absent },
                },
                new()
                {
                    Label = LocKey.Setting.GamingDnsServer.Option2,
                    Set = new Dictionary<string, StateValue> { ["primary"] = StateValue.Of("1.1.1.2"), ["secondary"] = StateValue.Of("1.0.0.2"), ["primary6"] = StateValue.Absent, ["secondary6"] = StateValue.Absent },
                },
                new()
                {
                    Label = LocKey.Setting.GamingDnsServer.Option3,
                    Set = new Dictionary<string, StateValue> { ["primary"] = StateValue.Of("1.1.1.3"), ["secondary"] = StateValue.Of("1.0.0.3"), ["primary6"] = StateValue.Absent, ["secondary6"] = StateValue.Absent },
                },
                new()
                {
                    Label = LocKey.Setting.GamingDnsServer.Option4,
                    Set = new Dictionary<string, StateValue> { ["primary"] = StateValue.Of("8.8.8.8"), ["secondary"] = StateValue.Of("8.8.4.4"), ["primary6"] = StateValue.Absent, ["secondary6"] = StateValue.Absent },
                },
                new()
                {
                    Label = LocKey.Setting.GamingDnsServer.Option5,
                    Set = new Dictionary<string, StateValue> { ["primary"] = StateValue.Of("9.9.9.9"), ["secondary"] = StateValue.Of("149.112.112.112"), ["primary6"] = StateValue.Absent, ["secondary6"] = StateValue.Absent },
                },
                new()
                {
                    Label = LocKey.Setting.GamingDnsServer.Option6,
                    Set = new Dictionary<string, StateValue> { ["primary"] = StateValue.Of("208.67.222.222"), ["secondary"] = StateValue.Of("208.67.220.220"), ["primary6"] = StateValue.Absent, ["secondary6"] = StateValue.Absent },
                },
            ],
            Fields =
            [
                
                [
                    new Field("primary", FieldKind.Text, LocKey.Setting.GamingDnsServer.Preferred,
                        Rule: new TextRule(@"^((25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(25[0-5]|2[0-4]\d|1?\d?\d)$", UpperCase: false, LocKey.Setting.GamingDnsServer.Error)),
                    new Field("primaryDoh", FieldKind.Selection, LocKey.Setting.GamingDnsServer.Doh,
                        Options: [LocKey.Common.Off, LocKey.Setting.GamingDnsServer.DohAutomatic, LocKey.Setting.GamingDnsServer.DohManual],
                        Builds: [BuildRange.Windows11]),
                    new Field("primaryTemplate", FieldKind.Text, LocKey.Setting.GamingDnsServer.Template,
                        Rule: new TextRule(@"^https://\S+$", UpperCase: false, LocKey.Setting.GamingDnsServer.TemplateError),
                        OnlyWhen: new FieldCondition("primaryDoh", 2), Builds: [BuildRange.Windows11]),
                    new Field("primaryFallback", FieldKind.CheckBox, LocKey.Setting.GamingDnsServer.Fallback,
                        OnlyWhen: new FieldCondition("primaryDoh", 1, 2), Builds: [BuildRange.Windows11]),
                ],
                
                [
                    new Field("secondary", FieldKind.Text, LocKey.Setting.GamingDnsServer.Alternate,
                        Rule: new TextRule(@"^((25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(25[0-5]|2[0-4]\d|1?\d?\d)$", UpperCase: false, LocKey.Setting.GamingDnsServer.Error)),
                    new Field("secondaryDoh", FieldKind.Selection, LocKey.Setting.GamingDnsServer.Doh,
                        Options: [LocKey.Common.Off, LocKey.Setting.GamingDnsServer.DohAutomatic, LocKey.Setting.GamingDnsServer.DohManual],
                        Builds: [BuildRange.Windows11]),
                    new Field("secondaryTemplate", FieldKind.Text, LocKey.Setting.GamingDnsServer.Template,
                        Rule: new TextRule(@"^https://\S+$", UpperCase: false, LocKey.Setting.GamingDnsServer.TemplateError),
                        OnlyWhen: new FieldCondition("secondaryDoh", 2), Builds: [BuildRange.Windows11]),
                    new Field("secondaryFallback", FieldKind.CheckBox, LocKey.Setting.GamingDnsServer.Fallback,
                        OnlyWhen: new FieldCondition("secondaryDoh", 1, 2), Builds: [BuildRange.Windows11]),
                ],
                
                [
                    new Field("primary6", FieldKind.Text, LocKey.Setting.GamingDnsServer.Preferred6,
                        Rule: new TextRule(@"^(?=.*:)[0-9A-Fa-f:.]{2,45}$", UpperCase: false, LocKey.Setting.GamingDnsServer.Error6)),
                    new Field("primary6Doh", FieldKind.Selection, LocKey.Setting.GamingDnsServer.Doh,
                        Options: [LocKey.Common.Off, LocKey.Setting.GamingDnsServer.DohAutomatic, LocKey.Setting.GamingDnsServer.DohManual],
                        Builds: [BuildRange.Windows11]),
                    new Field("primary6Template", FieldKind.Text, LocKey.Setting.GamingDnsServer.Template,
                        Rule: new TextRule(@"^https://\S+$", UpperCase: false, LocKey.Setting.GamingDnsServer.TemplateError),
                        OnlyWhen: new FieldCondition("primary6Doh", 2), Builds: [BuildRange.Windows11]),
                    new Field("primary6Fallback", FieldKind.CheckBox, LocKey.Setting.GamingDnsServer.Fallback,
                        OnlyWhen: new FieldCondition("primary6Doh", 1, 2), Builds: [BuildRange.Windows11]),
                ],
                
                [
                    new Field("secondary6", FieldKind.Text, LocKey.Setting.GamingDnsServer.Alternate6,
                        Rule: new TextRule(@"^(?=.*:)[0-9A-Fa-f:.]{2,45}$", UpperCase: false, LocKey.Setting.GamingDnsServer.Error6)),
                    new Field("secondary6Doh", FieldKind.Selection, LocKey.Setting.GamingDnsServer.Doh,
                        Options: [LocKey.Common.Off, LocKey.Setting.GamingDnsServer.DohAutomatic, LocKey.Setting.GamingDnsServer.DohManual],
                        Builds: [BuildRange.Windows11]),
                    new Field("secondary6Template", FieldKind.Text, LocKey.Setting.GamingDnsServer.Template,
                        Rule: new TextRule(@"^https://\S+$", UpperCase: false, LocKey.Setting.GamingDnsServer.TemplateError),
                        OnlyWhen: new FieldCondition("secondary6Doh", 2), Builds: [BuildRange.Windows11]),
                    new Field("secondary6Fallback", FieldKind.CheckBox, LocKey.Setting.GamingDnsServer.Fallback,
                        OnlyWhen: new FieldCondition("secondary6Doh", 1, 2), Builds: [BuildRange.Windows11]),
                ],
            ],
            // Placeholders hold checked values by the time the answer file fills them; {{servers}} is a PowerShell list
            // of @{a=address; f=DohFlags; t=template}, empty for Automatic.
            CustomStateScripts =
            [
                new ScriptEffect(@"$servers = @({{servers}}); $doh = 'HKLM:\SYSTEM\CurrentControlSet\Services\Dnscache'; Get-NetAdapter | ForEach-Object { $g = $_.InterfaceGuid; Set-ItemProperty ""HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\$g"" -Name NameServer -Value (($servers | Where-Object { $_.a -notmatch ':' }).a -join ','); Set-ItemProperty ""HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces\$g"" -Name NameServer -Value (($servers | Where-Object { $_.a -match ':' }).a -join ',') -ErrorAction SilentlyContinue; foreach ($family in 'Doh', 'Doh6') { Remove-Item ""$doh\InterfaceSpecificParameters\$g\DohInterfaceSettings\$family"" -Recurse -Force -ErrorAction SilentlyContinue }; foreach ($s in $servers | Where-Object { $_.f -gt 0 }) { $key = ""$doh\InterfaceSpecificParameters\$g\DohInterfaceSettings\$(if ($s.a -match ':') { 'Doh6' } else { 'Doh' })\$($s.a)""; $t = if ($s.t) { $s.t } else { (Get-ItemProperty ""$doh\Parameters\DohWellKnownServers\$($s.a)"" -ErrorAction SilentlyContinue).Template }; New-Item $key -Force | Out-Null; New-ItemProperty $key -Name DohFlags -Value $s.f -PropertyType QWord -Force | Out-Null; if ($t) { New-ItemProperty $key -Name DohTemplate -Value $t -Force | Out-Null } } }; sc.exe control dnscache paramchange | Out-Null", RunContext.User),
            ],
        },
        new()
        {
            Id = "gaming-virtualization-based-security",
            Display = Display.Of(LocKey.Setting.GamingVirtualizationBasedSecurity.Text, LocKey.SettingGroup.Security, FluentIcons.ShieldLock, "26.04.01", true),
            Apply = new() { RequiresReboot = true },
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard", "RequirePlatformSecurityFeatures"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard", "Locked"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["EnableVirtualizationBasedSecurity"] = Of(1),
                        ["RequirePlatformSecurityFeatures"] = Of(1),
                        ["Locked"] = Of(1).OrAbsent(),
                    },
                    ResetSet = new Dictionary<string, StateValue> { ["Locked"] = Absent },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["EnableVirtualizationBasedSecurity"] = Of(0),
                        ["RequirePlatformSecurityFeatures"] = Of(0),
                        ["Locked"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "gaming-memory-integrity",
            Display = Display.Of(LocKey.Setting.GamingMemoryIntegrity.Text, LocKey.SettingGroup.Security, FluentIcons.Ram, "26.04.01", true),
            Apply = new() { RequiresReboot = true },
            UiParentId = "gaming-virtualization-based-security",
            EnabledWhen = new("gaming-virtualization-based-security", [LocKey.Common.Enabled]),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Locked"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "WasEnabledBy"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Links = [new Link("gaming-virtualization-based-security", LinkKind.Requires, LocKey.Common.Enabled)],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Enabled"] = Of(1),
                        ["Locked"] = Of(1).OrAbsent(),
                        ["WasEnabledBy"] = Of(2),
                    },
                    ResetSet = new Dictionary<string, StateValue> { ["Locked"] = Absent },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Enabled"] = Of(0),
                        ["Locked"] = Of(0),
                        ["WasEnabledBy"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "gaming-xbox-game-dvr",
            Display = Display.Of(LocKey.Setting.GamingXboxGameDvr.Text, LocKey.SettingGroup.Xbox, FluentIcons.Record),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\System\GameConfigStore", "GameDVR_Enabled"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["GameDVR_Enabled"] = Of(1),
                        ["AppCaptureEnabled"] = Of(1).OrAbsent(),
                        ["AllowGameDVR"] = Of(1).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["GameDVR_Enabled"] = Of(0),
                        ["AppCaptureEnabled"] = Of(0),
                        ["AllowGameDVR"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "gaming-game-bar-controller",
            Display = Display.Of(LocKey.Setting.GamingGameBarController.Text, LocKey.SettingGroup.Xbox, FluentIcons.XboxControllerError),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "UseNexusForGameBarEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["UseNexusForGameBarEnabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UseNexusForGameBarEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "gaming-game-bar-tips",
            Display = Display.Of(LocKey.Setting.GamingGameBarTips.Text, LocKey.SettingGroup.Xbox, FluentIcons.Lightbulb),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "ShowStartupPanel")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowStartupPanel"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowStartupPanel"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "gaming-performance-background-services",
            Display = Display.Of(LocKey.Setting.GamingPerformanceBackgroundServices.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Settings),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control", "ServicesPipeTimeout")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["ServicesPipeTimeout"] = Of(30000) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ServicesPipeTimeout"] = Of(60000).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["ServicesPipeTimeout"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "gaming-sysmain-service",
            Display = Display.Of(LocKey.Setting.GamingSysmainService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.ArrowSync, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SysMain", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.GamingSysmainService.Option0,
                    RiskWarning = LocKey.Setting.GamingSysmainService.OptionWarning0,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new() { Label = LocKey.ServiceOption.Manual, Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) } },
                new()
                {
                    Label = LocKey.Setting.GamingSysmainService.Option2,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "gaming-performance-prefetch",
            Display = Display.Of(LocKey.Setting.GamingPerformancePrefetch.Text, LocKey.SettingGroup.SystemServices, FluentIcons.ArrowDownload, preference: true),
            UiParentId = "gaming-sysmain-service",
            // Prefetching is the SysMain service's job: with the service off there is nothing for
            // EnablePrefetcher to configure. Manual counts - the service can still be started.
            EnabledWhen = new("gaming-sysmain-service", [LocKey.ServiceOption.Manual, LocKey.Setting.GamingSysmainService.Option2]),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", "EnablePrefetcher")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["EnablePrefetcher"] = Of(3) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    // Deliberately NO Requires on gaming-sysmain-service. A Requires here is a demand to
                    // CHANGE the service, so turning prefetching off would also stop SysMain and ask for a
                    // reboot the user never asked for. The real relationship - prefetching is inert while
                    // the service is off - is a presentation fact, and EnabledWhen above already carries it.
                    Set = new Dictionary<string, StateValue> { ["EnablePrefetcher"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "gaming-windows-search-service",
            Display = Display.Of(LocKey.Setting.GamingWindowsSearchService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.DatabaseSearch, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\WSearch", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    RiskWarning = LocKey.Setting.GamingWindowsSearchService.OptionWarning0,
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new() { Label = LocKey.ServiceOption.ManualRecommended, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) } },
                new() { Label = LocKey.ServiceOption.Automatic, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() } },
            ],
        },
        new()
        {
            Id = "gaming-print-spooler-service",
            Display = Display.Of(LocKey.Setting.GamingPrintSpoolerService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Print, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Spooler", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new() { Label = LocKey.ServiceOption.Manual, Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) } },
                new()
                {
                    Label = LocKey.ServiceOption.AutomaticRecommended,
                    Roles = [StateRole.WindowsDefault, StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "gaming-telemetry-service",
            Display = Display.Of(LocKey.Setting.GamingTelemetryService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.CloudArrowUp),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\DiagTrack", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.DisabledRecommended,
                    RiskWarning = LocKey.Setting.GamingTelemetryService.OptionWarning0,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new() { Label = LocKey.ServiceOption.Manual, Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) } },
                new() { Label = LocKey.ServiceOption.Automatic, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() } },
            ],
        },
        new()
        {
            Id = "gaming-connected-devices-platform-service",
            Display = Display.Of(LocKey.Setting.GamingConnectedDevicesPlatformService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.PhoneLaptop, "26.03.27", true),
            Targets = [ new RegTarget([@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\CDPSvc", @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\CDPUserSvc"], "Start") ],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    RiskWarning = LocKey.Setting.GamingConnectedDevicesPlatformService.OptionWarning0,
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    RiskWarning = LocKey.Setting.GamingConnectedDevicesPlatformService.OptionWarning1,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() } },
            ],
        },
        new()
        {
            Id = "gaming-compatibility-assistant-service",
            Display = Display.Of(LocKey.Setting.GamingCompatibilityAssistantService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.WindowSettings),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\PcaSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) },
                },
                new()
                {
                    Label = LocKey.ServiceOption.Automatic,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "gaming-error-reporting-service",
            Display = Display.Of(LocKey.Setting.GamingErrorReportingService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Warning),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\WerSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-geolocation-service",
            Display = Display.Of(LocKey.Setting.GamingGeolocationService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.LocationOff),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\lfsvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-retail-demo-service",
            Display = Display.Of(LocKey.Setting.GamingRetailDemoService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.BuildingShop),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\RetailDemo", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-insider-service",
            Display = Display.Of(LocKey.Setting.GamingInsiderService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Beaker),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\wisvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-phone-service",
            Display = Display.Of(LocKey.Setting.GamingPhoneService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Phone, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\PhoneSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-wallet-service",
            Display = Display.Of(LocKey.Setting.GamingWalletService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Wallet),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\WalletService", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-smart-card-services",
            Display = Display.Of(LocKey.Setting.GamingSmartCardServices.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Payment),
            Targets = [ new RegTarget([@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SCardSvr", @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\ScDeviceEnum", @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SCPolicySvc"], "Start") ],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-maps-broker-service",
            Display = Display.Of(LocKey.Setting.GamingMapsBrokerService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Map),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\MapsBroker", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new() { Label = LocKey.ServiceOption.ManualRecommended, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) } },
                new() { Label = LocKey.ServiceOption.Automatic, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() } },
            ],
        },
        new()
        {
            Id = "gaming-fax-service",
            Display = Display.Of(LocKey.Setting.GamingFaxService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Fax),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Fax", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.DisabledRecommended,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.ServiceOption.Manual,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-wmp-network-service",
            Display = Display.Of(LocKey.Setting.GamingWmpNetworkService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Share),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\WMPNetworkSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.DisabledRecommended, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new() { Label = LocKey.ServiceOption.Manual, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() } },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-mixed-reality-service",
            Display = Display.Of(LocKey.Setting.GamingMixedRealityService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.HeadsetVr),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\MixedRealityOpenXRSvc", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-mobile-hotspot-service",
            Display = Display.Of(LocKey.Setting.GamingMobileHotspotService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.PhoneLaptop, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\icssvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-sms-router-service",
            Display = Display.Of(LocKey.Setting.GamingSmsRouterService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.CommentText),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SmsRouter", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-parental-controls-service",
            Display = Display.Of(LocKey.Setting.GamingParentalControlsService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.ShieldPerson, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\WpcMonSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-payments-nfc-service",
            Display = Display.Of(LocKey.Setting.GamingPaymentsNfcService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.PaymentWireless),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SEMgrSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-spot-verifier-service",
            Display = Display.Of(LocKey.Setting.GamingSpotVerifierService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.ShieldCheckmark),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\svsvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-remote-access-manager",
            Display = Display.Of(LocKey.Setting.GamingRemoteAccessManager.Text, LocKey.SettingGroup.SystemServices, FluentIcons.GlobeShield, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\RasMan", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.ServiceOption.Automatic,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) },
                },
            ],
        },
        new()
        {
            Id = "gaming-remote-access-auto",
            Display = Display.Of(LocKey.Setting.GamingRemoteAccessAuto.Text, LocKey.SettingGroup.SystemServices, FluentIcons.GlobeOff, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\RasAuto", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-remote-desktop-services",
            Display = Display.Of(LocKey.Setting.GamingRemoteDesktopServices.Text, LocKey.SettingGroup.SystemServices, FluentIcons.DesktopCursor, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\TermService", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    RiskWarning = LocKey.Setting.GamingRemoteDesktopServices.OptionWarning0,
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-remote-desktop-configuration",
            Display = Display.Of(LocKey.Setting.GamingRemoteDesktopConfiguration.Text, LocKey.SettingGroup.SystemServices, FluentIcons.ShareScreenStart, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SessionEnv", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-remote-desktop-port-redirector",
            Display = Display.Of(LocKey.Setting.GamingRemoteDesktopPortRedirector.Text, LocKey.SettingGroup.SystemServices, FluentIcons.ArrowRouting, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\UmRdpService", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-xbox-auth-manager",
            Display = Display.Of(LocKey.Setting.GamingXboxAuthManager.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Games, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\XblAuthManager", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    RiskWarning = LocKey.Setting.GamingXboxAuthManager.OptionWarning0,
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-xbox-game-save",
            Display = Display.Of(LocKey.Setting.GamingXboxGameSave.Text, LocKey.SettingGroup.SystemServices, FluentIcons.CloudArrowUp, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\XblGameSave", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-xbox-networking",
            Display = Display.Of(LocKey.Setting.GamingXboxNetworking.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Globe, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\XboxNetApiSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-biometric-service",
            Display = Display.Of(LocKey.Setting.GamingBiometricService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Fingerprint, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\WbioSrvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-touch-keyboard-service",
            Display = Display.Of(LocKey.Setting.GamingTouchKeyboardService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Keyboard, "26.04.03", true),
            Targets =
            [
                // Windows 11 build 22471 renamed TabletInputService to TextInputManagementService.
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\TabletInputService", "Start") { LockWhenValue = 4, AppliesTo = [BuildRange.Between(0, 22470)] },
                new RegTarget("TextInputStart", [@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\TextInputManagementService"], "Start") { LockWhenValue = 4, AppliesTo = [BuildRange.Between(22471, int.MaxValue)] },
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\input", "IsInputAppPreloadEnabled") { ApplyOnly = true },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    RiskWarning = LocKey.Setting.GamingTouchKeyboardService.OptionWarning0,
                    Effects = [ new ScriptEffect(@"if([Environment]::OSVersion.Version.Build -ge 22000 -and -not(Get-WinUserLanguageList|?{$_.LanguageTag-match'^(zh|ja|ko)'})){$f='C:\Windows\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\TextInputHost.exe'; $o=$f-replace'\.exe$','.old.exe'; if(Test-Path $f){takeown /f $f /a | Out-Null; icacls $f /grant Administrators:F | Out-Null; if(Test-Path $o){Remove-Item $o -Force}; Rename-Item $f $o -Force}; Stop-Process -Name TextInputHost -Force -ErrorAction SilentlyContinue}", RunContext.System) ],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Start"] = Of(4),
                        ["TextInputStart"] = Of(4),
                        ["IsInputAppPreloadEnabled"] = Of(0),
                    },
                },
                new()
                {
                    Label = LocKey.ServiceOption.Manual,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Effects = [new ScriptEffect(RestartTextInputHostScript, RunContext.System)],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Start"] = Of(3).OrAbsent(),
                        ["TextInputStart"] = Of(3),
                        ["IsInputAppPreloadEnabled"] = Of(1),
                    },
                },
                new()
                {
                    Label = LocKey.ServiceOption.AutomaticRecommended,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    Effects = [new ScriptEffect(RestartTextInputHostScript, RunContext.System)],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Start"] = Of(2),
                        ["TextInputStart"] = Of(2).OrAbsent(),
                        ["IsInputAppPreloadEnabled"] = Of(1),
                    },
                },
            ],
            CustomStateScripts = [new ScriptEffect(RestartTextInputHostScript, RunContext.System)],
        },
        new()
        {
            Id = "gaming-telephony-service",
            Display = Display.Of(LocKey.Setting.GamingTelephonyService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Call, "26.05.18", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\TapiSrv", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    RiskWarning = LocKey.Setting.GamingTelephonyService.OptionWarning0,
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-sensor-monitoring-service",
            Display = Display.Of(LocKey.Setting.GamingSensorMonitoringService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Radar),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SensrSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-sensor-data-service",
            Display = Display.Of(LocKey.Setting.GamingSensorDataService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.DataHistogram),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SensorDataService", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.Disabled, Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-ai-fabric-service",
            Display = Display.Of(LocKey.Setting.GamingAiFabricService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Bot, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\WSAIFabricSvc", "Start")],
            States =
            [
                new() { Label = LocKey.ServiceOption.DisabledRecommended, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) } },
                new() { Label = LocKey.ServiceOption.Manual, Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) } },
                new() { Label = LocKey.ServiceOption.Automatic, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() } },
            ],
        },
        new()
        {
            Id = "gaming-ics-service",
            Display = Display.Of(LocKey.Setting.GamingIcsService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.Share, "26.12.11", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SharedAccess", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    RiskWarning = LocKey.Setting.GamingIcsService.OptionWarning0,
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new()
                {
                    Label = LocKey.ServiceOption.ManualRecommended,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.ServiceOption.Automatic, Set = new Dictionary<string, StateValue> { ["Start"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "gaming-storage-service",
            Display = Display.Of(LocKey.Setting.GamingStorageService.Text, LocKey.SettingGroup.SystemServices, FluentIcons.HardDrive, "26.12.11", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\StorSvc", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.ServiceOption.Disabled,
                    RiskWarning = LocKey.Setting.GamingStorageService.OptionWarning0,
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
                new() { Label = LocKey.ServiceOption.ManualRecommended, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) } },
                new() { Label = LocKey.ServiceOption.Automatic, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start"] = Of(2).OrAbsent() } },
            ],
        },
        new()
        {
            Id = "gaming-task-compatibility-appraiser",
            Display = Display.Of(LocKey.Setting.GamingTaskCompatibilityAppraiser.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.DocumentCheckmark),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-program-data-updater",
            Display = Display.Of(LocKey.Setting.GamingTaskProgramDataUpdater.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.DatabaseArrowDown),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Application Experience\ProgramDataUpdater")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-ceip-consolidator",
            Display = Display.Of(LocKey.Setting.GamingTaskCeipConsolidator.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.DataLine),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-usb-ceip",
            Display = Display.Of(LocKey.Setting.GamingTaskUsbCeip.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.Usb),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-disk-diagnostic",
            Display = Display.Of(LocKey.Setting.GamingTaskDiskDiagnostic.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.HardDrive),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-feedback-dmclient",
            Display = Display.Of(LocKey.Setting.GamingTaskFeedbackDmclient.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.ChatWarning),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Feedback\Siuf\DmClient")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-feedback-dmclient-download",
            Display = Display.Of(LocKey.Setting.GamingTaskFeedbackDmclientDownload.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.ArrowDownload),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-error-reporting-queue",
            Display = Display.Of(LocKey.Setting.GamingTaskErrorReportingQueue.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.Warning),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Windows Error Reporting\QueueReporting")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-sqm",
            Display = Display.Of(LocKey.Setting.GamingTaskSqm.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.DataBarVertical),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\PI\Sqm-Tasks")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-mare-backup",
            Display = Display.Of(LocKey.Setting.GamingTaskMareBackup.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.History),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Application Experience\MareBackup")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-startup-app",
            Display = Display.Of(LocKey.Setting.GamingTaskStartupApp.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.Rocket),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Application Experience\StartupAppTask")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-maps-update",
            Display = Display.Of(LocKey.Setting.GamingTaskMapsUpdate.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.Map),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Maps\MapsUpdateTask")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) },
                },
            ],
        },
        new()
        {
            Id = "gaming-task-autochk-proxy",
            Display = Display.Of(LocKey.Setting.GamingTaskAutochkProxy.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.HardDrive),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Autochk\Proxy")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-family-safety",
            Display = Display.Of(LocKey.Setting.GamingTaskFamilySafety.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.People, preference: true),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Shell\FamilySafetyMonitor")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-power-efficiency",
            Display = Display.Of(LocKey.Setting.GamingTaskPowerEfficiency.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.Flash),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Windows\Power Efficiency Diagnostics\AnalyzeSystem")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "gaming-task-windows-ai",
            Display = Display.Of(LocKey.Setting.GamingTaskWindowsAi.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.Bot, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11], ValidatesExistence = true },
            Targets =
            [
                new TaskTarget("Task", @"\Microsoft\Windows\WindowsAI\RecallConfiguration"),
                new TaskTarget("Task2", @"\Microsoft\Windows\WindowsAI\RecallPipeline"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true), ["Task2"] = Of(true) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Task"] = Of(false), ["Task2"] = Of(false) },
                },
            ],
        },
        new()
        {
            Id = "gaming-task-office-actions-server",
            Display = Display.Of(LocKey.Setting.GamingTaskOfficeActionsServer.Text, LocKey.SettingGroup.ScheduledTasks, FluentIcons.CalendarClock, "26.04.10"),
            Availability = new() { ValidatesExistence = true },
            Targets = [new TaskTarget("Task", @"\Microsoft\Office\Office Actions Server")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Task"] = Of(true) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Task"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "visual-effects-mode",
            Display = Display.Of(LocKey.Setting.VisualEffectsMode.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.Eye, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.VisualEffectsMode.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Controls = new Dictionary<string, LocKey> { ["ui-effects"] = LocKey.Common.Disabled, ["window-animation"] = LocKey.Common.Disabled, ["taskbar-animations"] = LocKey.Common.Disabled, ["enable-peek"] = LocKey.Common.Enabled, ["menu-animation"] = LocKey.Common.Disabled, ["fade-tooltip"] = LocKey.Common.Disabled, ["fade-menu-items"] = LocKey.Common.Disabled, ["taskbar-thumbnails"] = LocKey.Common.Enabled, ["mouse-shadow"] = LocKey.Common.Disabled, ["window-shadows"] = LocKey.Common.Disabled, ["show-thumbnails"] = LocKey.Common.Enabled, ["translucent-selection"] = LocKey.Common.Enabled, ["drag-full-windows"] = LocKey.Common.Enabled, ["combo-box-animation"] = LocKey.Common.Disabled, ["font-smoothing"] = LocKey.Common.Enabled, ["smooth-scroll-listboxes"] = LocKey.Common.Enabled, ["drop-shadows"] = LocKey.Common.Disabled },
                    Set = new Dictionary<string, StateValue> { ["VisualFXSetting"] = Of(0).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Setting.VisualEffectsMode.Option1,
                    Controls = new Dictionary<string, LocKey> { ["ui-effects"] = LocKey.Common.Enabled, ["window-animation"] = LocKey.Common.Enabled, ["taskbar-animations"] = LocKey.Common.Enabled, ["enable-peek"] = LocKey.Common.Enabled, ["menu-animation"] = LocKey.Common.Enabled, ["fade-tooltip"] = LocKey.Common.Enabled, ["fade-menu-items"] = LocKey.Common.Enabled, ["taskbar-thumbnails"] = LocKey.Common.Enabled, ["mouse-shadow"] = LocKey.Common.Enabled, ["window-shadows"] = LocKey.Common.Enabled, ["show-thumbnails"] = LocKey.Common.Enabled, ["translucent-selection"] = LocKey.Common.Enabled, ["drag-full-windows"] = LocKey.Common.Enabled, ["combo-box-animation"] = LocKey.Common.Enabled, ["font-smoothing"] = LocKey.Common.Enabled, ["smooth-scroll-listboxes"] = LocKey.Common.Enabled, ["drop-shadows"] = LocKey.Common.Enabled },
                    Set = new Dictionary<string, StateValue> { ["VisualFXSetting"] = Of(1) },
                },
                new()
                {
                    Label = LocKey.Setting.VisualEffectsMode.Option2,
                    Controls = new Dictionary<string, LocKey> { ["ui-effects"] = LocKey.Common.Disabled, ["window-animation"] = LocKey.Common.Disabled, ["taskbar-animations"] = LocKey.Common.Disabled, ["enable-peek"] = LocKey.Common.Disabled, ["menu-animation"] = LocKey.Common.Disabled, ["fade-tooltip"] = LocKey.Common.Disabled, ["fade-menu-items"] = LocKey.Common.Disabled, ["taskbar-thumbnails"] = LocKey.Common.Disabled, ["mouse-shadow"] = LocKey.Common.Disabled, ["window-shadows"] = LocKey.Common.Disabled, ["show-thumbnails"] = LocKey.Common.Disabled, ["translucent-selection"] = LocKey.Common.Disabled, ["drag-full-windows"] = LocKey.Common.Disabled, ["combo-box-animation"] = LocKey.Common.Disabled, ["font-smoothing"] = LocKey.Common.Disabled, ["smooth-scroll-listboxes"] = LocKey.Common.Disabled, ["drop-shadows"] = LocKey.Common.Disabled },
                    Set = new Dictionary<string, StateValue> { ["VisualFXSetting"] = Of(2) },
                },
                new() { Label = LocKey.Setting.VisualEffectsMode.Option3, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["VisualFXSetting"] = Of(3) } },
            ],
        },
        new()
        {
            Id = "ui-effects",
            Display = Display.Of(LocKey.Setting.UiEffects.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.SlideTransition, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary) { ByteIndex = 4, BitMask = 0x02 }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(1) },
                    Effects = [new SystemParameterEffect(SystemParameter.ClientAreaAnimation, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(0) },
                    Effects = [new SystemParameterEffect(SystemParameter.ClientAreaAnimation, false)],
                },
            ],
        },
        new()
        {
            Id = "window-animation",
            Display = Display.Of(LocKey.Setting.WindowAnimation.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.WindowMultiple, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop\WindowMetrics", "MinAnimate", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["MinAnimate"] = Of("1") },
                    Effects = [new SystemParameterEffect(SystemParameter.MinimizeAnimation, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["MinAnimate"] = Of("0") },
                    Effects = [new SystemParameterEffect(SystemParameter.MinimizeAnimation, false)],
                },
            ],
        },
        new()
        {
            Id = "taskbar-animations",
            Display = Display.Of(LocKey.Setting.TaskbarAnimations.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.PanelBottom, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["TaskbarAnimations"] = Of(1) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["TaskbarAnimations"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "enable-peek",
            Display = Display.Of(LocKey.Setting.EnablePeek.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.Eye, preference: true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "EnableAeroPeek")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["EnableAeroPeek"] = Of(1) },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["EnableAeroPeek"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "menu-animation",
            Display = Display.Of(LocKey.Setting.MenuAnimation.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.LineHorizontal3, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary) { ByteIndex = 0, BitMask = 0x02 }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(1) },
                    Effects = [new SystemParameterEffect(SystemParameter.MenuAnimation, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(0) },
                    Effects = [new SystemParameterEffect(SystemParameter.MenuAnimation, false)],
                },
            ],
        },
        new()
        {
            Id = "fade-tooltip",
            Display = Display.Of(LocKey.Setting.FadeTooltip.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.TooltipQuote, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary) { ByteIndex = 1, BitMask = 0x08 }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(1) },
                    Effects = [new SystemParameterEffect(SystemParameter.ToolTipAnimation, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(0) },
                    Effects = [new SystemParameterEffect(SystemParameter.ToolTipAnimation, false)],
                },
            ],
        },
        new()
        {
            Id = "fade-menu-items",
            Display = Display.Of(LocKey.Setting.FadeMenuItems.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.SlideTextCursor, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary) { ByteIndex = 1, BitMask = 0x04 }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(1) },
                    Effects = [new SystemParameterEffect(SystemParameter.SelectionFade, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(0) },
                    Effects = [new SystemParameterEffect(SystemParameter.SelectionFade, false)],
                },
            ],
        },
        new()
        {
            Id = "taskbar-thumbnails",
            Display = Display.Of(LocKey.Setting.TaskbarThumbnails.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.ImageMultiple, preference: true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AlwaysHibernateThumbnails")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["AlwaysHibernateThumbnails"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AlwaysHibernateThumbnails"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "mouse-shadow",
            Display = Display.Of(LocKey.Setting.MouseShadow.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.Cursor, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary) { ByteIndex = 1, BitMask = 0x20 }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(1) },
                    Effects = [new SystemParameterEffect(SystemParameter.CursorShadow, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(0).OrAbsent() },
                    Effects = [new SystemParameterEffect(SystemParameter.CursorShadow, false)],
                },
            ],
        },
        new()
        {
            Id = "window-shadows",
            Display = Display.Of(LocKey.Setting.WindowShadows.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.SquareShadow, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary) { ByteIndex = 2, BitMask = 0x04 }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(1) },
                    Effects = [new SystemParameterEffect(SystemParameter.DropShadow, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(0) },
                    Effects = [new SystemParameterEffect(SystemParameter.DropShadow, false)],
                },
            ],
        },
        new()
        {
            Id = "show-thumbnails",
            Display = Display.Of(LocKey.Setting.ShowThumbnails.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.ImageStack, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "IconsOnly")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended, StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["IconsOnly"] = Of(0) } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["IconsOnly"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "translucent-selection",
            Display = Display.Of(LocKey.Setting.TranslucentSelection.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.SelectObject, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ListviewAlphaSelect")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ListviewAlphaSelect"] = Of(1) },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ListviewAlphaSelect"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "drag-full-windows",
            Display = Display.Of(LocKey.Setting.DragFullWindows.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.Drag, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "DragFullWindows", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DragFullWindows"] = Of("1") },
                    Effects = [new SystemParameterEffect(SystemParameter.DragFullWindows, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DragFullWindows"] = Of("0") },
                    Effects = [new SystemParameterEffect(SystemParameter.DragFullWindows, false)],
                },
            ],
        },
        new()
        {
            Id = "combo-box-animation",
            Display = Display.Of(LocKey.Setting.ComboBoxAnimation.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.ChevronDown, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary) { ByteIndex = 0, BitMask = 0x04 }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(1) },
                    Effects = [new SystemParameterEffect(SystemParameter.ComboBoxAnimation, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(0) },
                    Effects = [new SystemParameterEffect(SystemParameter.ComboBoxAnimation, false)],
                },
            ],
        },
        new()
        {
            Id = "font-smoothing",
            Display = Display.Of(LocKey.Setting.FontSmoothing.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.TextFontSize, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "FontSmoothing", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["FontSmoothing"] = Of("2") },
                    Effects = [new SystemParameterEffect(SystemParameter.FontSmoothing, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["FontSmoothing"] = Of("0") },
                    Effects = [new SystemParameterEffect(SystemParameter.FontSmoothing, false)],
                },
            ],
        },
        new()
        {
            Id = "smooth-scroll-listboxes",
            Display = Display.Of(LocKey.Setting.SmoothScrollListboxes.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.ListBar, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "UserPreferencesMask", RegistryValueKind.Binary) { ByteIndex = 0, BitMask = 0x08 }],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(1) },
                    Effects = [new SystemParameterEffect(SystemParameter.ListBoxSmoothScrolling, true)],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UserPreferencesMask"] = Of(0) },
                    Effects = [new SystemParameterEffect(SystemParameter.ListBoxSmoothScrolling, false)],
                },
            ],
        },
        new()
        {
            Id = "drop-shadows",
            Display = Display.Of(LocKey.Setting.DropShadows.Text, LocKey.SettingGroup.VisualEffects, FluentIcons.TextEffects, preference: true),
            Apply = new() { NotifyWindows = WindowsChange.Settings },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ListviewShadow")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ListviewShadow"] = Of(1) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ListviewShadow"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-always-show-scrollbars",
            Display = Display.Of(LocKey.Setting.ExplorerAlwaysShowScrollbars.Text, LocKey.SettingGroup.Accessibility, FluentIcons.Window, "26.11.24", true),
            Availability = new() { Builds = [BuildRange.Between(26300, int.MaxValue)] },
            Apply = new() { NotifyWindows = WindowsChange.Accessibility },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Accessibility", "DynamicScrollbars")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["DynamicScrollbars"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Between(26300, 26300)] } ],
                    Set = new Dictionary<string, StateValue> { ["DynamicScrollbars"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["DynamicScrollbars"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "gaming-narrator-hotkey",
            Display = Display.Of(LocKey.Setting.GamingNarratorHotkey.Text, LocKey.SettingGroup.Accessibility, FluentIcons.ReadAloud, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Narrator\NoRoam", "WinEnterLaunchEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["WinEnterLaunchEnabled"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["WinEnterLaunchEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "accessibility-stickykeys-hotkey",
            Display = Display.Of(LocKey.Setting.AccessibilityStickykeysHotkey.Text, LocKey.SettingGroup.Accessibility, FluentIcons.KeyboardShift, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Accessibility\StickyKeys", "Flags", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Flags"] = Of("510") } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Flags"] = Of("2") } },
            ],
        },
        new()
        {
            Id = "accessibility-filterkeys-hotkey",
            Display = Display.Of(LocKey.Setting.AccessibilityFilterkeysHotkey.Text, LocKey.SettingGroup.Accessibility, FluentIcons.Keyboard, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Accessibility\Keyboard Response", "Flags", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Flags"] = Of("126") } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Flags"] = Of("2") } },
            ],
        },
        new()
        {
            Id = "accessibility-togglekeys-hotkey",
            Display = Display.Of(LocKey.Setting.AccessibilityTogglekeysHotkey.Text, LocKey.SettingGroup.Accessibility, FluentIcons.Keyboard123, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Accessibility\ToggleKeys", "Flags", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Flags"] = Of("62") } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Flags"] = Of("34") } },
            ],
        },
        new()
        {
            Id = "accessibility-mousekeys-hotkey",
            Display = Display.Of(LocKey.Setting.AccessibilityMousekeysHotkey.Text, LocKey.SettingGroup.Accessibility, FluentIcons.Keyboard, preference: true),
            // Flags is a decimal-string bitmask; 0x04 = MKF_HOTKEYACTIVE. Fresh installs ship "62"
            // (bit set), so detection tests the bit and apply edits ONLY the bit, preserving the
            // user's other MouseKeys options.
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Accessibility\MouseKeys", "Flags", RegistryValueKind.String) { StringFlagMask = 0x04, StringFlagAbsentBase = 62 }],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Flags"] = Of(true).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Flags"] = Of(false) } },
            ],
        },
        new()
        {
            Id = "accessibility-highcontrast-hotkey",
            Display = Display.Of(LocKey.Setting.AccessibilityHighcontrastHotkey.Text, LocKey.SettingGroup.Accessibility, FluentIcons.CircleHalfFill, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Accessibility\HighContrast", "Flags", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Flags"] = Of("126") } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Flags"] = Of("4194") } },
            ],
        },
    ];

    private const string RestartTextInputHostScript = @"$f='C:\Windows\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\TextInputHost.exe'; $o=$f-replace'\.exe$','.old.exe'; if(Test-Path $o){if(Test-Path $f){Remove-Item $f -Force}; Rename-Item $o $f -Force}; Start-Process $f -ErrorAction SilentlyContinue";
}
