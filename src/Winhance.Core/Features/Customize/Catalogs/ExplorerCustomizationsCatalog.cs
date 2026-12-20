using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Customize.Catalogs;

public static class ExplorerCustomizationsCatalog
{
    public const string FeatureId = FeatureIds.Explorer;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "explorer-taskbar-all-desktops",
            Display = Display.Of(LocKey.Setting.ExplorerTaskbarAllDesktops.Text, LocKey.SettingGroup.Desktop, FluentIcons.Desktop, "26.11.24", true),
            Availability = new() { Builds = [BuildRange.Between(26300, int.MaxValue)] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "VirtualDesktopTaskbarFilter")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["VirtualDesktopTaskbarFilter"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Between(26300, 26300)] } ],
                    Set = new Dictionary<string, StateValue> { ["VirtualDesktopTaskbarFilter"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["VirtualDesktopTaskbarFilter"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-alt-tab-all-desktops",
            Display = Display.Of(LocKey.Setting.ExplorerAltTabAllDesktops.Text, LocKey.SettingGroup.Desktop, FluentIcons.WindowMultiple, "26.11.24", true),
            Availability = new() { Builds = [BuildRange.Between(26300, int.MaxValue)] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "VirtualDesktopAltTabFilter")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["VirtualDesktopAltTabFilter"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Between(26300, 26300)] } ],
                    Set = new Dictionary<string, StateValue> { ["VirtualDesktopAltTabFilter"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["VirtualDesktopAltTabFilter"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-shortcut-suffix",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShortcutSuffix.Text, LocKey.SettingGroup.Desktop, FluentIcons.Link, preference: true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer", "link", RegistryValueKind.Binary)],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationShortcutSuffix.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["link"] = Absent },
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationShortcutSuffix.Option1,
                    Set = new Dictionary<string, StateValue> { ["link"] = Of(new byte[] { 0x00, 0x00, 0x00, 0x00 }) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-shortcut-arrow",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShortcutArrow.Text, LocKey.SettingGroup.Desktop, FluentIcons.ArrowUpLeft, "26.03.26", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons", "29", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationShortcutArrow.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["29"] = Absent },
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationShortcutArrow.Option1,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["29"] = Of(@"C:\Windows\blank.ico") },
                    Effects = [new ScriptEffect(BlankIconScript, RunContext.System)],
                },
            ],
            CustomStateScripts = [new ScriptEffect(BlankIconScript, RunContext.System)],
        },
        new()
        {
            Id = "explorer-customization-desktop-icon-this-pc",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationDesktopIconThisPc.Text, LocKey.SettingGroup.Desktop, FluentIcons.Desktop, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu"], "{20D04FE0-3AEA-1069-A2D8-08002B30309D}"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["{20D04FE0-3AEA-1069-A2D8-08002B30309D}"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["{20D04FE0-3AEA-1069-A2D8-08002B30309D}"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["{20D04FE0-3AEA-1069-A2D8-08002B30309D}"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-desktop-icon-recycle-bin",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationDesktopIconRecycleBin.Text, LocKey.SettingGroup.Desktop, FluentIcons.Delete, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu"], "{645FF040-5081-101B-9F08-00AA002F954E}"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["{645FF040-5081-101B-9F08-00AA002F954E}"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["{645FF040-5081-101B-9F08-00AA002F954E}"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-desktop-icon-users-files",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationDesktopIconUsersFiles.Text, LocKey.SettingGroup.Desktop, FluentIcons.FolderPerson, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu"], "{59031A47-3F72-44A7-89C5-5595FE6B30EE}"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["{59031A47-3F72-44A7-89C5-5595FE6B30EE}"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["{59031A47-3F72-44A7-89C5-5595FE6B30EE}"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["{59031A47-3F72-44A7-89C5-5595FE6B30EE}"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-desktop-icon-control-panel",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationDesktopIconControlPanel.Text, LocKey.SettingGroup.Desktop, FluentIcons.Grid, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu"], "{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-desktop-icon-network",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationDesktopIconNetwork.Text, LocKey.SettingGroup.Desktop, FluentIcons.NetworkCheck, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu"], "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "devices-dynamic-lighting-ambient",
            Display = Display.Of(LocKey.Setting.DevicesDynamicLightingAmbient.Text, LocKey.SettingGroup.DevicesAndPeripherals, FluentIcons.LightbulbFilament, preference: true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Lighting", "AmbientLightingEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AmbientLightingEnabled"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AmbientLightingEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "devices-dynamic-lighting-foreground-app",
            Display = Display.Of(LocKey.Setting.DevicesDynamicLightingForegroundApp.Text, LocKey.SettingGroup.DevicesAndPeripherals, FluentIcons.LightbulbCircle, preference: true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Lighting", "ControlledByForegroundApp")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ControlledByForegroundApp"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ControlledByForegroundApp"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "devices-default-printer-management",
            Display = Display.Of(LocKey.Setting.DevicesDefaultPrinterManagement.Text, LocKey.SettingGroup.DevicesAndPeripherals, FluentIcons.Print, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows NT\CurrentVersion\Windows", "LegacyDefaultPrinterMode")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["LegacyDefaultPrinterMode"] = OneOf(0, -1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["LegacyDefaultPrinterMode"] = Of(1) },
                },
            ],
        },
        new()
        {
            Id = "devices-numlock-at-startup",
            Display = Display.Of(LocKey.Setting.DevicesNumlockAtStartup.Text, LocKey.SettingGroup.DevicesAndPeripherals, FluentIcons.Keyboard123, "26.10.15", true),
            Apply = new() { NotifyWindows = WindowsChange.NumLock },
            // Bit 0x02 is Num Lock; .DEFAULT is the sign-in screen's copy, and clean 26H2 ships "2147483648" there,
            // a bit Windows keeps. HKCU comes first, so it is the one read.
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Control Panel\Keyboard", @"HKEY_USERS\.DEFAULT\Control Panel\Keyboard"], "InitialKeyboardIndicators", RegistryValueKind.String) { StringFlagMask = 0x02 },
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["InitialKeyboardIndicators"] = Of(true) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["InitialKeyboardIndicators"] = Of(false).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "explorer-autoplay",
            Display = Display.Of(LocKey.Setting.ExplorerAutoplay.Text, LocKey.SettingGroup.DevicesAndPeripherals, FluentIcons.PlayCircle, "26.04.24"),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers", "DisableAutoplay"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDriveTypeAutoRun") { Overrides = true },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["DisableAutoplay"] = Of(0).OrAbsent(),
                        ["NoDriveTypeAutoRun"] = Absent,
                    },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["DisableAutoplay"] = Of(1), ["NoDriveTypeAutoRun"] = Of(255) } },
            ],
        },
        new()
        {
            Id = "devices-nearby-sharing",
            Display = Display.Of(LocKey.Setting.DevicesNearbySharing.Text, LocKey.SettingGroup.DevicesAndPeripherals, FluentIcons.Share, "26.11.17", true),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CDP", "NearShareChannelUserAuthzPolicy"),
                new RegTarget("SettingsPageNearShare", [@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CDP\SettingsPage"], "NearShareChannelUserAuthzPolicy") { ApplyOnly = true },
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CDP", "CdpSessionUserAuthzPolicy") { ApplyOnly = true },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.DevicesNearbySharing.Option0,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NearShareChannelUserAuthzPolicy"] = Of(0).OrAbsent(),
                        ["SettingsPageNearShare"] = Of(0),
                        ["CdpSessionUserAuthzPolicy"] = Of(1),
                    },
                },
                new()
                {
                    Label = LocKey.Setting.DevicesNearbySharing.Option1,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NearShareChannelUserAuthzPolicy"] = Of(1),
                        ["SettingsPageNearShare"] = Of(1),
                        ["CdpSessionUserAuthzPolicy"] = Of(1),
                    },
                },
                new()
                {
                    Label = LocKey.Setting.DevicesNearbySharing.Option2,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NearShareChannelUserAuthzPolicy"] = Of(2),
                        ["SettingsPageNearShare"] = Of(2),
                        ["CdpSessionUserAuthzPolicy"] = Of(2),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-snap-windows",
            Display = Display.Of(LocKey.Setting.ExplorerSnapWindows.Text, LocKey.SettingGroup.Multitasking, FluentIcons.LayoutCellFour, "26.10.02", true),
            Apply = new() { RequiresReboot = true },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WindowArrangementActive", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["WindowArrangementActive"] = Of("1").OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["WindowArrangementActive"] = Of("0") } },
            ],
        },
        new()
        {
            Id = "explorer-snap-suggestions",
            Display = Display.Of(LocKey.Setting.ExplorerSnapSuggestions.Text, LocKey.SettingGroup.Multitasking, FluentIcons.LayoutColumnTwoSplitRight, "26.10.02", true),
            UiParentId = "explorer-snap-windows",
            EnabledWhen = new("explorer-snap-windows", [LocKey.Common.Enabled]),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SnapAssist")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SnapAssist"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["SnapAssist"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-snap-layouts-maximize-button",
            Display = Display.Of(LocKey.Setting.ExplorerSnapLayoutsMaximizeButton.Text, LocKey.SettingGroup.Multitasking, FluentIcons.WindowMultiple, "26.10.02", true),
            UiParentId = "explorer-snap-windows",
            EnabledWhen = new("explorer-snap-windows", [LocKey.Common.Enabled]),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableSnapAssistFlyout")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["EnableSnapAssistFlyout"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["EnableSnapAssistFlyout"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-snap-layouts-top-of-screen",
            Display = Display.Of(LocKey.Setting.ExplorerSnapLayoutsTopOfScreen.Text, LocKey.SettingGroup.Multitasking, FluentIcons.PanelBottom, "26.10.02", true),
            UiParentId = "explorer-snap-windows",
            EnabledWhen = new("explorer-snap-windows", [LocKey.Common.Enabled]),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableSnapBar")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["EnableSnapBar"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["EnableSnapBar"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-snap-groups-in-switchers",
            Display = Display.Of(LocKey.Setting.ExplorerSnapGroupsInSwitchers.Text, LocKey.SettingGroup.Multitasking, FluentIcons.Tab, "26.10.02", true),
            UiParentId = "explorer-snap-windows",
            EnabledWhen = new("explorer-snap-windows", [LocKey.Common.Enabled]),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableTaskGroups")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["EnableTaskGroups"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["EnableTaskGroups"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-snap-without-edge",
            Display = Display.Of(LocKey.Setting.ExplorerSnapWithoutEdge.Text, LocKey.SettingGroup.Multitasking, FluentIcons.PanelRight, "26.10.02", true),
            UiParentId = "explorer-snap-windows",
            EnabledWhen = new("explorer-snap-windows", [LocKey.Common.Enabled]),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DITest")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DITest"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["DITest"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-open-apps-maximized",
            Display = Display.Of(LocKey.Setting.ExplorerOpenAppsMaximized.Text, LocKey.SettingGroup.Multitasking, FluentIcons.FullScreenMaximize, "26.11.17", true),
            // The October 2026 update (26100.9711 and 26200.9711) brought this to 24H2 and 25H2.
            Availability = new()
            {
                Builds =
                [
                    new BuildRange(new WinBuild(26100, 9711), new WinBuild(26100, int.MaxValue)),
                    new BuildRange(new WinBuild(26200, 9711), new WinBuild(26200, int.MaxValue)),
                    new BuildRange(new WinBuild(26300), new WinBuild(int.MaxValue, int.MaxValue)),
                ],
            },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "MaximizeWindowsByDefault")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["MaximizeWindowsByDefault"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["MaximizeWindowsByDefault"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "explorer-title-bar-window-shake",
            Display = Display.Of(LocKey.Setting.ExplorerTitleBarWindowShake.Text, LocKey.SettingGroup.Multitasking, FluentIcons.Drag, "26.11.17", true),
            // Windows 11 22H2 turned shake-to-minimize off by default; Windows 10 leaves it on with no value.
            Availability = new() { Builds = [BuildRange.Between(22621, int.MaxValue)] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisallowShaking")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["DisallowShaking"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisallowShaking"] = Of(1).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "explorer-clipboard-history",
            Display = Display.Of(LocKey.Setting.ExplorerClipboardHistory.Text, LocKey.SettingGroup.Multitasking, FluentIcons.ClipboardClock, "26.11.17", true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Clipboard", "EnableClipboardHistory")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    // Win+V is drawn by the text input host, so the panel never opens while the touch keyboard service is disabled.
                    // No reverse cascade: Manual serves Win+V as well as Automatic does, so moving the service there must not switch history off.
                    Links = [new Link("gaming-touch-keyboard-service", LinkKind.Requires, LocKey.ServiceOption.AutomaticRecommended) { ReverseCascade = false }],
                    Set = new Dictionary<string, StateValue> { ["EnableClipboardHistory"] = Of(1) },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["EnableClipboardHistory"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-launch-to",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationLaunchTo.Text, LocKey.SettingGroup.General, FluentIcons.FolderOpen, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationLaunchTo.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["LaunchTo"] = Of(2).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationLaunchTo.Option1,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["LaunchTo"] = Of(1) },
                },
                new() { Label = LocKey.Setting.ExplorerCustomizationLaunchTo.Option2, Set = new Dictionary<string, StateValue> { ["LaunchTo"] = Of(3) } },
                new() { Label = LocKey.Setting.ExplorerCustomizationLaunchTo.Option3, Set = new Dictionary<string, StateValue> { ["LaunchTo"] = Of(4) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-prelaunch",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationPrelaunch.Text, LocKey.SettingGroup.General, FluentIcons.Rocket, "26.11.17"),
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
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShouldPrelaunchFileExplorer"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Explorer", "DisableFileExplorerPrelaunch"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ShouldPrelaunchFileExplorer"] = Of(1).OrAbsent(),
                        ["DisableFileExplorerPrelaunch"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ShouldPrelaunchFileExplorer"] = Of(0),
                        ["DisableFileExplorerPrelaunch"] = Of(1),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-browse-folders",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationBrowseFolders.Text, LocKey.SettingGroup.General, FluentIcons.FolderList, preference: true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\CabinetState", "Settings", RegistryValueKind.Binary) { ByteIndex = 4, BitMask = 0x20 },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationBrowseFolders.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Settings"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Setting.ExplorerCustomizationBrowseFolders.Option1, Set = new Dictionary<string, StateValue> { ["Settings"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-click-items",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationClickItems.Text, LocKey.SettingGroup.General, FluentIcons.CursorClick, preference: true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer", "ShellState", RegistryValueKind.Binary) { ByteIndex = 4, BitMask = 0x20 },
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer", "IconUnderline"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationClickItems.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ShellState"] = Of(1),
                        ["IconUnderline"] = Of(3).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationClickItems.Option1,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ShellState"] = Of(0),
                        ["IconUnderline"] = Of(3).OrAbsent(),
                    },
                },
                new() { Label = LocKey.Setting.ExplorerCustomizationClickItems.Option2, Set = new Dictionary<string, StateValue> { ["ShellState"] = Of(0), ["IconUnderline"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-recent-files",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowRecentFiles.Text, LocKey.SettingGroup.General, FluentIcons.DocumentTextClock),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecommendations"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ShowRecent"] = Of(1).OrAbsent(),
                        ["ShowRecommendations"] = Of(1).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ShowRecent"] = Of(0),
                        ["ShowRecommendations"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-frequent-folders",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowFrequentFolders.Text, LocKey.SettingGroup.General, FluentIcons.History),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowFrequent"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowFrequent"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-office-files",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowOfficeFiles.Text, LocKey.SettingGroup.General, FluentIcons.DocumentGlobe),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowCloudFilesInQuickAccess")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowCloudFilesInQuickAccess"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShowCloudFilesInQuickAccess"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-thumbnails",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowThumbnails.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.ImageOff, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "IconsOnly")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["IconsOnly"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["IconsOnly"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-menus",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowMenus.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.WindowApps, preference: true),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "AlwaysShowMenus")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["AlwaysShowMenus"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AlwaysShowMenus"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-item-space",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationItemSpace.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.TextDensity, preference: true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["UseCompactMode"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["UseCompactMode"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-icon-thumbnails",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationIconThumbnails.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.DocumentImage, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTypeOverlay")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ShowTypeOverlay"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowTypeOverlay"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-icon-cache-size",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationIconCacheSize.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.ArrowSync, "26.06.08", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer", "MaxCachedIcons", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationIconCacheSize.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["MaxCachedIcons"] = Absent },
                },
                new() { Label = LocKey.Setting.ExplorerCustomizationIconCacheSize.Option1, Set = new Dictionary<string, StateValue> { ["MaxCachedIcons"] = Of("4096") } },
                new() { Label = LocKey.Setting.ExplorerCustomizationIconCacheSize.Option2, Set = new Dictionary<string, StateValue> { ["MaxCachedIcons"] = Of("8192") } },
            ],
        },
        new()
        {
            Id = "explorer-customization-thumbnail-cache-cleanup",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationThumbnailCacheCleanup.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.ImageMultiple, "26.06.08", true),
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\Thumbnail Cache", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\Thumbnail Cache"], "Autorun"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Autorun"] = OneOf(3, 1) },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["Autorun"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-folder-view",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationFolderView.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.FolderList, "26.10.14", true),
            Apply = new() { RequiresConfirmation = true, Restart = new RestartProcess("Explorer") },
            Targets =
            [
                // NotSpecified opens every folder as General items, Downloads included, so the General items view below is
                // the one view every folder gets. Measured in the 26H2 VM after an Explorer restart. A folder with a saved
                // view keeps it, which is why each state clears the saved views.
                new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType", RegistryValueKind.String),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell\{5C4F28B5-F869-4E84-8E60-F11DB97C5CC7}", "Mode"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell\{5C4F28B5-F869-4E84-8E60-F11DB97C5CC7}", "LogicalViewMode"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell\{5C4F28B5-F869-4E84-8E60-F11DB97C5CC7}", "IconSize"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Absent, ["Mode"] = Absent, ["LogicalViewMode"] = Absent, ["IconSize"] = Absent },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option1,
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Of("NotSpecified"), ["Mode"] = Of(1), ["LogicalViewMode"] = Of(3), ["IconSize"] = Of(256) },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option2,
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Of("NotSpecified"), ["Mode"] = Of(1), ["LogicalViewMode"] = Of(3), ["IconSize"] = Of(96) },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option3,
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Of("NotSpecified"), ["Mode"] = Of(1), ["LogicalViewMode"] = Of(3), ["IconSize"] = Of(48) },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option4,
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Of("NotSpecified"), ["Mode"] = Of(1), ["LogicalViewMode"] = Of(3), ["IconSize"] = Of(16) },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option5,
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Of("NotSpecified"), ["Mode"] = Of(3), ["LogicalViewMode"] = Of(4), ["IconSize"] = Of(16) },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option6,
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Of("NotSpecified"), ["Mode"] = Of(4), ["LogicalViewMode"] = Of(1), ["IconSize"] = Of(16) },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option7,
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Of("NotSpecified"), ["Mode"] = Of(6), ["LogicalViewMode"] = Of(2), ["IconSize"] = Of(48) },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationFolderView.Option8,
                    Set = new Dictionary<string, StateValue> { ["FolderType"] = Of("NotSpecified"), ["Mode"] = Of(8), ["LogicalViewMode"] = Of(5), ["IconSize"] = Of(32) },
                    Effects = [new ScriptEffect(ResetFolderBagsScript, RunContext.User)],
                },
                new() { Label = LocKey.Setting.ExplorerCustomizationFolderView.Option9 },
            ],
            Detector = new FolderViewDetector(LocKey.Setting.ExplorerCustomizationFolderView.Option0, LocKey.Setting.ExplorerCustomizationFolderView.Option9),
        },
        new()
        {
            Id = "explorer-customization-folder-tips",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationFolderTips.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.DocumentEndnote, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "FolderContentsInfoTip")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["FolderContentsInfoTip"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["FolderContentsInfoTip"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-full-path",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationFullPath.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.PanelTopExpand, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\CabinetState", "FullPath")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["FullPath"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["FullPath"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-hidden-files",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowHiddenFiles.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.Eye, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Hidden"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    // Clean installs ship Hidden=2 (Explorer's Folder Options "don't show" write, all three
                    // clean-install fixtures); 0 is the legacy Winhance write. Both hide (Explorer shows
                    // only on Hidden=1). Write payload stays 0 (first value).
                    Set = new Dictionary<string, StateValue> { ["Hidden"] = OneOf(0, 2) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-hide-empty-drives",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationHideEmptyDrives.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.HardDrive, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideDrivesWithNoMedia")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["HideDrivesWithNoMedia"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["HideDrivesWithNoMedia"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-file-ext",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowFileExt.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.DocumentQuestionMark, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["HideFileExt"] = Of(0) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.WindowsDefault], IsFallback = true, Set = new Dictionary<string, StateValue> { ["HideFileExt"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-lnk-extension",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowLnkExtension.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.DocumentQuestionMark, "26.04.21", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Classes\lnkfile", "NeverShowExt", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Links = [new Link("explorer-customization-show-file-ext", LinkKind.Requires, LocKey.Common.Enabled)],
                    Set = new Dictionary<string, StateValue> { ["NeverShowExt"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.WindowsDefault, StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["NeverShowExt"] = Of("") } },
            ],
        },
        new()
        {
            Id = "explorer-customization-hide-merge-conflicts",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationHideMergeConflicts.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.FolderSwap, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideMergeConflicts")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["HideMergeConflicts"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["HideMergeConflicts"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-hide-protected-files",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationHideProtectedFiles.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.EyeOff, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSuperHidden")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["ShowSuperHidden"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShowSuperHidden"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-separate-process",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationSeparateProcess.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.WindowMultiple, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SeparateProcess")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["SeparateProcess"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SeparateProcess"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-persist-browsers",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationPersistBrowsers.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.WindowAd, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "PersistBrowsers")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["PersistBrowsers"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["PersistBrowsers"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["PersistBrowsers"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-drive-letters",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowDriveLetters.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.HardDrive, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowDriveLettersFirst")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ShowDriveLettersFirst"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowDriveLettersFirst"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-compressed-color",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationCompressedColor.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.DocumentLock, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowEncryptCompressedColor")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["ShowEncryptCompressedColor"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShowEncryptCompressedColor"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-popup-descriptions",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationPopupDescriptions.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.TooltipQuote, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowInfoTip")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended, StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowInfoTip"] = Of(1) } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowInfoTip"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-preview-handlers",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationPreviewHandlers.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.PreviewLink, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowPreviewHandlers")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowPreviewHandlers"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShowPreviewHandlers"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-status-bar",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationStatusBar.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.PanelBottom, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowStatusBar")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ShowStatusBar"] = Of(1) },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowStatusBar"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-disable-sync-provider-notifications",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationDisableSyncProviderNotifications.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.CloudSync, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowSyncProviderNotifications"] = Absent } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShowSyncProviderNotifications"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-checkbox-select",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationCheckboxSelect.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.CheckboxChecked, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "AutoCheckSelect")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["AutoCheckSelect"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AutoCheckSelect"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-sharing-wizard",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationSharingWizard.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.ShareAndroid, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SharingWizardOn")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SharingWizardOn"] = Absent } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["SharingWizardOn"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-typing-behavior",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationTypingBehavior.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.Keyboard, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TypeAhead")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerCustomizationTypingBehavior.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TypeAhead"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Setting.ExplorerCustomizationTypingBehavior.Option1, Set = new Dictionary<string, StateValue> { ["TypeAhead"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "explorer-long-file-paths",
            Display = Display.Of(LocKey.Setting.ExplorerLongFilePaths.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.Script, preference: true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["LongPathsEnabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["LongPathsEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "explorer-ntfs-8dot3-names",
            Display = Display.Of(LocKey.Setting.ExplorerNtfs8dot3Names.Text, LocKey.SettingGroup.FilesAndFolders, FluentIcons.HardDrive, "26.12.11", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisable8dot3NameCreation")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.ExplorerNtfs8dot3Names.Option0,
                    Roles = [StateRole.WindowsDefault, StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["NtfsDisable8dot3NameCreation"] = Of(2).OrAbsent() },
                },
                new() { Label = LocKey.Setting.ExplorerNtfs8dot3Names.Option1, Set = new Dictionary<string, StateValue> { ["NtfsDisable8dot3NameCreation"] = Of(1) } },
                new() { Label = LocKey.Setting.ExplorerNtfs8dot3Names.Option2, Set = new Dictionary<string, StateValue> { ["NtfsDisable8dot3NameCreation"] = Of(3) } },
                new() { Label = LocKey.Setting.ExplorerNtfs8dot3Names.Option3, Set = new Dictionary<string, StateValue> { ["NtfsDisable8dot3NameCreation"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-enable-photo-viewer",
            Display = Display.Of(LocKey.Setting.ExplorerEnablePhotoViewer.Text, LocKey.SettingGroup.FileAssociations, FluentIcons.Image, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\.bmp", "", RegistryValueKind.String)],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Set = new Dictionary<string, StateValue> { [""] = Of("PhotoViewer.FileAssoc.Tiff") },
                    Effects = [ new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_CURRENT_USER\SOFTWARE\Classes\.bmp]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.cr2]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.dib]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.gif]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.ico]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.jfif]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.jpe]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.jpeg]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.jpg]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.jxr]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.png]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.tif]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.tiff]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Classes\.wdp]
@=""PhotoViewer.FileAssoc.Tiff""

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.bmp\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.cr2\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.dib\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.gif\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.ico\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jfif\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpe\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpeg\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpg\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jxr\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.png\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.tif\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.tiff\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):

[HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.wdp\OpenWithProgids]
""PhotoViewer.FileAssoc.Tiff""=hex(0):
") ],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { [""] = Absent },
                    Effects = [ new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_CURRENT_USER\SOFTWARE\Classes\.bmp]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.cr2]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.dib]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.gif]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.ico]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.jfif]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.jpe]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.jpeg]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.jpg]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.jxr]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.png]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.tif]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.tiff]
[-HKEY_CURRENT_USER\SOFTWARE\Classes\.wdp]

[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.bmp\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.cr2\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.dib\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.gif\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.ico\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jfif\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpe\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpeg\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpg\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jxr\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.png\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.tif\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.tiff\OpenWithProgids]
[-HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.wdp\OpenWithProgids]
") ],
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-legacy-notepad",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationLegacyNotepad.Text, LocKey.SettingGroup.FileAssociations, FluentIcons.NotepadEdit, "26.04.03", true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Applications\notepad.exe", "NoOpenWith", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\notepad.exe", "UseFilter"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NoOpenWith"] = Absent,
                        ["UseFilter"] = Of(0),
                    },
                    Effects = [ new ScriptEffect(@"
$appPathsKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\App Paths\notepad.exe'
if (Test-Path $appPathsKey) {
    Remove-Item -Path $appPathsKey -Force
}", RunContext.User) ],
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NoOpenWith"] = Of(""),
                        ["UseFilter"] = Of(1),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-notepad-word-wrap",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNotepadWordWrap.Text, LocKey.SettingGroup.FileAssociations, FluentIcons.TextWrap, "26.10.14", true),
            UiParentId = "explorer-customization-legacy-notepad",
            EnabledWhen = new("explorer-customization-legacy-notepad", [LocKey.Common.Enabled]),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Notepad", "fWrap")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["fWrap"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["fWrap"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-notepad-status-bar",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNotepadStatusBar.Text, LocKey.SettingGroup.FileAssociations, FluentIcons.PanelBottom, "26.10.14", true),
            UiParentId = "explorer-customization-legacy-notepad",
            EnabledWhen = new("explorer-customization-legacy-notepad", [LocKey.Common.Enabled]),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Notepad", "StatusBar")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["StatusBar"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["StatusBar"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "explorer-customization-thispc-folder-desktop",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationThispcFolderDesktop.Text, LocKey.SettingGroup.ThisPCFolders, FluentIcons.Desktop, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"], "HiddenByDefault") { AppliesTo = [BuildRange.Windows11] },
                new RegTarget("KeyExists", [@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"], null, RegistryValueKind.None) { AppliesTo = [BuildRange.Windows10] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    // Windows 10 shows the This PC folders by default (namespace key present); Windows 11 hides
                    // them (HiddenByDefault=1). The merged setting carries BOTH per-OS defaults as build-scoped
                    // WindowsDefault roles so bulk "Reset to Defaults" resolves the correct one on the live OS.
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(0), ["KeyExists"] = Exists },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(1), ["KeyExists"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-thispc-folder-documents",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationThispcFolderDocuments.Text, LocKey.SettingGroup.ThisPCFolders, FluentIcons.Document, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{D3162B92-9365-467A-956B-92703ACA08AF}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{D3162B92-9365-467A-956B-92703ACA08AF}"], "HiddenByDefault") { AppliesTo = [BuildRange.Windows11] },
                new RegTarget("KeyExists", [@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{D3162B92-9365-467A-956B-92703ACA08AF}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{D3162B92-9365-467A-956B-92703ACA08AF}"], null, RegistryValueKind.None) { AppliesTo = [BuildRange.Windows10] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    // Windows 10 shows the This PC folders by default (namespace key present); Windows 11 hides
                    // them (HiddenByDefault=1). The merged setting carries BOTH per-OS defaults as build-scoped
                    // WindowsDefault roles so bulk "Reset to Defaults" resolves the correct one on the live OS.
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(0), ["KeyExists"] = Exists },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(1), ["KeyExists"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-thispc-folder-downloads",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationThispcFolderDownloads.Text, LocKey.SettingGroup.ThisPCFolders, FluentIcons.ArrowDownload, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{088E3905-0323-4B02-9826-5D99428E115F}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{088E3905-0323-4B02-9826-5D99428E115F}"], "HiddenByDefault") { AppliesTo = [BuildRange.Windows11] },
                new RegTarget("KeyExists", [@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{088E3905-0323-4B02-9826-5D99428E115F}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{088E3905-0323-4B02-9826-5D99428E115F}"], null, RegistryValueKind.None) { AppliesTo = [BuildRange.Windows10] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    // Windows 10 shows the This PC folders by default (namespace key present); Windows 11 hides
                    // them (HiddenByDefault=1). The merged setting carries BOTH per-OS defaults as build-scoped
                    // WindowsDefault roles so bulk "Reset to Defaults" resolves the correct one on the live OS.
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(0), ["KeyExists"] = Exists },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(1), ["KeyExists"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-thispc-folder-music",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationThispcFolderMusic.Text, LocKey.SettingGroup.ThisPCFolders, FluentIcons.MusicNote1, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{3DFDF296-DBEC-4FB4-81D1-6A3438BCF4DE}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{3DFDF296-DBEC-4FB4-81D1-6A3438BCF4DE}"], "HiddenByDefault") { AppliesTo = [BuildRange.Windows11] },
                new RegTarget("KeyExists", [@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{3DFDF296-DBEC-4FB4-81D1-6A3438BCF4DE}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{3DFDF296-DBEC-4FB4-81D1-6A3438BCF4DE}"], null, RegistryValueKind.None) { AppliesTo = [BuildRange.Windows10] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    // Windows 10 shows the This PC folders by default (namespace key present); Windows 11 hides
                    // them (HiddenByDefault=1). The merged setting carries BOTH per-OS defaults as build-scoped
                    // WindowsDefault roles so bulk "Reset to Defaults" resolves the correct one on the live OS.
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(0), ["KeyExists"] = Exists },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(1), ["KeyExists"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-thispc-folder-pictures",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationThispcFolderPictures.Text, LocKey.SettingGroup.ThisPCFolders, FluentIcons.Image, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{24AD3AD4-A569-4530-98E1-AB02F9417AA8}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{24AD3AD4-A569-4530-98E1-AB02F9417AA8}"], "HiddenByDefault") { AppliesTo = [BuildRange.Windows11] },
                new RegTarget("KeyExists", [@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{24AD3AD4-A569-4530-98E1-AB02F9417AA8}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{24AD3AD4-A569-4530-98E1-AB02F9417AA8}"], null, RegistryValueKind.None) { AppliesTo = [BuildRange.Windows10] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    // Windows 10 shows the This PC folders by default (namespace key present); Windows 11 hides
                    // them (HiddenByDefault=1). The merged setting carries BOTH per-OS defaults as build-scoped
                    // WindowsDefault roles so bulk "Reset to Defaults" resolves the correct one on the live OS.
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(0), ["KeyExists"] = Exists },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(1), ["KeyExists"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-thispc-folder-videos",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationThispcFolderVideos.Text, LocKey.SettingGroup.ThisPCFolders, FluentIcons.Video, "26.06.01", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{F86FA3AB-70D2-4FC7-9C99-FCBF05467F3A}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{F86FA3AB-70D2-4FC7-9C99-FCBF05467F3A}"], "HiddenByDefault") { AppliesTo = [BuildRange.Windows11] },
                new RegTarget("KeyExists", [@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{F86FA3AB-70D2-4FC7-9C99-FCBF05467F3A}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{F86FA3AB-70D2-4FC7-9C99-FCBF05467F3A}"], null, RegistryValueKind.None) { AppliesTo = [BuildRange.Windows10] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    // Windows 10 shows the This PC folders by default (namespace key present); Windows 11 hides
                    // them (HiddenByDefault=1). The merged setting carries BOTH per-OS defaults as build-scoped
                    // WindowsDefault roles so bulk "Reset to Defaults" resolves the correct one on the live OS.
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows10] } ],
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(0), ["KeyExists"] = Exists },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Windows11] } ],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["HiddenByDefault"] = Of(1), ["KeyExists"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-3d-objects",
            Display = Display.Of(LocKey.Setting.ExplorerCustomization3dObjects.Text, LocKey.SettingGroup.ThisPCFolders, FluentIcons.Cube),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Targets =
            [
                new RegTarget("KeyExists", [@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{0DB7E03F-FC29-4DC6-9020-FF41B59E513A}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{0DB7E03F-FC29-4DC6-9020-FF41B59E513A}"], null, RegistryValueKind.None),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["KeyExists"] = Exists } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["KeyExists"] = Absent } },
            ],
        },
        new()
        {
            Id = "explorer-customization-home-folder",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationHomeFolder.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.Home),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{f874310e-b6b7-47dc-bc84-b9e6b38f5903}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Of(1).OrAbsent(),
                        ["{f874310e-b6b7-47dc-bc84-b9e6b38f5903}"] = Of(0).OrAbsent(),
                        ["HiddenByDefault"] = Of(0).OrAbsent(),
                    },
                    ResetSet = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Absent,
                        ["{f874310e-b6b7-47dc-bc84-b9e6b38f5903}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Of(0),
                        ["{f874310e-b6b7-47dc-bc84-b9e6b38f5903}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-gallery",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationGallery.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.ImageMultiple),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Of(1).OrAbsent(),
                        ["{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}"] = Of(0).OrAbsent(),
                        ["HiddenByDefault"] = Of(0).OrAbsent(),
                    },
                    ResetSet = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Absent,
                        ["{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Of(0),
                        ["{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-show-availability-status",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationShowAvailabilityStatus.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.CloudSync),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "NavPaneShowAllCloudStates")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["NavPaneShowAllCloudStates"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["NavPaneShowAllCloudStates"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["NavPaneShowAllCloudStates"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-expand-current",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavExpandCurrent.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.TextBulletListTree, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "NavPaneExpandToCurrentFolder")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["NavPaneExpandToCurrentFolder"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["NavPaneExpandToCurrentFolder"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-show-all-folders",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavShowAllFolders.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.FolderMultiple, preference: true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "NavPaneShowAllFolders")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Links =
                    [
                        new Link("explorer-customization-nav-saf-desktop", LinkKind.Enables, LocKey.Common.Enabled) { ReverseCascade = false, Force = true },
                        new Link("explorer-customization-nav-saf-documents", LinkKind.Enables, LocKey.Common.Enabled) { ReverseCascade = false, Force = true },
                        new Link("explorer-customization-nav-saf-downloads", LinkKind.Enables, LocKey.Common.Enabled) { ReverseCascade = false, Force = true },
                        new Link("explorer-customization-nav-saf-music", LinkKind.Enables, LocKey.Common.Enabled) { ReverseCascade = false, Force = true },
                        new Link("explorer-customization-nav-saf-pictures", LinkKind.Enables, LocKey.Common.Enabled) { ReverseCascade = false, Force = true },
                        new Link("explorer-customization-nav-saf-videos", LinkKind.Enables, LocKey.Common.Enabled) { ReverseCascade = false, Force = true },
                        new Link("explorer-customization-nav-show-libraries", LinkKind.Enables, LocKey.Common.Enabled) { ReverseCascade = false, Force = true },
                    ],
                    Set = new Dictionary<string, StateValue> { ["NavPaneShowAllFolders"] = Of(1) },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["NavPaneShowAllFolders"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["NavPaneShowAllFolders"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-saf-desktop",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavSafDesktop.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.Desktop, "26.04.07", true),
            UiParentId = "explorer-customization-nav-show-all-folders",
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-saf-documents",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavSafDocuments.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.Document, "26.04.07", true),
            UiParentId = "explorer-customization-nav-show-all-folders",
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{A8CDFF1C-4878-43be-B5FD-F8091C1C60D0}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{A8CDFF1C-4878-43be-B5FD-F8091C1C60D0}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{A8CDFF1C-4878-43be-B5FD-F8091C1C60D0}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{A8CDFF1C-4878-43be-B5FD-F8091C1C60D0}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-saf-downloads",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavSafDownloads.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.ArrowDownload, "26.04.07", true),
            UiParentId = "explorer-customization-nav-show-all-folders",
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{374DE290-123F-4565-9164-39C4925E467B}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{374DE290-123F-4565-9164-39C4925E467B}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{374DE290-123F-4565-9164-39C4925E467B}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{374DE290-123F-4565-9164-39C4925E467B}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-saf-music",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavSafMusic.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.MusicNote1, "26.04.07", true),
            UiParentId = "explorer-customization-nav-show-all-folders",
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{1CF1260C-4DD0-4ebb-811F-33C572699FDE}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{1CF1260C-4DD0-4ebb-811F-33C572699FDE}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{1CF1260C-4DD0-4ebb-811F-33C572699FDE}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{1CF1260C-4DD0-4ebb-811F-33C572699FDE}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-saf-pictures",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavSafPictures.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.Image, "26.04.07", true),
            UiParentId = "explorer-customization-nav-show-all-folders",
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{3ADD1653-EB32-4cb0-BBD7-DFA0ABB5ACCA}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{3ADD1653-EB32-4cb0-BBD7-DFA0ABB5ACCA}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{3ADD1653-EB32-4cb0-BBD7-DFA0ABB5ACCA}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{3ADD1653-EB32-4cb0-BBD7-DFA0ABB5ACCA}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-saf-videos",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavSafVideos.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.Video, "26.04.07", true),
            UiParentId = "explorer-customization-nav-show-all-folders",
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{A0953C92-50DC-43bf-BE83-3742FED03C9C}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{A0953C92-50DC-43bf-BE83-3742FED03C9C}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{A0953C92-50DC-43bf-BE83-3742FED03C9C}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["{A0953C92-50DC-43bf-BE83-3742FED03C9C}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-show-libraries",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavShowLibraries.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.Library, preference: true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\CLSID\{031E4825-7B94-4dc3-B131-E946B44C8DD5}", "System.IsPinnedToNameSpaceTree"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum", "{031E4825-7B94-4dc3-B131-E946B44C8DD5}"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{031E4825-7B94-4dc3-B131-E946B44C8DD5}", "HiddenByDefault"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Of(1),
                        ["{031E4825-7B94-4dc3-B131-E946B44C8DD5}"] = Of(0),
                        ["HiddenByDefault"] = Of(0),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Of(0).OrAbsent(),
                        ["{031E4825-7B94-4dc3-B131-E946B44C8DD5}"] = Of(1).OrAbsent(),
                        ["HiddenByDefault"] = Of(1).OrAbsent(),
                    },
                    ResetSet = new Dictionary<string, StateValue>
                    {
                        ["System.IsPinnedToNameSpaceTree"] = Absent,
                        ["{031E4825-7B94-4dc3-B131-E946B44C8DD5}"] = Absent,
                        ["HiddenByDefault"] = Absent,
                    },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-nav-recycle-bin",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNavRecycleBin.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.Delete, "26.12.15", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Classes\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}", "System.IsPinnedToNameSpaceTree")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["System.IsPinnedToNameSpaceTree"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["System.IsPinnedToNameSpaceTree"] = Of(0).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["System.IsPinnedToNameSpaceTree"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "explorer-customization-duplicate-removable-drives",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationDuplicateRemovableDrives.Text, LocKey.SettingGroup.NavigationPane, FluentIcons.Usb, "26.04.09", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget("KeyExists", [@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\DelegateFolders\{F5FB2C77-0E2F-4A16-A381-3E560C68BC83}", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\DelegateFolders\{F5FB2C77-0E2F-4A16-A381-3E560C68BC83}"], null, RegistryValueKind.None),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["KeyExists"] = Exists } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["KeyExists"] = Absent } },
            ],
        },
        new()
        {
            Id = "explorer-customization-netplwiz-auto-login",
            Display = Display.Of(LocKey.Setting.ExplorerCustomizationNetplwizAutoLogin.Text, LocKey.SettingGroup.Network, FluentIcons.PersonKey, "26.04.03", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\PasswordLess\Device", "DevicePasswordLessBuildVersion")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["DevicePasswordLessBuildVersion"] = Of(0) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DevicePasswordLessBuildVersion"] = Of(2) },
                },
            ],
        },
    ];

    private const string BlankIconScript = @"
$icoPath = ""$env:SystemRoot\blank.ico""
if (-not (Test-Path $icoPath)) {
    $b64='AAABAAEAAAAAAAEAIAC5BwAAFgAAAIlQTkcNChoKAAAADUlIRFIAAAEAAAABAAgGAAAAXHKoZgAAB4BJREFUeNrt3eGSmzYAhVFnp+//xJlM67ZJ3Y0XkJBA0j1nJn+yDggEnzG2N98eQKxvdw8AuI8AQDABgGACAMEEAIIJAAQTAAgmABBMACCYAEAwAYBgAgDBBACCCQAEEwAIJgAQTAAgmABAMAGAYAIAwQQAggkABBMACCYAEEwAIJgAQDABgGACAMEEAIIJAAQTAAgmABBMACCYAEAwAYBgAgDBBACCJQXg48Bjftw9SLjSSgHYO8GPnNwfBY+F6c0cgM8nfMuT9qPx8mBIMwbgqmdpVwMsb7YA3PHM7GqAZc0UgDtPRBFgSTMEYJRLcRFgOSMHYJQT/3U8o4wFmhg1AKOebKOOC6qMGICRT7KRxwbFBGC98cFhowVghpNrhjHCIQKw9jhh00gBGO2u/95YZxgnbBKAc+OdZazw1igB+HkyzXRSzTRWeGuEAHw+kWY6sWYaK/xGANqOneuZgxPuDsC7yZtpQmca66rMwQkC0GcbuI79f4IA9NkGrmUOKglAn23gWuag0ogB2Pr7Ec001lWZg0oC0G8buJZ5qCAAfbeD65iDCgLQdzu4jjmoIAB9t4NrmYdCowZg72ejmWmsKzMPhQSg/3ZwHfNQ6O4AbJlpMmca68rMQyEByBvrysxDIQHIG+vqzEUBAcgb6+rMRYGRA/A0y2TOMs4E5qKAAGSNM4G5KCAAWeNMYC4KCEDGGJOYjwICsPb4UpmXgwRg7fGlMi8HCcCaY0tnbg4SgLXGxT/Mz0ECUDemx4Dj4j8jHjdDEoC5x8N75ukgATg+jscgY+GYUY6doQnA/vofN4+BOncfO1MQgDHXzXnm7wABeL/Oxw3rpS0BOEAA/r+ux4Xroy8BOGD0ADx97Py8dpI/L9fBsh4R2DF6AD7+/fN95zE/dn7+jgNjfQKwY4YAPO1N4tZVggMglwDsmCEANZNo0nkSgB2jB+CpZhLd0ONJAHasGoDXf/s48e+ZnwhsWD0ALZfBnMz9hhkC8CQC1DLvGwSA1Zn3DUkBaLkc5mHON6QFoPWyGJ/53pAYgB7LY2zm+wsCQALz/YVZAvAkAtQy119IDkCvZTIe8/yF9AD0XO679XzmoLyGAHxBAPove2v5DsxyryEt2Xf29RsC0H/5W8tNOShb/vKV2u93pOzrIgLQd/lHlrn6gfl5+858Qevnsmq/Ibryfq4iAP3WcXRZR36j0dHlvBrhYG/90kcAGhOAPusoPanPvkwoWd5Verz0aXH1wAsB6LOeVs/qPx/7eJSfTHcf8C0DUHvjb7R9MpyZAvA0w1XA0Wfsx8H1bD221Ul29YesagLgy2AdCEDb9ZRerp+NRYsTrcdvTbryCqjluHrvl+EIQNv19ArAuxtfLd5hKB1Lj32w9ZhH4/EJwCcC0G5dtQf+0ZO05mQteYlw1w3QksdcFYEz7zZMRQDarW/EAGw9tmYsLfZDi58/TozzjquiYQlAm/X1fFZ7d0COGoDak7vmLn+Pl2m9ojis2QLwNOLLgLOve0sv1R+F+6D15w5Kt/HMjcya9dWOccS3U7sSgDbr63nZ2+qjtEevHlqdkHvP6q1usrW4V9NznwxNANqs7+obX2ee+a4IwF7QHifWcXbMtTc/l4yAALRZX82l794yWl82l9w/6PFR3aP7oudbsO8eJwCTuWMiau9M3/WR15Ix1mzv1pg/vnhcz5t7tdvW6q3eaT8zIADt1tnqN/70PJhava3ZM1Sfl39E7Ul8xf2Doc0YgDtMPckNt3naZ7ovtqvFuwhTHxsCcMzUk3xyu1+tsA8E4IUAHDf1RPNLi4/5LvNpQQE4buqJ5pcWL2OW+a6AAJRZ4TVwupYfQGqxnFsJQJklJj3c9M/ajfx9LAsAaQTgZR8IAGR4+9kNAYC1bb5sFQBYS9FnNwQA5nX64+cCAPNo/slMAYAxtfpy2SYBgPtsfevxkrcqBQDaO/p15ts/jyAAUG7vBL/9xD5KAOBrZ3+70fAEgHS3vw6/kwCQIPok3yIArGT5S/bWBIDZeDZvSAAYzTJ32GcgAFzNCT4QAaA1J/hEBIBabrgtQADY4obb4gSAJ8/mj8cff/35fvcgriYAOTyb8xsBWI9ncw4TgPmt+P/3cREBgGACAMEEAIIJAAQTAAgmABBMACCYAEAwAYBgAgDBBACCCQAEEwAIJgAQTAAgmABAMAGAYAIAwQQAggkABBMACCYAEEwAIJgAQDABgGACAMEEAIIJAAQTAAgmABBMACCYAEAwAYBgAgDBBACCCQAEEwAIJgAQTAAgmABAMAGAYAIAwQQAggkABBMACCYAEEwAIJgAQDABgGACAMEEAIIJAAQTAAgmABBMACCYAEAwAYBgAgDBBACCCQAEEwAIJgAQTAAgmABAMAGAYAIAwQQAggkABBMACCYAEEwAIJgAQDABgGACAMEEAIIJAAQTAAgmABBMACCYAEAwAYBgAgDBBACCCQAEEwAIJgAQTAAgmABAMAGAYAIAwQQAggkABBMACCYAEEwAIJgAQDABgGACAMEEAIIJAAQTAAgmABBMACCYAEAwAYBgAgDB/gRG/ewS3uwoeAAAAABJRU5ErkJggg=='
    [IO.File]::WriteAllBytes($icoPath,[Convert]::FromBase64String($b64))
}";

    private const string ResetFolderBagsScript = @"
$shell = 'HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell'
Get-ChildItem ""$shell\Bags"" -ErrorAction SilentlyContinue | Where-Object PSChildName -ne 'AllFolders' | Remove-Item -Recurse -Force
Remove-Item ""$shell\BagMRU"" -Recurse -Force -ErrorAction SilentlyContinue";
}
