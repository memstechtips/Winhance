using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Autounattend.Catalogs;

public static class AutounattendCatalog
{
    public const string FeatureId = FeatureIds.Autounattend;

    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "autounattend-netfx3",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendNetfx3.Name,
                Description = LocKey.Setting.AutounattendNetfx3.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.AppsAddIn,
                AddedInVersion = "26.09.07",
            },
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.Recommended],
                    // /LimitAccess keeps DISM off Windows Update; every filesystem drive is searched for
                    // sources\sxs because the letter Setup gives the media is not known in advance. Path caps
                    // at 259 characters, so anything added to this command has to be measured first.
                    Effects =
                    [
                        new AutounattendCommand("specialize", "Microsoft-Windows-Deployment",
                            "powershell.exe -NoProfile -WindowStyle Hidden -Command \"foreach($d in (gdr -PSProvider FileSystem)){$src=$d.Root+'sources\\sxs';if(Test-Path $src\\*.cab){dism /Online /Enable-Feature /FeatureName:NetFx3 /All /LimitAccess /Source:$src;break}}\"",
                            "Enables .NET Framework 3.5 from Windows Installation Media"),
                    ],
                },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.WindowsDefault] },
            ],
        },
        // Only the WIM Util session can act on this: it deletes sources\sxs from the media. A file made anywhere
        // else has no media to change, so the card stays hidden there.
        new()
        {
            Id = "autounattend-netfx3-remove-source",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendNetfx3RemoveSource.Name,
                Description = LocKey.Setting.AutounattendNetfx3RemoveSource.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.BoxDismiss,
                AddedInVersion = "26.11.09",
            },
            Targets = [new AutounattendMedia("remove-sxs")],
            States =
            [
                new() { Label = LocKey.Common.Enabled },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
            ],
            UiParentId = "autounattend-netfx3",
        },
        // The removal script section reads the chosen state to decide what stays on the new PC. Only the
        // Winhance state carries an effect: it sets the mode Winhance reads, and the section lists the apps.
        new()
        {
            Id = "autounattend-keep-removed",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendKeepRemoved.Name,
                Description = LocKey.Setting.AutounattendKeepRemoved.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.BoxDismiss,
                AddedInVersion = "26.11.09",
            },
            ReadWhileWritingAnswerFile = true,
            States =
            [
                new() { Label = LocKey.Setting.AutounattendKeepRemoved.Option0 },
                new() { Label = LocKey.Setting.AutounattendKeepRemoved.Option1, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
                new() { Label = LocKey.Setting.AutounattendKeepRemoved.Option2 },
            ],
        },
        // CleanupScriptSection reads these to register one startup task that frees disk space after setup. A file
        // built into the image has the same cleanup done offline, so the page decides this card off there.
        new()
        {
            Id = "autounattend-cleanup",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendCleanup.Name,
                Description = LocKey.Setting.AutounattendCleanup.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.Broom,
                AddedInVersion = "26.11.10",
            },
            ReadWhileWritingAnswerFile = true,
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended] },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.WindowsDefault] },
            ],
        },
        new()
        {
            Id = "autounattend-cleanup-old-components",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendCleanupOldComponents.Name,
                Description = LocKey.Setting.AutounattendCleanupOldComponents.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.History,
                AddedInVersion = "26.11.10",
            },
            ReadWhileWritingAnswerFile = true,
            States =
            [
                new() { Label = LocKey.Common.Checked, Roles = [StateRole.Recommended] },
                new() { Label = LocKey.Common.Unchecked, Roles = [StateRole.WindowsDefault] },
            ],
            UiParentId = "autounattend-cleanup",
            EnabledWhen = new("autounattend-cleanup", [LocKey.Common.Enabled]),
        },
        new()
        {
            Id = "autounattend-cleanup-update-downloads",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendCleanupUpdateDownloads.Name,
                Description = LocKey.Setting.AutounattendCleanupUpdateDownloads.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.Box,
                AddedInVersion = "26.11.10",
            },
            ReadWhileWritingAnswerFile = true,
            States =
            [
                new() { Label = LocKey.Common.Checked, Roles = [StateRole.Recommended] },
                new() { Label = LocKey.Common.Unchecked, Roles = [StateRole.WindowsDefault] },
            ],
            UiParentId = "autounattend-cleanup",
            EnabledWhen = new("autounattend-cleanup", [LocKey.Common.Enabled]),
        },
        new()
        {
            Id = "autounattend-cleanup-servicing-logs",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendCleanupServicingLogs.Name,
                Description = LocKey.Setting.AutounattendCleanupServicingLogs.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.Document,
                AddedInVersion = "26.11.10",
            },
            ReadWhileWritingAnswerFile = true,
            States =
            [
                new() { Label = LocKey.Common.Checked, Roles = [StateRole.Recommended] },
                new() { Label = LocKey.Common.Unchecked, Roles = [StateRole.WindowsDefault] },
            ],
            UiParentId = "autounattend-cleanup",
            EnabledWhen = new("autounattend-cleanup", [LocKey.Common.Enabled]),
        },
        new()
        {
            Id = "autounattend-cleanup-temp-files",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendCleanupTempFiles.Name,
                Description = LocKey.Setting.AutounattendCleanupTempFiles.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.Delete,
                AddedInVersion = "26.11.10",
            },
            ReadWhileWritingAnswerFile = true,
            States =
            [
                new() { Label = LocKey.Common.Checked, Roles = [StateRole.Recommended] },
                new() { Label = LocKey.Common.Unchecked, Roles = [StateRole.WindowsDefault] },
            ],
            UiParentId = "autounattend-cleanup",
            EnabledWhen = new("autounattend-cleanup", [LocKey.Common.Enabled]),
        },
        new()
        {
            Id = "autounattend-cleanup-crash-reports",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendCleanupCrashReports.Name,
                Description = LocKey.Setting.AutounattendCleanupCrashReports.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.Warning,
                AddedInVersion = "26.11.10",
            },
            ReadWhileWritingAnswerFile = true,
            States =
            [
                new() { Label = LocKey.Common.Checked, Roles = [StateRole.Recommended] },
                new() { Label = LocKey.Common.Unchecked, Roles = [StateRole.WindowsDefault] },
            ],
            UiParentId = "autounattend-cleanup",
            EnabledWhen = new("autounattend-cleanup", [LocKey.Common.Enabled]),
        },
        new()
        {
            Id = "autounattend-desktop-shortcut",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendDesktopShortcut.Name,
                Description = LocKey.Setting.AutounattendDesktopShortcut.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.Rocket,
                AddedInVersion = "26.09.10",
            },
            // {{external-app-ids}} becomes the External Apps chosen for the new PC, comma-separated, or nothing.
            States =
            [
                new() { Label = LocKey.Setting.AutounattendDesktopShortcut.Option0, Roles = [StateRole.WindowsDefault] },
                new()
                {
                    Label = LocKey.Setting.AutounattendDesktopShortcut.Option1,
                    Roles = [StateRole.Recommended],
                    // Byte 21 of a .lnk holds the link flags; 0x22 sets RunAsUser, so the shortcut asks for elevation.
                    Effects =
                    [
                        new ScriptEffect(CreateWinhanceShortcutScript("-ExecutionPolicy Bypass -NoProfile -Command `\"irm 'https://get.winhance.net' | iex`\""), RunContext.System) { When = AppsToInstall.None },
                        new ScriptEffect(@"Set-Content -Path 'C:\ProgramData\Winhance\Unattend\Scripts\Install-Winhance.ps1' -Encoding UTF8 -Value @'
# Installs Winhance, then starts it with the apps chosen for this PC. Exit 0 once Winhance is installed and started, 1 when that failed.
$ErrorActionPreference = 'Stop'
$apps = '{{external-app-ids}}'
$options = '{{install-options}}'
$installer = 'C:\ProgramData\Winhance\Unattend\Winhance.Installer.exe'
$winhance = ""$env:ProgramFiles\Winhance\Winhance.exe""
$ownInstallers = 'C:\ProgramData\Winhance\Unattend\Apps\Custom'
try {
    if (-not (Test-Path $winhance)) {
        if (-not (Test-Path $installer)) {
            $ProgressPreference = 'SilentlyContinue'
            Invoke-WebRequest 'https://github.com/memstechtips/Winhance/releases/latest/download/Winhance.Installer.exe' -OutFile ""$installer.part"" -UseBasicParsing
            Move-Item ""$installer.part"" $installer -Force
        }
        Start-Process $installer '/SILENT /SUPPRESSMSGBOXES /MERGETASKS=""regularinstall\desktopicon,regularinstall\startmenuicon""' -Wait
        if (-not (Test-Path $winhance)) { exit 1 }
        Remove-Item $installer -ErrorAction SilentlyContinue
    }
    $arguments = @()
    if ($apps) { $arguments += ""--install-apps $apps"" }
    if ($options) { $arguments += ""--install-options $options"" }
    if (Test-Path $ownInstallers) { $arguments += ""--install-folder `""$ownInstallers`"""" }
    if ($arguments) { Start-Process $winhance ($arguments -join ' ') }
    Remove-Item 'C:\Users\Default\Desktop\Install Winhance.lnk', ""$env:USERPROFILE\Desktop\Install Winhance.lnk"", $PSCommandPath -ErrorAction SilentlyContinue
    exit 0
} catch {
    exit 1
}
'@
" + CreateWinhanceShortcutScript("-ExecutionPolicy Bypass -NoProfile -File `\"C:\\ProgramData\\Winhance\\Unattend\\Scripts\\Install-Winhance.ps1`\""), RunContext.System) { When = AppsToInstall.Some },
                    ],
                },
                new()
                {
                    Label = LocKey.Setting.AutounattendDesktopShortcut.Option2,
                    // The sign-in after Setup's restart runs the script, which deletes itself once Winhance is installed
                    // and started, so a failed install retries at the next sign-in.
                    Effects =
                    [
                        new ScriptEffect(@"Set-Content -Path 'C:\ProgramData\Winhance\Unattend\Scripts\Install-Winhance.ps1' -Encoding UTF8 -Value @'
# Installs Winhance, then starts it with the apps chosen for this PC. Exit 0 once Winhance is installed and started, 1 when that failed.
$ErrorActionPreference = 'Stop'
$apps = '{{external-app-ids}}'
$options = '{{install-options}}'
$installer = 'C:\ProgramData\Winhance\Unattend\Winhance.Installer.exe'
$winhance = ""$env:ProgramFiles\Winhance\Winhance.exe""
$ownInstallers = 'C:\ProgramData\Winhance\Unattend\Apps\Custom'
try {
    if (-not (Test-Path $winhance)) {
        if (-not (Test-Path $installer)) {
            $ProgressPreference = 'SilentlyContinue'
            Invoke-WebRequest 'https://github.com/memstechtips/Winhance/releases/latest/download/Winhance.Installer.exe' -OutFile ""$installer.part"" -UseBasicParsing
            Move-Item ""$installer.part"" $installer -Force
        }
        Start-Process $installer '/SILENT /SUPPRESSMSGBOXES /MERGETASKS=""regularinstall\desktopicon,regularinstall\startmenuicon""' -Wait
        if (-not (Test-Path $winhance)) { exit 1 }
        Remove-Item $installer -ErrorAction SilentlyContinue
    }
    $arguments = @()
    if ($apps) { $arguments += ""--install-apps $apps"" }
    if ($options) { $arguments += ""--install-options $options"" }
    if (Test-Path $ownInstallers) { $arguments += ""--install-folder `""$ownInstallers`"""" }
    if ($arguments) { Start-Process $winhance ($arguments -join ' ') }
    Remove-Item 'C:\Users\Default\Desktop\Install Winhance.lnk', ""$env:USERPROFILE\Desktop\Install Winhance.lnk"", $PSCommandPath -ErrorAction SilentlyContinue
    exit 0
} catch {
    exit 1
}
'@", RunContext.System),
                        new ScriptEffect(@"if (Test-Path 'C:\ProgramData\Winhance\Unattend\Scripts\Install-Winhance.ps1') { Start-ProcessAsUser -CommandLine ""powershell.exe -ExecutionPolicy Bypass -NoProfile -WindowStyle Hidden -File `""C:\ProgramData\Winhance\Unattend\Scripts\Install-Winhance.ps1`"""" | Out-Null }", RunContext.SignInAfterSetup),
                    ],
                },
            ],
        },
        new()
        {
            Id = "autounattend-delete-installers",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendDeleteInstallers.Name,
                Description = LocKey.Setting.AutounattendDeleteInstallers.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.Delete,
                AddedInVersion = "26.09.28",
            },
            // Winhance reads KeepStagedInstallers before it deletes an installer it has run.
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Effects =
                    [
                        new ScriptEffect(@"New-Item -Path 'HKLM:\SOFTWARE\Winhance' -Force | Out-Null
Set-ItemProperty -Path 'HKLM:\SOFTWARE\Winhance' -Name 'KeepStagedInstallers' -Value 1 -Type DWord", RunContext.System) { When = AppsToInstall.Some },
                    ],
                },
            ],
            UiParentId = "autounattend-desktop-shortcut",
            EnabledWhen = new("autounattend-desktop-shortcut",
                [LocKey.Setting.AutounattendDesktopShortcut.Option1, LocKey.Setting.AutounattendDesktopShortcut.Option2]),
        },
        // The External Software row on the page draws these two; WIMUtil acts on them when it generates the file.
        new()
        {
            Id = "autounattend-stage-apps",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendStageApps.Name,
                Description = LocKey.Setting.AutounattendStageApps.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.Box,
                AddedInVersion = "26.10.06",
            },
            Targets = [new AutounattendMedia("stage")],
            States =
            [
                new() { Label = LocKey.Common.Checked, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
                new() { Label = LocKey.Common.Unchecked },
            ],
        },
        new()
        {
            Id = "autounattend-own-installers",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendOwnInstallers.Name,
                Description = LocKey.Setting.AutounattendOwnInstallers.Description,
                GroupName = LocKey.SettingGroup.General,
                Icon = FluentIcons.AppsAddIn,
                AddedInVersion = "26.10.06",
            },
            List = new(
                [
                    new Field("file", FieldKind.File, LocKey.AutounattendOwnInstallers.File,
                        Filter: new FileFilter(LocKey.AutounattendOwnInstallers.Filter, "*.exe;*.msi")),
                    new Field("switches", FieldKind.Text, LocKey.AutounattendOwnInstallers.Switches),
                ],
                Add: LocKey.AutounattendOwnInstallers.Add,
                Remove: LocKey.AutounattendOwnInstallers.Remove,
                CanBeEmpty: true),
            Targets = [new AutounattendMedia("installers")],
        },
        // A file that carries more than one architecture installs on any of them.
        new()
        {
            Id = "autounattend-architecture-x64",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendArchitectureX64.Name,
                Description = LocKey.Setting.AutounattendArchitectureX64.Description,
                GroupName = LocKey.SettingGroup.ProcessorArchitecture,
                Icon = FluentIcons.DeveloperBoard,
                AddedInVersion = "26.09.07",
            },
            Targets =
            [
                new AutounattendArchitecture("arch", "amd64"),
                new RegTarget("this-pc", [@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment"], "PROCESSOR_ARCHITECTURE", RegistryValueKind.String) { ReadOnly = true },
            ],
            States =
            [
                new() { Label = LocKey.Common.Checked, Set = new Dictionary<string, StateValue> { ["arch"] = Of("amd64"), ["this-pc"] = Of("AMD64") }, Roles = [StateRole.WindowsDefault] },
                new() { Label = LocKey.Common.Unchecked, Set = new Dictionary<string, StateValue> { ["arch"] = Absent, ["this-pc"] = Exists } },
            ],
        },
        new()
        {
            Id = "autounattend-architecture-arm64",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendArchitectureArm64.Name,
                Description = LocKey.Setting.AutounattendArchitectureArm64.Description,
                GroupName = LocKey.SettingGroup.ProcessorArchitecture,
                Icon = FluentIcons.DeveloperBoard,
                AddedInVersion = "26.09.07",
            },
            Targets =
            [
                new AutounattendArchitecture("arch", "arm64"),
                new RegTarget("this-pc", [@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment"], "PROCESSOR_ARCHITECTURE", RegistryValueKind.String) { ReadOnly = true },
            ],
            States =
            [
                new() { Label = LocKey.Common.Checked, Set = new Dictionary<string, StateValue> { ["arch"] = Of("arm64"), ["this-pc"] = Of("ARM64") }, Roles = [StateRole.WindowsDefault] },
                new() { Label = LocKey.Common.Unchecked, Set = new Dictionary<string, StateValue> { ["arch"] = Absent, ["this-pc"] = Exists } },
            ],
        },
        new()
        {
            Id = "autounattend-architecture-x86",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendArchitectureX86.Name,
                Description = LocKey.Setting.AutounattendArchitectureX86.Description,
                GroupName = LocKey.SettingGroup.ProcessorArchitecture,
                Icon = FluentIcons.DeveloperBoard,
                AddedInVersion = "26.09.07",
            },
            Targets =
            [
                new AutounattendArchitecture("arch", "x86"),
                new RegTarget("this-pc", [@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment"], "PROCESSOR_ARCHITECTURE", RegistryValueKind.String) { ReadOnly = true },
            ],
            States =
            [
                new() { Label = LocKey.Common.Checked, Set = new Dictionary<string, StateValue> { ["arch"] = Of("x86"), ["this-pc"] = Of("x86") }, Roles = [StateRole.WindowsDefault] },
                new() { Label = LocKey.Common.Unchecked, Set = new Dictionary<string, StateValue> { ["arch"] = Absent, ["this-pc"] = Exists } },
            ],
        },
        new()
        {
            Id = "autounattend-edition",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendEdition.Name,
                Description = LocKey.Setting.AutounattendEdition.Description,
                GroupName = LocKey.SettingGroup.EditionAndProductKey,
                Icon = FluentIcons.Desktop,
                AddedInVersion = "26.09.07",
            },
            Targets =
            [
                new AutounattendElement("key", "windowsPE", "Microsoft-Windows-Setup", "UserData/ProductKey/Key"),
                new AutounattendElement("show", "windowsPE", "Microsoft-Windows-Setup", "UserData/ProductKey/WillShowUI"),
            ],
            // Generic RTM install keys: https://gist.github.com/ThiagoBarradas/e21d09bdc896892299af0b21e43f1069#rtm-generic-keys
            States =
            [
                // Not a real key: Setup rejects it and, with WillShowUI=Always, lists every edition on the media instead.
                new() { Label = LocKey.Setting.AutounattendEdition.Option0, Set = new Dictionary<string, StateValue> { ["key"] = Of("00000-00000-00000-00000-00000"), ["show"] = Of("Always") }, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
                new() { Label = LocKey.Setting.AutounattendEdition.Option1, Set = new Dictionary<string, StateValue> { ["key"] = Of("YTMG3-N6DKC-DKB77-7M9GH-8HVX7"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option2, Set = new Dictionary<string, StateValue> { ["key"] = Of("4CPRK-NM3K3-X6XXQ-RXX86-WXCHW"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option3, Set = new Dictionary<string, StateValue> { ["key"] = Of("BT79Q-G7N6G-PGBYW-4YWX6-6F4BT"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option4, Set = new Dictionary<string, StateValue> { ["key"] = Of("VK7JG-NPHTM-C97JM-9MPGT-3V66T"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option5, Set = new Dictionary<string, StateValue> { ["key"] = Of("2B87N-8KFHP-DKV6R-Y2C8J-PKCKT"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option6, Set = new Dictionary<string, StateValue> { ["key"] = Of("DXG7C-N36C4-C4HTG-X4T3X-2YV77"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option7, Set = new Dictionary<string, StateValue> { ["key"] = Of("WYPNQ-8C467-V2W6J-TX4WX-WT2RQ"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option8, Set = new Dictionary<string, StateValue> { ["key"] = Of("8PTT6-RNW4C-6V7J2-C2D3X-MHBPB"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option9, Set = new Dictionary<string, StateValue> { ["key"] = Of("GJTYN-HDMQY-FRR76-HVGC7-QPF8P"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option10, Set = new Dictionary<string, StateValue> { ["key"] = Of("YNMGQ-8RYV3-4PGQ3-C8XTP-7CFBY"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option11, Set = new Dictionary<string, StateValue> { ["key"] = Of("84NGF-MHBT6-FXBX8-QWJK7-DRR8H"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option12, Set = new Dictionary<string, StateValue> { ["key"] = Of("XGVPP-NMH47-7TTHJ-W3FW7-8HV2C"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option13, Set = new Dictionary<string, StateValue> { ["key"] = Of("WGGHN-J84D6-QYCPR-T7PJ7-X766F"), ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option14, Set = new Dictionary<string, StateValue> { ["key"] = Absent, ["show"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendEdition.Option15, Set = new Dictionary<string, StateValue> { ["key"] = Absent, ["show"] = Of("Never") } },
            ],
        },
        new()
        {
            Id = "autounattend-product-key",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendProductKey.Name,
                Description = LocKey.Setting.AutounattendProductKey.Description,
                GroupName = LocKey.SettingGroup.EditionAndProductKey,
                Icon = FluentIcons.LockClosedKey,
                AddedInVersion = "26.09.07",
            },
            TextBox = new(new TextRule(
                "^([A-Z0-9]{5}-){4}[A-Z0-9]{5}$",
                UpperCase: true,
                LocKey.Setting.AutounattendProductKey.Error,
                AllowVariables: true)),
            Targets =
            [
                new AutounattendElement("key", "windowsPE", "Microsoft-Windows-Setup", "UserData/ProductKey/Key"),
                new AutounattendElement("activate", "specialize", "Microsoft-Windows-Shell-Setup", "ProductKey"),
            ],
            UiParentId = "autounattend-edition",
            EnabledWhen = new("autounattend-edition", [LocKey.Setting.AutounattendEdition.Option14]),
        },
        new()
        {
            Id = "autounattend-media-editions",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendMediaEditions.Name,
                Description = LocKey.Setting.AutounattendMediaEditions.Description,
                GroupName = LocKey.SettingGroup.EditionAndProductKey,
                Icon = FluentIcons.BoxDismiss,
                AddedInVersion = "26.10.04",
            },
            Targets = [new AutounattendMedia("keep")],
            States =
            [
                new() { Label = LocKey.Setting.AutounattendMediaEditions.Option0, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
                new() { Label = LocKey.Setting.AutounattendMediaEditions.Option1 },
                new() { Label = LocKey.Setting.AutounattendMediaEditions.Option2 },
            ],
            UiParentId = "autounattend-edition",
        },
        new()
        {
            Id = "autounattend-media-editions-list",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendMediaEditionsList.Name,
                Description = LocKey.Setting.AutounattendMediaEditionsList.Description,
                GroupName = LocKey.SettingGroup.EditionAndProductKey,
                Icon = FluentIcons.CheckboxChecked,
                AddedInVersion = "26.10.04",
            },
            CheckList = new(CheckListSource.MediaEditions),
            Targets = [new AutounattendMedia("editions")],
            UiParentId = "autounattend-edition",
            VisibleWhen = new("autounattend-media-editions", [LocKey.Setting.AutounattendMediaEditions.Option2]),
        },
        new()
        {
            Id = "autounattend-hardware-checks",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendHardwareChecks.Name,
                Description = LocKey.Setting.AutounattendHardwareChecks.Description,
                GroupName = LocKey.SettingGroup.Windows11Requirements,
                Icon = FluentIcons.ShieldCheckmark,
                AddedInVersion = "26.09.07",
            },
            States =
            [
                new() { Label = LocKey.Common.Enabled, Roles = [StateRole.WindowsDefault] },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.Recommended],
                    // Microsoft documents none of these LabConfig values.
                    Effects =
                    [
                        new AutounattendCommand("windowsPE", "Microsoft-Windows-Setup", "reg.exe add \"HKLM\\SYSTEM\\Setup\\LabConfig\" /v BypassTPMCheck /t REG_DWORD /d 1 /f", "Order 1-6: Skip Windows 11 Hardware Requirement Checks"),
                        new AutounattendCommand("windowsPE", "Microsoft-Windows-Setup", "reg.exe add \"HKLM\\SYSTEM\\Setup\\LabConfig\" /v BypassSecureBootCheck /t REG_DWORD /d 1 /f"),
                        new AutounattendCommand("windowsPE", "Microsoft-Windows-Setup", "reg.exe add \"HKLM\\SYSTEM\\Setup\\LabConfig\" /v BypassStorageCheck /t REG_DWORD /d 1 /f"),
                        new AutounattendCommand("windowsPE", "Microsoft-Windows-Setup", "reg.exe add \"HKLM\\SYSTEM\\Setup\\LabConfig\" /v BypassCPUCheck /t REG_DWORD /d 1 /f"),
                        new AutounattendCommand("windowsPE", "Microsoft-Windows-Setup", "reg.exe add \"HKLM\\SYSTEM\\Setup\\LabConfig\" /v BypassRAMCheck /t REG_DWORD /d 1 /f"),
                        new AutounattendCommand("windowsPE", "Microsoft-Windows-Setup", "reg.exe add \"HKLM\\SYSTEM\\Setup\\LabConfig\" /v BypassDiskCheck /t REG_DWORD /d 1 /f"),
                    ],
                },
            ],
        },
        // The partition screen is the one windowsPE screen an answer file cannot skip by hiding it: Setup needs a
        // partition to install to. DiskConfigurationWriter builds the layout, because CreatePartition is a repeated
        // element no single target path can address - the same reason LocalAccount has AccountWriter.
        new()
        {
            Id = "autounattend-disk",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendDisk.Name,
                Description = LocKey.Setting.AutounattendDisk.Description,
                GroupName = LocKey.SettingGroup.DiskAndPartitions,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.09.22",
            },
            // WillShowUI OnError rather than Never: a layout that will not apply puts the partition screen back
            // in front of the user instead of ending the installation.
            Targets = [new AutounattendElement("show-ui", "windowsPE", "Microsoft-Windows-Setup", "DiskConfiguration/WillShowUI")],
            States =
            [
                new() { Label = LocKey.Setting.AutounattendDisk.Option0, Set = new Dictionary<string, StateValue> { ["show-ui"] = Absent }, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
                new() { Label = LocKey.Setting.AutounattendDisk.Option1, Set = new Dictionary<string, StateValue> { ["show-ui"] = Of("OnError") } },
                new() { Label = LocKey.Setting.AutounattendDisk.Option2, Set = new Dictionary<string, StateValue> { ["show-ui"] = Of("OnError") } },
            ],
        },
        new()
        {
            Id = "autounattend-disk-number",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendDiskNumber.Name,
                Description = LocKey.Setting.AutounattendDiskNumber.Description,
                GroupName = LocKey.SettingGroup.DiskAndPartitions,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.09.22",
            },
            TextBox = new(new TextRule(
                "^[^\\s<>]{1,128}$",
                UpperCase: false,
                LocKey.Setting.AutounattendDiskNumber.Error),
                Default: "0"),
            Targets = [new AutounattendElement("disk-id", "windowsPE", "Microsoft-Windows-Setup", "DiskConfiguration/Disk/DiskID")],
            UiParentId = "autounattend-disk",
            EnabledWhen = new("autounattend-disk", [LocKey.Setting.AutounattendDisk.Option1, LocKey.Setting.AutounattendDisk.Option2]),
        },
        new()
        {
            Id = "autounattend-disk-system-size",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendDiskSystemSize.Name,
                Description = LocKey.Setting.AutounattendDiskSystemSize.Description,
                GroupName = LocKey.SettingGroup.DiskAndPartitions,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.09.22",
            },
            TextBox = new(new TextRule(
                "^[1-9][0-9]{2,3}$",
                UpperCase: false,
                LocKey.Setting.AutounattendDiskSystemSize.Error,
                AllowVariables: true),
                Default: "300"),
            Targets = [new AutounattendElement("system-size", "windowsPE", "Microsoft-Windows-Setup", "DiskConfiguration/Disk/CreatePartitions")],
            UiParentId = "autounattend-disk",
            EnabledWhen = new("autounattend-disk", [LocKey.Setting.AutounattendDisk.Option1, LocKey.Setting.AutounattendDisk.Option2]),
        },
        new()
        {
            Id = "autounattend-disk-recovery-size",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendDiskRecoverySize.Name,
                Description = LocKey.Setting.AutounattendDiskRecoverySize.Description,
                GroupName = LocKey.SettingGroup.DiskAndPartitions,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.09.22",
            },
            // An empty box is a real answer here: no recovery partition, and Setup keeps the tools on C:.
            TextBox = new(new TextRule(
                "^(?:[1-9][0-9]{2,4})?$",
                UpperCase: false,
                LocKey.Setting.AutounattendDiskRecoverySize.Error,
                AllowVariables: true),
                Default: "1000"),
            Targets = [new AutounattendElement("recovery-size", "windowsPE", "Microsoft-Windows-Setup", "DiskConfiguration/Disk/CreatePartitions")],
            UiParentId = "autounattend-disk",
            EnabledWhen = new("autounattend-disk", [LocKey.Setting.AutounattendDisk.Option1, LocKey.Setting.AutounattendDisk.Option2]),
        },
        new()
        {
            Id = "autounattend-disk-windows-size",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendDiskWindowsSize.Name,
                Description = LocKey.Setting.AutounattendDiskWindowsSize.Description,
                GroupName = LocKey.SettingGroup.DiskAndPartitions,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.12.09",
            },
            TextBox = new(new TextRule(
                "(?i)^(?:[1-9][0-9]*(?:\\.[0-9]+)?(?:%|GB|MB)?)?$",
                UpperCase: false,
                LocKey.Setting.AutounattendDiskWindowsSize.Error,
                AllowVariables: true)),
            Targets = [new AutounattendElement("windows-size", "windowsPE", "Microsoft-Windows-Setup", "DiskConfiguration/Disk/CreatePartitions")],
            UiParentId = "autounattend-disk",
            EnabledWhen = new("autounattend-disk", [LocKey.Setting.AutounattendDisk.Option1, LocKey.Setting.AutounattendDisk.Option2]),
        },
        new()
        {
            Id = "autounattend-disk-extra-partitions",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendDiskExtraPartitions.Name,
                Description = LocKey.Setting.AutounattendDiskExtraPartitions.Description,
                GroupName = LocKey.SettingGroup.DiskAndPartitions,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.12.09",
            },
            List = new(
                [
                    new Field("label", FieldKind.Text, LocKey.AutounattendExtraPartitions.Label, Rule: new TextRule(
                        "^.{1,32}$",
                        UpperCase: false,
                        LocKey.AutounattendExtraPartitions.LabelError,
                        AllowVariables: true,
                        AllowEmbeddedVariables: true)),
                    new Field("format", FieldKind.Selection, LocKey.AutounattendExtraPartitions.Format,
                        Options:
                        [
                            LocKey.AutounattendExtraPartitions.FormatNtfs,
                            LocKey.AutounattendExtraPartitions.FormatDevDrive,
                            LocKey.AutounattendExtraPartitions.FormatRefs,
                            LocKey.AutounattendExtraPartitions.FormatExFat,
                            LocKey.AutounattendExtraPartitions.FormatFat32,
                        ],
                        Default: "0"),
                    new Field("size", FieldKind.Text, LocKey.AutounattendExtraPartitions.Size,
                        Tooltip: LocKey.AutounattendExtraPartitions.SizeTooltip,
                        Rule: new TextRule(
                            "(?i)^(?:[1-9][0-9]*(?:\\.[0-9]+)?(?:%|GB|MB)?)?$",
                            UpperCase: false,
                            LocKey.AutounattendExtraPartitions.SizeError,
                            AllowVariables: true)),
                    new Field("min-size", FieldKind.Text, LocKey.AutounattendExtraPartitions.MinSize,
                        Tooltip: LocKey.AutounattendExtraPartitions.MinSizeTooltip,
                        Rule: new TextRule(
                            "(?i)^(?:[1-9][0-9]*(?:\\.[0-9]+)?(?:GB|MB)?)?$",
                            UpperCase: false,
                            LocKey.AutounattendExtraPartitions.MinSizeError,
                            AllowVariables: true)),
                    new Field("letter", FieldKind.Selection, LocKey.AutounattendExtraPartitions.Letter,
                        Options:
                        [
                            LocKey.AutounattendExtraPartitions.LetterAuto,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option0,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option1,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option2,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option3,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option4,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option5,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option6,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option7,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option8,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option9,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option10,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option11,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option12,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option13,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option14,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option15,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option16,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option17,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option18,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option19,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option20,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option21,
                            LocKey.Setting.AutounattendUserFoldersLetter.Option22,
                        ],
                        Default: "0"),
                    new Field("letter-conflict", FieldKind.Selection, LocKey.AutounattendExtraPartitions.LetterConflict,
                        Options:
                        [
                            LocKey.AutounattendExtraPartitions.LetterConflictNext,
                            LocKey.AutounattendExtraPartitions.LetterConflictFail,
                        ],
                        Default: "0",
                        OnlyWhen: new FieldCondition("letter", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23)),
                ],
                Add: LocKey.AutounattendExtraPartitions.Add,
                Remove: LocKey.AutounattendExtraPartitions.Remove,
                CanBeEmpty: true),
            Targets = [new AutounattendElement("extra-partitions", "windowsPE", "Microsoft-Windows-Setup", "DiskConfiguration/Disk/CreatePartitions")],
            UiParentId = "autounattend-disk",
            EnabledWhen = new("autounattend-disk", [LocKey.Setting.AutounattendDisk.Option1, LocKey.Setting.AutounattendDisk.Option2]),
        },
        // Compact goes last in OSImage, after InstallTo when the disk card wrote one. Setup compresses the install
        // only when the element says true; leaving it out is Setup's own choice.
        new()
        {
            Id = "autounattend-compact",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendCompact.Name,
                Description = LocKey.Setting.AutounattendCompact.Description,
                GroupName = LocKey.SettingGroup.DiskAndPartitions,
                Icon = FluentIcons.ArrowBetweenDown,
                AddedInVersion = "26.11.09",
            },
            Targets = [new AutounattendElement("compact", "windowsPE", "Microsoft-Windows-Setup", "ImageInstall/OSImage/Compact")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["compact"] = Of("true") } },
                new() { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["compact"] = Absent }, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
            ],
        },
        new()
        {
            Id = "autounattend-account",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendAccount.Name,
                Description = LocKey.Setting.AutounattendAccount.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.PersonSettings,
                AddedInVersion = "26.09.07",
            },
            Targets = [new AutounattendElement("hide-online", "oobeSystem", "Microsoft-Windows-Shell-Setup", "OOBE/HideOnlineAccountScreens")],
            States =
            [
                // OOBE skips its account phase when UserAccounts creates an account, so only this state keeps OOBE offline.
                // Controls is the whole decision about the adapter cut: OobeNetworkWriter reads it for the file and the
                // page reads it for the card, so a mode that decides for the user cannot show one answer and write another.
                // Option 2 declares none, which is what leaves the choice with the user.
                new()
                {
                    Label = LocKey.Setting.AutounattendAccount.Option0,
                    Set = new Dictionary<string, StateValue> { ["hide-online"] = Of("true") },
                    Roles = [StateRole.Recommended],
                    Controls = new Dictionary<string, LocKey> { ["autounattend-oobe-network"] = LocKey.Setting.AutounattendOobeNetwork.Option1 },
                    Effects =
                    [
                        new AutounattendCommand("specialize", "Microsoft-Windows-Deployment",
                            "reg.exe add \"HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\OOBE\" /v BypassNRO /t REG_DWORD /d 1 /f",
                            "Registry Entry to Create a Local Account during OOBE"),
                    ],
                },
                new()
                {
                    Label = LocKey.Setting.AutounattendAccount.Option1,
                    Set = new Dictionary<string, StateValue> { ["hide-online"] = Absent },
                    Roles = [StateRole.WindowsDefault],
                    Controls = new Dictionary<string, LocKey> { ["autounattend-oobe-network"] = LocKey.Setting.AutounattendOobeNetwork.Option0 },
                },
                new() { Label = LocKey.Setting.AutounattendAccount.Option2, Set = new Dictionary<string, StateValue> { ["hide-online"] = Of("true") } },
            ],
        },
        new()
        {
            Id = "autounattend-accounts",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendAccounts.Name,
                Description = LocKey.Setting.AutounattendAccounts.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.People,
                AddedInVersion = "26.09.07",
            },
            List = new(
                [
                    // Windows account-name rules: 1 to 20 characters, no reserved punctuation, not only dots and spaces.
                    new Field("name", FieldKind.Text, LocKey.AutounattendAccounts.Name, Rule: new TextRule(
                        "^(?![. ]+$)[^\"/\\\\\\[\\]:;|=,+*?<>]{1,20}$",
                        UpperCase: false,
                        LocKey.Setting.AutounattendAccounts.Error,
                        AllowVariables: true,
                        AllowEmbeddedVariables: true)),
                    new Field("display-name", FieldKind.Text, LocKey.AutounattendAccounts.DisplayName),
                    new Field("group", FieldKind.Selection, LocKey.AutounattendAccounts.Group,
                        Options: [LocKey.AutounattendAccounts.GroupAdministrators, LocKey.AutounattendAccounts.GroupUsers],
                        Default: "0"),
                    new Field("password", FieldKind.Password, LocKey.AutounattendAccounts.Password),
                    new Field("obscure", FieldKind.CheckBox, LocKey.AutounattendAccounts.Obscure,
                        Tooltip: LocKey.AutounattendAccounts.ObscureTooltip,
                        Default: "true"),
                    // Windows signs one account in, once, and it has to be an administrator.
                    new Field("auto-logon", FieldKind.CheckBox, LocKey.AutounattendAccounts.AutoLogon,
                        Tooltip: LocKey.AutounattendAccounts.AutoLogonTooltip,
                        OneRowOnly: true,
                        OnlyWhen: new FieldCondition("group", 0)),
                    new Field("change-password", FieldKind.CheckBox, LocKey.AutounattendAccounts.ChangePassword,
                        Tooltip: LocKey.AutounattendAccounts.ChangePasswordTooltip,
                        Default: "false"),
                ],
                // Setup clears the AutoLogon credentials from its cached copy of the file, but not a LocalAccount password.
                new AutounattendFirstLogonCommand(
                    "cmd.exe /c del /q C:\\Windows\\Panther\\unattend.xml",
                    "Deletes the Cached Answer File Carrying the Account Passwords"),
                new Dictionary<string, string> { ["name"] = "name", ["display-name"] = "display-name" },
                LocKey.AutounattendAccounts.Add,
                LocKey.AutounattendAccounts.Remove),
            Targets =
            [
                new AutounattendElement("accounts", "oobeSystem", "Microsoft-Windows-Shell-Setup", "UserAccounts/LocalAccounts"),
                new RegTarget("name", [@"HKEY_CURRENT_USER\Volatile Environment"], "USERNAME", RegistryValueKind.String) { ReadOnly = true },
                new RegTarget("display-name", [@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI"], "LastLoggedOnDisplayName", RegistryValueKind.String) { ReadOnly = true },
            ],
            UiParentId = "autounattend-account",
            EnabledWhen = new("autounattend-account", [LocKey.Setting.AutounattendAccount.Option2]),
        },
        new()
        {
            Id = "autounattend-oobe-network",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendOobeNetwork.Name,
                Description = LocKey.Setting.AutounattendOobeNetwork.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.GlobeOff,
                AddedInVersion = "26.09.22",
            },
            States =
            [
                new() { Label = LocKey.Setting.AutounattendOobeNetwork.Option0, Roles = [StateRole.WindowsDefault] },
                // What a new file starts on, and what a local account has no choice about: Setup downloads updates over any
                // connection it has, which is most of the wait between the last screen and the desktop.
                new()
                {
                    Label = LocKey.Setting.AutounattendOobeNetwork.Option1,
                    Roles = [StateRole.Recommended],
                    Effects =
                    [
                        new AutounattendCommand("specialize", "Microsoft-Windows-Deployment",
                            "powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -Command \"Get-NetAdapter | Disable-NetAdapter -Confirm:$false\"",
                            "Disable All Network Adapters Temporarily so Windows Doesn't Update During OOBE and to Allow Local Account Creation"),
                        new AutounattendFirstLogonCommand(
                            "powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -Command \"Get-NetAdapter | Enable-NetAdapter -Confirm:$false\"",
                            "Enables Network Adapters After OOBE Completes"),
                    ],
                },
            ],
            UiParentId = "autounattend-account",
            EnabledWhen = new("autounattend-account", [LocKey.Setting.AutounattendAccount.Option2]),
        },
        new()
        {
            Id = "autounattend-user-folders",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserFolders.Name,
                Description = LocKey.Setting.AutounattendUserFolders.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.FolderPerson,
                AddedInVersion = "26.10.02",
            },
            // The choices only record what to look for. The new PC's drives are not known until setup runs on it, so
            // the folder card's scripts find the drive there, by its role or label, never by a letter typed here.
            States =
            [
                new() { Label = LocKey.Setting.AutounattendUserFolders.Option0, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
                new() { Label = LocKey.Setting.AutounattendUserFolders.Option1, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Mode', 'Role')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFolders.Option2, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Mode', 'Label')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFolders.Option3, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Mode', 'Label')", RunContext.System) { LogsOwnOutcome = true }] },
            ],
        },
        new()
        {
            Id = "autounattend-user-folders-label",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserFoldersLabel.Name,
                Description = LocKey.Setting.AutounattendUserFoldersLabel.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.10.02",
            },
            // This PC's labels are only suggestions: the new PC is searched for the label at setup.
            Options = new(OptionSource.VolumeLabels) { NoChoiceLabel = LocKey.Setting.AutounattendUserFoldersLabel.OptionNone },
            CustomStateScripts = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Label', '{{value}}')", RunContext.System) { LogsOwnOutcome = true }],
            UiParentId = "autounattend-user-folders",
            VisibleWhen = new("autounattend-user-folders", [LocKey.Setting.AutounattendUserFolders.Option2]),
        },
        new()
        {
            Id = "autounattend-user-folders-label-typed",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserFoldersLabelTyped.Name,
                Description = LocKey.Setting.AutounattendUserFoldersLabelTyped.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.10.02",
            },
            TextBox = new(new TextRule(
                "^.{1,32}$",
                UpperCase: false,
                LocKey.Setting.AutounattendUserFoldersLabelTyped.Error,
                AllowVariables: true,
                AllowEmbeddedVariables: true)),
            CustomStateScripts = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Label', '{{value}}')", RunContext.System) { LogsOwnOutcome = true }],
            UiParentId = "autounattend-user-folders",
            VisibleWhen = new("autounattend-user-folders", [LocKey.Setting.AutounattendUserFolders.Option3]),
        },
        new()
        {
            Id = "autounattend-user-folders-min-size",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserFoldersMinSize.Name,
                Description = LocKey.Setting.AutounattendUserFoldersMinSize.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.Ruler,
                AddedInVersion = "26.10.02",
            },
            // An empty box sets no minimum.
            TextBox = new(new TextRule(
                "^(?:[1-9][0-9]{0,5})?$",
                UpperCase: false,
                LocKey.Setting.AutounattendUserFoldersMinSize.Error,
                AllowVariables: true)),
            CustomStateScripts = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'MinSizeGB', '{{value}}')", RunContext.System) { LogsOwnOutcome = true }],
            UiParentId = "autounattend-user-folders",
            VisibleWhen = new("autounattend-user-folders", [LocKey.Setting.AutounattendUserFolders.Option1]),
        },
        new()
        {
            Id = "autounattend-user-folders-drive-type",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserFoldersDriveType.Name,
                Description = LocKey.Setting.AutounattendUserFoldersDriveType.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.10.02",
            },
            // Get-PhysicalDisk's MediaType names the two.
            States =
            [
                new() { Label = LocKey.Setting.AutounattendUserFoldersDriveType.Option0, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersDriveType.Option1, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'MediaType', 'SSD')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersDriveType.Option2, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'MediaType', 'HDD')", RunContext.System) { LogsOwnOutcome = true }] },
            ],
            UiParentId = "autounattend-user-folders",
            VisibleWhen = new("autounattend-user-folders", [LocKey.Setting.AutounattendUserFolders.Option1]),
        },
        new()
        {
            Id = "autounattend-user-folders-blank",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserFoldersBlank.Name,
                Description = LocKey.Setting.AutounattendUserFoldersBlank.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.10.02",
            },
            // Only a disk with no partitions at all is ever formatted.
            States =
            [
                new() { Label = LocKey.Common.Enabled, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'PrepareBlankDisk', '1')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
            ],
            UiParentId = "autounattend-user-folders",
            EnabledWhen = new("autounattend-user-folders", [LocKey.Setting.AutounattendUserFolders.Option1, LocKey.Setting.AutounattendUserFolders.Option2, LocKey.Setting.AutounattendUserFolders.Option3]),
        },
        new()
        {
            Id = "autounattend-user-folders-letter",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserFoldersLetter.Name,
                Description = LocKey.Setting.AutounattendUserFoldersLetter.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.HardDrive,
                AddedInVersion = "26.10.02",
            },
            // The letter is given to the drive once it is found; it never decides which drive that is.
            States =
            [
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option0, Roles = [StateRole.Recommended, StateRole.WindowsDefault], Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'D')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option1, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'E')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option2, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'F')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option3, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'G')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option4, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'H')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option5, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'I')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option6, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'J')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option7, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'K')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option8, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'L')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option9, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'M')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option10, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'N')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option11, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'O')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option12, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'P')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option13, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'Q')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option14, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'R')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option15, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'S')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option16, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'T')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option17, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'U')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option18, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'V')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option19, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'W')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option20, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'X')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option21, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'Y')", RunContext.System) { LogsOwnOutcome = true }] },
                new() { Label = LocKey.Setting.AutounattendUserFoldersLetter.Option22, Effects = [new ScriptEffect(@"[Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Letter', 'Z')", RunContext.System) { LogsOwnOutcome = true }] },
            ],
            UiParentId = "autounattend-user-folders",
            EnabledWhen = new("autounattend-user-folders", [LocKey.Setting.AutounattendUserFolders.Option1, LocKey.Setting.AutounattendUserFolders.Option2, LocKey.Setting.AutounattendUserFolders.Option3]),
        },
        new()
        {
            Id = "autounattend-user-folders-folder",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserFoldersFolder.Name,
                Description = LocKey.Setting.AutounattendUserFoldersFolder.Description,
                GroupName = LocKey.SettingGroup.Accounts,
                Icon = FluentIcons.FolderPerson,
                AddedInVersion = "26.10.02",
            },
            TextBox = new(
                new TextRule(@"^[^:*?""<>|]+$", UpperCase: false, LocKey.Setting.AutounattendUserFoldersFolder.Error),
                Default: @"Users\%USERNAME%"),
            // Last on the page, so every record the cards above write is in place when the system script reads it.
            // The system script runs once before anyone signs in: it finds the drive, formats it only when asked and
            // only when it has no partitions, gives it its letter and records its root. The user script runs as each
            // account at its first sign-in, before the restart that follows it, so Explorer starts on the new
            // folders. User Shell Folders is what Explorer reads; Windows rebuilds Shell Folders from it. A value is
            // changed only once its folder exists and takes a file, and nothing is overwritten or deleted.
            CustomStateScripts =
            [
                new ScriptEffect(@"try {
    $rec = Get-ItemProperty -Path 'HKLM:\SOFTWARE\Winhance\UserFolders' -ErrorAction Stop
    $winDisk = (Get-Partition -DriveLetter $env:SystemDrive[0] -ErrorAction Stop).DiskNumber
    $internal = @(Get-Disk -ErrorAction Stop | Where-Object { $_.BusType -notin 'USB', 'SD', 'MMC' })
    $others = @($internal | Where-Object { -not $_.IsBoot -and -not $_.IsSystem -and $_.Number -ne $winDisk })
    $blank = @($others | Where-Object { $_.PartitionStyle -eq 'RAW' -or $_.NumberOfPartitions -eq 0 })
    $label = 'Data'
    $volume = $null
    $disk = $null
    if ($rec.Mode -eq 'Label') {
        $label = $rec.Label
        $volume = Get-Volume -ErrorAction Stop | Where-Object { $_.DriveType -eq 'Fixed' -and $_.FileSystemLabel -eq $label -and ($_ | Get-Partition -ErrorAction SilentlyContinue).DiskNumber -in $internal.Number } | Select-Object -First 1
        if (-not $volume -and $rec.PrepareBlankDisk) { $disk = $blank | Sort-Object Size -Descending | Select-Object -First 1 }
        if (-not $volume -and -not $disk) { throw ""no internal drive is labelled '$label'"" }
    } else {
        $fits = @($others | Where-Object { ($rec.PrepareBlankDisk -or $_.Number -notin $blank.Number) -and (-not $rec.MinSizeGB -or $_.Size -ge [int64]$rec.MinSizeGB * 1GB) -and (-not $rec.MediaType -or (Get-PhysicalDisk | Where-Object DeviceId -eq ""$($_.Number)"").MediaType -eq $rec.MediaType) })
        $disk = $fits | Sort-Object Size -Descending | Select-Object -First 1
        if (-not $disk) { throw 'no other internal drive matches' }
        if ($disk.Number -notin $blank.Number) {
            $volume = Get-Partition -DiskNumber $disk.Number -ErrorAction Stop | Get-Volume -ErrorAction SilentlyContinue | Where-Object { $_.DriveType -eq 'Fixed' -and $_.FileSystem } | Sort-Object Size -Descending | Select-Object -First 1
            if (-not $volume) { throw ""disk $($disk.Number) has no formatted volume"" }
        }
    }
    if (-not $volume) {
        if ($disk.IsOffline) { Set-Disk -Number $disk.Number -IsOffline $false -ErrorAction Stop }
        if ($disk.PartitionStyle -eq 'RAW') { Initialize-Disk -Number $disk.Number -PartitionStyle GPT -ErrorAction Stop }
        $volume = New-Partition -DiskNumber $disk.Number -UseMaximumSize -ErrorAction Stop | Format-Volume -FileSystem NTFS -NewFileSystemLabel $label -Confirm:$false -ErrorAction Stop
        Write-Log ""User folders: formatted blank disk $($disk.Number) as NTFS '$label'"" ""INFO""
    }
    $want = $rec.Letter
    $letter = ""$($volume.DriveLetter)"".Trim([char]0)
    if ($letter -ne $want) {
        $holder = Get-CimInstance Win32_Volume -Filter ""DriveLetter = '${want}:'"" -ErrorAction Stop
        if ($holder.DriveType -in 2, 5) {
            $used = @((Get-CimInstance Win32_Volume -ErrorAction Stop).DriveLetter)
            $spare = [char[]]'ZYXWVUTSRQPONMLKJIHGFE' | Where-Object { ""${_}:"" -notin $used -and ""$_"" -ne $want } | Select-Object -First 1
            $holder | Set-CimInstance -Property @{ DriveLetter = ""${spare}:"" } -ErrorAction Stop
            $holder = $null
        }
        if ($holder) {
            Write-Log ""User folders: ${want}: belongs to another fixed drive, so their drive keeps its own letter"" ""WARNING""
        } else {
            Get-CimInstance Win32_Volume -ErrorAction Stop | Where-Object DeviceID -eq $volume.Path | Set-CimInstance -Property @{ DriveLetter = ""${want}:"" } -ErrorAction Stop
            $letter = $want
        }
    }
    if (-not $letter) { throw ""the drive has no letter and ${want}: is taken"" }
    [Microsoft.Win32.Registry]::SetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Winhance\UserFolders', 'Root', ""${letter}:\"")
    Write-Log ""User folders: using ${letter}:\ ($($volume.FileSystemLabel))"" ""INFO""
} catch {
    Write-Log ""User folders stay in C:\Users: $($_.Exception.Message)"" ""WARNING""
}", RunContext.System) { LogsOwnOutcome = true },
                new ScriptEffect(@"$root = (Get-ItemProperty -Path 'HKLM:\SOFTWARE\Winhance\UserFolders' -ErrorAction SilentlyContinue).Root
if (-not $root) {
    Write-Log ""User folders stay in C:\Users: setup found no drive for them"" ""WARNING""
} else {
    $base = Join-Path $root ([Environment]::ExpandEnvironmentVariables('{{value}}'))
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders'
    $folders = [ordered]@{ 'Desktop' = 'Desktop'; 'Personal' = 'Documents'; '{374DE290-123F-4565-9164-39C4925E467B}' = 'Downloads'; 'My Music' = 'Music'; 'My Pictures' = 'Pictures'; 'My Video' = 'Videos' }
    $failed = @()
    foreach ($name in $folders.Keys) {
        try {
            $target = Join-Path $base $folders[$name]
            New-Item -Path $target -ItemType Directory -Force -ErrorAction Stop | Out-Null
            $probe = Join-Path $target ""$([guid]::NewGuid()).tmp""
            [System.IO.File]::WriteAllText($probe, '')
            Remove-Item -LiteralPath $probe -Force -ErrorAction Stop
            $current = [Environment]::ExpandEnvironmentVariables([string](Get-ItemProperty -Path $key -Name $name -ErrorAction SilentlyContinue).$name)
            if ($current -and $current -ne $target -and (Test-Path -LiteralPath $current)) {
                Get-ChildItem -LiteralPath $current -Force | Where-Object { -not (Test-Path -LiteralPath (Join-Path $target $_.Name)) } | Move-Item -Destination $target -ErrorAction SilentlyContinue
            }
            Set-ItemProperty -Path $key -Name $name -Value $target -Type ExpandString -ErrorAction Stop
        } catch {
            $failed += ""$($folders[$name]) ($($_.Exception.Message))""
        }
    }
    if ($failed) {
        Write-Log ""User folders: not set on ${base}: $($failed -join '; ')"" ""WARNING""
    } else {
        Write-Log ""User folders: all six now on $base"" ""SUCCESS""
    }
}", RunContext.User) { LogsOwnOutcome = true },
            ],
            UiParentId = "autounattend-user-folders",
            EnabledWhen = new("autounattend-user-folders", [LocKey.Setting.AutounattendUserFolders.Option1, LocKey.Setting.AutounattendUserFolders.Option2, LocKey.Setting.AutounattendUserFolders.Option3]),
        },
        new()
        {
            Id = "autounattend-setup-language",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendSetupLanguage.Name,
                Description = LocKey.Setting.AutounattendSetupLanguage.Description,
                GroupName = LocKey.SettingGroup.SetupScreens,
                Icon = FluentIcons.Translate,
                AddedInVersion = "26.09.22",
            },
            // No Path, so the list is every language rather than this PC's: the file is for media this PC has
            // never seen, and SetupUILanguage has to name a language that media actually carries.
            Options = new(OptionSource.DisplayLanguages) { NoChoiceLabel = LocKey.Setting.AutounattendSetupLanguage.OptionAsk },
            Targets =
            [
                new AutounattendElement("setup-ui", "windowsPE", "Microsoft-Windows-International-Core-WinPE", "SetupUILanguage/UILanguage"),
                new AutounattendElement("ui", "windowsPE", "Microsoft-Windows-International-Core-WinPE", "UILanguage"),
            ],
        },
        new()
        {
            Id = "autounattend-licence-page",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendLicencePage.Name,
                Description = LocKey.Setting.AutounattendLicencePage.Description,
                GroupName = LocKey.SettingGroup.SetupScreens,
                Icon = FluentIcons.DocumentCheckmark,
                AddedInVersion = "26.09.07",
            },
            Targets = [new AutounattendElement("hide", "oobeSystem", "Microsoft-Windows-Shell-Setup", "OOBE/HideEULAPage")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["hide"] = Absent }, Roles = [StateRole.WindowsDefault] },
                new() { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["hide"] = Of("true") }, Roles = [StateRole.Recommended] },
            ],
        },
        new()
        {
            Id = "autounattend-oem-registration-page",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendOemRegistrationPage.Name,
                Description = LocKey.Setting.AutounattendOemRegistrationPage.Description,
                GroupName = LocKey.SettingGroup.SetupScreens,
                Icon = FluentIcons.Building,
                AddedInVersion = "26.09.07",
            },
            Targets = [new AutounattendElement("hide", "oobeSystem", "Microsoft-Windows-Shell-Setup", "OOBE/HideOEMRegistrationScreen")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["hide"] = Absent }, Roles = [StateRole.WindowsDefault] },
                new() { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["hide"] = Of("true") }, Roles = [StateRole.Recommended] },
            ],
        },
        new()
        {
            Id = "autounattend-network-page",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendNetworkPage.Name,
                Description = LocKey.Setting.AutounattendNetworkPage.Description,
                GroupName = LocKey.SettingGroup.SetupScreens,
                Icon = FluentIcons.NetworkCheck,
                AddedInVersion = "26.09.07",
            },
            Targets = [new AutounattendElement("hide", "oobeSystem", "Microsoft-Windows-Shell-Setup", "OOBE/HideWirelessSetupInOOBE")],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["hide"] = Absent }, Roles = [StateRole.WindowsDefault] },
                new() { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["hide"] = Of("true") }, Roles = [StateRole.Recommended] },
            ],
        },
        new()
        {
            Id = "autounattend-privacy",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendPrivacy.Name,
                Description = LocKey.Setting.AutounattendPrivacy.Description,
                GroupName = LocKey.SettingGroup.SetupScreens,
                Icon = FluentIcons.ShieldLock,
                AddedInVersion = "26.09.07",
            },
            Targets = [new AutounattendElement("protect", "oobeSystem", "Microsoft-Windows-Shell-Setup", "OOBE/ProtectYourPC")],
            // ProtectYourPC: 3 turns every express setting off, 1 turns them on; with no element Setup asks.
            States =
            [
                new() { Label = LocKey.Setting.AutounattendPrivacy.Option0, Set = new Dictionary<string, StateValue> { ["protect"] = Of("3") }, Roles = [StateRole.Recommended] },
                new() { Label = LocKey.Setting.AutounattendPrivacy.Option1, Set = new Dictionary<string, StateValue> { ["protect"] = Of("1") } },
                new() { Label = LocKey.Setting.AutounattendPrivacy.Option2, Set = new Dictionary<string, StateValue> { ["protect"] = Absent }, Roles = [StateRole.WindowsDefault] },
            ],
        },
        new()
        {
            Id = "autounattend-computer-name",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendComputerName.Name,
                Description = LocKey.Setting.AutounattendComputerName.Description,
                GroupName = LocKey.SettingGroup.SetupScreens,
                Icon = FluentIcons.Laptop,
                AddedInVersion = "26.09.07",
            },
            TextBox = new(new TextRule(
                "^(?!\\d+$)[A-Za-z0-9](?:[A-Za-z0-9-]{0,13}[A-Za-z0-9])?$",
                UpperCase: false,
                LocKey.Setting.AutounattendComputerName.Error,
                AllowVariables: true,
                AllowEmbeddedVariables: true),
                SeedKey: "this-pc"),
            Targets =
            [
                new AutounattendElement("name", "specialize", "Microsoft-Windows-Shell-Setup", "ComputerName"),
                // The DNS host name keeps the case the user typed; the NetBIOS name beside it is upper-cased.
                new RegTarget("this-pc", [@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters"], "Hostname", RegistryValueKind.String) { ReadOnly = true },
            ],
        },
        // After the name card in file order, so TEMPNAME replaces the typed name; the rename script turns the typed
        // name into the prefix.
        new()
        {
            Id = "autounattend-computer-name-unique",
            UiParentId = "autounattend-computer-name",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendComputerNameUnique.Name,
                Description = LocKey.Setting.AutounattendComputerNameUnique.Description,
                GroupName = LocKey.SettingGroup.SetupScreens,
                Icon = FluentIcons.Fingerprint,
                AddedInVersion = "26.11.02",
            },
            Targets =
            [
                new AutounattendElement("name", "specialize", "Microsoft-Windows-Shell-Setup", "ComputerName"),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["name"] = Of("TEMPNAME") } },
                new() { Label = LocKey.Common.Disabled, Roles = [StateRole.Recommended, StateRole.WindowsDefault] },
            ],
        },
        new()
        {
            Id = "autounattend-user-script-system",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserScriptSystem.Name,
                Description = LocKey.Setting.AutounattendUserScriptSystem.Description,
                GroupName = LocKey.SettingGroup.YourOwnScripts,
                Icon = FluentIcons.Script,
                AddedInVersion = "26.09.21",
            },
            // The type picks the file's extension, and with it the encoding the extractor writes and the program that runs it.
            List = new(
                [
                    new Field("type", FieldKind.Selection, LocKey.AutounattendUserScripts.Type,
                        Options:
                        [
                            LocKey.AutounattendUserScripts.TypePowerShell,
                            LocKey.AutounattendUserScripts.TypeCmd,
                            LocKey.AutounattendUserScripts.TypeBatch,
                            LocKey.AutounattendUserScripts.TypeRegistry,
                        ],
                        Default: "0"),
                    new Field("script", FieldKind.Text, LocKey.AutounattendUserScripts.Script, MultiLine: true),
                ],
                Add: LocKey.AutounattendUserScripts.Add,
                Remove: LocKey.AutounattendUserScripts.Remove),
            Targets = [new AutounattendScript("script", RunContext.System)],
        },
        new()
        {
            Id = "autounattend-user-script-user",
            Display = new()
            {
                Name = LocKey.Setting.AutounattendUserScriptUser.Name,
                Description = LocKey.Setting.AutounattendUserScriptUser.Description,
                GroupName = LocKey.SettingGroup.YourOwnScripts,
                Icon = FluentIcons.Script,
                AddedInVersion = "26.09.21",
            },
            List = new(
                [
                    new Field("type", FieldKind.Selection, LocKey.AutounattendUserScripts.Type,
                        Options:
                        [
                            LocKey.AutounattendUserScripts.TypePowerShell,
                            LocKey.AutounattendUserScripts.TypeCmd,
                            LocKey.AutounattendUserScripts.TypeBatch,
                            LocKey.AutounattendUserScripts.TypeRegistry,
                        ],
                        Default: "0"),
                    new Field("script", FieldKind.Text, LocKey.AutounattendUserScripts.Script, MultiLine: true),
                ],
                Add: LocKey.AutounattendUserScripts.Add,
                Remove: LocKey.AutounattendUserScripts.Remove),
            Targets = [new AutounattendScript("script", RunContext.User)],
        },
    ];

    private const string WinhanceIconPath = @"C:\ProgramData\Winhance\Unattend\winhance.ico";
    private const string WinhanceIconBase64 = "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";

    private static string CreateWinhanceShortcutScript(string arguments) => @"$iconPath = ""{{icon-path}}""
$iconDir = [System.IO.Path]::GetDirectoryName($iconPath)
if (-not (Test-Path $iconDir)) { New-Item -Path $iconDir -ItemType Directory -Force | Out-Null }
[System.IO.File]::WriteAllBytes($iconPath, [System.Convert]::FromBase64String('{{icon-base64}}'))
$shortcutPath = ""C:\Users\Default\Desktop\Install Winhance.lnk""
$WshShell = New-Object -ComObject WScript.Shell
$shortcut = $WshShell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = ""C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe""
$shortcut.Arguments = ""{{arguments}}""
$shortcut.IconLocation = ""$iconPath,0""
$shortcut.WorkingDirectory = ""C:\Windows\System32""
$shortcut.Description = ""Download and install Winhance from GitHub""
$shortcut.Save()
$bytes = [System.IO.File]::ReadAllBytes($shortcutPath)
$bytes[21] = 34
[System.IO.File]::WriteAllBytes($shortcutPath, $bytes)"
        .Replace("{{icon-path}}", WinhanceIconPath)
        .Replace("{{icon-base64}}", WinhanceIconBase64)
        .Replace("{{arguments}}", arguments);
}
