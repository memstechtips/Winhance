using Winhance.Core.Features.Common.Models;

namespace Winhance.TestSupport;

public static class ConfigFile
{
    private static FeatureGroupSection Group(bool groupIncluded, bool sectionIncluded, string feature, ConfigurationItem[] items) =>
        new()
        {
            IsIncluded = groupIncluded,
            Features = new Dictionary<string, ConfigSection>
            {
                [feature] = new() { IsIncluded = sectionIncluded, Items = [.. items] },
            },
        };

    public static WinhanceConfigFile Optimize(string feature, params ConfigurationItem[] items) =>
        Optimize(true, true, feature, items);

    public static WinhanceConfigFile Customize(string feature, params ConfigurationItem[] items) =>
        Customize(true, true, feature, items);

    public static WinhanceConfigFile Optimize(bool groupIncluded, bool sectionIncluded, string feature, params ConfigurationItem[] items) =>
        new() { Optimize = Group(groupIncluded, sectionIncluded, feature, items) };

    public static WinhanceConfigFile Customize(bool groupIncluded, bool sectionIncluded, string feature, params ConfigurationItem[] items) =>
        new() { Customize = Group(groupIncluded, sectionIncluded, feature, items) };
}
