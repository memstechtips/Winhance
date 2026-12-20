using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;

namespace Winhance.Core.Features.Common.Services;

public sealed class SettingDependencyService(
    IApplicationModeService applicationModeService,
    ICatalogSettingStateProvider settingStateProvider,
    ICatalogSettingsRegistry catalogSettingsRegistry) : ISettingDependencyService
{
    private sealed record IncomingRequirement(Setting Dependent, LocKey DependentState, Link Link);

    private static readonly HashSet<string> InvolvedIds;
    private static readonly HashSet<(string, string)> RelatedPairs;
    private static readonly Dictionary<string, List<IncomingRequirement>> DependentsByPrerequisite;

    static SettingDependencyService()
    {
        InvolvedIds = new HashSet<string>(StringComparer.Ordinal);
        RelatedPairs = new HashSet<(string, string)>();
        DependentsByPrerequisite = new Dictionary<string, List<IncomingRequirement>>(StringComparer.Ordinal);

        foreach (var setting in SettingCatalog.All)
        {
            foreach (var state in setting.States)
            {
                foreach (var link in state.Links)
                {
                    if (!ShouldShowWarning(setting, link))
                        continue;

                    var otherId = SettingIdAliases.Normalize(link.OtherId);
                    InvolvedIds.Add(setting.Id);
                    InvolvedIds.Add(otherId);
                    RelatedPairs.Add((setting.Id, otherId));
                    RelatedPairs.Add((otherId, setting.Id));

                    if (!DependentsByPrerequisite.TryGetValue(otherId, out var list))
                    {
                        list = new List<IncomingRequirement>();
                        DependentsByPrerequisite[otherId] = list;
                    }
                    list.Add(new IncomingRequirement(setting, state.Label, link));
                }
            }
        }
    }

    // Nesting already shows the dependency. Keep the catalog link for apply and technical details.
    private static bool ShouldShowWarning(Setting setting, Link link) =>
        link.Kind == LinkKind.Requires
        && setting.UiParentId != SettingIdAliases.Normalize(link.OtherId)
        && SettingCatalog.Find(link.OtherId)?.UiParentId != setting.Id;

    public bool HasRequiresInvolvement(string settingId) =>
        !string.IsNullOrEmpty(settingId) && InvolvedIds.Contains(SettingIdAliases.Normalize(settingId));

    public bool AreRelated(string firstSettingId, string secondSettingId)
    {
        if (string.IsNullOrEmpty(firstSettingId) || string.IsNullOrEmpty(secondSettingId))
            return false;

        var first = SettingIdAliases.Normalize(firstSettingId);
        var second = SettingIdAliases.Normalize(secondSettingId);
        return first == second || RelatedPairs.Contains((first, second));
    }

    public async Task<SettingDependencyConflict?> GetConflictAsync(string settingId, LocKey? knownState = null, CatalogScope scope = default)
    {
        if (string.IsNullOrEmpty(settingId))
            return null;

        var id = SettingIdAliases.Normalize(settingId);
        if (!InvolvedIds.Contains(id) || catalogSettingsRegistry.GetById(id, scope) is not { } setting)
            return null;

        bool isBuilder = applicationModeService.Capabilities().AuthorsIntent;
        if (isBuilder && !applicationModeService.IsIncluded(id))
            return null;

        var candidateIds = setting.States
            .SelectMany(s => s.Links)
            .Where(link => ShouldShowWarning(setting, link))
            .Select(l => SettingIdAliases.Normalize(l.OtherId))
            .ToHashSet(StringComparer.Ordinal);

        if (DependentsByPrerequisite.TryGetValue(id, out var incomingList))
        {
            foreach (var req in incomingList)
                candidateIds.Add(req.Dependent.Id);
        }

        var states = new Dictionary<string, LocKey?>(StringComparer.Ordinal);
        ConfigurationItem? ReviewItem(string key) => applicationModeService.CurrentMode == WinhanceMode.ConfigReview
            ? applicationModeService.PendingReviewItem(key) : null;
        if (isBuilder && applicationModeService.GetBuilderEdit(id) is { } selfEdit)
            states[id] = ResolveChoiceLabel(setting, selfEdit.Value);
        else if (ReviewItem(id) is { } own)
            states[id] = ConfigRequirements.LabelOf(setting, own);
        else if (knownState is { } ks)
            states[id] = ks;
        else
            candidateIds.Add(id);

        var toDetect = new List<Setting>();
        foreach (var candidateId in candidateIds)
        {
            if (isBuilder && !applicationModeService.IsIncluded(candidateId))
                continue;

            if (catalogSettingsRegistry.GetById(candidateId, scope) is not { } candidate)
                continue;

            if (isBuilder && applicationModeService.GetBuilderEdit(candidateId) is { } edit)
                states[candidateId] = ResolveChoiceLabel(candidate, edit.Value);
            else if (ReviewItem(candidateId) is { } other)
                states[candidateId] = ConfigRequirements.LabelOf(candidate, other);
            else
                toDetect.Add(candidate);
        }

        if (toDetect.Count > 0)
        {
            var detected = await settingStateProvider.GetStatesAsync(toDetect).ConfigureAwait(false);
            foreach (var item in toDetect)
            {
                if (detected.TryGetValue(item.Id, out var result))
                    states[item.Id] = ResolveDetectedLabel(item, result);
            }
        }

        if (!states.TryGetValue(id, out var selfLabel) || selfLabel is null)
            return null;

        var selfState = setting.States.FirstOrDefault(s => s.Label == selfLabel);
        if (selfState is not null)
        {
            foreach (var link in selfState.Links)
            {
                if (!ShouldShowWarning(setting, link))
                    continue;

                var otherId = SettingIdAliases.Normalize(link.OtherId);
                if (states.TryGetValue(otherId, out var otherLabel) && otherLabel is not null && otherLabel != link.RequiredState)
                    return new SettingDependencyConflict(otherId, link.RequiredState, IsDependentSide: true);
            }
        }

        if (incomingList is not null)
        {
            foreach (var req in incomingList)
            {
                if (states.TryGetValue(req.Dependent.Id, out var depLabel)
                    && depLabel == req.DependentState
                    && selfLabel != req.Link.RequiredState)
                {
                    return new SettingDependencyConflict(req.Dependent.Id, req.Link.RequiredState, IsDependentSide: false);
                }
            }
        }

        return null;
    }

    public async Task RecordRelatedEditsAsync(SettingChoice edit, CatalogScope scope, WinBuild build)
    {
        if (!applicationModeService.Capabilities().AuthorsIntent
            || catalogSettingsRegistry.GetById(edit.SettingId, scope) is not { } setting
            || ResolveChoiceLabel(setting, edit.Value) is not { } label)
            return;

        var plan = RelationshipPlan.For(setting, label, id => catalogSettingsRegistry.GetById(id, scope) is not null,
            applicationModeService.IsIncluded);
        if (plan.Reads.Count == 0)
            return;

        // A file needs its prerequisites even when this PC already satisfies them. Only reverse
        // sync and cascade need live readings, and an authored value always wins over a reading.
        var required = plan.RequiredIds;
        var missing = plan.Reads.Where(s => s.Id != setting.Id && !required.Contains(s.Id)
            && applicationModeService.IsIncluded(s.Id) && applicationModeService.GetBuilderEdit(s.Id) is null).ToList();
        var states = missing.Count > 0 ? await settingStateProvider.GetStatesAsync(missing) : [];

        // A delayed read must not write into a new session or over a more recent click.
        if (!applicationModeService.Capabilities().AuthorsIntent
            || !ReferenceEquals(applicationModeService.GetBuilderEdit(setting.Id), edit)
            || !applicationModeService.IsIncluded(setting.Id))
            return;

        LocKey? Current(string id)
        {
            if (!applicationModeService.IsIncluded(id) || catalogSettingsRegistry.GetById(id, scope) is not { } other)
                return null;
            if (applicationModeService.GetBuilderEdit(id) is { } authored)
                return ResolveChoiceLabel(other, authored.Value);
            return states.TryGetValue(id, out var result) ? ResolveDetectedLabel(other, result) : null;
        }

        foreach (var action in plan.Resolve(Current, scope.TargetBuild ?? build))
        {
            if (catalogSettingsRegistry.GetById(action.SettingId, scope) is not { } target
                || ChoiceFor(target, action.StateLabel) is not { } choice)
                continue;

            if (required.Contains(target.Id))
                applicationModeService.SetIncluded(target.Id, true);
            if (applicationModeService.IsIncluded(target.Id))
                applicationModeService.RecordBuilderEdit(new SettingChoice(target.Id, choice));
        }
    }

    internal static ChoiceValue? ChoiceFor(Setting setting, LocKey label)
    {
        for (int i = 0; i < setting.States.Count; i++)
        {
            // A master with mixed children needs its neutral detect-only choice. Applying that
            // index writes nothing, whereas leaving its previous preset would overwrite the children.
            if (setting.States[i].Label != label)
                continue;
            if (TwoState.Is(setting.Control))
                return ChoiceValue.TwoState(setting.Control, label == TwoState.OnLabel(setting.Control));
            if (setting.Control == ControlKind.Selection)
                return setting.Contexts.Contains(PowerContext.DC) ? new ChoiceValue.AcDcOption(i, i) : new ChoiceValue.Option(i);
        }
        return null;
    }

    // Builder can target another PC. Live imports and review pass the machine's battery capability.
    internal static LocKey? ResolveChoiceLabel(Setting setting, ChoiceValue value, bool hasBattery = true) => value switch
    {
        ChoiceValue.Toggle toggle => TwoState.Label(ControlKind.Toggle, toggle.On),
        ChoiceValue.CheckBox box => TwoState.Label(ControlKind.CheckBox, box.Checked),
        ChoiceValue.Option option when option.Index >= 0 && option.Index < setting.States.Count
            => setting.States[option.Index].Label,
        ChoiceValue.AcDcOption acDc => ResolveAcDcLabel(setting, acDc.AcIndex, hasBattery ? acDc.DcIndex : -1, includeNested: true),
        _ => null,
    };

    public static LocKey? ResolveAcDcLabel(Setting setting, int acIndex, int dcIndex, bool includeNested = false)
    {
        if (acIndex >= 0 && acIndex < setting.States.Count && setting.States[acIndex].Links.Any(link => includeNested || ShouldShowWarning(setting, link)))
            return setting.States[acIndex].Label;
        if (dcIndex >= 0 && dcIndex < setting.States.Count && setting.States[dcIndex].Links.Any(link => includeNested || ShouldShowWarning(setting, link)))
            return setting.States[dcIndex].Label;
        return acIndex >= 0 && acIndex < setting.States.Count ? setting.States[acIndex].Label : null;
    }

    public static LocKey? ResolveDetectedLabel(Setting setting, SettingStateResult result, bool hasBattery = true)
    {
        if (!result.Success || result.Outcome != SettingDetectionOutcome.Resolved)
            return null;

        if (setting.Control == ControlKind.Selection && result.AcValue is not null && setting.Contexts.Contains(PowerContext.DC))
            return ResolveAcDcLabel(setting, PowerCfgValues.OptionIndex(setting, result.AcValue) ?? -1,
                hasBattery ? PowerCfgValues.OptionIndex(setting, result.DcValue) ?? -1 : -1, includeNested: true);

        return setting.Control switch
        {
            ControlKind.Toggle or ControlKind.CheckBox => TwoState.Label(setting.Control, result.IsEnabled),
            ControlKind.Selection when result.CurrentValue is int index && index >= 0 && index < setting.States.Count
                => setting.States[index].Label,
            _ => null,
        };
    }
}
