using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.ViewModels;
using Winhance.UI.Features.SoftwareApps.Models;
using Winhance.UI.Features.SoftwareApps.Services;
using Winhance.Core.Features.Common.Constants;

namespace Winhance.UI.Features.SoftwareApps.ViewModels;

public partial class SoftwareAppsViewModel : BaseViewModel
{
    private static readonly string[] LocalizedProperties =
    [
        nameof(PageTitle), nameof(PageDescription), nameof(SearchPlaceholder), nameof(WindowsAppsTabText), nameof(ExternalAppsTabText),
        nameof(PackageSearchPlaceholder), nameof(BuilderWindowsAppsBannerText), nameof(BuilderExternalAppsBannerText),
        nameof(InstallButtonText), nameof(PrimaryActionText), nameof(RemoveButtonText), nameof(RefreshButtonText),
        nameof(InstallOptionsButtonText), nameof(ViewModeTableTooltip), nameof(ViewModeCardTooltip), nameof(ViewModeCompactTooltip),
        nameof(ViewMenuText), nameof(SortInstalledFirstText), nameof(SortNameAscText), nameof(SortNameDescText),
        nameof(SortTableHintText), nameof(FilterAllText), nameof(FilterInstalledText), nameof(FilterUpdatesText),
        nameof(ExportListText), nameof(ExportSelectedListText), nameof(ColumnHeaderUpdate), nameof(ColumnHeaderName), nameof(ColumnHeaderDescription),
        nameof(ColumnHeaderType), nameof(ColumnHeaderStatus), nameof(ColumnHeaderInstallable), nameof(ColumnHeaderGroup),
        nameof(ColumnHeaderVersion), nameof(ColumnHeaderInstalledOn), nameof(ColumnHeaderSize),
        nameof(ReviewWindowsAppsBannerText), nameof(ReviewExternalAppsBannerText),
    ];

    private static readonly string[] ModeProperties =
    [
        nameof(IsBuilderModeActive), nameof(IsInstallAccent), nameof(IsRemoveAccent), nameof(BuilderWindowsAppsBannerText),
        nameof(BuilderExternalAppsBannerText), nameof(CanFilterUpdates),
    ];

    private readonly ILocalizationService _localizationService;
    private readonly ILogService _logService;
    private readonly IDialogService _dialogService;
    private readonly IUserPreferencesService _userPreferencesService;
    private readonly IConfigReviewModeService _configReviewModeService;
    private readonly IConfigReviewBadgeService _configReviewBadgeService;
    private readonly IFileSystemService _fileSystemService;
    private readonly IApplicationModeService _applicationModeService;
    private readonly IFilePickerService _filePicker;
    private readonly AppUpdateMonitor _updateMonitor;
    private bool _isSubscribed;
    private WinhanceMode _lastMode;
    private AppFilter _savedFilter;

    public SoftwareAppsViewModel(
        WindowsAppsViewModel windowsAppsViewModel,
        ExternalAppsViewModel externalAppsViewModel,
        ILocalizationService localizationService,
        ILogService logService,
        IDialogService dialogService,
        IUserPreferencesService userPreferencesService,
        IConfigReviewModeService configReviewModeService,
        IConfigReviewBadgeService configReviewBadgeService,
        IFileSystemService fileSystemService,
        IApplicationModeService applicationModeService,
        IFilePickerService filePicker,
        AppUpdateMonitor updateMonitor)
    {
        WindowsAppsViewModel = windowsAppsViewModel;
        ExternalAppsViewModel = externalAppsViewModel;
        _localizationService = localizationService;
        _logService = logService;
        _dialogService = dialogService;
        _userPreferencesService = userPreferencesService;
        _configReviewModeService = configReviewModeService;
        _configReviewBadgeService = configReviewBadgeService;
        _fileSystemService = fileSystemService;
        _applicationModeService = applicationModeService;
        _filePicker = filePicker;
        _updateMonitor = updateMonitor;

        // SearchText first: the tab-change handlers forward it to the child ViewModels.
        SearchText = string.Empty;
        IsWindowsAppsTabSelected = true;
    }

    public WindowsAppsViewModel WindowsAppsViewModel { get; }
    public ExternalAppsViewModel ExternalAppsViewModel { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RemoveButtonText), nameof(IsLoading), nameof(CurrentInstallAction), nameof(CurrentRemoveAction),
        nameof(IsInstallAccent), nameof(IsRemoveAccent))]
    public partial bool IsWindowsAppsTabSelected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RemoveButtonText), nameof(IsLoading), nameof(CurrentInstallAction), nameof(CurrentRemoveAction),
        nameof(IsInstallAccent), nameof(IsRemoveAccent))]
    public partial bool IsExternalAppsTabSelected { get; set; }

    // A config review chooses an action for the ticked apps instead of running one.
    public bool IsActionButtonVisible => !IsInReviewMode;

    public bool CanFilterUpdates => _applicationModeService.Capabilities().AppliesToSystem;

    [ObservableProperty]
    public partial string SearchText { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCardView), nameof(IsTableView), nameof(IsCompactView), nameof(IsSortEnabled))]
    public partial SoftwareAppsViewMode ViewMode { get; set; } = SoftwareAppsViewMode.Card;

    public bool IsCardView => ViewMode == SoftwareAppsViewMode.Card;
    public bool IsTableView => ViewMode == SoftwareAppsViewMode.Table;
    public bool IsCompactView => ViewMode == SoftwareAppsViewMode.Compact;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSortInstalledFirst), nameof(IsSortNameAsc), nameof(IsSortNameDesc))]
    public partial AppSortMode SortMode { get; set; } = AppSortMode.NameAscInstalledFirst;

    public bool IsSortInstalledFirst => SortMode == AppSortMode.NameAscInstalledFirst;
    public bool IsSortNameAsc => SortMode == AppSortMode.NameAsc;
    public bool IsSortNameDesc => SortMode == AppSortMode.NameDesc;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActionButtonVisible), nameof(IsSoftwareAppsReviewed))]
    public partial bool IsInReviewMode { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSoftwareAppsReviewed))]
    public partial int WindowsAppsSelectedCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSoftwareAppsReviewed))]
    public partial int ExternalAppsSelectedCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWindowsAppsActionChosen), nameof(IsSoftwareAppsReviewed), nameof(ReviewWindowsAppsBannerText),
        nameof(CurrentInstallAction), nameof(CurrentRemoveAction))]
    public partial bool IsWindowsAppsInstallAction { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWindowsAppsActionChosen), nameof(IsSoftwareAppsReviewed), nameof(ReviewWindowsAppsBannerText),
        nameof(CurrentInstallAction), nameof(CurrentRemoveAction))]
    public partial bool IsWindowsAppsRemoveAction { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExternalAppsActionChosen), nameof(IsSoftwareAppsReviewed), nameof(ReviewExternalAppsBannerText),
        nameof(CurrentInstallAction), nameof(CurrentRemoveAction))]
    public partial bool IsExternalAppsInstallAction { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExternalAppsActionChosen), nameof(IsSoftwareAppsReviewed), nameof(ReviewExternalAppsBannerText),
        nameof(CurrentInstallAction), nameof(CurrentRemoveAction))]
    public partial bool IsExternalAppsRemoveAction { get; set; }

    [ObservableProperty]
    public partial bool CanInstallItems { get; set; }

    [ObservableProperty]
    public partial bool CanRemoveItems { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportSelectedListCommand))]
    public partial bool CanExportSelected { get; set; }

    public bool IsWindowsAppsActionChosen => IsWindowsAppsInstallAction || IsWindowsAppsRemoveAction;
    public bool IsExternalAppsActionChosen => IsExternalAppsInstallAction || IsExternalAppsRemoveAction;

    public bool HasWindowsAppsInConfig => _configReviewBadgeService.IsFeatureInConfig(
        FeatureIds.WindowsApps);
    public bool HasExternalAppsInConfig => _configReviewBadgeService.IsFeatureInConfig(
        FeatureIds.ExternalApps);

    // A section is reviewed when it is not in the config, OR no items are selected (apply nothing), OR an action
    // (Install/Remove) has been chosen.
    public bool IsSoftwareAppsReviewed
    {
        get
        {
            if (!IsInReviewMode) return false;
            bool windowsOk = !HasWindowsAppsInConfig || WindowsAppsSelectedCount == 0 || IsWindowsAppsActionChosen;
            bool externalOk = !HasExternalAppsInConfig || ExternalAppsSelectedCount == 0 || IsExternalAppsActionChosen;
            return windowsOk && externalOk;
        }
    }

    partial void OnIsWindowsAppsInstallActionChanged(bool value)
    {
        if (value && IsWindowsAppsRemoveAction) IsWindowsAppsRemoveAction = false;
        SyncSoftwareAppsReviewedState();
    }

    partial void OnIsWindowsAppsRemoveActionChanged(bool value)
    {
        if (value && IsWindowsAppsInstallAction) IsWindowsAppsInstallAction = false;
        SyncSoftwareAppsReviewedState();
    }

    partial void OnIsExternalAppsInstallActionChanged(bool value)
    {
        if (value && IsExternalAppsRemoveAction) IsExternalAppsRemoveAction = false;
        SyncSoftwareAppsReviewedState();
    }

    partial void OnIsExternalAppsRemoveActionChanged(bool value)
    {
        if (value && IsExternalAppsInstallAction) IsExternalAppsInstallAction = false;
        SyncSoftwareAppsReviewedState();
    }

    private void SyncSoftwareAppsReviewedState()
    {
        _configReviewBadgeService.IsSoftwareAppsReviewed = IsSoftwareAppsReviewed;
        _configReviewBadgeService.NotifyBadgeStateChanged();
    }

    public bool CurrentInstallAction
    {
        get => IsWindowsAppsTabSelected ? IsWindowsAppsInstallAction : IsExternalAppsInstallAction;
        set
        {
            if (IsWindowsAppsTabSelected)
                IsWindowsAppsInstallAction = value;
            else
                IsExternalAppsInstallAction = value;
        }
    }

    public bool CurrentRemoveAction
    {
        get => IsWindowsAppsTabSelected ? IsWindowsAppsRemoveAction : IsExternalAppsRemoveAction;
        set
        {
            if (IsWindowsAppsTabSelected)
                IsWindowsAppsRemoveAction = value;
            else
                IsExternalAppsRemoveAction = value;
        }
    }

    public string PageTitle => _localizationService.GetString("Category_SoftwareApps_Title");
    public string PageDescription => _localizationService.GetString("Category_SoftwareApps_StatusText");
    public string SearchPlaceholder => _localizationService.GetStringOrDefault("Common_Search_Placeholder", "Type here to search...");
    public string WindowsAppsTabText => _localizationService.GetString("SoftwareApps_Tab_WindowsApps");
    public string ExternalAppsTabText => _localizationService.GetString("SoftwareApps_Tab_ExternalApps");
    public string PackageSearchPlaceholder => _localizationService.GetString("ExternalApps_PackageSearch_Placeholder");
    public string InstallButtonText => _localizationService.GetString("SoftwareApps_Button_InstallSelected");

    // On both app tabs the Install button also updates, so its label names what it will do with the ticked rows.
    // Builder and a config review only choose apps to install, whatever this PC has an update for.
    public string PrimaryActionText
    {
        get
        {
            if (!_applicationModeService.Capabilities().AppliesToSystem || !(IsExternalAppsTabSelected || IsWindowsAppsTabSelected))
                return InstallButtonText;

            var items = IsWindowsAppsTabSelected ? WindowsAppsViewModel.Items : ExternalAppsViewModel.Items;
            var selected = items.Where(a => a.IsSelected).ToList();
            var updates = selected.Count(a => a.HasUpdate);
            var key = updates == 0 ? "SoftwareApps_Button_InstallSelected"
                : updates == selected.Count ? "SoftwareApps_Button_UpdateSelected"
                : "SoftwareApps_Button_InstallOrUpdateSelected";
            return _localizationService.GetString(key);
        }
    }

    public string RefreshButtonText => _localizationService.GetString("Button_Refresh");
    public string InstallOptionsButtonText => _localizationService.GetString("ExternalApps_InstallOptions_Button");
    public string InstallOptionsMenuText => _localizationService.GetString("ExternalApps_InstallOptions_Menu");

    public string ViewModeTableTooltip => _localizationService.GetString("ViewMode_Table");
    public string ViewModeCardTooltip => _localizationService.GetString("ViewMode_Card");
    public string ViewModeCompactTooltip => _localizationService.GetString("ViewMode_Compact");

    public string ViewMenuText => _localizationService.GetString("View_Menu");

    public string SortInstalledFirstText => _localizationService.GetStringOrDefault("SoftwareApps_Sort_NameAZInstalledFirst", "Name A-Z (Installed First)");
    public string SortNameAscText => _localizationService.GetStringOrDefault("SoftwareApps_Sort_NameAZ", "Name A-Z");
    public string SortNameDescText => _localizationService.GetStringOrDefault("SoftwareApps_Sort_NameZA", "Name Z-A");

    public string FilterAllText => _localizationService.GetString("SoftwareApps_Filter_All");
    public string FilterInstalledText => _localizationService.GetString("SoftwareApps_ShowInstalledOnly");
    public string FilterUpdatesText => _localizationService.GetString("SoftwareApps_ShowUpdatesOnly");

    public string ExportListText => _localizationService.GetString("SoftwareApps_ExportList");
    public string ExportSelectedListText => _localizationService.GetString("SoftwareApps_ExportSelected");

    public string SortTableHintText => _localizationService.GetStringOrDefault("SoftwareApps_Sort_TableHint", "Sort with the column headers");

    // In Table view sorting is by clicking a column header, so the sort items are disabled there.
    public bool IsSortEnabled => !IsTableView;

    // Table-view column header texts. Applied to the DataGrid columns in code-behind
    // (SoftwareAppsPage.LocalizeColumnHeaders) because CommunityToolkit DataGrid columns
    // live outside the page's compiled-binding tree, and re-applied on language change.
    public string ColumnHeaderName => _localizationService.GetStringOrDefault("SoftwareApps_Column_Name", "Name");
    public string ColumnHeaderDescription => _localizationService.GetStringOrDefault("SoftwareApps_Column_Description", "Description");
    public string ColumnHeaderType => _localizationService.GetStringOrDefault("SoftwareApps_Column_Type", "Type");
    public string ColumnHeaderStatus => _localizationService.GetStringOrDefault("SoftwareApps_Column_Status", "Status");
    public string ColumnHeaderInstallable => _localizationService.GetStringOrDefault("SoftwareApps_Column_Installable", "Installable");
    public string ColumnHeaderGroup => _localizationService.GetStringOrDefault("SoftwareApps_Column_Group", "Group");
    public string ColumnHeaderVersion => _localizationService.GetString("SoftwareApps_Column_Version");
    public string ColumnHeaderUpdate => _localizationService.GetString("SoftwareApps_Column_Update");
    public string ColumnHeaderInstalledOn => _localizationService.GetString("SoftwareApps_Column_InstalledOn");
    public string ColumnHeaderSize => _localizationService.GetString("SoftwareApps_Column_Size");
    private string ColumnHeaderPublisher => _localizationService.GetStringOrDefault("SoftwareApps_Column_Publisher", "Publisher");
    private string ColumnHeaderPackageId => _localizationService.GetStringOrDefault("SoftwareApps_Column_PackageId", "Package ID");

    public string ReviewWindowsAppsBannerText
    {
        get
        {
            if (IsWindowsAppsInstallAction)
                return _localizationService.GetString("Review_Mode_Action_Install");
            if (IsWindowsAppsRemoveAction)
                return _localizationService.GetString("Review_Mode_Action_Remove");
            return _localizationService.GetString("Review_Mode_Select_Action");
        }
    }

    public string ReviewExternalAppsBannerText
    {
        get
        {
            if (IsExternalAppsInstallAction)
                return _localizationService.GetString("Review_Mode_Action_Install");
            if (IsExternalAppsRemoveAction)
                return _localizationService.GetString("Review_Mode_Action_Remove");
            return _localizationService.GetString("Review_Mode_Select_Action");
        }
    }

    public string RemoveButtonText => _localizationService.GetString("SoftwareApps_Button_UninstallSelected");

    public bool IsLoading => IsWindowsAppsTabSelected ? WindowsAppsViewModel.IsLoading : ExternalAppsViewModel.IsLoading;

    partial void OnViewModeChanged(SoftwareAppsViewMode value)
    {
        _userPreferencesService.SetPreferenceAsync(UserPreferenceKeys.SoftwareAppsViewMode, value.ToString()).FireAndForget(_logService);
    }

    partial void OnSortModeChanged(AppSortMode value)
    {
        _userPreferencesService.SetPreferenceAsync(UserPreferenceKeys.SoftwareAppsSortMode, value.ToString()).FireAndForget(_logService);
        WindowsAppsViewModel.SortMode = value;
        ExternalAppsViewModel.SortMode = value;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterAll), nameof(IsFilterInstalled), nameof(IsFilterUpdates))]
    public partial AppFilter CurrentFilter { get; private set; }

    public bool IsFilterAll => CurrentFilter == AppFilter.All;
    public bool IsFilterInstalled => CurrentFilter == AppFilter.Installed;
    public bool IsFilterUpdates => CurrentFilter == AppFilter.UpdatesAvailable;

    // All and Installed apply to both tabs and are remembered. Updates available applies to both tabs for the session
    // only, so _savedFilter keeps the remembered non-updates filter for mode switches.
    // The saved filter is restored first, so a later first load of either tab cannot overwrite this choice with it.
    public void SetFilter(AppFilter value)
    {
        EnsureSubscriptions();
        WindowsAppsViewModel.Filter = value;
        ExternalAppsViewModel.Filter = value;
        if (value != AppFilter.UpdatesAvailable)
        {
            _savedFilter = value;
            _userPreferencesService.SetPreferenceAsync(UserPreferenceKeys.SoftwareAppsFilter, value.ToString()).FireAndForget(_logService);
        }
        NotifyFilterChanged();
    }

    private void NotifyFilterChanged() =>
        CurrentFilter = IsWindowsAppsTabSelected ? WindowsAppsViewModel.Filter : ExternalAppsViewModel.Filter;

    partial void OnSearchTextChanged(string value)
    {
        if (IsWindowsAppsTabSelected)
        {
            WindowsAppsViewModel.SearchText = value;
        }
        else
        {
            ExternalAppsViewModel.SearchText = value;
        }
    }

    partial void OnIsWindowsAppsTabSelectedChanged(bool value)
    {
        if (value)
        {
            IsExternalAppsTabSelected = false;
            WindowsAppsViewModel.SearchText = SearchText;
            ExternalAppsViewModel.SearchText = string.Empty;
        }
        NotifyFilterChanged();
        UpdateButtonStates();
    }

    partial void OnIsExternalAppsTabSelectedChanged(bool value)
    {
        if (value)
        {
            IsWindowsAppsTabSelected = false;
            ExternalAppsViewModel.SearchText = SearchText;
            WindowsAppsViewModel.SearchText = string.Empty;
            InitializeExternalAppsAsync().FireAndForget(_logService);
        }
        NotifyFilterChanged();
        UpdateButtonStates();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        foreach (var name in LocalizedProperties)
            OnPropertyChanged(name);
    }

    private void ChildViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WindowsAppsViewModel.HasSelectedItems) or nameof(WindowsAppsViewModel.IsTaskRunning))
        {
            UpdateButtonStates();
        }
        else if (e.PropertyName == nameof(WindowsAppsViewModel.IsLoading))
        {
            OnPropertyChanged(nameof(IsLoading));
        }
    }

    private void ChildViewModel_SelectedItemsChanged(object? sender, EventArgs e)
    {
        UpdateButtonStates();
        UpdateSelectedCounts();
    }

    private void OnReviewModeChanged(object? sender, EventArgs e)
    {
        IsInReviewMode = _configReviewModeService.IsInReviewMode;

        if (!IsInReviewMode)
        {
            IsWindowsAppsInstallAction = false;
            IsWindowsAppsRemoveAction = false;
            IsExternalAppsInstallAction = false;
            IsExternalAppsRemoveAction = false;
        }

        UpdateButtonStates();
        UpdateSelectedCounts();
    }

    private void UpdateSelectedCounts()
    {
        if (!IsInReviewMode)
        {
            WindowsAppsSelectedCount = 0;
            ExternalAppsSelectedCount = 0;
            return;
        }

        WindowsAppsSelectedCount = WindowsAppsViewModel.Items?.Count(a => a.IsSelected) ?? 0;
        ExternalAppsSelectedCount = ExternalAppsViewModel.Items?.Count(a => a.IsSelected) ?? 0;
        SyncSoftwareAppsReviewedState();
    }

    // Builder mode authors a config without touching this PC, so live install/remove
    // must stay disabled — app checkboxes are serialized into the saved config instead.
    private bool IsBuilderMode => _applicationModeService.CurrentMode == WinhanceMode.Builder;

    public bool IsBuilderModeActive => IsBuilderMode;

    private bool IsAutounattendTarget =>
        IsBuilderMode && _applicationModeService.CurrentBuilderTarget == BuilderTarget.Autounattend;

    // The answer file removes the checked Windows Apps and installs the checked External Apps, so each tab has one
    // action. Its button is drawn in the accent colour and does nothing when clicked; the other stays disabled.
    public bool IsInstallAccent => IsAutounattendTarget && IsExternalAppsTabSelected;

    public bool IsRemoveAccent => IsAutounattendTarget && IsWindowsAppsTabSelected;

    public string BuilderWindowsAppsBannerText =>
        _applicationModeService.CurrentBuilderTarget == BuilderTarget.Autounattend
            ? (_localizationService.GetStringOrDefault("SoftwareApps_Builder_Banner_Autounattend_WindowsApps", "Checked apps will be removed from the Windows image during installation."))
            : (_localizationService.GetStringOrDefault("SoftwareApps_Builder_Banner_Config", "These selections are saved to the config. You choose whether to install or uninstall them when you import."));

    public string BuilderExternalAppsBannerText =>
        _applicationModeService.CurrentBuilderTarget == BuilderTarget.Autounattend
            ? (_localizationService.GetStringOrDefault("SoftwareApps_Builder_Banner_Autounattend_ExternalApps", "Checked apps will be installed for everyone on the new PC after setup."))
            : (_localizationService.GetStringOrDefault("SoftwareApps_Builder_Banner_Config", "These selections are saved to the config. You choose whether to install or uninstall them when you import."));

    private void OnApplicationModeChanged(object? sender, EventArgs e)
    {
        // A search typed in one mode would hide the next mode's apps, e.g. the apps a config being reviewed picks.
        // Builder to Builder is a target switch, not a new mode.
        var mode = _applicationModeService.CurrentMode;
        if (mode != WinhanceMode.Builder || _lastMode != WinhanceMode.Builder)
        {
            SearchText = string.Empty;
        }

        // Ticks made while authoring pick apps for a file, and the leave dialog promises to discard them; kept, they
        // would install or remove those apps on this PC.
        var capabilities = _applicationModeService.Capabilities();
        if (ModeCapabilities.For(_lastMode).AuthorsIntent && !capabilities.AuthorsIntent)
        {
            WindowsAppsViewModel.ClearSelections();
            ExternalAppsViewModel.ClearSelections();
        }
        _lastMode = mode;

        WindowsAppsViewModel.AuthorsIntent = capabilities.AuthorsIntent;
        ExternalAppsViewModel.AuthorsIntent = capabilities.AuthorsIntent;

        // Updates are this PC's, so a mode that picks apps for a file goes back to the remembered filter.
        if (!capabilities.AppliesToSystem && (WindowsAppsViewModel.Filter == AppFilter.UpdatesAvailable
            || ExternalAppsViewModel.Filter == AppFilter.UpdatesAvailable))
        {
            WindowsAppsViewModel.Filter = _savedFilter;
            ExternalAppsViewModel.Filter = _savedFilter;
            NotifyFilterChanged();
        }

        UpdateButtonStates();
        foreach (var name in ModeProperties)
            OnPropertyChanged(name);
    }

    private void UpdateButtonStates()
    {
        bool isAnyTaskRunning = WindowsAppsViewModel.IsTaskRunning || ExternalAppsViewModel.IsTaskRunning;

        // Install/remove touch this PC, so they are gated on the capability rather than on a list of
        // modes — a fourth mode that also must not write is then covered without editing this line.
        // Read from the mode service, which is the source the local IsInReviewMode flag is derived
        // from, so the gate cannot lag behind a transition that has already happened.
        if (!_applicationModeService.Capabilities().AppliesToSystem)
        {
            // A button bound to a command that cannot execute draws disabled, so the accent one must stay executable.
            CanInstallItems = IsInstallAccent;
            CanRemoveItems = IsRemoveAccent;
        }
        else if (IsWindowsAppsTabSelected)
        {
            // Removing an app that is not installed still registers it for continuous removal, so it never comes back.
            var hasSelected = WindowsAppsViewModel.HasSelectedItems;
            CanInstallItems = hasSelected && !isAnyTaskRunning;
            CanRemoveItems = hasSelected && !isAnyTaskRunning;
        }
        else if (IsExternalAppsTabSelected)
        {
            CanInstallItems = ExternalAppsViewModel.HasSelectedItems && !isAnyTaskRunning;
            CanRemoveItems = ExternalAppsViewModel.HasSelectedInstalledItems && !isAnyTaskRunning;
        }
        else
        {
            CanInstallItems = false;
            CanRemoveItems = false;
        }

        CanExportSelected = IsWindowsAppsTabSelected
            ? WindowsAppsViewModel.HasSelectedItems
            : ExternalAppsViewModel.HasSelectedItems;

        OnPropertyChanged(nameof(PrimaryActionText));
        InstallSelectedItemsCommand.NotifyCanExecuteChanged();
        RemoveSelectedItemsCommand.NotifyCanExecuteChanged();
    }

    // Idempotent; called from each Initialize* entry point, so any of them can be the first call without ordering
    // assumptions.
    private void EnsureSubscriptions()
    {
        if (_isSubscribed) return;
        _isSubscribed = true;

        var savedViewMode = _userPreferencesService.GetPreference(UserPreferenceKeys.SoftwareAppsViewMode, "Card");
        ViewMode = savedViewMode switch
        {
            "Compact" => SoftwareAppsViewMode.Compact,
            "Table" => SoftwareAppsViewMode.Table,
            _ => SoftwareAppsViewMode.Card,
        };

        var savedSortMode = _userPreferencesService.GetPreference(UserPreferenceKeys.SoftwareAppsSortMode, "NameAscInstalledFirst");
        SortMode = savedSortMode switch
        {
            "NameAsc" => AppSortMode.NameAsc,
            "NameDesc" => AppSortMode.NameDesc,
            _ => AppSortMode.NameAscInstalledFirst,
        };

        // A preferences file written before SoftwareAppsFilter existed holds the choice as this bool.
        var legacyFilter = _userPreferencesService.GetPreference("SoftwareAppsShowInstalledOnly", false)
            ? nameof(AppFilter.Installed)
            : nameof(AppFilter.All);
        var savedFilter = _userPreferencesService.GetPreference(UserPreferenceKeys.SoftwareAppsFilter, legacyFilter);
        _savedFilter = savedFilter == nameof(AppFilter.Installed) ? AppFilter.Installed : AppFilter.All;
        WindowsAppsViewModel.Filter = _savedFilter;
        ExternalAppsViewModel.Filter = _savedFilter;
        NotifyFilterChanged();

        WindowsAppsViewModel.PropertyChanged += ChildViewModel_PropertyChanged;
        ExternalAppsViewModel.PropertyChanged += ChildViewModel_PropertyChanged;
        WindowsAppsViewModel.SelectedItemsChanged += ChildViewModel_SelectedItemsChanged;
        ExternalAppsViewModel.SelectedItemsChanged += ChildViewModel_SelectedItemsChanged;
        _localizationService.LanguageChanged += OnLanguageChanged;
        _configReviewModeService.ReviewModeChanged += OnReviewModeChanged;
        _applicationModeService.ModeChanged += OnApplicationModeChanged;
        _lastMode = _applicationModeService.CurrentMode;

        WindowsAppsViewModel.AuthorsIntent = _applicationModeService.Capabilities().AuthorsIntent;
        ExternalAppsViewModel.AuthorsIntent = _applicationModeService.Capabilities().AuthorsIntent;
        UpdateButtonStates();
    }

    // A command-line install or config run awaits this alone: it needs the Windows Apps states before it acts.
    public async Task InitializeWindowsAppsAsync()
    {
        EnsureSubscriptions();
        if (!WindowsAppsViewModel.IsInitialized)
        {
            _logService.LogInformation("Loading WindowsAppsViewModel");
            await WindowsAppsViewModel.LoadAppsAndCheckInstallationStatusAsync();
        }
    }

    public async Task InitializeExternalAppsAsync()
    {
        EnsureSubscriptions();
        if (!ExternalAppsViewModel.IsInitialized)
        {
            _logService.LogInformation("Loading ExternalAppsViewModel");
            await ExternalAppsViewModel.LoadAppsAndCheckInstallationStatusAsync();
        }
    }

    public async Task InitializeAsync()
    {
        _logService.LogInformation("InitializeAsync started");

        try
        {
            // External Software loads when its tab is first opened or its apps are first asked for, so its rows,
            // catalog lookups and icons stay out of memory for a visit that never opens it.
            await (IsExternalAppsTabSelected
                ? Task.WhenAll(InitializeWindowsAppsAsync(), InitializeExternalAppsAsync())
                : InitializeWindowsAppsAsync());
            _logService.LogInformation("InitializeAsync completed");
        }
        catch (Exception ex)
        {
            _logService.LogError($"Error in InitializeAsync: {ex.Message}", ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanInstallItems))]
    private async Task InstallSelectedItemsAsync()
    {
        if (!_applicationModeService.Capabilities().AppliesToSystem)
            return;

        if (IsWindowsAppsTabSelected)
        {
            await WindowsAppsViewModel.InstallAppsAsync();
        }
        else if (IsExternalAppsTabSelected)
        {
            await ExternalAppsViewModel.InstallOrUpdateSelectedAsync();
        }
        UpdateButtonStates();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveItems))]
    private async Task RemoveSelectedItemsAsync()
    {
        if (!_applicationModeService.Capabilities().AppliesToSystem)
            return;

        if (IsWindowsAppsTabSelected)
        {
            await WindowsAppsViewModel.RemoveAppsAsync();
        }
        else
        {
            await ExternalAppsViewModel.UninstallAppsAsync();
        }
        UpdateButtonStates();
    }

    public async Task InstallOnNewPcAsync(IReadOnlyList<string> ids, string? ownInstallersFolder)
    {
        SelectExternalAppsTab();
        await InitializeExternalAppsAsync();
        await ExternalAppsViewModel.InstallOnNewPcAsync(ids, ownInstallersFolder);
        UpdateButtonStates();
    }

    [RelayCommand]
    private async Task RefreshInstallationStatusAsync()
    {
        // The tab's recheck drops the cached read and starts a new one, which the monitor's refresh of both tabs shares.
        await _dialogService.RunOrShowErrorAsync(_logService, () =>
        {
            var recheck = IsWindowsAppsTabSelected
                ? WindowsAppsViewModel.RecheckInstallationStatusAsync()
                : ExternalAppsViewModel.RecheckInstallationStatusAsync();
            var refresh = (IsWindowsAppsTabSelected ? WindowsAppsViewModel.IsInitialized : ExternalAppsViewModel.IsInitialized)
                ? RefreshBothTabsAsync()
                : Task.CompletedTask;
            return Task.WhenAll(recheck, refresh);
        }, _ => _localizationService.GetString("Notify_CheckFailed_Message"));
    }

    // The monitor skips a tab that has not loaded, and the tray count it reports must include External Software.
    private async Task RefreshBothTabsAsync()
    {
        await InitializeExternalAppsAsync();
        await _updateMonitor.RefreshAsync();
    }

    [RelayCommand]
    public void SelectWindowsAppsTab()
    {
        IsWindowsAppsTabSelected = true;
    }

    [RelayCommand]
    public void SelectExternalAppsTab()
    {
        IsExternalAppsTabSelected = true;
    }

    // The whole tab, not the filtered view, in the Table view's columns plus publisher and package id, so two exports a
    // month apart compare line by line. A package search result lives only as long as its search, so it is left out
    // unless the PC has it.
    [RelayCommand]
    private Task ExportListAsync() => ExportCsvAsync(selectedOnly: false);

    [RelayCommand(CanExecute = nameof(CanExportSelected))]
    private Task ExportSelectedListAsync() => ExportCsvAsync(selectedOnly: true);

    private async Task ExportCsvAsync(bool selectedOnly)
    {
        var rows = IsWindowsAppsTabSelected
            ? (selectedOnly ? WindowsAppsViewModel.Items.Where(a => a.IsSelected).ToList() : WindowsAppsViewModel.Items.ToList())
            : (selectedOnly ? ExternalAppsViewModel.Items.Where(a => a.IsSelected).ToList() : ExternalAppsViewModel.Items.Where(IsExported).ToList());
        if (selectedOnly && rows.Count == 0)
            return;

        var tab = IsWindowsAppsTabSelected ? "WindowsApps" : "ExternalApps";
        var defaultFileName = selectedOnly
            ? $"Winhance_{tab}_Selected_{DateTime.Now:yyyyMMdd}.csv"
            : $"Winhance_{tab}_{DateTime.Now:yyyyMMdd}.csv";
        var path = _filePicker.PickSavePath(
            _localizationService.GetString(selectedOnly ? "SoftwareApps_ExportSelected_DialogTitle" : "SoftwareApps_ExportList_DialogTitle"),
            "CSV Files",
            "*.csv",
            defaultFileName,
            "csv");
        if (path is null)
            return;

        var columns = IsWindowsAppsTabSelected ? WindowsAppsColumns() : ExternalAppsColumns();
        var csv = AppListCsv.Build(columns, rows);
        try
        {
            // Without the byte-order mark Excel reads the file in the ANSI code page and garbles non-English names.
            await _fileSystemService.WriteAllTextAsync(path, "\uFEFF" + csv);
            _logService.Log(LogLevel.Info, $"Exported the {tab} list to {path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logService.Log(LogLevel.Error, $"Could not export the {tab} list to {path}: {ex.Message}", ex);
            await _dialogService.ShowErrorAsync(ex.Message);
        }
    }

    internal IReadOnlyList<(string Header, Func<AppItemViewModel, string> Value)> WindowsAppsColumns() =>
    [
        (ColumnHeaderName, app => app.Name),
        (ColumnHeaderDescription, app => app.Description),
        (ColumnHeaderType, app => app.ItemTypeDescription),
        (ColumnHeaderGroup, app => app.CategoryDisplayName),
        (ColumnHeaderStatus, app => app.InstalledStatusText),
        (ColumnHeaderInstallable, app => app.ReinstallableStatusText),
        (ColumnHeaderPackageId, app => app.Definition.AppxPackageName?.FirstOrDefault()
            ?? app.Definition.CapabilityName ?? app.Definition.OptionalFeatureName ?? string.Empty),
    ];

    internal IReadOnlyList<(string Header, Func<AppItemViewModel, string> Value)> ExternalAppsColumns() =>
    [
        (ColumnHeaderName, app => app.Name),
        (ColumnHeaderDescription, app => app.Description),
        (ColumnHeaderGroup, app => app.CategoryDisplayName),
        (ColumnHeaderVersion, app => app.Version),
        (ColumnHeaderUpdate, app => app.AvailableVersion),
        (ColumnHeaderInstalledOn, app => app.InstalledOnText),
        (ColumnHeaderSize, app => app.SizeText),
        (ColumnHeaderStatus, app => app.InstalledStatusText),
        (ColumnHeaderPublisher, app => app.Installed?.Publisher ?? string.Empty),
        (ColumnHeaderPackageId, app => app.Definition.WinGetPackageId?.FirstOrDefault() ?? app.Installed?.WinGetId
            ?? app.Definition.MsStoreId ?? app.Installed?.MsStoreId ?? app.Definition.ChocoPackageId
            ?? app.Definition.AppxPackageName?.FirstOrDefault() ?? app.Installed?.PackageName ?? string.Empty),
    ];

    internal static bool IsExported(AppItemViewModel app) => !PackageSearchItem.Is(app.Id) || app.IsInstalled;

    // The tray can call this before the page has ever loaded, and the saved filter read on first load must not
    // replace the one set here.
    public void ShowAppUpdates()
    {
        EnsureSubscriptions();
        var externalLoaded = ExternalAppsViewModel.IsInitialized;
        if (externalLoaded && !ExternalAppsViewModel.HasUpdates && WindowsAppsViewModel.HasUpdates)
        {
            IsWindowsAppsTabSelected = true;
            SetFilter(AppFilter.UpdatesAvailable);
            return;
        }

        IsExternalAppsTabSelected = true;
        SetFilter(AppFilter.UpdatesAvailable);
        // Its updates are unknown until it loads, so it opens on External Software and moves only when the updates
        // turn out to be on Windows Apps alone.
        if (!externalLoaded)
            MoveToWindowsUpdatesWhenLoadedAsync().FireAndForget(_logService);
    }

    private async Task MoveToWindowsUpdatesWhenLoadedAsync()
    {
        await InitializeExternalAppsAsync();
        if (!IsExternalAppsTabSelected || ExternalAppsViewModel.Filter != AppFilter.UpdatesAvailable
            || ExternalAppsViewModel.HasUpdates || !WindowsAppsViewModel.HasUpdates)
            return;

        IsWindowsAppsTabSelected = true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _localizationService.LanguageChanged -= OnLanguageChanged;
            _configReviewModeService.ReviewModeChanged -= OnReviewModeChanged;
            _applicationModeService.ModeChanged -= OnApplicationModeChanged;
            WindowsAppsViewModel.PropertyChanged -= ChildViewModel_PropertyChanged;
            ExternalAppsViewModel.PropertyChanged -= ChildViewModel_PropertyChanged;
            WindowsAppsViewModel.SelectedItemsChanged -= ChildViewModel_SelectedItemsChanged;
            ExternalAppsViewModel.SelectedItemsChanged -= ChildViewModel_SelectedItemsChanged;
        }
        base.Dispose(disposing);
    }
}
