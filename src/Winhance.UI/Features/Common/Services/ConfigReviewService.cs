using System.Collections.Concurrent;
using Winhance.Core.Features.Autounattend;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Selections;
using Winhance.Core.Features.Common.Services;
using Winhance.Core.Features.Common.TechnicalDetails;

namespace Winhance.UI.Features.Common.Services;

// Singleton so state persists across page navigation; diffs are computed eagerly on entering review so badge
// counts reflect real changes.
public class ConfigReviewService : IConfigReviewService, IConfigReviewModeService, IConfigReviewDiffService, IConfigReviewBadgeService, IApplicationModeService, IDisposable
{
    private bool _disposed;
    private readonly ILogService _logService;
    private readonly ICatalogSettingsRegistry _catalogSettingsRegistry;
    private readonly ICatalogSettingStateProvider _settingStateProvider;
    private readonly ILocalizationService _localizationService;
    private readonly IWindowsVersionService _windowsVersionService;
    private readonly IHardwareDetectionService _hardware;
    private readonly IOptionProviderRegistry _optionProviders;
    private readonly IFileStore _fileStore;
    private readonly ConcurrentDictionary<string, ConfigReviewDiff> _diffs = new();
    private readonly ConcurrentDictionary<string, int> _configItemCounts = new();
    private readonly ConcurrentDictionary<string, byte> _featuresInConfig = new();
    private readonly Dictionary<string, SettingChoice> _builderEdits = new();
    private readonly HashSet<string> _excluded = new();

    // Includes input types that produce no serializable ChoiceValue; gates the discard prompt.
    private bool _builderDirty;

    public event EventHandler<string>? BuilderStateChanged;
    public event EventHandler<ConfigReviewDiff>? ReviewDecisionChanged;

    public ConfigurationItem? PendingReviewItem(string settingId) =>
        IsInReviewMode && _diffs.TryGetValue(settingId, out var diff) && (!diff.IsReviewed || diff.IsApproved)
            ? diff.ConfigItem : null;

    // Action settings that always need confirmation, even when current matches config
    private static readonly HashSet<string> ActionSettingIds = new()
    {
        SettingIds.CleanTaskbar,
        SettingIds.CleanStartMenu10,
        SettingIds.CleanStartMenu11
    };

    public ConfigReviewService(
        ILogService logService,
        ICatalogSettingsRegistry catalogSettingsRegistry,
        ICatalogSettingStateProvider settingStateProvider,
        ILocalizationService localizationService,
        IWindowsVersionService windowsVersionService,
        IOptionProviderRegistry optionProviders,
        IFileStore fileStore,
        IHardwareDetectionService hardware)
    {
        _logService = logService;
        _catalogSettingsRegistry = catalogSettingsRegistry;
        _settingStateProvider = settingStateProvider;
        _localizationService = localizationService;
        _windowsVersionService = windowsVersionService;
        _optionProviders = optionProviders;
        _fileStore = fileStore;
        _hardware = hardware;

        _localizationService.LanguageChanged += OnLanguageChanged;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localizationService.LanguageChanged -= OnLanguageChanged;
        GC.SuppressFinalize(this);
    }

    public WinhanceMode CurrentMode { get; private set; } = WinhanceMode.Normal;
    public BuilderTarget CurrentBuilderTarget { get; private set; } = BuilderTarget.Config;

    public bool IsInReviewMode => CurrentMode == WinhanceMode.ConfigReview;
    public bool IsWindowsDefaults { get; private set; }

    public IReadOnlyList<string> SetAside { get; private set; } = [];
    public WinhanceConfigFile? ActiveConfig { get; private set; }
    public int TotalChanges => _diffs.Count;
    public int ApprovedChanges => _diffs.Values.Count(static d => d.IsReviewed && d.IsApproved);
    public int ReviewedChanges => _diffs.Values.Count(static d => d.IsReviewed);
    public int TotalConfigItems { get; private set; }
    public bool IsSoftwareAppsReviewed { get; set; }

    public event EventHandler? ReviewModeChanged;
    public event EventHandler? ApprovalCountChanged;
    public event EventHandler? BadgeStateChanged;
    public event EventHandler? ModeChanged;

    public async Task EnterReviewModeAsync(WinhanceConfigFile config, bool isWindowsDefaults = false, IReadOnlyList<string>? setAside = null)
    {
        // Fully tear down whatever mode we're leaving (clears Builder edits / prior review
        // state) before seeding review. Review entry is the one async transition, so it
        // drives the teardown itself rather than routing through SetMode.
        LeaveCurrentMode();

        ClearReviewArtifacts();
        ActiveConfig = config;
        IsWindowsDefaults = isWindowsDefaults;
        SetAside = setAside ?? [];
        CurrentMode = WinhanceMode.ConfigReview;

        ComputeConfigItemCounts(config);

        await ComputeEagerDiffsAsync(config);

        _logService.Log(LogLevel.Info,
            $"Entered review mode with {TotalConfigItems} total config items, {TotalChanges} actual diffs");
        // Ordering is load-bearing: ReviewModeChanged must fire before ModeChanged so the
        // orchestration service can still see the pre-review mode when deciding whether to
        // reapply diffs in place (Normal -> Review) or reload stale Builder VMs first.
        ReviewModeChanged?.Invoke(this, EventArgs.Empty);
        BadgeStateChanged?.Invoke(this, EventArgs.Empty);
        ModeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ExitReviewMode() => SetMode(WinhanceMode.Normal);

    public void EnterBuilderMode(BuilderTarget target) => SetMode(WinhanceMode.Builder, target);

    // The single entry point for synchronous mode transitions: fully exits whatever mode is active (clearing its
    // state, raising its exited events) before entering target. No public method sets CurrentMode directly, so modes
    // can never bleed into each other. Review entry is async and routes its teardown through LeaveCurrentMode.
    private void SetMode(WinhanceMode target, BuilderTarget builderTarget = BuilderTarget.Config)
    {
        LeaveCurrentMode();

        if (target == WinhanceMode.Builder)
        {
            CurrentBuilderTarget = builderTarget;
        }

        CurrentMode = target;
        _logService.Log(LogLevel.Info, target == WinhanceMode.Builder
            ? $"Entered Builder mode (target: {builderTarget})"
            : $"Entered {target} mode");
        ModeChanged?.Invoke(this, EventArgs.Empty);
    }

    // Leaves CurrentMode at Normal and does NOT raise ModeChanged - the caller owns entering the next mode. No-op when already Normal.
    private void LeaveCurrentMode()
    {
        // Authored, un-applied edits belong to the session that authored them, and dropping them
        // here is what makes the reload on exit show live system state again. Keyed off the
        // capability rather than off Builder by name, so a second authoring mode drops its edits
        // without anyone editing this method.
        if (ModeCapabilities.For(CurrentMode).AuthorsIntent)
        {
            _builderEdits.Clear();
            _excluded.Clear();
            _builderDirty = false;
        }

        if (CurrentMode == WinhanceMode.ConfigReview)
        {
            ClearReviewArtifacts();
            // Flip out of review BEFORE notifying so subscribers see IsInReviewMode == false.
            CurrentMode = WinhanceMode.Normal;
            ReviewModeChanged?.Invoke(this, EventArgs.Empty);
            BadgeStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    // Does not touch CurrentMode or raise events - callers own the transition.
    private void ClearReviewArtifacts()
    {
        ActiveConfig = null;
        SetAside = [];
        _diffs.Clear();
        _configItemCounts.Clear();
        _featuresInConfig.Clear();
        TotalConfigItems = 0;
        IsWindowsDefaults = false;
    }

    public void RecordBuilderEdit(SettingChoice edit)
    {
        if (edit == null || string.IsNullOrEmpty(edit.SettingId))
        {
            return;
        }

        _builderEdits[edit.SettingId] = edit;
        _builderDirty = true;
        BuilderStateChanged?.Invoke(this, edit.SettingId);
    }

    public IReadOnlyCollection<SettingChoice> GetBuilderEdits()
    {
        return _builderEdits.Values.ToList();
    }

    public SettingChoice? GetBuilderEdit(string settingId)
    {
        if (string.IsNullOrEmpty(settingId))
        {
            return null;
        }

        // Same dictionary GetBuilderEdits() projects and Save consumes - deliberately not a
        // second copy, because a card showing one thing while the file holds another is the
        // failure this lookup was added to prevent.
        return _builderEdits.TryGetValue(settingId, out var edit) ? edit : null;
    }

    public bool IsIncluded(string settingId)
    {
        if (string.IsNullOrEmpty(settingId))
        {
            return true;
        }

        return AutounattendInputService.IsRequired(settingId, CurrentMode, CurrentBuilderTarget)
            || !_excluded.Contains(settingId);
    }

    // An answer file has no way to leave one of its own settings out, so those are never excluded.
    public void SetIncluded(string settingId, bool included)
    {
        if (string.IsNullOrEmpty(settingId) || !ModeCapabilities.For(CurrentMode).AuthorsIntent
            || SettingCatalog.Find(settingId)?.IsAnswerFileOnly == true
            || AutounattendInputService.IsRequired(settingId, CurrentMode, CurrentBuilderTarget))
        {
            return;
        }

        bool changed = included ? _excluded.Remove(settingId) : _excluded.Add(settingId);
        if (changed)
        {
            _builderDirty = true;
            BuilderStateChanged?.Invoke(this, settingId);
        }
    }

    public void MarkBuilderDirty()
    {
        if (CurrentMode != WinhanceMode.Builder)
        {
            return;
        }

        _builderDirty = true;
    }

    public bool HasBuilderChanges => _builderDirty;

    public void SetBuilderTarget(BuilderTarget target)
    {
        if (CurrentMode != WinhanceMode.Builder || CurrentBuilderTarget == target)
        {
            return;
        }

        CurrentBuilderTarget = target;
        _logService.Log(LogLevel.Info, $"Builder target switched to {target}");
        ModeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void EnterNormalMode()
    {
        if (CurrentMode == WinhanceMode.Normal)
        {
            return;
        }

        SetMode(WinhanceMode.Normal);
    }

    public ConfigReviewDiff? GetDiffForSetting(string settingId)
    {
        return _diffs.TryGetValue(settingId, out var diff) ? diff : null;
    }

    public void SetSettingApproval(string settingId, bool approved) => SetSettingApprovals([settingId], approved);

    public IReadOnlyDictionary<string, bool> PlanSettingApprovals(IReadOnlyCollection<string> settingIds, bool approved)
    {
        // A page decision counts as one vote. An earlier rejection blocks a dependent unless
        // its prerequisite is explicitly being approved in this same batch.
        var roots = settingIds.Where(_diffs.ContainsKey).ToHashSet(StringComparer.Ordinal);
        var decisions = new Dictionary<string, bool>(StringComparer.Ordinal);
        var edges = ReviewRequirements().ToLookup(pair => approved ? pair.Dependent : pair.Prerequisite,
            pair => approved ? pair.Prerequisite : pair.Dependent);
        foreach (var root in roots)
        {
            var related = new HashSet<string>(StringComparer.Ordinal) { root };
            var pending = new Queue<string>();
            pending.Enqueue(root);
            while (pending.TryDequeue(out var id))
                foreach (var other in edges[id])
                    if (related.Add(other))
                        pending.Enqueue(other);

            if (approved && related.Any(id => !roots.Contains(id) && _diffs[id] is { IsReviewed: true, IsApproved: false }))
            {
                decisions[root] = false;
                continue;
            }
            foreach (var id in related)
                decisions[id] = approved;
        }
        return decisions;
    }

    public void SetSettingApprovals(IReadOnlyCollection<string> settingIds, bool approved)
    {
        var decisions = PlanSettingApprovals(settingIds, approved);
        if (decisions.Count == 0)
            return;
        foreach (var (id, accept) in decisions)
            _diffs[id] = _diffs[id] with { IsReviewed = true, IsApproved = accept };
        foreach (var id in decisions.Keys)
            ReviewDecisionChanged?.Invoke(this, _diffs[id]);

        ApprovalCountChanged?.Invoke(this, EventArgs.Empty);
        BadgeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private IEnumerable<(string Dependent, string Prerequisite)> ReviewRequirements()
    {
        bool hasBattery = _hardware.HasBattery() == true;
        foreach (var (id, diff) in _diffs)
        {
            if (diff.ConfigItem is not { } item || SettingCatalog.Find(id) is not { } setting
                || !setting.States.Any(st => st.Links.Count > 0)
                || ConfigRequirements.LabelOf(setting, item, hasBattery) is not { } label
                || setting.States.FirstOrDefault(st => st.Label == label) is not { } state)
                continue;

            foreach (var action in RelationshipResolver.ResolveRequirements(state, _ => null))
            {
                if (_diffs.TryGetValue(action.SettingId, out var other) && other.ConfigItem is { } requested
                    && SettingCatalog.Find(action.SettingId) is { } prerequisite
                    && ConfigRequirements.LabelOf(prerequisite, requested, hasBattery) == action.StateLabel)
                    yield return (id, action.SettingId);
            }

            // The opposite direction matters too. If diagnostics and inking are both on,
            // approving diagnostics off requires permission to turn inking off first.
            if (diff.CurrentStateLabel is not { } live || live == label
                || setting.States.FirstOrDefault(st => st.Label == live) is not { } previous)
                continue;
            foreach (var link in previous.Links.Where(l => l.Kind == LinkKind.Requires && l.ReverseCascade))
            {
                if (_diffs.TryGetValue(link.OtherId, out var other) && other.ConfigItem is { } requested
                    && SettingCatalog.Find(link.OtherId) is { } prerequisite
                    && ConfigRequirements.LabelOf(prerequisite, requested, hasBattery) is { } target && target != link.RequiredState)
                    yield return (link.OtherId, id);
            }
        }
    }

    public void SetActionApproval(string settingId, bool approved)
    {
        if (_diffs.TryGetValue(settingId, out var diff))
        {
            _diffs[settingId] = diff with { IsActionReviewed = true, IsActionApproved = approved };
        }
    }

    public IReadOnlyList<string> ApproveAllPending()
    {
        var touched = new List<string>();
        foreach (var (id, diff) in _diffs)
        {
            bool value = !diff.IsReviewed;
            bool action = diff.IsActionSetting && !diff.IsActionReviewed;
            if (!value && !action) continue;

            _diffs[id] = diff with
            {
                IsReviewed = true,
                IsApproved = value || diff.IsApproved,
                IsActionReviewed = diff.IsActionReviewed || action,
                IsActionApproved = action || diff.IsActionApproved,
            };
            touched.Add(id);
        }

        if (touched.Count > 0)
        {
            ApprovalCountChanged?.Invoke(this, EventArgs.Empty);
            BadgeStateChanged?.Invoke(this, EventArgs.Empty);
        }
        return touched;
    }

    public IReadOnlyList<ConfigReviewDiff> GetApprovedDiffs()
    {
        return _diffs.Values.Where(d => d.IsReviewed && d.IsApproved).ToList().AsReadOnly();
    }

    public void RegisterDiff(ConfigReviewDiff diff)
    {
        // A caller that found the item by walking the file knows only the group the file listed it under.
        if (_catalogSettingsRegistry.GetFeatureIdForSetting(diff.SettingId) is { } ownFeature)
            diff = diff with { FeatureModuleId = ownFeature };

        _diffs[diff.SettingId] = diff;
        _logService.Log(
            LogLevel.Debug,
            $"Registered diff for '{diff.SettingId}': {diff.CurrentValueDisplay} -> {diff.ConfigValueDisplay}");
        ApprovalCountChanged?.Invoke(this, EventArgs.Empty);
        BadgeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NotifyBadgeStateChanged()
    {
        BadgeStateChanged?.Invoke(this, EventArgs.Empty);
        ApprovalCountChanged?.Invoke(this, EventArgs.Empty);
    }

    public int GetNavBadgeCount(string sectionTag)
    {
        if (!IsInReviewMode) return 0;

        return sectionTag switch
        {
            "SoftwareApps" => GetFeatureConfigItemCount(FeatureIds.WindowsApps)
                            + GetFeatureConfigItemCount(FeatureIds.ExternalApps),
            "Optimize" => FeatureDefinitions.OptimizeFeatures
                .Sum(f => GetFeaturePendingDiffCount(f)),
            "Customize" => FeatureDefinitions.CustomizeFeatures
                .Sum(f => GetFeaturePendingDiffCount(f)),
            _ => 0
        };
    }

    private int GetFeatureConfigItemCount(string featureId)
    {
        return _configItemCounts.TryGetValue(featureId, out var count) ? count : 0;
    }

    public int GetFeatureDiffCount(string featureId)
    {
        return _diffs.Values.Count(d => d.FeatureModuleId == featureId);
    }

    public int GetFeaturePendingDiffCount(string featureId)
    {
        return _diffs.Values.Count(d => d.FeatureModuleId == featureId && !d.IsReviewed);
    }

    public bool IsFeatureInConfig(string featureId)
    {
        return _featuresInConfig.ContainsKey(featureId);
    }

    public bool IsSectionFullyReviewed(string sectionTag)
    {
        if (!IsInReviewMode) return false;

        // SoftwareApps uses action choice state from the ViewModel
        if (sectionTag == "SoftwareApps")
        {
            return IsSoftwareAppsReviewed;
        }

        var featureIds = sectionTag switch
        {
            "Optimize" => FeatureDefinitions.OptimizeFeatures.ToArray(),
            "Customize" => FeatureDefinitions.CustomizeFeatures.ToArray(),
            _ => Array.Empty<string>()
        };

        var relevantFeatures = featureIds.Where(f => _featuresInConfig.ContainsKey(f)).ToList();
        if (relevantFeatures.Count == 0) return false;

        return relevantFeatures.All(IsFeatureFullyReviewed);
    }

    public bool IsFeatureFullyReviewed(string featureId)
    {
        if (!IsInReviewMode) return false;
        if (!_featuresInConfig.ContainsKey(featureId)) return false;

        // Features with 0 diffs that are in config = fully reviewed (nothing to change)
        var featureDiffs = _diffs.Values.Where(d => d.FeatureModuleId == featureId).ToList();
        if (featureDiffs.Count == 0)
        {
            return true;
        }

        return featureDiffs.All(d => d.IsReviewed);
    }

    private void ComputeConfigItemCounts(WinhanceConfigFile config)
    {
        int total = 0;
        void Count(string id, ConfigSection section)
        {
            if (!section.IsIncluded || section.Items.Count == 0)
                return;
            _configItemCounts[id] = section.Items.Count;
            _featuresInConfig.TryAdd(id, 0);
            total += section.Items.Count;
        }

        Count(FeatureIds.WindowsApps, config.WindowsApps);
        Count(FeatureIds.ExternalApps, config.ExternalApps);
        foreach (var kvp in config.Optimize.Features) Count(kvp.Key, kvp.Value);
        foreach (var kvp in config.Customize.Features) Count(kvp.Key, kvp.Value);

        TotalConfigItems = total;
    }

    private async Task ComputeEagerDiffsAsync(WinhanceConfigFile config)
    {
        var onText = _localizationService.GetStringOrDefault("Common_On", "On");
        var offText = _localizationService.GetStringOrDefault("Common_Off", "Off");

        foreach (var (featureId, items) in ItemsByOwnFeature(config))
        {
            _featuresInConfig.TryAdd(featureId, 0);
            await ComputeFeatureDiffsAsync(featureId, items, onText, offText);
        }
    }

    // The id names the setting. The group a file lists it under is only where its card lived when the file was written.
    private Dictionary<string, List<(ConfigurationItem Item, Setting Setting)>> ItemsByOwnFeature(WinhanceConfigFile config)
    {
        var byFeature = new Dictionary<string, List<(ConfigurationItem Item, Setting Setting)>>();
        var claimed = new HashSet<string>();

        foreach (var section in config.Optimize.Features.Values.Concat(config.Customize.Features.Values))
        {
            if (!section.IsIncluded) continue;

            foreach (var item in section.Items)
            {
                if (string.IsNullOrEmpty(item.Id)
                    || _catalogSettingsRegistry.GetById(item.Id) is not { } setting
                    || _catalogSettingsRegistry.GetFeatureIdForSetting(item.Id) is not { } featureId)
                    continue;

                if (!claimed.Add(setting.Id))
                {
                    _logService.Log(LogLevel.Debug, $"Config lists '{setting.Id}' again as '{item.Id}'; the first entry is the one reviewed");
                    continue;
                }

                if (!byFeature.TryGetValue(featureId, out var items))
                    byFeature[featureId] = items = new List<(ConfigurationItem Item, Setting Setting)>();
                items.Add((item, setting));
            }
        }

        return byFeature;
    }

    private async Task ComputeFeatureDiffsAsync(
        string featureId,
        IReadOnlyList<(ConfigurationItem Item, Setting Setting)> items,
        string onText,
        string offText)
    {
        try
        {
            // Review always wants the compatibility filter ON, and GetByFeature's default scope is current-OS.
            var settings = _catalogSettingsRegistry.GetByFeature(featureId);

            var settingList = settings.ToList();
            // This service reads no RawValues; the provider resolves CurrentValue/IsEnabled/DynamicSelection/AcValue/DcValue/Readings.
            var batchStates = await _settingStateProvider.GetStatesAsync(settingList);

            // Skip what the settings page cannot render, so the review never counts a setting the user cannot
            // see (which would leave the review uncompleteable). The page skips a setting whose live state the
            // provider could not resolve (SettingsLoadingService: !state.Success) and drops an orphaned
            // sub-setting whose UiParentId parent is not itself rendered (a sub-setting lives only inside its
            // parent's expander). Both sides use the same strict GetByFeature scope. The page's third exclusion,
            // a Setting.VisibleWhen gate reading this machine's value, is NOT mirrored: the page force-shows a
            // gated card that carries a diff (BaseSettingsFeatureViewModel.ShownForReview), because mirroring it
            // here would drop the gated values of a kind change the user is about to approve. UiParentId nesting
            // is one level in the catalog.
            var detectedIds = new HashSet<string>(
                settingList
                    .Where(s => !(batchStates.TryGetValue(s.Id, out var st) && !st.Success))
                    .Select(s => s.Id));
            var renderedIds = new HashSet<string>(
                settingList
                    .Where(s => detectedIds.Contains(s.Id)
                        && (string.IsNullOrEmpty(s.UiParentId) || detectedIds.Contains(s.UiParentId)))
                    .Select(s => s.Id));

            foreach (var (configItem, setting) in items)
            {
                if (!renderedIds.Contains(setting.Id))
                    continue;

                var currentState = batchStates.TryGetValue(setting.Id, out var state)
                    ? state
                    : new SettingStateResult();

                bool isActionSetting = ActionSettingIds.Contains(configItem.Id);

                if (configItem.Id == SettingIds.CleanStartMenu10 && _windowsVersionService.IsWindows11())
                    continue;
                if (configItem.Id == SettingIds.CleanStartMenu11 && !_windowsVersionService.IsWindows11())
                    continue;

                var (hasDiff, currentDisplay, configDisplay, currentKey, configKey) = await ComputeEagerDiffAsync(
                    setting, configItem, currentState, onText, offText).ConfigureAwait(false);

                if (hasDiff || isActionSetting)
                {
                    var diff = new ConfigReviewDiff
                    {
                        SettingId = setting.Id,
                        SettingName = _localizationService.GetString(setting.Display.Name),
                        FeatureModuleId = featureId,
                        CurrentStateLabel = SettingDependencyService.ResolveDetectedLabel(setting, currentState, _hardware.HasBattery() == true),
                        CurrentValueDisplay = currentDisplay,
                        ConfigValueDisplay = configDisplay,
                        CurrentDisplayKey = currentKey,
                        ConfigDisplayKey = configKey,
                        ConfigItem = configItem,
                        IsApproved = false,
                        IsReviewed = false,
                        IsActionSetting = isActionSetting,
                    };

                    if (isActionSetting)
                    {
                        diff = diff with { ActionConfirmationMessage = GetActionConfirmationMessage(configItem) };
                    }

                    _diffs[setting.Id] = diff;

                    _logService.Log(LogLevel.Debug,
                        $"Eager diff for '{setting.Id}' in '{featureId}': {currentDisplay} -> {configDisplay}");
                }
            }
        }
        catch (Exception ex)
        {
            _logService.Log(LogLevel.Error,
                $"Error computing eager diffs for '{featureId}': {ex.Message}");
        }
    }

    private string GetActionConfirmationMessage(ConfigurationItem configItem)
    {
        return configItem.Id switch
        {
            SettingIds.CleanTaskbar => _localizationService.GetStringOrDefault("Review_Mode_Action_CleanTaskbar", "Clean the taskbar as part of this configuration?"),
            SettingIds.CleanStartMenu10 or SettingIds.CleanStartMenu11 =>
                _localizationService.GetStringOrDefault("Review_Mode_Action_CleanStartMenu", "Clean the start menu as part of this configuration?"),
            _ => string.Empty
        };
    }

    private static readonly (bool, string, string, string?, string?) NoDiff = (false, string.Empty, string.Empty, null, null);

    private async Task<(bool hasDiff, string currentDisplay, string configDisplay, string? currentKey, string? configKey)> ComputeEagerDiffAsync(
        Setting setting,
        ConfigurationItem configItem,
        SettingStateResult currentState,
        string onText,
        string offText)
    {
        var control = setting.Control;
        switch (control)
        {
            case ControlKind.Toggle:
            case ControlKind.CheckBox:
            {
                var currentBool = currentState.IsEnabled;
                var configBool = configItem.IsSelected ?? false;
                if (currentBool != configBool)
                {
                    bool isCheckBox = control == ControlKind.CheckBox;
                    var onKey = isCheckBox ? TechnicalDetailKeys.Checked : "Common_On";
                    var offKey = isCheckBox ? TechnicalDetailKeys.Unchecked : "Common_Off";
                    var on = isCheckBox ? _localizationService.GetStringOrDefault(onKey, "Checked") : onText;
                    var off = isCheckBox ? _localizationService.GetStringOrDefault(offKey, "Unchecked") : offText;
                    return (true, currentBool ? on : off, configBool ? on : off,
                        currentBool ? onKey : offKey, configBool ? onKey : offKey);
                }
                return NoDiff;
            }

            case ControlKind.KeyedSelection:
            {
                // Through the mapper: a file written before 26.09.10 spells the power plan as PowerPlanGuid/PowerPlanName.
                if (ConfigFileMapper.DecodeValue(setting, configItem) is not ChoiceValue.Keyed saved)
                    return NoDiff;

                // Empty means unread; taken raw it counts as a diff and then beats the unknown text in the fallback below.
                var liveKey = currentState.DynamicSelection is { Length: > 0 } read ? read : null;
                var live = liveKey is null ? null : new ChoiceValue.Keyed(liveKey, LabelOn(currentState, liveKey) ?? liveKey);

                if (live is not null
                    && await KeyedChoiceMatch.IsSameAsync(_optionProviders, _fileStore, setting, saved, live, configItem.File?.Base64).ConfigureAwait(false))
                    return NoDiff;

                // Neither side may be empty: the card's banner and approve control need both, and a blank side leaves
                // a counted change nobody can approve, with Apply disabled for the whole config.
                var savedLabel = LabelOn(currentState, saved.Key) ?? saved.Label;
                return live is null
                    ? (true, UnknownValueText, savedLabel, UnknownValueKey, null)
                    : (true, live.Label, savedLabel, null, null);
            }

            case ControlKind.TextBox:
            {
                if (ConfigFileMapper.DecodeValue(setting, configItem) is not ChoiceValue.Text saved)
                    return NoDiff;

                var seeded = currentState.CurrentValue as string ?? string.Empty;
                if (string.Equals(seeded, saved.Value, StringComparison.Ordinal))
                    return NoDiff;

                return (true,
                    seeded.Length > 0 ? seeded : UnknownValueText,
                    saved.Value.Length > 0 ? saved.Value : UnknownValueText,
                    seeded.Length > 0 ? null : UnknownValueKey,
                    saved.Value.Length > 0 ? null : UnknownValueKey);
            }

            case ControlKind.Selection:
            {
                (string Display, string? RawKey) StateDisplay(int index, string? negativeFallback = null)
                {
                    var rawKey = DisplayKeyForStateIndex(setting, index);
                    var display = rawKey != null
                        ? LocalizeComboBoxDisplayText(rawKey)
                        : (negativeFallback is not null && index < 0 ? negativeFallback : index.ToString());
                    return (display, rawKey);
                }

                // A power selection stores indices per power source. The machine reports raw
                // powercfg codes, which are not necessarily the corresponding option indices.
                if (setting.Contexts.Contains(PowerContext.DC)
                    && ConfigFileMapper.DecodeValue(setting, configItem) is ChoiceValue.AcDcOption pair)
                {
                    var acIndex = PowerCfgValues.OptionIndex(setting, currentState.AcValue) ?? -1;
                    var dcIndex = PowerCfgValues.OptionIndex(setting, currentState.DcValue) ?? -1;
                    bool battery = _hardware.HasBattery() == true;
                    if (acIndex == pair.AcIndex && (!battery || dcIndex == pair.DcIndex))
                        return NoDiff;

                    string Format(int ac, int dc)
                    {
                        var plugged = StateDisplay(ac, UnknownValueText).Display;
                        if (!battery)
                            return plugged;
                        var pluggedLabel = _localizationService.GetStringOrDefault("PowerStatus_PluggedIn", "Plugged In");
                        var batteryLabel = _localizationService.GetStringOrDefault("PowerStatus_OnBattery", "On Battery");
                        return $"{pluggedLabel}: {plugged}, {batteryLabel}: {StateDisplay(dc, UnknownValueText).Display}";
                    }

                    return (true, Format(acIndex, dcIndex), Format(pair.AcIndex, pair.DcIndex), null, null);
                }

                var currentIndex = currentState.CurrentValue is int idx
                    ? idx
                    : (setting.States.Count > 0 ? 0 : -1);
                if (configItem.CustomStateValues != null)
                {
                    if (ConfigFileMapper.CustomValuesMatch(configItem, currentState.Readings))
                        return NoDiff;
                    var current = StateDisplay(currentIndex, UnknownValueText);
                    var configDisplayName = _localizationService.GetStringOrDefault(LocKey.Common.CustomState.Value, "Custom");
                    if (!string.Equals(current.Display, configDisplayName, StringComparison.OrdinalIgnoreCase))
                        return (true, current.Display, configDisplayName, current.RawKey, LocKey.Common.CustomState.Value);
                    return NoDiff;
                }

                if (configItem.SelectedIndex == null)
                    return NoDiff;

                var configIndex = configItem.SelectedIndex.Value;
                if (currentIndex != configIndex)
                {
                    var current = StateDisplay(currentIndex);
                    var configState = StateDisplay(configIndex);
                    return (true, current.Display, configState.Display, current.RawKey, configState.RawKey);
                }
                return NoDiff;
            }

            case ControlKind.Slider:
            {
                var currentVal = currentState.CurrentValue is int cv ? cv : 0;
                int? targetVal = ConfigFileMapper.DecodeValue(setting, configItem) switch
                {
                    ChoiceValue.AcDcNumber acDc => acDc.Ac,
                    ChoiceValue.Number num => num.Value,
                    _ => null,
                };
                if (targetVal is int tv && currentVal != tv)
                    return (true, currentVal.ToString(), tv.ToString(), null, null);
                return NoDiff;
            }

            default:
                return NoDiff;
        }
    }


    private static string? LabelOn(SettingStateResult state, string? key) =>
        state.DynamicOptions?.FirstOrDefault(o => string.Equals(o.Value, key, StringComparison.OrdinalIgnoreCase))?.Label;

    private static string? DisplayKeyForStateIndex(Setting setting, int stateIndex) =>
        stateIndex >= 0 && stateIndex < setting.States.Count
            ? setting.States[stateIndex].Label.Value
            : null;

    private const string UnknownValueKey = "ConfigReview_UnknownValue";

    private string UnknownValueText =>
        _localizationService.GetStringOrDefault(UnknownValueKey, "Unknown");

    // A key resolves; plain text (e.g. "Programs") is not a key and passes through unchanged.
    private string LocalizeComboBoxDisplayText(string displayText)
    {
        if (string.IsNullOrEmpty(displayText))
            return UnknownValueText;

        return _localizationService.TryGetString(displayText, out var localized) && !string.IsNullOrEmpty(localized)
            ? localized
            : displayText;
    }

    // Runs synchronously so updated diffs are ready before ViewModels reload settings.
    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (!IsInReviewMode) return;
        RelocalizeDisplayStrings();
    }

    private void RelocalizeDisplayStrings()
    {
        foreach (var key in _diffs.Keys)
        {
            if (!_diffs.TryGetValue(key, out var diff))
                continue;
            var updated = diff;
            if (diff.CurrentDisplayKey != null)
                updated = updated with { CurrentValueDisplay = LocalizeComboBoxDisplayText(diff.CurrentDisplayKey) };
            if (diff.ConfigDisplayKey != null)
                updated = updated with { ConfigValueDisplay = LocalizeComboBoxDisplayText(diff.ConfigDisplayKey) };
            if (diff.IsActionSetting && diff.ConfigItem != null)
                updated = updated with { ActionConfirmationMessage = GetActionConfirmationMessage(diff.ConfigItem) };
            _diffs[key] = updated;
        }
    }
}
