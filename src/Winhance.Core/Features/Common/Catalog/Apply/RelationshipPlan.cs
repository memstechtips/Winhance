using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Common.Catalog;

// Live writes and authored edits use the same one-hop plan. Only the source of the current states
// and the destination of the resulting actions differ.
public sealed class RelationshipPlan
{
    private readonly Setting _setting;
    private readonly LocKey _target;
    private readonly IReadOnlyList<Setting> _parents;
    private readonly IReadOnlyList<Setting> _dependents;

    public IReadOnlyList<Setting> Reads { get; }

    private RelationshipPlan(Setting setting, LocKey target, IReadOnlyList<Setting> parents,
        IReadOnlyList<Setting> dependents, IReadOnlyList<Setting> reads)
    {
        _setting = setting;
        _target = target;
        _parents = parents;
        _dependents = dependents;
        Reads = reads;
    }

    public static RelationshipPlan For(Setting setting, LocKey target, Func<string, bool> inScope)
    {
        var state = setting.States.FirstOrDefault(st => st.Label == target);
        var parents = SettingCatalog.All
            .Where(p => p.States.Any(st => st.Controls?.ContainsKey(setting.Id) == true) && inScope(p.Id))
            .ToList();
        var dependents = SettingCatalog.All
            .Where(d => d.States.Any(st => st.Links.Any(l =>
                l.Kind == LinkKind.Requires && l.OtherId == setting.Id && l.ReverseCascade)) && inScope(d.Id))
            .ToList();

        if (parents.Count == 0 && dependents.Count == 0
            && state?.Links.Any(l => inScope(l.OtherId)) != true && state?.Controls?.Keys.Any(inScope) != true)
            return new(setting, target, parents, dependents, []);

        var ids = new HashSet<string>(StringComparer.Ordinal) { setting.Id };
        if (state is not null)
            foreach (var link in state.Links)
                if (link.Kind == LinkKind.Requires && inScope(link.OtherId))
                    ids.Add(link.OtherId);
        foreach (var parent in parents)
        {
            ids.Add(parent.Id);
            foreach (var option in parent.States)
                if (option.Controls is { } controls)
                    ids.UnionWith(controls.Keys.Where(inScope));
        }
        foreach (var dependent in dependents)
            ids.Add(dependent.Id);

        return new(setting, target, parents, dependents, SettingCatalog.All.Where(s => ids.Contains(s.Id)).ToList());
    }

    public IEnumerable<ApplyAction> Resolve(Func<string, LocKey?> current, WinBuild build)
    {
        if (Reads.Count == 0)
            return [];

        LocKey? StateOf(string id) => id == _setting.Id ? _target : current(id);
        return RelationshipResolver.ResolveForward(_setting, _target, StateOf)
            .Concat(RelationshipResolver.ResolveReverseSync(_setting.Id, _parents, StateOf))
            .Concat(RelationshipResolver.ResolveReverseCascade(_setting.Id, _target, _dependents, StateOf, build))
            .Where(action => action.SettingId != _setting.Id)
            .DistinctBy(action => action.SettingId);
    }
}
