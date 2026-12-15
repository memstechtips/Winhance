using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class Compression
    {
        public static ItemGroup GetCompression()
        {
            return new ItemGroup
            {
                Name = "Compression",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-7zip",
                        Name = "7-Zip",
                        Description = "Open-source file archiver with a high compression ratio",
                        WinGetPackageId = ["7zip.7zip"],
                        ChocoPackageId = "7zip",
                        WebsiteUrl = "https://www.7-zip.org/",
                    },
                    new()
                    {
                        Id = "external-app-winrar",
                        Name = "WinRAR archiver",
                        Description = "File archiver with a high compression ratio",
                        WinGetPackageId = ["RARLab.WinRAR"],
                        ChocoPackageId = "winrar",
                        WebsiteUrl = "https://www.win-rar.com/",
                    },
                    new()
                    {
                        Id = "external-app-peazip",
                        Name = "PeaZip",
                        Description = "Free file archiver utility. Open and extract RAR, TAR, ZIP files and more",
                        RegistryDisplayName = "PeaZip {version} ({arch})",
                        WinGetPackageId = ["Giorgiotani.Peazip"],
                        ChocoPackageId = "peazip",
                        WebsiteUrl = "https://peazip.github.io/",
                    },
                    new()
                    {
                        Id = "external-app-nanazip",
                        Name = "NanaZip",
                        Description = "Open source fork of 7-zip intended for the modern Windows experience",
                        AppxPackageName = ["40174MouriNaruto.NanaZip"],
                        WinGetPackageId = ["M2Team.NanaZip"],
                        ChocoPackageId = "nanazip",
                        MsStoreId = "9N8G7TSCL18R",
                        WebsiteUrl = "https://github.com/M2Team/NanaZip",
                    }
                ]
            };
        }
    }
}
