using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class CustomizationUtilities
    {
        public static ItemGroup GetCustomizationUtilities()
        {
            return new ItemGroup
            {
                Name = "Customization Utilities",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-nilesoft-shell",
                        Name = "Nilesoft Shell",
                        Description = "Windows context menu customization tool",
                        WinGetPackageId = ["Nilesoft.Shell"],
                        ChocoPackageId = "nilesoft-shell",
                        WebsiteUrl = "https://nilesoft.org/",
                    },
                    new()
                    {
                        Id = "external-app-startallback",
                        Name = "StartAllBack (Win 11)",
                        Description = "Windows 11 Start menu and taskbar customization",
                        RegistryDisplayName = "StartAllBack",
                        WinGetPackageId = ["StartIsBack.StartAllBack"],
                        ChocoPackageId = "startallback",
                        MsStoreId = "XPFMHKP3QHRQRH",
                        WebsiteUrl = "https://www.startallback.com/",
                    },
                    new()
                    {
                        Id = "external-app-startisback",
                        Name = "StartIsBack++ (Win 10)",
                        Description = "Windows 10 Start menu and taskbar customization",
                        RegistrySubKeyName = "StartIsBack",
                        RegistryDisplayName = "StartIsBack++",
                        WinGetPackageId = ["StartIsBack.StartIsBack"],
                        WebsiteUrl = "https://www.startisback.com/",
                    },
                    new()
                    {
                        Id = "external-app-open-shell",
                        Name = "Open-Shell",
                        Description = "Classic style Start Menu for Windows",
                        WinGetPackageId = ["Open-Shell.Open-Shell-Menu"],
                        ChocoPackageId = "open-shell",
                        WebsiteUrl = "https://open-shell.github.io/Open-Shell-Menu/",
                    },
                    new()
                    {
                        Id = "external-app-windhawk",
                        Name = "Windhawk",
                        Description = "Customization platform for Windows",
                        WinGetPackageId = ["RamenSoftware.Windhawk"],
                        ChocoPackageId = "windhawk",
                        WebsiteUrl = "https://windhawk.net/",
                    },
                    new()
                    {
                        Id = "external-app-lively-wallpaper",
                        Name = "Lively Wallpaper",
                        Description = "Free and open-source animated desktop wallpaper application",
                        RegistryDisplayName = "Lively Wallpaper version {version}",
                        WinGetPackageId = ["rocksdanister.LivelyWallpaper"],
                        MsStoreId = "9NTM2QC6QWS7",
                        ChocoPackageId = "lively",
                        WebsiteUrl = "https://www.rocksdanister.com/lively/",
                    },
                    new()
                    {
                        Id = "external-app-sucrose-wallpaper",
                        Name = "Sucrose Wallpaper Engine",
                        Description = "Open-source alternative to Wallpaper Engine for animated desktop backgrounds",
                        WinGetPackageId = ["Taiizor.SucroseWallpaperEngine"],
                        ChocoPackageId = "sucrose",
                        MsStoreId = "XP8JGPBHTJGLCQ",
                        WebsiteUrl = "https://github.com/Taiizor/Sucrose",
                    },
                    new()
                    {
                        Id = "external-app-rainmeter",
                        Name = "Rainmeter",
                        Description = "Desktop customization tool for Windows",
                        WinGetPackageId = ["Rainmeter.Rainmeter"],
                        ChocoPackageId = "rainmeter",
                        WebsiteUrl = "https://www.rainmeter.net/",
                    },
                    new()
                    {
                        Id = "external-app-explorerpatcher",
                        Name = "ExplorerPatcher",
                        Description = "Utility that enhances the Windows Explorer experience",
                        WinGetPackageId = ["valinet.ExplorerPatcher"],
                        WebsiteUrl = "https://github.com/valinet/ExplorerPatcher",
                        ExternalApp = new() { DownloadUrl = "https://github.com/valinet/ExplorerPatcher/releases/latest/download/ep_setup.exe" },
                    },
                    new()
                    {
                        Id = "external-app-johns-background-switcher",
                        Name = "John's Background Switcher",
                        Description = "Automatically changes your desktop wallpaper at regular intervals",
                        RegistryDisplayName = "John's Background Switcher {version}",
                        AppxPackageName = ["32808ManuelKurtz.BackgroundSwitcher"],
                        WinGetPackageId = ["johnsadventures.JohnsBackgroundSwitcher"],
                        ChocoPackageId = "jbs",
                        MsStoreId = "9MWKCB9MH93K",
                        WebsiteUrl = "https://johnsad.ventures/software/backgroundswitcher/",
                    },
                    new()
                    {
                        Id = "external-app-powertoys",
                        Name = "Microsoft PowerToys",
                        Description = "Set of utilities for power users to tune and streamline their Windows experience",
                        RegistryDisplayName = "PowerToys (Preview) {arch}",
                        WinGetPackageId = ["Microsoft.PowerToys"],
                        ChocoPackageId = "powertoys",
                        MsStoreId = "XP89DCGQ3K6VLD",
                        WebsiteUrl = "https://github.com/microsoft/PowerToys",
                    },
                    new()
                    {
                        Id = "external-app-nexus-dock",
                        Name = "Nexus",
                        Description = "The advanced docking system for Windows",
                        WinGetPackageId = ["WinStep.Nexus"],
                        WebsiteUrl = "https://www.winstep.net/nexus.asp",
                        ExternalApp = new() { DownloadUrl = "https://www.winstep.net/nexus.zip" },
                    },
                    new()
                    {
                        Id = "external-app-autohotkey-v2",
                        Name = "AutoHotkey v2",
                        Description = "Free macro-creation and automation scripting language (v2, current)",
                        // v1 and v2 share SubKeyName "AutoHotkey"; only DisplayName can
                        // distinguish them. v1 writes "AutoHotkey 1.x.y.z", v2 writes
                        // exactly "AutoHotkey". No {version} token here — exact match.
                        RegistryDisplayName = "AutoHotkey",
                        WinGetPackageId = ["AutoHotkey.AutoHotkey"],
                        ChocoPackageId = "autohotkey",
                        MsStoreId = "9PLQFDG8HH9D",
                        WebsiteUrl = "https://www.autohotkey.com/",
                        ExternalApp = new() { DownloadUrl = "https://www.autohotkey.com/download/ahk-v2.exe" },
                    },
                    new()
                    {
                        Id = "external-app-autohotkey-v1",
                        Name = "AutoHotkey v1",
                        Description = "Legacy branch of AutoHotkey (v1.1) for older scripts",
                        RegistryDisplayName = "AutoHotkey 1.{version}",
                        WebsiteUrl = "https://www.autohotkey.com/",
                        ExternalApp = new()
                        {
                            DownloadUrl = "https://www.autohotkey.com/download/ahk-install.exe",
                            RequiresDirectDownload = true,
                        },
                    }
                ]
            };
        }
    }
}
