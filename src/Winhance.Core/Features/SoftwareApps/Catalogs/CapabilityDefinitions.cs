using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Enums;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Catalogs;

public static class CapabilityDefinitions
{
    public static ItemGroup GetWindowsCapabilities()
    {
        return new ItemGroup
        {
            Name = "Windows Capabilities",
            DefaultKind = WindowsAppKind.Capability,
            FeatureId = FeatureIds.WindowsCapabilities,
            Items =
            [
                new()
                {
                    Id = "capability-internet-explorer",
                    Name = "Internet Explorer",
                    Description = "Legacy web browser",
                    GroupName = "Browser",
                    CapabilityName = "Browser.InternetExplorer",
                    CanBeReinstalled = false
                },
                new()
                {
                    Id = "capability-powershell-ise",
                    Name = "PowerShell ISE",
                    Description = "Legacy script editor for Windows PowerShell with debugger and IntelliSense",
                    GroupName = "Development",
                    CapabilityName = "Microsoft.Windows.PowerShell.ISE",
                },
                new()
                {
                    Id = "capability-quick-assist",
                    Name = "Quick Assist (Legacy)",
                    Description = "Older Quick Assist remote help app, replaced by the Microsoft Store version",
                    GroupName = "System",
                    CapabilityName = "App.Support.QuickAssist",
                    CanBeReinstalled = false
                },
                new()
                {
                    Id = "capability-steps-recorder",
                    Name = "Steps Recorder",
                    Description = "Captures screenshots of each click for documenting steps in a problem report",
                    GroupName = "Utilities",
                    CapabilityName = "App.StepsRecorder",
                },
                new()
                {
                    Id = "capability-windows-media-player",
                    Name = "Windows Media Player",
                    Description = "Classic media player for music, video, CDs, and DVDs",
                    GroupName = "Media",
                    CapabilityName = "Media.WindowsMediaPlayer",
                },
                new()
                {
                    Id = "capability-wordpad",
                    Name = "WordPad",
                    Description = "Rich text editor for RTF and DOC files; removed by default in Windows 11 24H2",
                    GroupName = "Productivity",
                    CapabilityName = "Microsoft.Windows.WordPad",
                    CanBeReinstalled = false
                },
                new()
                {
                    Id = "capability-notepad",
                    Name = "Notepad (Legacy)",
                    Description = "Original Notepad without tabs, AI rewrite, or autosave",
                    GroupName = "Productivity",
                    CapabilityName = "Microsoft.Windows.Notepad",
                    CanBeReinstalled = false
                },
                new()
                {
                    Id = "capability-paint-legacy",
                    Name = "Paint (Legacy)",
                    Description = "Original Win32 Paint binary, kept for users who prefer the old interface",
                    GroupName = "Graphics",
                    CapabilityName = "Microsoft.Windows.MSPaint",
                    CanBeReinstalled = false
                },
                new()
                {
                    Id = "capability-openssh-client",
                    Name = "OpenSSH Client",
                    Description = "Secure Shell client for remote connections",
                    GroupName = "Networking",
                    CapabilityName = "OpenSSH.Client",
                },
                new()
                {
                    Id = "capability-openssh-server",
                    Name = "OpenSSH Server",
                    Description = "Secure Shell server for remote connections",
                    GroupName = "Networking",
                    CapabilityName = "OpenSSH.Server",
                }
            ]
        };
    }
}
