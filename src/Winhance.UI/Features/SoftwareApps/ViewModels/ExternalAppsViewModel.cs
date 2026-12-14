using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentIcons.Common;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.UI.Features.Common.Interfaces;

namespace Winhance.UI.Features.SoftwareApps.ViewModels;

public partial class ExternalAppsViewModel : AppListViewModelBase, IExternalAppsItemsProvider
{
    private static readonly string[] ExternalLocalizedProperties =
    [
        nameof(ChocolateyNoteText), nameof(PackageSearchStatus),
    ];

    private static readonly Dictionary<string, Icon> CategoryIcons = new()
    {
        ["Browsers"] = Icon.Globe,
        ["Compression"] = Icon.FolderZip,
        ["Customization Utilities"] = Icon.Color,
        ["Development Apps"] = Icon.Code,
        ["Document Viewers"] = Icon.DocumentText,
        ["File & Disk Management"] = Icon.HardDrive,
        ["Gaming"] = Icon.Games,
        ["Imaging"] = Icon.Camera,
        ["Messaging, Email & Calendar"] = Icon.Mail,
        ["Multimedia (Audio & Video)"] = Icon.Video,
        ["Online Storage & Backup"] = Icon.Cloud,
        ["Optical Disc Tools"] = Icon.Target,
        ["Other Utilities"] = Icon.Toolbox,
        ["Privacy & Security"] = Icon.LockClosed,
        ["Remote Access"] = Icon.DesktopArrowRight,
        ["Runtimes & Dependencies"] = Icon.WindowConsole,
        [OtherInstalledItem.GroupName] = Icon.Apps,
        [WinGetPackageItem.GroupName] = Icon.Search,
        [ChocoPackageItem.GroupName] = Icon.Box,
    };

    private const int PackageSearchMinLength = 3;
    private static readonly TimeSpan PackageSearchDelay = TimeSpan.FromMilliseconds(500);

    private readonly IExternalAppsService _externalAppsService;
    private readonly IAppInstallationService _appInstallationService;
    private readonly IStagedAppInstaller _stagedAppInstaller;
    private readonly IInstallOptionsService _installOptionsService;
    private CancellationTokenSource? _packageSearchCts;

    public ExternalAppsViewModel(
        IExternalAppsService externalAppsService,
        IInstalledAppsService installedAppsService,
        IAppInstallationService appInstallationService,
        IStagedAppInstaller stagedAppInstaller,
        IInstallOptionsService installOptionsService,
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
        _externalAppsService = externalAppsService;
        _appInstallationService = appInstallationService;
        _stagedAppInstaller = stagedAppInstaller;
        _installOptionsService = installOptionsService;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorkingInBackground))]
    public partial bool IsSearchingPackages { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorkingInBackground))]
    public partial bool IsScanningInstalledApps { get; set; }

    public override bool IsWorkingInBackground => IsSearchingPackages || IsScanningInstalledApps;

    // Held as a key and a count so a language switch re-reads it.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PackageSearchStatus))]
    [NotifyPropertyChangedFor(nameof(HasPackageSearchStatus))]
    public partial string PackageSearchStatusKey { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PackageSearchStatus))]
    public partial int PackageSearchFoundCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PackageSearchStatus))]
    public partial int PackageSearchPickCount { get; private set; }

    public string PackageSearchStatus => PackageSearchStatusKey switch
    {
        "" => string.Empty,
        "ExternalApps_PackageSearch_Found" => _localizationService.GetString(
            PackageSearchFoundCount == 1 ? "ExternalApps_PackageSearch_Found_One" : "ExternalApps_PackageSearch_Found",
            PackageSearchFoundCount),
        "ExternalApps_PackageSearch_FoundWithPicks" => _localizationService.GetString(
            (PackageSearchFoundCount, PackageSearchPickCount) switch
            {
                (1, 1) => "ExternalApps_PackageSearch_FoundWithPicks_One_OnePick",
                (1, _) => "ExternalApps_PackageSearch_FoundWithPicks_One",
                (_, 1) => "ExternalApps_PackageSearch_FoundWithPicks_OnePick",
                _ => "ExternalApps_PackageSearch_FoundWithPicks",
            },
            PackageSearchFoundCount,
            PackageSearchPickCount),
        "ExternalApps_PackageSearch_NoneWithPicks" => _localizationService.GetString(
            PackageSearchPickCount == 1 ? "ExternalApps_PackageSearch_NoneWithPicks_One" : "ExternalApps_PackageSearch_NoneWithPicks",
            PackageSearchPickCount),
        var key => _localizationService.GetString(key),
    };

    public bool HasPackageSearchStatus => PackageSearchStatusKey.Length > 0;

    // Search covers Chocolatey only through choco itself, so without it the results are winget's alone.
    [ObservableProperty]
    public partial bool IsChocolateyNoteVisible { get; set; }

    public string ChocolateyNoteText => _localizationService.GetString("ExternalApps_ChocolateyNotInstalled");

    public bool HasSelectedInstalledItems => Items.Any(a => a.IsSelected && a.IsInstalled);

    protected override string LoadingStatusKey => "Progress_LoadingExternalApps";

    protected override IEnumerable<string> AdditionalLocalizedProperties => ExternalLocalizedProperties;

    protected override IReadOnlyList<AppCategory> BuildGroups() =>
        Items.Where(a => FilterItem(a))
            .GroupBy(a => a.GroupName)
            .Where(g => !string.IsNullOrEmpty(g.Key))
            .OrderBy(g => GroupRank(g.Key))
            .ThenBy(g => g.Key)
            .Select(group => new AppCategory(group.Key, group.First().CategoryDisplayName,
                CategoryIcons.GetValueOrDefault(group.Key, Icon.Toolbox), AppSortHelper.Order(group, SortMode).ToList()))
            .ToList();

    // The catalog's categories, then the apps it does not list, then search results.
    private static int GroupRank(string group) => group switch
    {
        OtherInstalledItem.GroupName => 1,
        WinGetPackageItem.GroupName => 2,
        ChocoPackageItem.GroupName => 3,
        _ => 0,
    };

    protected override bool CanSelectInstalledRow(AppItemViewModel app) =>
        app.IsInstalled && !WinhancePackageIdentity.IsSelf(app.Definition);

    // Search picks are the current results plus earlier ticked ones, so the text filter never hides them.
    protected override bool MatchesSearch(AppItemViewModel app) =>
        PackageSearchItem.Is(app.Id) || base.MatchesSearch(app);

    protected override void OnSearchTextUpdated(string value) => StartPackageSearch(value);

    private void StartPackageSearch(string query)
    {
        var cts = new CancellationTokenSource();
        var previous = Interlocked.Exchange(ref _packageSearchCts, cts);
        previous?.Cancel();
        previous?.Dispose();

        if (!IsInitialized)
            return;

        query = query.Trim();
        if (query.Length < PackageSearchMinLength)
        {
            IsSearchingPackages = false;
            IsChocolateyNoteVisible = false;
            PackageSearchStatusKey = string.Empty;
            ShowSearchResults([]);
            return;
        }

        SearchPackagesAfterDelayAsync(query, cts.Token).FireAndForget(_logService);
    }

    private async Task SearchPackagesAfterDelayAsync(string query, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(PackageSearchDelay, cancellationToken);
            await SearchPackagesAsync(query, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // A newer keystroke started its own search.
        }
    }

    internal async Task SearchPackagesAsync(string query, CancellationToken cancellationToken)
    {
        IsSearchingPackages = true;
        PackageSearchStatusKey = "ExternalApps_PackageSearch_Searching";
        try
        {
            var result = await _externalAppsService.SearchPackagesAsync(query, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            IsChocolateyNoteVisible = !result.SearchedChocolatey;
            var (found, picks) = ShowSearchResults(result.Items);
            PackageSearchFoundCount = found;
            PackageSearchPickCount = picks;
            PackageSearchStatusKey = (found, picks) switch
            {
                (0, 0) => "ExternalApps_PackageSearch_None",
                (0, _) => "ExternalApps_PackageSearch_NoneWithPicks",
                (_, 0) => "ExternalApps_PackageSearch_Found",
                _ => "ExternalApps_PackageSearch_FoundWithPicks",
            };
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
                IsSearchingPackages = false;
        }
    }

    // Ticked results stay so a pick survives the next search; unticked ones make way for the new results. A result
    // the PC already has as another installed app is that app, so it is not listed twice. Returns how many results
    // show and how many earlier picks show beside them.
    private (int Found, int Picks) ShowSearchResults(IReadOnlyList<ItemDefinition> results)
    {
        var stale = Items.Where(item => PackageSearchItem.Is(item.Id) && !item.IsSelected).ToList();
        using (ItemsView.DeferRefresh())
        {
            foreach (var item in stale)
                RemoveItem(item);
        }
        if (stale.Count > 0)
            NotifyVisibleRowsChanged();

        var installed = Items.Where(item => item.IsOtherInstalled).Select(item => item.Installed?.WinGetId).OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var shown = results.Where(result => result.WinGetPackageId?.FirstOrDefault() is not { } id || !installed.Contains(id)).ToList();
        AddItems(shown);
        var shownIds = shown.Select(result => result.Id).ToHashSet();
        return (shown.Count, Items.Count(item => PackageSearchItem.Is(item.Id) && !shownIds.Contains(item.Id)));
    }

    // A config file or answer file saves a search pick by its id alone; this rebuilds it so selection can find it. An
    // id an installed app already carries is that app.
    public void AddSearchItems(IEnumerable<string> ids) =>
        AddItems(ids.Where(id => Items.All(item => item.PackageId != id))
            .Select(PackageSearchItem.FromId).OfType<ItemDefinition>().ToList());

    private void AddItems(IReadOnlyList<ItemDefinition> definitions)
    {
        var newDefinitions = definitions
            .Where(definition => Items.All(item => item.Id != definition.Id))
            .DistinctBy(definition => definition.Id)
            .ToList();
        var added = LoadAppsIntoItems(newDefinitions);
        RebuildGroups();
        if (added.Count == 0)
            return;

        NotifySelectionStateChanged();
        CheckAddedAsync(added).FireAndForget(_logService);
        ResolveIconsAsync(added).FireAndForget(_logService);
    }

    protected override async Task LoadCoreAsync()
    {
        IsLoading = true;
        StatusKey = LoadingStatusKey;

        try
        {
            ClearItems();

            var allItems = await _externalAppsService.GetAppsAsync();
            LoadAppsIntoItems(allItems);
        }
        catch (Exception ex)
        {
            _logService.LogError("Error loading app definitions", ex);
        }

        // The unavailable-app lookup runs beside the scan, and the rows are hidden once the scan says which are installed.
        try
        {
            var unavailable = FindUnavailableAsync();
            await RefreshInstalledAppsAsync();
            HideUnavailable(await unavailable);
        }
        catch (Exception ex)
        {
            _logService.LogWarning($"Install status check failed, items loaded without status: {ex.Message}");
        }

        FinalizeLoad();

        // Resolve icons in the background — never block the load flow. Callers such
        // as config-import review-mode setup await LoadItemsAsync, and the icon
        // pipeline is network-bound (rate-limit retries can run for over a minute).
        // Awaiting it here would keep the import command's task pending that whole time,
        // leaving the Import Config button greyed out.
        ResolveIconsAsync(Items.ToList()).FireAndForget(_logService);
    }

    // One read of the PC gives every catalog app its status, version and update, and lists the installed apps the
    // catalog does not. Callers that arrive together share that read; the apply is synchronous, so two of them cannot
    // interleave. False when the scan failed, which leaves the rows as they were, or when it listed the apps without
    // knowing their updates, which leaves each row the update it showed before.
    public async Task<bool> RefreshInstalledAppsAsync()
    {
        IsScanningInstalledApps = true;
        try
        {
            // An installed app the catalog does not list takes its status from the scan's app list.
            var definitions = Items.Where(item => !item.IsOtherInstalled).Select(item => item.Definition).ToList();
            var scan = await _installedAppsService.GetInstalledAppsAsync(definitions, StatusRules.External);
            ApplyStatus(Items, scan.Status);
            MergeInstalledApps(scan.Apps, scan.UpdatesKnown);
            if (scan.UpdatesKnown)
                UpdatesReadUtc = DateTime.UtcNow;
            return scan.UpdatesKnown;
        }
        catch (Exception ex)
        {
            _logService.LogError("Error scanning installed apps", ex);
            return false;
        }
        finally
        {
            IsScanningInstalledApps = false;
        }
    }

    // Rows added after the load (search picks, a config's apps) take their status from the same kind of read.
    private async Task CheckAddedAsync(IReadOnlyList<AppItemViewModel> added)
    {
        try
        {
            var scan = await _installedAppsService.GetInstalledAppsAsync(added.Select(item => item.Definition).ToList(), StatusRules.External);
            ApplyStatus(added, scan.Status);
            RefreshFilter();
        }
        catch (Exception ex)
        {
            _logService.LogError("Error checking installation status", ex);
        }
    }

    private void ApplyStatus(IEnumerable<AppItemViewModel> items, IReadOnlyDictionary<string, bool> status) => ChangeSelection(() =>
    {
        using (ItemsView.DeferRefresh())
        {
            foreach (var item in items)
            {
                if (status.TryGetValue(item.Definition.Id, out var isInstalled))
                    item.IsInstalled = isInstalled;
            }
        }
    });

    private void MergeInstalledApps(IReadOnlyList<InstalledApp> apps, bool updatesKnown)
    {
        var byCatalogId = apps.Where(app => app.CatalogId is not null).DistinctBy(app => app.CatalogId).ToDictionary(app => app.CatalogId!);
        var others = apps.Where(app => app.CatalogId is null).DistinctBy(app => app.Key).ToDictionary(app => app.Key);

        // An app a catalog row or a search pick already shows stays on that row and gets no row of its own.
        var shownElsewhere = new Dictionary<AppItemViewModel, InstalledApp>();
        foreach (var item in Items.Where(item => !item.IsOtherInstalled && !byCatalogId.ContainsKey(item.Id)))
        {
            if (others.Values.FirstOrDefault(other => IsSameApp(item, other)) is { } match)
            {
                shownElsewhere[item] = match;
                others.Remove(match.Key);
            }
        }

        using (ItemsView.DeferRefresh())
        {
            foreach (var gone in Items.Where(item => item.IsOtherInstalled && !others.ContainsKey(item.Id)).ToList())
                RemoveItem(gone);
        }

        var listed = Items.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        LoadAppsIntoItems(others.Values.Where(app => !listed.Contains(app.Key)).Select(OtherInstalledItem.Create));
        foreach (var item in Items)
        {
            var installed = item.IsOtherInstalled ? others[item.Id]
                : byCatalogId.GetValueOrDefault(item.Id) ?? shownElsewhere.GetValueOrDefault(item);
            item.Installed = updatesKnown ? installed : KeepKnownUpdate(item.Installed, installed);
            item.IsUpdateIgnored = IsUpdateIgnored(item.Installed?.Key, item.Id);
        }

        RefreshFilter();
        NotifySelectionStateChanged();
    }

    // The scan left this app without a catalog id. A shared package id says it is the row's app whatever the row's
    // status reads; a shared name only counts for a row already detected as installed.
    private static bool IsSameApp(AppItemViewModel item, InstalledApp app)
    {
        var definition = item.Definition;
        return (app.WinGetId is { } winGetId && definition.WinGetPackageId?.Contains(winGetId, StringComparer.OrdinalIgnoreCase) == true)
            || (app.MsStoreId is { } storeId && string.Equals(definition.MsStoreId, storeId, StringComparison.OrdinalIgnoreCase))
            || (app.PackageName is { } packageName && definition.AppxPackageName?.Contains(packageName, StringComparer.OrdinalIgnoreCase) == true)
            || (item.IsInstalled && string.Equals(definition.Name, app.Name, StringComparison.OrdinalIgnoreCase));
    }

    private Task<IReadOnlyCollection<string>> FindUnavailableAsync() => _externalAppsService.GetUnavailableAppIdsAsync(
        Items.Where(item => !item.IsOtherInstalled).Select(item => item.Definition).ToList());

    // An installed app stays: it can still be uninstalled, and this PC is proof it once installed.
    private void HideUnavailable(IReadOnlyCollection<string>? unavailable)
    {
        if (unavailable is not { Count: > 0 })
            return;

        using (ItemsView.DeferRefresh())
        {
            foreach (var item in Items.Where(item => unavailable.Contains(item.Id) && !item.IsInstalled).ToList())
                RemoveItem(item);
        }

        RebuildGroups();
        NotifySelectionStateChanged();
    }

    protected override Task RecheckCoreAsync() => RefreshInstalledAppsAsync();

    protected override Task<bool> RefreshAfterUpdateAsync() => RefreshInstalledAppsAsync();

    public override Task InstallOrUpdateSelectedFromTabAsync() => InstallOrUpdateSelectedAsync();

    public override Task RemoveSelectedFromTabAsync() => UninstallAppsAsync();

    public async Task InstallApps(bool skipConfirmation = false)
    {
        var selectedItems = Items.Where(a => a.IsSelected).ToList();
        if (selectedItems.Count == 0) return;

        if (!skipConfirmation && !await ConfirmInstallAsync(selectedItems))
            return;

        await InstallAppsInternalAsync(selectedItems);
    }

    [RelayCommand]
    public async Task InstallAppsAsync()
    {
        var selectedItems = Items.Where(a => a.IsSelected).ToList();
        if (selectedItems.Count == 0)
        {
            await _dialogService.ShowWarningAsync(
                _localizationService.GetString("ExternalApps_NoSelection_Install"),
                _localizationService.GetString("ExternalApps_NoSelection_Title"));
            return;
        }

        if (!await ConfirmInstallAsync(selectedItems))
            return;

        await InstallAppsInternalAsync(selectedItems);
    }

    // What the Install button runs: ticked apps with an update are updated, the rest go through install. Updates run
    // first so the install's own refresh is the last word on which rows stay ticked. Only installs are confirmed.
    // Cancelling the updates cancels the installs too.
    public async Task InstallOrUpdateSelectedAsync()
    {
        var selectedItems = Items.Where(a => a.IsSelected).ToList();
        if (selectedItems.Count == 0)
        {
            await _dialogService.ShowWarningAsync(
                _localizationService.GetString("ExternalApps_NoSelection_Install"),
                _localizationService.GetString("ExternalApps_NoSelection_Title"));
            return;
        }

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

        if (run.Cancelled)
            return;

        if (toInstall.Count > 0)
            await InstallAppsInternalAsync(toInstall);
    }

    private async Task<bool> ConfirmInstallAsync(List<AppItemViewModel> apps)
    {
        var response = await _dialogService.ShowConfirmationAsync(
            AppOperationConfirmation.Build(AppOperation.Install, apps.Select(a => a.Name), null, _localizationService));
        return response.Confirmed;
    }

    private async Task InstallAppsInternalAsync(List<AppItemViewModel> selectedItems)
    {
        var notInstalled = await InstallQueueAsync(
            selectedItems,
            (app, progress) => _appInstallationService.InstallAppAsync(app.Definition, progress, shouldRemoveFromBloatScript: false),
            []);

        await RefreshKeepingFailedCheckedAsync(selectedItems, notInstalled.Apps);

        if (notInstalled.Failed.Count > 0)
            await _dialogService.ShowWarningAsync(
                _localizationService.GetString("ExternalApps_InstallFailed", string.Join("\n", notInstalled.Failed)));
    }

    public async Task InstallOnNewPcAsync(IReadOnlyList<string> ids, string? ownInstallersFolder)
    {
        var filteredIds = new List<string>(ids.Count);
        foreach (var id in ids)
        {
            if (WinhancePackageIdentity.IsSelf(id))
            {
                _logService.LogInformation($"Skipping self-installation of '{id}' during new-PC app installation");
                continue;
            }
            filteredIds.Add(id);
        }

        if (!IsInitialized)
            await LoadItemsAsync();

        AddSearchItems(filteredIds);
        foreach (var item in Items)
            item.IsSelected = filteredIds.Contains(item.Id);

        var apps = Items.Where(a => a.IsSelected).ToList();
        var unknownIds = filteredIds.Where(id => Items.All(item => item.Id != id)).ToList();
        IReadOnlyList<StagedInstaller> ownInstallers = ownInstallersFolder is null
            ? []
            : _stagedAppInstaller.FindAll(ownInstallersFolder);

        var notInstalled = await InstallQueueAsync(
            apps,
            (app, progress) => _appInstallationService.InstallOnNewPcAsync(app.Definition, progress),
            ownInstallers);
        await RefreshKeepingFailedCheckedAsync(apps, notInstalled.Apps);

        var notInstalledNames = notInstalled.Apps.Select(a =>
                notInstalled.Reasons.TryGetValue(a.Id, out var reason) ? $"{a.Name} ({reason})" : a.Name)
            .Concat(notInstalled.OwnInstallers.Select(i => i.Name))
            .Concat(unknownIds)
            .ToList();
        var total = apps.Count + unknownIds.Count + ownInstallers.Count;
        var title = _localizationService.GetString("ExternalApps_NewPc_Title");
        if (notInstalledNames.Count == 0)
        {
            await _dialogService.ShowInformationAsync(
                _localizationService.GetString("ExternalApps_NewPc_Done"), title);
        }
        else
        {
            var message = _localizationService.GetString(
                "ExternalApps_NewPc_Failed", total - notInstalledNames.Count, total, string.Join("\n", notInstalledNames));
            await _dialogService.ShowWarningAsync(message, title);
        }
    }

    // Failed apps stay checked so Install Selected Items retries them.
    private async Task RefreshKeepingFailedCheckedAsync(List<AppItemViewModel> apps, List<AppItemViewModel> notInstalled)
    {
        _installedAppsService.Invalidate();
        await RefreshInstalledAppsAsync();

        foreach (var app in apps)
            app.IsSelected = notInstalled.Contains(app);

        NotifySelectionStateChanged();
    }

    // Returns what did not install. Rows, not names: two rows can share a name. Failed names only what was tried
    // and failed, not what a skip or a cancel left behind.
    private async Task<(List<AppItemViewModel> Apps, List<StagedInstaller> OwnInstallers, List<string> Failed, Dictionary<string, string> Reasons)> InstallQueueAsync(
        List<AppItemViewModel> apps,
        Func<AppItemViewModel, IProgress<TaskProgressDetail>, Task<OperationResult<bool>>> installApp,
        IReadOnlyList<StagedInstaller> ownInstallers)
    {
        var names = apps.Select(a => a.Name).Concat(ownInstallers.Select(i => i.Name)).ToList();
        var failedApps = new List<AppItemViewModel>(apps);
        var failedInstallers = new List<StagedInstaller>(ownInstallers);
        var triedAndFailed = new List<string>();
        var failureReasons = new Dictionary<string, string>(StringComparer.Ordinal);
        var current = string.Empty;

        IsTaskRunning = true;

        try
        {
            var finished = await _dialogService.RunOrShowErrorAsync(_logService, async () =>
            {
                var cancellation = _progressService.StartTask(_localizationService.GetStringOrDefault("Progress_Task_InstallingExternalApps", "Installing External Apps"), false);
                var progress = _progressService.CreateDetailedProgress();

                for (int i = 0; i < names.Count; i++)
                {
                    if (_progressService.ConsumeSkipNextRequest())
                        continue;

                    current = names[i];
                    progress.Report(new TaskProgressDetail
                    {
                        StatusText = _localizationService.GetString("Progress_Installing", names[i]),
                        QueueTotal = names.Count,
                        QueueCurrent = i + 1,
                        QueueNextItemName = i + 1 < names.Count ? names[i + 1] : null
                    });

                    if (i < apps.Count)
                    {
                        var result = await installApp(apps[i], progress);
                        if (result.Success && result.Result)
                        {
                            apps[i].IsInstalled = true;
                            failedApps.Remove(apps[i]);
                        }
                        else if (!cancellation.IsCancellationRequested)
                        {
                            var reason = result.ErrorMessage?.Trim();
                            if (!string.IsNullOrEmpty(reason))
                            {
                                failureReasons[apps[i].Id] = reason;
                                triedAndFailed.Add($"{names[i]} ({reason})");
                            }
                            else
                            {
                                triedAndFailed.Add(names[i]);
                            }
                        }
                    }
                    else
                    {
                        var installer = ownInstallers[i - apps.Count];
                        if (await _stagedAppInstaller.InstallAsync(installer, progress, cancellation.Token))
                            failedInstallers.Remove(installer);
                        else if (!cancellation.IsCancellationRequested)
                            triedAndFailed.Add(names[i]);
                    }
                }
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

        return (failedApps, failedInstallers, triedAndFailed, failureReasons);
    }

    [RelayCommand]
    public async Task UninstallAppsAsync()
    {
        var selectedItems = Items.Where(a => a.IsSelected).ToList();
        if (selectedItems.Count == 0)
        {
            await _dialogService.ShowWarningAsync(
                _localizationService.GetString("ExternalApps_NoSelection_Uninstall"),
                _localizationService.GetString("ExternalApps_NoSelection_Title"));
            return;
        }

        var itemNames = selectedItems.Select(a => a.Name).ToList();
        var r = await _dialogService.ShowConfirmationAsync(
            AppOperationConfirmation.Build(AppOperation.Remove, itemNames, null, _localizationService));
        bool confirmed = r.Confirmed;
        if (!confirmed) return;

        IsTaskRunning = true;
        string current = string.Empty;
        var failed = new List<AppItemViewModel>();
        var finished = false;

        try
        {
            finished = await _dialogService.RunOrShowErrorAsync(_logService, async () =>
            {
                var cancellation = _progressService.StartTask(_localizationService.GetStringOrDefault("Progress_Task_UninstallingExternalApps", "Uninstalling External Apps"), false);
                var progress = _progressService.CreateDetailedProgress();

                for (int i = 0; i < selectedItems.Count; i++)
                {
                    if (_progressService.ConsumeSkipNextRequest())
                        continue;

                    var app = selectedItems[i];
                    current = app.Name;
                    var nextName = i + 1 < selectedItems.Count ? selectedItems[i + 1].Name : null;
                    progress.Report(new TaskProgressDetail
                    {
                        StatusText = _localizationService.GetString("Progress_Uninstalling", app.Name),
                        QueueTotal = selectedItems.Count,
                        QueueCurrent = i + 1,
                        QueueNextItemName = nextName
                    });

                    var result = await _externalAppsService.UninstallAppAsync(app.Definition, progress);
                    if (result.Success && result.Result)
                        app.IsInstalled = false;
                    else if (!cancellation.IsCancellationRequested)
                        failed.Add(app);
                }
            }, ex => _localizationService.GetString("Progress_WinGet_UninstallationError", current, ex.Message));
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

        // A run that threw has already shown its error dialog.
        if (finished && failed.Count > 0)
            await _dialogService.ShowWarningAsync(UninstallFailedMessage(failed));
    }

    // The rescan tells an app that was never on this PC apart from one whose uninstaller ran and left it in place.
    private string UninstallFailedMessage(List<AppItemViewModel> failed)
    {
        var notFound = failed.Where(a => !a.IsInstalled).Select(a => a.Name).ToList();
        var stillInstalled = failed.Where(a => a.IsInstalled).Select(a => a.Name).ToList();
        var sections = new List<string>();
        if (notFound.Count > 0)
            sections.Add(_localizationService.GetString("ExternalApps_UninstallNotFound", string.Join("\n", notFound)));
        if (stillInstalled.Count > 0)
            sections.Add(_localizationService.GetString("ExternalApps_UninstallFailed", string.Join("\n", stillInstalled)));
        return string.Join("\n\n", sections);
    }

    private async Task RefreshAfterOperationAsync()
    {
        _installedAppsService.Invalidate();
        await RefreshInstalledAppsAsync();
        ClearSelections();
    }

    [RelayCommand]
    public async Task EditDefaultInstallOptionsAsync()
    {
        var choice = await _dialogService.ShowInstallOptionsDialogAsync(null, new InstallOptionsChoice(false, _installOptionsService.Defaults));
        if (choice is not null)
            await _installOptionsService.SetDefaultsAsync(choice.Options);
    }

    [RelayCommand(CanExecute = nameof(CanEditInstallOptions))]
    public async Task EditInstallOptionsAsync(AppItemViewModel? app)
    {
        if (app is null)
            return;

        var current = _installOptionsService.ForApp(app.Id) is { } own
            ? new InstallOptionsChoice(false, own)
            : new InstallOptionsChoice(true, _installOptionsService.Defaults);
        var choice = await _dialogService.ShowInstallOptionsDialogAsync(app.Name, current);
        if (choice is not null)
            await _installOptionsService.SetForAppAsync(app.Id, choice.FollowsDefaults ? null : choice.Options);
    }

    // The options only reach winget and Chocolatey; a Store-only app installs the one way the Store allows.
    public static bool CanEditInstallOptions(AppItemViewModel? app) =>
        app?.Definition is { } definition
        && (definition.WinGetPackageId is { Length: > 0 } || !string.IsNullOrEmpty(definition.ChocoPackageId));

    protected override void OnDisposeManaged()
    {
        var search = Interlocked.Exchange(ref _packageSearchCts, null);
        search?.Cancel();
        search?.Dispose();
    }
}
