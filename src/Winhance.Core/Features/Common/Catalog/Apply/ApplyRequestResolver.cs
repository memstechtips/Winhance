using Winhance.Core.Features.Common.Helpers;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Selections;

namespace Winhance.Core.Features.Common.Catalog;

// Total for every request shape production can produce (ResolveTotalityAuditTests proves it). Null only for shapes
// that never reach it in production, and the caller then fails loudly rather than falling back.
public static class ApplyRequestResolver
{
    public static IReadOnlyList<ApplyOp>? Resolve(
        string settingId, bool enable, object? value, bool resetToDefault, WinBuild? build = null,
        IOptionProviderRegistry? options = null)
        => Resolve(settingId, enable, value, resetToDefault, SettingCatalog.All, build, options);

    public static IReadOnlyList<ApplyOp>? Resolve(
        string settingId, bool enable, object? value, bool resetToDefault,
        IReadOnlyList<Setting> catalog, WinBuild? build = null, IOptionProviderRegistry? options = null)
    {
        // Config import normalizes ids before apply (ConfigMigrationService); this covers callers that pass a
        // retired id straight through.
        var canonicalId = SettingIdAliases.Normalize(settingId);
        var setting = catalog.FirstOrDefault(s => s.Id == canonicalId);
        if (setting is null)
            return null; // unpaired (no catalog peer)

        if (setting.IsAnswerFileOnly)
            return null;

        if (setting.Control == ControlKind.TextBox
            && setting.Targets.OfType<DesktopSlideshowTarget>().FirstOrDefault() is { } slideshow)
        {
            // An empty box leaves the slideshow as it is, which is a skip, not a failure. So does a folder on a network
            // share: reaching it would send the user's credentials to the share's host.
            return value switch
            {
                string { Length: > 0 } folder when LocalPath.IsLocal(folder) => new ApplyOp[] { new SlideshowSetOp(slideshow, folder) },
                string => System.Array.Empty<ApplyOp>(),
                _ => null,
            };
        }

        if (setting.Control == ControlKind.KeyedSelection)
        {
            return value is string key
                && options?.For(setting.Options!.Source) is { } provider
                && KeyedOptions.SetFor(setting, key, provider) is { } keyedSet
                ? ApplyPlanBuilder.Build(setting, new SettingState
                {
                    // A machine option has no label key; Build takes the state directly, so this one is never looked up.
                    Label = LocKey.Common.CustomState,
                    Set = keyedSet,
                    Effects = provider.EffectFor(setting, key) is { } nudge ? new[] { nudge } : System.Array.Empty<Effect>(),
                }, build)
                : null;
        }

        // A BARE-state custom detector (states carry NO apply effects) has nothing to build, so it returns null
        // (unreachable in production). A custom-detector setting WHOSE states carry apply effects (system-tray /
        // system-restore / DNS) is allowed through and flows into the reset block / Control switch.
        if (setting.Detector is not null && !setting.States.Any(s => s.Effects.Count > 0))
            return null;

        // Custom-detector RESET routes through the general reset block below: an effects-based detector with a
        // WindowsDefault state (system-restore, and system-tray / DNS whose IsRecommended/IsDefault options carry
        // StateRoles) resolves to Build(WindowsDefault, reset:true). A detector with no WindowsDefault
        // state hits the null return there.
        // (updates-policy-mode is the one custom detector with a WindowsDefault state AND registry targets, but it is
        // special-handled - see InfrastructureServicesExtensions - so it never reaches Resolve; if that registration is ever
        // removed, its reset must get its own Build(reset:true) equivalence proof before relying on this path.)

        // Reset-to-default. A reset differs from a normal apply ONLY in the per-target ResetSet overrides, which
        // live on a WindowsDefault-roled state (the [1,null] Explorer targets DELETE on reset where their normal Set
        // writes 1). So the reset resolution is:
        //   - a setting WITH a WindowsDefault state -> apply that state with reset:true, so its ResetSet kicks in.
        //   - a setting WITHOUT one declares no reset-specific overrides, so its reset IS a normal apply of the
        //     requested default value (the reset dispatcher passes the setting's default). Fall through to the
        //     normal resolution below with reset:true threaded (a no-op today - none of this population carries a
        //     ResetSet - but honest + future-proof).
        //   - a stateless Action has no default STATE to apply (BuildAction runs its one-shot effects, which is NOT
        //     a reset), so a reset is not representable and returns null.
        if (resetToDefault)
        {
            // Build-aware: a merged setting's WindowsDefault role can be OS-divergent (This PC folders default to
            // shown on Win10, hidden on Win11), so resolve the default state for the LIVE build. With no build
            // (build is null - a caller that does not thread it), only an UNCONDITIONAL WindowsDefault matches, so a
            // build-scoped default is invisible and the request falls through.
            var defaultLabel = (build is { } b
                ? setting.States.FirstOrDefault(s => s.HasRole(RoleKind.WindowsDefault, b))
                : setting.States.FirstOrDefault(s => s.HasRole(RoleKind.WindowsDefault)))?.Label;
            if (defaultLabel is { } resetTo)
                return ApplyPlanBuilder.Build(setting, resetTo, build, reset: true);
            if (setting.Control == ControlKind.Action)
                return null; // stateless action: reset not representable
            // else: fall through to the normal apply resolution below (reset:true is threaded via resetToDefault).
        }

        switch (setting.Control)
        {
            case ControlKind.Action:
                return ApplyPlanBuilder.BuildAction(setting);

            case ControlKind.Toggle:
            case ControlKind.CheckBox:
                return BuildForLabel(setting, TwoState.Label(setting.Control, enable), build, resetToDefault);

            case ControlKind.Selection:
                // The selection index maps to the state at that position (States[i].Label is the option label
                // at position i). A detect-only state resolves to an empty plan: theme-wallpaper's Spotlight
                // carries a Set to be detected by, and a config file can hold its index.
                if (value is int index
                    && index >= 0 && index < setting.States.Count)
                {
                    return setting.States[index].IsDetectOnly
                        ? System.Array.Empty<ApplyOp>()
                        : BuildForLabel(setting, setting.States[index].Label, build, resetToDefault);
                }
                // Separate AC/DC powercfg selection (config-import (acIndex,dcIndex) tuple / UI {ACValue,DCValue} index
                // dict): the AC/DC path writes GetValueFromIndex(acIndex) -> AC and GetValueFromIndex(dcIndex)
                // -> DC (asymmetric), which Build(stateLabel) cannot express (it writes one option to BOTH contexts).
                // Route to the dedicated AC/DC builder ONLY when every target is a SEPARATE (AC/DC) PowerCfgTarget and
                // both indices are in range. A powercfg selection's enablement registry is nested INSIDE the
                // PowerCfgTarget (EnablementKey) and applied out-of-band by the existence phase, NOT by this AC/DC
                // write - so a normal enablement-bearing powercfg selection (power-button-action etc.) IS pure here and
                // routes correctly. The All(is PowerCfgTarget { Separate }) guard returns null for a hypothetical
                // future sibling-registry or non-Separate powercfg selection (BuildPowerCfgSelectionAcDc writes only
                // the powercfg target, and the AC/DC write path is itself gated on Separate); every other shape
                // (registry CustomStateValues dict, string) returns null too.
                if (setting.Targets.Count > 0
                    && setting.Targets.All(t => t is PowerCfgTarget { Mode: PowerModeSupport.Separate })
                    && TryReadAcDcIndices(value) is { } acdc
                    && acdc.Ac >= 0 && acdc.Ac < setting.States.Count
                    && acdc.Dc >= 0 && acdc.Dc < setting.States.Count)
                {
                    return ApplyPlanBuilder.BuildPowerCfgSelectionAcDc(setting, acdc.Ac, acdc.Dc);
                }

                // Registry-selection CUSTOM state (config-import CustomStateValues, a Dictionary<string,object> of raw
                // per-ValueName values for a "Custom"/no-option state). Route to BuildRegistryCustomState for a PLAIN
                // registry selection - every target a plain-value RegTarget (no per-NIC/monitor/composite, with a
                // ValueName). This applies the raw per-ValueName registry values ONLY: a per-option PowerShell script
                // is NOT run on a Custom-state import, because a "Custom" state is not one of the named options.
                // The normal option apply (int index) still runs the option's script via the state's Effects; only this raw
                // custom-state re-apply is registry-only.
                if (value is Dictionary<string, object> customValues
                    && setting.Targets.Count > 0
                    && setting.Targets.All(t => t is RegTarget
                        { PerNetworkInterface: false, PerMonitor: false, CompositeStringKey: null, ListItem: null, ValueName: not null })
                    // A Dictionary<string,object?> AC/DC dict is the SAME runtime type as Dictionary<string,object>
                    // (nullable annotations are erased), so require the dict to actually carry one of this
                    // setting's RegTarget ValueNames - an AC/DC dict (ACValue/DCValue keys) does not, and returns null.
                    && setting.Targets.OfType<RegTarget>().Any(r => customValues.ContainsKey(r.ValueName ?? "KeyExists")))
                {
                    return ApplyPlanBuilder.BuildRegistryCustomState(setting, customValues, build);
                }

                // Typed DNS servers: the custom values are keyed by the DNS targets' keys, the way a preset's Set is.
                if (value is Dictionary<string, object> dnsValues && setting.Targets.OfType<DnsTarget>().Any())
                    return ApplyPlanBuilder.BuildDnsCustomState(setting, dnsValues);

                // Script-only CUSTOM state (taskbar-system-tray-icons-11): with no RegTarget
                // there is nothing for the registry route to write, so the setting's CustomStateScripts are the
                // apply. The no-RegTarget guard is the 2026-07-03 rule from the other side: a Custom state on a
                // setting that HAS registry targets writes registry values only and never runs a script.
                if (value is Dictionary<string, object>
                    && setting.CustomStateScripts.Count > 0
                    && !setting.Targets.OfType<RegTarget>().Any())
                {
                    return ApplyPlanBuilder.BuildCustomStateScripts(setting);
                }

                return null; // remaining non-index selection value (string display-name)

            case ControlKind.Slider:
                // The UI quick-set and the recommended applier pass display units in an {ACValue, DCValue}
                // dictionary; config import and the answer file pass the decoded ChoiceValue, which holds system
                // units, so a 90-second timeout is not rounded through whole minutes. The DC battery gate is the
                // writer's, so both contexts are emitted here.
                if (setting.Numeric is null)
                    return null;
                if (!setting.Targets.OfType<PowerCfgTarget>().Any() && setting.Targets.OfType<RegTarget>().Any(t => !t.ReadOnly))
                {
                    int? raw = value switch
                    {
                        ChoiceValue.Number num => num.Value,
                        ChoiceValue.AcDcNumber acDcNum => acDcNum.Ac,
                        Dictionary<string, object?> dict when dict.TryGetValue("Value", out var valRaw) => TryToInt(valRaw),
                        Dictionary<string, object?> dict when dict.TryGetValue("ACValue", out var acValRaw) => TryToInt(acValRaw),
                        _ => TryToInt(value),
                    };
                    if (raw is not { } regInt)
                        return null;
                    return ApplyPlanBuilder.BuildRegistryNumeric(
                        setting, Math.Clamp(regInt, setting.Numeric.Min, setting.Numeric.Max), build);
                }
                if (value is ChoiceValue.AcDcNumber acDc)
                    return ApplyPlanBuilder.BuildPowerCfgSystemValues(setting, new[]
                    {
                        new ContextValue(PowerContext.AC, acDc.Ac),
                        new ContextValue(PowerContext.DC, acDc.Dc),
                    });
                if (value is ChoiceValue.Number number)
                    return ApplyPlanBuilder.BuildPowerCfgSystemValues(setting, new[]
                    {
                        new ContextValue(PowerContext.AC, number.Value),
                        new ContextValue(PowerContext.DC, number.Value),
                    });
                if (value is Dictionary<string, object?> numericDict
                    && numericDict.TryGetValue("ACValue", out var acRaw)
                    && numericDict.TryGetValue("DCValue", out var dcRaw)
                    && TryToInt(acRaw) is { } ac
                    && TryToInt(dcRaw) is { } dc)
                {
                    return ApplyPlanBuilder.BuildPowerCfgNumeric(setting, new[]
                    {
                        new ContextValue(PowerContext.AC, ac),
                        new ContextValue(PowerContext.DC, dc),
                    });
                }
                return null;

            default:
                return null;
        }
    }

    // Config import sends an (int,int) tuple; the UI AC/DC quick-set sends an {ACValue, DCValue} dictionary.
    private static (int Ac, int Dc)? TryReadAcDcIndices(object? value)
    {
        switch (value)
        {
            case ValueTuple<int, int> tuple:
                return (tuple.Item1, tuple.Item2);
            case Dictionary<string, object?> dict
                when dict.TryGetValue("ACValue", out var ac) && dict.TryGetValue("DCValue", out var dc)
                    && TryToInt(ac) is { } acIndex && TryToInt(dc) is { } dcIndex:
                return (acIndex, dcIndex);
            default:
                return null;
        }
    }

    // A JSON-sourced numeric may box as long or double.
    private static int? TryToInt(object? value)
    {
        if (value is null) return null;
        try { return Convert.ToInt32(value); }
        catch { return null; }
    }

    private static IReadOnlyList<ApplyOp>? BuildForLabel(Setting setting, LocKey label, WinBuild? build, bool reset = false)
    {
        if (!setting.States.Any(s => s.Label == label))
            return null;
        return ApplyPlanBuilder.Build(setting, label, build, reset);
    }
}
