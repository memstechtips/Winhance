using Microsoft.Win32;
using Winhance.Core.Features.Common.Interfaces;

namespace Winhance.UI.Helpers;

internal static class NewPcTrayIcons
{
    internal const string Icons = @"HKEY_CURRENT_USER\Control Panel\NotifyIconSettings";
    internal const string Tray = @"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\TrayNotify";

    // Setup applied Show all before the app queue ran. Explorer leaves new entries unset.
    // Never undo a later Hide all or a user's explicit choice for an individual icon.
    internal static void Refresh(IWindowsRegistryService registry, ILogService log)
    {
        try
        {
            if (registry.GetValue(Tray, "SystemTrayChevronVisibility") is not 0)
                return;

            foreach (var id in registry.GetSubKeyNames(Icons))
            {
                var key = Icons + @"\" + id;
                if (registry.GetValue(key, "ExecutablePath") is string { Length: > 0 }
                    && !registry.ValueExists(key, "IsPromoted")
                    && !registry.SetValue(key, "IsPromoted", 1, RegistryValueKind.DWord))
                    log.LogWarning($"Could not show tray icon {id} after app installation.");
            }
        }
        catch (Exception ex)
        {
            log.LogWarning($"Could not refresh tray icons after app installation: {ex.Message}");
        }
    }
}
