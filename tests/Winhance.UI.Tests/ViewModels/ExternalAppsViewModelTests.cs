using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Infrastructure.Features.SoftwareApps.Services;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.SoftwareApps.Models;
using Winhance.UI.Features.SoftwareApps.ViewModels;
using Winhance.UI.Tests.Helpers;
using Xunit;
using Winhance.TestSupport;

namespace Winhance.UI.Tests.ViewModels;

public class ExternalAppsViewModelTests
{
    private readonly Mock<IExternalAppsService> _externalAppsService = new();
    private readonly Mock<IInstalledAppsService> _installedAppsService = new();
    private readonly Mock<IAppInstallationService> _appInstallationService = new();
    private readonly Mock<IStagedAppInstaller> _stagedAppInstaller = new();
    private readonly Mock<IInstallOptionsService> _installOptions = new();
    private readonly Mock<ITaskProgressService> _progressService = new();
    private readonly Mock<ILogService> _logService = new();
    private readonly Mock<IDialogService> _dialogService = new();
    private readonly Mock<ILocalizationService> _localizationService = new();
    private readonly Mock<IDispatcherService> _dispatcherService = new();
    private readonly Mock<IThemeService> _themeService = new();
    private readonly Mock<IIgnoredAppUpdatesService> _ignoredAppUpdates = new();

    public ExternalAppsViewModelTests()
    {
        _dispatcherService.Inline(runWithContext: true, withEnqueue: false, syncAsync: true);

        _localizationService.Setup(l => l.GetString(It.IsAny<string>()))
            .Returns<string>(k => k);
        _localizationService.MirrorTryGetString();
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
    }

    private ExternalAppsViewModel CreateSut() => new(
        _externalAppsService.Object,
        _installedAppsService.Object,
        _appInstallationService.Object,
        _stagedAppInstaller.Object,
        _installOptions.Object,
        _progressService.Object,
        _logService.Object,
        _dialogService.Object,
        _localizationService.Object,
        _dispatcherService.Object,
        _themeService.Object,
        ignoredAppUpdates: _ignoredAppUpdates.Object);

    private ItemDefinition CreateTestItem(string id, string name = "Test App",
        string group = "Browsers", bool isInstalled = false) => new()
    {
        Id = id,
        Name = name,
        Description = $"Description for {name}",
        GroupName = group,
        WinGetPackageId = new[] { $"Publisher.{name.Replace(" ", "")}" },
        IsInstalled = isInstalled
    };

    private void GivenCatalogForInstall(params ItemDefinition[] items)
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(items);
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _progressService.Setup(p => p.CreateDetailedProgress())
            .Returns(new Progress<TaskProgressDetail>());
        _progressService.Setup(p => p.StartTask(It.IsAny<string>(), It.IsAny<bool>())).Returns(new CancellationTokenSource());
        _localizationService.Setup(l => l.GetString(It.IsAny<string>(), It.IsAny<object[]>()))
            .Returns<string, object[]>((key, args) => $"{key}: {string.Join(", ", args)}");
    }

    private void GivenWinGetSearch(string query, params ItemDefinition[] results) =>
        _externalAppsService.Setup(s => s.SearchPackagesAsync(query, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PackageSearchResult(results, SearchedChocolatey: true));

    private void GivenNewPcInstall(string id, bool succeeds) =>
        _appInstallationService.Setup(s => s.InstallOnNewPcAsync(
                It.Is<ItemDefinition>(d => d.Id == id), It.IsAny<IProgress<TaskProgressDetail>>()))
            .ReturnsAsync(succeeds ? OperationResult<bool>.Succeeded(true) : OperationResult<bool>.Failed("install failed"));

    [Fact]
    public async Task RefreshInstalledAppsAsync_GuestAdditionsOnly_KeepsVirtualBoxUninstalledAndSeparate()
    {
        var virtualBox = new ItemDefinition
        {
            Id = "external-app-virtualbox", Name = "VirtualBox", Description = "",
            RegistryDisplayName = "Oracle VirtualBox {version}", WinGetPackageId = ["Oracle.VirtualBox"],
        };
        const string guest = "Oracle VirtualBox Guest Additions";
        var apps = InstalledAppsBuilder.Build([new UninstallEntry(guest, false, guest + " 7.1.4", "uninstall.exe")], [],
            [new WinGetInstalledPackage("Oracle.VirtualBox", "VirtualBox", "7.1.4", "winget", "7.2.0") { ProductCodes = [guest] }],
            new HashSet<string>(), new Dictionary<string, string>(), [virtualBox], new Dictionary<string, StoreCatalogUpdate>());
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync([virtualBox]);
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan(apps, true, new Dictionary<string, bool> { [virtualBox.Id] = false }));
        var sut = CreateSut();

        await sut.LoadItemsAsync();
        await sut.RefreshInstalledAppsAsync();

        sut.Items.Should().HaveCount(2);
        var host = sut.Items.Single(a => a.Id == virtualBox.Id);
        host.IsInstalled.Should().BeFalse();
        host.Installed.Should().BeNull();
        sut.Items.Single(a => a.Id != virtualBox.Id).Installed.Should().Be(apps.Single());
    }

    [Fact]
    public void Constructor_NewExternalAppsTab_InitializesDefaultsCollectionsAndLabels()
    {
        var sut = CreateSut();

        sut.StatusText.Should().BeEmpty();
        sut.SearchText.Should().BeEmpty();
        sut.IsLoading.Should().BeFalse();
        sut.IsInitialized.Should().BeFalse();
        sut.IsTaskRunning.Should().BeFalse();
        sut.Items.Should().NotBeNull().And.BeEmpty();
        sut.ItemsView.Should().NotBeNull();
        sut.Groups.Should().NotBeNull().And.BeEmpty();
        sut.HasSelectedItems.Should().BeFalse();
        sut.IsAllSelected.Should().BeFalse();
        sut.SelectAllLabel.Should().Be("Common_SelectAll");
        sut.SelectAllInstalledLabel.Should().Be("Common_SelectAll_Installed");
        sut.SelectAllNotInstalledLabel.Should().Be("Common_SelectAll_NotInstalled");
    }

    [Fact]
    public async Task LoadAppsAndCheckInstallationStatusAsync_LoadsItems()
    {
        var items = new List<ItemDefinition>
        {
            CreateTestItem("app1", "Firefox", "Browsers"),
            CreateTestItem("app2", "7-Zip", "Compression")
        };
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(items);
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>
            {
                ["app1"] = true,
                ["app2"] = false
            }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.Items.Should().HaveCount(2);
        sut.IsInitialized.Should().BeTrue();
        sut.IsLoading.Should().BeFalse();
    }

    private static readonly string[] UnavailableIds = ["gone", "gone-installed"];

    [Fact]
    public async Task LoadAppsAndCheckInstallationStatusAsync_AppNoSourceCanInstall_IsHiddenUnlessThisPcHasIt()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(new[]
        {
            CreateTestItem("gone", "Gone App"),
            CreateTestItem("gone-installed", "Kept App"),
            CreateTestItem("fine", "Fine App"),
        });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["gone-installed"] = true }));
        _externalAppsService.Setup(s => s.GetUnavailableAppIdsAsync(It.IsAny<IEnumerable<ItemDefinition>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UnavailableIds);

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.Items.Select(i => i.Id).Should().BeEquivalentTo("gone-installed", "fine");
    }

    [Fact]
    public async Task LoadAppsAndCheckInstallationStatusAsync_WhenAlreadyInitialized_SkipsLoading()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();

        await sut.LoadAppsAndCheckInstallationStatusAsync();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        _externalAppsService.Verify(s => s.GetAppsAsync(), Times.Once);
    }

    [Fact]
    public async Task LoadAppsAndCheckInstallationStatusAsync_OnError_LogsErrorAndCompletes()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ThrowsAsync(new InvalidOperationException("Service error"));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        _logService.Verify(l => l.LogError(
            It.Is<string>(s => s.Contains("Error loading app definitions")),
            It.IsAny<Exception>(), It.IsAny<string>()), Times.Once);
        sut.IsLoading.Should().BeFalse();
    }

    [Fact]
    public async Task LoadAppsAndCheckInstallationStatusAsync_BuildsCategories()
    {
        var items = new List<ItemDefinition>
        {
            CreateTestItem("app1", "Firefox", "Browsers"),
            CreateTestItem("app2", "Chrome", "Browsers"),
            CreateTestItem("app3", "7-Zip", "Compression")
        };
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(items);
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>
            {
                ["app1"] = false,
                ["app2"] = false,
                ["app3"] = false
            }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.Groups.Should().HaveCount(2);
    }

    [Fact]
    public async Task SelectionCounts_VisibleRows_UpdateWithoutRebuildingGroupsOrChangingSortKeys()
    {
        GivenCatalogForInstall(CreateTestItem("a", "Firefox"), CreateTestItem("b", "Chrome"),
            CreateTestItem("c", "7-Zip", "Compression"));
        using var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        var groups = sut.Groups;
        var browsers = groups.Single(g => g.GroupName == "Browsers");
        var firefox = browsers.Apps.Single(a => a.Id == "a");
        var name = firefox.CategoryDisplayName;

        firefox.IsSelected = true;

        sut.Groups.Should().BeSameAs(groups);
        browsers.Header.Text.Should().Be($"{name} (1)");
        browsers.Apps.Should().OnlyContain(a => a.TableSelection.Text == " (1)");
        firefox.CategoryDisplayName.Should().Be(name);
        groups.Single(g => g.GroupName == "Compression").Apps.Single().TableSelection.Text.Should().BeEmpty();

        browsers.Apps.Should().OnlyContain(a => a.TableSelection == firefox.TableSelection);
        int notifications = 0;
        firefox.TableSelection.PropertyChanged += (_, _) => notifications++;
        sut.ToggleSelectAllCommand.Execute(null);
        notifications.Should().Be(1);
        browsers.Header.Text.Should().Be($"{name} (2)");
        sut.SearchText = "Firefox";
        sut.Groups.Single().Header.Text.Should().Be($"{name} (1)");
        firefox.TableSelection.Text.Should().Be(" (1)");
        sut.SearchText = string.Empty;
        sut.Groups[0].Header.Text.Should().Be($"{name} (2)");
        sut.ClearSelections();
        sut.Groups[0].Header.Text.Should().Be(name);
        sut.Items.Should().OnlyContain(a => a.TableSelection.Text == string.Empty);
    }

    [Fact]
    public async Task Filter_Installed_HidesAppsThatAreNotInstalled()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[]
            {
                CreateTestItem("app1", "Firefox", "Browsers"),
                CreateTestItem("app2", "7-Zip", "Compression"),
            });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true, ["app2"] = false }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Filter = AppFilter.Installed;

        sut.Groups.SelectMany(c => c.Apps).Select(a => a.Id).Should().Equal("app1");

        sut.Filter = AppFilter.All;

        sut.Groups.Should().HaveCount(2);
    }

    [Fact]
    public async Task LoadAppsAndCheckInstallationStatusAsync_SortsAppsAlphabeticallyWithinCategories()
    {
        var items = new List<ItemDefinition>
        {
            CreateTestItem("app1", "Firefox", "Browsers"),
            CreateTestItem("app2", "Arc", "Browsers"),
            CreateTestItem("app3", "Chrome", "Browsers")
        };
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(items);
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>
            {
                ["app1"] = false,
                ["app2"] = false,
                ["app3"] = false
            }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.Groups.Should().HaveCount(1);
        var category = sut.Groups[0];
        var names = category.Apps.Select(i => i.Name).ToList();
        names.Should().BeInAscendingOrder();
        names.Should().ContainInOrder("Arc", "Chrome", "Firefox");
    }

    [Fact]
    public async Task LoadItemsAsync_DelegatesToLoadAppsAndCheckInstallationStatus()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();
        await sut.LoadItemsAsync();

        sut.IsInitialized.Should().BeTrue();
    }

    [Fact]
    public async Task RecheckInstallationStatusAsync_WhenNotInitialized_SetsWaitMessage()
    {
        var sut = CreateSut();

        await sut.RecheckInstallationStatusAsync();

        sut.StatusText.Should().Be("Progress_WaitForInitialLoad");
    }

    [Fact]
    public async Task StatusText_OnALanguageSwitch_IsReadAgainInTheNewLanguage()
    {
        var sut = CreateSut();
        await sut.RecheckInstallationStatusAsync();
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        _localizationService.Setup(l => l.GetString(It.IsAny<string>())).Returns<string>(k => $"fr:{k}");

        _localizationService.Raise(l => l.LanguageChanged += null, EventArgs.Empty);

        changed.Should().Contain(nameof(sut.StatusText));
        sut.StatusText.Should().Be("fr:Progress_WaitForInitialLoad");
    }

    [Fact]
    public async Task RecheckInstallationStatusAsync_AfterALanguageSwitch_ShowsTheLoaderInTheNewLanguage()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        string? loaderText = null;
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>()))
            .Callback(() => loaderText = sut.StatusText)
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));
        _localizationService.Setup(l => l.GetString(It.IsAny<string>())).Returns<string>(k => $"fr:{k}");
        _localizationService.Raise(l => l.LanguageChanged += null, EventArgs.Empty);

        await sut.RecheckInstallationStatusAsync();

        loaderText.Should().Be("fr:Progress_LoadingExternalApps");
    }

    [Fact]
    public async Task RecheckInstallationStatusAsync_WhenInitialized_InvalidatesCacheAndRefreshes()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(Enumerable.Empty<ItemDefinition>());
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool>()));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        await sut.RecheckInstallationStatusAsync();

        _installedAppsService.Verify(s => s.Invalidate(), Times.Once);
        sut.IsLoading.Should().BeFalse();
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_WhenNoItemsSelected_ShowsWarning()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[] { CreateTestItem("app1") });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = false }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        await sut.InstallOrUpdateSelectedAsync();

        _dialogService.Verify(d => d.ShowWarningAsync(
            It.Is<string>(s => s.Contains("ExternalApps_NoSelection_Install")),
            It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_WhenUserCancelsConfirmation_DoesNotInstall()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[] { CreateTestItem("app1") });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = false }));
        _dialogService.Setup(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()))
            .ReturnsAsync(new ConfirmationResponse { Confirmed = false, CheckboxChecked = false });

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Items[0].IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        _externalAppsService.Verify(s => s.InstallAppAsync(
            It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsAsync_WhenNoItemsSelected_ShowsWarning()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[] { CreateTestItem("app1") });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        await sut.UninstallAppsAsync();

        _dialogService.Verify(d => d.ShowWarningAsync(
            It.Is<string>(s => s.Contains("ExternalApps_NoSelection_Uninstall")),
            It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task UninstallAppsAsync_WhenTheUninstallThrows_ShowsTheErrorAndFailsTheTask()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[] { CreateTestItem("app1") });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true }));
        _dialogService.Setup(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()))
            .ReturnsAsync(new ConfirmationResponse { Confirmed = true, CheckboxChecked = false });
        _externalAppsService.Setup(s => s.UninstallAppAsync(It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        _progressService.Setup(p => p.CreateDetailedProgress())
            .Returns(new Progress<TaskProgressDetail>());
        _localizationService.Setup(l => l.GetString(It.IsAny<string>(), It.IsAny<object[]>()))
            .Returns<string, object[]>((key, args) => $"{key}: {string.Join(", ", args)}");

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Items[0].IsSelected = true;

        await sut.UninstallAppsAsync();

        _dialogService.Verify(d => d.ShowErrorAsync(
            It.Is<string>(s => s.StartsWith("Progress_WinGet_UninstallationError") && s.Contains("boom")),
            It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        _progressService.Verify(p => p.FailTask(), Times.Once);
        sut.IsTaskRunning.Should().BeFalse();
    }

    private void GivenUninstallFails(ItemDefinition app, bool stillInstalled)
    {
        GivenCatalogForInstall(app);
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { [app.Id] = stillInstalled }));
        _dialogService.Setup(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()))
            .ReturnsAsync(new ConfirmationResponse { Confirmed = true, CheckboxChecked = false });
        _externalAppsService.Setup(s => s.UninstallAppAsync(It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>()))
            .ReturnsAsync(OperationResult<bool>.Failed("uninstall failed"));
    }

    [Fact]
    public async Task UninstallAppsAsync_AppNotOnThisPc_SaysSoInOneWarning()
    {
        GivenUninstallFails(CreateTestItem("app1", "7-Zip"), stillInstalled: false);
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Items[0].IsSelected = true;

        await sut.UninstallAppsAsync();

        _dialogService.Verify(d => d.ShowWarningAsync(
            It.Is<string>(m => m.Contains("ExternalApps_UninstallNotFound") && m.Contains("7-Zip") && !m.Contains("ExternalApps_UninstallFailed")),
            It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        _dialogService.Verify(d => d.ShowWarningAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task UninstallAppsAsync_AppStillInstalledAfterTheRun_NamesItAsNotRemoved()
    {
        GivenUninstallFails(CreateTestItem("app1", "Brave"), stillInstalled: true);
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Items[0].IsSelected = true;

        await sut.UninstallAppsAsync();

        _dialogService.Verify(d => d.ShowWarningAsync(
            It.Is<string>(m => m.Contains("ExternalApps_UninstallFailed") && m.Contains("Brave") && !m.Contains("ExternalApps_UninstallNotFound")),
            It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task UninstallAppsAsync_CancelledRun_WarnsOfNothing()
    {
        GivenUninstallFails(CreateTestItem("app1", "Brave"), stillInstalled: true);
        var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        _progressService.Setup(p => p.StartTask(It.IsAny<string>(), It.IsAny<bool>())).Returns(cancelled);
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Items[0].IsSelected = true;

        await sut.UninstallAppsAsync();

        _dialogService.Verify(d => d.ShowWarningAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_WhenTheInstallThrows_ShowsTheErrorAndFailsTheTask()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Alpha"));
        _dialogService.Setup(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()))
            .ReturnsAsync(new ConfirmationResponse { Confirmed = true });
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>?>(), It.IsAny<bool>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Items[0].IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        _dialogService.Verify(d => d.ShowErrorAsync(
            It.Is<string>(s => s.StartsWith("Progress_WinGet_InstallationError") && s.Contains("Alpha") && s.Contains("boom")),
            It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        _progressService.Verify(p => p.FailTask(), Times.Once);
        sut.IsTaskRunning.Should().BeFalse();
        sut.Items[0].IsSelected.Should().BeTrue("an app that did not install stays ticked for another try");
    }

    [Fact]
    public async Task RecheckInstallationStatusAsync_WhenTheRecheckThrows_ThrowsAndClearsLoading()
    {
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        _installedAppsService.Setup(s => s.Invalidate()).Throws(new InvalidOperationException("boom"));

        var recheck = () => sut.RecheckInstallationStatusAsync();

        await recheck.Should().ThrowAsync<InvalidOperationException>();
        sut.IsLoading.Should().BeFalse();
    }

    [Fact]
    public async Task ClearSelections_DeselectsAllItems()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[]
            {
                CreateTestItem("app1", "Firefox"),
                CreateTestItem("app2", "Chrome")
            });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true, ["app2"] = false }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        foreach (var item in sut.Items) item.IsSelected = true;
        sut.HasSelectedItems.Should().BeTrue();

        sut.ClearSelections();

        sut.Items.Should().OnlyContain(i => !i.IsSelected);
        sut.HasSelectedItems.Should().BeFalse();
    }

    [Fact]
    public async Task SelectedItemsChanged_RaisedWhenItemSelectionChanges()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[] { CreateTestItem("app1") });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = false }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        bool eventRaised = false;
        sut.SelectedItemsChanged += (_, _) => eventRaised = true;

        sut.Items[0].IsSelected = true;

        eventRaised.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleSelectAll_SelectsAllItems()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[]
            {
                CreateTestItem("app1"),
                CreateTestItem("app2")
            });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = false, ["app2"] = false }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.ToggleSelectAllCommand.Execute(null);

        sut.Items.Should().OnlyContain(i => i.IsSelected);
        sut.IsAllSelected.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleSelectAllInstalled_SelectsOnlyInstalledItems()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[]
            {
                CreateTestItem("app1", isInstalled: true),
                CreateTestItem("app2", isInstalled: false)
            });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true, ["app2"] = false }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.ToggleSelectAllInstalledCommand.Execute(null);

        var installedItem = sut.Items.First(i => i.IsInstalled);
        var notInstalledItem = sut.Items.First(i => !i.IsInstalled);

        installedItem.IsSelected.Should().BeTrue();
        notInstalledItem.IsSelected.Should().BeFalse();
    }

    [Fact]
    public async Task ToggleSelectAllNotInstalled_SelectsOnlyNotInstalledItems()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[]
            {
                CreateTestItem("app1", isInstalled: true),
                CreateTestItem("app2", isInstalled: false)
            });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true, ["app2"] = false }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.ToggleSelectAllNotInstalledCommand.Execute(null);

        var installedItem = sut.Items.First(i => i.IsInstalled);
        var notInstalledItem = sut.Items.First(i => !i.IsInstalled);

        installedItem.IsSelected.Should().BeFalse();
        notInstalledItem.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task InstallApps_WhenNoItemsSelected_ReturnsEarly()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[] { CreateTestItem("app1") });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = false }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        await sut.InstallApps(skipConfirmation: true);

        _externalAppsService.Verify(s => s.InstallAppAsync(
            It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Never);
    }

    [Fact]
    public async Task InstallApps_InstallsTheSelectionThroughTheLiveRouteAndClearsIt()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"));
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Items[0].IsSelected = true;

        await sut.InstallApps(skipConfirmation: true);

        _appInstallationService.Verify(s => s.InstallAppAsync(
            It.Is<ItemDefinition>(d => d.Id == "app1"), It.IsAny<IProgress<TaskProgressDetail>>(), false), Times.Once);
        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Never);
        sut.HasSelectedItems.Should().BeFalse();
    }

    [Fact]
    public async Task InstallApps_KeepsTheAppsThatFailedChecked()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"), CreateTestItem("app2", "Chrome"));
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.Is<ItemDefinition>(d => d.Id == "app1"), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.Is<ItemDefinition>(d => d.Id == "app2"), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<bool>.Failed("install failed"));
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        foreach (var item in sut.Items)
            item.IsSelected = true;

        await sut.InstallApps(skipConfirmation: true);

        sut.Items.Single(i => i.Id == "app1").IsSelected.Should().BeFalse();
        sut.Items.Single(i => i.Id == "app2").IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task InstallOnNewPcAsync_InstallsExactlyTheGivenIdsThroughTheNewPcRoute()
    {
        GivenCatalogForInstall(
            CreateTestItem("app1", "Firefox"),
            CreateTestItem("app2", "Chrome"),
            CreateTestItem("app3", "7-Zip"));
        GivenNewPcInstall("app1", succeeds: true);
        GivenNewPcInstall("app3", succeeds: true);
        var sut = CreateSut();

        await sut.InstallOnNewPcAsync(["app1", "app3"], null);

        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.Is<ItemDefinition>(d => d.Id == "app1"), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Once);
        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.Is<ItemDefinition>(d => d.Id == "app3"), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Once);
        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.Is<ItemDefinition>(d => d.Id == "app2"), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Never);
        _appInstallationService.Verify(s => s.InstallAppAsync(
            It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()), Times.Never);
        _stagedAppInstaller.Verify(s => s.FindAll(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task InstallOnNewPcAsync_RunsTheOwnInstallersAndShowsTheDoneDialog()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"));
        GivenNewPcInstall("app1", succeeds: true);
        var reader = new StagedInstaller("Reader", @"C:\Custom\Reader");
        _stagedAppInstaller.Setup(s => s.FindAll(@"C:\Custom"))
            .Returns(new[] { reader });
        _stagedAppInstaller.Setup(s => s.InstallAsync(
                reader, It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        using var cancellation = new CancellationTokenSource();
        _progressService.Setup(p => p.StartTask(It.IsAny<string>(), It.IsAny<bool>())).Returns(cancellation);
        var sut = CreateSut();

        await sut.InstallOnNewPcAsync(["app1"], @"C:\Custom");

        _stagedAppInstaller.Verify(s => s.InstallAsync(
            reader, It.IsAny<IProgress<TaskProgressDetail>>(), cancellation.Token), Times.Once);
        _dialogService.Verify(d => d.ShowInformationAsync(
            "ExternalApps_NewPc_Done", "ExternalApps_NewPc_Title", It.IsAny<string>()), Times.Once);
        _dialogService.Verify(d => d.ShowWarningAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task InstallOnNewPcAsync_WhenAnAppFails_NamesItAndTheUnknownIdAndKeepsItChecked()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"), CreateTestItem("app2", "Chrome"));
        GivenNewPcInstall("app1", succeeds: true);
        GivenNewPcInstall("app2", succeeds: false);
        var sut = CreateSut();

        await sut.InstallOnNewPcAsync(["app1", "app2", "retired-app"], null);

        _dialogService.Verify(d => d.ShowWarningAsync(
            It.Is<string>(m => m.StartsWith("ExternalApps_NewPc_Failed: 1, 3,")
                && m.Contains("Chrome") && m.Contains("retired-app") && !m.Contains("Firefox")),
            "ExternalApps_NewPc_Title",
            It.IsAny<string>()), Times.Once);
        sut.Items.Single(i => i.Id == "app1").IsSelected.Should().BeFalse();
        sut.Items.Single(i => i.Id == "app2").IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task InstallOnNewPcAsync_WhenAppFailsWithReason_IncludesReasonInWarningDialog()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "WhatsApp"));
        _appInstallationService
            .Setup(s => s.InstallOnNewPcAsync(It.Is<ItemDefinition>(d => d.Id == "app1"), It.IsAny<IProgress<TaskProgressDetail>?>()))
            .ReturnsAsync(OperationResult<bool>.Failed("Microsoft Store install timed out"));
        var sut = CreateSut();

        await sut.InstallOnNewPcAsync(["app1"], null);

        _dialogService.Verify(d => d.ShowWarningAsync(
            It.Is<string>(m => m.Contains("WhatsApp (Microsoft Store install timed out)")),
            "ExternalApps_NewPc_Title",
            It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task SearchPackagesAsync_ShowsEachManagersResultsInTheirOwnCategoryAfterTheCatalog()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox", "Browsers"));
        GivenWinGetSearch("player", ChocoPackageItem.Create("mpv"), WinGetPackageItem.Create("VideoLAN.VLC", "VLC media player"));
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        await sut.SearchPackagesAsync("player", CancellationToken.None);

        sut.Items.Should().Contain(i => i.Id == "winget-VideoLAN.VLC").And.Contain(i => i.Id == "choco-mpv");
        sut.Groups.Select(c => c.GroupName).Should().Equal("Browsers", WinGetPackageItem.GroupName, ChocoPackageItem.GroupName);
        sut.IsSearchingPackages.Should().BeFalse();
        sut.IsChocolateyNoteVisible.Should().BeFalse();
    }

    [Fact]
    public async Task SearchPackagesAsync_SaysSoWhenChocolateyCouldNotBeSearched()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"));
        _externalAppsService.Setup(s => s.SearchPackagesAsync("player", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PackageSearchResult([], SearchedChocolatey: false));
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        await sut.SearchPackagesAsync("player", CancellationToken.None);

        sut.IsChocolateyNoteVisible.Should().BeTrue();
    }

    [Fact]
    public async Task InstallOnNewPcAsync_InstallsAChocolateyPickSavedByItsId()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"));
        GivenNewPcInstall("choco-mpv", succeeds: true);
        var sut = CreateSut();

        await sut.InstallOnNewPcAsync(["choco-mpv"], null);

        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.Is<ItemDefinition>(d => d.ChocoPackageId == "mpv"), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Once);
    }

    [Fact]
    public async Task SearchText_TooShortForWinGet_DropsUntickedResultsAndKeepsTickedOnesVisible()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"));
        GivenWinGetSearch("player",
            WinGetPackageItem.Create("VideoLAN.VLC", "VLC media player"),
            WinGetPackageItem.Create("Contoso.Player", "Contoso Player"));
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        await sut.SearchPackagesAsync("player", CancellationToken.None);
        sut.Items.Single(i => i.Id == "winget-VideoLAN.VLC").IsSelected = true;

        sut.SearchText = "zz";

        sut.Items.Select(i => i.Id).Should().BeEquivalentTo("app1", "winget-VideoLAN.VLC");
        sut.Groups.Should().ContainSingle().Which.GroupName.Should().Be(WinGetPackageItem.GroupName);
    }

    [Fact]
    public async Task InstallOnNewPcAsync_AlreadyInstalledPackage_IsNeitherReinstalledNorReportedUnknown()
    {
        var sut = await CreateScannedSut(Scanned("reg:user:ff", "FFmpeg") with { WinGetId = "Gyan.FFmpeg" });

        await sut.InstallOnNewPcAsync(["winget-Gyan.FFmpeg", "winget-gyan.ffmpeg"], null);

        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Never);
        _dialogService.Verify(d => d.ShowInformationAsync(
            "ExternalApps_NewPc_Done", "ExternalApps_NewPc_Title", It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task InstallOnNewPcAsync_InstallsAWinGetPickSavedByItsId()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"));
        GivenNewPcInstall("winget-VideoLAN.VLC", succeeds: true);
        var sut = CreateSut();

        await sut.InstallOnNewPcAsync(["winget-VideoLAN.VLC"], null);

        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.Is<ItemDefinition>(d => d.WinGetPackageId![0] == "VideoLAN.VLC"), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Once);
        _dialogService.Verify(d => d.ShowInformationAsync(
            "ExternalApps_NewPc_Done", "ExternalApps_NewPc_Title", It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task Load_UpdatesInstalledStatus()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync())
            .ReturnsAsync(new[] { CreateTestItem("app1") });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true }));

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.Items[0].IsInstalled.Should().BeTrue();
    }

    private static InstalledApp Scanned(string key, string name, string? catalogId = null, string? availableVersion = null) =>
        new(key, name, InstalledAppKind.Program)
        {
            Version = "1.0",
            WinGetId = name,
            CatalogId = catalogId,
            UpdateVia = availableVersion is null ? PackageSources.None : PackageSources.WinGet,
            AvailableVersion = availableVersion,
        };

    private void GivenScan(params InstalledApp[] apps) =>
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstalledAppsScan(apps, true, new Dictionary<string, bool>()));

    private async Task<ExternalAppsViewModel> CreateScannedSut(params InstalledApp[] apps)
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox", isInstalled: true), CreateTestItem("app2", "7-Zip", "Compression"));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true, ["app2"] = false }));
        GivenScan(apps);
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        await sut.RefreshInstalledAppsAsync();
        return sut;
    }

    [Fact]
    public async Task ToggleSelectAllWithUpdates_SelectsOnlyAppsWithAnUpdate()
    {
        var sut = await CreateScannedSut(FirefoxScan(availableVersion: "2.0"));

        sut.UpdatesCount.Should().Be(1);
        sut.HasUpdates.Should().BeTrue();

        sut.ToggleSelectAllWithUpdatesCommand.Execute(null);

        sut.Items.Single(i => i.Id == "app1").IsSelected.Should().BeTrue();
        sut.Items.Single(i => i.Id == "app2").IsSelected.Should().BeFalse();
        sut.IsAllSelectedWithUpdates.Should().BeTrue();

        sut.ToggleSelectAllWithUpdatesCommand.Execute(null);

        sut.Items.Single(i => i.Id == "app1").IsSelected.Should().BeFalse();
        sut.IsAllSelectedWithUpdates.Should().BeFalse();
    }

    [Fact]
    public async Task SelectAllWithUpdates_IsOff_WhenNoAppHasAnUpdate()
    {
        var sut = await CreateScannedSut(FirefoxScan());

        sut.HasUpdates.Should().BeFalse();
        sut.UpdatesCount.Should().Be(0);
        sut.IsAllSelectedWithUpdates.Should().BeFalse();
    }

    [Fact]
    public async Task SelectAllInstalled_WhenTheSearchShowsNoTickedInstalledApp_IsUnticked()
    {
        var sut = await CreateScannedSut();
        var boxes = new SelectAllBoxes(sut);
        sut.Items.Single(i => i.Id == "app1").IsSelected = true;

        sut.SearchText = "7-";

        sut.IsAllSelectedInstalled.Should().BeFalse();
        boxes.ShouldShowWhatTheRowsSay();
    }

    [Fact]
    public async Task ToggleSelectAll_WhileSearching_TicksOnlyTheShownRows()
    {
        var sut = await CreateScannedSut();
        sut.SearchText = "7-";

        sut.ToggleSelectAllCommand.Execute(null);

        sut.Items.Single(i => i.Id == "app2").IsSelected.Should().BeTrue();
        sut.Items.Single(i => i.Id == "app1").IsSelected.Should().BeFalse();
        sut.IsAllSelected.Should().BeTrue();
    }

    [Fact]
    public async Task SelectAllBoxes_WhenAnUntickedRowTurnsOutInstalled_FollowTheRows()
    {
        var sut = await CreateScannedSut();
        sut.Items.Single(i => i.Id == "app1").IsSelected = true;
        var boxes = new SelectAllBoxes(sut);

        sut.Items.Single(i => i.Id == "app2").IsInstalled = true;

        sut.IsAllSelectedInstalled.Should().BeFalse();
        boxes.ShouldShowWhatTheRowsSay();
    }

    [Fact]
    public async Task SelectAll_WhenANewSearchDropsTheOnlyUntickedRow_FollowsTheRows()
    {
        var sut = await CreateScannedSut();
        GivenWinGetSearch("player", WinGetPackageItem.Create("Contoso.Player", "Contoso Player"));
        await sut.SearchPackagesAsync("player", CancellationToken.None);
        sut.Items.Single(i => i.Id == "app1").IsSelected = true;
        sut.Items.Single(i => i.Id == "app2").IsSelected = true;
        var boxes = new SelectAllBoxes(sut);
        GivenWinGetSearch("zzz");

        await sut.SearchPackagesAsync("zzz", CancellationToken.None);

        sut.IsAllSelected.Should().BeTrue();
        boxes.ShouldShowWhatTheRowsSay();
    }

    [Fact]
    public async Task SelectAllWithUpdates_Notifies_WhenAnAppGainsAnUpdate()
    {
        var sut = await CreateScannedSut(FirefoxScan());
        var changed = new List<string>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        sut.Items.Single(i => i.Id == "app1").Installed = FirefoxScan(availableVersion: "2.0");

        changed.Should().Contain([nameof(sut.UpdatesCount), nameof(sut.HasUpdates), nameof(sut.SelectAllWithUpdatesLabel), nameof(sut.IsAllSelectedWithUpdates)]);
    }

    [Fact]
    public async Task RefreshInstalledAppsAsync_ScanResult_GivesCatalogAppsTheirUpdateAndListsTheRestInTheirOwnGroup()
    {
        var sut = await CreateScannedSut(
            Scanned("reg:machine:ff", "Firefox", catalogId: "app1", availableVersion: "2.0"),
            Scanned("reg:machine:tool", "Tool"));

        var firefox = sut.Items.Single(i => i.Id == "app1");
        firefox.HasUpdate.Should().BeTrue();
        firefox.Version.Should().Be("1.0");
        firefox.AvailableVersion.Should().Be("2.0");
        sut.Items.Single(i => i.Id == "reg:machine:tool").IsOtherInstalled.Should().BeTrue();
        sut.Groups.Select(c => c.GroupName).Should().Equal("Browsers", "Compression", OtherInstalledItem.GroupName);
    }

    [Fact]
    public async Task RefreshInstalledAppsAsync_OtherInstalledAppGone_DropsIt()
    {
        var sut = await CreateScannedSut(Scanned("reg:machine:tool", "Tool"));

        GivenScan();
        await sut.RefreshInstalledAppsAsync();

        sut.Items.Select(i => i.Id).Should().BeEquivalentTo("app1", "app2");
    }

    [Fact]
    public async Task Filter_UpdatesAvailable_ListsOnlyTheAppsWithAnUpdate()
    {
        var sut = await CreateScannedSut(
            Scanned("reg:machine:ff", "Firefox", catalogId: "app1", availableVersion: "2.0"),
            Scanned("reg:machine:tool", "Tool"));

        sut.Filter = AppFilter.UpdatesAvailable;

        sut.Groups.SelectMany(c => c.Apps).Select(a => a.Id).Should().Equal("app1");
    }

    [Fact]
    public async Task SearchPackagesAsync_ResultThePcAlreadyHas_IsNotListedTwice()
    {
        var sut = await CreateScannedSut(Scanned("reg:machine:vlc", "VideoLAN.VLC"));
        GivenWinGetSearch("player", WinGetPackageItem.Create("VideoLAN.VLC", "VLC media player"), WinGetPackageItem.Create("Contoso.Player", "Contoso Player"));

        await sut.SearchPackagesAsync("player", CancellationToken.None);

        sut.Items.Should().NotContain(i => i.Id == "winget-VideoLAN.VLC").And.Contain(i => i.Id == "winget-Contoso.Player");
        sut.PackageSearchStatus.Should().Be("ExternalApps_PackageSearch_Found_One: 1");
    }

    [Fact]
    public async Task SearchPackagesAsync_KeepsEarlierTickedResultsAndCountsThemApart()
    {
        var sut = await CreateScannedSut();
        GivenWinGetSearch("player", WinGetPackageItem.Create("VideoLAN.VLC", "VLC media player"), WinGetPackageItem.Create("Contoso.Player", "Contoso Player"));
        await sut.SearchPackagesAsync("player", CancellationToken.None);
        sut.Items.Single(i => i.Id == "winget-VideoLAN.VLC").IsSelected = true;
        sut.Items.Single(i => i.Id == "winget-Contoso.Player").IsSelected = true;
        GivenWinGetSearch("aimp", WinGetPackageItem.Create("Saurik.CydiaImpactor", "Cydia Impactor"), WinGetPackageItem.Create("Contoso.Player", "Contoso Player"));

        await sut.SearchPackagesAsync("aimp", CancellationToken.None);

        sut.Items.Where(i => i.Id.StartsWith("winget-", StringComparison.Ordinal)).Select(i => i.Id)
            .Should().BeEquivalentTo("winget-VideoLAN.VLC", "winget-Contoso.Player", "winget-Saurik.CydiaImpactor");
        sut.PackageSearchStatus.Should().Be("ExternalApps_PackageSearch_FoundWithPicks_OnePick: 2, 1");
    }

    [Fact]
    public async Task SearchPackagesAsync_NoResultsButEarlierTickedOnes_SaysWhyTheyShow()
    {
        var sut = await CreateScannedSut();
        GivenWinGetSearch("player", WinGetPackageItem.Create("VideoLAN.VLC", "VLC media player"));
        await sut.SearchPackagesAsync("player", CancellationToken.None);
        sut.Items.Single(i => i.Id == "winget-VideoLAN.VLC").IsSelected = true;
        GivenWinGetSearch("zzz");

        await sut.SearchPackagesAsync("zzz", CancellationToken.None);

        sut.Items.Should().Contain(i => i.Id == "winget-VideoLAN.VLC");
        sut.PackageSearchStatus.Should().Be("ExternalApps_PackageSearch_NoneWithPicks_One: 1");
    }

    [Theory]
    [InlineData(0, 0, "ExternalApps_PackageSearch_None")]
    [InlineData(1, 0, "ExternalApps_PackageSearch_Found_One: 1")]
    [InlineData(2, 0, "ExternalApps_PackageSearch_Found: 2")]
    [InlineData(0, 1, "ExternalApps_PackageSearch_NoneWithPicks_One: 1")]
    [InlineData(0, 2, "ExternalApps_PackageSearch_NoneWithPicks: 2")]
    [InlineData(1, 1, "ExternalApps_PackageSearch_FoundWithPicks_One_OnePick: 1, 1")]
    [InlineData(1, 2, "ExternalApps_PackageSearch_FoundWithPicks_One: 1, 2")]
    [InlineData(2, 1, "ExternalApps_PackageSearch_FoundWithPicks_OnePick: 2, 1")]
    [InlineData(2, 2, "ExternalApps_PackageSearch_FoundWithPicks: 2, 2")]
    public async Task PackageSearchStatus_EveryFoundAndKeptCount_ReadsWithItsSingularOrPluralKey(int found, int kept, string expected)
    {
        var sut = await CreateScannedSut();
        GivenWinGetSearch("first", [.. Enumerable.Range(1, kept).Select(i => WinGetPackageItem.Create($"Kept.App{i}", $"Kept {i}"))]);
        await sut.SearchPackagesAsync("first", CancellationToken.None);
        foreach (var item in sut.Items.Where(i => i.Id.StartsWith("winget-Kept.", StringComparison.Ordinal)))
            item.IsSelected = true;
        GivenWinGetSearch("second", [.. Enumerable.Range(1, found).Select(i => WinGetPackageItem.Create($"New.App{i}", $"New {i}"))]);

        await sut.SearchPackagesAsync("second", CancellationToken.None);

        sut.PackageSearchStatus.Should().Be(expected);
    }

    [Fact]
    public async Task PackageSearchStatus_OnALanguageSwitch_IsReadAgainInTheNewLanguage()
    {
        var sut = await CreateScannedSut();
        GivenWinGetSearch("player", WinGetPackageItem.Create("Contoso.Player", "Contoso Player"));
        await sut.SearchPackagesAsync("player", CancellationToken.None);
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        _localizationService.Setup(l => l.GetString(It.IsAny<string>(), It.IsAny<object[]>()))
            .Returns<string, object[]>((key, args) => $"de:{key}: {string.Join(", ", args)}");

        _localizationService.Raise(l => l.LanguageChanged += null, EventArgs.Empty);

        changed.Should().Contain(nameof(sut.PackageSearchStatus));
        sut.PackageSearchStatus.Should().Be("de:ExternalApps_PackageSearch_Found_One: 1");
    }

    [Fact]
    public async Task ToggleSelectAllCommand_BuilderAppNoPackageManagerOffers_CannotBeTicked()
    {
        var sut = await CreateScannedSut(Scanned("reg:machine:tool", "Tool") with { WinGetId = null }, Scanned("reg:machine:git", "Git"));
        var tool = sut.Items.Single(i => i.Id == "reg:machine:tool");
        tool.IsSelected = true;

        sut.AuthorsIntent = true;

        tool.IsSelected.Should().BeFalse();
        tool.NoPackageTooltip.Should().NotBeNull();
        sut.ToggleSelectAllCommand.Execute(null);
        tool.IsSelected.Should().BeFalse();
        sut.Items.Single(i => i.Id == "reg:machine:git").IsSelected.Should().BeTrue();
        sut.IsAllSelected.Should().BeTrue();
    }

    [Fact]
    public async Task AuthorsIntent_NotifiesSelectabilityOnlyOnRowsThatCanLock()
    {
        var sut = await CreateScannedSut(Scanned("reg:machine:tool", "Tool") with { WinGetId = null }, Scanned("reg:machine:git", "Git"));
        var categories = sut.Groups;
        var notified = new List<string>();
        foreach (var item in sut.Items)
            item.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppItemViewModel.IsSelectable)) notified.Add(item.Id); };

        sut.AuthorsIntent = true;

        notified.Should().Equal("reg:machine:tool");
        sut.Groups.Should().BeSameAs(categories);
    }

    [Fact]
    public async Task AddSearchItems_SavedPackageIdOfAnInstalledApp_AddsNoSecondRow()
    {
        var sut = await CreateScannedSut(Scanned("reg:machine:git", "Git.Git"));

        sut.AddSearchItems(["winget-Git.Git", "winget-git.git"]);

        sut.Items.Should().NotContain(i => WinGetPackageItem.Is(i.Id));
    }

    [Fact]
    public async Task LoadAppsAndCheckInstallationStatusAsync_WhileLoading_ContentIsReadyOnlyAfterTheLoadFinishes()
    {
        bool? readyMidLoad = null;
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(new[] { CreateTestItem("app1") });
        var sut = CreateSut();
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .Callback(() => readyMidLoad = sut.IsContentReady)
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true }));

        sut.IsContentReady.Should().BeFalse();

        await sut.LoadAppsAndCheckInstallationStatusAsync();

        readyMidLoad.Should().BeFalse();
        sut.IsContentReady.Should().BeTrue();
    }

    [Fact]
    public async Task RecheckInstallationStatusAsync_WhileRefreshing_HidesTheContentUntilItFinishes()
    {
        bool? readyMidRefresh = null;
        var sut = await CreateScannedSut();
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .Callback(() => readyMidRefresh = sut.IsContentReady)
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true, ["app2"] = false }));

        await sut.RecheckInstallationStatusAsync();

        readyMidRefresh.Should().BeFalse();
        sut.IsContentReady.Should().BeTrue();
    }

    [Fact]
    public async Task LoadAppsAndCheckInstallationStatusAsync_ListenerThrowsAsTheLoadEnds_DoesNotLeaveTheContentHidden()
    {
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync(new[] { CreateTestItem("app1", "Firefox") });
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = true }));
        var sut = CreateSut();
        sut.SelectedItemsChanged += (_, _) => throw new InvalidOperationException("listener failed");

        await sut.LoadAppsAndCheckInstallationStatusAsync();

        sut.IsInitialized.Should().BeTrue();
        sut.IsContentReady.Should().BeTrue();
        sut.Groups.Should().ContainSingle();
    }

    [Fact]
    public async Task RecheckInstallationStatusAsync_UpdatesFilterOnAndAppGone_DropsTheApp()
    {
        var sut = await CreateScannedSut(Scanned("reg:machine:ff", "Firefox", catalogId: "app1", availableVersion: "2.0"));
        sut.Filter = AppFilter.UpdatesAvailable;
        sut.Groups.SelectMany(c => c.Apps).Select(a => a.Id).Should().Equal("app1");
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = false, ["app2"] = false }));

        await sut.RecheckInstallationStatusAsync();

        sut.Groups.Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshInstalledAppsAsync_Always_SaysWhetherTheScanWorked()
    {
        var sut = await CreateScannedSut(Scanned("reg:machine:tool", "Tool"));

        (await sut.RefreshInstalledAppsAsync()).Should().BeTrue();

        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("winget is broken"));

        (await sut.RefreshInstalledAppsAsync()).Should().BeFalse();
        sut.Items.Should().Contain(i => i.Id == "reg:machine:tool");
    }

    [Fact]
    public async Task RefreshInstalledAppsAsync_ScanCouldNotReadTheUpdates_ListsItsAppsAndSaysItIsIncomplete()
    {
        var sut = await CreateScannedSut();
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([Scanned("reg:machine:tool", "Tool")], false, new Dictionary<string, bool>()));

        (await sut.RefreshInstalledAppsAsync()).Should().BeFalse();

        sut.Items.Should().Contain(i => i.Id == "reg:machine:tool");
    }

    [Fact]
    public async Task RefreshInstalledAppsAsync_TickedSearchPickNowInstalled_GetsNoSecondRow()
    {
        var sut = await CreateScannedSut();
        GivenWinGetSearch("player", WinGetPackageItem.Create("VideoLAN.VLC", "VLC media player"));
        await sut.SearchPackagesAsync("player", CancellationToken.None);
        sut.Items.Single(i => i.Id == "winget-VideoLAN.VLC").IsSelected = true;

        GivenScan(Scanned("reg:machine:vlc", "VideoLAN.VLC"));
        await sut.RefreshInstalledAppsAsync();

        sut.Items.Should().NotContain(i => i.Id == "reg:machine:vlc");
        sut.Items.Single(i => i.Id == "winget-VideoLAN.VLC").Version.Should().Be("1.0");
    }

    [Fact]
    public async Task RefreshInstalledAppsAsync_InstalledCatalogAppTheScanCouldNotMap_GetsNoSecondRow()
    {
        var sut = await CreateScannedSut(Scanned("reg:machine:ff", "Firefox"), Scanned("reg:machine:7z", "7-Zip"));

        sut.Items.Should().NotContain(i => i.Id == "reg:machine:ff");
        sut.Items.Single(i => i.Id == "app1").Version.Should().Be("1.0");
        sut.Items.Should().Contain(i => i.Id == "reg:machine:7z", "the catalog's 7-Zip row is not detected as installed");
    }

    [Fact]
    public async Task InstallApps_WhenSomeAppsFail_NamesEveryFailedAppInOneWarning()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"), CreateTestItem("app2", "Chrome"), CreateTestItem("app3", "7-Zip"));
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.Is<ItemDefinition>(d => d.Id == "app1"), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.Is<ItemDefinition>(d => d.Id != "app1"), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<bool>.Failed("install failed"));
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        foreach (var item in sut.Items)
            item.IsSelected = true;

        await sut.InstallApps(skipConfirmation: true);

        _dialogService.Verify(d => d.ShowWarningAsync(
            It.Is<string>(m => m.Contains("ExternalApps_InstallFailed") && m.Contains("Chrome") && m.Contains("7-Zip") && !m.Contains("Firefox")),
            It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task InstallApps_WhenEveryAppInstalled_WarnsOfNothing()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"));
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        sut.Items[0].IsSelected = true;

        await sut.InstallApps(skipConfirmation: true);

        _dialogService.Verify(d => d.ShowWarningAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task InstallApps_TwoRowsShareAName_KeepsOnlyTheFailedRowTicked()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"), CreateTestItem("app2", "Firefox"));
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.Is<ItemDefinition>(d => d.Id == "app1"), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.Is<ItemDefinition>(d => d.Id == "app2"), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<bool>.Failed("install failed"));
        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        foreach (var item in sut.Items)
            item.IsSelected = true;

        await sut.InstallApps(skipConfirmation: true);

        sut.Items.Single(i => i.Id == "app1").IsSelected.Should().BeFalse();
        sut.Items.Single(i => i.Id == "app2").IsSelected.Should().BeTrue();
    }

    private static InstalledApp FirefoxScan(string? availableVersion = null) =>
        Scanned("reg:machine:ff", "Firefox", catalogId: "app1", availableVersion: availableVersion);

    private void GivenUpdatesRun()
    {
        _progressService.Setup(p => p.StartTask(It.IsAny<string>(), It.IsAny<bool>())).Returns(new CancellationTokenSource());
        _installedAppsService.Setup(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<bool>.Succeeded(true));
    }

    private void GivenInstall(string id, bool succeeds) =>
        _appInstallationService.Setup(s => s.InstallAppAsync(
                It.Is<ItemDefinition>(d => d.Id == id), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()))
            .ReturnsAsync(succeeds ? OperationResult<bool>.Succeeded(true) : OperationResult<bool>.Failed("install failed"));

    private void GivenInstallConfirmed() =>
        _dialogService.Setup(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()))
            .ReturnsAsync(new ConfirmationResponse { Confirmed = true });

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_MixedSelection_UpdatesTheAppsWithAnUpdateAndInstallsTheRest()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        GivenInstallConfirmed();
        GivenInstall("app2", succeeds: true);
        GivenScan(FirefoxScan());
        foreach (var item in sut.Items)
            item.IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        _installedAppsService.Verify(s => s.UpdateAsync(
            It.Is<InstalledApp>(a => a.Key == "reg:machine:ff"), It.IsAny<CancellationToken>()), Times.Once);
        _appInstallationService.Verify(s => s.InstallAppAsync(
            It.Is<ItemDefinition>(d => d.Id == "app2"), It.IsAny<IProgress<TaskProgressDetail>>(), false), Times.Once);
        _appInstallationService.Verify(s => s.InstallAppAsync(
            It.Is<ItemDefinition>(d => d.Id == "app1"), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()), Times.Never);
        _dialogService.Verify(d => d.ShowConfirmationAsync(
            It.Is<ConfirmationRequest>(r => r.Items!.Count == 1 && r.Items[0] == "7-Zip")), Times.Once);
        sut.HasSelectedItems.Should().BeFalse();
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_EveryTickedAppOnlyNeedsAnUpdate_AsksNothing()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        GivenScan(FirefoxScan());
        sut.Items.Single(i => i.Id == "app1").IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        _installedAppsService.Verify(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()), Times.Once);
        _dialogService.Verify(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()), Times.Never);
        _appInstallationService.Verify(s => s.InstallAppAsync(
            It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()), Times.Never);
        sut.HasSelectedItems.Should().BeFalse();
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_WhenTheUpdateIsCancelled_CancelsTheTaskInsteadOfFailingIt()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        _installedAppsService.Setup(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        GivenScan(FirefoxScan("2.0"));
        sut.Items.Single(i => i.Id == "app1").IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        _progressService.Verify(p => p.CancelTask(), Times.Once);
        _progressService.Verify(p => p.FailTask(), Times.Never);
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_WhenAnInstallFails_KeepsWhatFailedTicked()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        GivenInstallConfirmed();
        GivenInstall("app2", succeeds: false);
        foreach (var item in sut.Items)
            item.IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        sut.Items.Single(i => i.Id == "app1").IsSelected.Should().BeTrue("the rescan still shows its update");
        sut.Items.Single(i => i.Id == "app2").IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_InstallDeclined_DoesNothing()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        _dialogService.Setup(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()))
            .ReturnsAsync(new ConfirmationResponse { Confirmed = false });
        foreach (var item in sut.Items)
            item.IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        _installedAppsService.Verify(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()), Times.Never);
        sut.Items.Should().OnlyContain(i => i.IsSelected);
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_SameOfferAfterSuccess_WarnsAndKeepsOnlyThatAppSelected()
    {
        var webView = Scanned("reg:machine:EdgeWebView", "WebView2", availableVersion: "159.0.4402.72") with
        {
            Version = "159.0.4402.55",
            WinGetId = "Microsoft.EdgeWebView2Runtime",
        };
        var sut = await CreateScannedSut(webView, FirefoxScan("2.0"));
        GivenUpdatesRun();
        GivenScan(webView, FirefoxScan() with { Version = "2.0" });
        var rows = sut.Items.Where(i => i.HasUpdate).ToList();
        rows.Should().HaveCount(2);
        foreach (var row in rows)
            row.IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        sut.Items.Where(i => i.IsSelected).Should().ContainSingle().Which.Installed.Should().Be(webView);
        _progressService.Verify(p => p.FailTask(), Times.Once);
        _progressService.Verify(p => p.CompleteTask(), Times.Never);
        _progressService.Verify(p => p.UpdateProgress(100, "Progress_UpdatedSuccess: WebView2"), Times.Never);
        _dialogService.Verify(d => d.ShowWarningAsync(
            It.Is<string>(m => m.Contains("WebView2") && m.Contains("159.0.4402.55") && m.Contains("159.0.4402.72") && !m.Contains("Firefox")),
            "Notify_UpdatesAvailable_Title", It.IsAny<string>()), Times.Once);
    }

    [Theory]
    [InlineData("1.1", "2.0", PackageSources.WinGet, "Firefox", true)]
    [InlineData("1.0", "2.1", PackageSources.WinGet, "Firefox", true)]
    [InlineData("1.0", "2.0", PackageSources.Chocolatey, "Firefox", true)]
    [InlineData("1.0", "2.0", PackageSources.WinGet, "Other.Firefox", true)]
    [InlineData("1.0", "2.0", PackageSources.WinGet, "Firefox", false)]
    public async Task UpdateAppsAsync_ChangedOfferOrDeferredRegistration_DoesNotWarn(
        string version, string offered, PackageSources source, string id, bool verify)
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        _installedAppsService.Setup(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<bool>.Succeeded(verify));
        GivenScan(FirefoxScan(offered) with { Version = version, UpdateVia = source, WinGetId = id });

        var run = await sut.UpdateAppsAsync([sut.Items.Single(i => i.Id == "app1")], askToCloseOpenApps: true);

        run.Updated.Should().Be(0);
        _progressService.Verify(p => p.FailTask(), Times.Never);
        _dialogService.Verify(d => d.ShowWarningAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAppsAsync_Always_PassesTheTaskTokenAndLeavesTheTicksAlone()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        using var cancellation = new CancellationTokenSource();
        _progressService.Setup(p => p.StartTask(It.IsAny<string>(), It.IsAny<bool>())).Returns(cancellation);
        GivenScan(FirefoxScan());
        foreach (var item in sut.Items)
            item.IsSelected = true;

        var ran = await sut.UpdateAppsAsync([sut.Items.Single(i => i.Id == "app1")]);

        ran.Started.Should().BeTrue();
        ran.Cancelled.Should().BeFalse();
        _installedAppsService.Verify(s => s.UpdateAsync(It.IsAny<InstalledApp>(), cancellation.Token), Times.Once);
        sut.Items.Should().OnlyContain(i => i.IsSelected);
    }

    [Fact]
    public async Task UpdateAppsAsync_AnotherTaskRunning_SaysNothingRan()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        _progressService.Setup(p => p.IsTaskRunning).Returns(true);

        var ran = await sut.UpdateAppsAsync([sut.Items.Single(i => i.Id == "app1")]);

        ran.Started.Should().BeFalse();
        _installedAppsService.Verify(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RecheckInstallationStatusAsync_TickedAppLosesItsUpdate_RaisesSelectedItemsChanged()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        var firefox = sut.Items.Single(i => i.Id == "app1");
        firefox.IsSelected = true;
        var raised = 0;
        sut.SelectedItemsChanged += (_, _) => raised++;
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([], true, new Dictionary<string, bool> { ["app1"] = false, ["app2"] = false }));

        await sut.RecheckInstallationStatusAsync();

        firefox.HasUpdate.Should().BeFalse();
        raised.Should().BePositive();
    }

    [Fact]
    public void Dispose_DoesNotThrow()
    {
        var sut = CreateSut();

        var act = () => sut.Dispose();

        act.Should().NotThrow();
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_UpdatesCancelled_InstallsNothing()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        GivenInstallConfirmed();
        GivenInstall("app2", succeeds: true);
        using var cancellation = new CancellationTokenSource();
        _progressService.Setup(p => p.StartTask(It.IsAny<string>(), It.IsAny<bool>())).Returns(cancellation);
        _installedAppsService.Setup(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                cancellation.Cancel();
                return Task.FromException<OperationResult<bool>>(new OperationCanceledException());
            });
        foreach (var item in sut.Items)
            item.IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        _appInstallationService.Verify(s => s.InstallAppAsync(
            It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()), Times.Never);
        sut.Items.Should().OnlyContain(i => i.IsSelected);
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_AnotherTaskRunning_SaysSoInsteadOfSkippingTheUpdates()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        GivenInstallConfirmed();
        GivenInstall("app2", succeeds: true);
        _progressService.Setup(p => p.IsTaskRunning).Returns(true);
        foreach (var item in sut.Items)
            item.IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        _dialogService.Verify(d => d.ShowWarningAsync("ExternalApps_UpdateBusy_Message", It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        _installedAppsService.Verify(s => s.UpdateAsync(It.IsAny<InstalledApp>(), It.IsAny<CancellationToken>()), Times.Never);
        _appInstallationService.Verify(s => s.InstallAppAsync(
            It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>>(), It.IsAny<bool>()), Times.Never);
        sut.Items.Should().OnlyContain(i => i.IsSelected);
    }

    [Fact]
    public async Task RefreshInstalledAppsAsync_ScanCouldNotReadTheUpdates_KeepsTheUpdatesTheRowsShowed()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"), Scanned("reg:machine:tool", "Tool", availableVersion: "3.0"));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([FirefoxScan(), Scanned("reg:machine:tool", "Tool")], false, new Dictionary<string, bool>()));

        await sut.RefreshInstalledAppsAsync();

        sut.Items.Single(i => i.Id == "app1").HasUpdate.Should().BeTrue();
        sut.Items.Single(i => i.Id == "app1").AvailableVersion.Should().Be("2.0");
        sut.Items.Single(i => i.Id == "reg:machine:tool").AvailableVersion.Should().Be("3.0");
    }

    [Fact]
    public async Task RefreshInstalledAppsAsync_ScanCouldNotReadTheUpdatesAndVersionChanged_DropsTheAppsUpdate()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([FirefoxScan() with { Version = "2.0" }], false, new Dictionary<string, bool>()));

        await sut.RefreshInstalledAppsAsync();

        sut.Items.Single(i => i.Id == "app1").HasUpdate.Should().BeFalse();
        sut.Items.Single(i => i.Id == "app1").Version.Should().Be("2.0");
    }

    [Fact]
    public async Task InstallOrUpdateSelectedAsync_ScanAfterItCouldNotReadTheUpdates_KeepsTheTicks()
    {
        var sut = await CreateScannedSut(FirefoxScan("2.0"));
        GivenUpdatesRun();
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan([FirefoxScan()], false, new Dictionary<string, bool>()));
        var firefox = sut.Items.Single(i => i.Id == "app1");
        firefox.IsSelected = true;

        await sut.InstallOrUpdateSelectedAsync();

        firefox.IsSelected.Should().BeTrue();
        _progressService.Verify(p => p.UpdateProgress(100, It.IsAny<string>()), Times.Never);
        _dialogService.Verify(d => d.ShowWarningAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    private static readonly InstallOptions MachineX86 = new() { Scope = InstallScope.Machine, Architecture = InstallArchitecture.X86 };

    private AppItemViewModel InstallOptionsApp(string id = "winget-Mozilla.Firefox") =>
        new(CreateTestItem(id, "Firefox"), _localizationService.Object, _dispatcherService.Object, _themeService.Object);

    private void GivenDialogReturns(InstallOptionsChoice? choice) =>
        _dialogService.Setup(d => d.ShowInstallOptionsDialogAsync(It.IsAny<string?>(), It.IsAny<InstallOptionsChoice>()))
            .ReturnsAsync(choice);

    [Fact]
    public async Task EditDefaultInstallOptionsAsync_Always_OpensWithTheCurrentDefaultsAndSavesTheChoice()
    {
        _installOptions.Setup(o => o.Defaults).Returns(InstallOptions.Default);
        GivenDialogReturns(new InstallOptionsChoice(false, MachineX86));

        await CreateSut().EditDefaultInstallOptionsAsync();

        _dialogService.Verify(d => d.ShowInstallOptionsDialogAsync(null, new InstallOptionsChoice(false, InstallOptions.Default)));
        _installOptions.Verify(o => o.SetDefaultsAsync(MachineX86));
    }

    [Fact]
    public async Task EditDefaultInstallOptionsAsync_WhenCancelled_WritesNothing()
    {
        _installOptions.Setup(o => o.Defaults).Returns(InstallOptions.Default);
        GivenDialogReturns(null);

        await CreateSut().EditDefaultInstallOptionsAsync();

        _installOptions.Verify(o => o.SetDefaultsAsync(It.IsAny<InstallOptions>()), Times.Never);
    }

    [Fact]
    public async Task EditInstallOptionsAsync_AppWithoutItsOwnOptions_OpensFollowingTheDefaults()
    {
        _installOptions.Setup(o => o.Defaults).Returns(MachineX86);
        _installOptions.Setup(o => o.ForApp("winget-Mozilla.Firefox")).Returns((InstallOptions?)null);
        GivenDialogReturns(null);

        await CreateSut().EditInstallOptionsAsync(InstallOptionsApp());

        _dialogService.Verify(d => d.ShowInstallOptionsDialogAsync("Firefox", new InstallOptionsChoice(true, MachineX86)));
    }

    [Fact]
    public async Task EditInstallOptionsAsync_AppWithItsOwnOptions_OpensShowingThem()
    {
        var own = new InstallOptions { Interactive = true };
        _installOptions.Setup(o => o.Defaults).Returns(MachineX86);
        _installOptions.Setup(o => o.ForApp("winget-Mozilla.Firefox")).Returns(own);
        GivenDialogReturns(null);

        await CreateSut().EditInstallOptionsAsync(InstallOptionsApp());

        _dialogService.Verify(d => d.ShowInstallOptionsDialogAsync("Firefox", new InstallOptionsChoice(false, own)));
    }

    [Fact]
    public async Task EditInstallOptionsAsync_ChoosingToFollowTheDefaults_ClearsTheAppsOwnOptions()
    {
        _installOptions.Setup(o => o.ForApp(It.IsAny<string>())).Returns(MachineX86);
        GivenDialogReturns(new InstallOptionsChoice(true, InstallOptions.Default));

        await CreateSut().EditInstallOptionsAsync(InstallOptionsApp());

        _installOptions.Verify(o => o.SetForAppAsync("winget-Mozilla.Firefox", null));
    }

    [Fact]
    public async Task EditInstallOptionsAsync_ChoosingOwnOptions_SavesThemForThatApp()
    {
        _installOptions.Setup(o => o.Defaults).Returns(InstallOptions.Default);
        GivenDialogReturns(new InstallOptionsChoice(false, MachineX86));

        await CreateSut().EditInstallOptionsAsync(InstallOptionsApp());

        _installOptions.Verify(o => o.SetForAppAsync("winget-Mozilla.Firefox", MachineX86));
    }

    [Fact]
    public async Task EditInstallOptionsAsync_WhenCancelled_WritesNothing()
    {
        _installOptions.Setup(o => o.Defaults).Returns(InstallOptions.Default);
        GivenDialogReturns(null);

        await CreateSut().EditInstallOptionsAsync(InstallOptionsApp());

        _installOptions.Verify(o => o.SetForAppAsync(It.IsAny<string>(), It.IsAny<InstallOptions?>()), Times.Never);
    }

    [Fact]
    public void CanEditInstallOptions_OnlyAppsWinGetOrChocolateyInstall_ReturnTrue()
    {
        var storeOnly = new AppItemViewModel(new ItemDefinition { Id = "msstore-9NBLGGH4NNS1", Name = "Store app", Description = string.Empty, MsStoreId = "9NBLGGH4NNS1" },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object);
        var choco = new AppItemViewModel(new ItemDefinition { Id = "choco-7zip", Name = "7-Zip", Description = string.Empty, ChocoPackageId = "7zip" },
            _localizationService.Object, _dispatcherService.Object, _themeService.Object);

        ExternalAppsViewModel.CanEditInstallOptions(InstallOptionsApp()).Should().BeTrue();
        ExternalAppsViewModel.CanEditInstallOptions(choco).Should().BeTrue();
        ExternalAppsViewModel.CanEditInstallOptions(storeOnly).Should().BeFalse();
        ExternalAppsViewModel.CanEditInstallOptions(null).Should().BeFalse();
    }

    [Fact]
    public async Task InstallOnNewPcAsync_WinhanceSelfIdPresent_SkipsSelfAndInstallsRemainingApps()
    {
        GivenCatalogForInstall(CreateTestItem("app1", "Firefox"));
        GivenNewPcInstall("app1", succeeds: true);
        var sut = CreateSut();

        await sut.InstallOnNewPcAsync(["winget-memstechtips.Winhance", "app1"], null);

        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.Is<ItemDefinition>(d => d.Id == "app1"), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Once);
        _appInstallationService.Verify(s => s.InstallOnNewPcAsync(
            It.Is<ItemDefinition>(d => d.Id == "winget-memstechtips.Winhance"), It.IsAny<IProgress<TaskProgressDetail>>()), Times.Never);
        _dialogService.Verify(d => d.ShowInformationAsync(
            "ExternalApps_NewPc_Done", "ExternalApps_NewPc_Title", It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task ToggleIgnoreUpdatesAsync_PreferenceChanged_SyncsWithService()
    {
        var item = new ItemDefinition { Id = "Python", Name = "Python", Description = "Python", IsInstalled = true };
        _externalAppsService.Setup(s => s.GetAppsAsync()).ReturnsAsync([item]);
        _installedAppsService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), StatusRules.External, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstalledAppsScan(
                [new InstalledApp("winget:Python.Python.3.12", "Python", InstalledAppKind.Program) { CatalogId = "Python", Version = "3.12.0", AvailableVersion = "3.12.1", UpdateVia = PackageSources.WinGet }],
                true,
                new Dictionary<string, bool> { ["Python"] = true }));

        var isIgnored = false;
        _ignoredAppUpdates.Setup(i => i.IsIgnored(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>())).Returns(() => isIgnored);
        _ignoredAppUpdates.Setup(i => i.IgnoreAsync("winget:Python.Python.3.12", "Python"))
            .Callback(() =>
            {
                isIgnored = true;
                _ignoredAppUpdates.Raise(i => i.Changed += null, EventArgs.Empty);
            })
            .ReturnsAsync(OperationResult.Succeeded());
        _ignoredAppUpdates.Setup(i => i.AllowAsync("winget:Python.Python.3.12", "Python", "winget:Python.Python.3.12"))
            .Callback(() =>
            {
                isIgnored = false;
                _ignoredAppUpdates.Raise(i => i.Changed += null, EventArgs.Empty);
            })
            .ReturnsAsync(OperationResult.Succeeded());

        var sut = CreateSut();
        await sut.LoadAppsAndCheckInstallationStatusAsync();
        var vm = sut.Items.Single();
        vm.HasUpdate.Should().BeTrue();

        await sut.ToggleIgnoreUpdatesAsync(vm);

        vm.IsUpdateIgnored.Should().BeTrue();
        vm.HasUpdate.Should().BeFalse();
        sut.UpdatesCount.Should().Be(0);

        await sut.ToggleIgnoreUpdatesAsync(vm);

        vm.IsUpdateIgnored.Should().BeFalse();
        vm.HasUpdate.Should().BeTrue();
        sut.UpdatesCount.Should().Be(1);
    }

    [Theory]
    [InlineData("app1", "Firefox")]
    [InlineData(null, "Tool")]
    public async Task ToggleIgnoreUpdatesAsync_UninstallKeyChanges_IgnoresOnlyTheSameInstallationScope(string? catalogId, string name)
    {
        string? saved = null;
        _ignoredAppUpdates.Setup(i => i.IgnoreAsync(It.IsAny<string>(), name))
            .Callback<string, string>((key, _) => saved = key)
            .ReturnsAsync(OperationResult.Succeeded());
        _ignoredAppUpdates.Setup(i => i.IsIgnored(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .Returns<string?, string?, string?>((key, fallback, legacy) =>
                saved is not null && (key == saved || fallback == saved || legacy == saved));
        var original = Scanned($"reg:user:{name} 1", name, catalogId, "2");
        var sut = await CreateScannedSut(original);

        await sut.ToggleIgnoreUpdatesAsync(sut.Items.Single(i => i.Name == name));
        var updated = original with { Key = $"reg:user:{name} 2", Version = "2", AvailableVersion = "3" };
        GivenScan(updated);
        await sut.RefreshInstalledAppsAsync();

        sut.Items.Single(i => i.Name == name).IsUpdateIgnored.Should().BeTrue();
        GivenScan(updated with { Key = $"reg:machine:{name} 2" });
        await sut.RefreshInstalledAppsAsync();

        sut.Items.Single(i => i.Name == name).HasUpdate.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleIgnoreUpdatesAsync_LegacyUninstallKey_RecognizesAndRemovesTheSavedChoice()
    {
        const string key = "reg:user:Firefox 1";
        _ignoredAppUpdates.Setup(i => i.IsIgnored(It.IsAny<string?>(), "app1", key)).Returns(true);
        _ignoredAppUpdates.Setup(i => i.AllowAsync(It.IsAny<string>(), "app1", key)).ReturnsAsync(OperationResult.Succeeded());
        var sut = await CreateScannedSut(Scanned(key, "Firefox", "app1", "2"));
        var firefox = sut.Items.Single(i => i.Id == "app1");

        firefox.IsUpdateIgnored.Should().BeTrue();
        await sut.ToggleIgnoreUpdatesAsync(firefox);

        _ignoredAppUpdates.Verify(i => i.AllowAsync(It.IsAny<string>(), "app1", key), Times.Once);
    }

    [Fact]
    public async Task ToggleIgnoreUpdatesAsync_SaveFails_ShowsErrorAndKeepsTheUpdateAvailable()
    {
        _ignoredAppUpdates.Setup(i => i.IgnoreAsync(It.IsAny<string>(), "Firefox")).ReturnsAsync(OperationResult.Failed("disk full"));
        var sut = await CreateScannedSut(Scanned("reg:user:Firefox 1", "Firefox", "app1", "2"));
        var firefox = sut.Items.Single(i => i.Id == "app1");

        await sut.ToggleIgnoreUpdatesAsync(firefox);

        firefox.HasUpdate.Should().BeTrue();
        firefox.CanToggleIgnoreUpdates.Should().BeTrue();
        _dialogService.Verify(d => d.ShowErrorAsync("Common_ActionFailed: disk full", "Settings_IgnoredAppUpdates_Title", It.IsAny<string>()), Times.Once);
    }
}
