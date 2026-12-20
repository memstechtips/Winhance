using FluentAssertions;
using Microsoft.UI.Xaml;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Services;
using Winhance.UI.Features.SoftwareApps.ViewModels;
using System.Collections.ObjectModel;
using Xunit;

namespace Winhance.UI.Tests.Services;

public class ConfigAppSelectionServiceTests
{
    private static readonly string[] TestAppPackage = ["Microsoft.TestApp"];
    private static readonly string[] Package1Only = ["Package1"];
    private static readonly string[] AppNameWinGetId = ["Publisher.AppName"];

    private readonly Mock<ILogService> _mockLogService = new();
    private readonly Mock<IWindowsAppsItemsProvider> _mockWindowsAppsVM = new();
    private readonly Mock<IExternalAppsItemsProvider> _mockExternalAppsVM = new();
    private readonly Mock<ILocalizationService> _mockLocalizationService = new();
    private readonly Mock<IDispatcherService> _mockDispatcher = new();
    private readonly Mock<IThemeService> _mockThemeService = new();

    public ConfigAppSelectionServiceTests()
    {
        _mockDispatcher
            .Setup(d => d.RunOnUIThread(It.IsAny<Action>()))
            .Callback<Action>(action => action());

        _mockLocalizationService
            .Setup(l => l.GetString(It.IsAny<string>()))
            .Returns((string key) => key);

        _mockThemeService
            .Setup(t => t.GetEffectiveTheme())
            .Returns(ElementTheme.Dark);

        _mockWindowsAppsVM.Setup(v => v.ChangeSelection(It.IsAny<Action>())).Callback<Action>(change => change());
        _mockExternalAppsVM.Setup(v => v.ChangeSelection(It.IsAny<Action>())).Callback<Action>(change => change());
    }

    private ConfigAppSelectionService CreateService()
    {
        return new ConfigAppSelectionService(
            _mockLogService.Object,
            _mockWindowsAppsVM.Object,
            _mockExternalAppsVM.Object);
    }

    private AppItemViewModel CreateAppItemViewModel(
        string id, string name,
        string[]? appxPackageName = null,
        string? capabilityName = null,
        string? optionalFeatureName = null,
        string[]? winGetPackageId = null)
    {
        var definition = new ItemDefinition
        {
            Id = id,
            Name = name,
            Description = "Test",
            AppxPackageName = appxPackageName,
            CapabilityName = capabilityName,
            OptionalFeatureName = optionalFeatureName,
            WinGetPackageId = winGetPackageId
        };

        return new AppItemViewModel(
            definition,
            _mockLocalizationService.Object,
            _mockDispatcher.Object,
            _mockThemeService.Object);
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_LoadsItemsIfNotInitialized()
    {
        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(false);
        _mockWindowsAppsVM.Setup(v => v.Items).Returns(new ObservableCollection<AppItemViewModel>());

        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(new ConfigSection());

        _mockWindowsAppsVM.Verify(v => v.LoadItemsAsync(), Times.Once);
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_SkipsLoadIfAlreadyInitialized()
    {
        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items).Returns(new ObservableCollection<AppItemViewModel>());

        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(new ConfigSection());

        _mockWindowsAppsVM.Verify(v => v.LoadItemsAsync(), Times.Never);
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_ClearsAllSelectionsFirst()
    {
        var app1 = CreateAppItemViewModel("app1", "App 1", appxPackageName: ["Package1"]);
        app1.IsSelected = true;
        var app2 = CreateAppItemViewModel("app2", "App 2", appxPackageName: ["Package2"]);
        app2.IsSelected = true;

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app1, app2 });

        var emptyConfig = new ConfigSection();
        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(emptyConfig);

        app1.IsSelected.Should().BeFalse();
        app2.IsSelected.Should().BeFalse();
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_MatchesByAppxPackageName()
    {
        var app = CreateAppItemViewModel("app1", "App 1", appxPackageName: ["Microsoft.TestApp"]);

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem
                {
                    Id = "different-id",
                    Name = "Different Name",
                    AppxPackageName = TestAppPackage,
                    IsSelected = true
                }
            }
        };

        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(configSection);

        app.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_MatchesByCapabilityName()
    {
        var app = CreateAppItemViewModel("app1", "App 1", capabilityName: "TestCapability");

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem
                {
                    Id = "other-id",
                    Name = "Other Name",
                    CapabilityName = "TestCapability",
                    IsSelected = true
                }
            }
        };

        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(configSection);

        app.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_MatchesByOptionalFeatureName()
    {
        var app = CreateAppItemViewModel("app1", "App 1", optionalFeatureName: "TestFeature");

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem
                {
                    Id = "other-id",
                    Name = "Other Name",
                    OptionalFeatureName = "TestFeature",
                    IsSelected = true
                }
            }
        };

        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(configSection);

        app.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_MatchesById()
    {
        var app = CreateAppItemViewModel("matching-id", "App 1");

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem { Id = "matching-id", Name = "Config App", IsSelected = true }
            }
        };

        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(configSection);

        app.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_RespectsIsSelectedFalse()
    {
        var app = CreateAppItemViewModel("app1", "App 1", appxPackageName: ["Package1"]);
        app.IsSelected = true;

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem
                {
                    Id = "app1",
                    Name = "App 1",
                    AppxPackageName = Package1Only,
                    IsSelected = false
                }
            }
        };

        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(configSection);

        app.IsSelected.Should().BeFalse();
    }

    [Fact]
    public async Task SelectWindowsAppsFromConfigAsync_WithNullSection_ClearsSelections()
    {
        var app = CreateAppItemViewModel("app1", "App 1");
        app.IsSelected = true;

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var emptySection = new ConfigSection(); // null Items

        var service = CreateService();
        await service.SelectWindowsAppsFromConfigAsync(emptySection);

        app.IsSelected.Should().BeFalse();
    }

    [Fact]
    public async Task ConfirmWindowsAppsRemovalAsync_WhenNoAppsSelected_ReturnsTrueWithSaveScripts()
    {
        _mockWindowsAppsVM.Setup(v => v.Items).Returns(new ObservableCollection<AppItemViewModel>());

        var service = CreateService();
        var (shouldContinue, saveScripts) = await service.ConfirmWindowsAppsRemovalAsync();

        shouldContinue.Should().BeTrue();
        saveScripts.Should().BeTrue();
    }

    [Fact]
    public async Task ConfirmWindowsAppsRemovalAsync_WhenAppsSelected_DelegatesToProvider()
    {
        var app = CreateAppItemViewModel("app1", "App 1");
        app.IsSelected = true;

        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });
        _mockWindowsAppsVM
            .Setup(v => v.ShowRemovalSummaryAndConfirm())
            .ReturnsAsync((true, false));

        var service = CreateService();
        var (shouldContinue, saveScripts) = await service.ConfirmWindowsAppsRemovalAsync();

        shouldContinue.Should().BeTrue();
        saveScripts.Should().BeFalse();
        _mockWindowsAppsVM.Verify(v => v.ShowRemovalSummaryAndConfirm(), Times.Once);
    }

    [Fact]
    public async Task ClearWindowsAppsSelectionAsync_UnselectsAllApps()
    {
        var app1 = CreateAppItemViewModel("app1", "App 1");
        app1.IsSelected = true;
        var app2 = CreateAppItemViewModel("app2", "App 2");
        app2.IsSelected = true;

        _mockWindowsAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app1, app2 });

        var service = CreateService();
        await service.ClearWindowsAppsSelectionAsync();

        app1.IsSelected.Should().BeFalse();
        app2.IsSelected.Should().BeFalse();
    }

    [Fact]
    public async Task SelectInstalledStateAsync_TicksMissingWindowsApps_AndInstalledExternalApps()
    {
        var present = CreateAppItemViewModel("present", "Present");
        present.IsInstalled = true;
        present.IsSelected = true;
        var missing = CreateAppItemViewModel("missing", "Missing");

        var installed = CreateAppItemViewModel("installed", "Installed");
        installed.IsInstalled = true;
        var notInstalled = CreateAppItemViewModel("not-installed", "Not installed");
        notInstalled.IsSelected = true;
        var withPackage = OtherInstalledApp(new InstalledApp("reg:machine:A", "A", InstalledAppKind.Program) { WinGetId = "Pub.A" });
        var withoutPackage = OtherInstalledApp(new InstalledApp("reg:machine:B", "B", InstalledAppKind.Program));

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items).Returns(new ObservableCollection<AppItemViewModel> { present, missing });
        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items).Returns(
            new ObservableCollection<AppItemViewModel> { installed, notInstalled, withPackage, withoutPackage });

        await CreateService().SelectInstalledStateAsync();

        present.IsSelected.Should().BeFalse();
        missing.IsSelected.Should().BeTrue();
        installed.IsSelected.Should().BeTrue();
        notInstalled.IsSelected.Should().BeFalse();
        withPackage.IsSelected.Should().BeTrue();
        withoutPackage.IsSelected.Should().BeFalse();
    }

    [Fact]
    public async Task SelectInstalledStateAsync_WinhanceInstalled_NeverSelectsWinhance()
    {
        var winhanceByDefinition = CreateAppItemViewModel(
            "winhance", "Winhance", winGetPackageId: [WinhancePackageIdentity.WinGetPackageId]);
        winhanceByDefinition.IsInstalled = true;
        winhanceByDefinition.IsSelected = true;

        var winhanceOther = OtherInstalledApp(
            new InstalledApp("reg:machine:Winhance", "Winhance", InstalledAppKind.Program)
            {
                WinGetId = WinhancePackageIdentity.WinGetPackageId,
            });

        var otherApp = CreateAppItemViewModel("other", "Other App");
        otherApp.IsInstalled = true;

        _mockWindowsAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockWindowsAppsVM.Setup(v => v.Items).Returns(new ObservableCollection<AppItemViewModel>());
        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items).Returns(
            new ObservableCollection<AppItemViewModel> { winhanceByDefinition, winhanceOther, otherApp });

        await CreateService().SelectInstalledStateAsync();

        winhanceByDefinition.IsSelected.Should().BeFalse();
        winhanceOther.IsSelected.Should().BeFalse();
        otherApp.IsSelected.Should().BeTrue();
    }

    private AppItemViewModel OtherInstalledApp(InstalledApp app) =>
        new(OtherInstalledItem.Create(app), _mockLocalizationService.Object, _mockDispatcher.Object, _mockThemeService.Object)
        {
            Installed = app,
            IsSelected = true,
        };

    [Fact]
    public async Task ClearExternalAppsSelectionAsync_UnselectsAllApps()
    {
        var app1 = CreateAppItemViewModel("ext1", "External App 1");
        app1.IsSelected = true;
        var app2 = CreateAppItemViewModel("ext2", "External App 2");
        app2.IsSelected = true;

        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app1, app2 });

        var service = CreateService();
        await service.ClearExternalAppsSelectionAsync();

        app1.IsSelected.Should().BeFalse();
        app2.IsSelected.Should().BeFalse();
    }

    [Fact]
    public async Task SelectExternalAppsFromConfigAsync_LoadsItemsIfNotInitialized()
    {
        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(false);
        _mockExternalAppsVM.Setup(v => v.Items).Returns(new ObservableCollection<AppItemViewModel>());

        var service = CreateService();
        await service.SelectExternalAppsFromConfigAsync(new ConfigSection());

        _mockExternalAppsVM.Verify(v => v.LoadItemsAsync(), Times.Once);
    }

    [Fact]
    public async Task SelectExternalAppsFromConfigAsync_RepeatedPackage_PicksOneRegistration()
    {
        var machine = new InstalledApp("reg:machine:ff", "FFmpeg", InstalledAppKind.Program) { WinGetId = "gyan.ffmpeg" };
        var rows = new ObservableCollection<AppItemViewModel>
        {
            OtherInstalledApp(machine), OtherInstalledApp(machine with { Key = "reg:user:ff" }),
        };
        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items).Returns(rows);

        await CreateService().SelectExternalAppsFromConfigAsync(new ConfigSection
        {
            Items =
            [
                new ConfigurationItem { Id = "winget-Gyan.FFmpeg", Name = "FFmpeg", WinGetPackageId = "Gyan.FFmpeg" },
                new ConfigurationItem { Id = "winget-Gyan.FFmpeg", Name = "FFmpeg", WinGetPackageId = "Gyan.FFmpeg" },
            ],
        });

        rows.Single(i => i.IsSelected).Id.Should().Be(machine.Key);
    }

    [Fact]
    public async Task SelectExternalAppsFromConfigAsync_MatchesByWinGetPackageId()
    {
        var app = CreateAppItemViewModel("ext1", "External App 1",
            winGetPackageId: AppNameWinGetId);

        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem
                {
                    Id = "different-id",
                    Name = "Different Name",
                    WinGetPackageId = "Publisher.AppName",
                    IsSelected = true
                }
            }
        };

        var service = CreateService();
        await service.SelectExternalAppsFromConfigAsync(configSection);

        app.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task SelectExternalAppsFromConfigAsync_RebuildsWinGetPicksBeforeMatching()
    {
        var items = new ObservableCollection<AppItemViewModel>();
        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items).Returns(items);
        _mockExternalAppsVM
            .Setup(v => v.AddSearchItems(It.IsAny<IEnumerable<string>>()))
            .Callback<IEnumerable<string>>(ids =>
            {
                foreach (var id in ids)
                    items.Add(CreateAppItemViewModel(id, id));
            });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem { Id = "winget-VideoLAN.VLC", Name = "VLC media player", WinGetPackageId = "VideoLAN.VLC" }
            }
        };

        var service = CreateService();
        await service.SelectExternalAppsFromConfigAsync(configSection);

        items.Should().ContainSingle().Which.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task SelectExternalAppsFromConfigAsync_MatchesById()
    {
        var app = CreateAppItemViewModel("ext1", "External App 1");

        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem { Id = "ext1", Name = "External App", IsSelected = true }
            }
        };

        var service = CreateService();
        await service.SelectExternalAppsFromConfigAsync(configSection);

        app.IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task ProcessExternalAppsInstallationAsync_WhenSelectedApps_CallsInstallApps()
    {
        var app = CreateAppItemViewModel("ext1", "External App 1");

        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem { Id = "ext1", Name = "External App", IsSelected = true }
            }
        };

        var service = CreateService();
        await service.ProcessExternalAppsInstallationAsync(configSection);

        _mockExternalAppsVM.Verify(v => v.InstallApps(true), Times.Once);
    }

    [Fact]
    public async Task ProcessExternalAppsInstallationAsync_WhenNoMatch_DoesNotInstall()
    {
        var app = CreateAppItemViewModel("ext1", "External App 1");

        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem { Id = "no-match", Name = "No Match" }
            }
        };

        var service = CreateService();
        await service.ProcessExternalAppsInstallationAsync(configSection);

        _mockExternalAppsVM.Verify(v => v.InstallApps(It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task ProcessExternalAppsRemovalAsync_WhenSelectedApps_CallsUninstall()
    {
        var app = CreateAppItemViewModel("ext1", "External App 1");

        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app });

        var configSection = new ConfigSection
        {
            Items = new List<ConfigurationItem>
            {
                new ConfigurationItem { Id = "ext1", Name = "External App" }
            }
        };

        var service = CreateService();
        await service.ProcessExternalAppsRemovalAsync(configSection);

        _mockExternalAppsVM.Verify(v => v.UninstallAppsAsync(), Times.Once);
    }

    [Fact]
    public async Task ProcessExternalAppsFromUserSelectionAsync_SinglePackage_DoesNotSelectTwoUninstallTargets()
    {
        var machine = new InstalledApp("reg:machine:ff", "FFmpeg", InstalledAppKind.Program) { WinGetId = "Gyan.FFmpeg" };
        var rows = new ObservableCollection<AppItemViewModel>
        {
            OtherInstalledApp(machine), OtherInstalledApp(machine with { Key = "reg:user:ff" }),
        };
        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items).Returns(rows);

        await CreateService().ProcessExternalAppsFromUserSelectionAsync(["winget-Gyan.FFmpeg"], remove: true);

        rows.Single(i => i.IsSelected).Id.Should().Be(machine.Key);
    }

    [Fact]
    public async Task ProcessExternalAppsFromUserSelectionAsync_SelectsByIdList()
    {
        var app1 = CreateAppItemViewModel("ext1", "App 1");
        var app2 = CreateAppItemViewModel("ext2", "App 2");

        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app1, app2 });

        var service = CreateService();
        await service.ProcessExternalAppsFromUserSelectionAsync(new List<string> { "ext1" }, remove: false);

        app1.IsSelected.Should().BeTrue();
        app2.IsSelected.Should().BeFalse();
        _mockExternalAppsVM.Verify(v => v.InstallApps(true), Times.Once);
        _mockExternalAppsVM.Verify(v => v.UninstallAppsAsync(), Times.Never);
    }

    [Fact]
    public async Task ProcessExternalAppsFromUserSelectionAsync_WhenRemoving_UninstallsInsteadOfInstalling()
    {
        var app1 = CreateAppItemViewModel("ext1", "App 1");
        var app2 = CreateAppItemViewModel("ext2", "App 2");

        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app1, app2 });

        var service = CreateService();
        await service.ProcessExternalAppsFromUserSelectionAsync(new List<string> { "ext2" }, remove: true);

        app1.IsSelected.Should().BeFalse();
        app2.IsSelected.Should().BeTrue();
        _mockExternalAppsVM.Verify(v => v.UninstallAppsAsync(), Times.Once);
        _mockExternalAppsVM.Verify(v => v.InstallApps(It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task ProcessExternalAppsFromUserSelectionAsync_WhenNoMatch_DoesNotInstall()
    {
        var app1 = CreateAppItemViewModel("ext1", "App 1");

        _mockExternalAppsVM.Setup(v => v.IsInitialized).Returns(true);
        _mockExternalAppsVM.Setup(v => v.Items)
            .Returns(new ObservableCollection<AppItemViewModel> { app1 });

        var service = CreateService();
        await service.ProcessExternalAppsFromUserSelectionAsync(new List<string> { "nonexistent" }, remove: false);

        app1.IsSelected.Should().BeFalse();
        _mockExternalAppsVM.Verify(v => v.InstallApps(It.IsAny<bool>()), Times.Never);
    }
}
