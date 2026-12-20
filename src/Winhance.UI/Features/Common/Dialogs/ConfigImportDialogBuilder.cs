using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.UI.Features.Common.Converters;
using Winhance.UI.Helpers;
using Winhance.Core.Features.Common.Extensions;
using static Winhance.UI.Features.Common.Helpers.CodeBuiltStyle;

namespace Winhance.UI.Features.Common.Dialogs;

internal class ConfigImportDialogBuilder
{
    private readonly ILocalizationService _localization;
    private readonly ModeEntrySections _sections;

    private ImportOption? _selectedOption;
    private Button? _selectedCardButton;
    private Border? _selectedBgBorder;
    private Border? _selectedAccentBorder;

    private ContentDialog _dialog = null!;
    private CheckBox _skipReviewCheckbox = null!;
    private ImportOptionControls? _importControls;

    public ConfigImportDialogBuilder(ILocalizationService localization, ModeEntryNotes notes)
    {
        _localization = localization;
        _sections = new ModeEntrySections(localization, notes);
    }

    // The caller is responsible for ConfigureDialog and ShowAsync.
    public ContentDialog Build(XamlRoot xamlRoot)
    {
        bool isDark = (xamlRoot.Content as FrameworkElement)?.ActualTheme == ElementTheme.Dark;

        _dialog = new ContentDialog
        {
            Title = _localization.GetString("Dialog_ImportConfig_Title"),
            PrimaryButtonText = _localization.GetString("Button_Continue"),
            IsPrimaryButtonEnabled = false,
            CloseButtonText = _localization.GetString("Button_Cancel"),
            DefaultButton = ContentDialogButton.None,
            MinWidth = 500
        };

        var ownIcon = new Winhance.UI.Glyphs.Controls.FluentIcon { Icon = Winhance.UI.Glyphs.Icon.FolderOpen, IconVariant = Winhance.UI.Glyphs.IconVariant.Regular, FontSize = 24, VerticalAlignment = VerticalAlignment.Center };
        var ownCard = CreateOptionCard(ownIcon,
            "Dialog_ImportConfig_Option_Own_Title",
            "Dialog_ImportConfig_Option_Own_Description",
            ImportOption.ImportOwn);

        var logoUri = isDark
            ? "ms-appx:///Assets/AppIcons/winhance-rocket-white-transparent-bg.png"
            : "ms-appx:///Assets/AppIcons/winhance-rocket-black-transparent-bg.png";
        var recIcon = new Image
        {
            Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new System.Uri(logoUri))
            {
                DecodePixelWidth = 24,
                DecodePixelType = Microsoft.UI.Xaml.Media.Imaging.DecodePixelType.Logical,
            },
            Width = 24,
            Height = 24,
            VerticalAlignment = VerticalAlignment.Center
        };
        var recCard = CreateOptionCard(recIcon,
            "Dialog_ImportConfig_Option_Recommended_Title",
            "Dialog_ImportConfig_Option_Recommended_Description",
            ImportOption.ImportRecommended);

        var personalIcon = IconConverter.Build("memory.png", "AppAsset")!;
        personalIcon.Width = 24;
        personalIcon.Height = 24;
        personalIcon.VerticalAlignment = VerticalAlignment.Center;
        var personalCard = CreateOptionCard(personalIcon,
            "Dialog_ImportConfig_Option_Personal_Title",
            "Dialog_ImportConfig_Option_Personal_Description",
            ImportOption.ImportPersonal);

        var backupIcon = new Winhance.UI.Glyphs.Controls.FluentIcon { Icon = Winhance.UI.Glyphs.Icon.History, IconVariant = Winhance.UI.Glyphs.IconVariant.Regular, FontSize = 24, VerticalAlignment = VerticalAlignment.Center };
        var backupCard = CreateOptionCard(backupIcon,
            "Dialog_ImportConfig_Option_Backup_Title",
            "Dialog_ImportConfig_Option_Backup_Description",
            ImportOption.ImportBackup);

        var defaultsIcon = new Winhance.UI.Glyphs.Controls.FluentIcon { Icon = Winhance.UI.Glyphs.Icon.ArrowReset, IconVariant = Winhance.UI.Glyphs.IconVariant.Regular, FontSize = 24, VerticalAlignment = VerticalAlignment.Center };
        var defaultsCard = CreateOptionCard(defaultsIcon,
            "Dialog_ImportConfig_Option_Defaults_Title",
            "Dialog_ImportConfig_Option_Defaults_Description",
            ImportOption.ImportWindowsDefaults, isLast: true);

        var skipReviewText = _localization.GetStringOrDefault("Review_Mode_Skip_Checkbox", "Skip review and apply immediately");
        _skipReviewCheckbox = new CheckBox
        {
            Content = skipReviewText,
            IsChecked = false,
            Margin = new Thickness(0, 12, 0, 0)
        };

        var contentPanel = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
        var scrollViewer = new ScrollViewer
        {
            Content = contentPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 480
        };

        StackPanel? optionsPanel = null;
        _skipReviewCheckbox.Checked += (_, _) =>
        {
            if (optionsPanel is null)
                (optionsPanel, _importControls) = BuildImportOptionsGrid();
            contentPanel.Children.Add(optionsPanel);
            scrollViewer.UpdateLayout();
            scrollViewer.ChangeView(null, scrollViewer.ScrollableHeight, null, disableAnimation: true);
            DialogAccessibilityHelper.AnnounceToNarrator(_skipReviewCheckbox, $"{skipReviewText}: {_localization.GetStringOrDefault("Common_Checked", "Checked")}");
        };
        _skipReviewCheckbox.Unchecked += (_, _) =>
        {
            if (optionsPanel is not null)
                contentPanel.Children.Remove(optionsPanel);
            DialogAccessibilityHelper.AnnounceToNarrator(_skipReviewCheckbox, $"{skipReviewText}: {_localization.GetStringOrDefault("Common_Unchecked", "Unchecked")}");
        };

        if (_sections.Build() is { } sections)
        {
            sections.Margin = new Thickness(0, 0, 0, 12);
            contentPanel.Children.Add(sections);
        }
        else
        {
            contentPanel.Children.Add(new TextBlock
            {
                Text = _localization.GetString("Dialog_ImportOptions_Message"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });
        }
        contentPanel.Children.Add(ownCard);
        contentPanel.Children.Add(recCard);
        contentPanel.Children.Add(personalCard);
        contentPanel.Children.Add(backupCard);
        contentPanel.Children.Add(defaultsCard);
        contentPanel.Children.Add(_skipReviewCheckbox);

        _dialog.Content = scrollViewer;
        return _dialog;
    }

    // Must be called after ShowAsync returns.
    public (ImportOption? Option, ImportOptions Options, bool HideExplanation) ExtractResult(ContentDialogResult dialogResult)
    {
        if (dialogResult != ContentDialogResult.Primary)
        {
            _selectedOption = null;
        }

        bool skipReview = _skipReviewCheckbox.IsChecked == true;
        var importOptions = new ImportOptions
        {
            ReviewBeforeApplying = !skipReview,
            ProcessWindowsAppsInstallation = skipReview && _importControls?.WinAppsInstall.IsChecked == true,
            ProcessWindowsAppsRemoval = skipReview && _importControls?.WinAppsUninstall.IsChecked == true,
            // Select Only: neither Install nor Uninstall flag is set -- apps get pre-selected only
            ProcessExternalAppsInstallation = skipReview && _importControls?.ExtAppsInstall.IsChecked == true,
            ProcessExternalAppsRemoval = skipReview && _importControls?.ExtAppsUninstall.IsChecked == true,
            ApplyCleanTaskbar = skipReview && _importControls?.CleanTaskbar.IsChecked == true,
            ApplyCleanStartMenu = skipReview && _importControls?.CleanStartMenu.IsChecked == true,
        };
        return (_selectedOption, importOptions, _selectedOption is not null && _sections.HideExplanation);
    }

    private Button CreateOptionCard(UIElement icon, string titleKey, string descKey, ImportOption option, bool isLast = false)
    {
        var titleText = _localization.GetString(titleKey);
        var descText = _localization.GetString(descKey);

        var textPanel = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        textPanel.Children.Add(new TextBlock
        {
            Text = titleText,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 14
        });
        textPanel.Children.Add(new TextBlock
        {
            Text = descText,
            FontSize = 12,
            Opacity = 0.7,
            TextWrapping = TextWrapping.Wrap
        });

        var content = new Grid { ColumnSpacing = 14, Margin = new Thickness(14, 10, 14, 10) };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(textPanel, 1);
        content.Children.Add(icon);
        content.Children.Add(textPanel);

        var bgBorder = new Border
        {
            Style = Named("CodeBuilt.OptionFillRest"),
            CornerRadius = new CornerRadius(4)
        };

        var accentBorder = new Border
        {
            Style = Named("CodeBuilt.OptionFrameRest"),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(4)
        };

        var cardVisual = new Grid();
        cardVisual.Children.Add(bgBorder);
        cardVisual.Children.Add(accentBorder);
        cardVisual.Children.Add(content);

        var cardButton = new Button
        {
            Content = cardVisual,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, 0, isLast ? 0 : 6)
        };
        AutomationProperties.SetAutomationId(cardButton, option.ToString());
        AutomationProperties.SetName(cardButton, $"{titleText}. {descText}");

        // Override Button's built-in hover/press visual states so only our custom bgBorder shows
        cardButton.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        cardButton.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        cardButton.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        cardButton.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

        cardButton.Click += (_, _) =>
        {
            if (_selectedCardButton == cardButton) return;

            if (_selectedBgBorder != null)
                _selectedBgBorder.Style = Named("CodeBuilt.OptionFillRest");
            if (_selectedAccentBorder != null)
                _selectedAccentBorder.Style = Named("CodeBuilt.OptionFrameRest");

            bgBorder.Style = Named("CodeBuilt.OptionFillSelected");
            accentBorder.Style = Named("CodeBuilt.OptionFrameSelected");

            _selectedCardButton = cardButton;
            _selectedBgBorder = bgBorder;
            _selectedAccentBorder = accentBorder;
            _selectedOption = option;
            _skipReviewCheckbox.IsEnabled = option != ImportOption.ImportPersonal;
            if (!_skipReviewCheckbox.IsEnabled)
                _skipReviewCheckbox.IsChecked = false;
            _dialog.IsPrimaryButtonEnabled = true;

            DialogAccessibilityHelper.AnnounceToNarrator(
                cardButton,
                $"{_localization.GetStringOrDefault("Accessibility_Selected", "Selected")}: {titleText}",
                "ConfigOptionSelected");
        };

        cardButton.PointerEntered += (_, _) =>
        {
            if (_selectedCardButton != cardButton)
                bgBorder.Style = Named("CodeBuilt.OptionFillHover");
        };

        cardButton.PointerExited += (_, _) =>
        {
            if (_selectedCardButton != cardButton)
                bgBorder.Style = Named("CodeBuilt.OptionFillRest");
        };

        cardButton.GotFocus += (_, _) =>
        {
            if (_selectedCardButton != cardButton)
                bgBorder.Style = Named("CodeBuilt.OptionFillHover");
        };
        cardButton.LostFocus += (_, _) =>
        {
            if (_selectedCardButton != cardButton)
                bgBorder.Style = Named("CodeBuilt.OptionFillRest");
        };

        return cardButton;
    }


    private record ImportOptionControls(
        RadioButton WinAppsInstall,
        RadioButton WinAppsUninstall,
        RadioButton ExtAppsInstall,
        RadioButton ExtAppsUninstall,
        CheckBox CleanTaskbar,
        CheckBox CleanStartMenu);

    private (StackPanel Panel, ImportOptionControls Controls) BuildImportOptionsGrid()
    {
        // Use a Grid so label and radio columns align across both rows
        var appsGrid = new Grid
        {
            Margin = new Thickness(0, 3, 0, 0),
            RowSpacing = 0,
            ColumnSpacing = 2
        };
        appsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        appsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        appsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        appsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        appsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        appsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var winAppsText = _localization.GetStringOrDefault("Config_Import_Options_WindowsApps", "Windows Apps:");
        var extAppsText = _localization.GetStringOrDefault("Config_Import_Options_ExternalApps", "External Apps:");
        var installText = _localization.GetStringOrDefault("Config_Import_Options_Install", "Install");
        var uninstallText = _localization.GetStringOrDefault("Config_Import_Options_Uninstall", "Uninstall");
        var selectOnlyText = _localization.GetStringOrDefault("Config_Import_Options_SelectOnly", "Select Only");

        var winAppsLabel = new TextBlock
        {
            Text = winAppsText,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetRow(winAppsLabel, 0);
        Grid.SetColumn(winAppsLabel, 0);

        var winAppsInstallRadio = CreateRadioButton(installText, "WindowsApps", false, winAppsText, installText, 0, 1);
        var winAppsUninstallRadio = CreateRadioButton(uninstallText, "WindowsApps", true, winAppsText, uninstallText, 0, 2);
        var winAppsSelectOnlyRadio = CreateRadioButton(selectOnlyText, "WindowsApps", false, winAppsText, selectOnlyText, 0, 3);

        var extAppsLabel = new TextBlock
        {
            Text = extAppsText,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetRow(extAppsLabel, 1);
        Grid.SetColumn(extAppsLabel, 0);

        var extAppsInstallRadio = CreateRadioButton(installText, "ExternalApps", true, extAppsText, installText, 1, 1);
        var extAppsUninstallRadio = CreateRadioButton(uninstallText, "ExternalApps", false, extAppsText, uninstallText, 1, 2);
        var extAppsSelectOnlyRadio = CreateRadioButton(selectOnlyText, "ExternalApps", false, extAppsText, selectOnlyText, 1, 3);

        appsGrid.Children.Add(winAppsLabel);
        appsGrid.Children.Add(winAppsInstallRadio);
        appsGrid.Children.Add(winAppsUninstallRadio);
        appsGrid.Children.Add(winAppsSelectOnlyRadio);
        appsGrid.Children.Add(extAppsLabel);
        appsGrid.Children.Add(extAppsInstallRadio);
        appsGrid.Children.Add(extAppsUninstallRadio);
        appsGrid.Children.Add(extAppsSelectOnlyRadio);

        var cleanTaskbarCheckbox = CreateAccessibleCheckBox(
            _localization.GetStringOrDefault("Config_Import_Options_CleanTaskbar", "Clean Taskbar"),
            isChecked: true, margin: new Thickness(0, 2, 0, 0));

        var cleanStartMenuCheckbox = CreateAccessibleCheckBox(
            _localization.GetStringOrDefault("Config_Import_Options_CleanStartMenu", "Clean Start Menu"),
            isChecked: true);

        var optionsPanel = new StackPanel();
        optionsPanel.Children.Add(appsGrid);
        optionsPanel.Children.Add(cleanTaskbarCheckbox);
        optionsPanel.Children.Add(cleanStartMenuCheckbox);

        var controls = new ImportOptionControls(
            winAppsInstallRadio, winAppsUninstallRadio,
            extAppsInstallRadio, extAppsUninstallRadio,
            cleanTaskbarCheckbox, cleanStartMenuCheckbox);

        return (optionsPanel, controls);
    }

    private RadioButton CreateRadioButton(string text, string groupName, bool isChecked, string categoryText, string optionText, int row, int column)
    {
        var radio = new RadioButton
        {
            Content = new TextBlock { Text = text, FontSize = 12, VerticalAlignment = VerticalAlignment.Center },
            GroupName = groupName,
            VerticalContentAlignment = VerticalAlignment.Center,
            IsChecked = isChecked,
            MinWidth = 0, MinHeight = 0,
            Padding = new Thickness(4, 0, 4, 0)
        };
        AutomationProperties.SetName(radio, $"{categoryText}: {optionText}");
        radio.Checked += (_, _) => DialogAccessibilityHelper.AnnounceToNarrator(radio, $"{categoryText}: {optionText}");
        Grid.SetRow(radio, row);
        Grid.SetColumn(radio, column);
        return radio;
    }

    private CheckBox CreateAccessibleCheckBox(string text, bool isChecked, Thickness? margin = null)
    {
        var checkBox = new CheckBox
        {
            Content = text,
            IsChecked = isChecked,
            MinHeight = 0,
            Padding = new Thickness(4, 2, 4, 2)
        };
        if (margin.HasValue)
            checkBox.Margin = margin.Value;

        checkBox.Checked += (_, _) => DialogAccessibilityHelper.AnnounceToNarrator(
            checkBox,
            $"{text}: {_localization.GetStringOrDefault("Common_Checked", "Checked")}");
        checkBox.Unchecked += (_, _) => DialogAccessibilityHelper.AnnounceToNarrator(
            checkBox,
            $"{text}: {_localization.GetStringOrDefault("Common_Unchecked", "Unchecked")}");

        return checkBox;
    }
}
