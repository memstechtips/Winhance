using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class DevelopmentApps
    {
        public static ItemGroup GetDevelopmentApps()
        {
            return new ItemGroup
            {
                Name = "Development Apps",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-python313",
                        Name = "Python 3.13",
                        Description = "Python programming language",
                        RegistryDisplayName = "Python {version} ({arch})",
                        AppxPackageName = ["PythonSoftwareFoundation.Python.3.13"],
                        WinGetPackageId = ["Python.Python.3.13"],
                        ChocoPackageId = "python3",
                        MsStoreId = "9PNRBTZXMB4Z",
                        WebsiteUrl = "https://www.python.org/",
                    },
                    new()
                    {
                        Id = "external-app-powershell",
                        Name = "PowerShell",
                        Description = "Cross-platform task automation and configuration management shell",
                        AppxPackageName = ["Microsoft.PowerShell"],
                        WinGetPackageId = ["Microsoft.PowerShell"],
                        ChocoPackageId = "powershell-core",
                        MsStoreId = "9MZ1SNWT0N5D",
                        WebsiteUrl = "https://github.com/PowerShell/PowerShell",
                    },
                    new()
                    {
                        Id = "external-app-notepadplusplus",
                        Name = "Notepad++",
                        Description = "Free source code editor and Notepad replacement",
                        WinGetPackageId = ["Notepad++.Notepad++"],
                        ChocoPackageId = "notepadplusplus",
                        WebsiteUrl = "https://notepad-plus-plus.org/",
                    },
                    new()
                    {
                        Id = "external-app-winscp",
                        Name = "WinSCP",
                        Description = "Free SFTP, SCP, Amazon S3, WebDAV, and FTP client",
                        RegistryDisplayName = "WinSCP {version}",
                        AppxPackageName = ["MartinPikryl.WinSCP"],
                        WinGetPackageId = ["WinSCP.WinSCP"],
                        ChocoPackageId = "winscp",
                        MsStoreId = "9P0PQ8B65N8X",
                        WebsiteUrl = "https://winscp.net/",
                    },
                    new()
                    {
                        Id = "external-app-putty",
                        Name = "PuTTY",
                        Description = "Free SSH and telnet client",
                        RegistryDisplayName = "PuTTY release {version} ({arch})",
                        WinGetPackageId = ["PuTTY.PuTTY"],
                        ChocoPackageId = "putty",
                        MsStoreId = "XPFNZKSKLBP7RJ",
                        WebsiteUrl = "https://www.putty.org/",
                    },
                    new()
                    {
                        Id = "external-app-winmerge",
                        Name = "WinMerge",
                        Description = "Open source differencing and merging tool",
                        RegistryDisplayName = "WinMerge {version}",
                        WinGetPackageId = ["WinMerge.WinMerge"],
                        ChocoPackageId = "winmerge",
                        WebsiteUrl = "https://winmerge.org/",
                    },
                    new()
                    {
                        Id = "external-app-eclipse",
                        Name = "Eclipse IDE for Java",
                        RegistryDisplayName = "Eclipse IDE for Java Developers",
                        Description = "Java IDE and development platform",
                        WinGetPackageId = ["EclipseFoundation.Eclipse.Java"],
                        ChocoPackageId = "eclipse-java-oxygen",
                        WebsiteUrl = "https://eclipseide.org/",
                    },
                    new()
                    {
                        Id = "external-app-vscode",
                        Name = "Microsoft Visual Studio Code",
                        Description = "Microsoft's code editor with extensions, debugging, and Git integration",
                        RegistryDisplayName = "Microsoft Visual Studio Code|Microsoft Visual Studio Code (User)",
                        WinGetPackageId = ["Microsoft.VisualStudioCode"],
                        ChocoPackageId = "vscode",
                        MsStoreId = "XP9KHM4BK9FZ7Q",
                        WebsiteUrl = "https://code.visualstudio.com/",
                    },
                    new()
                    {
                        Id = "external-app-git",
                        Name = "Git",
                        Description = "Distributed version control system",
                        WinGetPackageId = ["Git.Git"],
                        ChocoPackageId = "git",
                        WebsiteUrl = "https://git-scm.com/",
                    },
                    new()
                    {
                        Id = "external-app-github-desktop",
                        Name = "GitHub Desktop",
                        Description = "GUI for Git and GitHub workflows without the command line",
                        WinGetPackageId = ["GitHub.GitHubDesktop"],
                        ChocoPackageId = "github-desktop",
                        WebsiteUrl = "https://desktop.github.com/",
                    },
                    new()
                    {
                        Id = "external-app-meld",
                        Name = "Meld",
                        Description = "Visual diff and merge tool",
                        WinGetPackageId = ["Meld.Meld"],
                        ChocoPackageId = "meld",
                        WebsiteUrl = "https://meldmerge.org/",
                    }
                ]
            };
        }
    }
}
