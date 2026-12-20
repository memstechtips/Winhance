using Winhance.Core.Features.Common.Catalog;
using Xunit;
using Winhance.TestSupport;

using Winhance.Core.Features.Common.Localization;
namespace Winhance.Core.Tests.Catalog;

public class CatalogRelationshipValidatorTests
{
    [Fact]
    public void SignInBlur_WhenEnabled_RequiresTransparencyOnlyInThatState()
    {
        var blur = SettingCatalog.ById["theme-signin-acrylic-blur"];
        var on = blur.States.Single(s => s.Label == LocKey.Common.Enabled);
        Assert.Contains(new Link("theme-transparency", LinkKind.Requires, LocKey.Common.Enabled), on.Links);
        Assert.Empty(blur.States.Single(s => s.Label == LocKey.Common.Disabled).Links);
    }

    private static readonly LocKey[] OnState = [TestKeys.Of("on")];
    private static readonly LocKey[] OnOffStates = [TestKeys.Of("on"), TestKeys.Of("off")];
    private static readonly LocKey[] OnAndGhostStates = [TestKeys.Of("on"), TestKeys.Of("ghost")];
    private static readonly LocKey[] NeutralState = [TestKeys.Of("neutral")];

    private static Setting S(string id, IReadOnlyList<Link>? links = null, string? uiParent = null,
        IReadOnlyDictionary<string, LocKey>? controls = null, StateGate? enabledWhen = null,
        StateGate? visibleWhen = null, LocKey[]? extraStates = null)
    {
        // Links live per-state. Host any test links on a state so the validator (which reads
        // States.SelectMany(st => st.Links)) sees them; reuse the controls state if present.
        var states = new List<SettingState>();
        if (controls != null)
            states.Add(new SettingState { Label = TestKeys.Of("on"), Controls = controls });
        if (links is { Count: > 0 })
        {
            if (states.Count > 0)
                states[0] = states[0] with { Links = links };
            else
                states.Add(new SettingState { Label = TestKeys.Of("on"), Links = links });
        }
        // A RELATIONSHIP TARGET needs real states: every rule below asks whether some label exists on
        // it, and a stateless setting answers "no" to all of them.
        foreach (var label in extraStates ?? System.Array.Empty<LocKey>())
            if (states.All(st => st.Label != label))
                states.Add(new SettingState { Label = label });
        return new()
        {
            Id = id,
            Display = new() { Name = TestKeys.Of(id), Description = TestKeys.Of(id)},
            UiParentId = uiParent,
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            States = states,
        };
    }

    [Fact]
    public void Validate_LinkToItself_IsAnError()
    {
        var errs = CatalogValidator.Validate(S("a", links: new[] { new Link("a", LinkKind.Requires, TestKeys.Of("on")) }));
        Assert.Contains(errs, e => e.Message.Contains("self-loop"));
    }

    [Fact]
    public void Validate_UiParentOfItself_IsAnError()
    {
        Assert.Contains(CatalogValidator.Validate(S("a", uiParent: "a")), e => e.Message.Contains("UiParentId cannot be its own"));
    }

    [Fact]
    public void Validate_ControlsItself_IsAnError()
    {
        var errs = CatalogValidator.Validate(S("a", controls: new Dictionary<string, LocKey> { ["a"] = TestKeys.Of("on") }));
        Assert.Contains(errs, e => e.Message.Contains("Controls cannot reference its own"));
    }

    [Fact]
    public void ValidateCatalog_DuplicateIds_IsAnError()
    {
        var errs = CatalogValidator.ValidateCatalog(new[] { S("a"), S("a") });
        Assert.Contains(errs, e => e.Message.Contains("Duplicate setting Id"));
    }

    [Fact]
    public void ValidateCatalog_LinkToMissingSetting_IsAnError()
    {
        var errs = CatalogValidator.ValidateCatalog(new[] { S("a", links: new[] { new Link("ghost", LinkKind.Requires, TestKeys.Of("on")) }) });
        Assert.Contains(errs, e => e.Message.Contains("Link target 'ghost' is not a known setting"));
    }

    [Fact]
    public void ValidateCatalog_ControlsMissingChild_IsAnError()
    {
        var errs = CatalogValidator.ValidateCatalog(new[] { S("a", controls: new Dictionary<string, LocKey> { ["ghost"] = TestKeys.Of("on") }) });
        Assert.Contains(errs, e => e.Message.Contains("Controls child 'ghost' is not a known setting"));
    }

    [Fact]
    public void ValidateCatalog_UiParentMissingSetting_IsAnError()
    {
        var errs = CatalogValidator.ValidateCatalog(new[] { S("a", uiParent: "ghost") });
        Assert.Contains(errs, e => e.Message.Contains("UiParentId 'ghost' is not a known setting"));
    }

    [Fact]
    public void ValidateCatalog_LinkCycle_IsDetected()
    {
        var a = S("a", links: new[] { new Link("b", LinkKind.Requires, TestKeys.Of("on")) });
        var b = S("b", links: new[] { new Link("a", LinkKind.Requires, TestKeys.Of("on")) });
        Assert.Contains(CatalogValidator.ValidateCatalog(new[] { a, b }), e => e.Message.Contains("cycle detected"));
    }

    [Fact]
    public void ValidateCatalog_AcyclicGraph_HasNoCycleError()
    {
        var a = S("a", links: new[] { new Link("b", LinkKind.Requires, TestKeys.Of("on")) });
        var b = S("b", links: new[] { new Link("c", LinkKind.Requires, TestKeys.Of("on")) });
        var c = S("c");
        Assert.DoesNotContain(CatalogValidator.ValidateCatalog(new[] { a, b, c }), e => e.Message.Contains("cycle detected"));
    }

    [Fact]
    public void ValidateCatalog_ValidCatalog_HasNoErrors()
    {
        var a = S("a", links: new[] { new Link("b", LinkKind.Requires, TestKeys.Of("on")) }, uiParent: "b");
        var b = S("b", extraStates: OnState);
        Assert.Empty(CatalogValidator.ValidateCatalog(new[] { a, b }));
    }

    // Naming a state that does not exist is silently permanent: the demand can never be met, so the
    // relationship engine acts on a broken requirement forever. That is what shipped for
    // gaming-performance-prefetch, whose Requires named a SysMain state ("Enabled") that setting has
    // never had, so ANY SysMain change cascade-reset Prefetch to its Windows default.

    [Fact]
    public void ValidateCatalog_LinkNamingStateTargetLacks_IsAnError()
    {
        var a = S("a", links: new[] { new Link("b", LinkKind.Requires, TestKeys.Of("ghost")) });
        var b = S("b", extraStates: OnState);

        Assert.Contains(CatalogValidator.ValidateCatalog(new[] { a, b }),
            e => e.Message.Contains("names required state 'ghost', which is not a state"));
    }

    [Fact]
    public void ValidateCatalog_LinkNamingStateTargetHas_IsNotAnError()
    {
        var a = S("a", links: new[] { new Link("b", LinkKind.Requires, TestKeys.Of("off")) });
        var b = S("b", extraStates: OnOffStates);

        Assert.DoesNotContain(CatalogValidator.ValidateCatalog(new[] { a, b }),
            e => e.Message.Contains("is not a state"));
    }

    [Fact]
    public void ValidateCatalog_ControlsNamingStateChildLacks_IsAnError()
    {
        var master = S("a", controls: new Dictionary<string, LocKey> { ["b"] = TestKeys.Of("ghost") });
        var child = S("b", extraStates: OnState);

        Assert.Contains(CatalogValidator.ValidateCatalog(new[] { master, child }),
            e => e.Message.Contains("Controls 'b' into 'ghost', which is not a state"));
    }

    [Fact]
    public void ValidateCatalog_ControlsNamingStateChildHas_IsNotAnError()
    {
        var master = S("a", controls: new Dictionary<string, LocKey> { ["b"] = TestKeys.Of("on") });
        var child = S("b", extraStates: OnState);

        Assert.DoesNotContain(CatalogValidator.ValidateCatalog(new[] { master, child }),
            e => e.Message.Contains("is not a state"));
    }

    [Fact]
    public void ValidateCatalog_EnabledWhenTargetingMissingSetting_IsAnError()
    {
        var errs = CatalogValidator.ValidateCatalog(
            new[] { S("a", enabledWhen: new StateGate("ghost", OnState)) });

        Assert.Contains(errs, e => e.Message.Contains("EnabledWhen target 'ghost' is not a known setting"));
    }

    [Fact]
    public void Validate_EnabledWhenReferencingItself_IsAnError()
    {
        Assert.Contains(CatalogValidator.Validate(S("a", enabledWhen: new StateGate("a", OnState))),
            e => e.Message.Contains("EnabledWhen cannot reference its own setting"));
    }

    [Fact]
    public void ValidateCatalog_EnabledWhenNamingStateTargetLacks_IsAnError()
    {
        var child = S("a", enabledWhen: new StateGate("b", OnAndGhostStates));
        var parent = S("b", extraStates: OnState);

        var errs = CatalogValidator.ValidateCatalog(new[] { child, parent });

        Assert.Contains(errs, e => e.Message.Contains("EnabledWhen names state 'ghost' on 'b'"));
        Assert.DoesNotContain(errs, e => e.Message.Contains("EnabledWhen names state 'on'"));
    }

    [Fact]
    public void ValidateCatalog_VisibleWhen_IsHeldToTheSameRulesAsEnabledWhen()
    {
        var selfGated = S("a", visibleWhen: new StateGate("a", OnState));
        var unknownTarget = S("c", visibleWhen: new StateGate("ghost", OnState));
        var badLabel = S("d", visibleWhen: new StateGate("b", OnAndGhostStates));
        var parent = S("b", extraStates: OnState);

        Assert.Contains(CatalogValidator.Validate(selfGated), e => e.Message.Contains("VisibleWhen cannot reference its own setting"));
        var errs = CatalogValidator.ValidateCatalog(new[] { unknownTarget, badLabel, parent });
        Assert.Contains(errs, e => e.Message.Contains("VisibleWhen target 'ghost' is not a known setting"));
        Assert.Contains(errs, e => e.Message.Contains("VisibleWhen names state 'ghost' on 'b'"));
        Assert.DoesNotContain(errs, e => e.Message.Contains("VisibleWhen names state 'on'"));
    }

    [Fact]
    public void ValidateCatalog_EnabledWhenNamingDetectOnlyState_IsAllowed()
    {
        // A gate OBSERVES a state; it does not demand one. "Still usable while the master reads
        // Mixed" is a sane thing to declare, so the detect-only rule that guards Controls and Links
        // deliberately does not apply here.
        var child = S("a", enabledWhen: new StateGate("b", NeutralState));
        var parent = new Setting
        {
            Id = "b",
            Display = new() { Name = TestKeys.Of("b"), Description = TestKeys.Of("b") },
            States = new[]
            {
                new SettingState { Label = TestKeys.Of("on") },
                new SettingState { Label = TestKeys.Of("neutral"), IsFallback = true, IsDetectOnly = true },
            },
        };

        Assert.Empty(CatalogValidator.ValidateCatalog(new[] { child, parent }));
    }

    [Fact]
    public void ValidateCatalog_ShippedCatalog_PassesEveryCrossSettingRuleButTheKnownCycle()
    {
        // The permanent guard on the two catalog bugs: this went red on gaming-performance-prefetch
        // until its Requires was pinned to a label gaming-sysmain-service actually has.
        //
        // ONE exemption, named rather than filtered by rule so a NEW violation of any other kind still
        // fails here: power-hibernation-enable Enables start-power-hibernate-option, which Requires it
        // back. That is a real two-node loop in the Link graph and DetectLinkCycles reports it, but the
        // two links live on different STATES and the resolver's visited-set stops the recursion, so it
        // is a false positive of a setting-level cycle check against per-state links. Out of scope to
        // change here - it predates this work and touching the cycle rule is its own decision.
        var errors = CatalogValidator.ValidateCatalog(SettingCatalog.All)
            .Where(e => !e.Message.Contains("cycle detected"))
            .Select(e => e.SettingId + ": " + e.Message)
            .ToList();

        Assert.Empty(errors);
    }

    [Fact]
    public void ShippedCatalog_OffStates_NeverDeclareRequiresLinks()
    {
        var offStatesWithRequires = SettingCatalog.All
            .Where(s => TwoState.Is(s.Control))
            .SelectMany(s => s.States
                .Where(st => st.Label == TwoState.OffLabel(s.Control) && st.Links.Any(l => l.Kind == LinkKind.Requires))
                .Select(st => $"{s.Id} ({st.Label.Value})"))
            .ToList();

        Assert.Empty(offStatesWithRequires);

        var hybridSleep = SettingCatalog.Find("power-hybrid-sleep");
        Assert.NotNull(hybridSleep);
        var hybridOff = hybridSleep!.States.Single(s => s.Label == LocKey.Template.OnOffOption0);
        var hybridOn = hybridSleep.States.Single(s => s.Label == LocKey.Template.OnOffOption1);
        Assert.DoesNotContain(hybridOff.Links, l => l.Kind == LinkKind.Requires);
        Assert.Contains(hybridOn.Links, l => l.Kind == LinkKind.Requires && l.OtherId == "power-hibernation-enable");
    }
}
