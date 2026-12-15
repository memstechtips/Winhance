using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class PrivacySecurity
    {
        public static ItemGroup GetPrivacySecurity()
        {
            return new ItemGroup
            {
                Name = "Privacy & Security",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-malwarebytes",
                        Name = "Malwarebytes",
                        Description = "Anti-malware software for Windows",
                        RegistryDisplayName = "Malwarebytes version {version}",
                        WinGetPackageId = ["Malwarebytes.Malwarebytes"],
                        ChocoPackageId = "malwarebytes",
                        WebsiteUrl = "https://www.malwarebytes.com/",
                    },
                    new()
                    {
                        Id = "external-app-malwarebytes-adwcleaner",
                        Name = "Malwarebytes AdwCleaner",
                        Description = "Adware removal tool for Windows",
                        WinGetPackageId = ["Malwarebytes.AdwCleaner"],
                        ChocoPackageId = "adwcleaner",
                        WebsiteUrl = "https://www.malwarebytes.com/adwcleaner",
                    },
                    new()
                    {
                        Id = "external-app-malwarebytes-firewall-control",
                        Name = "Windows Firewall Control",
                        Description = "Friendly UI on top of Windows Firewall by Malwarebytes",
                        WinGetPackageId = ["BiniSoft.WindowsFirewallControl"],
                        ChocoPackageId = "windowsfirewallcontrol",
                        // Upstream winget manifest passes `-run -close -install -update`, which causes the
                        // installer to dump files into a `-update` subfolder of CWD when no prior install exists.
                        WinGetInstallerOverride = "-run -close -install",
                        WebsiteUrl = "https://www.binisoft.org/wfc",
                    },
                    new()
                    {
                        Id = "external-app-onionshare",
                        Name = "OnionShare",
                        Description = "Securely and anonymously share files, host websites, and chat via Tor network",
                        WinGetPackageId = ["OnionShare.OnionShare"],
                        ChocoPackageId = "onionshare",
                        WebsiteUrl = "https://onionshare.org/",
                    },
                    new()
                    {
                        Id = "external-app-protonvpn",
                        Name = "Proton VPN",
                        Description = "VPN client from Proton, with a free plan",
                        WinGetPackageId = ["Proton.ProtonVPN"],
                        ChocoPackageId = "protonvpn",
                        WebsiteUrl = "https://protonvpn.com/",
                    },
                    new()
                    {
                        Id = "external-app-sniffnet",
                        Name = "Sniffnet",
                        Description = "Network monitoring tool to analyze your internet traffic",
                        WebsiteUrl = "https://sniffnet.net/",
                        ExternalApp = new()
                        {
                            DownloadUrlArm64 = "https://github.com/GyulyVGC/sniffnet/releases/latest/download/Sniffnet_Windows_arm64.msi",
                            DownloadUrlX64 = "https://github.com/GyulyVGC/sniffnet/releases/latest/download/Sniffnet_Windows_x64.msi",
                            DownloadUrlX86 = "https://github.com/GyulyVGC/sniffnet/releases/latest/download/Sniffnet_Windows_x86.msi",
                            RequiresDirectDownload = true,
                        },
                    },
                    new()
                    {
                        Id = "external-app-teleguard",
                        Name = "TeleGuard",
                        Description = "Secure messaging app with end-to-end encryption",
                        WebsiteUrl = "https://teleguard.com/en",
                        ExternalApp = new()
                        {
                            DownloadUrl = "https://pub.teleguard.com/teleguard-desktop-latest.exe",
                            RequiresDirectDownload = true,
                        },
                    },
                    new()
                    {
                        Id = "external-app-shutup10",
                        Name = "O&O ShutUp10++",
                        Description = "Free antispy tool for Windows 10 and 11",
                        WinGetPackageId = ["OO-Software.ShutUp10"],
                        ChocoPackageId = "shutup10",
                        WebsiteUrl = "https://www.oo-software.com/en/shutup10",
                    }
                ]
            };
        }
    }
}
