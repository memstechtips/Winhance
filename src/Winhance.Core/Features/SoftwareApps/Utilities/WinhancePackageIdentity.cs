using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Core.Features.SoftwareApps.Utilities;

public static class WinhancePackageIdentity
{
    public const string WinGetPackageId = "memstechtips.Winhance";
    public const string WinGetItemId = WinGetPackageItem.IdPrefix + WinGetPackageId;
    public const string InnoAppId = "{29282B88-03C4-430E-8A41-CF14F8186AD8}_is1";

    public static bool IsSelf(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return false;

        return string.Equals(id, WinGetPackageId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(id, WinGetItemId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(id, InnoAppId, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSelf(ItemDefinition app) =>
        IsSelf(app.Id)
        || IsSelf(app.RegistrySubKeyName)
        || (app.WinGetPackageId?.Any(IsSelf) ?? false);
}
