using Winhance.Core.Features.Common.Enums;
using Winhance.UI.Features.Common.Interfaces;

namespace Winhance.UI.Features.Common.Helpers;

public static class FeatureBadgeAggregator
{
    public static FeatureBadgeSummary Aggregate(ISettingsFeatureViewModel feature)
    {
        var settings = feature.Settings;
        if (settings == null || settings.Count == 0)
            return new FeatureBadgeSummary(0, 0, 0, 0, 0);

        int recommendedTotal = 0, defaultTotal = 0;
        int recommended = 0;
        int defaultCount = 0;
        int newCount = 0;

        foreach (var s in settings)
        {
            if (s.HasBadgeData)
            {
                // Each setting contributes at most once per role, even with separate AC/DC pills.
                bool hasRecommended = false, hasDefault = false;
                bool anyRecommended = false, anyDefault = false;
                foreach (var pill in s.BadgeRow)
                {
                    if (pill.Kind == SettingBadgeKind.Recommended)
                    {
                        hasRecommended = true;
                        anyRecommended |= pill.IsHighlighted;
                    }
                    else if (pill.Kind == SettingBadgeKind.Default)
                    {
                        hasDefault = true;
                        anyDefault |= pill.IsHighlighted;
                    }
                }
                if (hasRecommended) recommendedTotal++;
                if (hasDefault) defaultTotal++;
                if (anyRecommended) recommended++;
                if (anyDefault) defaultCount++;
            }

            if (s.IsNew) newCount++;
        }

        return new FeatureBadgeSummary(recommendedTotal, defaultTotal, recommended, defaultCount, newCount);
    }
}

public sealed record FeatureBadgeSummary(
    int RecommendedTotal,
    int DefaultTotal,
    int RecommendedCount,
    int DefaultCount,
    int NewCount);
