using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Helpers;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Services;
using Winhance.UI.Features.Common.Utilities;
using Winhance.UI.Features.SoftwareApps.Controls;
using Winhance.UI.Features.SoftwareApps.Models;
using Winhance.UI.Features.SoftwareApps.ViewModels;

namespace Winhance.UI.Features.SoftwareApps;

public sealed partial class SoftwareAppsPage : Page
{
    private readonly MemoryDiagnostics _memoryDiagnostics = App.Services.GetRequiredService<MemoryDiagnostics>();
    private readonly IDispatcherService _dispatcherService = App.Services.GetRequiredService<IDispatcherService>();
    private readonly ILogService _logService = App.Services.GetRequiredService<ILogService>();
    private readonly IThemeService _themeService = App.Services.GetRequiredService<IThemeService>();
    private int _viewSwitch;
    private bool _wasAway;

    public SoftwareAppsViewModel ViewModel { get; }

    // Each view's x:Load is bound to this, so the generated code builds the named view, bindings included, and drops
    // the others.
    public static readonly DependencyProperty ShownViewProperty =
        DependencyProperty.Register(nameof(ShownView), typeof(string), typeof(SoftwareAppsPage), new PropertyMetadata(string.Empty));

    public string ShownView
    {
        get => (string)GetValue(ShownViewProperty);
        set => SetValue(ShownViewProperty, value);
    }

    // Only the selected tab's panel exists. A bound x:Load, not FindName: an element FindName builds after the page's
    // bindings have started leaves its children's x:Load and x:Bind values unset.
    public static readonly DependencyProperty IsWindowsAppsPanelLoadedProperty =
        DependencyProperty.Register(nameof(IsWindowsAppsPanelLoaded), typeof(bool), typeof(SoftwareAppsPage), new PropertyMetadata(false));

    public bool IsWindowsAppsPanelLoaded
    {
        get => (bool)GetValue(IsWindowsAppsPanelLoadedProperty);
        set => SetValue(IsWindowsAppsPanelLoadedProperty, value);
    }

    public static readonly DependencyProperty IsExternalAppsPanelLoadedProperty =
        DependencyProperty.Register(nameof(IsExternalAppsPanelLoaded), typeof(bool), typeof(SoftwareAppsPage), new PropertyMetadata(false));

    public bool IsExternalAppsPanelLoaded
    {
        get => (bool)GetValue(IsExternalAppsPanelLoadedProperty);
        set => SetValue(IsExternalAppsPanelLoadedProperty, value);
    }

    public bool HasTabBadge(bool isInReviewMode, int selectedCount) => isInReviewMode && selectedCount > 0;

    public SoftwareAppsPage()
    {
        InitializeComponent();
        SizeChanged += OnSizeChanged;
        // Review mode swaps the buttons for toggles, and a language switch or a new selection changes the labels, all
        // without a resize.
        ActionBar.SizeChanged += OnSizeChanged;
        ViewModel = App.Services.GetRequiredService<SoftwareAppsViewModel>();
        IsWindowsAppsPanelLoaded = ViewModel.IsWindowsAppsTabSelected;
        IsExternalAppsPanelLoaded = !ViewModel.IsWindowsAppsTabSelected;
        ShownView = ActiveViewName();
    }

    private void OnThemeChanged(object? sender, WinhanceTheme theme) => ReopenReviewBanners();

    private void ReopenReviewBanners()
    {
        if (!ViewModel.IsInReviewMode)
            return;

        WindowsAppsPanel?.ReopenReviewBanner();
        ExternalAppsPanel?.ReopenReviewBanner();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => FitActionBar();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SoftwareAppsViewModel.IsInReviewMode) or nameof(SoftwareAppsViewModel.PrimaryActionText))
        {
            // A collapsed label cannot resize the bar when its count shrinks. Measure both actions again
            // after their bindings and any newly created review toggles have caught up.
            _dispatcherService.Enqueue(FitActionBar);
        }
        else if ((e.PropertyName == nameof(SoftwareAppsViewModel.IsWindowsAppsTabSelected) && ViewModel.IsWindowsAppsTabSelected)
            || (e.PropertyName == nameof(SoftwareAppsViewModel.IsExternalAppsTabSelected) && ViewModel.IsExternalAppsTabSelected)
            || e.PropertyName == nameof(SoftwareAppsViewModel.ViewMode))
        {
            _dispatcherService.Enqueue(() => ShowSelectedViewAsync().FireAndForget(_logService));
        }
    }

    private string ActiveViewName() => (ViewModel.IsWindowsAppsTabSelected ? "WindowsApps" : "ExternalApps") + ViewModel.ViewMode switch
    {
        SoftwareAppsViewMode.Table => "TableView",
        SoftwareAppsViewMode.Compact => "CompactView",
        _ => "CardView"
    };

    // Only the shown view of the shown tab exists, so a tab or view switch builds one from nothing and would freeze the
    // old one on screen. The rocket goes up first, the build runs two frames later under it, and the view is revealed
    // once it has laid out. A view still loading its apps shows its own loader instead, because it builds nothing yet.
    private async Task ShowSelectedViewAsync()
    {
        var windows = ViewModel.IsWindowsAppsTabSelected;
        var wasShown = (windows ? WindowsAppsPanel : ExternalAppsPanel) is not null;
        IsWindowsAppsPanelLoaded = windows;
        IsExternalAppsPanelLoaded = !windows;
        var show = windows ? WindowsAppsPanel : ExternalAppsPanel;
        show ??= (AppTabView)FindName(windows ? nameof(WindowsAppsPanel) : nameof(ExternalAppsPanel));
        var name = ActiveViewName();
        var viewSwitch = ++_viewSwitch;

        var ready = ViewModel.IsWindowsAppsTabSelected
            ? ViewModel.WindowsAppsViewModel.IsContentReady
            : ViewModel.ExternalAppsViewModel.IsContentReady;
        var built = ShownView == name;
        if (!ready || (built && wasShown && show.Opacity == 1))
        {
            ShownView = name;
            show.Opacity = 1;
            TabLoader.IsActive = false;
            _memoryDiagnostics.Log($"apps {name}");
            return;
        }

        TabLoader.IsActive = true;
        show.Opacity = 0;
        await RenderFrames.NextAsync();
        await RenderFrames.NextAsync();
        if (viewSwitch != _viewSwitch)
            return;

        ShownView = name;
        await RenderFrames.NextAsync();
        await RenderFrames.NextAsync();
        if (viewSwitch != _viewSwitch)
            return;

        // The kept place is restored under the rocket, so the view does not open at the top and then jump.
        await show.ListRestore;
        if (viewSwitch != _viewSwitch)
            return;

        show.Opacity = 1;
        TabLoader.IsActive = false;
        _memoryDiagnostics.Log($"apps {name}");
        NativeHeaps.ReleaseDroppedMemoryLater(_dispatcherService, _logService);
    }

    // The view models and the theme service outlive this page, so it listens only while shown, and on the way back
    // redoes what each handler would have done while it was away.
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        _themeService.ThemeChanged += OnThemeChanged;
        if (_wasAway)
            _dispatcherService.Enqueue(CatchUp);
        if (ShownView.Length == 0)
            ShowSelectedViewAsync().FireAndForget(_logService);

        // During startup, MainWindow handles initialization with the loading overlay visible
        if (e.Parameter as string == "startup")
            return;

        ViewModel.InitializeAsync().FireAndForget(_logService);
    }

    // The frame keeps this page while another one shows, and with it every row of the shown view; the view goes when
    // the page does and is built again on the way back.
    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _themeService.ThemeChanged -= OnThemeChanged;
        WindowsAppsPanel?.Deactivate();
        ExternalAppsPanel?.Deactivate();
        _wasAway = true;
        ++_viewSwitch;
        ShownView = string.Empty;
        foreach (var app in ViewModel.WindowsAppsViewModel.Items.Concat(ViewModel.ExternalAppsViewModel.Items))
            app.ReleaseIcon();
    }

    private void CatchUp()
    {
        FitActionBar();
        WindowsAppsPanel?.LocalizeColumnHeaders();
        ExternalAppsPanel?.LocalizeColumnHeaders();
        ReopenReviewBanners();
    }

    private void ViewCard_Click(object sender, RoutedEventArgs e)
        => ViewModel.ViewMode = SoftwareAppsViewMode.Card;

    private void ViewTable_Click(object sender, RoutedEventArgs e)
        => ViewModel.ViewMode = SoftwareAppsViewMode.Table;

    private void ViewCompact_Click(object sender, RoutedEventArgs e)
        => ViewModel.ViewMode = SoftwareAppsViewMode.Compact;

    private void FilterAll_Click(object sender, RoutedEventArgs e)
        => ViewModel.SetFilter(AppFilter.All);

    private void FilterInstalled_Click(object sender, RoutedEventArgs e)
        => ViewModel.SetFilter(AppFilter.Installed);

    private void FilterUpdates_Click(object sender, RoutedEventArgs e)
        => ViewModel.SetFilter(AppFilter.UpdatesAvailable);

    private void FilterIgnoredUpdates_Click(object sender, RoutedEventArgs e)
        => ViewModel.SetFilter(AppFilter.IgnoredUpdates);

    // Refresh, View and Install options give up their labels first; Install and Remove keep theirs longest.
    private void FitActionBar()
    {
        if (ActionBar.Parent is not FrameworkElement row || row.ActualWidth <= 0)
            return;

        UIElement?[] secondary = [RefreshLabel, ViewMenuLabel, InstallOptionsLabel];
        UIElement?[] primary = [InstallLabel, RemoveLabel, InstallToggleLabel, RemoveToggleLabel];
        FitToWidth.Apply(
            row.ActualWidth,
            () =>
            {
                ActionBar.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
                return ActionBar.DesiredSize.Width;
            },
            reset: () => FitToWidth.SetVisible(true, [.. secondary, .. primary]),
            () => FitToWidth.SetVisible(false, secondary),
            () => FitToWidth.SetVisible(false, primary));
    }

    private void SortInstalledFirst_Click(object sender, RoutedEventArgs e)
        => ViewModel.SortMode = AppSortMode.NameAscInstalledFirst;

    private void SortNameAsc_Click(object sender, RoutedEventArgs e)
        => ViewModel.SortMode = AppSortMode.NameAsc;

    private void SortNameDesc_Click(object sender, RoutedEventArgs e)
        => ViewModel.SortMode = AppSortMode.NameDesc;
}
