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
        CatalogScope scope, Dictionary<string, (Setting Setting, ConfigurationItem Item)> entries,
        Func<string, LocKey?> live, bool hasBattery = true)
    {
        LocKey? StateOf(string id) => entries.TryGetValue(id, out var entry)
            ? LabelOf(entry.Setting, entry.Item, hasBattery) : null;

        bool Active(StateGate? gate, SettingState state)
        {
            if (gate is null) return true;
            if (StateOf(gate.OtherId) is { } requested) return gate.States.Contains(requested);
            // A missing prerequisite can be switched on by this choice. A separate gate,
            // such as push notifications for lock-screen toasts, stays as it is on this PC.
            return state.Links.Any(l => l.Kind == LinkKind.Requires && l.OtherId == gate.OtherId)
                || live(gate.OtherId) is not { } current || gate.States.Contains(current);
        }

        bool changed = false;
        var pending = new Queue<string>(entries.Keys);
        while (pending.TryDequeue(out var id))
        {
            var (setting, item) = entries[id];
            if (!setting.States.Any(st => st.Links.Any(l => l.Kind == LinkKind.Requires))
                || StateOf(id) is not { } current
                || setting.States.FirstOrDefault(s => s.Label == current) is not { } state
                || !Active(setting.EnabledWhen, state) || !Active(setting.VisibleWhen, state))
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
        WinBuild build, ICatalogSettingStateProvider provider, bool hasBattery)
    {
        // Legacy imports apply all nonempty settings sections, even when IsIncluded
        // was omitted or false. Show and validate the same values that will be written.
        foreach (var (_, _, section, items) in config.SettingSections())
            if (items.Count != 0)
                section.IsIncluded = true;

        var entries = Index(config, registry);
        LocKey? Requested(string id) => entries.TryGetValue(id, out var entry)
            ? LabelOf(entry.Setting, entry.Item, hasBattery) : null;

        IEnumerable<Setting> MissingGates(Setting setting)
        {
            foreach (var gate in new[] { setting.EnabledWhen, setting.VisibleWhen })
                if (gate is not null && !entries.ContainsKey(gate.OtherId) && registry.GetById(gate.OtherId) is { } other)
                    yield return other;
        }

        // A partial file may rely on a prerequisite that is already satisfied on this PC.
        var requirements = (from entry in entries.Values
                            from state in entry.Setting.States
                            where state.Links.Count > 0 && state.Label == Requested(entry.Setting.Id)
                            from link in state.Links
                            where link.Kind == LinkKind.Requires
                            select (entry.Setting, link.OtherId)).ToList();
        var missing = requirements.Where(r => !entries.ContainsKey(r.OtherId))
            .Select(r => registry.GetById(r.OtherId)).OfType<Setting>()
            .Concat(requirements.SelectMany(r => MissingGates(r.Setting))).DistinctBy(s => s.Id).ToList();
        Dictionary<string, SettingStateResult> detected = missing.Count == 0 ? []
            : await provider.GetStatesAsync(missing).ConfigureAwait(false);
        LocKey? MissingLive(string id) => detected.TryGetValue(id, out var result) && SettingCatalog.Find(id) is { } setting
            ? SettingDependencyService.ResolveDetectedLabel(setting, result, hasBattery) : null;
        bool changed = Reconcile(config, registry, build, default, entries, MissingLive, hasBattery);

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

        var reads = pairs.Select(p => p.Dependent).Concat(pairs.Select(p => p.Prerequisite))
            .Concat(pairs.SelectMany(p => MissingGates(p.Dependent))).DistinctBy(s => s.Id).ToList();
        var live = await provider.GetStatesAsync(reads).ConfigureAwait(false);
        LocKey? Current(string id) => live.TryGetValue(id, out var result) && SettingCatalog.Find(id) is { } setting
            ? SettingDependencyService.ResolveDetectedLabel(setting, result, hasBattery) : null;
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

    public static LocKey? LabelOf(Setting setting, ConfigurationItem item, bool hasBattery = true) =>
        ConfigFileMapper.DecodeValue(setting, item) is { } value
            ? SettingDependencyService.ResolveChoiceLabel(setting, value, hasBattery) : null;
}
