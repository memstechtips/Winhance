using Winhance.Core.Features.Common.Models;

namespace Winhance.TestSupport;

public static class ConfigFile
{
    public static ConfigSection Section(params ConfigurationItem[] items) =>
        new() { IsIncluded = true, Items = [.. items] };

    public static ConfigSection Section(bool included, params ConfigurationItem[] items) =>
        new() { IsIncluded = included, Items = [.. items] };

    public static FeatureGroupSection Group(params (string Feature, ConfigSection Section)[] features) =>
        new()
        {
            IsIncluded = true,
            Features = features.ToDictionary(f => f.Feature, f => f.Section),
        };

    public static FeatureGroupSection Group(string feature, params ConfigurationItem[] items) =>
        Group((feature, Section(items)));

    public static WinhanceConfigFile Optimize(string feature, params ConfigurationItem[] items) =>
        new() { Optimize = Group(feature, items) };

    public static WinhanceConfigFile Optimize(bool included, string feature, params ConfigurationItem[] items) =>
        new() { Optimize = Group((feature, Section(included, items))) };

    public static WinhanceConfigFile Customize(string feature, params ConfigurationItem[] items) =>
        new() { Customize = Group(feature, items) };

    public static WinhanceConfigFile Customize(bool included, string feature, params ConfigurationItem[] items) =>
        new() { Customize = Group((feature, Section(included, items))) };

    public static WinhanceConfigFile Optimize(bool groupIncluded, bool sectionIncluded, string feature, params ConfigurationItem[] items) =>
        new() { Optimize = new() { IsIncluded = groupIncluded, Features = new Dictionary<string, ConfigSection> { [feature] = Section(sectionIncluded, items) } } };

    public static WinhanceConfigFile Customize(bool groupIncluded, bool sectionIncluded, string feature, params ConfigurationItem[] items) =>
        new() { Customize = new() { IsIncluded = groupIncluded, Features = new Dictionary<string, ConfigSection> { [feature] = Section(sectionIncluded, items) } } };
}
