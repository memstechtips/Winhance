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
                string => [],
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
                    Effects = provider.EffectFor(setting, key) is { } nudge ? [nudge] : [],
                }, build)
                : null;
        }

        // Only detectors with per-state effects (system-tray, system-restore, DNS) flow through Resolve.
        if (setting.Detector is not null && !setting.States.Any(s => s.Effects.Count > 0))
            return null;

        if (resetToDefault)
        {
            // Build-aware so OS-divergent WindowsDefault roles pick the right state on the live build.
            var defaultLabel = (build is { } b
                ? setting.States.FirstOrDefault(s => s.HasRole(RoleKind.WindowsDefault, b))
                : setting.States.FirstOrDefault(s => s.HasRole(RoleKind.WindowsDefault)))?.Label;
            if (defaultLabel is { } resetTo)
                return ApplyPlanBuilder.Build(setting, resetTo, build, reset: true);
            if (setting.Control == ControlKind.Action)
                return null;
        }

        switch (setting.Control)
        {
            case ControlKind.Action:
                return ApplyPlanBuilder.BuildAction(setting);

            case ControlKind.Toggle:
            case ControlKind.CheckBox:
                return BuildForLabel(setting, TwoState.Label(setting.Control, enable), build, resetToDefault);

            case ControlKind.Selection:
                if (value is int index && index >= 0 && index < setting.States.Count)
                {
                    return setting.States[index].IsDetectOnly
                        ? []
                        : BuildForLabel(setting, setting.States[index].Label, build, resetToDefault);
                }
                // Asymmetric AC/DC powercfg index pair (tuple from config import, dict from UI).
                if (setting.Targets.Count > 0
                    && setting.Targets.All(t => t is PowerCfgTarget { Mode: PowerModeSupport.Separate })
                    && TryReadAcDcIndices(value) is { } acdc
                    && acdc.Ac >= 0 && acdc.Ac < setting.States.Count
                    && acdc.Dc >= 0 && acdc.Dc < setting.States.Count)
                {
                    return ApplyPlanBuilder.BuildPowerCfgSelectionAcDc(setting, acdc.Ac, acdc.Dc);
                }
                if (value is Dictionary<string, object> customValues)
                {
                    // Plain registry custom values (must carry a target ValueName so AC/DC dicts don't match).
                    if (setting.Targets.Count > 0
                        && setting.Targets.All(t => t is RegTarget
                            { PerNetworkInterface: false, PerMonitor: false, CompositeStringKey: null, ListItem: null, ValueName: not null })
                        && setting.Targets.OfType<RegTarget>().Any(r => customValues.ContainsKey(r.ValueName ?? "KeyExists")))
                        return ApplyPlanBuilder.BuildRegistryCustomState(setting, customValues, build);
                    if (setting.Targets.OfType<DnsTarget>().Any())
                        return ApplyPlanBuilder.BuildDnsCustomState(setting, customValues);
                    // Script-only custom state runs only when no RegTarget exists (registry custom states never run scripts).
                    if (setting.CustomStateScripts.Count > 0 && !setting.Targets.OfType<RegTarget>().Any())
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
                return value switch
                {
                    ChoiceValue.AcDcNumber acDc => ApplyPlanBuilder.BuildPowerCfgSystemValues(setting,
                        [new(PowerContext.AC, acDc.Ac), new(PowerContext.DC, acDc.Dc)]),
                    ChoiceValue.Number number => ApplyPlanBuilder.BuildPowerCfgSystemValues(setting,
                        [new(PowerContext.AC, number.Value), new(PowerContext.DC, number.Value)]),
                    Dictionary<string, object?> numericDict
                        when numericDict.TryGetValue("ACValue", out var acRaw) && numericDict.TryGetValue("DCValue", out var dcRaw)
                        && TryToInt(acRaw) is { } ac && TryToInt(dcRaw) is { } dc =>
                        ApplyPlanBuilder.BuildPowerCfgNumeric(setting, [new(PowerContext.AC, ac), new(PowerContext.DC, dc)]),
                    _ => null,
                };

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
