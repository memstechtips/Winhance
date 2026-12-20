using System.Collections.ObjectModel;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Optimize.ViewModels;

namespace Winhance.UI.Features.Common.Services;

public class SettingsLoadingService : ISettingsLoadingService
{
    private readonly ICatalogSettingStateProvider _settingStateProvider;
    private readonly ILogService _logService;
    private readonly ICatalogSettingsRegistry _catalogSettingsRegistry;
    private readonly ICatalogScopeProvider _scopeProvider;
    private readonly IWindowsVersionService _windowsVersionService;
    private readonly IUserPreferencesService _userPreferencesService;
    private readonly ISettingViewModelFactory _viewModelFactory;
    private readonly ISettingLocalizationService _settingLocalizationService;
    private readonly ILocalizationService _localization;
    private readonly ISettingViewModelEnricher _enricher;

    public SettingsLoadingService(
        ICatalogSettingStateProvider settingStateProvider,
        ILogService logService,
        ICatalogSettingsRegistry catalogSettingsRegistry,
        ICatalogScopeProvider scopeProvider,
        IWindowsVersionService windowsVersionService,
        IUserPreferencesService userPreferencesService,
        ISettingViewModelFactory viewModelFactory,
        ISettingLocalizationService settingLocalizationService,
        ILocalizationService localization,
        ISettingViewModelEnricher enricher)
    {
        _settingStateProvider = settingStateProvider;
        _logService = logService;
        _catalogSettingsRegistry = catalogSettingsRegistry;
        _scopeProvider = scopeProvider;
        _windowsVersionService = windowsVersionService;
        _userPreferencesService = userPreferencesService;
        _viewModelFactory = viewModelFactory;
        _settingLocalizationService = settingLocalizationService;
        _localization = localization;
        _enricher = enricher;
    }

    public async Task<ObservableCollection<SettingItemViewModel>> LoadConfiguredSettingsAsync(
        string featureModuleId,
        string progressMessage,
        ISettingsFeatureViewModel? parentViewModel = null)
    {
        _logService.Log(LogLevel.Info, $"Starting to load settings for '{featureModuleId}'");
        var settingsList = _catalogSettingsRegistry.GetByFeature(featureModuleId, _scopeProvider.Current);
        var settingViewModels = await BuildViewModelsAsync(featureModuleId, settingsList, parentViewModel);
        _logService.Log(LogLevel.Info, $"Finished loading {settingViewModels.Count} settings for '{featureModuleId}'");
        return settingViewModels;
    }

    public IReadOnlyList<string> GetFeatureSettingIds(string featureModuleId) =>
        _catalogSettingsRegistry.GetByFeature(featureModuleId, _scopeProvider.Current).Select(s => s.Id).ToList();

    public async Task<IReadOnlyList<SettingItemViewModel>> LoadSettingsSubsetAsync(
        string featureModuleId,
        IReadOnlyCollection<string> settingIds,
        ISettingsFeatureViewModel? parentViewModel = null)
    {
        if (settingIds.Count == 0)
            return Array.Empty<SettingItemViewModel>();

        var wanted = new HashSet<string>(settingIds, StringComparer.Ordinal);
        var settingsList = _catalogSettingsRegistry
            .GetByFeature(featureModuleId, _scopeProvider.Current)
            .Where(s => wanted.Contains(s.Id))
            .ToList();

        return await BuildViewModelsAsync(featureModuleId, settingsList, parentViewModel);
    }

    // Card fields read off the catalog SCOPE go stale on survivors when the scope moves: HasBattery (DC half
    // for other hardware), CrossGroupInfoMessage (scope-filtered children), CompatibilityMessage (version
    // badge), DependencyWarning, and TechnicalDetails option links.
    public async Task RefreshScopeDerivedStateAsync(IEnumerable<SettingItemViewModel> settings)
    {
        var liveBuild = LiveBuild();
        var scope = _scopeProvider.Current;
        foreach (var viewModel in settings)
        {
            bool refreshDetails = false;
            if (viewModel.SupportsSeparateACDC)
            {
                bool hadBattery = viewModel.HasBattery;
                await _enricher.DetectBatteryAsync(viewModel);
                if (viewModel.HasBattery != hadBattery)
                {
                    viewModel.ComputeBadgeState();
                    refreshDetails = true;
                }
            }

            if (viewModel.Setting is { } setting)
            {
                var crossGroupInfoMessage = _settingLocalizationService.BuildCrossGroupInfoMessage(setting);
                if (crossGroupInfoMessage != viewModel.CrossGroupInfoMessage)
                {
                    viewModel.CrossGroupInfoMessage = crossGroupInfoMessage;
                    viewModel.UpdateStatusBanner(viewModel.SelectedValue);
                }

                viewModel.SetCompatibilityMessage(
                    LocalizeCompatibilityMessage(AvailabilityCompatibility.ForScope(setting.Availability, scope, liveBuild)));

                if (refreshDetails || HasSettingRelations(setting))
                    viewModel.RefreshTechnicalDetails();
            }
            else if (refreshDetails)
            {
                viewModel.RefreshTechnicalDetails();
            }

            await viewModel.RefreshDependencyWarningAsync();
        }
    }

    private static bool HasSettingRelations(Setting setting) =>
        setting.States.Any(state => state.Links.Count > 0 || state.Controls is { Count: > 0 });

    // The card build shared by the full feature load and the incremental subset load.
    private async Task<ObservableCollection<SettingItemViewModel>> BuildViewModelsAsync(
        string featureModuleId,
        IReadOnlyList<Setting> settingsList,
        ISettingsFeatureViewModel? parentViewModel)
    {
        var settingViewModels = new ObservableCollection<SettingItemViewModel>();

        var showTechnicalDetails = _userPreferencesService.GetPreference(
            Core.Features.Common.Constants.UserPreferenceKeys.ShowTechnicalDetails, false);

        _logService.Log(LogLevel.Debug, $"Getting batch states for {settingsList.Count} settings in {featureModuleId}");
        // Detection reads the registry synchronously, so it runs on the pool; the await brings the view model
        // build back onto the UI thread.
        var batchStates = await Task.Run(() => _settingStateProvider.GetStatesAsync(settingsList));

        var liveBuild = LiveBuild();
        var scope = _scopeProvider.Current;

        foreach (var setting in settingsList)
        {
            if (batchStates.TryGetValue(setting.Id, out var settingState) && !settingState.Success)
            {
                _logService.Log(LogLevel.Debug, $"Skipping setting '{setting.Id}': {settingState.ErrorMessage}");
                continue;
            }

            var currentState = batchStates.TryGetValue(setting.Id, out var s) ? s : new SettingStateResult();

            var crossGroupInfoMessage = _settingLocalizationService.BuildCrossGroupInfoMessage(setting);

            var viewModel = await _viewModelFactory.CreateAsync(setting, currentState, parentViewModel, crossGroupInfoMessage, LocalizeCompatibilityMessage(AvailabilityCompatibility.ForScope(setting.Availability, scope, liveBuild)), liveBuild);
            viewModel.IsTechnicalDetailsGloballyVisible = showTechnicalDetails;
            settingViewModels.Add(viewModel);
        }

        return settingViewModels;
    }

    public async Task<Dictionary<string, SettingStateResult>> RefreshSettingStatesAsync(
        IEnumerable<SettingItemViewModel> settings)
    {
        var settingsList = settings.ToList();

        // Re-source the catalog Settings for this refresh from the catalog registry, keyed by each VM's owning
        // feature module and filtered to the VMs on screen - the same registry + scope as the initial load, so
        // the settings are identical.
        var wantedIds = new HashSet<string>(settingsList.Select(s => s.SettingId));
        var catalogSettings = settingsList
            .Select(s => s.ParentFeatureViewModel?.ModuleId)
            .Where(m => !string.IsNullOrEmpty(m))
            .Distinct()
            .SelectMany(m => _catalogSettingsRegistry.GetByFeature(m!, _scopeProvider.Current))
            .Where(c => wantedIds.Contains(c.Id))
            .GroupBy(c => c.Id)
            .Select(g => g.First())
            .ToList();

        if (catalogSettings.Count == 0)
            return new Dictionary<string, SettingStateResult>();

        return await Task.Run(() => _settingStateProvider.GetStatesAsync(catalogSettings));
    }

    // The compatibility message arrives raw from the catalog derivation
    // (AvailabilityCompatibility.DeriveCompatibilityMessage; format: "Compatibility_Key|Arg1|Arg2..."). Localize it
    // here before passing it to the factory. A non-Compatibility_
    // message (incl. null) is returned unchanged.
    private string? LocalizeCompatibilityMessage(string? message)
    {
        if (message is { } compatKey && compatKey.StartsWith("Compatibility_"))
        {
            var parts = compatKey.Split('|');
            var key = parts[0];
            if (parts.Length > 1)
            {
                var args = parts.Skip(1).ToArray();
                try
                {
                    var format = _localization.GetString(key);
                    return string.Format(format, args);
                }
                catch
                {
                    return _localization.GetString(key);
                }
            }
            return _localization.GetString(key);
        }
        return message;
    }

    // Read ONCE per load (cached before the VM loop), not per setting.
    private WinBuild LiveBuild() =>
        new(_windowsVersionService.GetWindowsBuildNumber(), _windowsVersionService.GetWindowsBuildRevision());
}
