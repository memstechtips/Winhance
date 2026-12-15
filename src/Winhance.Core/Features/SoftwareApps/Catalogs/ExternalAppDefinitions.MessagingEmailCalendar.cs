using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class MessagingEmailCalendar
    {
        public static ItemGroup GetMessagingEmailCalendar()
        {
            return new ItemGroup
            {
                Name = "Messaging, Email & Calendar",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-telegram",
                        Name = "Telegram Desktop",
                        Description = "Instant messaging and voice calling app",
                        AppxPackageName = ["TelegramMessengerLLP.TelegramDesktop"],
                        WinGetPackageId = ["Telegram.TelegramDesktop"],
                        ChocoPackageId = "telegram",
                        MsStoreId = "9NZTWSQNTD0S",
                        WebsiteUrl = "https://telegram.org/",
                    },
                    new()
                    {
                        Id = "external-app-whatsapp",
                        Name = "WhatsApp",
                        Description = "Meta's instant messaging app with end-to-end encryption",
                        AppxPackageName = ["5319275A.WhatsAppDesktop"],
                        // Chocolatey's whatsapp package (2.2326.8) is deprecated with dead Electron download URLs; Meta distributes Windows WhatsApp via Microsoft Store only.
                        MsStoreId = "9NKSQGP7F2NH",
                        WebsiteUrl = "https://www.whatsapp.com/",
                    },
                    new()
                    {
                        Id = "external-app-zoom",
                        Name = "Zoom Workplace",
                        Description = "Video conferencing and messaging platform",
                        RegistryDisplayName = "Zoom Workplace ({arch})",
                        WinGetPackageId = ["Zoom.Zoom"],
                        ChocoPackageId = "zoom",
                        MsStoreId = "XP99J3KP4XZ4VV",
                        WebsiteUrl = "https://zoom.us/",
                    },
                    new()
                    {
                        Id = "external-app-discord",
                        Name = "Discord",
                        Description = "Voice, video and text communication service",
                        WinGetPackageId = ["Discord.Discord"],
                        ChocoPackageId = "discord",
                        MsStoreId = "XPDC2RH70K22MN",
                        WebsiteUrl = "https://discord.com/",
                    },
                    new()
                    {
                        Id = "external-app-pidgin",
                        Name = "Pidgin",
                        Description = "Multi-protocol instant messaging client",
                        WinGetPackageId = ["Pidgin.Pidgin"],
                        ChocoPackageId = "pidgin",
                        WebsiteUrl = "https://pidgin.im/",
                    },
                    new()
                    {
                        Id = "external-app-thunderbird",
                        Name = "Mozilla Thunderbird",
                        Description = "Mozilla's open-source email and calendar client",
                        RegistrySubKeyName = "Mozilla Thunderbird {version} ({arch} {locale})",
                        RegistryDisplayName = "Mozilla Thunderbird ({arch} {locale})",
                        AppxPackageName = ["MozillaThunderbird.MozillaThunderbirdRelease"],
                        WinGetPackageId = ["Mozilla.Thunderbird"],
                        ChocoPackageId = "thunderbird",
                        MsStoreId = "9MX7TGVGQFCL",
                        WebsiteUrl = "https://www.thunderbird.net/",
                    },
                    new()
                    {
                        Id = "external-app-emclient",
                        Name = "eM Client",
                        Description = "Email client with calendar, tasks, and chat",
                        AppxPackageName = ["eMClient.20054CA46072C"],
                        WinGetPackageId = ["eMClient.eMClient"],
                        ChocoPackageId = "em-client",
                        MsStoreId = "9NM8S4PVF0N2",
                        WebsiteUrl = "https://www.emclient.com/",
                    },
                    new()
                    {
                        Id = "external-app-proton-mail",
                        Name = "Proton Mail",
                        Description = "Secure email service with end-to-end encryption",
                        WinGetPackageId = ["Proton.ProtonMail"],
                        ChocoPackageId = "protonmail",
                        WebsiteUrl = "https://proton.me/mail",
                    },
                    new()
                    {
                        Id = "external-app-trillian",
                        Name = "Trillian",
                        Description = "Instant messaging application",
                        RegistryDisplayName = "Trillian Machine-Wide Installer",
                        WinGetPackageId = ["CeruleanStudios.Trillian"],
                        ChocoPackageId = "trillian",
                        WebsiteUrl = "https://www.trillian.im/",
                    },
                    new()
                    {
                        Id = "external-app-element",
                        Name = "Element",
                        Description = "Secure and decentralized messaging app built on Matrix protocol",
                        WinGetPackageId = ["Element.Element"],
                        ChocoPackageId = "element-desktop",
                        WebsiteUrl = "https://element.io/",
                    }
                ]
            };
        }
    }
}
