using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Services;
using Xunit;

namespace Winhance.UI.Tests.Services;

public class ConfigApplicationExecutionServiceTests
{
    private readonly Mock<ILogService> _mockLogService = new();
    private readonly Mock<IDialogService> _mockDialogService = new();
    private readonly Mock<ILocalizationService> _mockLocalizationService = new();
    private readonly Mock<IWindowsVersionService> _mockWindowsVersionService = new();
    private readonly Mock<IConfigurationApplicationBridgeService> _mockBridgeService = new();
    private readonly Mock<IWindowsUIManagementService> _mockWindowsUIManagementService = new();
    private readonly Mock<IExplorerRestartService> _mockExplorerRestartService = new();
    private readonly Mock<IConfigImportOverlayService> _mockOverlayService = new();
    private readonly Mock<IConfigImportState> _mockConfigImportState = new();
    private readonly Mock<IConfigAppSelectionService> _mockConfigAppSelectionService = new();
    private readonly Mock<IConfigLoadService> _mockConfigLoadService = new();
    private readonly Mock<IReviewModeViewModelCoordinator> _mockVmCoordinator = new();
    private readonly Mock<IPolicyCleanupService> _mockPolicyCleanupService = new();
    private readonly Mock<IChangeHistoryService> _mockChangeHistoryService = new();
    private readonly Mock<IInstallOptionsService> _mockInstallOptions = new();
    private readonly Mock<ICoverageSummaryService> _mockCoverageSummary = new();
    private readonly Mock<IDisposable> _importScope = new();

    public ConfigApplicationExecutionServiceTests()
    {
        _mockConfigImportState.Setup(s => s.Begin()).Returns(_importScope.Object);

        _mockLocalizationService
            .Setup(l => l.GetString(It.IsAny<string>()))
            .Returns((string key) => key);

        _mockLocalizationService
            .Setup(l => l.GetString(It.IsAny<string>(), It.IsAny<object[]>()))
            .Returns((string key, object[] args) => string.Format(key, args));

        _mockChangeHistoryService
            .Setup(h => h.BeginBatch(It.IsAny<string>()))
            .Returns(Mock.Of<IDisposable>());

        _mockExplorerRestartService
            .Setup(e => e.RestartAsync())
            .ReturnsAsync(OperationResult.Succeeded());
    }

    private ConfigApplicationExecutionService CreateService()
    {
        return new ConfigApplicationExecutionService(
            _mockLogService.Object,
            _mockDialogService.Object,
            _mockLocalizationService.Object,
            _mockWindowsVersionService.Object,
            _mockBridgeService.Object,
            _mockWindowsUIManagementService.Object,
            _mockExplorerRestartService.Object,
            _mockOverlayService.Object,
            _mockConfigImportState.Object,
            _mockConfigAppSelectionService.Object,
            _mockConfigLoadService.Object,
            _mockVmCoordinator.Object,
            _mockPolicyCleanupService.Object,
            _mockChangeHistoryService.Object,
            _mockInstallOptions.Object,
            _mockCoverageSummary.Object);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_ConfigCarriesInstallOptions_AppsInstallWithThem()
    {
        var carried = new InstallOptionsStore { Defaults = InstallOptions.Default with { Scope = InstallScope.Machine } };
        var config = new WinhanceConfigFile
        {
            ExternalApps = new ConfigSection { Items = [new ConfigurationItem { Id = "app1", Name = "App 1" }] },
            AppInstallOptions = carried,
        };
        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());
        var calls = new List<string>();
        _mockInstallOptions.Setup(o => o.BeginSession(carried)).Callback(() => calls.Add("begin"));
        _mockInstallOptions.Setup(o => o.EndSession()).Callback(() => calls.Add("end"));
        _mockConfigAppSelectionService
            .Setup(s => s.ProcessExternalAppsInstallationAsync(It.IsAny<ConfigSection>()))
            .Callback(() => calls.Add("install"))
            .Returns(Task.CompletedTask);

        await CreateService().ExecuteConfigImportAsync(config, new ImportOptions { ProcessExternalAppsInstallation = true }, null);

        calls.Should().Equal("begin", "install", "end");
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_OlderConfigWithoutInstallOptions_KeepsThisPcsOwn()
    {
        var config = new WinhanceConfigFile
        {
            ExternalApps = new ConfigSection { Items = [new ConfigurationItem { Id = "app1", Name = "App 1" }] },
        };
        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        await CreateService().ExecuteConfigImportAsync(config, new ImportOptions { ProcessExternalAppsInstallation = true }, null);

        _mockConfigAppSelectionService.Verify(s => s.ProcessExternalAppsInstallationAsync(It.IsAny<ConfigSection>()), Times.Once);
        _mockInstallOptions.Verify(o => o.BeginSession(It.IsAny<InstallOptionsStore>()), Times.Never);
        _mockInstallOptions.Verify(o => o.EndSession(), Times.Never);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_WhenNoSections_ShowsNoChangesMessage()
    {
        var config = new WinhanceConfigFile();
        var options = new ImportOptions();

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockDialogService.Verify(d => d.ShowInformationAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_FiltersIncompatibleSettings()
    {
        var config = new WinhanceConfigFile();
        var filteredConfig = new WinhanceConfigFile();
        var options = new ImportOptions();

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string> { "Incompatible Setting" });

        _mockConfigLoadService
            .Setup(s => s.FilterConfigForCurrentSystem(It.IsAny<WinhanceConfigFile>()))
            .Returns(filteredConfig);

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockConfigLoadService.Verify(
            s => s.FilterConfigForCurrentSystem(config),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_WithWindowsApps_SelectsAppsFromConfig()
    {
        var config = new WinhanceConfigFile
        {
            WindowsApps = new ConfigSection
            {
                Items = new List<ConfigurationItem>
                {
                    new ConfigurationItem { Id = "app1", Name = "App 1" }
                }
            }
        };

        var options = new ImportOptions
        {
            ProcessWindowsAppsRemoval = false,
            ProcessWindowsAppsInstallation = false
        };

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockConfigAppSelectionService.Verify(
            s => s.SelectWindowsAppsFromConfigAsync(It.IsAny<ConfigSection>()),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_WithRemoval_ConfirmsWithUser()
    {
        var config = new WinhanceConfigFile
        {
            WindowsApps = new ConfigSection
            {
                Items = new List<ConfigurationItem>
                {
                    new ConfigurationItem { Id = "app1", Name = "App 1" }
                }
            }
        };

        var options = new ImportOptions { ProcessWindowsAppsRemoval = true };

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        _mockConfigAppSelectionService
            .Setup(s => s.ConfirmWindowsAppsRemovalAsync())
            .ReturnsAsync((false, true));

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockConfigAppSelectionService.Verify(
            s => s.ConfirmWindowsAppsRemovalAsync(),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_WhenRemovalCancelled_ClearsWindowsAppsSelection()
    {
        var config = new WinhanceConfigFile
        {
            WindowsApps = new ConfigSection
            {
                Items = new List<ConfigurationItem>
                {
                    new ConfigurationItem { Id = "app1", Name = "App 1" }
                }
            }
        };

        var options = new ImportOptions { ProcessWindowsAppsRemoval = true };

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        _mockConfigAppSelectionService
            .Setup(s => s.ConfirmWindowsAppsRemovalAsync())
            .ReturnsAsync((false, true));

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockConfigAppSelectionService.Verify(
            s => s.ClearWindowsAppsSelectionAsync(),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_ShowsAndHidesOverlay()
    {
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem { Id = "setting1", Name = "Setting 1" }
                        }
                    }
                }
            }
        };

        var options = new ImportOptions();

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>>()))
            .ReturnsAsync(true);

        _mockWindowsUIManagementService
            .Setup(w => w.IsProcessRunning("explorer"))
            .Returns(true);

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockOverlayService.Verify(o => o.ShowOverlay(It.IsAny<string>(), It.IsAny<string?>()), Times.Once);
        _mockOverlayService.Verify(o => o.HideOverlay(), Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_OpensAndClosesOneImportScope()
    {
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem { Id = "s1", Name = "S1" }
                        }
                    }
                }
            }
        };

        var options = new ImportOptions();

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>>()))
            .ReturnsAsync(true);

        _mockWindowsUIManagementService
            .Setup(w => w.IsProcessRunning("explorer"))
            .Returns(true);

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockConfigImportState.Verify(s => s.Begin(), Times.Once);
        _importScope.Verify(d => d.Dispose(), Times.Once);
    }

    [Fact]
    public async Task ApplySettingsQuietlyAsync_TakesNotAppliedBeforeClosingTheImportScope()
    {
        var calls = new List<string>();
        _importScope.Setup(d => d.Dispose()).Callback(() => calls.Add("dispose"));
        _mockConfigImportState.Setup(s => s.TakeNotApplied()).Callback(() => calls.Add("take")).Returns(["Skipped"]);
        CaptureAppliedSections();
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection { IsIncluded = true, Items = [new ConfigurationItem { Id = "s1", Name = "S1", IsSelected = true }] },
                },
            },
        };

        var notApplied = await CreateService().ApplySettingsQuietlyAsync(config, "Gaming", isWindowsDefaults: false, restartExplorer: false, broadcastRegional: false);

        notApplied.Should().Equal("Skipped");
        calls.Should().Equal("take", "dispose");
    }

    [Fact]
    public void WithCleanActionSections_TickedCleanTaskbarWithNoTaskbarSection_AddsItAsActionOnly()
    {
        var sections = new List<string> { "Optimize", "Optimize_Privacy" };

        var options = ConfigApplicationExecutionService.WithCleanActionSections(new ImportOptions { ApplyCleanTaskbar = true }, sections);

        sections.Should().Equal("Optimize", "Optimize_Privacy", "Customize", "Customize_Taskbar");
        options.ActionOnlySubsections.Should().BeEquivalentTo("Customize_Taskbar");
    }

    [Fact]
    public void WithCleanActionSections_SectionAlreadySelected_LeavesItAsAFullSection()
    {
        var sections = new List<string> { "Customize", "Customize_StartMenu" };

        var options = ConfigApplicationExecutionService.WithCleanActionSections(new ImportOptions { ApplyCleanStartMenu = true }, sections);

        sections.Should().Equal("Customize", "Customize_StartMenu");
        options.ActionOnlySubsections.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_OnException_HidesOverlayAndShowsError()
    {
        var config = new WinhanceConfigFile();
        var options = new ImportOptions();

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Throws(new Exception("Test error"));
        _mockLocalizationService
            .Setup(l => l.GetString("Config_Import_Error", It.IsAny<object[]>()))
            .Returns((string key, object[] args) => $"{key}:{args[0]}");

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockOverlayService.Verify(o => o.HideOverlay(), Times.Once);
        _mockDialogService.Verify(
            d => d.ShowErrorAsync(It.Is<string>(s => s.Contains("Test error")), It.IsAny<string>(), It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_WithExternalApps_SelectsAppsFromConfig()
    {
        var config = new WinhanceConfigFile
        {
            ExternalApps = new ConfigSection
            {
                Items = new List<ConfigurationItem>
                {
                    new ConfigurationItem { Id = "ext1", Name = "ExtApp 1" }
                }
            }
        };

        var options = new ImportOptions
        {
            ProcessExternalAppsInstallation = false,
            ProcessExternalAppsRemoval = false
        };

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockConfigAppSelectionService.Verify(
            s => s.SelectExternalAppsFromConfigAsync(It.IsAny<ConfigSection>()),
            Times.Once);
    }

    [Fact]
    public async Task ApplyConfigurationWithOptionsAsync_WithEmptyConfig_HandlesGracefully()
    {
        var config = new WinhanceConfigFile();
        var selectedSections = new List<string>();
        var options = new ImportOptions();

        _mockWindowsUIManagementService
            .Setup(w => w.IsProcessRunning("explorer"))
            .Returns(true);

        var service = CreateService();

        await service.ApplyConfigurationWithOptionsAsync(config, selectedSections, options);

        // Explorer restart still runs
        _mockOverlayService.Verify(
            o => o.UpdateStatus(It.IsAny<string>(), It.IsAny<string?>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_WindowsDefaults_CallsPolicyCleanup()
    {
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        IsIncluded = true,
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem { Id = "test-setting", Name = "Test", IsSelected = true }
                        }
                    }
                }
            }
        };

        var options = new ImportOptions { IsWindowsDefaults = true };

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool, bool)>>>()))
            .ReturnsAsync(true);

        _mockWindowsUIManagementService
            .Setup(w => w.IsProcessRunning("explorer"))
            .Returns(true);

        _mockDialogService
            .Setup(d => d.ShowInformationAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockPolicyCleanupService.Verify(p => p.CleanupPolicyKeys(), Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_NonWindowsDefaults_DoesNotCallPolicyCleanup()
    {
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        IsIncluded = true,
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem { Id = "test-setting", Name = "Test", IsSelected = true }
                        }
                    }
                }
            }
        };

        var options = new ImportOptions { IsWindowsDefaults = false };

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());

        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool, bool)>>>()))
            .ReturnsAsync(true);

        _mockWindowsUIManagementService
            .Setup(w => w.IsProcessRunning("explorer"))
            .Returns(true);

        _mockDialogService
            .Setup(d => d.ShowInformationAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockPolicyCleanupService.Verify(p => p.CleanupPolicyKeys(), Times.Never);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_TellsTheUserWhatWasSetAside()
    {
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        IsIncluded = true,
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem { Id = "test-setting", Name = "Test", IsSelected = true }
                        }
                    }
                }
            }
        };
        var options = new ImportOptions { IsWindowsDefaults = false };

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string> { "Lid close action (Power)" });
        _mockConfigLoadService
            .Setup(s => s.FilterConfigForCurrentSystem(It.IsAny<WinhanceConfigFile>()))
            .Returns(config);
        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool, bool)>>>()))
            .ReturnsAsync(true);
        _mockWindowsUIManagementService
            .Setup(w => w.IsProcessRunning("explorer"))
            .Returns(true);
        _mockDialogService
            .Setup(d => d.ShowInformationAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, @"C:\Configs\mine.winhance");

        _mockCoverageSummary.Verify(
            c => c.ShowImportSummaryAsync(
                It.IsAny<WinhanceConfigFile>(),
                @"C:\Configs\mine.winhance",
                It.Is<IReadOnlyList<string>>(setAside => setAside.Contains("Lid close action (Power)")),
                It.IsAny<IReadOnlyList<string>>()),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteConfigImportAsync_TellsTheUserWhatWasNotApplied()
    {
        var config = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        IsIncluded = true,
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem { Id = "test-setting", Name = "Test", IsSelected = true }
                        }
                    }
                }
            }
        };
        var options = new ImportOptions { IsWindowsDefaults = false };

        _mockConfigLoadService
            .Setup(s => s.DetectIncompatibleSettings(It.IsAny<WinhanceConfigFile>()))
            .Returns(new List<string>());
        _mockConfigImportState
            .Setup(s => s.TakeNotApplied())
            .Returns(new List<string> { "Time zone: Mars Standard Time is not available on this PC, so it was not applied." });
        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool, bool)>>>()))
            .ReturnsAsync(false);
        _mockWindowsUIManagementService
            .Setup(w => w.IsProcessRunning("explorer"))
            .Returns(true);
        _mockDialogService
            .Setup(d => d.ShowInformationAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var service = CreateService();
        await service.ExecuteConfigImportAsync(config, options, null);

        _mockCoverageSummary.Verify(
            c => c.ShowImportSummaryAsync(
                It.IsAny<WinhanceConfigFile>(),
                It.IsAny<string?>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.Is<IReadOnlyList<string>>(notApplied => notApplied.Any(line => line.Contains("Mars Standard Time")))),
            Times.Once);
    }

    private List<ConfigSection> CaptureAppliedSections()
    {
        var captured = new List<ConfigSection>();

        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool, bool)>>>()))
            .Callback<ConfigSection, string, Func<string, object?, Task<(bool, bool)>>>(
                (section, _, _) => captured.Add(section))
            .ReturnsAsync(true);

        _mockWindowsUIManagementService
            .Setup(w => w.IsProcessRunning("explorer"))
            .Returns(true);

        return captured;
    }

    private async Task ApplyQuietlyAsync(bool restartExplorer, bool broadcastRegional)
    {
        _mockConfigImportState.Setup(s => s.TakeNotApplied()).Returns([]);
        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>>()))
            .ReturnsAsync(true);
        var config = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["TimeRegion"] = new ConfigSection
                    {
                        IsIncluded = true,
                        Items = [new ConfigurationItem { Id = "region-short-date", Name = "Short date", IsSelected = true }],
                    },
                },
            },
        };

        await CreateService().ApplySettingsQuietlyAsync(config, "Gaming", isWindowsDefaults: false, restartExplorer, broadcastRegional);
    }

    [Fact]
    public async Task ApplySettingsQuietlyAsync_OnlyNullOrEmptySections_AppliesNothing()
    {
        var config = new WinhanceConfigFile
        {
            Optimize = null!,
            Customize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = null!,
                    ["Taskbar"] = new ConfigSection { Items = null! },
                },
            },
        };

        var notApplied = await CreateService().ApplySettingsQuietlyAsync(config, "Gaming", isWindowsDefaults: false, restartExplorer: false, broadcastRegional: false);

        notApplied.Should().BeEmpty();
        _mockBridgeService.Verify(b => b.ApplyConfigurationSectionAsync(
            It.IsAny<ConfigSection>(), It.IsAny<string>(), It.IsAny<Func<string, object?, Task<(bool, bool)>>>()), Times.Never);
    }

    [Fact]
    public async Task ApplySettingsQuietlyAsync_RegionOnly_BroadcastsWithoutRestartingExplorer()
    {
        await ApplyQuietlyAsync(restartExplorer: false, broadcastRegional: true);

        _mockWindowsUIManagementService.Verify(w => w.BroadcastRegionalSettingChange(), Times.Once);
        _mockExplorerRestartService.Verify(e => e.RestartAsync(), Times.Never);
    }

    [Fact]
    public async Task ApplySettingsQuietlyAsync_ExplorerOnly_RestartsWithoutTheRegionalBroadcast()
    {
        await ApplyQuietlyAsync(restartExplorer: true, broadcastRegional: false);

        _mockWindowsUIManagementService.Verify(w => w.BroadcastRegionalSettingChange(), Times.Never);
        _mockExplorerRestartService.Verify(e => e.RestartAsync(), Times.Once);
    }

    [Fact]
    public async Task ApplySettingsQuietlyAsync_NeitherDue_DoesNeither()
    {
        await ApplyQuietlyAsync(restartExplorer: false, broadcastRegional: false);

        _mockWindowsUIManagementService.Verify(w => w.BroadcastRegionalSettingChange(), Times.Never);
        _mockExplorerRestartService.Verify(e => e.RestartAsync(), Times.Never);
    }

    [Fact]
    public async Task ApplyConfiguration_UntickedCleanTaskbarBox_DropsTheFilesCleanItem()
    {
        var applied = CaptureAppliedSections();
        var config = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Taskbar"] = new ConfigSection
                    {
                        IsIncluded = true,
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem { Id = "taskbar-clean", Name = "Clean Taskbar", IsSelected = true },
                        },
                    },
                },
            },
        };

        await CreateService().ApplyConfigurationWithOptionsAsync(
            config,
            ["Customize", "Customize_Taskbar"],
            new ImportOptions { ApplyCleanTaskbar = false });

        applied.SelectMany(s => s.Items).Should().BeEmpty();
    }

    [Theory]
    [InlineData("theme-mode-windows", "WindowsTheme")]
    [InlineData("explorer-customization-folder-view", "Explorer")]
    public async Task ApplyConfiguration_ConfirmGatedSettingWithoutRecommendedCheckbox_ConfirmsWithoutRecommended(string settingId, string feature)
    {
        Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>? handler = null;
        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool, bool)>>>()))
            .Callback<ConfigSection, string, Func<string, object?, Task<(bool, bool)>>>(
                (_, _, h) => handler = h)
            .ReturnsAsync(true);
        _mockWindowsUIManagementService.Setup(w => w.IsProcessRunning("explorer")).Returns(true);

        var config = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    [feature] = new ConfigSection
                    {
                        IsIncluded = true,
                        Items = new List<ConfigurationItem> { new ConfigurationItem { Id = settingId, Name = settingId, IsSelected = true } },
                    },
                },
            },
        };

        await CreateService().ApplyConfigurationWithOptionsAsync(
            config,
            ["Customize", $"Customize_{feature}"],
            new ImportOptions());

        handler.Should().NotBeNull();
        var (confirmed, checkboxResult) = await handler!(settingId, 0);
        confirmed.Should().BeTrue();
        checkboxResult.Should().BeFalse("a true checkbox makes the apply pass re-apply the feature's recommended values over the imported ones");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ApplyConfiguration_CleanTaskbar_CheckboxFollowsTheImportOption(bool applyCleanTaskbar)
    {
        Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>? handler = null;
        _mockBridgeService
            .Setup(b => b.ApplyConfigurationSectionAsync(
                It.IsAny<ConfigSection>(),
                It.IsAny<string>(),
                It.IsAny<Func<string, object?, Task<(bool, bool)>>>()))
            .Callback<ConfigSection, string, Func<string, object?, Task<(bool, bool)>>>(
                (_, _, h) => handler = h)
            .ReturnsAsync(true);
        _mockWindowsUIManagementService.Setup(w => w.IsProcessRunning("explorer")).Returns(true);

        var config = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                IsIncluded = true,
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Taskbar"] = new ConfigSection
                    {
                        IsIncluded = true,
                        Items = new List<ConfigurationItem> { new ConfigurationItem { Id = "taskbar-show-search", Name = "Search", IsSelected = true } },
                    },
                },
            },
        };

        await CreateService().ApplyConfigurationWithOptionsAsync(
            config,
            ["Customize", "Customize_Taskbar"],
            new ImportOptions { ApplyCleanTaskbar = applyCleanTaskbar });

        handler.Should().NotBeNull();
        var (_, checkboxResult) = await handler!("taskbar-clean", true);
        checkboxResult.Should().Be(applyCleanTaskbar);
    }
}
