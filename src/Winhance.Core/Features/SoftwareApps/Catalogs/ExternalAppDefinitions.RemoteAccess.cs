using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class RemoteAccess
    {
        public static ItemGroup GetRemoteAccess()
        {
            return new ItemGroup
            {
                Name = "Remote Access",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-rustdesk",
                        Name = "RustDesk",
                        Description = "Fast Open-Source Remote Access and Support Software",
                        ChocoPackageId = "rustdesk",
                        WebsiteUrl = "https://rustdesk.com/",
                    },
                    new()
                    {
                        Id = "external-app-anydesk",
                        Name = "AnyDesk",
                        Description = "Remote desktop software for remote access and support",
                        WinGetPackageId = ["AnyDesk.AnyDesk"],
                        ChocoPackageId = "anydesk",
                        WebsiteUrl = "https://anydesk.com/",
                    },
                    new()
                    {
                        Id = "external-app-teamviewer",
                        Name = "TeamViewer",
                        Description = "Remote control, desktop sharing, online meetings, web conferencing and file transfer",
                        WinGetPackageId = ["TeamViewer.TeamViewer"],
                        ChocoPackageId = "teamviewer",
                        MsStoreId = "XPDM17HK323C4X",
                        WebsiteUrl = "https://www.teamviewer.com/",
                    },
                    new()
                    {
                        Id = "external-app-ultraviewer",
                        Name = "UltraViewer",
                        Description = "Remote support tool for assisting clients or family members",
                        RegistryDisplayName = "UltraViewer version {version}",
                        WinGetPackageId = ["DucFabulous.UltraViewer"],
                        ChocoPackageId = "ultraviewer",
                        WebsiteUrl = "https://www.ultraviewer.net/",
                    },
                    new()
                    {
                        Id = "external-app-vnc-server",
                        Name = "RealVNC Server",
                        Description = "VNC server for hosting remote access connections",
                        RegistryDisplayName = "RealVNC Server {version}",
                        WinGetPackageId = ["RealVNC.VNCServer"],
                        ChocoPackageId = "vnc-connect",
                        MsStoreId = "XP98VL6ML4GPS9",
                        WebsiteUrl = "https://www.realvnc.com/",
                    },
                    new()
                    {
                        Id = "external-app-vnc-viewer",
                        Name = "RealVNC Viewer",
                        Description = "VNC client for connecting to remote VNC servers",
                        RegistryDisplayName = "RealVNC Viewer {version}",
                        WinGetPackageId = ["RealVNC.VNCViewer"],
                        ChocoPackageId = "vnc-viewer",
                        MsStoreId = "XP99DVCPGKTXNJ",
                        WebsiteUrl = "https://www.realvnc.com/",
                    },
                    new()
                    {
                        Id = "external-app-chrome-remote-desktop",
                        Name = "Chrome Remote Desktop",
                        Description = "Remote access to your computer through Chrome browser",
                        RegistryDisplayName = "Chrome Remote Desktop Host",
                        WinGetPackageId = ["Google.ChromeRemoteDesktopHost"],
                        ChocoPackageId = "chrome-remote-desktop-host",
                        WebsiteUrl = "https://remotedesktop.google.com/",
                    },
                    new()
                    {
                        Id = "external-app-parsec",
                        Name = "Parsec",
                        Description = "Low-latency remote desktop built for gaming and creative workflows",
                        WinGetPackageId = ["Parsec.Parsec"],
                        ChocoPackageId = "parsec",
                        WebsiteUrl = "https://parsec.app/",
                    },
                    new()
                    {
                        Id = "external-app-parsec-display",
                        Name = "Parsec Virtual Display Driver",
                        Description = "Virtual display driver for Parsec Remote Desktop",
                        RegistrySubKeyName = "ParsecVDD",
                        RegistryDisplayName = "Parsec Virtual Display Driver",
                        WinGetPackageId = ["Parsec.ParsecVDD"],
                        WebsiteUrl = "https://parsec.app/",
                    },
                    new()
                    {
                        Id = "external-app-parsec-usb",
                        Name = "Parsec Virtual USB Driver",
                        Description = "Virtual USB driver for Parsec Remote Desktop",
                        RegistrySubKeyName = "ParsecVUD",
                        RegistryDisplayName = "Parsec Virtual USB Adapter Driver",
                        WinGetPackageId = ["Parsec.ParsecVUD"],
                        WebsiteUrl = "https://parsec.app/",
                    },
                    new()
                    {
                        Id = "external-app-input-leap",
                        Name = "InputLeap",
                        Description = "Open-source KVM software for sharing mouse and keyboard between computers",
                        RegistryDisplayName = "InputLeap {version}-release",
                        WinGetPackageId = ["input-leap.input-leap"],
                        ChocoPackageId = "input-leap",
                        WebsiteUrl = "https://github.com/input-leap/input-leap",
                    },
                    new()
                    {
                        Id = "external-app-deskflow",
                        Name = "Deskflow",
                        Description = "Share a single keyboard and mouse between multiple computers",
                        WinGetPackageId = ["Deskflow.Deskflow"],
                        ChocoPackageId = "deskflow",
                        WebsiteUrl = "https://github.com/deskflow/deskflow",
                    }
                ]
            };
        }
    }
}
