using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class OnlineStorageBackup
    {
        public static ItemGroup GetOnlineStorageBackup()
        {
            return new ItemGroup
            {
                Name = "Online Storage & Backup",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-google-drive",
                        Name = "Google Drive",
                        Description = "Cloud storage and file synchronization service",
                        WinGetPackageId = ["Google.GoogleDrive"],
                        ChocoPackageId = "googledrive",
                        WebsiteUrl = "https://www.google.com/drive/",
                    },
                    new()
                    {
                        Id = "external-app-dropbox",
                        Name = "Dropbox",
                        Description = "File hosting service that offers cloud storage, file synchronization, personal cloud",
                        AppxPackageName = ["DropboxInc.Dropbox"],
                        WinGetPackageId = ["Dropbox.Dropbox"],
                        ChocoPackageId = "dropbox",
                        MsStoreId = "9NK4T08DHQ80",
                        WebsiteUrl = "https://www.dropbox.com/",
                    },
                    new()
                    {
                        Id = "external-app-sugarsync",
                        Name = "SugarSync",
                        Description = "Automatically access and share your photos, videos, and files in any folder",
                        WinGetPackageId = ["IPVanish.SugarSync"],
                        ChocoPackageId = "sugarsync",
                        WebsiteUrl = "https://www.sugarsync.com/",
                    },
                    new()
                    {
                        Id = "external-app-nextcloud",
                        Name = "Nextcloud",
                        Description = "Self-hosted cloud platform for files, calendar, contacts, and chat",
                        WinGetPackageId = ["Nextcloud.NextcloudDesktop"],
                        ChocoPackageId = "nextcloud-client",
                        WebsiteUrl = "https://nextcloud.com/",
                    },
                    new()
                    {
                        Id = "external-app-proton-drive",
                        Name = "Proton Drive",
                        Description = "Secure cloud storage with end-to-end encryption",
                        WinGetPackageId = ["Proton.ProtonDrive"],
                        ChocoPackageId = "protondrive",
                        WebsiteUrl = "https://proton.me/drive",
                    },
                    new()
                    {
                        Id = "external-app-hekasoft-backup",
                        Name = "Hekasoft Backup & Restore",
                        Description = "Backs up and restores browser bookmarks, settings, and profiles",
                        RegistryDisplayName = "Hekasoft Backup & Restore {version}",
                        WinGetPackageId = ["Hekasoft.Backup-Restore"],
                        MsStoreId = "9NLJQ1B18MZT",
                        WebsiteUrl = "https://hekasoft.com/hekasoft-backup-restore/",
                        ExternalApp = new()
                        {
                            DownloadUrl = "https://hekasoft.com/?download=112",
                            FallbackDownloadUrl = "https://hekasoft.com/?download=612",
                        },
                    },
                ]
            };
        }
    }
}
