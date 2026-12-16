using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;

namespace Winhance.Core.Features.Common.Services;

public static class ConfigRequirements
{
    // An explicit prerequisite wins over a conflicting dependent. In particular, never flip
    // diagnostic data or location on over a saved Off. Any inferred change must go through review.
    public static bool Reconcile(WinhanceConfigFile config, ICatalogSettingsRegistry registry, WinBuild build,
        CatalogScope scope = default) =>
        Reconcile(config, registry, build, scope, Index(config, registry, scope), _ => null);

    private static bool Reconcile(WinhanceConfigFile config, ICatalogSettingsRegistry registry, WinBuild build,
        CatalogScope scope, Dictionary<string, (Setting Setting, ConfigurationItem Item)> entries, Func<string, LocKey?> live)
    {
        LocKey? StateOf(string id) => entries.TryGetValue(id, out var entry)
            ? LabelOf(entry.Setting, entry.Item) : null;

        bool Active(StateGate? gate) => gate is null || StateOf(gate.OtherId) is not { } label
            || gate.States.Contains(label);

        bool changed = false;
        var pending = new Queue<string>(entries.Keys);
        while (pending.TryDequeue(out var id))
        {
            var (setting, item) = entries[id];
            if (!setting.States.Any(st => st.Links.Any(l => l.Kind == LinkKind.Requires))
                || !Active(setting.EnabledWhen) || !Active(setting.VisibleWhen)
                || StateOf(id) is not { } current
                || setting.States.FirstOrDefault(s => s.Label == current) is not { } state)
                continue;

            var actions = RelationshipResolver.ResolveRequirements(state, key => StateOf(key) ?? live(key)).ToList();
            foreach (var action in actions)
            {
                if (StateOf(action.SettingId) is not { } requested)
                    continue;
                var safe = RelationshipResolver.ResolveReverseCascade(action.SettingId, requested, [setting], StateOf, scope.TargetBuild ?? build);
                if (safe.Count == 0 || SettingDependencyService.ChoiceFor(setting, safe[0].StateLabel) is not { } choice)
                    continue;
                ConfigFileMapper.WriteValue(item, setting, choice);
                changed = true;
                break;
            }

            if (StateOf(id) != current)
                continue;

            foreach (var action in actions)
            {
                if (entries.ContainsKey(action.SettingId)
                    || registry.GetById(action.SettingId, scope) is not { } other
                    || Add(config, registry, other, action) is not { } added)
                    continue;
                entries.Add(other.Id, (other, added));
                pending.Enqueue(other.Id);
                changed = true;
            }
        }
        return changed;
    }

    // A partial file can turn off a prerequisite without mentioning its live dependents.
    // Read just those pairs and offer the same safe changes as an interactive switch.
    public static async Task<bool> PrepareImportAsync(WinhanceConfigFile config, ICatalogSettingsRegistry registry,
        WinBuild build, ICatalogSettingStateProvider provider)
    {
        var entries = Index(config, registry);
        LocKey? Requested(string id) => entries.TryGetValue(id, out var entry)
            ? LabelOf(entry.Setting, entry.Item) : null;

        // A partial file may rely on a prerequisite that is already satisfied on this PC.
        var missing = (from entry in entries.Values
                       from state in entry.Setting.States
                       where state.Links.Count > 0 && state.Label == Requested(entry.Setting.Id)
                       from link in state.Links
                       where link.Kind == LinkKind.Requires && !entries.ContainsKey(link.OtherId)
                       select registry.GetById(link.OtherId)).OfType<Setting>().DistinctBy(s => s.Id).ToList();
        Dictionary<string, SettingStateResult> detected = missing.Count == 0 ? []
            : await provider.GetStatesAsync(missing).ConfigureAwait(false);
        LocKey? MissingLive(string id) => detected.TryGetValue(id, out var result) && SettingCatalog.Find(id) is { } setting
            ? SettingDependencyService.ResolveDetectedLabel(setting, result) : null;
        bool changed = Reconcile(config, registry, build, default, entries, MissingLive);

        var pairs = (from dependent in SettingCatalog.All
                     where !entries.ContainsKey(dependent.Id)
                     from state in dependent.States
                     from link in state.Links
                     where link.Kind == LinkKind.Requires && link.ReverseCascade
                        && Requested(link.OtherId) is { } desired && desired != link.RequiredState
                        && registry.GetById(dependent.Id) is not null
                     select (Dependent: dependent, Prerequisite: entries[link.OtherId].Setting)).ToList();
        if (pairs.Count == 0)
            return changed;

        var reads = pairs.Select(p => p.Dependent).Concat(pairs.Select(p => p.Prerequisite)).DistinctBy(s => s.Id).ToList();
        var live = await provider.GetStatesAsync(reads).ConfigureAwait(false);
        LocKey? Current(string id) => live.TryGetValue(id, out var result) && SettingCatalog.Find(id) is { } setting
            ? SettingDependencyService.ResolveDetectedLabel(setting, result) : null;
        bool Active(StateGate? gate) => gate is null || (Requested(gate.OtherId) ?? Current(gate.OtherId)) is not { } label
            || gate.States.Contains(label);

        foreach (var group in pairs.GroupBy(pair => pair.Prerequisite.Id))
        {
            if (Requested(group.Key) is not { } target || Current(group.Key) is not { } before || before == target)
                continue;
            var dependents = group.Select(p => p.Dependent).DistinctBy(s => s.Id)
                .Where(d => !entries.ContainsKey(d.Id) && Active(d.EnabledWhen) && Active(d.VisibleWhen)).ToList();
            foreach (var action in RelationshipResolver.ResolveReverseCascade(group.Key, target, dependents, Current, build))
            {
                if (registry.GetById(action.SettingId) is not { } setting || Add(config, registry, setting, action) is not { } added)
                    continue;
                entries.Add(setting.Id, (setting, added));
                changed = true;
            }
        }
        return changed;
    }

    private static Dictionary<string, (Setting Setting, ConfigurationItem Item)> Index(
        WinhanceConfigFile config, ICatalogSettingsRegistry registry, CatalogScope scope = default)
    {
        var entries = new Dictionary<string, (Setting Setting, ConfigurationItem Item)>(StringComparer.Ordinal);
        foreach (var section in config.SettingSections())
        {
            if (!section.Section.IsIncluded)
                continue;
            foreach (var item in section.Items)
                if (!string.IsNullOrEmpty(item.Id) && registry.GetById(item.Id, scope) is { } setting)
                    entries.TryAdd(setting.Id, (setting, item));
        }

        return entries;
    }

    private static ConfigurationItem? Add(WinhanceConfigFile config, ICatalogSettingsRegistry registry,
        Setting setting, ApplyAction action)
    {
        if (registry.GetFeatureIdForSetting(setting.Id) is not { } feature
            || !FeatureDefinitions.IsSettingsFeature(feature)
            || SettingDependencyService.ChoiceFor(setting, action.StateLabel) is not { } value)
            return null;

        var added = new ConfigurationItem { Id = setting.Id };
        ConfigFileMapper.WriteValue(added, setting, value);
        var group = FeatureDefinitions.OptimizeFeatures.Contains(feature) ? config.Optimize : config.Customize;
        var features = new Dictionary<string, ConfigSection>(group.Features);
        var items = features.TryGetValue(feature, out var section) && section.IsIncluded
            ? section.Items : Array.Empty<ConfigurationItem>();
        features[feature] = new ConfigSection { IsIncluded = true, Items = [.. items, added] };
        group.Features = features;
        group.IsIncluded = true;
        return added;
    }

    public static LocKey? LabelOf(Setting setting, ConfigurationItem item) =>
        ConfigFileMapper.DecodeValue(setting, item) is { } value
            ? SettingDependencyService.ResolveChoiceLabel(setting, value) : null;
}
