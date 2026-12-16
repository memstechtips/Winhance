using System.ComponentModel;
using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Collections;
using CommunityToolkit.WinUI.UI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Controls;
using Winhance.UI.Features.Common.Helpers;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Utilities;
using Winhance.UI.Features.SoftwareApps.ViewModels;

namespace Winhance.UI.Features.SoftwareApps.Controls;

public sealed partial class AppTabView : UserControl
{
    private const int MaxHeaderFrames = 600;

    private readonly IDispatcherService _dispatcherService = App.Services.GetRequiredService<IDispatcherService>();
    private readonly ILogService _logService = App.Services.GetRequiredService<ILogService>();
    private readonly Dictionary<DataGrid, Action> _headerUnwires = [];
    private Task _listRestore = Task.CompletedTask;
    private double _textScale = 1.0;
    private int _lineColumns;
    private bool _stoppedTracking;
    private AppListViewModelBase? _subscribedTab;
    private SoftwareAppsViewModel? _subscribedParent;

    public static readonly DependencyProperty TabKeyProperty =
        DependencyProperty.Register(nameof(TabKey), typeof(string), typeof(AppTabView), new PropertyMetadata(string.Empty));

    public string TabKey
    {
        get => (string)GetValue(TabKeyProperty);
        set => SetValue(TabKeyProperty, value);
    }

    public static readonly DependencyProperty ShownViewProperty =
        DependencyProperty.Register(nameof(ShownView), typeof(string), typeof(AppTabView), new PropertyMetadata(string.Empty));

    public string ShownView
    {
        get => (string)GetValue(ShownViewProperty);
        set => SetValue(ShownViewProperty, value);
    }

    public static readonly DependencyProperty TabViewModelProperty =
        DependencyProperty.Register(nameof(TabViewModel), typeof(AppListViewModelBase), typeof(AppTabView), new PropertyMetadata(null, OnSourceChanged));

    public AppListViewModelBase? TabViewModel
    {
        get => (AppListViewModelBase?)GetValue(TabViewModelProperty);
        set => SetValue(TabViewModelProperty, value);
    }

    public static readonly DependencyProperty ParentViewModelProperty =
        DependencyProperty.Register(nameof(ParentViewModel), typeof(SoftwareAppsViewModel), typeof(AppTabView), new PropertyMetadata(null, OnSourceChanged));

    public SoftwareAppsViewModel? ParentViewModel
    {
        get => (SoftwareAppsViewModel?)GetValue(ParentViewModelProperty);
        set => SetValue(ParentViewModelProperty, value);
    }

    public static readonly DependencyProperty ShowTypeColumnProperty =
        DependencyProperty.Register(nameof(ShowTypeColumn), typeof(bool), typeof(AppTabView), new PropertyMetadata(false));

    public bool ShowTypeColumn
    {
        get => (bool)GetValue(ShowTypeColumnProperty);
        set => SetValue(ShowTypeColumnProperty, value);
    }

    public static readonly DependencyProperty ShowPackageSearchProperty =
        DependencyProperty.Register(nameof(ShowPackageSearch), typeof(bool), typeof(AppTabView), new PropertyMetadata(false));

    public bool ShowPackageSearch
    {
        get => (bool)GetValue(ShowPackageSearchProperty);
        set => SetValue(ShowPackageSearchProperty, value);
    }

    public static readonly DependencyProperty ReviewBannerTextProperty =
        DependencyProperty.Register(nameof(ReviewBannerText), typeof(string), typeof(AppTabView), new PropertyMetadata(string.Empty));

    public string ReviewBannerText
    {
        get => (string)GetValue(ReviewBannerTextProperty);
        set => SetValue(ReviewBannerTextProperty, value);
    }

    public static readonly DependencyProperty BuilderBannerTextProperty =
        DependencyProperty.Register(nameof(BuilderBannerText), typeof(string), typeof(AppTabView), new PropertyMetadata(string.Empty));

    public string BuilderBannerText
    {
        get => (string)GetValue(BuilderBannerTextProperty);
        set => SetValue(BuilderBannerTextProperty, value);
    }

    public static readonly DependencyProperty ExtraBannersProperty =
        DependencyProperty.Register(nameof(ExtraBanners), typeof(object), typeof(AppTabView), new PropertyMetadata(null));

    public object? ExtraBanners
    {
        get => GetValue(ExtraBannersProperty);
        set => SetValue(ExtraBannersProperty, value);
    }

    public static readonly DependencyProperty SectionLinesProperty =
        DependencyProperty.Register(nameof(SectionLines), typeof(IReadOnlyList<AppSectionLine>), typeof(AppTabView), new PropertyMetadata(null));

    public IReadOnlyList<AppSectionLine>? SectionLines
    {
        get => (IReadOnlyList<AppSectionLine>?)GetValue(SectionLinesProperty);
        set => SetValue(SectionLinesProperty, value);
    }

    internal Task ListRestore => _listRestore;

    public AppTabView()
    {
        InitializeComponent();
        ApplyTextScaling();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public bool IsShown(string shownView, string tabKey, string viewSuffix) =>
        shownView == tabKey + viewSuffix + "View";

    internal void LocalizeColumnHeaders()
    {
        foreach (var grid in _headerUnwires.Keys)
            ApplyColumnHeaders(grid);
    }

    // WinUI 3 InfoBar on a cached page does not re-evaluate its internal ThemeResource bindings when the app theme
    // changes, so the shown banner is closed and opened again on the next tick to rebuild with the new brushes.
    internal void ReopenReviewBanner()
    {
        if (ParentViewModel?.IsInReviewMode != true)
            return;

        ReviewBanner?.IsOpen = false;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, OpenReviewBanner);
    }

    internal void Deactivate()
    {
        if (_subscribedTab is not null)
        {
            _subscribedTab.PropertyChanged -= OnTabViewModelPropertyChanged;
            _subscribedTab = null;
        }
        if (_subscribedParent is not null)
        {
            _subscribedParent.PropertyChanged -= OnParentViewModelPropertyChanged;
            _subscribedParent = null;
        }
        _lineColumns = 0;
    }

    private void OpenReviewBanner()
    {
        if (ParentViewModel?.IsInReviewMode == true)
            ReviewBanner?.IsOpen = true;
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AppTabView view && view.IsLoaded)
            view.Activate();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_stoppedTracking)
        {
            _stoppedTracking = false;
            Bindings.Update();
        }
        Activate();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (IsLoaded)
            return;

        Deactivate();
        // TabViewModel and ParentViewModel outlive this tab panel, so unloading drops x:Bind tracking.
        Bindings.StopTracking();
        _stoppedTracking = true;
    }

    private void Activate()
    {
        var tab = TabViewModel;
        if (!ReferenceEquals(_subscribedTab, tab))
        {
            if (_subscribedTab is not null)
                _subscribedTab.PropertyChanged -= OnTabViewModelPropertyChanged;
            _subscribedTab = tab;
            if (_subscribedTab is not null)
                _subscribedTab.PropertyChanged += OnTabViewModelPropertyChanged;
        }

        var parent = ParentViewModel;
        if (!ReferenceEquals(_subscribedParent, parent))
        {
            if (_subscribedParent is not null)
                _subscribedParent.PropertyChanged -= OnParentViewModelPropertyChanged;
            _subscribedParent = parent;
            if (_subscribedParent is not null)
                _subscribedParent.PropertyChanged += OnParentViewModelPropertyChanged;
        }

        LocalizeColumnHeaders();
        SplitSections();
        ReopenReviewBanner();
    }

    private void OnTabViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppListViewModelBase.Groups))
            _dispatcherService.Enqueue(SplitSections);
    }

    private void OnParentViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SoftwareAppsViewModel.ColumnHeaderName))
            _dispatcherService.Enqueue(LocalizeColumnHeaders);
    }

    // WinUI 3 auto-scales TextBlock font sizes but fixed cell widths in UserControl.Resources stay put; the compact row's
    // 320dp cell grows with text scale so fewer columns fit and rows wrap into a longer list (issue #668).
    private void ApplyTextScaling()
    {
        _textScale = ReadTextScaleFactor();
        if (_textScale <= 1.0 + 0.001) return;
        ScaleResource("CompactItemWidth", _textScale);
        ScaleResource("CompactNameMaxWidth", _textScale);
    }

    private static double ReadTextScaleFactor()
    {
        try
        {
            return new Windows.UI.ViewManagement.UISettings().TextScaleFactor;
        }
        catch
        {
            return 1.0;
        }
    }

    private void ScaleResource(string key, double factor)
    {
        if (Resources.TryGetValue(key, out var value) && value is double d)
            Resources[key] = d * factor;
    }

    private string ScrollKey(FrameworkElement element) => $"{TabKey}_{element.Name}";

    private void AppsDataGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (TabViewModel is not { } viewModel)
            return;

        var grid = (DataGrid)sender;
        var unusedTag = ShowTypeColumn ? "CategoryDisplayName" : "ItemTypeDescription";
        for (var i = grid.Columns.Count - 1; i >= 0; i--)
        {
            if (Equals(grid.Columns[i].Tag, unusedTag))
                grid.Columns.RemoveAt(i);
        }

        grid.ItemsSource ??= viewModel.ItemsView;
        ApplyColumnHeaders(grid);
        RestoreSortArrow(grid, viewModel);
        WireSelectAllHeaderWhenReadyAsync(grid, checkBox => SyncSelectAllHeader(checkBox, viewModel)).FireAndForget(_logService);

        _listRestore = ScrollMemory.KeepAsync(ScrollKey(grid), grid);
        _listRestore.FireAndForget(_logService);
    }

    // The header box handlers sit on the view model, which outlives the grid. So does the collection view: the toolkit
    // grid subscribes to its change events and never lets go, so an unloaded grid stays alive with every row it built
    // (about 22 MB a visit) and keeps reacting to each list change until its source is cleared.
    private void AppsDataGrid_Unloaded(object sender, RoutedEventArgs e)
    {
        if (sender is not DataGrid grid || grid.IsLoaded)
            return;

        if (_headerUnwires.Remove(grid, out var unwire))
            unwire();
        grid.ItemsSource = null;
    }

    // The search template's bindings track the view models, which outlive the view, so a view leaving the tree drops
    // the template's content and with it those bindings.
    private void PackageSearch_Unloaded(object sender, RoutedEventArgs e)
    {
        if (sender is ContentControl { IsLoaded: false } search)
            search.Content = null;
    }

    private void PackageSearch_Loaded(object sender, RoutedEventArgs e) =>
        ((ContentControl)sender).Content ??= ParentViewModel;

    private void ApplyColumnHeaders(DataGrid grid)
    {
        if (ParentViewModel is not { } parent)
            return;

        foreach (var column in grid.Columns)
        {
            string? header = (column.Tag as string) switch
            {
                "Name" => parent.ColumnHeaderName,
                "Description" => parent.ColumnHeaderDescription,
                "ItemTypeDescription" => parent.ColumnHeaderType,
                "IsInstalled" => parent.ColumnHeaderStatus,
                "CategoryDisplayName" => parent.ColumnHeaderGroup,
                "VersionSortKey" => parent.ColumnHeaderVersion,
                "HasUpdate" => parent.ColumnHeaderUpdate,
                "InstalledOn" => parent.ColumnHeaderInstalledOn,
                "SizeBytes" => parent.ColumnHeaderSize,
                _ => null
            };

            if (header is not null)
                column.Header = header;
        }
    }

    private static void RestoreSortArrow(DataGrid grid, AppListViewModelBase viewModel)
    {
        if (viewModel.TableColumnSort is not { } sort || viewModel.ItemsView.SortDescriptions.Count != 1)
            return;

        var current = viewModel.ItemsView.SortDescriptions[0];
        var direction = current.Direction == SortDirection.Ascending ? DataGridSortDirection.Ascending : DataGridSortDirection.Descending;
        var expectedDescending = direction == DataGridSortDirection.Descending;
        if (current.PropertyName != sort.Property || expectedDescending != sort.Descending)
            return;

        foreach (var column in grid.Columns)
            column.SortDirection = column.Tag?.ToString() == sort.Property ? direction : null;
    }

    private static Action SyncSelectAllHeader(CheckBox checkBox, ISelectAllSource viewModel)
    {
        checkBox.IsChecked = viewModel.IsAllSelected;

        void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ISelectAllSource.IsAllSelected))
                checkBox.IsChecked = viewModel.IsAllSelected;
        }

        void OnClick(object sender, RoutedEventArgs e) => viewModel.ToggleSelectAllCommand.Execute(null);

        viewModel.PropertyChanged += OnPropertyChanged;
        checkBox.Click += OnClick;

        return () =>
        {
            viewModel.PropertyChanged -= OnPropertyChanged;
            checkBox.Click -= OnClick;
        };
    }

    private async Task WireSelectAllHeaderWhenReadyAsync(DataGrid grid, Func<CheckBox, Action> wire)
    {
        CheckBox? checkBox = null;
        for (int frame = 0; frame < MaxHeaderFrames; frame++)
        {
            if (!grid.IsLoaded)
                return;

            checkBox = FindSelectAllCheckBox(grid);
            if (checkBox is not null)
                break;

            await RenderFrames.NextAsync();
        }

        if (checkBox is not null && grid.IsLoaded)
            _headerUnwires[grid] = wire(checkBox);
    }

    private void AppsDataGrid_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Space || e.OriginalSource is CheckBox || sender is not DataGrid grid)
            return;

        if (grid.SelectedItem is AppItemViewModel { IsSelectable: true } app)
        {
            app.IsSelected = !app.IsSelected;
            e.Handled = true;
        }
    }

    private static CheckBox? FindSelectAllCheckBox(DependencyObject parent)
    {
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is CheckBox checkBox)
                return checkBox;

            if (child is DataGridRow)
                continue;

            var nested = FindSelectAllCheckBox(child);
            if (nested is not null)
                return nested;
        }
        return null;
    }

    // handledEventsToo: a row's check box or the grid may already have marked the right-tap handled. The content is
    // built each time its apps finish loading, so the handler goes on each new one; removing first keeps it single.
    private void TabContent_Loaded(object sender, RoutedEventArgs e)
    {
        var content = (UIElement)sender;
        RightTappedEventHandler handler = App_RightTapped;
        content.RemoveHandler(UIElement.RightTappedEvent, handler);
        content.AddHandler(UIElement.RightTappedEvent, handler, true);
    }

    private void App_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (FindTappedApp(e.OriginalSource) is not { } hit || TabViewModel is not { } tabViewModel)
            return;

        var (target, app) = hit;
        var menu = new MenuFlyout();
        if (tabViewModel is ExternalAppsViewModel external && ParentViewModel is not null)
        {
            // CommandParameter goes first: the item asks CanExecute when Command is set, and greys out for a Store-only app.
            menu.Items.Add(new MenuFlyoutItem
            {
                Text = ParentViewModel.InstallOptionsMenuText,
                CommandParameter = app,
                Command = external.EditInstallOptionsCommand
            });
        }
        if (app.CanToggleIgnoreUpdates)
        {
            menu.Items.Add(CreateIgnoreUpdatesMenuItem(app, tabViewModel.ToggleIgnoreUpdatesCommand));
        }
        if (menu.Items.Count == 0)
            return;

        menu.ShowAt(target, e.GetPosition(target));
        e.Handled = true;
    }

    // Compact view rows live inside an ItemsRepeater whose DataContext stays the parent AppSectionLine,
    // so each row stamps its AppItemViewModel on Tag and right-taps walk up from child elements to find either.
    private (FrameworkElement Target, AppItemViewModel App)? FindTappedApp(object? originalSource)
    {
        for (var current = originalSource as DependencyObject;
             current is not null && !ReferenceEquals(current, TabContent);
             current = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(current))
        {
            if (current is FrameworkElement fe)
            {
                if (fe.DataContext is AppItemViewModel dataApp)
                    return (fe, dataApp);
                if (fe.Tag is AppItemViewModel tagApp)
                    return (fe, tagApp);
            }
        }
        return null;
    }

    private static MenuFlyoutItem CreateIgnoreUpdatesMenuItem(AppItemViewModel app, System.Windows.Input.ICommand command) => new()
    {
        Text = app.IgnoreUpdatesMenuText,
        Icon = new Winhance.UI.Glyphs.Controls.FluentIcon { Icon = app.IgnoreUpdatesMenuIcon },
        CommandParameter = app,
        Command = command
    };

    // Every switch of tab or view builds the list again, so each tab and view keeps its own place for the session.
    // Track stays on the list's scroller for the list's whole life, so it is wired once per list.
    private void AppList_Loaded(object sender, RoutedEventArgs e)
    {
        var list = (ListViewBase)sender;
        list.Loaded -= AppList_Loaded;
        if (list.FindDescendant<ScrollViewer>() is not { } scroller)
            return;

        var key = ScrollKey(list);
        ScrollMemory.Track(key, list, scroller);
        _listRestore = ScrollMemory.RestoreAsync(key, list);
        _listRestore.FireAndForget(_logService);
    }

    private void CardView_SizeChanged(object sender, SizeChangedEventArgs e) => FitCards((GridView)sender);

    // A section card is as wide as the columns its rows fill, so the cards, the search box and the Select-all bar centre
    // as one column that gains a column whenever one more fits.
    private void SectionList_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var list = (ListView)sender;
        double width = list.ActualWidth;
        if (width <= 0)
            return;

        var body = (Thickness)Resources["AppSectionBodyPadding"];
        var border = (Thickness)Resources["AppSectionBorderThickness"];
        const double RoundingSlack = 2;
        double chrome = body.Left + body.Right + border.Left + border.Right + RoundingSlack;
        double itemWidth = (double)Resources["CompactItemWidth"];
        double spacing = (double)Resources["CompactColumnSpacing"];
        var (cols, _) = UniformWrapPanel.Fit(width - chrome, itemWidth, 0, spacing, int.MaxValue);
        CentreColumns(list, width, cols * (itemWidth + spacing) - spacing + chrome);
        if (cols != _lineColumns)
        {
            _lineColumns = cols;
            SplitSections();
        }
    }

    private void SplitSections()
    {
        if (_lineColumns <= 0 || TabViewModel is not { } tabViewModel)
            return;

        SectionLines = Resplit(SectionLines, tabViewModel.Groups, _lineColumns);
        NativeHeaps.ReleaseDroppedMemoryLater(_dispatcherService, _logService);
    }

    private IReadOnlyList<AppSectionLine> Resplit(IReadOnlyList<AppSectionLine>? current, IReadOnlyList<AppCategory> sections, int columns)
    {
        var lines = AppSectionLine.Split(sections, columns, SectionChrome(), current);
        return current is not null && lines.SequenceEqual(current, ReferenceEqualityComparer.Instance) ? current : lines;
    }

    private AppSectionChrome SectionChrome() => new(
        (CornerRadius)Application.Current.Resources["OverlayCornerRadius"],
        (Thickness)Resources["AppSectionBorderThickness"],
        (Thickness)Resources["AppSectionDividerThickness"],
        (Thickness)Resources["AppSectionBodyPadding"],
        (double)Resources["CompactRowSpacing"],
        (double)Resources["AppSectionSpacing"]);

    private void CardPanel_Loaded(object sender, RoutedEventArgs e)
    {
        if (ItemsControl.GetItemsOwner((DependencyObject)sender) is GridView grid)
            FitCards(grid);
    }

    private void FitCards(GridView grid)
    {
        double width = grid.ActualWidth;
        if (grid.ItemsPanelRoot is not ItemsWrapGrid panel || width <= 0)
            return;

        double spacing = CellGap("CardCellPadding");
        var (cols, cellWidth) = UniformWrapPanel.Fit(
            width - spacing, (double)Resources["CardItemWidth"], (double)Resources["CardMinItemWidth"], spacing, int.MaxValue);
        panel.ItemWidth = cellWidth + spacing;
        // The card's MinHeight lets larger text grow it, and a wrap grid row does not grow with it.
        panel.ItemHeight = (double)Resources["CardCellHeight"] * _textScale + spacing;
        CentreColumns(grid, width, cols * panel.ItemWidth);
    }

    private double CellGap(string paddingKey) => ((Thickness)Resources[paddingKey]).Left + ((Thickness)Resources[paddingKey]).Right;

    private static void CentreColumns(ListViewBase list, double width, double columnsWidth)
    {
        double scale = list.XamlRoot?.RasterizationScale ?? 1.0;
        var side = System.Math.Max(0, System.Math.Floor((width - columnsWidth) / 2 * scale) / scale);
        list.Padding = new Thickness(side, list.Padding.Top, side, list.Padding.Bottom);
    }

    private void AppGrid_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is AppItemViewModel { IsSelectable: true } app)
            app.IsSelected = !app.IsSelected;
    }

    private void AppGrid_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (!args.InRecycleQueue && args.Item is AppItemViewModel app)
            AutomationProperties.SetName(args.ItemContainer, app.Name);
    }

    private void DataGrid_Sorting(object sender, DataGridColumnEventArgs e)
    {
        if (sender is not DataGrid dataGrid || TabViewModel is not { } tabViewModel)
            return;

        string? sortProperty = e.Column.Tag?.ToString();
        if (string.IsNullOrEmpty(sortProperty))
            return;

        var newDirection = e.Column.SortDirection switch
        {
            null => DataGridSortDirection.Ascending,
            DataGridSortDirection.Ascending => DataGridSortDirection.Descending,
            _ => DataGridSortDirection.Ascending
        };

        foreach (var column in dataGrid.Columns)
            column.SortDirection = null;

        tabViewModel.ItemsView.SortDescriptions.Clear();
        tabViewModel.ItemsView.SortDescriptions.Add(new SortDescription(
            sortProperty,
            newDirection == DataGridSortDirection.Ascending
                ? SortDirection.Ascending
                : SortDirection.Descending));

        e.Column.SortDirection = newDirection;
        tabViewModel.TableColumnSort = (sortProperty, newDirection == DataGridSortDirection.Descending);
    }
}
