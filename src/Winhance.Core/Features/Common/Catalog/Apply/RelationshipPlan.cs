using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Common.Catalog;

// Live writes and authored edits use the same plan. Only the source of the current states
// and the destination of the resulting actions differ.
public sealed class RelationshipPlan
{
    private readonly Setting _setting;
    private readonly LocKey _target;
    private readonly IReadOnlyList<Setting> _parents;
    private readonly IReadOnlyList<Setting> _dependents;

    private readonly IReadOnlyList<SettingState> _controlled;
    public IReadOnlyList<Setting> Reads { get; }
    public IReadOnlySet<string> RequiredIds { get; }

    private RelationshipPlan(Setting setting, LocKey target, IReadOnlyList<Setting> parents,
        IReadOnlyList<Setting> dependents, IReadOnlyList<Setting> reads,
        IReadOnlyList<SettingState> controlled, IReadOnlySet<string> requiredIds)
    {
        _setting = setting;
        _target = target;
        _parents = parents;
        _dependents = dependents;
        Reads = reads;
        _controlled = controlled;
        RequiredIds = requiredIds;
    }

    public static RelationshipPlan For(Setting setting, LocKey target, Func<string, bool> inScope,
        Func<string, bool>? included = null)
    {
        var state = setting.States.FirstOrDefault(st => st.Label == target);
        var dependents = SettingCatalog.All
            .Where(d => d.States.Any(st => st.Links.Any(l =>
                l.Kind == LinkKind.Requires && l.OtherId == setting.Id && l.ReverseCascade && l.RequiredState != target))
                && inScope(d.Id))
            .ToList();
        // A reverse cascade can change a child of another master, e.g. hiding Start
        // recommendations turns off Spotlight and suggested content in Settings.
        var affected = dependents.Select(d => d.Id).Append(setting.Id).ToHashSet(StringComparer.Ordinal);
        var parents = SettingCatalog.All
            .Where(p => p.States.Any(st => st.Controls?.Keys.Any(affected.Contains) == true) && inScope(p.Id))
            .ToList();

        // A master writes its children as leaves. Collect their prerequisites here so a
        // cross-feature dependency (e.g. Spotlight -> Start recommendations) is not lost.
        var controlled = new List<SettingState>();
        if (state?.Controls is { } children)
            foreach (var (id, label) in children)
                if (inScope(id) && included?.Invoke(id) != false
                    && SettingCatalog.Find(id)?.States.FirstOrDefault(s => s.Label == label) is { } child)
                    controlled.Add(child);

        var required = new HashSet<string>(StringComparer.Ordinal);
        if (parents.Count == 0 && dependents.Count == 0
            && state?.Links.Any(l => inScope(l.OtherId)) != true && controlled.Count == 0)
            return new(setting, target, parents, dependents, [], controlled, required);

        if (state is not null)
            foreach (var link in controlled.Append(state).SelectMany(s => s.Links))
                if (link.Kind == LinkKind.Requires && inScope(link.OtherId))
                    required.Add(link.OtherId);
        var ids = new HashSet<string>(required, StringComparer.Ordinal) { setting.Id };
        foreach (var parent in parents)
        {
            ids.Add(parent.Id);
            foreach (var option in parent.States)
                if (option.Controls is { } controls)
                    ids.UnionWith(controls.Keys.Where(inScope));
        }
        foreach (var dependent in dependents)
            ids.Add(dependent.Id);

        return new(setting, target, parents, dependents, SettingCatalog.All.Where(s => ids.Contains(s.Id)).ToList(),
            controlled, required);
    }

    public IEnumerable<ApplyAction> Resolve(Func<string, LocKey?> current, WinBuild build)
    {
        if (Reads.Count == 0)
            return [];

        LocKey? StateOf(string id) => id == _setting.Id ? _target : current(id);
        var cascade = RelationshipResolver.ResolveReverseCascade(_setting.Id, _target, _dependents, StateOf, build);
        var changes = cascade.ToDictionary(action => action.SettingId, action => action.StateLabel);
        LocKey? AfterCascade(string id) => changes.TryGetValue(id, out var label) ? label : StateOf(id);

        return _controlled.SelectMany(s => RelationshipResolver.ResolveRequirements(s, StateOf))
            .Where(action => RequiredIds.Contains(action.SettingId))
            .Concat(RelationshipResolver.ResolveForward(_setting, _target, StateOf))
            .Concat(cascade)
            .Concat(changes.Keys.Append(_setting.Id).SelectMany(id =>
                RelationshipResolver.ResolveReverseSync(id, _parents, AfterCascade)))
            .Where(action => action.SettingId != _setting.Id)
            .DistinctBy(action => action.SettingId);
    }
}
