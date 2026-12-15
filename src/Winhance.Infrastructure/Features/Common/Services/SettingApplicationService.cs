using System.Diagnostics;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Events;
using Winhance.Core.Features.Common.Events.Settings;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;
using Winhance.Core.Features.Common.TechnicalDetails;
using Winhance.Infrastructure.Features.Common.Helpers;

namespace Winhance.Infrastructure.Features.Common.Services;

internal class SettingApplicationService(
    ICatalogSettingsRegistry settingsRegistry,
    ISpecialSettingHandlerRegistry specialHandlerRegistry,
    ILogService logService,
    IEventBus eventBus,
    IRecommendedSettingsApplier recommendedSettingsApplier,
    IProcessRestartManager processRestartManager,
    IChangeHistoryService changeHistory,
    ILocalizationService localizationService,
    IHardwareDetectionService hardwareDetectionService,
    IStateWriter stateWriter,
    IAsyncEffectRunner asyncEffectRunner,
    IWindowsVersionService windowsVersionService,
    ICatalogDetectionService catalogDetection,
    ICatalogSettingStateProvider settingStateProvider,
    IPowerSettingsQueryService powerSettingsQueryService,
    IConfigImportState configImportState,
    IOptionProviderRegistry optionProviders) : ISettingApplicationService
{
    private const int SummaryKeyLimit = 120;

    private WinBuild CurrentBuild()
        => new(windowsVersionService.GetWindowsBuildNumber(), windowsVersionService.GetWindowsBuildRevision());

    private async Task<OperationResult> ApplyOperationsAsync(Setting setting, bool enable, object? value, bool resetToDefault)
    {
        // Live build filters Target.AppliesTo so OS-split settings do not apply both Windows 10 and 11 targets.
        var plan = ApplyRequestResolver.Resolve(setting.Id, enable, value, resetToDefault, CurrentBuild(), optionProviders);
        if (plan is null)
        {
            // A keyed selection's null plan is reachable in production: a config from another PC can name a culture,
            // region or time zone this machine's option list will not write.
            if (setting.Control == ControlKind.KeyedSelection && value is string keyedOption)
            {
                var unavailable = localizationService.GetString("Setting_KeyedOption_NotApplied", ForSummary(keyedOption));
                logService.Log(LogLevel.Warning, unavailable);

                // Only an import drains that queue, so reporting outside one would surface in the NEXT import's summary.
                if (configImportState.IsActive)
                    configImportState.ReportNotApplied($"{localizationService.SettingName(setting)}: {unavailable}");

                return OperationResult.Failed(unavailable);
            }

            // Resolve is total for every other reachable request shape, so a null here is an unaudited one.
            var nullPlanMessage = $"No apply plan resolved for '{setting.Id}' (enable={enable}, resetToDefault={resetToDefault}) - unaudited request shape";
            logService.Log(LogLevel.Warning, nullPlanMessage);
            return OperationResult.Failed(nullPlanMessage);
        }

        var applyPlan = ApplyPlan.From(plan);
        var result = ApplyExecutor.Execute(applyPlan, stateWriter);

        // Awaited before the restarts below, so a script's writes are in place when Explorer restarts.
        var deferredFailures = await asyncEffectRunner.RunAllAsync(applyPlan.AsyncEffects).ConfigureAwait(false);

        // The apply engine performs no process/service restarts, so run them here explicitly - so a setting
        // that restarts Explorer/a service on apply still takes visual effect. This respects an active
        // SuppressRestarts scope (the applyRecommended-Action branch), so it does not double-restart. A setting whose
        // every write was refused changed nothing, so it asks for no restart either.
        if (result.Failed + deferredFailures.Count < applyPlan.Total)
            await processRestartManager.HandleProcessAndServiceRestartsAsync(setting).ConfigureAwait(false);

        if (result.AllSucceeded && deferredFailures.Count == 0)
            return OperationResult.Succeeded();

        var allFailures = deferredFailures.Count == 0
            ? result.Failures
            : result.Failures.Concat(deferredFailures).ToList();
        var message = $"{result.Failed + deferredFailures.Count}/{applyPlan.Total} apply operation(s) failed for '{setting.Id}': {string.Join("; ", allFailures)}";
        logService.Log(LogLevel.Warning, message);
        return OperationResult.Failed(message);
    }

    // An option key comes from a config file, so it is unbounded and can carry line breaks that would forge extra
    // lines in the plain-text import summary.
    private static string ForSummary(string key)
    {
        var flat = key.ReplaceLineEndings(" ");
        return flat.Length <= SummaryKeyLimit ? flat : flat[..SummaryKeyLimit];
    }

    public async Task<OperationResult> ApplySettingAsync(ApplySettingRequest request)
    {
        var applyStopwatch = Stopwatch.StartNew();
        var valueDisplay = request.Value is Dictionary<string, object?> dict
            ? $"Dictionary[{string.Join(", ", dict.Select(kv => $"{kv.Key}:{kv.Value}"))}]"
            : request.Value?.ToString() ?? "null";

        logService.Log(LogLevel.Info, $"Applying setting '{request.SettingId}' - Enable: {request.Enable}, Value: {valueDisplay}");

        var setting = settingsRegistry.GetById(request.SettingId)
            ?? throw new ArgumentException($"Setting '{request.SettingId}' not found in registry");
        var settingId = setting.Id;

        // Capture pre-apply display before follow-on applies run; unknown battery renders both AC and DC.
        string? beforeDisplay = null;
        IReadOnlyList<DynamicOption>? keyedOptions = null;
        if (setting.Control != ControlKind.Action)
        {
            var hasBattery = hardwareDetectionService.HasBattery() ?? true;
            try
            {
                var state = request.BeforeState;
                if (state is null)
                {
                    var states = await settingStateProvider.GetStatesAsync(new[] { setting }).ConfigureAwait(false);
                    states.TryGetValue(settingId, out state);
                }

                if (state is { Success: true })
                {
                    beforeDisplay = FormatBeforeDisplay(setting, state, hasBattery);
                    keyedOptions = state.DynamicOptions;
                }
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Debug, $"Change-history before-state read failed for '{settingId}': {ex.Message}");
            }
        }

        // Check plan existence before applying so recommended values are stamped only when first created.
        bool winhancePlanIsNew = false;
        if (settingId == "power-plan-selection" && IsWinhancePowerPlanValue(request.Value))
        {
            var existingPlans = await powerSettingsQueryService.GetAvailablePowerPlansAsync().ConfigureAwait(false);
            winhancePlanIsNew = !existingPlans.Any(p => PowerPlanCatalog.IsWinhancePowerPlan(p.Guid));
        }

        var specialHandler = specialHandlerRegistry.TryGet(settingId);
        if (specialHandler != null
            && await specialHandler.TryApplySpecialSettingAsync(settingId, request.Value!, this).ConfigureAwait(false))
        {
            await processRestartManager.HandleProcessAndServiceRestartsAsync(setting).ConfigureAwait(false);

            eventBus.Publish(new SettingAppliedEvent(settingId, request.Enable, request.Value));
            logService.Log(LogLevel.Info, $"Successfully applied setting '{settingId}' via special handler in {applyStopwatch.ElapsedMilliseconds}ms");

            LogChangeHistory(setting, settingId, request.Enable, request.Value, beforeDisplay, keyedOptions);
            return OperationResult.Succeeded();
        }

        bool recommendedAppliedInline = request.ApplyRecommended && setting.Control == ControlKind.Action;

        OperationResult operationResult;
        using (processRestartManager.CoalesceBroadcasts())
        {
            if (recommendedAppliedInline)
            {
                var toRestart = new List<Setting>();
                using (processRestartManager.SuppressRestarts())
                {
                    operationResult = await ApplyOperationsAsync(setting, request.Enable, request.Value, request.ResetToDefault).ConfigureAwait(false);
                    toRestart.Add(setting);

                    var recApplied = await recommendedSettingsApplier
                        .ApplyRecommendedForFeatureAsync(settingId, this).ConfigureAwait(false);
                    toRestart.AddRange(recApplied);
                }
                await processRestartManager.FlushCoalescedRestartsAsync(toRestart).ConfigureAwait(false);
            }
            else
            {
                operationResult = await ApplyOperationsAsync(setting, request.Enable, request.Value, request.ResetToDefault).ConfigureAwait(false);
            }

            if (!request.SkipValuePrerequisites)
            {
                var targetLabel = ResolveTargetLabel(setting, request.Enable, request.Value, request.ResetToDefault, CurrentBuild());
                await ApplyCatalogRelationshipsAsync(setting, targetLabel).ConfigureAwait(false);
            }
        }

        // Always notify listeners even on partial failure so UI re-reads actual state.
        eventBus.Publish(new SettingAppliedEvent(settingId, request.Enable, request.Value));

        if (settingId == "power-plan-selection"
            && operationResult.Success
            && winhancePlanIsNew
            && IsWinhancePowerPlanValue(request.Value)
            && !(configImportState.IsActive && configImportState.ImportSuppliesPowerValues))
        {
            await recommendedSettingsApplier
                .ApplyRecommendedSettingsForFeatureAsync("power-plan-selection", this).ConfigureAwait(false);
        }

        // Settings without a special handler use ConfirmCheckbox on import to apply the feature's recommended settings.
        if (specialHandler is null && request.CheckboxResult && !recommendedAppliedInline && operationResult.Success)
        {
            try
            {
                await ApplyRecommendedSettingsForFeatureAsync(settingId).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Warning, $"Failed to apply some recommended settings for '{settingId}' after its confirmation checkbox: {ex.Message}");
            }
        }

        if (!operationResult.Success)
        {
            logService.Log(LogLevel.Warning, $"Setting '{settingId}' partially failed: {operationResult.ErrorMessage}");
            return operationResult;
        }

        logService.Log(LogLevel.Info, $"Successfully applied setting '{settingId}' in {applyStopwatch.ElapsedMilliseconds}ms");
        LogChangeHistory(setting, settingId, request.Enable, request.Value, beforeDisplay, keyedOptions);
        return OperationResult.Succeeded();
    }

    public Task ApplyRecommendedSettingsForFeatureAsync(string settingId) =>
        recommendedSettingsApplier.ApplyRecommendedSettingsForFeatureAsync(settingId, this);

    private static bool IsWinhancePowerPlanValue(object? value) =>
        value is string guid && PowerPlanCatalog.IsWinhancePowerPlan(guid);

    // Null when the label cannot be derived (non-index selection value, no WindowsDefault state), so the caller
    // skips relationship resolution rather than guessing.
    private static LocKey? ResolveTargetLabel(Setting setting, bool enable, object? value, bool resetToDefault, WinBuild build)
    {
        if (resetToDefault)
            // Build-aware so a merged setting's OS-divergent WindowsDefault resolves for the live OS (see ApplyRequestResolver).
            return setting.States.FirstOrDefault(s => s.HasRole(RoleKind.WindowsDefault, build))?.Label;

        if (TwoState.Is(setting.Control))
            return TwoState.Label(setting.Control, enable);

        // Option index maps directly to States order; non-index selection values return null.
        if (value is int idx && idx >= 0 && idx < setting.States.Count)
            return setting.States[idx].Label;

        return null;
    }

    // Each follow-on is applied as a LEAF (SkipValuePrerequisites = true) so it triggers no further cascade; a
    // shared visited set + self-skip prevents loops.
    private async Task ApplyCatalogRelationshipsAsync(Setting setting, LocKey? targetLabel)
    {
        if (targetLabel is not { } target) return;

        var targetState = setting.States.FirstOrDefault(st => st.Label == target);

        // Scope detection strictly to the in-scope catalog superset reachable by Forward, ReverseSync, or ReverseCascade.
        var syncParents = SettingCatalog.All
            .Where(p => p.States.Any(st => st.Controls?.ContainsKey(setting.Id) == true)
                && settingsRegistry.GetById(p.Id) is not null)
            .ToList();

        var cascadeDependents = SettingCatalog.All
            .Where(d => d.States.Any(st => st.Links.Any(l =>
                l.Kind == LinkKind.Requires && l.OtherId == setting.Id && l.ReverseCascade))
                && settingsRegistry.GetById(d.Id) is not null)
            .ToList();

        bool forwardPossible = targetState is not null
            && (targetState.Links.Any(l => settingsRegistry.GetById(l.OtherId) is not null)
                || (targetState.Controls is { Count: > 0 } && targetState.Controls.Keys.Any(k => settingsRegistry.GetById(k) is not null)));

        if (!forwardPossible && syncParents.Count == 0 && cascadeDependents.Count == 0)
        {
            logService.Log(LogLevel.Debug,
                $"Relationship scope for '{setting.Id}': 0 related settings - detection skipped");
            return;
        }

        var scopeIds = new HashSet<string>(StringComparer.Ordinal) { setting.Id };
        if (targetState is not null)
        {
            foreach (var link in targetState.Links)
                if (link.Kind == LinkKind.Requires && settingsRegistry.GetById(link.OtherId) is not null)
                    scopeIds.Add(link.OtherId);
        }
        foreach (var parent in syncParents)
        {
            scopeIds.Add(parent.Id);
            foreach (var state in parent.States)
                if (state.Controls is { } controls)
                    foreach (var childId in controls.Keys)
                        scopeIds.Add(childId);
        }
        foreach (var dependent in cascadeDependents)
            scopeIds.Add(dependent.Id);

        var scope = SettingCatalog.All.Where(st => scopeIds.Contains(st.Id)).ToList();

        Dictionary<string, CatalogDetectionResult> detected;
        var detectStopwatch = Stopwatch.StartNew();
        try
        {
            detected = await catalogDetection.DetectAsync(scope).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Warning, $"Catalog relationship detection failed for '{setting.Id}' after {detectStopwatch.ElapsedMilliseconds}ms: {ex.Message}");
            return;
        }

        logService.Log(LogLevel.Debug,
            $"Relationship scope for '{setting.Id}': {scope.Count} related settings, detected in {detectStopwatch.ElapsedMilliseconds}ms");

        LocKey? currentStateOf(string id) =>
            detected != null && detected.TryGetValue(id, out var r) && r.StateLabel is { } label
                ? SettingCatalog.Find(id)?.States.FirstOrDefault(st => st.Label.Value == label)?.Label
                : null;
        var fwd = RelationshipResolver.ResolveForward(setting, target, currentStateOf);
        var sync = RelationshipResolver.ResolveReverseSync(setting.Id, syncParents, currentStateOf);
        var cascade = RelationshipResolver.ResolveReverseCascade(setting.Id, target, cascadeDependents, currentStateOf, CurrentBuild());

        // Self-skip + visited loop guard. Seed with the setting being applied so a relationship pointing back at
        // it is never re-applied.
        var visited = new HashSet<string> { setting.Id };

        foreach (var action in fwd.Concat(sync).Concat(cascade))
        {
            if (!visited.Add(action.SettingId))
                continue;

            var request = ToRequest(action.SettingId, action.StateLabel, action.IsReset);
            if (request is null)
                continue; // label not representable on the target setting - logged inside ToRequest

            try
            {
                await ApplySettingAsync(request).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Warning, $"Relationship apply of '{action.SettingId}' (-> {action.StateLabel}) for '{setting.Id}' failed: {ex.Message}");
            }
        }
    }

    // A follow-on is always a LEAF. Null (logged) when the target is missing or has no state with that label - a bad
    // relationship is skipped, never thrown. State index == ComboBox option index by construction.
    private ApplySettingRequest? ToRequest(string targetId, LocKey label, bool isReset)
    {
        var target = settingsRegistry.GetById(targetId);
        if (target is null)
        {
            logService.Log(LogLevel.Debug, $"Relationship target '{targetId}' is outside this machine's scope - skipping");
            return null;
        }

        if (TwoState.Is(target.Control))
        {
            return new ApplySettingRequest { SettingId = targetId, Enable = label == TwoState.OnLabel(target.Control), Value = null, SkipValuePrerequisites = true, ResetToDefault = isReset };
        }

        // Selection: the option index is the index of the state whose Label matches (states are authored
        // one-per-option in option order).
        int index = -1;
        for (int i = 0; i < target.States.Count; i++)
        {
            if (target.States[i].Label == label)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            logService.Log(LogLevel.Warning, $"Relationship target '{targetId}' has no state labelled '{label}' - skipping");
            return null;
        }

        return new ApplySettingRequest { SettingId = targetId, Enable = true, Value = index, SkipValuePrerequisites = true, ResetToDefault = isReset };
    }

    private void LogChangeHistory(Setting setting, string settingId, bool enable, object? value, string? beforeDisplay, IReadOnlyList<DynamicOption>? keyedOptions)
    {
        try
        {
            var name = localizationService.SettingName(setting);
            var group = ResolveLocalizedGroup(setting.Display.GroupName);

            if (setting.Control == ControlKind.Action)
            {
                changeHistory.LogSettingAction(name, group);
                return;
            }

            // Same read as the before-capture block above. The service caches, so before and after
            // cannot disagree; unknown renders both components.
            var hasBattery = hardwareDetectionService.HasBattery() ?? true;
            var after = FormatStateDisplay(setting, enable, value, hasBattery, keyedOptions);
            var before = beforeDisplay ?? localizationService.GetStringOrDefault(LocKey.Common.CustomState.Value, "?");
            if (before == after)
                return; // not a change — no receipt entry

            changeHistory.LogSettingChange(name, group, before, after);
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Warning, $"Change-history logging failed for '{settingId}': {ex.Message}");
        }
    }

    private string GetOptionLabel(Setting setting, int index)
    {
        if (index < 0 || index >= setting.States.Count)
            return localizationService.GetStringOrDefault(LocKey.Common.CustomState.Value, "Custom");

        var label = setting.States[index].Label;
        return localizationService.GetStringOrDefault(label.Value, label.Value);
    }

    // A JSON-sourced numeric may box as long or double.
    private static int? TryToInt(object? value)
    {
        if (value == null) return null;
        try { return Convert.ToInt32(value); }
        catch { return null; }
    }

    internal string FormatStateDisplay(Setting setting, bool enable, object? value, bool hasBattery, IReadOnlyList<DynamicOption>? options = null)
    {
        switch (setting.Control)
        {
            case ControlKind.KeyedSelection:
                return value is string key
                    ? options?.FirstOrDefault(option => option.Value == key)?.Label ?? key
                    : localizationService.GetStringOrDefault(LocKey.Common.CustomState.Value, "?");

            case ControlKind.Selection:
                // UI / recommended path: a single selected option index.
                if (value is int index)
                    return GetOptionLabel(setting, index);

                // Config-import path: AC/DC option indices arrive as a (acIndex, dcIndex) tuple.
                if (value is ValueTuple<int, int> acdcTuple)
                    return ComposeAcDc(GetOptionLabel(setting, acdcTuple.Item1), GetOptionLabel(setting, acdcTuple.Item2), hasBattery);

                if (value is Dictionary<string, object?> dict)
                {
                    // Separate AC/DC option indices (UI quick-set path). JSON sources may box these
                    // as long/double, so coerce defensively.
                    if (dict.TryGetValue("ACValue", out var acRaw) && dict.TryGetValue("DCValue", out var dcRaw))
                    {
                        var acInt = TryToInt(acRaw);
                        var dcInt = TryToInt(dcRaw);
                        if (acInt.HasValue && dcInt.HasValue)
                            return ComposeAcDc(GetOptionLabel(setting, acInt.Value), GetOptionLabel(setting, dcInt.Value), hasBattery);
                    }

                    return string.Join(", ", dict.Select(kv => $"{kv.Key}={kv.Value}"));
                }
                return value?.ToString() ?? localizationService.GetStringOrDefault(LocKey.Common.CustomState.Value, "?");

            case ControlKind.Slider:
                bool isPowerCfg = setting.Targets.OfType<PowerCfgTarget>().Any();
                if (!isPowerCfg)
                {
                    int? plainVal = value switch
                    {
                        ChoiceValue.Number single => single.Value,
                        int i => i,
                        _ => null,
                    };
                    if (plainVal is { } pv)
                    {
                        var localizedUnit = LocalizeUnit(setting.Numeric?.Units);
                        return string.IsNullOrEmpty(localizedUnit) ? pv.ToString() : $"{pv} {localizedUnit}";
                    }
                }
                // UI/recommended dictionaries carry display units; ChoiceValue carries system units.
                (int Ac, int Dc)? systemValues = value switch
                {
                    ChoiceValue.AcDcNumber pair => (pair.Ac, pair.Dc),
                    ChoiceValue.Number single => (single.Value, single.Value),
                    _ => null,
                };
                if (systemValues is { } system)
                {
                    var choiceUnits = RecommendedSettingsResolver.GetPowerCfgDisplayUnits(setting);
                    return FormatPowerNumeric(choiceUnits, PowerCfgValues.ToDisplay(system.Ac, choiceUnits),
                        PowerCfgValues.ToDisplay(system.Dc, choiceUnits), hasBattery);
                }
                if (value is Dictionary<string, object?> acdcNum
                    && acdcNum.TryGetValue("ACValue", out var acNum)
                    && acdcNum.TryGetValue("DCValue", out var dcNum))
                {
                    return isPowerCfg
                        ? FormatPowerNumeric(RecommendedSettingsResolver.GetPowerCfgDisplayUnits(setting), acNum, dcNum, hasBattery)
                        : ComposeAcDc(acNum?.ToString() ?? "", dcNum?.ToString() ?? "", hasBattery);
                }
                return value?.ToString() ?? localizationService.GetStringOrDefault(LocKey.Common.CustomState.Value, "?");

            case ControlKind.CheckBox:
                return localizationService.GetString(
                    enable ? TechnicalDetailKeys.Checked : TechnicalDetailKeys.Unchecked);

            default: // Toggle (CheckBox has its own arm; Action is handled in LogChangeHistory before this is reached)
                return localizationService.GetString(
                    enable ? LocKey.Common.Enabled.Value : LocKey.Common.Disabled.Value);
        }
    }

    // Convert system PowerCfg AC/DC values to display format matching FormatStateDisplay for no-op diffing.
    internal string FormatBeforeDisplay(Setting setting, SettingStateResult state, bool hasBattery)
    {
        int? acInt = state.AcValue;
        int? dcInt = state.DcValue;

        if (setting.Control == ControlKind.Slider
            && setting.Targets.OfType<PowerCfgTarget>().Any()
            && acInt.HasValue && dcInt.HasValue)
        {
            var units = RecommendedSettingsResolver.GetPowerCfgDisplayUnits(setting);
            var ac = PowerCfgValues.ToDisplay(acInt.Value, units);
            var dc = PowerCfgValues.ToDisplay(dcInt.Value, units);
            return FormatPowerNumeric(units, ac, dc, hasBattery);
        }

        if (setting.Control == ControlKind.Selection
            && setting.Targets.OfType<PowerCfgTarget>().Any()
            && acInt.HasValue && dcInt.HasValue)
        {
            // Out-of-range -1 renders localized "Custom" instead of indexing Options with a raw PowerCfg code.
            var acIdx = PowerCfgValues.OptionIndex(setting, acInt.Value) ?? -1;
            var dcIdx = PowerCfgValues.OptionIndex(setting, dcInt.Value) ?? -1;
            return ComposeAcDc(GetOptionLabel(setting, acIdx), GetOptionLabel(setting, dcIdx), hasBattery);
        }

        // A keyed setting's CurrentValue is an index placeholder; the key it reads arrives as DynamicSelection.
        if (setting.Control == ControlKind.KeyedSelection)
            return FormatStateDisplay(setting, state.IsEnabled, state.DynamicSelection, hasBattery, state.DynamicOptions);

        return FormatStateDisplay(setting, state.IsEnabled, state.CurrentValue, hasBattery);
    }

    // On battery-less machines only AC is shown - the DC half is never written by PowerCfgApplier there, so
    // rendering it would be a phantom.
    private static string ComposeAcDc(string ac, string dc, bool hasBattery) =>
        hasBattery ? $"AC: {ac}, DC: {dc}" : $"AC: {ac}";

    private string FormatPowerNumeric(string? units, object? ac, object? dc, bool hasBattery)
    {
        var localizedUnit = LocalizeUnit(units);
        if (string.IsNullOrEmpty(localizedUnit))
            return ComposeAcDc(ac?.ToString() ?? "", dc?.ToString() ?? "", hasBattery);
        return ComposeAcDc($"{ac} {localizedUnit}", $"{dc} {localizedUnit}", hasBattery);
    }

    private string? LocalizeUnit(string? units)
    {
        if (string.IsNullOrEmpty(units)) return null;
        var key = units switch
        {
            "Minutes"      => "Common_Unit_Minutes",
            "Milliseconds" => "Common_Unit_Milliseconds",
            _              => null,
        };
        return key != null ? localizationService.GetStringOrDefault(key, units) : units;
    }

    private string? ResolveLocalizedGroup(LocKey? groupName) =>
        groupName is { } key ? localizationService.GetStringOrDefault(key.Value, key.Value) : null;

}
