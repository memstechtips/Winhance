using System.Globalization;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Models;

namespace Winhance.Core.Features.Common.Selections;

// Measured on the file as it sits on disk, before migration: a migrated file already reads the new ids, so the
// only place an old id or an old feature still shows is the raw file.
// Retired: items no Winhance setting answers to any more, even through an old id.
// Missing: settings this PC would save that the file says nothing about.
// Moved: items filed under an old id or an old feature, which an updated copy rewrites.
public sealed record ConfigCoverage(
    IReadOnlyList<ConfigurationItem> Retired,
    IReadOnlyList<Setting> Missing,
    int Moved,
    bool IsFromOlderVersion = true,
    bool IsFromNewerVersion = false)
{
    public static ConfigCoverage Empty { get; } = new([], [], 0, false, false);

    public bool IsComplete => Retired.Count == 0 && Missing.Count == 0 && Moved == 0;

    public bool CanUpdate => !IsFromNewerVersion && (Retired.Count > 0 || Moved > 0);

    // An Action has no state to save, so a file that leaves one out has not fallen behind.
    public static ConfigCoverage Measure(
        WinhanceConfigFile config,
        IReadOnlyDictionary<string, IReadOnlyList<Setting>> shownByFeature,
        string? currentVersion = null)
    {
        int[] runningVersion = [];
        var hasVersions = TryParseVersion(config.WinhanceVersion, out var configVersion)
            && TryParseVersion(currentVersion, out runningVersion);
        var versionComparison = hasVersions ? CompareVersions(configVersion, runningVersion) : 0;
        var isFromNewerVersion = hasVersions && versionComparison > 0;

        var retired = new List<ConfigurationItem>();
        var known = new HashSet<string>(StringComparer.Ordinal);
        var moved = 0;
        foreach (var (_, featureId, _, items) in config.SettingSections())
        {
            foreach (var item in items)
            {
                // A hand-edited file can carry an item with no id at all; nothing answers to it.
                // When the file comes from a newer Winhance version, unknown ids are future settings, not retired ones.
                if ((string.IsNullOrEmpty(item.Id) ? null : SettingCatalog.Find(item.Id)) is not { } setting)
                {
                    if (!isFromNewerVersion)
                        retired.Add(item);
                    continue;
                }

                known.Add(setting.Id);
                if (item.Id != setting.Id || FeatureIdAliases.Normalize(featureId) != SettingCatalog.FeatureById[setting.Id])
                    moved++;
            }
        }

        var missingCandidates = shownByFeature
            .Where(feature => FeatureDefinitions.IsSettingsFeature(feature.Key))
            .SelectMany(feature => feature.Value)
            .Where(s => s.Control != ControlKind.Action && !known.Contains(s.Id));

        IReadOnlyList<Setting> missing;
        bool isFromOlderVersion;
        if (isFromNewerVersion)
        {
            missing = [];
            isFromOlderVersion = false;
        }
        else if (hasVersions)
        {
            if (versionComparison == 0)
            {
                missing = [];
                isFromOlderVersion = retired.Count > 0 || moved > 0;
            }
            else
            {
                missing = missingCandidates
                    .Where(s => TryParseVersion(s.Display.AddedInVersion, out var addedVersion)
                                && CompareVersions(addedVersion, configVersion) > 0)
                    .ToList();
                isFromOlderVersion = retired.Count > 0 || moved > 0 || missing.Count > 0;
            }
        }
        else
        {
            missing = missingCandidates.ToList();
            isFromOlderVersion = retired.Count > 0 || moved > 0;
        }

        return new ConfigCoverage(retired, missing, moved, isFromOlderVersion, isFromNewerVersion);
    }

    // A round trip through the whole catalog, not this PC's slice of it, so a setting this PC hides keeps its
    // choice. Old ids come back under their new feature and retired items fall out; the apps are copied as they were.
    public static WinhanceConfigFile Updated(WinhanceConfigFile config, string? currentVersion = null)
    {
        var updated = ConfigFileMapper.ToFile(ConfigFileMapper.FromFile(config, SettingCatalog.ByFeature), SettingCatalog.ByFeature);
        updated.WinhanceVersion = string.IsNullOrWhiteSpace(currentVersion)
            ? config.WinhanceVersion
            : currentVersion.TrimStart('v', 'V');
        updated.ComputerName = config.ComputerName;
        updated.TargetBuild = config.TargetBuild;
        updated.WindowsApps = config.WindowsApps;
        updated.ExternalApps = config.ExternalApps;
        return updated;
    }

    private static bool TryParseVersion(string? raw, out int[] segments)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            segments = [];
            return false;
        }

        var trimmed = raw.Trim().TrimStart('v', 'V');
        var suffixIndex = trimmed.IndexOfAny(['-', '+']);
        if (suffixIndex >= 0)
            trimmed = trimmed[..suffixIndex];

        var parts = trimmed.Split('.');
        segments = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            {
                segments = [];
                return false;
            }

            segments[i] = value;
        }

        return true;
    }

    private static int CompareVersions(int[] a, int[] b)
    {
        var len = Math.Max(a.Length, b.Length);
        for (var i = 0; i < len; i++)
        {
            var left = i < a.Length ? a[i] : 0;
            var right = i < b.Length ? b[i] : 0;
            if (left != right)
                return left.CompareTo(right);
        }

        return 0;
    }
}
