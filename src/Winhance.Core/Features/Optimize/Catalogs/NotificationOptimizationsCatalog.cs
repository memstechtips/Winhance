using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Optimize.Catalogs;

public static class NotificationOptimizationsCatalog
{
    public const string FeatureId = FeatureIds.Notifications;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "windows-pushnotifications",
            Display = Display.Of(LocKey.Setting.WindowsPushnotifications.Text, icon: FluentIcons.AlertUrgent, preference: true),
            Apply = new() { Restart = new RestartService("WpnUserService*") },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ToastEnabled"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["ToastEnabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "notifications-sound",
            Display = Display.Of(LocKey.Setting.NotificationsSound.Text, icon: FluentIcons.Speaker2, preference: true),
            UiParentId = "windows-pushnotifications",
            EnabledWhen = new("windows-pushnotifications", [LocKey.Common.Enabled]),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", "NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "notifications-toast-above-lock",
            Display = Display.Of(LocKey.Setting.NotificationsToastAboveLock.Text, icon: FluentIcons.PhoneLock, preference: true),
            UiParentId = "windows-pushnotifications",
            EnabledWhen = new("windows-pushnotifications", [LocKey.Common.Enabled]),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", "NOC_GLOBAL_SETTING_ALLOW_TOASTS_ABOVE_LOCK"),
                new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\PushNotifications", "LockScreenToastEnabled"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Links = [new Link("privacy-lock-screen", LinkKind.Requires, LocKey.Common.Enabled)],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NOC_GLOBAL_SETTING_ALLOW_TOASTS_ABOVE_LOCK"] = Of(1).OrAbsent(),
                        ["LockScreenToastEnabled"] = Of(1).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["NOC_GLOBAL_SETTING_ALLOW_TOASTS_ABOVE_LOCK"] = Of(0),
                        ["LockScreenToastEnabled"] = Of(0),
                    },
                },
            ],
        },
        new()
        {
            Id = "notifications-critical-toast-above-lock",
            Display = Display.Of(LocKey.Setting.NotificationsCriticalToastAboveLock.Text, icon: FluentIcons.CallExclamation, preference: true),
            UiParentId = "windows-pushnotifications",
            EnabledWhen = new("windows-pushnotifications", [LocKey.Common.Enabled]),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", "NOC_GLOBAL_SETTING_ALLOW_CRITICAL_TOASTS_ABOVE_LOCK")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Links = [new Link("privacy-lock-screen", LinkKind.Requires, LocKey.Common.Enabled)],
                    Set = new Dictionary<string, StateValue> { ["NOC_GLOBAL_SETTING_ALLOW_CRITICAL_TOASTS_ABOVE_LOCK"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["NOC_GLOBAL_SETTING_ALLOW_CRITICAL_TOASTS_ABOVE_LOCK"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "notifications-show-bell-icon",
            Display = Display.Of(LocKey.Setting.NotificationsShowBellIcon.Text, icon: FluentIcons.AlertOn, preference: true),
            UiParentId = "windows-pushnotifications",
            // NO EnabledWhen, unlike its three siblings: ShowNotificationIcon is a tray-icon
            // preference Explorer honours whether or not toasts are on, so it stays usable while
            // notifications are off. Nesting is where the card is drawn, not a claim about meaning.
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowNotificationIcon")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["ShowNotificationIcon"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ShowNotificationIcon"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "notifications-welcome-experience",
            Display = Display.Of(LocKey.Setting.NotificationsWelcomeExperience.Text, LocKey.SettingGroup.AdditionalSettings, FluentIcons.HandWave),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-310093Enabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["SubscribedContent-310093Enabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SubscribedContent-310093Enabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "notifications-system-setting-engagement",
            Display = Display.Of(LocKey.Setting.NotificationsSystemSettingEngagement.Text, LocKey.SettingGroup.AdditionalSettings, FluentIcons.Wand),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ScoobeSystemSettingEnabled"] = Of(1).OrAbsent() },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["ScoobeSystemSettingEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "notifications-tips-suggestions",
            Display = Display.Of(LocKey.Setting.NotificationsTipsSuggestions.Text, LocKey.SettingGroup.AdditionalSettings, FluentIcons.Lightbulb),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SubscribedContent-338389Enabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SubscribedContent-338389Enabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "notifications-system-pane-suggestions",
            Display = Display.Of(LocKey.Setting.NotificationsSystemPaneSuggestions.Text, LocKey.SettingGroup.AdditionalSettings, FluentIcons.CommentBadge),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["SystemPaneSuggestionsEnabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["SystemPaneSuggestionsEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "notifications-banner-duration",
            Display = Display.Of(LocKey.Setting.NotificationsBannerDuration.Text, LocKey.SettingGroup.SystemNotifications, FluentIcons.AlertUrgent, "26.11.24", true),
            Availability = new() { Builds = [BuildRange.Between(26300, int.MaxValue)] },
            Targets = [new MessageDurationTarget()],
            States =
            [
                new() { Label = LocKey.Setting.NotificationsBannerDuration.Option0, Set = new Dictionary<string, StateValue> { ["MessageDuration"] = Of(5) } },
                new() { Label = LocKey.Setting.NotificationsBannerDuration.Option1, Set = new Dictionary<string, StateValue> { ["MessageDuration"] = Of(7) } },
                new() { Label = LocKey.Setting.NotificationsBannerDuration.Option2, Set = new Dictionary<string, StateValue> { ["MessageDuration"] = Of(15) } },
                new() { Label = LocKey.Setting.NotificationsBannerDuration.Option3, Set = new Dictionary<string, StateValue> { ["MessageDuration"] = Of(30) } },
                new() { Label = LocKey.Setting.NotificationsBannerDuration.Option4, Set = new Dictionary<string, StateValue> { ["MessageDuration"] = Of(60) } },
                new() { Label = LocKey.Setting.NotificationsBannerDuration.Option5, Set = new Dictionary<string, StateValue> { ["MessageDuration"] = Of(300) } },
            ],
        },
        new()
        {
            Id = "notifications-usb-errors",
            Display = Display.Of(LocKey.Setting.NotificationsUsbErrors.Text, LocKey.SettingGroup.SystemNotifications, FluentIcons.Usb, "26.11.24", true),
            Availability = new() { Builds = [BuildRange.Between(26300, int.MaxValue)] },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Shell\USB", "NotifyOnUsbErrors")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [new StateRole(RoleKind.WindowsDefault) { AppliesTo = [ BuildRange.Between(26300, 26300)] } ],
                    Set = new Dictionary<string, StateValue> { ["NotifyOnUsbErrors"] = Of(1).OrAbsent() },
                    ResetSet = new Dictionary<string, StateValue> { ["NotifyOnUsbErrors"] = Absent },
                },
                new() { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["NotifyOnUsbErrors"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "notifications-capability-access",
            Display = Display.Of(LocKey.Setting.NotificationsCapabilityAccess.Text, LocKey.SettingGroup.SystemNotifications, FluentIcons.WarningLockOpen),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\Windows.SystemToast.CapabilityAccess", "Enabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Enabled"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Enabled"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "notifications-startup-app",
            Display = Display.Of(LocKey.Setting.NotificationsStartupApp.Text, LocKey.SettingGroup.SystemNotifications, FluentIcons.AlertBadge),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\Windows.SystemToast.StartupApp", "Enabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["Enabled"] = Of(1) } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Enabled"] = Of(0).OrAbsent() },
                },
            ],
        },
        new()
        {
            Id = "notifications-clock-change",
            Display = Display.Of(LocKey.Setting.NotificationsClockChange.Text, LocKey.SettingGroup.SystemNotifications, FluentIcons.ClockWarning),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "DstNotification")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DstNotification"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["DstNotification"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "notifications-app-location-request",
            Display = Display.Of(LocKey.Setting.NotificationsAppLocationRequest.Text, LocKey.SettingGroup.PrivacyNotifications, FluentIcons.Location),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "ShowGlobalPrompts")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["ShowGlobalPrompts"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["ShowGlobalPrompts"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "notifications-windows-security",
            Display = Display.Of(LocKey.Setting.NotificationsWindowsSecurity.Text, LocKey.SettingGroup.SecurityNotifications, FluentIcons.ShieldError),
            Targets =
            [
                new RegTarget([@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows Defender Security Center\Notifications", @"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows Defender Security Center\Notifications", @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows Defender Security Center\Notifications"], "DisableNotifications") { IsGroupPolicy = false },
                new RegTarget([@"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows Defender Security Center\Notifications", @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows Defender Security Center\Notifications"], "DisableEnhancedNotifications"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["DisableNotifications"] = Of(0).OrAbsent(),
                        ["DisableEnhancedNotifications"] = Of(0).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["DisableNotifications"] = Of(1),
                        ["DisableEnhancedNotifications"] = Of(1),
                    },
                },
            ],
        },
        new()
        {
            Id = "notifications-security-maintenance",
            Display = Display.Of(LocKey.Setting.NotificationsSecurityMaintenance.Text, LocKey.SettingGroup.SecurityNotifications, FluentIcons.ShieldBadge),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\Windows.SystemToast.SecurityAndMaintenance", "Enabled")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["Enabled"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["Enabled"] = Of(0) } },
            ],
        },
    ];
}
