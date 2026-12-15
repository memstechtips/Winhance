using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Customize.Catalogs;

public static class StartMenuCustomizationsCatalog
{
    public const string FeatureId = FeatureIds.StartMenu;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "start-menu-clean-10",
            Display = Display.Of(LocKey.Setting.StartMenuClean10.Text, LocKey.SettingGroup.Layout, FluentIcons.Broom),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Apply = new() { RequiresConfirmation = true },
            Effects =
            [
                new ScriptEffect(@"
$layoutPath = 'C:\Users\Default\AppData\Local\Microsoft\Windows\Shell\LayoutModification.xml'
$layoutXml = @'
<?xml version=""1.0"" encoding=""utf-8""?>
<LayoutModificationTemplate xmlns:defaultlayout=""http://schemas.microsoft.com/Start/2014/FullDefaultLayout"" xmlns:start=""http://schemas.microsoft.com/Start/2014/StartLayout"" Version=""1"" xmlns:taskbar=""http://schemas.microsoft.com/Start/2014/TaskbarLayout"" xmlns=""http://schemas.microsoft.com/Start/2014/LayoutModification"">
    <LayoutOptions StartTileGroupCellWidth=""6"" />
    <DefaultLayoutOverride>
        <StartLayoutCollection>
            <defaultlayout:StartLayout GroupCellWidth=""6"" />
        </StartLayoutCollection>
    </DefaultLayoutOverride>
</LayoutModificationTemplate>
'@

# Future users: drop the clean template into the Default profile (force-create dir, overwrite if present).
New-Item -ItemType Directory -Path (Split-Path $layoutPath) -Force | Out-Null
[System.IO.File]::WriteAllText($layoutPath, $layoutXml)

# Current user only: apply now via their SID (HKU, not HKCU - correct under OTS), then unlock so they can still customize.
# Other existing users are intentionally not touched - Win10 has no supported way to apply a
# customizable layout to a signed-out profile, so users re-run this per account (see description).
$me = ((Get-CimInstance Win32_ComputerSystem).UserName -split '\\')[-1]
if ($me) {
    $sid = (New-Object System.Security.Principal.NTAccount($me)).Translate([System.Security.Principal.SecurityIdentifier]).Value
    $key = ""HKU\$sid\SOFTWARE\Policies\Microsoft\Windows\Explorer""
    reg add $key /v StartLayoutFile /t REG_SZ /d $layoutPath /f | Out-Null
    reg add $key /v LockedStartLayout /t REG_DWORD /d 1 /f | Out-Null
    Stop-Process -Name StartMenuExperienceHost -Force -EA SilentlyContinue; Start-Sleep 3
    reg add $key /v LockedStartLayout /t REG_DWORD /d 0 /f | Out-Null
    Stop-Process -Name StartMenuExperienceHost -Force -EA SilentlyContinue
}
", RunContext.System),
            ],
        },
        new()
        {
            Id = "start-menu-clean-11",
            Display = Display.Of(LocKey.Setting.StartMenuClean11.Text, LocKey.SettingGroup.Layout, FluentIcons.Broom),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { RequiresConfirmation = true },
            Effects =
            [
                new RegistryWriteEffect(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\PolicyManager\current\device\Start", "ConfigureStartPins", RegistryValueKind.String, @"{""pinnedList"":[]}"),
                new RegistryWriteEffect(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Explorer", "ConfigureStartPins", RegistryValueKind.String, @"{""pinnedList"":[]}") { IsGroupPolicy = true },
                new ScriptEffect(@"
# Clear cached pinned-list data (start.bin / start2.bin) for every real user profile.
# Iterating HKLM\ProfileList is OTS-safe and admin can delete in any profile, so the
# current user and every other user are handled in one loop. ProfileImagePath gives
# the correct path even for non-default profile locations (e.g. D:\Users\...).
$systemAccounts = @('Public','Default','All Users','Default User')
Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList' |
    Where-Object { $_.PSChildName -like 'S-1-5-21-*' } |
    ForEach-Object {
        $profilePath = (Get-ItemProperty $_.PSPath -Name 'ProfileImagePath' -ErrorAction SilentlyContinue).ProfileImagePath
        if ($profilePath -and ((Split-Path $profilePath -Leaf) -notin $systemAccounts)) {
            Remove-Item ""$profilePath\AppData\Local\Packages\Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy\LocalState\start*.bin"" -Force -ErrorAction SilentlyContinue
        }
    }

# Restart the Start Menu host so the cleared layout takes effect immediately.
Stop-Process -Name 'StartMenuExperienceHost' -Force -ErrorAction SilentlyContinue
", RunContext.System),
            ],
        },
        new()
        {
            Id = "start-menu-layout",
            Display = Display.Of(LocKey.Setting.StartMenuLayout.Text, LocKey.SettingGroup.Layout, FluentIcons.LayoutRowTwoFocusTopSettings, preference: true),
            Availability = new() { Builds = [new BuildRange(new WinBuild(22000, 0), new WinBuild(26120, int.MaxValue))] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_Layout")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.StartMenuLayout.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start_Layout"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Setting.StartMenuLayout.Option1, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["Start_Layout"] = Of(1) } },
                new() { Label = LocKey.Setting.StartMenuLayout.Option2, Set = new Dictionary<string, StateValue> { ["Start_Layout"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "start-all-apps-view",
            Display = Display.Of(LocKey.Setting.StartAllAppsView.Text, LocKey.SettingGroup.Layout, FluentIcons.WindowApps, "26.05.26", true),
            Availability = new() { Builds = [new BuildRange(new WinBuild(26100, 7171), new WinBuild(int.MaxValue, int.MaxValue))] },
            Apply = new() { Restart = new RestartProcess("StartMenuExperienceHost") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "AllAppsViewMode")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.StartAllAppsView.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["AllAppsViewMode"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Setting.StartAllAppsView.Option1, Set = new Dictionary<string, StateValue> { ["AllAppsViewMode"] = Of(1) } },
                new() { Label = LocKey.Setting.StartAllAppsView.Option2, Roles = [StateRole.Recommended], Set = new Dictionary<string, StateValue> { ["AllAppsViewMode"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "start-recommended-section",
            Display = Display.Of(LocKey.Setting.StartRecommendedSection.Text, LocKey.SettingGroup.Layout, FluentIcons.TableSparkle, preference: true),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Apply = new() { Restart = new RestartProcess("StartMenuExperienceHost") },
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\Explorer", @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Explorer", @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\PolicyManager\current\device\Start"], "HideRecommendedSection"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\PolicyManager\current\device\Education", "IsEducationEnvironment"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.StartRecommendedSection.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["HideRecommendedSection"] = Absent, ["IsEducationEnvironment"] = Absent },
                },
                new()
                {
                    Label = LocKey.Setting.StartRecommendedSection.Option1,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["HideRecommendedSection"] = Of(1), ["IsEducationEnvironment"] = Of(1) },
                    RiskWarning = LocKey.Setting.StartRecommendedSection.OptionWarning1,
                },
            ],
        },
        new()
        {
            Id = "start-menu-size",
            Display = Display.Of(LocKey.Setting.StartMenuSize.Text, LocKey.SettingGroup.Layout, FluentIcons.Resize, "26.11.17", true),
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
            Apply = new() { Restart = new RestartProcess("StartMenuExperienceHost") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "StartMenuSize")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.StartMenuSize.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["StartMenuSize"] = Of(0).OrAbsent() },
                },
                new() { Label = LocKey.Setting.StartMenuSize.Option1, Set = new Dictionary<string, StateValue> { ["StartMenuSize"] = Of(1) } },
                new() { Label = LocKey.Setting.StartMenuSize.Option2, Set = new Dictionary<string, StateValue> { ["StartMenuSize"] = Of(2) } },
            ],
        },
        new()
        {
            Id = "start-show-pinned-section",
            Display = Display.Of(LocKey.Setting.StartShowPinnedSection.Text, LocKey.SettingGroup.Layout, FluentIcons.Pin, "26.11.17", true),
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
            Apply = new() { Restart = new RestartProcess("StartMenuExperienceHost") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "ShowPinnedSection")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowPinnedSection"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowPinnedSection"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "start-show-recent-section",
            Display = Display.Of(LocKey.Setting.StartShowRecentSection.Text, LocKey.SettingGroup.Layout, FluentIcons.History, "26.11.17", true),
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
            Apply = new() { Restart = new RestartProcess("StartMenuExperienceHost") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "ShowRecentSection")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowRecentSection"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowRecentSection"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "start-show-all-apps-section",
            Display = Display.Of(LocKey.Setting.StartShowAllAppsSection.Text, LocKey.SettingGroup.Layout, FluentIcons.AppsListDetail, "26.11.17", true),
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
            Apply = new() { Restart = new RestartProcess("StartMenuExperienceHost") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "ShowAllAppsSection")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowAllAppsSection"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowAllAppsSection"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "start-show-user-info",
            Display = Display.Of(LocKey.Setting.StartShowUserInfo.Text, LocKey.SettingGroup.Layout, FluentIcons.PersonInfo, "26.11.17", true),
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
            Apply = new() { Restart = new RestartProcess("StartMenuExperienceHost") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "HideUserInformation")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["HideUserInformation"] = Of(0).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["HideUserInformation"] = Of(1) } },
            ],
        },
        new()
        {
            Id = "start-show-recently-added-apps",
            Display = Display.Of(LocKey.Setting.StartShowRecentlyAddedApps.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.AppsAddIn),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "ShowRecentList")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowRecentList"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowRecentList"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "start-show-frequent-list",
            Display = Display.Of(LocKey.Setting.StartShowFrequentList.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.Apps),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "ShowFrequentList")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["ShowFrequentList"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShowFrequentList"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "start-track-progs",
            Display = Display.Of(LocKey.Setting.StartTrackProgs.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.Apps),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start_TrackProgs"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Start_TrackProgs"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "start-show-suggestions",
            Display = Display.Of(LocKey.Setting.StartShowSuggestions.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.Lightbulb),
            Availability = new() { Builds = [BuildRange.Windows10] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338388Enabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["SubscribedContent-338388Enabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SubscribedContent-338388Enabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "start-show-recommended-files",
            Display = Display.Of(LocKey.Setting.StartShowRecommendedFiles.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.DocumentSparkle),
            // From 26100.9445 and 26200.9445 Start has its own value; Start_TrackDocs then only drives jump lists and File Explorer.
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs") { AppliesTo =
                    [
                        new BuildRange(new WinBuild(0), new WinBuild(26100, 9444)),
                        new BuildRange(new WinBuild(26101), new WinBuild(26200, 9444)),
                        new BuildRange(new WinBuild(26201), new WinBuild(26299, int.MaxValue)),
                    ] },
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Start", "ShowSuggestedFiles") { AppliesTo =
                    [
                        new BuildRange(new WinBuild(26100, 9445), new WinBuild(26100, int.MaxValue)),
                        new BuildRange(new WinBuild(26200, 9445), new WinBuild(26200, int.MaxValue)),
                        new BuildRange(new WinBuild(26300), new WinBuild(int.MaxValue, int.MaxValue)),
                    ] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Links = [new Link("start-recommended-section", LinkKind.Requires, LocKey.Setting.StartRecommendedSection.Option0)],
                    Set = new Dictionary<string, StateValue> { ["Start_TrackDocs"] = Of(1).OrAbsent(), ["ShowSuggestedFiles"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Start_TrackDocs"] = Of(0), ["ShowSuggestedFiles"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "start-jump-list-recent-items",
            Display = Display.Of(LocKey.Setting.StartJumpListRecentItems.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.WindowMultiple, "26.11.17"),
            // The September 2026 update (26100.9445 and 26200.9445) split this out of the Start menu's recommended files.
            Availability = new()
            {
                Builds =
                [
                    new BuildRange(new WinBuild(26100, 9445), new WinBuild(26100, int.MaxValue)),
                    new BuildRange(new WinBuild(26200, 9445), new WinBuild(26200, int.MaxValue)),
                    new BuildRange(new WinBuild(26300), new WinBuild(int.MaxValue, int.MaxValue)),
                ],
            },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Start_TrackDocs"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["Start_TrackDocs"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "start-menu-recommendations",
            Display = Display.Of(LocKey.Setting.StartMenuRecommendations.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.Sparkle),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start_IrisRecommendations"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Start_IrisRecommendations"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "start-show-account-notifications",
            Display = Display.Of(LocKey.Setting.StartShowAccountNotifications.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.AlertOn),
            Availability = new() { Builds = [BuildRange.Windows11] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_AccountNotifications")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start_AccountNotifications"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Start_AccountNotifications"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "start-disable-bing-search-results",
            Display = Display.Of(LocKey.Setting.StartDisableBingSearchResults.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.GlobeSearch),
            Targets =
            [
                new RegTarget([@"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\Explorer", @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows\Explorer"], "DisableSearchBoxSuggestions"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled"),
                // The Settings toggle 26100.9445 and 26200.9445 added; the two values above still apply there too.
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsWebSuggestionsEnabled") { AppliesTo =
                    [
                        new BuildRange(new WinBuild(26100, 9445), new WinBuild(26100, int.MaxValue)),
                        new BuildRange(new WinBuild(26200, 9445), new WinBuild(26200, int.MaxValue)),
                        new BuildRange(new WinBuild(26300), new WinBuild(int.MaxValue, int.MaxValue)),
                    ] },
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["DisableSearchBoxSuggestions"] = Absent, ["BingSearchEnabled"] = Of(1).OrAbsent(), ["IsWebSuggestionsEnabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["DisableSearchBoxSuggestions"] = Of(1), ["BingSearchEnabled"] = Of(0), ["IsWebSuggestionsEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "start-shut-down-dialog-default",
            Display = Display.Of(LocKey.Setting.StartShutDownDialogDefault.Text, LocKey.SettingGroup.StartMenuSettings, FluentIcons.Power, "26.10.02", true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_PowerButtonAction")],
            States =
            [
                new()
                {
                    Label = LocKey.Setting.StartShutDownDialogDefault.Option0,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Start_PowerButtonAction"] = Of(2).OrAbsent() },
                },
                new() { Label = LocKey.Setting.StartShutDownDialogDefault.Option1, Set = new Dictionary<string, StateValue> { ["Start_PowerButtonAction"] = Of(4) } },
                new() { Label = LocKey.Setting.StartShutDownDialogDefault.Option2, Set = new Dictionary<string, StateValue> { ["Start_PowerButtonAction"] = Of(16) } },
                new() { Label = LocKey.Setting.StartShutDownDialogDefault.Option3, Set = new Dictionary<string, StateValue> { ["Start_PowerButtonAction"] = Of(1) } },
                new() { Label = LocKey.Setting.StartShutDownDialogDefault.Option4, Set = new Dictionary<string, StateValue> { ["Start_PowerButtonAction"] = Of(256) } },
            ],
        },
    ];
}
