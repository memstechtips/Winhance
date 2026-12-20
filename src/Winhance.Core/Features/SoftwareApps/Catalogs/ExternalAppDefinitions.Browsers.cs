using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class Browsers
    {
        public static ItemGroup GetBrowsers()
        {
            return new ItemGroup
            {
                Name = "Browsers",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-thorium",
                        Name = "Thorium",
                        Description = "Chromium-based browser with enhanced privacy features",
                        WinGetPackageId = ["Alex313031.Thorium"],
                        WebsiteUrl = "https://thorium.rocks/",
                        ExternalApp = new() { DownloadUrl = "https://github.com/Alex313031/Thorium-Win/releases/latest/download/thorium_SSE3_mini_installer.exe" },
                    },
                    new()
                    {
                        Id = "external-app-mercury",
                        Name = "Mercury",
                        Description = "Compiler optimized, private Firefox fork",
                        RegistrySubKeyName = "Mercury {version} ({arch} {locale})",
                        RegistryDisplayName = "Mercury ({arch} {locale})",
                        WinGetPackageId = ["Alex313031.Mercury"],
                        ChocoPackageId = "mercury",
                        WebsiteUrl = "https://thorium.rocks/mercury",
                    },
                    new()
                    {
                        Id = "external-app-firefox",
                        Name = "Mozilla Firefox",
                        Description = "Popular web browser known for privacy and customization",
                        RegistrySubKeyName = "Mozilla Firefox {version} ({arch} {locale})",
                        AppxPackageName = ["Mozilla.Firefox"],
                        WinGetPackageId = ["Mozilla.Firefox"],
                        ChocoPackageId = "firefox",
                        MsStoreId = "9NZVDKPMR9RD",
                        WebsiteUrl = "https://www.mozilla.org/firefox/",
                    },
                    new()
                    {
                        Id = "external-app-chrome",
                        Name = "Google Chrome",
                        Description = "Google's web browser with sync and extension support",
                        WinGetPackageId = ["Google.Chrome", "Google.Chrome.EXE"],
                        ChocoPackageId = "googlechrome",
                        WebsiteUrl = "https://www.google.com/chrome/",
                    },
                    new()
                    {
                        Id = "external-app-ungoogled-chromium",
                        Name = "ungoogled-chromium",
                        Description = "Chromium-based browser with privacy enhancements",
                        RegistryDisplayName = "Chromium",
                        WinGetPackageId = ["Eloston.Ungoogled-Chromium"],
                        ChocoPackageId = "ungoogled-chromium",
                        WebsiteUrl = "https://github.com/ungoogled-software/ungoogled-chromium-windows",
                    },
                    new()
                    {
                        Id = "external-app-brave",
                        Name = "Brave",
                        Description = "Privacy-focused browser with built-in ad blocking",
                        WinGetPackageId = ["Brave.Brave"],
                        ChocoPackageId = "brave",
                        MsStoreId = "XP8C9QZMS2PC1T",
                        WebsiteUrl = "https://brave.com/",
                    },
                    new()
                    {
                        Id = "external-app-opera",
                        Name = "Opera",
                        Description = "Feature-rich web browser with built-in VPN and ad blocker",
                        RegistrySubKeyName = "Opera {version}",
                        RegistryDisplayName = "Opera Stable {version}",
                        WinGetPackageId = ["Opera.Opera"],
                        ChocoPackageId = "opera",
                        MsStoreId = "XP8CF6S8G2D5T6",
                        WebsiteUrl = "https://www.opera.com/",
                    },
                    new()
                    {
                        Id = "external-app-opera-gx",
                        Name = "Opera GX",
                        Description = "Gaming-oriented version of Opera with unique features",
                        RegistrySubKeyName = "Opera GX {version}",
                        RegistryDisplayName = "Opera GX Stable {version}",
                        WinGetPackageId = ["Opera.OperaGX"],
                        ChocoPackageId = "opera-gx",
                        MsStoreId = "XPDBZ4MPRKNN30",
                        WebsiteUrl = "https://www.opera.com/gx",
                    },
                    new()
                    {
                        Id = "external-app-arc",
                        Name = "Arc Browser",
                        Description = "Browser with sidebar tabs and Spaces, focused on design",
                        AppxPackageName = ["TheBrowserCompany.Arc"],
                        WinGetPackageId = ["TheBrowserCompany.Arc"],
                        MsStoreId = "XPFMDW72VHTTX9",
                        WebsiteUrl = "https://arc.net/",
                        ExternalApp = new() { DownloadUrl = "https://releases.arc.net/windows/ArcInstaller.exe" },
                    },
                    new()
                    {
                        Id = "external-app-tor",
                        Name = "Tor Browser",
                        Description = "Privacy-focused browser that routes traffic through the Tor network",
                        WinGetPackageId = ["TorProject.TorBrowser"],
                        ChocoPackageId = "tor-browser",
                        DetectionPaths = [@"%USERPROFILE%\Desktop\Tor Browser"],
                        WebsiteUrl = "https://www.torproject.org/",
                    },
                    new()
                    {
                        Id = "external-app-vivaldi",
                        Name = "Vivaldi",
                        Description = "Highly customizable browser with a focus on user control",
                        WinGetPackageId = ["Vivaldi.Vivaldi"],
                        ChocoPackageId = "vivaldi",
                        MsStoreId = "XP99GVQDX7JPR4",
                        WebsiteUrl = "https://vivaldi.com/",
                    },
                    new()
                    {
                        Id = "external-app-waterfox",
                        Name = "Waterfox",
                        Description = "Firefox-based browser with a focus on privacy and customization",
                        RegistrySubKeyName = "Waterfox {version} ({arch} {locale})",
                        RegistryDisplayName = "Waterfox ({arch} {locale})",
                        WinGetPackageId = ["Waterfox.Waterfox"],
                        ChocoPackageId = "waterfox",
                        WebsiteUrl = "https://www.waterfox.net/",
                    },
                    new()
                    {
                        Id = "external-app-zen",
                        Name = "Zen Browser",
                        Description = "Firefox-based browser with workspaces, split tabs, and a clean UI",
                        WinGetPackageId = ["Zen-Team.Zen-Browser"],
                        WebsiteUrl = "https://zen-browser.app/",
                        ExternalApp = new() { DownloadUrl = "https://github.com/zen-browser/desktop/releases/latest/download/zen.installer.exe" },
                    },
                    new()
                    {
                        Id = "external-app-mullvad",
                        Name = "Mullvad Browser",
                        Description = "Privacy-focused browser designed to minimize tracking and fingerprints",
                        WinGetPackageId = ["MullvadVPN.MullvadBrowser"],
                        WebsiteUrl = "https://mullvad.net/en/browser",
                        ExternalApp = new() { DownloadUrl = "https://mullvad.net/en/download/browser/win64/latest" },
                    },
                    new()
                    {
                        Id = "external-app-pale-moon",
                        Name = "Pale Moon Browser",
                        Description = "Open Source, Goanna-based web browser focusing on efficiency and customization",
                        RegistrySubKeyName = "Pale Moon {version} ({arch} {locale})",
                        RegistryDisplayName = "Pale Moon {version} ({arch} {locale})",
                        WinGetPackageId = ["MoonchildProductions.PaleMoon"],
                        ChocoPackageId = "palemoon",
                        MsStoreId = "XPDKN9FQ75F2MZ",
                        WebsiteUrl = "https://www.palemoon.org/",
                    },
                    new()
                    {
                        Id = "external-app-maxthon",
                        Name = "Maxthon",
                        Description = "Privacy focused browser with built-in ad blocking and VPN",
                        WinGetPackageId = ["Maxthon.Maxthon"],
                        ChocoPackageId = "maxthon",
                        WebsiteUrl = "https://www.maxthon.com/",
                    },
                    new()
                    {
                        Id = "external-app-floorp",
                        Name = "Ablaze Floorp",
                        Description = "Privacy focused browser with strong tracking protection",
                        WinGetPackageId = ["Ablaze.Floorp"],
                        ChocoPackageId = "floorp",
                        WebsiteUrl = "https://floorp.app/",
                    },
                    new()
                    {
                        Id = "external-app-duckduckgo",
                        Name = "DuckDuckGo",
                        Description = "Privacy-focused web browser with built-in tracker blocking",
                        AppxPackageName = ["DuckDuckGo.DesktopBrowser", "63909DuckDuckGoInc.DuckDuckGoPrivateBrowser"],
                        WinGetPackageId = ["DuckDuckGo.DesktopBrowser"],
                        MsStoreId = "9N74NHXCH1N6",
                        WebsiteUrl = "https://duckduckgo.com/",
                        ExternalApp = new() { DownloadUrl = "https://staticcdn.duckduckgo.com/windows-desktop-browser/installer/DuckDuckGo.Installer.exe" },
                    },
                    new()
                    {
                        Id = "external-app-librewolf",
                        Name = "LibreWolf",
                        Description = "A custom version of Firefox, focused on privacy, security and freedom",
                        AppxPackageName = ["31856maltejur.LibreWolf"],
                        WinGetPackageId = ["LibreWolf.LibreWolf"],
                        ChocoPackageId = "librewolf",
                        MsStoreId = "9NVN9SZ8KFD7",
                        WebsiteUrl = "https://librewolf.net/",
                    },
                    new()
                    {
                        Id = "external-app-helium",
                        Name = "Helium",
                        Description = "Open source Chromium-based browser built on ungoogled-chromium with uBlock Origin",
                        WinGetPackageId = ["ImputNet.Helium"],
                        ChocoPackageId = "helium",
                        WebsiteUrl = "https://helium.computer/",
                    }
                ]
            };
        }
    }
}
