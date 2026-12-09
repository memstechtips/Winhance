using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Common.Catalog;

// AllFolders presets take precedence when present; absent AllFolders reads as Automatic only when no per-folder
// Bags or BagMRU entries exist, otherwise Custom so existing per-folder views stay untouched.
public sealed class FolderViewDetector : IStateDetector
{
    private const string BagsPath = @"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags";
    private const string BagMruPath = @"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\BagMRU";

    private readonly LocKey _automaticLabel;
    private readonly LocKey _customLabel;

    public FolderViewDetector(LocKey automaticLabel, LocKey customLabel)
    {
        _automaticLabel = automaticLabel;
        _customLabel = customLabel;
    }

    public string? Detect(Setting setting, IDetectionContext context)
    {
        var readings = new CatalogDiscovery.DictReadings();
        bool anyPresent = false;

        foreach (var target in setting.Targets.OfType<RegTarget>())
        {
            var reading = RegTargetReader.Read(target, context);
            readings.Set(target.Key, reading.Value, reading.Present);
            if (reading.Present)
                anyPresent = true;
        }

        if (!anyPresent)
        {
            bool hasPerFolderBags = context.GetSubKeyNames(BagsPath)
                .Any(name => !string.Equals(name, "AllFolders", StringComparison.OrdinalIgnoreCase));
            return hasPerFolderBags || context.KeyExists(BagMruPath)
                ? _customLabel.Value
                : _automaticLabel.Value;
        }

        return StateDetectionEngine.Detect(setting.States, readings) ?? _customLabel.Value;
    }
}
