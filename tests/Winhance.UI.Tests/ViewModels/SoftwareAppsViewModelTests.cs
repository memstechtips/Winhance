using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Enums;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.TestSupport;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.SoftwareApps.Models;
using Winhance.UI.Features.SoftwareApps.Services;
using Winhance.UI.Features.SoftwareApps.ViewModels;
using Winhance.UI.Tests.Helpers;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class SoftwareAppsViewModelTests
{
    private readonly Mock<IWindowsAppsService> _windowsAppsService = new();
    private readonly Mock<IAppInstallationService> _appInstallationService = new();
    private readonly Mock<IWindowsAppUninstallService> _windowsAppUninstallService = new();
    private readonly Mock<ITaskProgressService> _progressService = new();
    private readonly Mock<ILogService> _logService = new();
    private readonly Mock<IDialogService> _dialogService = new();
    private readonly Mock<ILocalizationService> _localizationService = new();
    private readonly Mock<IDispatcherService> _dispatcherService = new();
    private readonly Mock<IThemeService> _themeService = new();

    private readonly Mock<IExternalAppsService> _externalAppsService = new();
    private readonly Mock<IStagedAppInstaller> _stagedAppInstaller = new();
    private readonly Mock<ITaskProgressService> _extProgressService = new();
    private readonly Mock<ILogService> _extLogService = new();
    private readonly Mock<IDialogService> _extDialogService = new();
    private readonly Mock<ILocalizationService> _extLocalizationService = new();
    private readonly Mock<IDispatcherService> _extDispatcherService = new();

    private readonly Mock<ILocalizationService> _parentLocalizationService = new();
    private readonly Mock<ILogService> _parentLogService = new();
    private readonly Mock<IDialogService> _parentDialogService = new();
    private readonly Mock<IUserPreferencesService> _userPreferencesService = new();
    private readonly Mock<IFilePickerService> _filePicker = new();
    private readonly Mock<IConfigReviewModeService> _configReviewModeService = new();
    private readonly Mock<IConfigReviewBadgeService> _configReviewBadgeService = new();
    private readonly Mock<IFileSystemService> _fileSystemService = new();
    private readonly Mock<IApplicationModeService> _applicationModeService = new();
    private readonly Mock<IInstalledAppsService> _installedAppsService = new();

    public SoftwareAppsViewModelTests()
    {
        _dispatcherService.Inline(runWithContext: true, withEnqueue: false, syncAsync: true);
        _extDispatcherService.Inline(runWithContext: true, withEnqueue: false, syncAsync: true);

        _parentLocalizationService.PassThrough(mirrorTryGet: false);
        _localizationService.PassThrough(mirrorTryGet: false);
        _extLocalizationService.PassThrough(mirrorTryGet: false);

        _userPreferencesService.Setup(u => u.GetPreference(It.IsAny<string>(), It.IsAny<string>()))
            .Returns("Table");
        _userPreferencesService.Setup(u => u.SetPreferenceAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(OperationResult.Succeeded());
    }

    private WindowsAppsViewModel CreateWindowsAppsVm() => new(
        _windowsAppsService.Object,
        new Mock<IInstalledAppsService>().Object,
        _appInstallationService.Object,
        _windowsAppUninstallService.Object,
        _progressService.Object,
        _logService.Object,
        _dialogService.Object,
        _localizationService.Object,
        _dispatcherService.Object,
        _themeService.Object);

    private ExternalAppsViewModel CreateExternalAppsVm() => new(
        _externalAppsService.Object,
        _installedAppsService.Object,
        _appInstallationService.Object,
        _stagedAppInstaller.Object,
        new Mock<IInstallOptionsService>().Object,
        _extProgressService.Object,
        _extLogService.Object,
        _extDialogService.Object,
        _extLocalizationService.Object,
        _extDispatcherService.Object,
        _themeService.Object);

    private SoftwareAppsViewModel CreateSut()
    {
        var winVm = CreateWindowsAppsVm();
        var extVm = CreateExternalAppsVm();
        return new SoftwareAppsViewModel(
            winVm,
            extVm,
            _parentLocalizationService.Object,
            _parentLogService.Object,
            _parentDialogService.Object,
            _userPreferencesService.Object,
            _configReviewModeService.Object,
            _configReviewBadgeService.Object,
            _fileSystemService.Object,
            _applicationModeService.Object,
            _filePicker.Object,
            CreateMonitor(winVm, extVm));
    }

    private AppUpdateMonitor CreateMonitor(WindowsAppsViewModel winVm, ExternalAppsViewModel extVm) => new(
        extVm,
        winVm,
        _userPreferencesService.Object,
        _parentLocalizationService.Object,
        new Mock<IVersionService>().Object,
        TimeProvider.System,
        _parentLogService.Object);

    private void GivenBuilder(BuilderTarget target)
    {
        _applicationModeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Builder);
        _applicationModeService.Setup(m => m.CurrentBuilderTarget).Returns(target);
    }

    [Fact]
    public void Constructor_SetsDefaultValues()
    {
        var sut = CreateSut();

        sut.IsWindowsAppsTabSelected.Should().BeTrue();
        sut.IsExternalAppsTabSelected.Should().BeFalse();
        sut.SearchText.Should().BeEmpty();
    }

    [Fact]
    public async Task InitializeAsync_OnTheWindowsAppsTab_LeavesExternalSoftwareUnloaded()
    {
        var sut = CreateSut();

        await sut.InitializeAsync();

        sut.WindowsAppsViewModel.IsInitialized.Should().BeTrue();
        sut.ExternalAppsViewModel.IsInitialized.Should().BeFalse();
        _externalAppsService.Verify(s => s.GetAppsAsync(), Times.Never);
    }

    [Fact]
    public void SelectExternalAppsTab_LoadsExternalSoftware()
    {
        var sut = CreateSut();

        sut.SelectExternalAppsTab();

        sut.ExternalAppsViewModel.IsInitialized.Should().BeTrue();
    }

    [Fact]
    public async Task RefreshInstallationStatusCommand_OnWindowsApps_LoadsExternalSoftwareSoTheTrayCountCoversIt()
    {
        _windowsAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        var sut = CreateSut();
        await sut.InitializeAsync();

        await sut.RefreshInstallationStatusCommand.ExecuteAsync(null);

        sut.ExternalAppsViewModel.IsInitialized.Should().BeTrue();
    }

    [Fact]
    public async Task RefreshInstallationStatusCommand_WhenTheRecheckThrows_ShowsTheError()
    {
        _windowsAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        var sut = CreateSut();
        sut.SelectExternalAppsTab();
        await sut.InitializeAsync();
        _installedAppsService.Setup(s => s.Invalidate()).Throws(new InvalidOperationException("boom"));

        await sut.RefreshInstallationStatusCommand.ExecuteAsync(null);

        _parentDialogService.Verify(d => d.ShowErrorAsync("Notify_CheckFailed_Message", It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        sut.ExternalAppsViewModel.IsLoading.Should().BeFalse();
    }

    [Fact]
    public async Task ExportList_WritesTheTabAsUtf8CsvWithAByteOrderMark()
    {
        _filePicker.Setup(p => p.PickSavePath(It.IsAny<string>(), It.IsAny<string>(), "*.csv", It.IsAny<string>(), "csv"))
            .Returns(@"C:\apps.csv");
        string? written = null;
        _fileSystemService.Setup(f => f.WriteAllTextAsync(@"C:\apps.csv", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((string _, string contents, CancellationToken _) => written = contents)
            .Returns(Task.CompletedTask);
        var sut = CreateSut();

        await sut.ExportListCommand.ExecuteAsync(null);

        written.Should().StartWith("\uFEFF" + string.Join(',', sut.WindowsAppsColumns().Select(c => c.Header)) + "\r\n");
    }

    [Fact]
    public void ExportList_ExternalColumns_CarryPublisherAndPackageId()
    {
        var sut = CreateSut();
        var app = new AppItemViewModel(
            new ItemDefinition { Id = "firefox", Name = "Firefox", Description = "", GroupName = "Browsers", WinGetPackageId = ["Mozilla.Firefox"] },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object)
        {
            Installed = new InstalledApp("firefox", "Firefox", InstalledAppKind.Program) { Publisher = "Mozilla" },
        };

        var values = sut.ExternalAppsColumns().ToDictionary(c => c.Header, c => c.Value(app));

        values["Publisher"].Should().Be("Mozilla");
        values["Package ID"].Should().Be("Mozilla.Firefox");
    }

    [Fact]
    public void ExportList_WindowsColumns_IncludeTypeAndMetadataAndLeaveCapabilityBlank()
    {
        var sut = CreateSut();
        var storeApp = new AppItemViewModel(
            new ItemDefinition { Id = "calc", Name = "Calculator", Description = "", Kind = WindowsAppKind.AppxPackage, AppxPackageName = ["Microsoft.WindowsCalculator"] },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object)
        {
            Installed = new InstalledApp("calc", "Calculator", InstalledAppKind.StoreApp)
            {
                Version = "11.2502.2.0",
                AvailableVersion = "11.2504.1.0",
                UpdateVia = PackageSources.MsStore,
                InstalledOn = new DateTime(2026, 1, 15),
                SizeBytes = 2048,
                Publisher = "Microsoft Corporation",
            },
        };
        var capability = new AppItemViewModel(
            new ItemDefinition { Id = "cap", Name = "OpenSSH", Description = "", Kind = WindowsAppKind.Capability, CapabilityName = "OpenSSH.Client~~~~0.0.1.0", IsInstalled = true },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object);

        var storeValues = sut.WindowsAppsColumns().ToDictionary(c => c.Header, c => c.Value(storeApp));
        var capValues = sut.WindowsAppsColumns().ToDictionary(c => c.Header, c => c.Value(capability));

        storeValues[sut.ColumnHeaderType].Should().Be("SoftwareApps_Type_AppxPackage");
        storeValues[sut.ColumnHeaderVersion].Should().Be("11.2502.2.0");
        storeValues[sut.ColumnHeaderUpdate].Should().Be("11.2504.1.0");
        storeValues[sut.ColumnHeaderInstalledOn].Should().Be(new DateTime(2026, 1, 15).ToString("d", System.Globalization.CultureInfo.CurrentCulture));
        storeValues[sut.ColumnHeaderSize].Should().NotBeEmpty();
        storeValues["Publisher"].Should().Be("Microsoft Corporation");
        storeValues["Package ID"].Should().Be("Microsoft.WindowsCalculator");

        capValues[sut.ColumnHeaderType].Should().Be("SoftwareApps_Type_LegacyCapability");

        capValues[sut.ColumnHeaderVersion].Should().BeEmpty();
        capValues[sut.ColumnHeaderUpdate].Should().BeEmpty();
        capValues[sut.ColumnHeaderInstalledOn].Should().BeEmpty();
        capValues[sut.ColumnHeaderSize].Should().BeEmpty();
        capValues["Publisher"].Should().BeEmpty();
    }

    [Theory]
    [InlineData("firefox", false, true)]
    [InlineData(WinGetPackageItem.IdPrefix + "Mozilla.Firefox", false, false)]
    [InlineData(WinGetPackageItem.IdPrefix + "Mozilla.Firefox", true, true)]
    public void ExportList_LeavesOutSearchResultsThePcDoesNotHave(string id, bool installed, bool exported)
    {
        var app = new AppItemViewModel(
            new ItemDefinition { Id = id, Name = "Firefox", Description = "", GroupName = "Browsers", IsInstalled = installed },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object);

        SoftwareAppsViewModel.IsExported(app).Should().Be(exported);
    }

    [Fact]
    public async Task ExportList_WhenThePickerIsCancelled_WritesNothing()
    {
        var sut = CreateSut();

        await sut.ExportListCommand.ExecuteAsync(null);

        _fileSystemService.Verify(f => f.WriteAllTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RefreshInstallationStatusCommand_WhenTabLoaded_DropsTheCachedScanOnceAndRescansTheTab()
    {
        _windowsAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.Windows, It.IsAny<CancellationToken>())).ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>())).ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        var sut = CreateSut();
        await sut.WindowsAppsViewModel.LoadAppsAndCheckInstallationStatusAsync();
        await sut.ExternalAppsViewModel.LoadAppsAndCheckInstallationStatusAsync();
        sut.SelectExternalAppsTab();
        _installedAppsService.Invocations.Clear();

        await sut.RefreshInstallationStatusCommand.ExecuteAsync(null);

        _installedAppsService.Verify(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        _installedAppsService.Verify(s => s.Invalidate(), Times.Once);
    }

    [Fact]
    public async Task RefreshInstallationStatusCommand_BeforeSelectedTabHasLoaded_DoesNotScan()
    {
        var sut = CreateSut();

        await sut.RefreshInstallationStatusCommand.ExecuteAsync(null);

        _installedAppsService.Verify(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Constructor_AssignsChildViewModels()
    {
        var winVm = CreateWindowsAppsVm();
        var extVm = CreateExternalAppsVm();
        var sut = new SoftwareAppsViewModel(
            winVm, extVm,
            _parentLocalizationService.Object,
            _parentLogService.Object,
            _parentDialogService.Object,
            _userPreferencesService.Object,
            _configReviewModeService.Object,
            _configReviewBadgeService.Object,
            _fileSystemService.Object,
            _applicationModeService.Object,
            _filePicker.Object,
            CreateMonitor(winVm, extVm));

        sut.WindowsAppsViewModel.Should().BeSameAs(winVm);
        sut.ExternalAppsViewModel.Should().BeSameAs(extVm);
    }

    [Fact]
    public void SelectWindowsAppsTab_SetsIsWindowsAppsTabSelected()
    {
        var sut = CreateSut();
        sut.IsExternalAppsTabSelected = true;

        sut.SelectWindowsAppsTabCommand.Execute(null);

        sut.IsWindowsAppsTabSelected.Should().BeTrue();
    }

    [Fact]
    public void SelectExternalAppsTab_SetsIsExternalAppsTabSelected()
    {
        var sut = CreateSut();

        sut.SelectExternalAppsTabCommand.Execute(null);

        sut.IsExternalAppsTabSelected.Should().BeTrue();
    }

    [Fact]
    public void OnIsWindowsAppsTabSelectedChanged_DeselectsExternalTab()
    {
        var sut = CreateSut();
        sut.IsExternalAppsTabSelected = true;

        sut.IsWindowsAppsTabSelected = true;

        sut.IsExternalAppsTabSelected.Should().BeFalse();
    }

    [Fact]
    public void OnIsExternalAppsTabSelectedChanged_DeselectsWindowsTab()
    {
        var sut = CreateSut();

        sut.IsExternalAppsTabSelected = true;

        sut.IsWindowsAppsTabSelected.Should().BeFalse();
    }

    [Fact]
    public void SearchText_WhenWindowsTabSelected_ForwardsToWindowsAppsViewModel()
    {
        var sut = CreateSut();
        sut.IsWindowsAppsTabSelected = true;

        sut.SearchText = "test query";

        sut.WindowsAppsViewModel.SearchText.Should().Be("test query");
    }

    [Fact]
    public void SearchText_WhenExternalTabSelected_ForwardsToExternalAppsViewModel()
    {
        var sut = CreateSut();
        sut.IsExternalAppsTabSelected = true;

        sut.SearchText = "browser";

        sut.ExternalAppsViewModel.SearchText.Should().Be("browser");
    }

    [Fact]
    public void PageTitle_ReturnsLocalizedString()
    {
        var sut = CreateSut();

        sut.PageTitle.Should().Be("Category_SoftwareApps_Title");
    }

    [Fact]
    public void PageDescription_ReturnsLocalizedString()
    {
        var sut = CreateSut();

        sut.PageDescription.Should().Be("Category_SoftwareApps_StatusText");
    }

    [Fact]
    public void IsLoading_WhenWindowsTabSelected_DelegatesToWindowsAppsViewModel()
    {
        var sut = CreateSut();
        sut.IsWindowsAppsTabSelected = true;
        sut.WindowsAppsViewModel.IsLoading = true;

        sut.IsLoading.Should().BeTrue();
    }

    [Fact]
    public void IsLoading_WhenExternalTabSelected_DelegatesToExternalAppsViewModel()
    {
        var sut = CreateSut();
        sut.IsExternalAppsTabSelected = true;
        sut.ExternalAppsViewModel.IsLoading = true;

        sut.IsLoading.Should().BeTrue();
    }

    [Fact]
    public void IsWindowsAppsActionChosen_WhenInstallActionSet_ReturnsTrue()
    {
        var sut = CreateSut();

        sut.IsWindowsAppsInstallAction = true;

        sut.IsWindowsAppsActionChosen.Should().BeTrue();
    }

    [Fact]
    public void IsWindowsAppsActionChosen_WhenRemoveActionSet_ReturnsTrue()
    {
        var sut = CreateSut();

        sut.IsWindowsAppsRemoveAction = true;

        sut.IsWindowsAppsActionChosen.Should().BeTrue();
    }

    [Fact]
    public void IsWindowsAppsActionChosen_WhenNoActionSet_ReturnsFalse()
    {
        var sut = CreateSut();

        sut.IsWindowsAppsActionChosen.Should().BeFalse();
    }

    [Fact]
    public void IsExternalAppsActionChosen_WhenInstallActionSet_ReturnsTrue()
    {
        var sut = CreateSut();

        sut.IsExternalAppsInstallAction = true;

        sut.IsExternalAppsActionChosen.Should().BeTrue();
    }

    [Fact]
    public void IsWindowsAppsInstallAction_WhenSet_ClearsRemoveAction()
    {
        var sut = CreateSut();
        sut.IsWindowsAppsRemoveAction = true;

        sut.IsWindowsAppsInstallAction = true;

        sut.IsWindowsAppsRemoveAction.Should().BeFalse();
    }

    [Fact]
    public void IsWindowsAppsRemoveAction_WhenSet_ClearsInstallAction()
    {
        var sut = CreateSut();
        sut.IsWindowsAppsInstallAction = true;

        sut.IsWindowsAppsRemoveAction = true;

        sut.IsWindowsAppsInstallAction.Should().BeFalse();
    }

    [Fact]
    public void IsExternalAppsInstallAction_WhenSet_ClearsRemoveAction()
    {
        var sut = CreateSut();
        sut.IsExternalAppsRemoveAction = true;

        sut.IsExternalAppsInstallAction = true;

        sut.IsExternalAppsRemoveAction.Should().BeFalse();
    }

    [Fact]
    public void IsExternalAppsRemoveAction_WhenSet_ClearsInstallAction()
    {
        var sut = CreateSut();
        sut.IsExternalAppsInstallAction = true;

        sut.IsExternalAppsRemoveAction = true;

        sut.IsExternalAppsInstallAction.Should().BeFalse();
    }

    [Fact]
    public void CurrentInstallAction_WhenWindowsTabSelected_RoutesToWindowsInstallAction()
    {
        var sut = CreateSut();
        sut.IsWindowsAppsTabSelected = true;

        sut.CurrentInstallAction = true;

        sut.IsWindowsAppsInstallAction.Should().BeTrue();
    }

    [Fact]
    public void CurrentInstallAction_WhenExternalTabSelected_RoutesToExternalInstallAction()
    {
        var sut = CreateSut();
        sut.IsExternalAppsTabSelected = true;

        sut.CurrentInstallAction = true;

        sut.IsExternalAppsInstallAction.Should().BeTrue();
    }

    [Fact]
    public void CurrentRemoveAction_WhenWindowsTabSelected_RoutesToWindowsRemoveAction()
    {
        var sut = CreateSut();
        sut.IsWindowsAppsTabSelected = true;

        sut.CurrentRemoveAction = true;

        sut.IsWindowsAppsRemoveAction.Should().BeTrue();
    }

    [Fact]
    public void CurrentRemoveAction_WhenExternalTabSelected_RoutesToExternalRemoveAction()
    {
        var sut = CreateSut();
        sut.IsExternalAppsTabSelected = true;

        sut.CurrentRemoveAction = true;

        sut.IsExternalAppsRemoveAction.Should().BeTrue();
    }

    [Fact]
    public void IsSoftwareAppsReviewed_WhenNotInReviewMode_ReturnsFalse()
    {
        var sut = CreateSut();
        sut.IsInReviewMode = false;

        sut.IsSoftwareAppsReviewed.Should().BeFalse();
    }

    [Fact]
    public void IsSoftwareAppsReviewed_WhenInReviewMode_NoConfigItems_ReturnsTrue()
    {
        var sut = CreateSut();
        sut.IsInReviewMode = true;

        _configReviewBadgeService.Setup(s => s.IsFeatureInConfig(It.IsAny<string>()))
            .Returns(false);

        sut.IsSoftwareAppsReviewed.Should().BeTrue();
    }

    [Fact]
    public void IsSoftwareAppsReviewed_WhenInReviewMode_WindowsAppsInConfigNoAction_ReturnsFalse()
    {
        _configReviewBadgeService.Setup(s => s.IsFeatureInConfig("WindowsApps")).Returns(true);
        _configReviewBadgeService.Setup(s => s.IsFeatureInConfig("ExternalApps")).Returns(false);

        var sut = CreateSut();
        sut.IsInReviewMode = true;
        sut.WindowsAppsSelectedCount = 2;

        sut.IsSoftwareAppsReviewed.Should().BeFalse();
    }

    [Fact]
    public void IsSoftwareAppsReviewed_WhenInReviewMode_AllActionsChosen_ReturnsTrue()
    {
        _configReviewBadgeService.Setup(s => s.IsFeatureInConfig("WindowsApps")).Returns(true);
        _configReviewBadgeService.Setup(s => s.IsFeatureInConfig("ExternalApps")).Returns(true);

        var sut = CreateSut();
        sut.IsInReviewMode = true;
        sut.WindowsAppsSelectedCount = 2;
        sut.ExternalAppsSelectedCount = 1;
        sut.IsWindowsAppsInstallAction = true;
        sut.IsExternalAppsRemoveAction = true;

        sut.IsSoftwareAppsReviewed.Should().BeTrue();
    }

    [Fact]
    public void ReviewWindowsAppsBannerText_WhenInstallAction_ReturnsInstallText()
    {
        var sut = CreateSut();
        sut.IsWindowsAppsInstallAction = true;

        sut.ReviewWindowsAppsBannerText.Should().Be("Review_Mode_Action_Install");
    }

    [Fact]
    public void ReviewWindowsAppsBannerText_WhenRemoveAction_ReturnsRemoveText()
    {
        var sut = CreateSut();
        sut.IsWindowsAppsRemoveAction = true;

        sut.ReviewWindowsAppsBannerText.Should().Be("Review_Mode_Action_Remove");
    }

    [Fact]
    public void ReviewWindowsAppsBannerText_WhenNoAction_ReturnsSelectActionText()
    {
        var sut = CreateSut();

        sut.ReviewWindowsAppsBannerText.Should().Be("Review_Mode_Select_Action");
    }

    [Fact]
    public void ReviewExternalAppsBannerText_WhenInstallAction_ReturnsInstallText()
    {
        var sut = CreateSut();
        sut.IsExternalAppsInstallAction = true;

        sut.ReviewExternalAppsBannerText.Should().Be("Review_Mode_Action_Install");
    }

    [Fact]
    public void ReviewExternalAppsBannerText_WhenRemoveAction_ReturnsRemoveText()
    {
        var sut = CreateSut();
        sut.IsExternalAppsRemoveAction = true;

        sut.ReviewExternalAppsBannerText.Should().Be("Review_Mode_Action_Remove");
    }

    [Fact]
    public void CanInstallItems_InReviewMode_IsFalse()
    {
        var sut = CreateSut();
        sut.IsInReviewMode = true;

        // Trigger UpdateButtonStates via tab change
        sut.IsWindowsAppsTabSelected = true;

        sut.CanInstallItems.Should().BeFalse();
    }

    [Fact]
    public void CanRemoveItems_InReviewMode_IsFalse()
    {
        var sut = CreateSut();
        sut.IsInReviewMode = true;

        sut.IsWindowsAppsTabSelected = true;

        sut.CanRemoveItems.Should().BeFalse();
    }

    [Fact]
    public async Task BuilderAutounattend_OnExternalTab_InstallIsTheAccentActionAndInstallsNothing()
    {
        GivenBuilder(BuilderTarget.Autounattend);
        var sut = CreateSut();
        sut.SelectExternalAppsTab();

        await sut.InstallSelectedItemsCommand.ExecuteAsync(null);

        sut.IsInstallAccent.Should().BeTrue();
        sut.IsRemoveAccent.Should().BeFalse();
        sut.CanInstallItems.Should().BeTrue();
        sut.CanRemoveItems.Should().BeFalse();
        _extDialogService.Verify(d => d.ShowWarningAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _extDialogService.Verify(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()), Times.Never);
    }

    [Fact]
    public async Task BuilderAutounattend_OnWindowsTab_RemoveIsTheAccentActionAndRemovesNothing()
    {
        GivenBuilder(BuilderTarget.Autounattend);
        var sut = CreateSut();

        await sut.RemoveSelectedItemsCommand.ExecuteAsync(null);

        sut.IsRemoveAccent.Should().BeTrue();
        sut.IsInstallAccent.Should().BeFalse();
        sut.CanRemoveItems.Should().BeTrue();
        sut.CanInstallItems.Should().BeFalse();
        _dialogService.Verify(d => d.ShowWarningAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuilderConfig_NeitherActionIsAnAccentAndBothAreDisabled(bool onExternalTab)
    {
        GivenBuilder(BuilderTarget.Config);
        var sut = CreateSut();
        if (onExternalTab)
            sut.SelectExternalAppsTab();

        sut.IsInstallAccent.Should().BeFalse();
        sut.IsRemoveAccent.Should().BeFalse();
        sut.CanInstallItems.Should().BeFalse();
        sut.CanRemoveItems.Should().BeFalse();
    }

    [Fact]
    public void BuilderExternalAppsBannerText_ForAutounattend_SaysTheAppsInstallOnTheNewPc()
    {
        GivenBuilder(BuilderTarget.Autounattend);
        var sut = CreateSut();

        sut.BuilderExternalAppsBannerText.Should().Be("Checked apps will be installed for everyone on the new PC after setup.");
    }

    [Fact]
    public async Task SwitchingToAutounattend_OnExternalTab_KeepsTheTabAndRaisesTheAccent()
    {
        GivenBuilder(BuilderTarget.Config);
        _windowsAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.Windows, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        var sut = CreateSut();
        await sut.InitializeAsync();
        sut.SelectExternalAppsTab();
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        GivenBuilder(BuilderTarget.Autounattend);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.IsExternalAppsTabSelected.Should().BeTrue();
        sut.IsInstallAccent.Should().BeTrue();
        sut.CanInstallItems.Should().BeTrue();
        changed.Should().Contain(new[]
        {
            nameof(sut.IsInstallAccent),
            nameof(sut.IsRemoveAccent),
            nameof(sut.BuilderExternalAppsBannerText),
        });
    }

    [Fact]
    public async Task InitializeAsync_LoadsViewPreference()
    {
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsViewMode, "Card"))
            .Returns("Card");
        _windowsAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.Windows, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();

        await sut.InitializeAsync();

        sut.ViewMode.Should().Be(SoftwareAppsViewMode.Card);
        sut.IsCardView.Should().BeTrue();
    }

    [Fact]
    public async Task InitializeAsync_SubscribesOnlyOnce()
    {
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsViewMode, "Card"))
            .Returns("Table");
        _windowsAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.Windows, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();

        await sut.InitializeAsync();
        await sut.InitializeAsync();

        _userPreferencesService.Verify(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsViewMode, "Card"), Times.Once);
    }

    [Fact]
    public void Dispose_DoesNotThrow()
    {
        var sut = CreateSut();

        var act = () => sut.Dispose();

        act.Should().NotThrow();
    }

    [Fact]
    public void ActionChoice_SyncsSoftwareAppsReviewedState()
    {
        _configReviewBadgeService.Setup(s => s.IsFeatureInConfig(It.IsAny<string>())).Returns(false);

        var sut = CreateSut();
        sut.IsInReviewMode = true;
        sut.IsWindowsAppsInstallAction = true;

        _configReviewBadgeService.VerifySet(s => s.IsSoftwareAppsReviewed = It.IsAny<bool>(), Times.AtLeastOnce);
        _configReviewBadgeService.Verify(s => s.NotifyBadgeStateChanged(), Times.AtLeastOnce);
    }

    [Fact]
    public async Task DefaultViewMode_IsCard_WhenNoPreferenceSaved()
    {
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsViewMode, "Card"))
            .Returns("Card");
        _windowsAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.Windows, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();
        await sut.InitializeAsync();

        sut.ViewMode.Should().Be(SoftwareAppsViewMode.Card);
        sut.IsCardView.Should().BeTrue();
        sut.IsTableView.Should().BeFalse();
        sut.IsCompactView.Should().BeFalse();
    }

    [Fact]
    public async Task ViewMode_LoadsTable_WhenPreferenceIsTable()
    {
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsViewMode, "Card"))
            .Returns("Table");
        _windowsAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.Windows, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();
        await sut.InitializeAsync();

        sut.ViewMode.Should().Be(SoftwareAppsViewMode.Table);
        sut.IsTableView.Should().BeTrue();
        sut.IsCardView.Should().BeFalse();
        sut.IsCompactView.Should().BeFalse();
    }

    [Fact]
    public async Task ViewMode_LoadsCompact_WhenPreferenceIsCompact()
    {
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsViewMode, "Card"))
            .Returns("Compact");
        _windowsAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.Windows, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();
        await sut.InitializeAsync();

        sut.ViewMode.Should().Be(SoftwareAppsViewMode.Compact);
        sut.IsCompactView.Should().BeTrue();
    }

    [Fact]
    public async Task ViewMode_FallsBackToCard_WhenPreferenceIsUnknown()
    {
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsViewMode, "Card"))
            .Returns("Garbage");
        _windowsAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.Windows, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();
        await sut.InitializeAsync();

        sut.ViewMode.Should().Be(SoftwareAppsViewMode.Card);
    }

    [Fact]
    public void SettingViewMode_PersistsPreference()
    {
        var sut = CreateSut();

        sut.ViewMode = SoftwareAppsViewMode.Compact;

        _userPreferencesService.Verify(
            u => u.SetPreferenceAsync(UserPreferenceKeys.SoftwareAppsViewMode, "Compact"),
            Times.Once);
    }

    [Fact]
    public void ChangingViewMode_RaisesPropertyChangedForAllConveniences()
    {
        var sut = CreateSut();
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.ViewMode = SoftwareAppsViewMode.Table;

        changed.Should().Contain(new[]
        {
            nameof(sut.ViewMode),
            nameof(sut.IsCardView),
            nameof(sut.IsTableView),
            nameof(sut.IsCompactView),
        });
    }

    private static InstalledApp WithUpdate(string name) => UpToDate(name) with
    {
        UpdateVia = PackageSources.WinGet,
        AvailableVersion = "2.0",
    };

    private static InstalledApp UpToDate(string name) => new($"reg:machine:{name}", name, InstalledAppKind.Program)
    {
        WinGetId = name,
    };

    private void GivenScan(params InstalledApp[] apps) =>
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstalledAppsScan(apps, true, new Dictionary<string, bool>()));

    private async Task<SoftwareAppsViewModel> CreateSutWithApps(params InstalledApp[] apps)
    {
        GivenScan(apps);
        var sut = CreateSut();
        await sut.InitializeExternalAppsAsync();
        await sut.ExternalAppsViewModel.RefreshInstalledAppsAsync();
        sut.SelectExternalAppsTab();
        return sut;
    }

    private static AppItemViewModel Row(SoftwareAppsViewModel sut, string name) =>
        sut.ExternalAppsViewModel.Items.Single(a => a.Name == name);

    private void GivenUpdatesRun()
    {
        _extProgressService.Setup(p => p.StartTask(It.IsAny<string>(), It.IsAny<bool>())).Returns(new CancellationTokenSource());
        _extProgressService.Setup(p => p.CreateDetailedProgress()).Returns(new Progress<TaskProgressDetail>());
        _installedAppsService.Setup(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));
    }

    [Fact]
    public async Task ShowAppUpdates_Always_OpensExternalSoftwareWithTheUpdatesFilterOn()
    {
        var sut = CreateSut();

        sut.ShowAppUpdates();
        await sut.InitializeExternalAppsAsync();

        sut.IsExternalAppsTabSelected.Should().BeTrue();
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.UpdatesAvailable);
        sut.IsFilterUpdates.Should().BeTrue();
    }

    [Fact]
    public async Task ShowAppUpdates_WhenOnlyWindowsAppsHasUpdates_OpensWindowsAppsWithTheUpdatesFilterOn()
    {
        var sut = CreateSut();
        var winApp = WindowsAppRow(sut);
        winApp.IsInstalled = true;
        winApp.Installed = new InstalledApp("key:clipchamp", "Clipchamp", InstalledAppKind.StoreApp)
        {
            Version = "1.0", AvailableVersion = "2.0", UpdateVia = PackageSources.MsStore, CatalogId = "clipchamp",
        };

        sut.ShowAppUpdates();
        await sut.InitializeExternalAppsAsync();

        sut.IsWindowsAppsTabSelected.Should().BeTrue();
        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.UpdatesAvailable);
        sut.IsFilterUpdates.Should().BeTrue();

        sut.SetFilter(AppFilter.IgnoredUpdates);
        sut.SearchText = "no matches";
        sut.ShowAppUpdates();

        sut.SearchText.Should().BeEmpty();
        sut.WindowsAppsViewModel.HasUpdates.Should().BeTrue();
        sut.IsWindowsAppsTabSelected.Should().BeTrue();
        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.UpdatesAvailable);
        sut.IsFilterUpdates.Should().BeTrue();
    }

    [Theory]
    [InlineData(WinhanceMode.Builder)]
    [InlineData(WinhanceMode.ConfigReview)]
    public async Task ModeChanged_MultipleRegistrationsOfOnePackage_GivesOneConfigChoiceAndRestoresLiveRows(WinhanceMode mode)
    {
        var machine = UpToDate("FFmpeg") with { WinGetId = "Gyan.FFmpeg" };
        var user = machine with { Key = "reg:user:ff", WinGetId = "gyan.ffmpeg" };
        var other = machine with { Key = "reg:machine:other", WinGetId = "Gyan.FFmpeg.Shared" };
        var sut = await CreateSutWithApps(machine, user, other);
        var external = sut.ExternalAppsViewModel;
        external.Items.Single(i => i.Id == user.Key).IsSelected = true;

        _applicationModeService.Setup(m => m.CurrentMode).Returns(mode);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        external.Items.Where(i => i.IsOtherInstalled).Select(i => i.Id).Should().BeEquivalentTo(machine.Key, other.Key);
        external.Items.Single(i => i.IsSelected).Id.Should().Be(machine.Key);
        GivenScan(user, other);
        (await external.RefreshInstalledAppsAsync()).Should().BeTrue();
        external.Items.Single(i => i.IsSelected).Id.Should().Be(user.Key);
        GivenScan(machine, user, other);
        (await external.RefreshInstalledAppsAsync()).Should().BeTrue();
        external.Items.Single(i => i.IsSelected).Id.Should().Be(machine.Key);

        _applicationModeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        external.Items.Where(i => i.IsOtherInstalled).Select(i => i.Id).Should().BeEquivalentTo(machine.Key, user.Key, other.Key);
        external.Items.Single(i => i.Id == user.Key).IsSelected.Should().BeFalse();
    }

    [Fact]
    public void ModeChanged_WhenEnteringBuilder_SwapsTheUpdatesFilterForTheSavedOne()
    {
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsFilter, It.IsAny<string>()))
            .Returns(nameof(AppFilter.Installed));
        var sut = CreateSut();
        sut.ShowAppUpdates();

        GivenBuilder(BuilderTarget.Config);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.IsFilterUpdates.Should().BeFalse();
        sut.IsFilterInstalled.Should().BeTrue();
    }

    [Fact]
    public void CanFilterUpdates_ApplicationMode_TracksWhetherChangesApplyToSystem()
    {
        var sut = CreateSut();
        sut.SetFilter(AppFilter.All);
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        sut.CanFilterUpdates.Should().BeTrue();

        GivenBuilder(BuilderTarget.Config);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.CanFilterUpdates.Should().BeFalse();
        changed.Should().Contain(nameof(sut.CanFilterUpdates));

        _applicationModeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.ConfigReview);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.CanFilterUpdates.Should().BeFalse();
    }

    [Fact]
    public void ModeChanged_WhenItStillAppliesToThisPc_KeepsTheUpdatesFilter()
    {
        var sut = CreateSut();
        sut.ShowAppUpdates();

        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.UpdatesAvailable);
    }

    [Theory]
    [InlineData(WinhanceMode.Normal, WinhanceMode.ConfigReview)]
    [InlineData(WinhanceMode.ConfigReview, WinhanceMode.Normal)]
    [InlineData(WinhanceMode.Normal, WinhanceMode.Builder)]
    [InlineData(WinhanceMode.Builder, WinhanceMode.ConfigReview)]
    public void ModeChanged_WhenModeChanges_ClearsTheSearchOnBothTabs(WinhanceMode from, WinhanceMode to)
    {
        _applicationModeService.Setup(m => m.CurrentMode).Returns(from);
        var sut = CreateSut();
        sut.ShowAppUpdates();
        sut.SearchText = "handbrake";

        _applicationModeService.Setup(m => m.CurrentMode).Returns(to);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.SearchText.Should().BeEmpty();
        sut.ExternalAppsViewModel.SearchText.Should().BeEmpty();
        sut.WindowsAppsViewModel.SearchText.Should().BeEmpty();
    }

    [Fact]
    public void ModeChanged_WhenOnlyBuilderTargetSwitches_KeepsTheSearch()
    {
        GivenBuilder(BuilderTarget.Config);
        var sut = CreateSut();
        sut.ShowAppUpdates();
        sut.SearchText = "handbrake";

        GivenBuilder(BuilderTarget.Autounattend);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.SearchText.Should().Be("handbrake");
        sut.ExternalAppsViewModel.SearchText.Should().Be("handbrake");
    }

    // The Builder leave dialog says its selections are discarded; ticks carried into Normal would install or remove
    // apps on this PC that were only picked for a file.
    [Fact]
    public async Task ModeChanged_LeavingBuilder_ClearsTheTicksOnBothTabs()
    {
        GivenBuilder(BuilderTarget.Config);
        var sut = await CreateSutWithApps(WithUpdate("Git"));
        var windowsApp = WindowsAppRow(sut);
        Row(sut, "Git").IsSelected = true;
        windowsApp.IsSelected = true;

        _applicationModeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        Row(sut, "Git").IsSelected.Should().BeFalse();
        windowsApp.IsSelected.Should().BeFalse();
        sut.ExternalAppsViewModel.IsAllSelectedWithUpdates.Should().BeFalse();
    }

    [Fact]
    public async Task ModeChanged_WhenOnlyBuilderTargetSwitches_KeepsTheTicks()
    {
        GivenBuilder(BuilderTarget.Config);
        var sut = await CreateSutWithApps(WithUpdate("Git"));
        var windowsApp = WindowsAppRow(sut);
        Row(sut, "Git").IsSelected = true;
        windowsApp.IsSelected = true;

        GivenBuilder(BuilderTarget.Autounattend);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        Row(sut, "Git").IsSelected.Should().BeTrue();
        windowsApp.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task ModeChanged_WhenOnlyBuilderTargetSwitches_SelectAllInstalledReadsTheSearchedRows()
    {
        GivenBuilder(BuilderTarget.Config);
        var sut = await CreateSutWithApps(UpToDate("Git"));
        Row(sut, "Git").IsSelected = true;
        sut.SearchText = "zz";
        var boxes = new SelectAllBoxes(sut.ExternalAppsViewModel);

        GivenBuilder(BuilderTarget.Autounattend);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.ExternalAppsViewModel.IsAllSelectedInstalled.Should().BeFalse();
        boxes.ShouldShowWhatTheRowsSay();
    }

    private AppItemViewModel WindowsAppRow(SoftwareAppsViewModel sut)
    {
        var app = new AppItemViewModel(
            new ItemDefinition { Id = "clipchamp", Name = "Clipchamp", Description = "", GroupName = "Media" },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object);
        sut.WindowsAppsViewModel.Items.Add(app);
        return app;
    }

    [Fact]
    public void SetFilter_WithInstalled_FiltersBothTabsAndSavesIt()
    {
        var sut = CreateSut();
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.SetFilter(AppFilter.Installed);

        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.IsFilterInstalled.Should().BeTrue();
        changed.Should().Contain(new[] { nameof(sut.IsFilterAll), nameof(sut.IsFilterInstalled), nameof(sut.IsFilterUpdates) });
        _userPreferencesService.Verify(u => u.SetPreferenceAsync(UserPreferenceKeys.SoftwareAppsFilter, "Installed"), Times.Once);
    }

    [Fact]
    public void SetFilter_WithUpdatesAvailable_FiltersBothTabsAndDoesNotSaveIt()
    {
        var sut = CreateSut();
        sut.SetFilter(AppFilter.Installed);
        sut.SelectWindowsAppsTab();

        sut.SetFilter(AppFilter.UpdatesAvailable);

        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.UpdatesAvailable);
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.UpdatesAvailable);
        sut.IsFilterUpdates.Should().BeTrue();
        _userPreferencesService.Verify(u => u.SetPreferenceAsync(UserPreferenceKeys.SoftwareAppsFilter, "UpdatesAvailable"), Times.Never);

        sut.SelectExternalAppsTab();
        sut.IsFilterUpdates.Should().BeTrue();

        GivenBuilder(BuilderTarget.Config);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.IsFilterInstalled.Should().BeTrue();
    }

    [Fact]
    public void SetFilter_WithIgnoredUpdates_FiltersBothTabsDoesNotSaveAndResetsInBuilderMode()
    {
        var sut = CreateSut();
        sut.SetFilter(AppFilter.Installed);
        sut.SelectWindowsAppsTab();

        sut.SetFilter(AppFilter.IgnoredUpdates);

        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.IgnoredUpdates);
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.IgnoredUpdates);
        sut.IsFilterIgnoredUpdates.Should().BeTrue();
        _userPreferencesService.Verify(u => u.SetPreferenceAsync(UserPreferenceKeys.SoftwareAppsFilter, "IgnoredUpdates"), Times.Never);

        sut.SelectExternalAppsTab();
        sut.IsFilterIgnoredUpdates.Should().BeTrue();

        GivenBuilder(BuilderTarget.Config);
        _applicationModeService.Raise(m => m.ModeChanged += null, EventArgs.Empty);

        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.IsFilterInstalled.Should().BeTrue();
    }

    [Fact]
    public async Task InitializeExternalAppsAsync_WithASavedFilter_RestoresItOnBothTabs()
    {
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsFilter, It.IsAny<string>()))
            .Returns("Installed");
        var sut = CreateSut();

        await sut.InitializeExternalAppsAsync();

        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.IsFilterInstalled.Should().BeTrue();
    }

    [Fact]
    public async Task InitializeExternalAppsAsync_WithTheOldInstalledOnlyBool_CarriesItOver()
    {
        _userPreferencesService.Setup(u => u.GetPreference("SoftwareAppsShowInstalledOnly", false)).Returns(true);
        _userPreferencesService.Setup(u => u.GetPreference(UserPreferenceKeys.SoftwareAppsFilter, It.IsAny<string>()))
            .Returns((string _, string fallback) => fallback);
        var sut = CreateSut();

        await sut.InitializeExternalAppsAsync();

        sut.WindowsAppsViewModel.Filter.Should().Be(AppFilter.Installed);
        sut.ExternalAppsViewModel.Filter.Should().Be(AppFilter.Installed);
    }

    [Fact]
    public async Task UninstallSelected_OnWindowsAppsWithOnlyNotInstalledAppsTicked_IsEnabled()
    {
        var sut = await CreateSutWithApps();
        sut.SelectWindowsAppsTab();
        var app = WindowsAppRow(sut);

        sut.WindowsAppsViewModel.ChangeSelection(() => app.IsSelected = true);

        sut.CanRemoveItems.Should().BeTrue();
    }

    [Fact]
    public async Task UninstallSelected_OnExternalAppsWithOnlyNotInstalledAppsTicked_IsDisabled()
    {
        var sut = await CreateSutWithCatalogApp("7-Zip", UpToDate("Git"));

        Row(sut, "7-Zip").IsSelected = true;

        sut.CanRemoveItems.Should().BeFalse();
        sut.CanInstallItems.Should().BeTrue();
    }

    [Fact]
    public async Task UninstallSelected_OnExternalAppsWithOneInstalledAppTicked_IsEnabled()
    {
        var sut = await CreateSutWithCatalogApp("7-Zip", UpToDate("Git"));

        Row(sut, "7-Zip").IsSelected = true;
        Row(sut, "Git").IsSelected = true;

        sut.CanRemoveItems.Should().BeTrue();
    }

    [Fact]
    public async Task UninstallSelected_OnExternalApps_FollowsATickedAppsInstalledState()
    {
        var sut = await CreateSutWithCatalogApp("7-Zip");
        Row(sut, "7-Zip").IsSelected = true;
        sut.CanRemoveItems.Should().BeFalse();

        Row(sut, "7-Zip").IsInstalled = true;
        sut.CanRemoveItems.Should().BeTrue();
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected (1)");

        Row(sut, "7-Zip").IsInstalled = false;
        sut.CanRemoveItems.Should().BeFalse();
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected");
    }

    private async Task<SoftwareAppsViewModel> CreateSutWithCatalogApp(string name, params InstalledApp[] apps)
    {
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(new[]
        {
            new ItemDefinition { Id = name, Name = name, Description = "", GroupName = "Utilities", WinGetPackageId = [$"Publisher.{name}"] },
        });
        return await CreateSutWithApps(apps);
    }

    [Fact]
    public async Task PrimaryActionText_WithTickedApps_NamesWhatTheButtonWillDo()
    {
        var sut = await CreateSutWithApps(WithUpdate("Git"), UpToDate("VLC"));
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected");

        Row(sut, "VLC").IsSelected = true;
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected (1)");
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected (1)");
        changed.Should().Contain(nameof(sut.PrimaryActionText));
        changed.Should().Contain(nameof(sut.RemoveButtonText));

        Row(sut, "Git").IsSelected = true;
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallOrUpdateSelected (2)");
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected (2)");

        Row(sut, "VLC").IsSelected = false;
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_UpdateSelected (1)");
        sut.CanInstallItems.Should().BeTrue();
    }

    [Fact]
    public async Task PrimaryActionText_WhenAnUpdateGoesAwayAfterAScan_FollowsIt()
    {
        var sut = await CreateSutWithApps(WithUpdate("Git"));
        Row(sut, "Git").IsSelected = true;
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_UpdateSelected (1)");
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        GivenScan(UpToDate("Git"));
        await sut.ExternalAppsViewModel.RefreshInstalledAppsAsync();

        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected (1)");
        changed.Should().Contain(nameof(sut.PrimaryActionText));
    }

    [Fact]
    public async Task ActionLabels_FilterAndTabChanges_CountAllCheckedRowsOnTheActiveTab()
    {
        var sut = await CreateSutWithApps(WithUpdate("Git"), UpToDate("VLC"));
        sut.ExternalAppsViewModel.ChangeSelection(() =>
        {
            Row(sut, "Git").IsSelected = true;
            Row(sut, "VLC").IsSelected = true;
        });
        sut.SearchText = "Git";

        sut.PrimaryActionText.Should().EndWith(" (2)");
        sut.RemoveButtonText.Should().EndWith(" (2)");
        sut.SelectWindowsAppsTab();
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected");
        var app = WindowsAppRow(sut);
        sut.WindowsAppsViewModel.ChangeSelection(() => app.IsSelected = true);
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected (1)");
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected (1)");

        sut.SelectExternalAppsTab();
        sut.ExternalAppsViewModel.ClearSelections();
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected");
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected");
    }

    [Fact]
    public async Task ActionLabels_ReviewOfAnAvailableUpdate_CountsInstallAndRemoveChoices()
    {
        _applicationModeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.ConfigReview);
        var sut = await CreateSutWithApps(WithUpdate("Git"));
        sut.IsInReviewMode = true;
        Row(sut, "Git").IsSelected = true;

        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected (1)");
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected (1)");
    }

    [Fact]
    public async Task ActionLabels_UnattendedBuilder_CountsOnlyTheAnswerFileAction()
    {
        GivenBuilder(BuilderTarget.Autounattend);
        var sut = await CreateSutWithCatalogApp("7-Zip");
        Row(sut, "7-Zip").IsSelected = true;
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected (1)");
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected");

        sut.SelectWindowsAppsTab();
        var app = WindowsAppRow(sut);
        sut.WindowsAppsViewModel.ChangeSelection(() => app.IsSelected = true);
        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected");
        sut.RemoveButtonText.Should().Be("SoftwareApps_Button_UninstallSelected (1)");
    }

    [Fact]
    public async Task PrimaryActionText_OnWindowsApps_KeepsTheInstallLabel()
    {
        var sut = await CreateSutWithApps(WithUpdate("Git"));
        Row(sut, "Git").IsSelected = true;

        sut.SelectWindowsAppsTab();

        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected");
    }

    [Fact]
    public async Task InstallSelectedItemsCommand_OnExternalSoftwareWithAnUpdate_UpdatesWithoutAsking()
    {
        var sut = await CreateSutWithApps(WithUpdate("Git"));
        GivenUpdatesRun();
        sut.CanInstallItems.Should().BeFalse();
        Row(sut, "Git").IsSelected = true;
        sut.CanInstallItems.Should().BeTrue();

        await sut.InstallSelectedItemsCommand.ExecuteAsync(null);

        _installedAppsService.Verify(s => s.UpdateAsync(
            It.Is<InstalledApp>(a => a.Name == "Git"), It.IsAny<CancellationToken>()), Times.Once);
        _extDialogService.Verify(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()), Times.Never);
    }

    // Builder authors a file without touching this PC, so the button neither offers nor runs an update.
    [Fact]
    public async Task InstallSelectedItemsCommand_InBuilder_KeepsTheInstallLabelAndUpdatesNothing()
    {
        GivenBuilder(BuilderTarget.Config);
        var sut = await CreateSutWithApps(WithUpdate("Git"));
        GivenUpdatesRun();
        Row(sut, "Git").IsSelected = true;

        await sut.InstallSelectedItemsCommand.ExecuteAsync(null);

        sut.PrimaryActionText.Should().Be("SoftwareApps_Button_InstallSelected");
        sut.CanInstallItems.Should().BeFalse();
        _installedAppsService.Verify(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CanExportSelected_ActiveTabSelection_RemainsEnabledInBuilderMode()
    {
        GivenBuilder(BuilderTarget.Config);
        var sut = await CreateSutWithApps(UpToDate("Git"));
        var winApp = WindowsAppRow(sut);
        sut.CanExportSelected.Should().BeFalse();
        sut.ExportSelectedListCommand.CanExecute(null).Should().BeFalse();

        Row(sut, "Git").IsSelected = true;
        sut.CanExportSelected.Should().BeTrue();
        sut.ExportSelectedListCommand.CanExecute(null).Should().BeTrue();

        sut.SelectWindowsAppsTab();
        sut.CanExportSelected.Should().BeFalse();

        sut.WindowsAppsViewModel.ChangeSelection(() => winApp.IsSelected = true);
        sut.CanExportSelected.Should().BeTrue();

        sut.SelectExternalAppsTab();
        sut.CanExportSelected.Should().BeTrue();
    }

    [Fact]
    public async Task ExportSelectedList_OnWindowsApps_ExportsOnlyCheckedRowsWithSelectedFilenameAndTitle()
    {
        var sut = await CreateSutWithApps();
        sut.SelectWindowsAppsTab();
        var alpha = new AppItemViewModel(
            new ItemDefinition { Id = "win-a", Name = "AlphaApp", Description = "", GroupName = "System", AppxPackageName = ["Alpha.App"] },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object);
        var beta = new AppItemViewModel(
            new ItemDefinition { Id = "win-b", Name = "BetaApp", Description = "", GroupName = "System", AppxPackageName = ["Beta.App"] },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object);
        sut.WindowsAppsViewModel.Items.Add(alpha);
        sut.WindowsAppsViewModel.Items.Add(beta);
        sut.WindowsAppsViewModel.ChangeSelection(() => alpha.IsSelected = true);

        string? pickerTitle = null;
        string? defaultFileName = null;
        _filePicker.Setup(p => p.PickSavePath(It.IsAny<string>(), "CSV Files", "*.csv", It.IsAny<string>(), "csv"))
            .Callback((string title, string _, string _, string fileName, string _) =>
            {
                pickerTitle = title;
                defaultFileName = fileName;
            })
            .Returns(@"C:\selected-win.csv");
        string? written = null;
        _fileSystemService.Setup(f => f.WriteAllTextAsync(@"C:\selected-win.csv", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((string _, string contents, CancellationToken _) => written = contents)
            .Returns(Task.CompletedTask);

        await sut.ExportSelectedListCommand.ExecuteAsync(null);

        pickerTitle.Should().Be("SoftwareApps_ExportSelected_DialogTitle");
        defaultFileName.Should().StartWith("Winhance_WindowsApps_Selected_").And.EndWith(".csv");
        written.Should().StartWith("\uFEFF" + string.Join(',', sut.WindowsAppsColumns().Select(c => c.Header)) + "\r\n");
        written.Should().Contain("AlphaApp");
        written.Should().NotContain("BetaApp");
    }

    [Fact]
    public async Task ExportSelectedList_OnExternalApps_ExportsOnlyCheckedRowsIncludingUninstalledPackageSearchItem()
    {
        var sut = await CreateSutWithCatalogApp("7-Zip", UpToDate("Git"));
        var searchItem = new AppItemViewModel(
            new ItemDefinition
            {
                Id = WinGetPackageItem.IdPrefix + "Mozilla.Firefox",
                Name = "Firefox",
                Description = "",
                GroupName = "WinGet",
                WinGetPackageId = ["Mozilla.Firefox"],
                IsInstalled = false,
            },
            _extLocalizationService.Object,
            _extDispatcherService.Object,
            _themeService.Object);
        sut.ExternalAppsViewModel.Items.Add(searchItem);

        Row(sut, "7-Zip").IsSelected = false;
        Row(sut, "Git").IsSelected = true;
        searchItem.IsSelected = true;

        string? pickerTitle = null;
        string? defaultFileName = null;
        _filePicker.Setup(p => p.PickSavePath(It.IsAny<string>(), "CSV Files", "*.csv", It.IsAny<string>(), "csv"))
            .Callback((string title, string _, string _, string fileName, string _) =>
            {
                pickerTitle = title;
                defaultFileName = fileName;
            })
            .Returns(@"C:\selected-ext.csv");
        string? written = null;
        _fileSystemService.Setup(f => f.WriteAllTextAsync(@"C:\selected-ext.csv", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((string _, string contents, CancellationToken _) => written = contents)
            .Returns(Task.CompletedTask);

        await sut.ExportSelectedListCommand.ExecuteAsync(null);

        pickerTitle.Should().Be("SoftwareApps_ExportSelected_DialogTitle");
        defaultFileName.Should().StartWith("Winhance_ExternalApps_Selected_").And.EndWith(".csv");
        written.Should().StartWith("\uFEFF" + string.Join(',', sut.ExternalAppsColumns().Select(c => c.Header)) + "\r\n");
        written.Should().Contain("Git");
        written.Should().Contain("Firefox").And.Contain("Mozilla.Firefox");
        written.Should().NotContain("7-Zip");
    }

    [Fact]
    public async Task ExportSelectedList_WhenNoneSelectedOrPickerCancelled_DoesNothing()
    {
        var sut = await CreateSutWithApps(UpToDate("Git"));

        await sut.ExportSelectedListCommand.ExecuteAsync(null);
        _filePicker.Verify(p => p.PickSavePath(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);

        Row(sut, "Git").IsSelected = true;
        await sut.ExportSelectedListCommand.ExecuteAsync(null);
        _filePicker.Verify(p => p.PickSavePath(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        _fileSystemService.Verify(f => f.WriteAllTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LanguageChanged_ExportSelectedListText_RaisesPropertyChanged()
    {
        var sut = await CreateSutWithApps();
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _parentLocalizationService.Raise(l => l.LanguageChanged += null, EventArgs.Empty);

        changed.Should().Contain(nameof(sut.ExportSelectedListText));
    }
}
