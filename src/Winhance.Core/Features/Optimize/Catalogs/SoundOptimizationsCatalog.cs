using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Optimize.Catalogs;

public static class SoundOptimizationsCatalog
{
    public const string FeatureId = FeatureIds.Sound;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "sound-startup",
            Display = Display.Of(LocKey.Setting.SoundStartup.Text, LocKey.SettingGroup.SystemSounds, FluentIcons.DesktopSpeaker, preference: true),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation", "DisableStartupSound"),
                new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\EditionOverrides", "UserSetting_DisableStartupSound"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["DisableStartupSound"] = Of(0).OrAbsent(),
                        ["UserSetting_DisableStartupSound"] = Of(0).OrAbsent(),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended, StateRole.WindowsDefault],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["DisableStartupSound"] = Of(1),
                        ["UserSetting_DisableStartupSound"] = Of(1).OrAbsent(),
                    },
                },
            ],
        },
        new()
        {
            Id = "sound-communication-ducking",
            Display = Display.Of(LocKey.Setting.SoundCommunicationDucking.Text, LocKey.SettingGroup.SystemSounds, FluentIcons.Speaker1, preference: true),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Multimedia\Audio", "UserDuckingPreference")],
            States =
            [
                new() { Label = LocKey.Setting.SoundCommunicationDucking.Option0, Set = new Dictionary<string, StateValue> { ["UserDuckingPreference"] = Of(0) } },
                new()
                {
                    Label = LocKey.Setting.SoundCommunicationDucking.Option1,
                    Roles = [StateRole.WindowsDefault],
                    Set = new Dictionary<string, StateValue> { ["UserDuckingPreference"] = Of(1).OrAbsent() },
                },
                new() { Label = LocKey.Setting.SoundCommunicationDucking.Option2, Set = new Dictionary<string, StateValue> { ["UserDuckingPreference"] = Of(2) } },
                new()
                {
                    Label = LocKey.Setting.SoundCommunicationDucking.Option3,
                    Roles = [StateRole.Recommended],
                    Set = new Dictionary<string, StateValue> { ["UserDuckingPreference"] = Of(3) },
                },
            ],
        },
        new()
        {
            Id = "sound-narrator-audio-ducking",
            Display = Display.Of(LocKey.Setting.SoundNarratorAudioDucking.Text, LocKey.SettingGroup.SystemSounds, FluentIcons.SpeakerOff),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Software\Microsoft\Narrator\NoRoam", "DuckAudio")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["DuckAudio"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["DuckAudio"] = Of(0) } },
            ],
        },
        new()
        {
            Id = "sound-voice-activation",
            Display = Display.Of(LocKey.Setting.SoundVoiceActivation.Text, LocKey.SettingGroup.SystemSounds, FluentIcons.PersonVoice),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\SpeechOneCore\Settings", "AgentActivationEnabled")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AgentActivationEnabled"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AgentActivationEnabled"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "sound-voice-activation-last-used",
            Display = Display.Of(LocKey.Setting.SoundVoiceActivationLastUsed.Text, LocKey.SettingGroup.SystemSounds, FluentIcons.MicrophoneChat),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\SpeechOneCore\Settings", "AgentActivationLastUsed")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["AgentActivationLastUsed"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["AgentActivationLastUsed"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "sound-accessibility-activation",
            Display = Display.Of(LocKey.Setting.SoundAccessibilityActivation.Text, LocKey.SettingGroup.SystemSounds, FluentIcons.Keyboard),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Accessibility", "Sound on Activation")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Sound on Activation"] = Of(1).OrAbsent() } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    IsFallback = true,
                    Set = new Dictionary<string, StateValue> { ["Sound on Activation"] = Of(0) },
                },
            ],
        },
        new()
        {
            Id = "sound-accessibility-warnings",
            Display = Display.Of(LocKey.Setting.SoundAccessibilityWarnings.Text, LocKey.SettingGroup.SystemSounds, FluentIcons.DesktopSpeaker),
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Accessibility", "Warning Sounds")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault], Set = new Dictionary<string, StateValue> { ["Warning Sounds"] = Of(1).OrAbsent() } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended], IsFallback = true, Set = new Dictionary<string, StateValue> { ["Warning Sounds"] = Of(0) } },
            ],
        },
    ];
}
