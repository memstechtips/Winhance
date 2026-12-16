using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.UI.Features.Autounattend.ViewModels;

namespace Winhance.UI.Features.Autounattend;

// The summary cards for what the answer file takes from the other features. The Autounattend page hosts them under
// its own heading and loads them with its settings; the WIMUtil page sets LoadsItself and ShowsModeTags instead.
public sealed partial class IncludedFromFeaturesView : UserControl
{
    public static readonly DependencyProperty LoadsItselfProperty =
        DependencyProperty.Register(nameof(LoadsItself), typeof(bool), typeof(IncludedFromFeaturesView), new PropertyMetadata(false));

    public static readonly DependencyProperty ShowsModeTagsProperty =
        DependencyProperty.Register(nameof(ShowsModeTags), typeof(bool), typeof(IncludedFromFeaturesView), new PropertyMetadata(false));

    private readonly ILogService _logService;
    private bool _loadedItself;

    public IncludedFromFeaturesView()
    {
        ViewModel = App.Services.GetRequiredService<AutounattendViewModel>();
        _logService = App.Services.GetRequiredService<ILogService>();
        InitializeComponent();
    }

    public AutounattendViewModel ViewModel { get; }

    public bool LoadsItself
    {
        get => (bool)GetValue(LoadsItselfProperty);
        set => SetValue(LoadsItselfProperty, value);
    }

    public bool ShowsModeTags
    {
        get => (bool)GetValue(ShowsModeTagsProperty);
        set => SetValue(ShowsModeTagsProperty, value);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.ShowModeTags(ShowsModeTags);

        if (LoadsItself)
            LoadItselfAsync().FireAndForget(_logService);
    }

    private async Task LoadItselfAsync()
    {
        _loadedItself = true;

        // First: OnUnloaded can run during the await below, and a subscription opened after it is never released.
        await ViewModel.LoadIncludedAsync();

        // The own-installer cards and the counts come from the settings, which only this load reads here.
        await ViewModel.RefreshSettingsAsync();
    }

    private void OnStartSeedChanged(object sender, SelectionChangedEventArgs e)
    {
        // Binding the items can briefly select the first seed before the session selection arrives.
        // A keyboard choice can happen with the list closed, and an open popup can own focus.
        if (sender is not ComboBox box || !box.IsLoaded
            || (!box.IsDropDownOpen && box.FocusState == FocusState.Unfocused))
            return;

        ViewModel.ChangeSeedAsync(box.SelectedIndex).FireAndForget(_logService);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (ShowsModeTags)
            ViewModel.ShowModeTags(false);

        if (!_loadedItself)
            return;

        _loadedItself = false;
        ViewModel.ReleaseIncluded();
    }
}
