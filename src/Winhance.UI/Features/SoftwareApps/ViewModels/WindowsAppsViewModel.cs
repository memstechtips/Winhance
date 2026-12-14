using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentIcons.Common;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.UI.Features.Common.Interfaces;

namespace Winhance.UI.Features.SoftwareApps.ViewModels;

public partial class WindowsAppsViewModel : AppListViewModelBase, IWindowsAppsItemsProvider
{
    private static readonly string[] WindowsLocalizedProperties =
    [
        nameof(EnableHandedOffNoteText), nameof(RemovalDeferredNoteText),
    ];

    private readonly IWindowsAppsService _windowsAppsService;
    private readonly IAppInstallationService _appInstallationService;
    private readonly IWindowsAppUninstallService _windowsAppUninstallService;

    public WindowsAppsViewModel(
        IWindowsAppsService windowsAppsService,
        IInstalledAppsService installedAppsService,
        IAppInstallationService appInstallationService,
        IWindowsAppUninstallService windowsAppUninstallService,
        ITaskProgressService progressService,
        ILogService logService,
        IDialogService dialogService,
        ILocalizationService localizationService,
        IDispatcherService dispatcherService,
        IThemeService themeService,
        IAppIconResolver? iconResolver = null,
        IIgnoredAppUpdatesService? ignoredAppUpdates = null)
        : base(
            installedAppsService,
            progressService,
            logService,
            dialogService,
            localizationService,
            dispatcherService,
            themeService,
            iconResolver,
            ignoredAppUpdates)
    {
        _windowsAppsService = windowsAppsService;
        _appInstallationService = appInstallationService;
        _windowsAppUninstallService = windowsAppUninstallService;
    }

    // The enable runs in its own window, where Winhance cannot see how it ends.
    [ObservableProperty]
    public partial bool IsEnableHandedOffNoteVisible { get; set; }

    public string EnableHandedOffNoteText => _localizationService.GetString("WindowsApps_EnableHandedOff");

    [ObservableProperty]
    public partial bool IsRemovalDeferredNoteVisible { get; set; }

    public string RemovalDeferredNoteText => _localizationService.GetString("WindowsApps_RemovalDeferred");

    public string SectionAppsHeader => _localizationService.GetStringOrDefault("WindowsApps_Section_Apps", "Windows Apps");
    public string SectionCapabilitiesHeader => _localizationService.GetStringOrDefault("WindowsApps_Section_Capabilities", "Windows Capabilities");
    public string SectionOptionalFeaturesHeader => _localizationService.GetStringOrDefault("WindowsApps_Section_OptionalFeatures", "Windows Optional Features");

    protected override string LoadingStatusKey => "Progress_LoadingWindowsApps";

    // Windows Apps get theme adaptation (backplate crop + light/dark variant synthesis for monochrome system icons).
    protected override bool ApplyThemeAdaptationToIcons => true;

    protected override IEnumerable<string> AdditionalLocalizedProperties => WindowsLocalizedProperties;

    protected override IReadOnlyList<AppCategory> BuildGroups() =>
        new[]
        {
            Section("Apps", SectionAppsHeader, Icon.Apps, a => a.SupportsUpdates),
            Section("Capabilities", SectionCapabilitiesHeader, Icon.PuzzlePiece, a => !string.IsNullOrEmpty(a.Definition.CapabilityName)),
            Section("OptionalFeatures", SectionOptionalFeaturesHeader, Icon.StarSettings, a => !string.IsNullOrEmpty(a.Definition.OptionalFeatureName)),
        }.Where(s => s.Apps.Count > 0).ToList();

    private AppCategory Section(string groupName, string header, Icon icon, Func<AppItemViewModel, bool> kind) =>
        new(groupName, header, icon, AppSortHelper.Order(Items.Where(a => kind(a) && FilterItem(a)), SortMode).ToList());

    protected override async Task LoadCoreAsync()
    {
        IsLoading = true;
        StatusKey = LoadingStatusKey;

        try
        {
            ClearItems();

            var allItems = await _windowsAppsService.GetAppsAsync();
            var apps = allItems.Where(x => x.AppxPackageName?.Length > 0 || (x.WinGetPackageId != null && x.WinGetPackageId.Length > 0));
            var capabilities = allItems.Where(x => !string.IsNullOrEmpty(x.CapabilityName));
            var features = allItems.Where(x => !string.IsNullOrEmpty(x.OptionalFeatureName));

            LoadAppsIntoItems(apps.Concat(capabilities).Concat(features));
        }
        catch (Exception ex)
        {
            _logService.LogError("Error loading app definitions", ex);
        }

        try
        {
            await ScanAsync(Items.Select(item => item.Definition).ToList());
        }
        catch (Exception ex)
        {
            _logService.LogWarning(
                $"Install status check failed, items loaded without status ({ex.GetType().FullName}, HRESULT=0x{ex.HResult:X8}): {ex.Message}");
        }

        FinalizeLoad();

        // Icons fill in after the loader clears: a cold icon cache downloads them, which can take far longer than detection.
        ResolveIconsAsync(Items.ToList()).FireAndForget(_logService);
    }

    // The install status of the given rows and the updates of the apps among them, from one read of the PC. Callers
    // that arrive together share that read; the apply is synchronous, so two of them cannot interleave. False when
    // the scan failed or could not read updates, which leaves each row the update it showed before.
    private async Task<bool> ScanAsync(IReadOnlyList<ItemDefinition> definitions)
    {
        try
        {
            var scan = await _installedAppsService.GetInstalledAppsAsync(definitions, StatusRules.Windows);

            // NotificationDeferrer.Dispose() fires VectorChanged events the bound DataGrid handles by reading its
            // ItemsSource DependencyProperty, and DPs throw WinRT HRESULT off the UI thread.
            await _dispatcherService.RunOnUIThreadAsync(() =>
            {
                Apply(scan);
                return Task.CompletedTask;
            });
            return scan.UpdatesKnown;
        }
        catch (Exception ex)
        {
            _logService.LogError(
                $"Error scanning Windows apps ({ex.GetType().FullName}, HRESULT=0x{ex.HResult:X8}): {ex.Message}", ex);
            return false;
        }
    }

    private void Apply(InstalledAppsScan scan)
    {
        ChangeSelection(() =>
        {
            using (ItemsView.DeferRefresh())
            {
                foreach (var item in Items)
                {
                    if (scan.Status.TryGetValue(item.Definition.Id, out var isInstalled))
                        item.IsInstalled = isInstalled;
                }

                var byCatalogId = scan.Apps.Where(app => app.CatalogId is not null).ToLookup(app => app.CatalogId!);
                foreach (var item in Items.Where(a => a.SupportsUpdates).ToList())
                {
                    var found = WindowsAppUpdate.Pick(byCatalogId[item.Id]);
                    if (!item.IsInstalled)
                    {
                        item.Installed = null;
                    }
                    else if (scan.UpdatesKnown)
                    {
                        item.Installed = found is null ? null
                            : WindowsAppUpdate.Applies(found) ? found
                            : found with { UpdateVia = PackageSources.None, AvailableVersion = null };
                    }
                    else if (found is not null)
                    {
                        var metadata = found with { UpdateVia = PackageSources.None, AvailableVersion = null };
                        item.Installed = KeepKnownUpdate(item.Installed, metadata);
                    }
                    item.IsUpdateIgnored = IsUpdateIgnored(item.Installed?.Key, item.Id);
                }
                if (scan.UpdatesKnown)
                    UpdatesReadUtc = DateTime.UtcNow;

                ItemsView.RefreshFilter();
            }
        });
        RebuildGroups();
    }

    // The apps only: no capability or optional feature is asked for, so DISM does not run. The tray's refresh.
    public Task<bool> RefreshUpdatesAsync() => ScanAsync(Items.Where(a => a.SupportsUpdates).Select(item => item.Definition).ToList());

    protected override Task RecheckCoreAsync() => ScanAsync(Items.Select(item => item.Definition).ToList());

    protected override Task<bool> RefreshAfterUpdateAsync() => RefreshUpdatesAsync();

    public override Task InstallOrUpdateSelectedFromTabAsync() => InstallAppsAsync();

    public override Task RemoveSelectedFromTabAsync() => RemoveAppsAsync();

    [RelayCommand]
    public async Task InstallAppsAsync()
    {
        var selectedItems = Items.Where(a => a.IsSelected).ToList();
        if (selectedItems.Count == 0)
        {
            await _dialogService.ShowWarningAsync(
                _localizationService.GetString("WindowsApps_NoSelection_Install"),
                _localizationService.GetString("WindowsApps_NoSelection_Title"));
            return;
        }

        var toUpdate = selectedItems.Where(a => a.HasUpdate).ToList();
        var toInstall = selectedItems.Except(toUpdate).ToList();
        if (toUpdate.Count > 0 && IsBusy)
        {
            await _dialogService.ShowWarningAsync(_localizationService.GetString("ExternalApps_UpdateBusy_Message"));
            return;
        }

        if (toInstall.Count > 0)
        {
            var r = await _dialogService.ShowConfirmationAsync(
                AppOperationConfirmation.Build(AppOperation.Install, toInstall.Select(a => a.Name).ToList(), null, _localizationService));
            if (!r.Confirmed) return;
        }

        var run = await UpdateAppsAsync(toUpdate, askToCloseOpenApps: true);
        if (run.UpdatesKnown)
        {
            // An app the fresh scan still shows an update for did not update, and stays ticked for another try.
            foreach (var app in toUpdate)
                app.IsSelected = app.HasUpdate;
        }

        if (run.Cancelled || toInstall.Count == 0)
            return;

        await InstallSelectedAsync(toInstall);
    }

    private async Task InstallSelectedAsync(List<AppItemViewModel> selectedItems)
    {
        var servicingApps = selectedItems.Where(a => !a.SupportsUpdates).ToList();
        var installApps = selectedItems.Except(servicingApps).ToList();
        int queueTotal = installApps.Count + (servicingApps.Count > 0 ? 1 : 0);

        var failedNames = new List<string>();
        var current = string.Empty;
        IsTaskRunning = true;
        IsEnableHandedOffNoteVisible = false;

        try
        {
            var finished = await _dialogService.RunOrShowErrorAsync(_logService, async () =>
            {
                var cancellation = _progressService.StartTask(_localizationService.GetStringOrDefault("Progress_Task_InstallingWindowsApps", "Installing Windows Apps"), false);
                var progress = _progressService.CreateDetailedProgress();

                for (int i = 0; i < installApps.Count; i++)
                {
                    if (_progressService.ConsumeSkipNextRequest())
                        continue;

                    var app = installApps[i];
                    current = app.Name;
                    var nextName = i + 1 < installApps.Count ? installApps[i + 1].Name : null;
                    progress.Report(new TaskProgressDetail
                    {
                        StatusText = _localizationService.GetString("Progress_Installing", app.Name),
                        QueueTotal = queueTotal,
                        QueueCurrent = i + 1,
                        QueueNextItemName = nextName
                    });

                    var result = await _appInstallationService.InstallAppAsync(app.Definition, progress, shouldRemoveFromBloatScript: true);
                    if (result.Success && result.Result)
                        app.IsInstalled = true;
                    else if (!cancellation.IsCancellationRequested)
                        failedNames.Add(app.Name);
                }

                current = string.Join(", ", servicingApps.Select(a => a.Name));
                IsEnableHandedOffNoteVisible = servicingApps.Count > 0
                    && await DispatchEnableBatchAsync(servicingApps, progress, queueTotal);
            }, ex => _localizationService.GetString("Progress_WinGet_InstallationError", current, ex.Message));
            if (!finished)
                _progressService.FailTask();
        }
        finally
        {
            if (_progressService.IsTaskRunning)
            {
                _progressService.CompleteTask();
            }
            IsTaskRunning = false;
        }

        await RefreshAfterOperationAsync();

        if (failedNames.Count > 0)
            await _dialogService.ShowWarningAsync(
                _localizationService.GetString("WindowsApps_InstallFailed", string.Join("\n", failedNames)));
    }

    // Features and capabilities go into ONE window for the whole batch, named in the progress line, and
    // it is always the last queue slot. Nothing is marked installed here: the enable runs where Winhance
    // cannot see it, so only the detection pass in RefreshAfterOperationAsync may flip a pill.
    private async Task<bool> DispatchEnableBatchAsync(
        List<AppItemViewModel> apps,
        IProgress<TaskProgressDetail> progress,
        int queueTotal)
    {
        var names = string.Join(", ", apps.Select(a => a.Name));
        progress.Report(new TaskProgressDetail
        {
            StatusText = _localizationService.GetString("Progress_Installing", names),
            QueueTotal = queueTotal,
            QueueCurrent = queueTotal
        });

        var result = await _appInstallationService.EnableServicingBatchAsync(
            apps.Select(a => a.Definition).ToList(), progress);
        if (result.Success)
            return true;

        _logService.LogError($"Failed to start the enable for: {names}");
        return false;
    }

    public async Task<(bool Confirmed, bool SaveScripts)> ShowRemovalSummaryAndConfirm()
    {
        var selectedItems = Items.Where(a => a.IsSelected).ToList();
        if (selectedItems.Count == 0) return (true, true);

        var checkboxText = _localizationService.GetString("Dialog_SaveRemovalScripts");
        var r = await _dialogService.ShowConfirmationAsync(
            AppOperationConfirmation.Build(AppOperation.Remove, selectedItems.Select(a => a.Definition), checkboxText, _localizationService, _localizationService.GetString("Dialog_SaveRemovalScripts_Description")));
        bool confirmed = r.Confirmed;
        bool checkboxChecked = r.CheckboxChecked;
        return (confirmed, checkboxChecked);
    }

    public async Task RemoveApps(bool skipConfirmation = false, bool saveRemovalScripts = true)
    {
        var selectedItems = Items.Where(a => a.IsSelected).ToList();
        if (selectedItems.Count == 0) return;

        if (!skipConfirmation)
        {
            var checkboxText = _localizationService.GetString("Dialog_SaveRemovalScripts");
            var r = await _dialogService.ShowConfirmationAsync(
                AppOperationConfirmation.Build(AppOperation.Remove, selectedItems.Select(a => a.Definition), checkboxText, _localizationService, _localizationService.GetString("Dialog_SaveRemovalScripts_Description")));
            bool confirmed = r.Confirmed;
            bool checkboxChecked = r.CheckboxChecked;
            if (!confirmed) return;
            saveRemovalScripts = checkboxChecked;
        }

        await RemoveAppsInternalAsync(selectedItems, saveRemovalScripts);
    }

    [RelayCommand]
    public async Task RemoveAppsAsync()
    {
        var selectedItems = Items.Where(a => a.IsSelected).ToList();
        if (selectedItems.Count == 0)
        {
            await _dialogService.ShowWarningAsync(
                _localizationService.GetString("WindowsApps_NoSelection_Remove"),
                _localizationService.GetString("WindowsApps_NoSelection_Title"));
            return;
        }

        var checkboxText = _localizationService.GetString("Dialog_SaveRemovalScripts");
        var r = await _dialogService.ShowConfirmationAsync(
            AppOperationConfirmation.Build(AppOperation.Remove, selectedItems.Select(a => a.Definition), checkboxText, _localizationService, _localizationService.GetString("Dialog_SaveRemovalScripts_Description")));
        bool confirmed = r.Confirmed;
        bool saveScripts = r.CheckboxChecked;
        if (!confirmed) return;

        await RemoveAppsInternalAsync(selectedItems, saveScripts);
    }

    private async Task RemoveAppsInternalAsync(List<AppItemViewModel> selectedItems, bool saveRemovalScripts = true)
    {
        IsTaskRunning = true;
        IsRemovalDeferredNoteVisible = false;

        try
        {
            await _dialogService.RunOrShowErrorAsync(_logService, async () =>
            {
                var definitions = selectedItems.Select(a => a.Definition).ToList();
                var result = await _windowsAppUninstallService.UninstallAppsInParallelAsync(definitions, saveRemovalScripts);

                if (result.Success)
                {
                    // A deferred removal has not happened yet, so nothing is marked uninstalled.
                    IsRemovalDeferredNoteVisible = !string.IsNullOrEmpty(result.InfoMessage);
                    if (!IsRemovalDeferredNoteVisible)
                    {
                        foreach (var item in selectedItems)
                        {
                            item.IsInstalled = false;
                        }
                    }
                }
            }, ex => _localizationService.GetString("Progress_WinGet_UninstallationError",
                string.Join(", ", selectedItems.Select(a => a.Name)), ex.Message));
        }
        finally
        {
            IsTaskRunning = false;
        }

        await RefreshAfterOperationAsync();
    }

    private async Task RefreshAfterOperationAsync()
    {
        _installedAppsService.Invalidate();
        await ScanAsync(Items.Select(item => item.Definition).ToList());
        RebuildGroups();
        ClearSelections();
    }
}
