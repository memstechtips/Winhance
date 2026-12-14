using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;

namespace Winhance.Core.Features.Common.Services;

public sealed class SettingDependencyService : ISettingDependencyService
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
                    if (link.Kind != LinkKind.Requires)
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

    private readonly IApplicationModeService _applicationModeService;
    private readonly ICatalogSettingStateProvider _settingStateProvider;

    public SettingDependencyService(
        IApplicationModeService applicationModeService,
        ICatalogSettingStateProvider settingStateProvider)
    {
        _applicationModeService = applicationModeService;
        _settingStateProvider = settingStateProvider;
    }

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

    public async Task<SettingDependencyConflict?> GetConflictAsync(string settingId, LocKey? knownState = null)
    {
        if (string.IsNullOrEmpty(settingId))
            return null;

        var id = SettingIdAliases.Normalize(settingId);
        if (!InvolvedIds.Contains(id) || SettingCatalog.Find(id) is not { } setting)
            return null;

        bool isBuilder = _applicationModeService.Capabilities().AuthorsIntent;
        if (isBuilder && !_applicationModeService.IsIncluded(id))
            return null;

        var candidateIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in setting.States)
        {
            foreach (var link in state.Links)
            {
                if (link.Kind == LinkKind.Requires)
                    candidateIds.Add(SettingIdAliases.Normalize(link.OtherId));
            }
        }

        if (DependentsByPrerequisite.TryGetValue(id, out var incomingList))
        {
            foreach (var req in incomingList)
                candidateIds.Add(req.Dependent.Id);
        }

        var states = new Dictionary<string, LocKey?>(StringComparer.Ordinal);
        if (isBuilder && _applicationModeService.GetBuilderEdit(id) is { } selfEdit)
            states[id] = ResolveChoiceLabel(setting, selfEdit.Value);
        else if (knownState is { } ks)
            states[id] = ks;
        else
            candidateIds.Add(id);

        var toDetect = new List<Setting>();
        foreach (var candidateId in candidateIds)
        {
            if (isBuilder && !_applicationModeService.IsIncluded(candidateId))
                continue;

            if (SettingCatalog.Find(candidateId) is not { } candidate)
                continue;

            if (isBuilder && _applicationModeService.GetBuilderEdit(candidateId) is { } edit)
                states[candidateId] = ResolveChoiceLabel(candidate, edit.Value);
            else
                toDetect.Add(candidate);
        }

        if (toDetect.Count > 0)
        {
            var detected = await _settingStateProvider.GetStatesAsync(toDetect).ConfigureAwait(false);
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
                if (link.Kind != LinkKind.Requires)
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

    private static LocKey? ResolveChoiceLabel(Setting setting, ChoiceValue value) => value switch
    {
        ChoiceValue.Toggle toggle => TwoState.Label(ControlKind.Toggle, toggle.On),
        ChoiceValue.CheckBox box => TwoState.Label(ControlKind.CheckBox, box.Checked),
        ChoiceValue.Option option when option.Index >= 0 && option.Index < setting.States.Count
            => setting.States[option.Index].Label,
        ChoiceValue.AcDcOption acDc => ResolveAcDcLabel(setting, acDc.AcIndex, acDc.DcIndex),
        _ => null,
    };

    private static LocKey? ResolveAcDcLabel(Setting setting, int acIndex, int dcIndex)
    {
        if (acIndex >= 0 && acIndex < setting.States.Count && setting.States[acIndex].Links.Any(l => l.Kind == LinkKind.Requires))
            return setting.States[acIndex].Label;
        if (dcIndex >= 0 && dcIndex < setting.States.Count && setting.States[dcIndex].Links.Any(l => l.Kind == LinkKind.Requires))
            return setting.States[dcIndex].Label;
        return acIndex >= 0 && acIndex < setting.States.Count ? setting.States[acIndex].Label : null;
    }

    private static LocKey? ResolveDetectedLabel(Setting setting, SettingStateResult result)
    {
        if (!result.Success || result.Outcome != SettingDetectionOutcome.Resolved)
            return null;

        return setting.Control switch
        {
            ControlKind.Toggle or ControlKind.CheckBox => TwoState.Label(setting.Control, result.IsEnabled),
            ControlKind.Selection when result.CurrentValue is int index && index >= 0 && index < setting.States.Count
                => setting.States[index].Label,
            _ => null,
        };
    }
}
