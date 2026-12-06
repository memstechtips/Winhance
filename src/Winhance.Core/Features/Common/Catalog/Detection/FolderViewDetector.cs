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
        var readings = new Dictionary<string, TargetReading>();
        bool anyPresent = false;

        foreach (var target in setting.Targets.OfType<RegTarget>())
        {
            var reading = RegTargetReader.Read(target, context);
            if (reading.KindMismatch)
                return _customLabel.Value;
            readings[target.Key] = reading;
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

        foreach (var state in setting.States)
        {
            if (state.Label == _automaticLabel || state.Label == _customLabel || state.Set.Count == 0)
                continue;

            bool matched = true;
            foreach (var (key, expected) in state.Set)
            {
                if (!readings.TryGetValue(key, out var reading) || !expected.Matches(reading.Value, reading.Present))
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
                return state.Label.Value;
        }

        return _customLabel.Value;
    }
}
