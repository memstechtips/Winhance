using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
namespace Winhance.Core.Features.Common.Catalog;

// All promoted = show-all; none promoted = hide-all; no subkeys, no IsPromoted values, or a mix = the Custom state,
// which writes nothing, so its label is what a machine that holds none of our values reads as.
public sealed class SystemTrayDetector : IStateDetector
{
    private const string KeyPath = @"HKEY_CURRENT_USER\Control Panel\NotifyIconSettings";

    private readonly LocKey _showAllLabel;
    private readonly LocKey _hideAllLabel;
    private readonly LocKey _customLabel;

    public SystemTrayDetector(LocKey showAllLabel, LocKey hideAllLabel, LocKey customLabel)
    {
        _showAllLabel = showAllLabel;
        _hideAllLabel = hideAllLabel;
        _customLabel = customLabel;
    }

    public string? Detect(Setting setting, IDetectionContext context)
    {
        var subKeys = context.GetSubKeyNames(KeyPath);
        if (subKeys.Length == 0)
            return _customLabel.Value;

        // Windows leaves IsPromoted absent on unpromoted icons, so skipping absent subkeys would treat
        // a single promoted icon (such as OneDrive on a fresh install) as Show all.
        int explicitZero = 0, promoted = 0;
        foreach (var subKey in subKeys)
        {
            var raw = context.GetValue($@"{KeyPath}\{subKey}", "IsPromoted");
            if (raw == null)
                continue;
            if (Convert.ToInt32(raw) == 1)
                promoted++;
            else
                explicitZero++;
        }

        if (promoted == subKeys.Length)
            return _showAllLabel.Value;
        if (explicitZero == subKeys.Length)
            return _hideAllLabel.Value;
        return _customLabel.Value;
    }
}
