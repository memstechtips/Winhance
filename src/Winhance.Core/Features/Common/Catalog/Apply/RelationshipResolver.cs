using Winhance.Core.Features.Common.Localization;
namespace Winhance.Core.Features.Common.Catalog;

// Forward relationships fire only when the owner moves to a non-default (active) state.
public static class RelationshipResolver
{
    // Requires only when not already met; Enables always (force); the children the target state Controls.
    // Empty when the target state is the WindowsDefault (a deactivation) or unknown.
    public static IReadOnlyList<ApplyAction> ResolveForward(
        Setting setting, LocKey targetStateLabel, Func<string, LocKey?> currentStateOf)
    {
        var actions = new List<ApplyAction>();

        var targetState = setting.States.FirstOrDefault(s => s.Label == targetStateLabel);
        if (targetState is null)
            return actions;

        // Forward triggers are a property of the STATE being applied (like Controls): applying a state fires the
        // relationships IT declares. A deactivation/off state simply declares no Links, so there is no role-based
        // skip - this also lets a default-ON owner's active (WindowsDefault) state fire its prerequisites.
        foreach (var link in targetState.Links.Where(l => l.Kind == LinkKind.Requires))
            if (currentStateOf(link.OtherId) != link.RequiredState)
                actions.Add(new ApplyAction(link.OtherId, link.RequiredState, link.Force));

        foreach (var link in targetState.Links.Where(l => l.Kind == LinkKind.Enables))
            actions.Add(new ApplyAction(link.OtherId, link.RequiredState, Force: true));

        if (targetState.Controls is { } controls)
            foreach (var (childId, childState) in controls)
                actions.Add(new ApplyAction(childId, childState));

        return actions;
    }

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

            // Snap the parent to the first preset state whose Controls are now ALL satisfied by the children's
            // current states. If NO preset matches, the children have been customised away from every preset, so
            // the parent drops to its neutral state - the one that imposes NO preset (no Controls), e.g. each
            // master's "Custom". Identify it by "imposes no Controls", NOT by role: that neutral is WindowsDefault
            // for privacy-ads-promotional-master but Recommended for visual-effects-mode (whose WindowsDefault
            // "Let Windows choose" carries its own preset).
            LocKey? target = null;
            foreach (var state in parent.States.Where(s => s.Controls is { Count: > 0 }))
            {
                if (state.Controls!.All(kv => currentStateOf(kv.Key) == kv.Value))
                {
                    target = state.Label;
                    break; // first fully-matching preset wins
                }
            }

            target ??= parent.States.FirstOrDefault(s => s.Controls is null || s.Controls.Count == 0)?.Label;

            if (target is { } targetLabel && currentStateOf(parent.Id) != targetLabel)
                actions.Add(new ApplyAction(parent.Id, targetLabel));
        }

        return actions;
    }
}
