using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class OpticalDiscTools
    {
        public static ItemGroup GetOpticalDiscTools()
        {
            return new ItemGroup
            {
                Name = "Optical Disc Tools",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-imgburn",
                        Name = "ImgBurn",
                        Description = "Lightweight CD / DVD / HD DVD / Blu-ray burning application",
                        WinGetPackageId = ["LIGHTNINGUK.ImgBurn"],
                        ChocoPackageId = "imgburn",
                        WebsiteUrl = "https://www.imgburn.com/",
                    },
                    new()
                    {
                        Id = "external-app-anyburn",
                        Name = "AnyBurn",
                        Description = "Lightweight CD/DVD/Blu-ray burning software",
                        WinGetPackageId = ["PowerSoftware.AnyBurn"],
                        WebsiteUrl = "http://www.anyburn.com/",
                        ExternalApp = new() { DownloadUrl = "https://www.anyburn.com/anyburn_setup.exe" },
                    },
                    new()
                    {
                        Id = "external-app-cdburnerxp",
                        Name = "CDBurnerXP",
                        Description = "Free CD/DVD/Blu-ray burning software",
                        RegistryDisplayName = "CDBurnerXP",
                        ChocoPackageId = "cdburnerxp",
                        WebsiteUrl = "https://cdburnerxp.se/",
                    },
                    new()
                    {
                        Id = "external-app-makemkv",
                        Name = "MakeMKV",
                        Description = "DVD and Blu-ray to MKV converter and streaming tool",
                        RegistryDisplayName = "MakeMKV {version}",
                        WinGetPackageId = ["GuinpinSoft.MakeMKV"],
                        ChocoPackageId = "makemkv",
                        WebsiteUrl = "https://www.makemkv.com/",
                    }
                ]
            };
        }
    }
}
