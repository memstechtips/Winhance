using Winhance.Core.Features.Common.Localization;
namespace Winhance.Core.Features.Common.Catalog;

public static class RelationshipResolver
{
    public static IReadOnlyList<ApplyAction> ResolveForward(
        Setting setting, LocKey targetStateLabel, Func<string, LocKey?> currentStateOf)
    {
        var actions = new List<ApplyAction>();

        var targetState = setting.States.FirstOrDefault(s => s.Label == targetStateLabel);
        if (targetState is null)
            return actions;

        // Fires all Requires/Enables/Controls declared by the target state (even if it is WindowsDefault).
        actions.AddRange(ResolveRequirements(targetState, currentStateOf));

        foreach (var link in targetState.Links.Where(l => l.Kind == LinkKind.Enables))
            actions.Add(new ApplyAction(link.OtherId, link.RequiredState, Force: true));

        if (targetState.Controls is { } controls)
            foreach (var (childId, childState) in controls)
                actions.Add(new ApplyAction(childId, childState));

        return actions;
    }

    // A file describes a final state. Resolve its requirements without replaying one-time
    // side effects (Enables/Controls) over more specific choices in the file.
    public static IEnumerable<ApplyAction> ResolveRequirements(SettingState state, Func<string, LocKey?> currentStateOf) =>
        state.Links.Where(l => l.Kind == LinkKind.Requires && currentStateOf(l.OtherId) != l.RequiredState)
            .Select(l => new ApplyAction(l.OtherId, l.RequiredState, l.Force));

    // Moves any dependent whose current state's Requires link just broke onto a safe state (its WindowsDefault
    // when that default does not itself carry the broken requirement, otherwise its off/fallback state).
    public static IReadOnlyList<ApplyAction> ResolveReverseCascade(
        string changedSettingId, LocKey newStateLabel,
        IReadOnlyList<Setting> allSettings, Func<string, LocKey?> currentStateOf, WinBuild build)
    {
        var actions = new List<ApplyAction>();

        foreach (var dependent in allSettings)
        {
            var currentLabel = currentStateOf(dependent.Id);
            var currentState = currentLabel is null
                ? null
                : dependent.States.FirstOrDefault(s => s.Label == currentLabel);
            if (currentState is null || !HasBrokenReverseCascade(currentState, changedSettingId, newStateLabel))
                continue;

            var defaultState = dependent.States.FirstOrDefault(s => s.HasRole(RoleKind.WindowsDefault, build));
            if (defaultState is not null
                && !defaultState.IsDetectOnly
                && !HasBrokenReverseCascade(defaultState, changedSettingId, newStateLabel))
            {
                if (currentLabel != defaultState.Label)
                    actions.Add(new ApplyAction(dependent.Id, defaultState.Label, IsReset: true));
                continue;
            }

            var safeState = FindSafeDeactivationState(dependent, changedSettingId, newStateLabel);
            if (safeState is not null && currentLabel != safeState.Label)
                actions.Add(new ApplyAction(dependent.Id, safeState.Label, IsReset: false));
        }

        return actions;
    }

    private static bool HasBrokenReverseCascade(SettingState state, string changedSettingId, LocKey newStateLabel) =>
        state.Links.Any(l =>
            l.Kind == LinkKind.Requires &&
            l.OtherId == changedSettingId &&
            l.ReverseCascade &&
            l.RequiredState != newStateLabel);

    private static SettingState? FindSafeDeactivationState(Setting dependent, string changedSettingId, LocKey newStateLabel)
    {
        bool IsSafe(SettingState state) =>
            !state.IsDetectOnly && !HasBrokenReverseCascade(state, changedSettingId, newStateLabel);

        if (TwoState.Is(dependent.Control))
        {
            var offLabel = TwoState.OffLabel(dependent.Control);
            var offState = dependent.States.FirstOrDefault(s => s.Label == offLabel);
            if (offState is not null && IsSafe(offState))
                return offState;
        }

        return dependent.States.FirstOrDefault(s => s.IsFallback && IsSafe(s))
            ?? dependent.States.FirstOrDefault(IsSafe);
    }

    // Snap the parent to the first state whose Controls are all satisfied, else to its neutral state; a parent already
    // in the resulting state is left alone.
    public static IReadOnlyList<ApplyAction> ResolveReverseSync(
        string changedChildId, IReadOnlyList<Setting> allSettings, Func<string, LocKey?> currentStateOf)
    {
        var actions = new List<ApplyAction>();

        foreach (var parent in allSettings)
        {
            bool controlsChild = parent.States.Any(st => st.Controls?.ContainsKey(changedChildId) == true);
            if (!controlsChild)
                continue;

            // Identify neutral fallback by empty Controls (not by role, which differs between masters).
            var target = (parent.States.FirstOrDefault(s => s.Controls is { Count: > 0 }
                    && s.Controls.All(kv => currentStateOf(kv.Key) == kv.Value))
                ?? parent.States.FirstOrDefault(s => s.Controls is null or { Count: 0 }))?.Label;

            if (target is { } targetLabel && currentStateOf(parent.Id) != targetLabel)
                actions.Add(new ApplyAction(parent.Id, targetLabel));
        }

        return actions;
    }
}
