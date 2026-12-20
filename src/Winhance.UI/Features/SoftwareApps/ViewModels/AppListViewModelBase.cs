using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.WinUI.Collections;
using Winhance.UI.Glyphs;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Utils;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.ViewModels;
using Winhance.UI.Features.SoftwareApps.Models;

namespace Winhance.UI.Features.SoftwareApps.ViewModels;

public sealed partial class AppGroupLabel : ObservableObject
{
    [ObservableProperty]
    public partial string Text { get; internal set; } = string.Empty;
}

public record AppCategory(string GroupName, string DisplayName, Icon SectionIcon, IReadOnlyList<AppItemViewModel> Apps)
{
    public AppGroupLabel Header { get; internal set; } = new() { Text = DisplayName };

    // A group's accessible name is its ToString.
    public override string ToString() => Header.Text;

    // A new list makes a view rebuild every row it shows and jump back to the top. Rows update in place, so a view
    // swaps its list only when a row came, went or moved.
    public static bool SameLayout(IReadOnlyList<AppCategory> current, IReadOnlyList<AppCategory> rebuilt) =>
        current.Count == rebuilt.Count
        && current.Zip(rebuilt).All(pair => pair.First.GroupName == pair.Second.GroupName
            && pair.First.DisplayName == pair.Second.DisplayName
            && pair.First.Apps.SequenceEqual(pair.Second.Apps));
}

// How an update run ended. UpdatesKnown is the scan after it: only then does a row without an update mean it updated.
public readonly record struct AppUpdateRun(bool Started, bool Cancelled, bool UpdatesKnown);

public abstract partial class AppListViewModelBase : BaseViewModel, ISelectAllSource
{
    private static readonly string[] BaseVisibleRowProperties =
    [
        nameof(IsAllSelected), nameof(IsAllSelectedInstalled), nameof(IsAllSelectedNotInstalled), nameof(IsAllSelectedWithUpdates),
        nameof(UpdatesCount), nameof(HasUpdates), nameof(SelectAllWithUpdatesLabel),
    ];

    private static readonly string[] BaseLocalizedProperties =
    [
        nameof(SelectAllLabel), nameof(SelectAllInstalledLabel), nameof(SelectAllNotInstalledLabel), nameof(SelectAllWithUpdatesLabel),
        nameof(StatusText),
    ];

    protected readonly IInstalledAppsService _installedAppsService;
    protected readonly ITaskProgressService _progressService;
    protected readonly ILogService _logService;
    protected readonly IDialogService _dialogService;
    protected readonly ILocalizationService _localizationService;
    protected readonly IDispatcherService _dispatcherService;
    protected readonly IThemeService _themeService;
    protected readonly IAppIconResolver? _iconResolver;
    protected readonly IIgnoredAppUpdatesService? _ignoredAppUpdates;

    private readonly object _loadGate = new();
    private Task? _loadTask;
    private bool _changingSelection;

    internal (string Property, bool Descending)? TableColumnSort { get; set; }

    protected AppListViewModelBase(
        IInstalledAppsService installedAppsService,
        ITaskProgressService progressService,
        ILogService logService,
        IDialogService dialogService,
        ILocalizationService localizationService,
        IDispatcherService dispatcherService,
        IThemeService themeService,
        IAppIconResolver? iconResolver = null,
        IIgnoredAppUpdatesService? ignoredAppUpdates = null)
    {
        _installedAppsService = installedAppsService;
        _progressService = progressService;
        _logService = logService;
        _dialogService = dialogService;
        _localizationService = localizationService;
        _dispatcherService = dispatcherService;
        _themeService = themeService;
        _iconResolver = iconResolver;
        _ignoredAppUpdates = ignoredAppUpdates;

        _localizationService.LanguageChanged += OnLanguageChanged;
        if (_ignoredAppUpdates is not null)
            _ignoredAppUpdates.Changed += OnIgnoredAppUpdatesChanged;

        Items = new ObservableCollection<AppItemViewModel>();
        ItemsView = new AdvancedCollectionView(Items, true);
        ItemsView.Filter = FilterItem;
        AppSortHelper.ApplySortDescriptions(ItemsView, SortMode);

        StatusKey = string.Empty;
        // Must come after ItemsView: OnSearchTextChanged uses it.
        SearchText = string.Empty;
    }

    public ObservableCollection<AppItemViewModel> Items { get; }
    public AdvancedCollectionView ItemsView { get; }

    [ObservableProperty]
    public partial IReadOnlyList<AppCategory> Groups { get; protected set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsContentReady))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsContentReady))]
    public partial bool IsInitialized { get; protected set; }

    // When a scan last read every installed app's update; a scheduled check skips a read this recent.
    public DateTime? UpdatesReadUtc { get; protected set; }

    // The tab shows only its loader until this is true, on the first load and on every refresh.
    public bool IsContentReady => IsInitialized && !IsLoading;

    public virtual bool IsWorkingInBackground => false;

    // Held as a key so a language switch re-reads it.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial string StatusKey { get; protected set; }

    public string StatusText => StatusKey.Length == 0 ? string.Empty : _localizationService.GetString(StatusKey);

    [ObservableProperty]
    public partial string SearchText { get; set; }

    partial void OnSearchTextChanged(string value)
    {
        RefreshFilter();
        OnSearchTextUpdated(value);
    }

    [ObservableProperty]
    public partial AppSortMode SortMode { get; set; } = AppSortMode.NameAscInstalledFirst;

    partial void OnSortModeChanged(AppSortMode value)
    {
        AppSortHelper.ApplySortDescriptions(ItemsView, value);
        RebuildGroups();
    }

    [ObservableProperty]
    public partial AppFilter Filter { get; set; }

    partial void OnFilterChanged(AppFilter value) => RefreshFilter();

    [ObservableProperty]
    public partial bool AuthorsIntent { get; set; }

    partial void OnAuthorsIntentChanged(bool value) => ChangeSelection(() =>
    {
        foreach (var item in Items)
            item.AuthorsIntent = value;
    });

    [ObservableProperty]
    public partial bool IsTaskRunning { get; set; }

    public event EventHandler? SelectedItemsChanged;

    public bool HasSelectedItems => Items.Any(a => a.IsSelected);

    public string SelectAllLabel => _localizationService.GetStringOrDefault("Common_SelectAll", "Select All");
    public string SelectAllInstalledLabel => _localizationService.GetStringOrDefault("Common_SelectAll_Installed", "Select All Installed");
    public string SelectAllNotInstalledLabel => _localizationService.GetStringOrDefault("Common_SelectAll_NotInstalled", "Select All Not Installed");
    public string SelectAllWithUpdatesLabel => _localizationService.GetString("Common_SelectAll_WithUpdates", UpdatesCount);

    // The select-all boxes and the update count cover the rows the filter and search show, so they match what the
    // user sees.
    protected IEnumerable<AppItemViewModel> VisibleSelectableItems => Items.Where(a => a.IsSelectable && FilterItem(a));
    private IEnumerable<AppItemViewModel> VisibleUpdatableItems => Items.Where(a => a.SupportsUpdates && FilterItem(a));

    public bool IsAllSelected => SelectAllRows.AreAllSelected(VisibleSelectableItems);
    public bool IsAllSelectedInstalled => SelectAllRows.AreAllSelected(VisibleSelectableItems.Where(CanSelectInstalledRow));
    public bool IsAllSelectedNotInstalled => SelectAllRows.AreAllSelected(VisibleSelectableItems.Where(a => !a.IsInstalled));
    public bool IsAllSelectedWithUpdates => SelectAllRows.AreAllSelected(VisibleSelectableItems.Where(a => a.SupportsUpdates && a.HasUpdate));

    public int UpdatesCount => VisibleUpdatableItems.Count(a => a.HasUpdate);
    public bool HasUpdates => VisibleUpdatableItems.Any(a => a.HasUpdate);

    [RelayCommand]
    private void ToggleSelectAll() => ChangeSelection(() => SelectAllRows.Toggle(VisibleSelectableItems));

    [RelayCommand]
    private void ToggleSelectAllInstalled() =>
        ChangeSelection(() => SelectAllRows.Toggle(VisibleSelectableItems.Where(CanSelectInstalledRow)));

    [RelayCommand]
    private void ToggleSelectAllNotInstalled() =>
        ChangeSelection(() => SelectAllRows.Toggle(VisibleSelectableItems.Where(a => !a.IsInstalled)));

    [RelayCommand]
    private void ToggleSelectAllWithUpdates() =>
        ChangeSelection(() => SelectAllRows.Toggle(VisibleSelectableItems.Where(a => a.SupportsUpdates && a.HasUpdate)));

    [RelayCommand]
    public void ClearSelections() => ChangeSelection(() =>
    {
        foreach (var item in Items)
            item.IsSelected = false;
    });

    // Each tick or status change re-scans every row for the select-all boxes, so a change across the list notifies
    // once, at the end.
    public void ChangeSelection(Action change)
    {
        _changingSelection = true;
        try
        {
            change();
        }
        finally
        {
            _changingSelection = false;
        }
        NotifySelectionStateChanged();
    }

    protected void NotifySelectionStateChanged()
    {
        RefreshSelectionCounts();
        OnPropertyChanged(nameof(HasSelectedItems));
        NotifyVisibleRowsChanged();
        SelectedItemsChanged?.Invoke(this, EventArgs.Empty);
    }

    protected void NotifyVisibleRowsChanged()
    {
        foreach (var name in BaseVisibleRowProperties)
            OnPropertyChanged(name);
    }

    protected void RefreshFilter()
    {
        using (ItemsView.DeferRefresh())
        {
            ItemsView.RefreshFilter();
        }
        RebuildGroups();
        NotifyVisibleRowsChanged();
    }

    // Empty until the load finishes: listed earlier, every app still reads not installed, so the cards sort by name
    // behind the loader and jump when the status check re-sorts them installed first.
    protected void RebuildGroups()
    {
        IReadOnlyList<AppCategory> rebuilt = !IsInitialized
            ? []
            : Filter == AppFilter.IgnoredUpdates ? BuildIgnoredUpdatesGroups() : BuildGroups();
        if (AppCategory.SameLayout(Groups, rebuilt))
            return;

        // Compact lines can survive a change lower down in their section. Keep their header binding alive.
        var headers = Groups.ToDictionary(group => group.GroupName, group => group.Header);
        foreach (var group in rebuilt)
        {
            if (headers.TryGetValue(group.GroupName, out var header))
                group.Header = header;
        }

        // The table still lists individual groups and types when the other views combine ignored updates.
        _tableGroups = rebuilt.SelectMany(group => group.Apps).GroupBy(TableGroupKey).ToList();
        foreach (var rows in _tableGroups)
        {
            // A row's group key never changes. Reuse one label so a click updates even a large group just once.
            var label = rows.First().TableSelection;
            foreach (var app in rows)
                app.TableSelection = label;
        }
        Groups = rebuilt;
        RefreshSelectionCounts();
    }

    private IReadOnlyList<IGrouping<string, AppItemViewModel>> _tableGroups = [];

    protected virtual string TableGroupKey(AppItemViewModel app) => app.GroupName;

    private void RefreshSelectionCounts()
    {
        foreach (var group in Groups)
            group.Header.Text = group.DisplayName + SelectionSuffix(group.Apps);
        foreach (var rows in _tableGroups)
            rows.First().TableSelection.Text = SelectionSuffix(rows);
    }

    private static string SelectionSuffix(IEnumerable<AppItemViewModel> apps)
    {
        int count = apps.Count(app => app.IsSelected);
        return count == 0 ? string.Empty : $" ({count})";
    }

    private IReadOnlyList<AppCategory> BuildIgnoredUpdatesGroups()
    {
        var ignored = ItemsView.Cast<AppItemViewModel>().ToList();
        return ignored.Count == 0
            ? []
            : [new AppCategory("IgnoredUpdates", _localizationService.GetString("SoftwareApps_Group_IgnoredUpdates"), Icon.Prohibited, ignored)];
    }

    protected bool FilterItem(object obj)
    {
        if (obj is AppItemViewModel app)
        {
            var passesFilter = Filter switch
            {
                AppFilter.Installed => app.IsInstalled,
                AppFilter.UpdatesAvailable => app.HasUpdate,
                AppFilter.IgnoredUpdates => app.IsUpdateIgnored,
                _ => true,
            };
            return passesFilter && MatchesSearch(app);
        }
        return true;
    }

    protected virtual bool MatchesSearch(AppItemViewModel app) =>
        SearchHelper.MatchesSearchTerm(SearchText, app.Name, app.Description, app.Id);

    protected virtual bool CanSelectInstalledRow(AppItemViewModel app) => app.IsInstalled;

    protected virtual bool ApplyThemeAdaptationToIcons => false;

    protected virtual IEnumerable<string> AdditionalLocalizedProperties => [];

    protected virtual void OnSearchTextUpdated(string value) { }

    protected virtual void OnDisposeManaged() { }

    protected abstract string LoadingStatusKey { get; }

    protected abstract string NoSelectionTitleKey { get; }

    protected abstract IReadOnlyList<AppCategory> BuildGroups();

    protected abstract Task FetchDefinitionsAsync();

    protected abstract Task LoadInitialStatusAsync();

    protected abstract Task RecheckCoreAsync();

    protected abstract Task<bool> RefreshAfterUpdateAsync();

    public abstract Task InstallOrUpdateSelectedFromTabAsync();

    public abstract Task RemoveSelectedFromTabAsync();

    public Task LoadItemsAsync() => LoadAppsAndCheckInstallationStatusAsync();

    // Exactly once, idempotent: startup triggers this from two independent paths (StartupUiCoordinator, and
    // first-run backup-config creation via StartupOrchestrator). An `if (IsInitialized)` guard is not enough -
    // IsInitialized is only set when the load FINISHES - so two full passes would clobber Items and race over
    // icon-cache .tmp files. The first caller starts the load and every other caller awaits the same Task, on
    // the UI thread with a SynchronizationContext so continuations stay UI-affine.
    [RelayCommand]
    public Task LoadAppsAndCheckInstallationStatusAsync()
    {
        lock (_loadGate)
        {
            return _loadTask ??= _dispatcherService.RunOnUIThreadWithContextAsync(LoadCoreAsync);
        }
    }

    // False before the first load finishes. The updates come from AppUpdateMonitor, which scans once for both tabs.
    public async Task<bool> RecheckInstallationStatusAsync()
    {
        if (!IsInitialized)
        {
            StatusKey = "Progress_WaitForInitialLoad";
            return false;
        }

        StatusKey = LoadingStatusKey;
        IsLoading = true;
        try
        {
            _installedAppsService.Invalidate();
            await RecheckCoreAsync();
            RebuildGroups();
        }
        finally
        {
            IsLoading = false;
        }

        return true;
    }

    protected bool IsBusy => IsTaskRunning || _progressService.IsTaskRunning;

    // No confirmation: an update keeps the app and its settings. Not started when there was nothing to update or
    // another task holds the progress bar. Ticks are the caller's to change.
    public async Task<AppUpdateRun> UpdateAppsAsync(IReadOnlyList<AppItemViewModel> apps, bool askToCloseOpenApps = false)
    {
        if (apps.Count == 0 || IsBusy)
            return default;

        IsTaskRunning = true;
        bool cancelled;
        try
        {
            cancelled = await AppUpdateRunner.RunAsync(apps, _installedAppsService, _progressService, _localizationService, _logService,
                askToCloseOpenApps ? _dialogService : null);
        }
        finally
        {
            IsTaskRunning = false;
        }

        return new AppUpdateRun(Started: true, cancelled, await RefreshAfterUpdateAsync());
    }

    private async Task LoadCoreAsync()
    {
        IsLoading = true;
        StatusKey = LoadingStatusKey;

        try
        {
            ClearItems();
            await FetchDefinitionsAsync();
        }
        catch (Exception ex)
        {
            _logService.LogError("Error loading app definitions", ex);
        }

        try
        {
            await LoadInitialStatusAsync();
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

    protected async Task<List<AppItemViewModel>?> RequireSelectionAsync(string emptyMessageKey)
    {
        var selected = Items.Where(a => a.IsSelected).ToList();
        if (selected.Count > 0) return selected;
        await _dialogService.ShowWarningAsync(
            _localizationService.GetString(emptyMessageKey),
            _localizationService.GetString(NoSelectionTitleKey));
        return null;
    }

    protected async Task<bool> ConfirmInstallAsync(IEnumerable<AppItemViewModel> apps)
    {
        var response = await _dialogService.ShowConfirmationAsync(
            AppOperationConfirmation.Build(AppOperation.Install, apps.Select(a => a.Name), null, _localizationService));
        return response.Confirmed;
    }

    protected async Task InstallOrUpdateSelectedCoreAsync(
        string emptyMessageKey,
        Func<List<AppItemViewModel>, Task> installSelectedAsync)
    {
        if (await RequireSelectionAsync(emptyMessageKey) is not { } selectedItems) return;

        var toUpdate = selectedItems.Where(a => a.HasUpdate).ToList();
        var toInstall = selectedItems.Except(toUpdate).ToList();
        if (toUpdate.Count > 0 && IsBusy)
        {
            await _dialogService.ShowWarningAsync(_localizationService.GetString("ExternalApps_UpdateBusy_Message"));
            return;
        }

        if (toInstall.Count > 0 && !await ConfirmInstallAsync(toInstall))
            return;

        var run = await UpdateAppsAsync(toUpdate, askToCloseOpenApps: true);
        if (run.UpdatesKnown)
        {
            // An app the fresh scan still shows an update for did not update, and stays ticked for another try.
            foreach (var app in toUpdate)
                app.IsSelected = app.HasUpdate;
        }

        if (run.Cancelled || toInstall.Count == 0)
            return;

        await installSelectedAsync(toInstall);
    }

    protected async Task<bool> RunTaskQueueAsync(
        string taskTitleKey,
        string taskTitleFallback,
        Func<IProgress<TaskProgressDetail>, CancellationToken, Action<string>, Task> work,
        string errorKey)
    {
        var current = string.Empty;
        var finished = false;
        IsTaskRunning = true;

        try
        {
            finished = await _dialogService.RunOrShowErrorAsync(_logService, async () =>
            {
                var cancellation = _progressService.StartTask(
                    _localizationService.GetStringOrDefault(taskTitleKey, taskTitleFallback), false);
                var progress = _progressService.CreateDetailedProgress();
                await work(progress, cancellation?.Token ?? CancellationToken.None, name => current = name);
            }, ex => _localizationService.GetString(errorKey, current, ex.Message));
            if (!finished)
                _progressService.FailTask();
        }
        finally
        {
            if (_progressService.IsTaskRunning)
                _progressService.CompleteTask();
            IsTaskRunning = false;
        }

        return finished;
    }

    protected void ReportQueueProgress(
        IProgress<TaskProgressDetail> progress,
        string statusKey,
        string name,
        int index,
        int total,
        string? nextName = null) =>
        progress.Report(new TaskProgressDetail
        {
            StatusText = _localizationService.GetString(statusKey, name),
            QueueTotal = total,
            QueueCurrent = index + 1,
            QueueNextItemName = nextName
        });

    public static bool CanToggleIgnoreUpdates(AppItemViewModel? app) => app is { CanToggleIgnoreUpdates: true };

    [RelayCommand(CanExecute = nameof(CanToggleIgnoreUpdates))]
    public async Task ToggleIgnoreUpdatesAsync(AppItemViewModel? app)
    {
        if (app is null || !CanToggleIgnoreUpdates(app) || _ignoredAppUpdates is null)
            return;

        var result = app.IsUpdateIgnored
            ? await _ignoredAppUpdates.AllowAsync(app.UpdateIgnoreKey, app.Id, app.Installed?.Key)
            : await _ignoredAppUpdates.IgnoreAsync(app.UpdateIgnoreKey, app.Name);
        if (!result.Success)
            await _dialogService.ShowErrorAsync(
                _localizationService.GetString("Common_ActionFailed", result.ErrorMessage ?? string.Empty),
                _localizationService.GetString("Settings_IgnoredAppUpdates_Title"));
    }

    private void OnIgnoredAppUpdatesChanged(object? sender, EventArgs e)
    {
        _dispatcherService.RunOnUIThread(() =>
        {
            ChangeSelection(() =>
            {
                foreach (var item in Items)
                {
                    var wasIgnored = item.IsUpdateIgnored;
                    var nowIgnored = item.UpdatesIgnoredBy(_ignoredAppUpdates);
                    item.IsUpdateIgnored = nowIgnored;
                    if (!wasIgnored && nowIgnored && !AuthorsIntent)
                        item.IsSelected = false;
                }
            });

            RefreshFilter();
        });
    }

    protected List<AppItemViewModel> LoadAppsIntoItems(IEnumerable<ItemDefinition> definitions)
    {
        var added = new List<AppItemViewModel>();
        foreach (var definition in definitions)
        {
            var viewModel = new AppItemViewModel(
                definition,
                _localizationService,
                _dispatcherService,
                _themeService)
            {
                AuthorsIntent = AuthorsIntent,
            };
            viewModel.IsUpdateIgnored = viewModel.UpdatesIgnoredBy(_ignoredAppUpdates);
            viewModel.PropertyChanged += Item_PropertyChanged;
            Items.Add(viewModel);
            added.Add(viewModel);
        }
        return added;
    }

    protected void ClearItems()
    {
        foreach (var item in Items)
        {
            item.PropertyChanged -= Item_PropertyChanged;
            item.Dispose();
        }
        Items.Clear();
    }

    protected void RemoveItem(AppItemViewModel item)
    {
        item.PropertyChanged -= Item_PropertyChanged;
        item.Dispose();
        Items.Remove(item);
    }

    protected void FinalizeLoad()
    {
        // IsInitialized first: a handler that throws below must not leave the tab behind its loader for good.
        try
        {
            IsInitialized = true;
            RebuildGroups();
            NotifySelectionStateChanged();
        }
        catch (Exception ex)
        {
            _logService.LogWarning(
                $"Error finalizing ({ex.GetType().FullName}, HRESULT=0x{ex.HResult:X8}): {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    // No-op when no resolver was injected. Started with FireAndForget, which logs a failure: icon resolution must
    // never block the load flow.
    protected async Task ResolveIconsAsync(IReadOnlyList<AppItemViewModel> items)
    {
        if (_iconResolver is null) return;

        var definitions = items.Select(item => item.Definition).ToList();
        await _iconResolver.ResolveBatchAsync(definitions, applyThemeAdaptation: ApplyThemeAdaptationToIcons);

        foreach (var item in items)
            item.NotifyIconChanged();
    }

    // A scan that could not read the updates says nothing about them, so the app keeps the update it had. A changed
    // version means the app was updated since, and its update is gone.
    protected static InstalledApp? KeepKnownUpdate(InstalledApp? previous, InstalledApp? scanned) =>
        previous is { HasUpdate: true } && scanned is { HasUpdate: false }
            && scanned.Key == previous.Key && scanned.Version == previous.Version
            ? previous
            : scanned;

    // A ticked row gaining or losing its update or its install changes what Install and Uninstall will do, like a tick
    // does. A row that changes status or stops being selectable moves between the boxes even while unticked.
    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_changingSelection)
            return;
        if (e.PropertyName == nameof(AppItemViewModel.IsSelected)
            || (e.PropertyName is nameof(AppItemViewModel.HasUpdate) or nameof(AppItemViewModel.IsInstalled)
                && sender is AppItemViewModel { IsSelected: true }))
        {
            NotifySelectionStateChanged();
        }
        else if (e.PropertyName is nameof(AppItemViewModel.HasUpdate) or nameof(AppItemViewModel.IsInstalled)
                 or nameof(AppItemViewModel.IsSelectable))
        {
            NotifyVisibleRowsChanged();
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RebuildGroups();
        foreach (var name in BaseLocalizedProperties)
            OnPropertyChanged(name);
        foreach (var name in AdditionalLocalizedProperties)
            OnPropertyChanged(name);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _localizationService.LanguageChanged -= OnLanguageChanged;
            if (_ignoredAppUpdates is not null)
                _ignoredAppUpdates.Changed -= OnIgnoredAppUpdatesChanged;
            OnDisposeManaged();
            foreach (var item in Items)
            {
                item.PropertyChanged -= Item_PropertyChanged;
                item.Dispose();
            }
        }
        base.Dispose(disposing);
    }
}
