using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static partial class ExternalAppDefinitions
{
    public static class Multimedia
    {
        public static ItemGroup GetMultimedia()
        {
            return new ItemGroup
            {
                Name = "Multimedia (Audio & Video)",
                InheritGroupName = true,
                FeatureId = FeatureIds.ExternalApps,
                Items =
                [
                    new()
                    {
                        Id = "external-app-vlc",
                        Name = "VLC media player",
                        Description = "Open-source multimedia player and framework",
                        AppxPackageName = ["VideoLAN.VLC"],
                        WinGetPackageId = ["VideoLAN.VLC"],
                        ChocoPackageId = "vlc",
                        MsStoreId = "9NBLGGH4VVNH",
                        WebsiteUrl = "https://www.videolan.org/vlc/",
                    },
                    new()
                    {
                        Id = "external-app-itunes",
                        Name = "iTunes",
                        Description = "Apple's music and media library; legacy iPhone and iPad sync tool",
                        AppxPackageName = ["AppleInc.iTunes"],
                        WinGetPackageId = ["Apple.iTunes"],
                        ChocoPackageId = "itunes",
                        MsStoreId = "9PB2MZ1ZMB1S",
                        WebsiteUrl = "https://www.apple.com/itunes/",
                    },
                    new()
                    {
                        Id = "external-app-aimp",
                        Name = "AIMP",
                        Description = "Audio player with support for various formats",
                        AppxPackageName = ["25018ArtemIzmaylov.AIMP"],
                        WinGetPackageId = ["AIMP.AIMP"],
                        ChocoPackageId = "aimp",
                        MsStoreId = "9PCLLLH15SMT",
                        WebsiteUrl = "https://www.aimp.ru/",
                    },
                    new()
                    {
                        Id = "external-app-foobar2000",
                        Name = "foobar2000",
                        Description = "Advanced audio player for Windows",
                        RegistryDisplayName = "foobar2000 {version} ({arch})",
                        AppxPackageName = ["Resolute.foobar2000"],
                        WinGetPackageId = ["PeterPawlowski.foobar2000"],
                        ChocoPackageId = "foobar2000",
                        MsStoreId = "9PDJ8X9SPF2K",
                        WebsiteUrl = "https://www.foobar2000.org/",
                    },
                    new()
                    {
                        Id = "external-app-musicbee",
                        Name = "MusicBee",
                        Description = "Music manager and player",
                        AppxPackageName = ["50072StevenMayall.MusicBee"],
                        MsStoreId = "9P4CLT2RJ1RS",
                        ChocoPackageId = "musicbee",
                        WebsiteUrl = "https://www.getmusicbee.com/",
                    },
                    new()
                    {
                        Id = "external-app-audacity",
                        Name = "Audacity",
                        Description = "Audio editor and recorder",
                        RegistryDisplayName = "Audacity {version}",
                        WinGetPackageId = ["Audacity.Audacity"],
                        ChocoPackageId = "audacity",
                        MsStoreId = "XP8K0J757HHRDW",
                        WebsiteUrl = "https://www.audacityteam.org/",
                    },
                    new()
                    {
                        Id = "external-app-gom-player",
                        Name = "GOM Player",
                        Description = "Media player for Windows",
                        WinGetPackageId = ["GOMLab.GOMPlayer"],
                        ChocoPackageId = "gom-player",
                        MsStoreId = "XP8LKPZT4X0Z0P",
                        WebsiteUrl = "https://www.gomlab.com/",
                    },
                    new()
                    {
                        Id = "external-app-spotify",
                        Name = "Spotify",
                        Description = "Music streaming service",
                        AppxPackageName = ["SpotifyAB.SpotifyMusic"],
                        WinGetPackageId = ["Spotify.Spotify"],
                        ChocoPackageId = "spotify",
                        MsStoreId = "9NCBCSZSJRSB",
                        WebsiteUrl = "https://www.spotify.com/",
                    },
                    new()
                    {
                        Id = "external-app-plex-media-server",
                        Name = "Plex Media Server",
                        Description = "Organizes your media library and streams it to your devices",
                        WinGetPackageId = ["Plex.PlexMediaServer"],
                        ChocoPackageId = "plexmediaserver",
                        WebsiteUrl = "https://www.plex.tv/",
                    },
                    new()
                    {
                        Id = "external-app-plex",
                        Name = "Plex",
                        Description = "Plex desktop app for watching your server's media and Plex content",
                        WinGetPackageId = ["Plex.Plex"],
                        ChocoPackageId = "plex",
                        WebsiteUrl = "https://www.plex.tv/",
                    },
                    new()
                    {
                        Id = "external-app-plezy",
                        Name = "Plezy",
                        Description = "Third-party Plex and Jellyfin client",
                        WinGetPackageId = ["edde746.Plezy"],
                        ChocoPackageId = "plezy",
                        WebsiteUrl = "https://plezy.app/",
                    },
                    new()
                    {
                        Id = "external-app-mediamonkey",
                        Name = "MediaMonkey",
                        Description = "Media manager and player",
                        RegistryDisplayName = "MediaMonkey {version}",
                        WinGetPackageId = ["VentisMedia.MediaMonkey.5"],
                        ChocoPackageId = "mediamonkey",
                        WebsiteUrl = "https://www.mediamonkey.com/",
                    },
                    new()
                    {
                        Id = "external-app-handbrake",
                        Name = "HandBrake",
                        Description = "Open-source video transcoder",
                        WinGetPackageId = ["HandBrake.HandBrake"],
                        ChocoPackageId = "handbrake",
                        WebsiteUrl = "https://handbrake.fr/",
                    },
                    new()
                    {
                        Id = "external-app-obs-studio",
                        Name = "OBS Studio",
                        Description = "Free and open source software for video recording and live streaming",
                        WinGetPackageId = ["OBSProject.OBSStudio"],
                        ChocoPackageId = "obs-studio",
                        WebsiteUrl = "https://obsproject.com/",
                    },
                    new()
                    {
                        Id = "external-app-mpc-be",
                        Name = "MPC-BE",
                        Description = "Lightweight Media Player Classic fork for video and audio playback",
                        RegistryDisplayName = "MPC-BE {arch} {version}",
                        AppxPackageName = ["HaukeGtze.77535DB761F2"],
                        WinGetPackageId = ["MPC-BE.MPC-BE"],
                        ChocoPackageId = "mpc-be",
                        MsStoreId = "9PD88QB3BGKN",
                        WebsiteUrl = "https://sourceforge.net/projects/mpcbe/",
                    },
                    new()
                    {
                        Id = "external-app-mpc-hc",
                        Name = "MPC-HC",
                        Description = "Lightweight classic media player, the actively maintained clsid2 fork",
                        WinGetPackageId = ["clsid2.mpc-hc"],
                        ChocoPackageId = "mpc-hc-clsid2",
                        WebsiteUrl = "https://github.com/clsid2/mpc-hc",
                    },
                    new()
                    {
                        Id = "external-app-k-lite-codec-pack",
                        Name = "K-Lite Codec Pack (Mega)",
                        Description = "Codec bundle for playing video formats Windows can't open natively",
                        RegistryDisplayName = "K-Lite Mega Codec Pack {version}",
                        WinGetPackageId = ["CodecGuide.K-LiteCodecPack.Mega"],
                        ChocoPackageId = "k-litecodecpackmega",
                        WebsiteUrl = "https://codecguide.com/",
                    },
                    new()
                    {
                        Id = "external-app-capcut",
                        Name = "CapCut",
                        Description = "ByteDance's video editor with templates, effects, and AI tools",
                        WinGetPackageId = ["ByteDance.CapCut"],
                        MsStoreId = "XP9KN75RRB9NHS",
                        WebsiteUrl = "https://www.capcut.com/",
                        ExternalApp = new() { DownloadUrl = "https://www.capcut.com/activity/download_pc" },
                    },
                    new()
                    {
                        Id = "external-app-potplayer",
                        Name = "PotPlayer64",
                        Description = "Comprehensive multimedia player for Windows",
                        WinGetPackageId = ["Daum.PotPlayer"],
                        ChocoPackageId = "potplayer",
                        MsStoreId = "XP8BSBGQW2DKS0",
                        WebsiteUrl = "https://potplayer.tv/",
                    },
                    new()
                    {
                        Id = "external-app-kdenlive",
                        Name = "kdenlive",
                        Description = "Free and open-source video editing software",
                        WinGetPackageId = ["KDE.Kdenlive"],
                        ChocoPackageId = "kdenlive",
                        WebsiteUrl = "https://kdenlive.org/",
                    },
                    new()
                    {
                        Id = "external-app-mediainfo-gui",
                        Name = "MediaInfo",
                        Description = "Technical information display tool for multimedia files",
                        AppxPackageName = ["MediaArea.net.MediaInfo"],
                        WinGetPackageId = ["MediaArea.MediaInfo.GUI"],
                        ChocoPackageId = "mediainfo",
                        MsStoreId = "9NK81654HHV5",
                        WebsiteUrl = "https://mediaarea.net/en/MediaInfo",
                    },
                    new()
                    {
                        Id = "external-app-freac",
                        Name = "fre:ac - free audio converter",
                        Description = "Free audio converter and CD ripper",
                        AppxPackageName = ["17479thefreacproject.freac-freeaudioconverter"],
                        MsStoreId = "9P1XD8ZQJ7JD",
                        ChocoPackageId = "freac",
                        WebsiteUrl = "https://www.freac.org/",
                    },
                    new()
                    {
                        Id = "external-app-smplayer",
                        Name = "SMPlayer",
                        Description = "Media Player with built-in codecs that can play virtually all video and audio formats",
                        AppxPackageName = ["55144RicardoVillalba.SMPlayerMediaPlayer"],
                        WinGetPackageId = ["SMPlayer.SMPlayer"],
                        ChocoPackageId = "smplayer",
                        MsStoreId = "9N80Q5M0QXW6",
                        WebsiteUrl = "https://www.smplayer.info/",
                    },
                    new()
                    {
                        Id = "external-app-shotcut",
                        Name = "Shotcut",
                        Description = "Free, open-source, cross-platform video editor",
                        RegistryDisplayName = "Shotcut",
                        WinGetPackageId = ["Meltytech.Shotcut"],
                        ChocoPackageId = "Shotcut",
                        MsStoreId = "9PLNFFL3P6LR",
                        WebsiteUrl = "https://www.shotcut.org/",
                    },
                    new()
                    {
                        Id = "external-app-losslesscut",
                        Name = "LosslessCut",
                        Description = "Cross-platform FFmpeg GUI for fast, lossless video/audio trimming",
                        RegistryDisplayName = "LosslessCut",
                        AppxPackageName = ["57275mifi.no.LosslessCut"],
                        WinGetPackageId = ["ch.LosslessCut"],
                        ChocoPackageId = "lossless-cut",
                        MsStoreId = "9P30LSR4705L",
                        WebsiteUrl = "https://github.com/mifi/lossless-cut",
                    },
                    new()
                    {
                        Id = "external-app-fxsound",
                        Name = "FxSound",
                        Description = "Audio enhancer for boosting sound quality on Windows",
                        RegistryDisplayName = "FxSound",
                        WinGetPackageId = ["FxSound.FxSound"],
                        ChocoPackageId = "fxsound",
                        MsStoreId = "XP8JK4TBQ03LZ4",
                        WebsiteUrl = "https://www.fxsound.com/",
                        ExternalApp = new() { DownloadUrl = "https://github.com/fxsound2/fxsound-app/releases/download/latest/fxsound_setup.exe" },
                    },
                    new()
                    {
                        Id = "external-app-volume2",
                        Name = "Volume2",
                        Description = "Advanced Windows volume control",
                        RegistryDisplayName = "Volume2 {version}",
                        WinGetPackageId = ["irzyxa.Volume2Portable"],
                        ChocoPackageId = "volume2",
                        WebsiteUrl = "https://github.com/irzyxa/Volume2",
                    },
                    new()
                    {
                        Id = "external-app-eartrumpet",
                        Name = "EarTrumpet",
                        Description = "Tray volume mixer with per-app volume and output device control",
                        WinGetPackageId = ["File-New-Project.EarTrumpet"],
                        ChocoPackageId = "eartrumpet",
                        MsStoreId = "9NBLGGH516XP",
                        WebsiteUrl = "https://eartrumpet.app/",
                    }
                ]
            };
        }
    }
}
