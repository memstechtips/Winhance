using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Customize.Catalogs;

public static class TaskbarCustomizationsCatalog
{
    public const string FeatureId = FeatureIds.Taskbar;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "taskbar-clean",
            Display = Display.Of(LocKey.Setting.TaskbarClean.Text, LocKey.SettingGroup.Layout, FluentIcons.Broom, preference: true),
            Apply = new() { RequiresConfirmation = true, Restart = new RestartProcess("Explorer") },
            Effects =
            [
                new RegistryWriteEffect(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband", "Favorites", RegistryValueKind.Binary, Array.Empty<byte>()),
            ],
        },
        new()
        {
            Id = "taskbar-search-box-11",
            Display = Display.Of(LocKey.Setting.TaskbarSearchBox11.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.Search, preference: true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.TaskbarSearchBox11.Option0,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["SearchboxTaskbarMode"] = Of(0) },
                },
                new() { Label = LocKey.Setting.TaskbarSearchBox11.Option1, Set = new Dictionary<string, StateValue> { ["SearchboxTaskbarMode"] = Of(1) } },
                new() { Label = LocKey.Setting.TaskbarSearchBox11.Option2, Set = new Dictionary<string, StateValue> { ["SearchboxTaskbarMode"] = Of(3) } },
                new()
                {
                    Label = LocKey.Setting.TaskbarSearchBox11.Option3,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["SearchboxTaskbarMode"] = Of(2).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "taskbar-search-box-10",
            Display = Display.Of(LocKey.Setting.TaskbarSearchBox10.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.Search, preference: true),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.TaskbarSearchBox10.Option0,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["SearchboxTaskbarMode"] = Of(0) },
                },
                new() { Label = LocKey.Setting.TaskbarSearchBox10.Option1, Set = new Dictionary<string, StateValue> { ["SearchboxTaskbarMode"] = Of(1) } },
                new()
                {
                    Label = LocKey.Setting.TaskbarSearchBox10.Option2,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["SearchboxTaskbarMode"] = Of(2).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "taskbar-meet-now",
            Display = Display.Of(LocKey.Setting.TaskbarMeetNow.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.Video),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\Explorer", @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", @"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer"], "HideSCAMeetNow"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["HideSCAMeetNow"] = Of(1) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.WindowsDefault], IsFallback = true, Set = new Dictionary<string, StateValue> { ["HideSCAMeetNow"] = Absent } },
            ],
        },
        new()
        {
            Id = "taskbar-task-view",
            Display = Display.Of(LocKey.Setting.TaskbarTaskView.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.WindowMultiple, preference: true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowTaskViewButton"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowTaskViewButton"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-copilot",
            Display = Display.Of(LocKey.Setting.TaskbarCopilot.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.BrainCircuit),
            Availability = new() { Builds = [new BuildRange(new WinBuild(22621), new WinBuild(26099, int.MaxValue))] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowCopilotButton"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowCopilotButton"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-copilot-companion",
            Display = Display.Of(LocKey.Setting.TaskbarCopilotCompanion.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.Bot, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarCompanion")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["TaskbarCompanion"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["TaskbarCompanion"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-copilot-pwa-pin",
            Display = Display.Of(LocKey.Setting.TaskbarCopilotPwaPin.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.Pin, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "CopilotPWAPin")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["CopilotPWAPin"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["CopilotPWAPin"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-recall-pin",
            Display = Display.Of(LocKey.Setting.TaskbarRecallPin.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.History, "26.04.10"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "RecallPin")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["RecallPin"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["RecallPin"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-news-and-interests",
            Display = Display.Of(LocKey.Setting.TaskbarNewsAndInterests.Text, LocKey.SettingGroup.TaskbarIcons, FluentIcons.News),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\Windows Feeds", @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows\Windows Feeds"], "EnableFeeds"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["EnableFeeds"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["EnableFeeds"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-alignment",
            Display = Display.Of(LocKey.Setting.TaskbarAlignment.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.AlignCenterHorizontal, preference: true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl")],
            States =
            [
                new() { Label = LocKey.Setting.TaskbarAlignment.Option0, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["TaskbarAl"] = Of(0) } },
                new()
                {
                    Label = LocKey.Setting.TaskbarAlignment.Option1,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TaskbarAl"] = Of(1).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "taskbar-position",
            Display = Display.Of(LocKey.Setting.TaskbarPosition.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.PanelBottom, "26.11.17", true),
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
            EnabledWhen = new("taskbar-lock-position-size", [LocKey.Common.Disabled]),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarLocation")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.TaskbarPosition.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TaskbarLocation"] = Of(3).OrAbsent() },
                },
                new() { Label = LocKey.Setting.TaskbarPosition.Option1, Set = new Dictionary<string, StateValue> { ["TaskbarLocation"] = Of(1) } },
                new() { Label = LocKey.Setting.TaskbarPosition.Option2, Set = new Dictionary<string, StateValue> { ["TaskbarLocation"] = Of(0) } },
                new() { Label = LocKey.Setting.TaskbarPosition.Option3, Set = new Dictionary<string, StateValue> { ["TaskbarLocation"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "taskbar-size",
            Display = Display.Of(LocKey.Setting.TaskbarSize.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.ResizeSmall, "26.11.17", true),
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
            EnabledWhen = new("taskbar-lock-position-size", [LocKey.Common.Disabled]),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarSize")],
            States =
            [
                new() { Label = LocKey.Setting.TaskbarSize.Option0, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["TaskbarSize"] = Of(0).OrAbsent() } },
                new() { Label = LocKey.Setting.TaskbarSize.Option1, Set = new Dictionary<string, StateValue> { ["TaskbarSize"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "taskbar-lock-position-size",
            Display = Display.Of(LocKey.Setting.TaskbarLockPositionSize.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.LockClosed, "26.11.17", true),
            UiParentId = "taskbar-position",
            // Taskbar.admx ships these policies with 26H2; build 26300.9457 still ignores both values.
            Availability = new() { Builds = [new BuildRange(new WinBuild(26300), new WinBuild(int.MaxValue, int.MaxValue))] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\Explorer", @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows\Explorer"], "DisableTaskbarPosition"),
                new RegTarget([@"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\Explorer", @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows\Explorer"], "DisableTaskbarSize"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["DisableTaskbarPosition"] = Of(1), ["DisableTaskbarSize"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableTaskbarPosition"] = Absent, ["DisableTaskbarSize"] = Absent },
                },
            ],
        },
        new()
        {
            Id = "taskbar-auto-hide",
            Display = Display.Of(LocKey.Setting.TaskbarAutoHide.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.ArrowBetweenDown, "26.04.08", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3", "Settings", RegistryValueKind.Binary) { ByteIndex = 8, ByteOnly = true },
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["Settings"] = Of(3) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Settings"] = Of(2) },
                },
            ],
        },
        new()
        {
            Id = "taskbar-extended-hover-time",
            Display = Display.Of(LocKey.Setting.TaskbarExtendedHoverTime.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.PanelBottom, "26.04.03", true),
            Apply = new() { RequiresReboot = true, Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ExtendedUIHoverTime")],
            States =
            [
                new() { Label = LocKey.Setting.TaskbarExtendedHoverTime.Option0, Set = new Dictionary<string, StateValue> { ["ExtendedUIHoverTime"] = Of(1) } },
                new() { Label = LocKey.Setting.TaskbarExtendedHoverTime.Option1, Set = new Dictionary<string, StateValue> { ["ExtendedUIHoverTime"] = Of(10) } },
                new() { Label = LocKey.Setting.TaskbarExtendedHoverTime.Option2, Set = new Dictionary<string, StateValue> { ["ExtendedUIHoverTime"] = Of(50) } },
                new() { Label = LocKey.Setting.TaskbarExtendedHoverTime.Option3, Set = new Dictionary<string, StateValue> { ["ExtendedUIHoverTime"] = Of(100) } },
                new() { Label = LocKey.Setting.TaskbarExtendedHoverTime.Option4, Set = new Dictionary<string, StateValue> { ["ExtendedUIHoverTime"] = Of(200) } },
                new()
                {
                    Label = LocKey.Setting.TaskbarExtendedHoverTime.Option5,
                    Roles = [StateRole.WindowsDefault, StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["ExtendedUIHoverTime"] = Of(400).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "taskbar-badges",
            Display = Display.Of(LocKey.Setting.TaskbarBadges.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.Alert, "26.04.08", true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarBadges")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TaskbarBadges"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["TaskbarBadges"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-flashing",
            Display = Display.Of(LocKey.Setting.TaskbarFlashing.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.Flash, "26.04.08", true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarFlashing")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TaskbarFlashing"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["TaskbarFlashing"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-multi-display",
            Display = Display.Of(LocKey.Setting.TaskbarMultiDisplay.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.DualScreenDesktop, "26.04.08", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MMTaskbarEnabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["MMTaskbarEnabled"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["MMTaskbarEnabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-multi-display-apps",
            Display = Display.Of(LocKey.Setting.TaskbarMultiDisplayApps.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.Desktop, "26.04.08", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            UiParentId = "taskbar-multi-display",
            EnabledWhen = new("taskbar-multi-display", [LocKey.Common.Enabled]),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MMTaskbarMode")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.TaskbarMultiDisplayApps.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["MMTaskbarMode"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Setting.TaskbarMultiDisplayApps.Option1, Set = new Dictionary<string, StateValue> { ["MMTaskbarMode"] = Of(1) } },
                new() { Label = LocKey.Setting.TaskbarMultiDisplayApps.Option2, Set = new Dictionary<string, StateValue> { ["MMTaskbarMode"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "taskbar-combine-buttons-other",
            Display = Display.Of(LocKey.Setting.TaskbarCombineButtonsOther.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.Stack, "26.04.08", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            UiParentId = "taskbar-multi-display",
            EnabledWhen = new("taskbar-multi-display", [LocKey.Common.Enabled]),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MMTaskbarGlomLevel")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.TaskbarCombineButtonsOther.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["MMTaskbarGlomLevel"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Setting.TaskbarCombineButtonsOther.Option1, Set = new Dictionary<string, StateValue> { ["MMTaskbarGlomLevel"] = Of(1) } },
                new() { Label = LocKey.Setting.TaskbarCombineButtonsOther.Option2, Set = new Dictionary<string, StateValue> { ["MMTaskbarGlomLevel"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "taskbar-share-window",
            Display = Display.Of(LocKey.Setting.TaskbarShareWindow.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.ShareAndroid, "26.04.08", true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarSn")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TaskbarSn"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["TaskbarSn"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-show-desktop",
            Display = Display.Of(LocKey.Setting.TaskbarShowDesktop.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.Desktop, "26.04.08", true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarSd")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TaskbarSd"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["TaskbarSd"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "taskbar-combine-buttons",
            Display = Display.Of(LocKey.Setting.TaskbarCombineButtons.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.Tab, "26.04.08", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarGlomLevel")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.TaskbarCombineButtons.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TaskbarGlomLevel"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Setting.TaskbarCombineButtons.Option1, Set = new Dictionary<string, StateValue> { ["TaskbarGlomLevel"] = Of(1) } },
                new() { Label = LocKey.Setting.TaskbarCombineButtons.Option2, Set = new Dictionary<string, StateValue> { ["TaskbarGlomLevel"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "taskbar-button-size",
            Display = Display.Of(LocKey.Setting.TaskbarButtonSize.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.Resize, "26.04.08", true),
            Availability = new() { Builds = [new BuildRange(new WinBuild(26100, 4484), new WinBuild(int.MaxValue, int.MaxValue))] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "IconSizePreference")],
            States =
            [
                new() { Label = LocKey.Setting.TaskbarButtonSize.Option0, Set = new Dictionary<string, StateValue> { ["IconSizePreference"] = Of(0) } },
                new()
                {
                    Label = LocKey.Setting.TaskbarButtonSize.Option1,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["IconSizePreference"] = Of(2).OrAbsent() },
                },
                new() { Label = LocKey.Setting.TaskbarButtonSize.Option2, Set = new Dictionary<string, StateValue> { ["IconSizePreference"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "taskbar-system-tray-icons",
            Display = Display.Of(LocKey.Setting.TaskbarSystemTrayIcons.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.ChevronUp, preference: true),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer", "EnableAutoTray")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["EnableAutoTray"] = Of(0) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.WindowsDefault], IsFallback = true, Set = new Dictionary<string, StateValue> { ["EnableAutoTray"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "taskbar-system-tray-icons-11",
            Display = Display.Of(LocKey.Setting.TaskbarSystemTrayIcons11.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.ChevronUp, "25.04.08"),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            States =
            [
                new() { Label = LocKey.Setting.TaskbarSystemTrayIcons11.Option0, Roles = [StateRole.Recommended], Effects = [new ScriptEffect(PromoteTrayIconsScript, RunContext.User)] },
                new() { Label = LocKey.Setting.TaskbarSystemTrayIcons11.Option1, Effects = [new ScriptEffect(@"Set-ItemProperty 'HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\TrayNotify' -Name SystemTrayChevronVisibility -Value 1 -Type DWord -Force; Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' | ForEach-Object { Set-ItemProperty $_.PSPath -Name IsPromoted -Value 0 -Type DWord }", RunContext.User)] },
                new() { Label = LocKey.Setting.TaskbarSystemTrayIcons11.Option2, Roles = [StateRole.WindowsDefault] },
            ],
            CustomStateScripts = [new ScriptEffect(PromoteTrayIconsScript, RunContext.User)],
            Detector = new SystemTrayDetector(LocKey.Setting.TaskbarSystemTrayIcons11.Option0, LocKey.Setting.TaskbarSystemTrayIcons11.Option1, LocKey.Setting.TaskbarSystemTrayIcons11.Option2),
        },
        new()
        {
            Id = "taskbar-clock-seconds",
            Display = Display.Of(LocKey.Setting.TaskbarClockSeconds.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.Timer, "26.09.30", true),
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSecondsInSystemClock")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["ShowSecondsInSystemClock"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShowSecondsInSystemClock"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "taskbar-transparent",
            Display = Display.Of(LocKey.Setting.TaskbarTransparent.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.TransparencySquare, preference: true),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAcrylicOpacity")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.TaskbarTransparent.Option0,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["TaskbarAcrylicOpacity"] = Absent },
                },
                new()
                {
                    Label = LocKey.Setting.TaskbarTransparent.Option1,
                    Links = [new Link("theme-transparency", LinkKind.Requires, LocKey.Common.Enabled)],
                    Set = new Dictionary<string, StateValue> { ["TaskbarAcrylicOpacity"] = Of(0) },
                },
                new()
                {
                    Label = LocKey.Setting.TaskbarTransparent.Option2,
                    Links = [new Link("theme-transparency", LinkKind.Requires, LocKey.Common.Enabled)],
                    Set = new Dictionary<string, StateValue> { ["TaskbarAcrylicOpacity"] = Of(255) },
                },
            ],
        },
        new()
        {
            Id = "taskbar-small",
            Display = Display.Of(LocKey.Setting.TaskbarSmall.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.ResizeSmall, preference: true),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Apply = new() { Restart = new RestartProcess("Explorer") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarSmallIcons")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["TaskbarSmallIcons"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["TaskbarSmallIcons"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "taskbar-end-task",
            Display = Display.Of(LocKey.Setting.TaskbarEndTask.Text, LocKey.SettingGroup.TaskbarBehavior, FluentIcons.WindowSettings),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["TaskbarEndTask"] = Of(1) } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.WindowsDefault], IsFallback = true, Set = new Dictionary<string, StateValue> { ["TaskbarEndTask"] = Of(0) } },
            ],
        },
    ];

    private const string PromoteTrayIconsScript = @"Set-ItemProperty 'HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\TrayNotify' -Name SystemTrayChevronVisibility -Value 0 -Type DWord -Force; Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' | ForEach-Object { Set-ItemProperty $_.PSPath -Name IsPromoted -Value 1 -Type DWord }";
}
