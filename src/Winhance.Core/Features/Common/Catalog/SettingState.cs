using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Common.Catalog;

public sealed record SettingState
{
    // The state's identity inside its setting as well as a Selection's caption. A Toggle or CheckBox never renders it.
    public required LocKey Label { get; init; }

    public LocKey? Tooltip { get; init; }

    // Shown on the card whatever is selected, so people read the consequence before they choose. The text names the
    // state it is about.
    public LocKey? RiskWarning { get; init; }
    public IReadOnlyList<StateRole> Roles { get; init; } = [];
    public IReadOnlyDictionary<string, StateValue> Set { get; init; } =
        new Dictionary<string, StateValue>();

    // Per-target Reset overrides on reset-to-default (only WindowsDefault needs this).
    public IReadOnlyDictionary<string, StateValue>? ResetSet { get; init; }

    public IReadOnlyList<Effect> Effects { get; init; } = [];

    // Fallback when no other state matches (one per setting, validator-enforced).
    public bool IsFallback { get; init; }

    // Detectable neutral state hidden from user choices; skip without renumbering (persisted configs index into States).
    public bool IsDetectOnly { get; init; }

    public IReadOnlyDictionary<string, LocKey>? Controls { get; init; }

    // Fired by APPLYING this state; a deactivation state simply declares none, so a default-ON owner's WindowsDefault
    // state can still fire its prerequisites.
    public IReadOnlyList<Link> Links { get; init; } = [];

    // True when applying this state writes no target values, runs no effects, and has no reset-time writes.
    public bool WritesNothing => Set.Count == 0 && Effects.Count == 0 && ResetSet is null;

    // Unconditional roles only; use the WinBuild overload to match build-scoped roles.
    public bool HasRole(RoleKind kind, PowerContext context = PowerContext.Always) =>
        Roles.Any(r => r.Kind == kind && r.Context == context && r.AppliesTo.Count == 0);

    // The reset resolver uses this so an OS-divergent Windows default resolves to the state that is default on the LIVE build.
    public bool HasRole(RoleKind kind, WinBuild build, PowerContext context = PowerContext.Always) =>
        Roles.Any(r => r.Kind == kind && r.Context == context
            && (r.AppliesTo.Count == 0 || r.AppliesTo.Any(range => range.Contains(build))));
}
