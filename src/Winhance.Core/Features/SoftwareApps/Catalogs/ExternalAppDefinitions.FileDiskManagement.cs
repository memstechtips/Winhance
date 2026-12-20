using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class FileDiskManagement
    {
        public static ItemGroup GetFileDiskManagement()
        {
            return new ItemGroup
            {
                Name = "File & Disk Management",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-windirstat",
                        Name = "WinDirStat",
                        Description = "Disk usage statistics viewer and cleanup tool",
                        WinGetPackageId = ["WinDirStat.WinDirStat"],
                        ChocoPackageId = "windirstat",
                        WebsiteUrl = "https://windirstat.net/",
                    },
                    new()
                    {
                        Id = "external-app-wiztree",
                        Name = "WizTree",
                        Description = "Disk space analyzer with extremely fast scanning",
                        RegistryDisplayName = "WizTree {version}",
                        WinGetPackageId = ["AntibodySoftware.WizTree"],
                        ChocoPackageId = "wiztree",
                        WebsiteUrl = "https://www.diskanalyzer.com/",
                    },
                    new()
                    {
                        Id = "external-app-treesize-free",
                        Name = "TreeSize Free",
                        Description = "Folder size analyzer for finding what's filling up your drive",
                        RegistryDisplayName = "TreeSize Free {version}",
                        WinGetPackageId = ["JAMSoftware.TreeSize.Free"],
                        ChocoPackageId = "treesizefree",
                        MsStoreId = "XPDDXV3SD1SB5K",
                        WebsiteUrl = "https://www.jam-software.com/treesize_free",
                    },
                    new()
                    {
                        Id = "external-app-everything",
                        Name = "Everything",
                        Description = "Locate files and folders by name instantly",
                        RegistryDisplayName = "Everything {version} ({arch})",
                        WinGetPackageId = ["voidtools.Everything"],
                        ChocoPackageId = "everything",
                        WebsiteUrl = "https://www.voidtools.com/",
                    },
                    new()
                    {
                        Id = "external-app-teracopy",
                        Name = "TeraCopy",
                        Description = "Copy files faster and more securely",
                        WinGetPackageId = ["CodeSector.TeraCopy"],
                        ChocoPackageId = "teracopy",
                        MsStoreId = "XPDCCPPSK2XPQW",
                        WebsiteUrl = "https://www.codesector.com/teracopy",
                    },
                    new()
                    {
                        Id = "external-app-file-converter",
                        Name = "File Converter",
                        Description = "Batch file converter for Windows",
                        WinGetPackageId = ["AdrienAllard.FileConverter"],
                        ChocoPackageId = "file-converter",
                        WebsiteUrl = "https://file-converter.io/",
                    },
                    new()
                    {
                        Id = "external-app-crystal-disk-info",
                        Name = "Crystal Disk Info",
                        Description = "Hard drive health monitoring utility",
                        WinGetPackageId = ["CrystalDewWorld.CrystalDiskInfo"],
                        ChocoPackageId = "crystaldiskinfo",
                        MsStoreId = "XP8K4RGX25G3GM",
                        WebsiteUrl = "https://crystalmark.info/en/software/crystaldiskinfo/",
                    },
                    new()
                    {
                        Id = "external-app-bulk-rename-utility",
                        Name = "Bulk Rename Utility",
                        Description = "Powerful batch file renamer with regex and metadata support",
                        RegistryDisplayName = "Bulk Rename Utility {version} ({arch})",
                        WinGetPackageId = ["TGRMNSoftware.BulkRenameUtility"],
                        ChocoPackageId = "bulkrenameutility",
                        WebsiteUrl = "https://www.bulkrenameutility.co.uk/",
                    },
                    new()
                    {
                        Id = "external-app-iobit-unlocker",
                        Name = "IObit Unlocker",
                        Description = "Tool to unlock files that are in use by other processes",
                        WinGetPackageId = ["IObit.IObitUnlocker"],
                        ChocoPackageId = "iobit-unlocker",
                        WebsiteUrl = "https://www.iobit.com/en/iobit-unlocker.php",
                    },
                    // HiBit Uninstaller (HiBitSoftware.HiBitUninstaller) is not listed: unavailable for download due to conflict in the region.
                    new()
                    {
                        Id = "external-app-sandisk-dashboard",
                        Name = "SanDisk Dashboard",
                        Description = "Drive management tool for SanDisk SSDs and flash drives",
                        RegistrySubKeyName = "SanDisk Dashboard",
                        WinGetPackageId = ["SanDisk.Dashboard"],
                        ChocoPackageId = "sandisk-dashboard",
                        WebsiteUrl = "https://support-en.sandisk.com/app/products/downloads/softwaredownloads",
                        ExternalApp = new() { DownloadUrl = "https://sddashboarddownloads.sandisk.com/wdDashboard/DashboardSetup.exe" },
                    },
                    new()
                    {
                        Id = "external-app-samsung-magician",
                        Name = "Samsung Magician",
                        Description = "Health, firmware updates and benchmarks for Samsung SSDs",
                        ChocoPackageId = "samsung-magician",
                        MsStoreId = "XPDDT99J9GKB5C",
                        WebsiteUrl = "https://semiconductor.samsung.com/consumer-storage/support/tools/",
                    },
                    new()
                    {
                        Id = "external-app-rufus",
                        Name = "Rufus",
                        Description = "Utility to create bootable USB flash drives",
                        RegistryDisplayName = "Rufus",
                        WinGetPackageId = ["Rufus.Rufus"],
                        ChocoPackageId = "rufus",
                        MsStoreId = "9PC3H3V7Q9CH",
                        WebsiteUrl = "https://rufus.ie/en/",
                    },
                    new()
                    {
                        Id = "external-app-advanced-renamer",
                        Name = "Advanced Renamer",
                        Description = "Batch file renaming utility with advanced options",
                        RegistryDisplayName = "Advanced Renamer",
                        WinGetPackageId = ["HulubuluSoftware.AdvancedRenamer"],
                        ChocoPackageId = "advanced-renamer",
                        MsStoreId = "XP9MD3S1KFCPH1",
                        WebsiteUrl = "https://www.advancedrenamer.com/",
                    },
                    new()
                    {
                        Id = "external-app-ventoy",
                        Name = "Ventoy",
                        Description = "Open source tool to create bootable USB drive for ISO files",
                        WinGetPackageId = ["Ventoy.Ventoy"],
                        ChocoPackageId = "ventoy",
                        WebsiteUrl = "https://www.ventoy.net/",
                    }
                ]
            };
        }
    }
}
