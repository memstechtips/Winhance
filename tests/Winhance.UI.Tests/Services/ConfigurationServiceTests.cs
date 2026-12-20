using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Services;
using Xunit;

namespace Winhance.UI.Tests.Services;

public class ConfigurationServiceTests
{
    private const string PickedPath = @"C:\Users\Test\Winhance_Config_20260819.winhance";
    private const string LocalAppData = @"C:\Users\Test\AppData\Local";
    private const string WinhanceDir = LocalAppData + @"\Winhance";
    private const string BackupDir = @"C:\Users\Test\AppData\Local\Winhance\Backup";
    private const string BackupFile = BackupDir + @"\UserBackup.winhance";

    private static readonly AppChoice[] OneWindowsApp = [new AppChoice("app1", "App 1", null, null, null, null)];

    private readonly Mock<ILogService> _mockLogService = new();
    private readonly Mock<ICatalogSettingsRegistry> _mockCatalogSettingsRegistry = new();
    private readonly Mock<ISelectionSetBuilder> _mockSelections = new();
    private readonly Mock<ISelectionSaveService> _mockSaves = new();
    private readonly Mock<ILocalizationService> _mockLocalizationService = new();
    private readonly Mock<IFileSystemService> _mockFileSystemService = new();
    private readonly Mock<IInteractiveUserService> _mockInteractiveUserService = new();
    private readonly Mock<IConfigLoadService> _mockConfigLoadService = new();
    private readonly Mock<IConfigApplicationExecutionService> _mockConfigExecutionService = new();
    private readonly Mock<IConfigReviewOrchestrationService> _mockConfigReviewOrchestrationService = new();
    private readonly Mock<IDialogService> _mockDialogService = new();
    private readonly Mock<IApplicationModeService> _mockMode = new();
    private readonly Mock<IUserPreferencesService> _mockPreferences = new();

    private readonly Mock<ICatalogSettingStateProvider> _stateProvider = new();
    private readonly Mock<IHardwareDetectionService> _hardware = new();

    public ConfigurationServiceTests()
    {
        _stateProvider.Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>());
        _mockPreferences.Setup(p => p.GetPreference("ConfigReviewModeIntroDontShow", false)).Returns(true);

        _mockLocalizationService
            .Setup(l => l.GetString(It.IsAny<string>()))
            .Returns((string key) => key);

        _mockLocalizationService
            .Setup(l => l.GetString(It.IsAny<string>(), It.IsAny<object[]>()))
            .Returns((string key, object[] args) => string.Format(key, args));

        _mockSaves
            .Setup(s => s.SaveAsync(It.IsAny<BuilderTarget>(), It.IsAny<SelectionSet>(), It.IsAny<SelectionSaveOptions>()))
            .ReturnsAsync(new SelectionSaveResult(PickedPath, []));
    }

    private ConfigurationService CreateService()
    {
        return new ConfigurationService(
            _mockLogService.Object,
            _mockCatalogSettingsRegistry.Object,
            _mockSelections.Object,
            _mockSaves.Object,
            _mockLocalizationService.Object,
            _mockFileSystemService.Object,
            _mockInteractiveUserService.Object,
            _mockConfigLoadService.Object,
            _mockConfigExecutionService.Object,
            _mockConfigReviewOrchestrationService.Object,
            _mockDialogService.Object,
            _mockMode.Object,
            _mockPreferences.Object,
            Mock.Of<IWindowsVersionService>(),
            _stateProvider.Object,
            _hardware.Object);
    }

    private void ArrangeImportOwn(bool review, WinhanceConfigFile? config = null)
    {
        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportOwn, new ImportOptions { ReviewBeforeApplying = review }, false));
        _mockConfigLoadService.Setup(l => l.PickConfigurationFileAsync()).ReturnsAsync(PickedPath);
        _mockConfigLoadService
            .Setup(l => l.LoadAndValidateConfigurationAsync(PickedPath))
            .ReturnsAsync(config ?? new WinhanceConfigFile { Version = "2.0" });
    }

    private static SelectionSet SetWith(IReadOnlyList<AppChoice> windowsApps) =>
        new(Array.Empty<SettingChoice>(), windowsApps, Array.Empty<AppChoice>());

    private SelectionSet ArrangeMachineSet(IReadOnlyList<AppChoice> windowsApps)
    {
        var set = SetWith(windowsApps);
        _mockSelections.Setup(s => s.FromMachineAsync()).ReturnsAsync(set);
        return set;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrepareRequirementsAsync_OnlyBatteryHybridSleepEnabled_AddsHibernationOnlyOnLaptops(bool battery)
    {
        const string parent = "power-hibernation-enable";
        var child = SettingCatalog.Find("power-hybrid-sleep")!;
        _hardware.Setup(h => h.HasBattery()).Returns(battery);
        _mockCatalogSettingsRegistry.Setup(r => r.GetById(It.IsAny<string>(), It.IsAny<CatalogScope>()))
            .Returns((string id, CatalogScope _) => SettingCatalog.Find(id));
        _mockCatalogSettingsRegistry.Setup(r => r.GetFeatureIdForSetting(parent)).Returns(FeatureIds.Power);
        _stateProvider.Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult> { [parent] = new() { Success = true, IsEnabled = false } });
        var requested = new SettingChoice(child.Id, new ChoiceValue.AcDcOption(
            PowerCfgValues.OptionIndex(child, 0)!.Value, PowerCfgValues.OptionIndex(child, 1)!.Value));
        var config = ConfigFileMapper.ToFile(new SelectionSet([requested], [], []), SettingCatalog.ByFeature);

        var changed = await CreateService().PrepareRequirementsAsync(config);

        changed.Should().Be(battery);
        var items = config.Optimize.Features[FeatureIds.Power].Items;
        items.Should().HaveCount(battery ? 2 : 1);
        if (battery)
            items.Single(i => i.Id == parent).IsSelected.Should().BeTrue();
    }

    [Fact]
    public async Task ImportConfigurationAsync_MissingLocationPrerequisite_RequiresReviewEvenWhenSkipped()
    {
        _mockCatalogSettingsRegistry.Setup(r => r.GetById(It.IsAny<string>(), It.IsAny<CatalogScope>()))
            .Returns((string id, CatalogScope _) => SettingCatalog.Find(id));
        _mockCatalogSettingsRegistry.Setup(r => r.GetFeatureIdForSetting("privacy-location-services")).Returns(FeatureIds.Privacy);
        var config = new WinhanceConfigFile();
        config.Customize.IsIncluded = true;
        config.Customize.Features = new Dictionary<string, ConfigSection>
        {
            [FeatureIds.TimeRegionLanguage] = new ConfigSection
            {
                IsIncluded = true,
                Items = [new ConfigurationItem { Id = "region-set-time-zone-automatically", IsSelected = true }],
            },
        };
        ArrangeImportOwn(review: false, config);

        await CreateService().ImportConfigurationAsync();

        var location = config.Optimize.Features[FeatureIds.Privacy].Items.Single();
        location.Id.Should().Be("privacy-location-services");
        location.IsSelected.Should().BeTrue();
        _mockConfigReviewOrchestrationService.Verify(s => s.EnterReviewModeAsync(config, false, PickedPath), Times.Once);
        _mockConfigExecutionService.Verify(s => s.ExecuteConfigImportAsync(
            It.IsAny<WinhanceConfigFile>(), It.IsAny<ImportOptions>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Export_HandsTheMachineSetToTheSaveService()
    {
        var set = ArrangeMachineSet(OneWindowsApp);

        await CreateService().ExportConfigurationAsync();

        _mockCatalogSettingsRegistry.Verify(r => r.InitializeAsync(), Times.Once);
        _mockSaves.Verify(s => s.SaveAsync(BuilderTarget.Config, set, null), Times.Once);
    }

    [Fact]
    public async Task Export_WhenTheSaveThrows_ShowsErrorDialog()
    {
        ArrangeMachineSet(OneWindowsApp);
        _mockSaves
            .Setup(s => s.SaveAsync(It.IsAny<BuilderTarget>(), It.IsAny<SelectionSet>(), It.IsAny<SelectionSaveOptions>()))
            .ThrowsAsync(new IOException("disk full"));

        await CreateService().ExportConfigurationAsync();

        _mockDialogService.Verify(
            d => d.ShowErrorAsync("Config_Export_Error_Message", "Config_Export_Error_Title", ""),
            Times.Once);
    }

    [Fact]
    public async Task ImportConfigurationAsync_WhenUserCancels_DoesNotProceed()
    {
        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync(((ImportOption?)null, new ImportOptions(), false));

        var service = CreateService();
        await service.ImportConfigurationAsync();

        _mockConfigLoadService.Verify(
            l => l.PickConfigurationFileAsync(),
            Times.Never);
        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<ImportOptions>(), It.IsAny<string?>()),
            Times.Never);
    }

    [Fact]
    public async Task ImportConfigurationAsync_FromBuilder_ApplyingAtOnce_LeavesBuilderBeforeApplying()
    {
        _mockMode.Setup(m => m.CurrentMode).Returns(WinhanceMode.Builder);
        ArrangeImportOwn(review: false);
        var calls = new List<string>();
        _mockMode.Setup(m => m.EnterNormalMode()).Callback(() => calls.Add("normal"));
        _mockConfigExecutionService
            .Setup(e => e.ExecuteConfigImportAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<ImportOptions>(), It.IsAny<string?>()))
            .Callback(() => calls.Add("apply"))
            .Returns(Task.CompletedTask);

        await CreateService().ImportConfigurationAsync();

        calls.Should().Equal("normal", "apply");
    }

    [Fact]
    public async Task ImportConfigurationAsync_FromBuilder_WithReview_EntersReviewWithoutStoppingAtNormal()
    {
        _mockMode.Setup(m => m.CurrentMode).Returns(WinhanceMode.Builder);
        ArrangeImportOwn(review: true);

        await CreateService().ImportConfigurationAsync();

        _mockMode.Verify(m => m.EnterNormalMode(), Times.Never);
        _mockConfigReviewOrchestrationService.Verify(
            o => o.EnterReviewModeAsync(It.IsAny<WinhanceConfigFile>(), false, PickedPath), Times.Once);
    }

    [Fact]
    public async Task ImportConfigurationAsync_FromBuilder_WhenThePickerIsCancelled_StaysInBuilder()
    {
        _mockMode.Setup(m => m.CurrentMode).Returns(WinhanceMode.Builder);
        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportOwn, new ImportOptions(), false));

        await CreateService().ImportConfigurationAsync();

        _mockMode.Verify(m => m.EnterNormalMode(), Times.Never);
    }

    [Theory]
    [InlineData(WinhanceMode.Builder, true, "Dialog_ModeEntry_Discards")]
    [InlineData(WinhanceMode.Builder, false, null)]
    [InlineData(WinhanceMode.ConfigReview, false, "Dialog_ModeEntry_Discards")]
    [InlineData(WinhanceMode.Normal, false, null)]
    public async Task ImportConfigurationAsync_WarnsAboutDiscardedWork_InsideTheImportDialog(
        WinhanceMode current, bool builderChanges, string? warning)
    {
        _mockMode.Setup(m => m.CurrentMode).Returns(current);
        _mockMode.Setup(m => m.HasBuilderChanges).Returns(builderChanges);
        var notes = ArrangeImportCancelled();

        await CreateService().ImportConfigurationAsync();

        _mockDialogService.Verify(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()), Times.Never);
        notes().Should().Be(new ModeEntryNotes(null, null, warning));
    }

    [Fact]
    public async Task ImportConfigurationAsync_FromBuilderWithEdits_WhenTheDialogIsCancelled_StaysInBuilder()
    {
        _mockMode.Setup(m => m.CurrentMode).Returns(WinhanceMode.Builder);
        _mockMode.Setup(m => m.HasBuilderChanges).Returns(true);
        ArrangeImportCancelled();

        await CreateService().ImportConfigurationAsync();

        _mockMode.Verify(m => m.EnterNormalMode(), Times.Never);
        _mockConfigLoadService.Verify(l => l.PickConfigurationFileAsync(), Times.Never);
    }

    [Fact]
    public async Task ImportConfigurationAsync_DuringReview_EndsTheOpenReviewBeforeTheNewOne()
    {
        _mockMode.Setup(m => m.CurrentMode).Returns(WinhanceMode.ConfigReview);
        _mockDialogService
            .Setup(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()))
            .ReturnsAsync(new ConfirmationResponse { Confirmed = true });
        ArrangeImportOwn(review: true);
        var calls = new List<string>();
        _mockConfigReviewOrchestrationService
            .Setup(o => o.CancelReviewModeAsync())
            .Callback(() => calls.Add("cancel"))
            .Returns(Task.CompletedTask);
        _mockConfigReviewOrchestrationService
            .Setup(o => o.EnterReviewModeAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<bool>(), It.IsAny<string?>()))
            .Callback(() => calls.Add("review"))
            .Returns(Task.CompletedTask);

        await CreateService().ImportConfigurationAsync();

        calls.Should().Equal("cancel", "review");
    }

    [Fact]
    public async Task ImportConfigurationAsync_ExplainsConfigReview_InsideTheImportDialog_UntilDismissed()
    {
        _mockPreferences.Setup(p => p.GetPreference("ConfigReviewModeIntroDontShow", false)).Returns(false);
        var notes = ArrangeImportCancelled();

        await CreateService().ImportConfigurationAsync();

        _mockDialogService.Verify(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()), Times.Never);
        notes()!.Explanation.Should().Be("Dialog_ConfigReviewIntro_Message");
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task ImportConfigurationAsync_TickedDontShowAgain_IsSaved(bool hideExplanation, int saves)
    {
        _mockPreferences.Setup(p => p.GetPreference("ConfigReviewModeIntroDontShow", false)).Returns(false);
        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync(((ImportOption?)ImportOption.ImportRecommended, new ImportOptions(), hideExplanation));

        await CreateService().ImportConfigurationAsync();

        _mockPreferences.Verify(p => p.SetPreferenceAsync("ConfigReviewModeIntroDontShow", true), Times.Exactly(saves));
    }

    private Func<ModeEntryNotes?> ArrangeImportCancelled()
    {
        ModeEntryNotes? shown = null;
        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .Callback<ModeEntryNotes>(n => shown = n)
            .ReturnsAsync(((ImportOption?)null, new ImportOptions(), true));
        return () => shown;
    }

    [Fact]
    public async Task ImportConfigurationAsync_WithImportOwn_LoadsFromFile()
    {
        var config = new WinhanceConfigFile { Version = "2.0" };
        var options = new ImportOptions();

        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportOwn, options, false));

        _mockConfigLoadService
            .Setup(l => l.PickConfigurationFileAsync())
            .ReturnsAsync(PickedPath);
        _mockConfigLoadService
            .Setup(l => l.LoadAndValidateConfigurationAsync(PickedPath))
            .ReturnsAsync(config);

        var service = CreateService();
        await service.ImportConfigurationAsync();

        _mockConfigLoadService.Verify(l => l.LoadAndValidateConfigurationAsync(PickedPath), Times.Once);
        // The import entry point ensure-inits the catalog registry (idempotent InitializeAsync) as the
        // degraded-startup self-heal. Red if the ensure-init call is dropped.
        _mockCatalogSettingsRegistry.Verify(r => r.InitializeAsync(), Times.Once);
    }

    [Fact]
    public async Task ImportConfigurationAsync_PersonalConfig_AlwaysOpensReview()
    {
        var config = new WinhanceConfigFile();
        var options = new ImportOptions { ReviewBeforeApplying = false };
        _mockDialogService.Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportPersonal, options, false));
        _mockConfigLoadService.Setup(l => l.LoadPersonalConfigurationAsync()).ReturnsAsync(config);

        await CreateService().ImportConfigurationAsync();

        _mockConfigReviewOrchestrationService.Verify(r => r.EnterReviewModeAsync(config, false, null), Times.Once);
        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<ImportOptions>(), It.IsAny<string?>()),
            Times.Never);
        _mockConfigLoadService.Verify(l => l.LoadRecommendedConfigurationAsync(), Times.Never);
    }

    [Fact]
    public async Task ImportConfigurationAsync_WithImportRecommended_LoadsRecommended()
    {
        var config = new WinhanceConfigFile();
        var options = new ImportOptions();

        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportRecommended, options, false));

        _mockConfigLoadService
            .Setup(l => l.LoadRecommendedConfigurationAsync())
            .ReturnsAsync(config);

        var service = CreateService();
        await service.ImportConfigurationAsync();

        _mockConfigLoadService.Verify(l => l.LoadRecommendedConfigurationAsync(), Times.Once);
        _mockConfigLoadService.Verify(l => l.PickConfigurationFileAsync(), Times.Never);
        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(config, It.IsAny<ImportOptions>(), null), Times.Once);
    }

    [Fact]
    public async Task ImportConfigurationAsync_WithImportBackup_LoadsBackup()
    {
        var config = new WinhanceConfigFile();
        var options = new ImportOptions();

        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportBackup, options, false));

        _mockConfigLoadService
            .Setup(l => l.LoadUserBackupConfigurationAsync())
            .ReturnsAsync(config);

        var service = CreateService();
        await service.ImportConfigurationAsync();

        _mockConfigLoadService.Verify(l => l.LoadUserBackupConfigurationAsync(), Times.Once);
    }

    [Fact]
    public async Task ImportConfigurationAsync_WithImportWindowsDefaults_LoadsDefaults()
    {
        var config = new WinhanceConfigFile();
        var options = new ImportOptions();

        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportWindowsDefaults, options, false));

        _mockConfigLoadService
            .Setup(l => l.LoadWindowsDefaultsConfigurationAsync())
            .ReturnsAsync(config);

        var service = CreateService();
        await service.ImportConfigurationAsync();

        _mockConfigLoadService.Verify(l => l.LoadWindowsDefaultsConfigurationAsync(), Times.Once);
    }

    [Fact]
    public async Task ImportConfigurationAsync_WhenConfigIsNull_DoesNotApply()
    {
        var options = new ImportOptions();

        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportRecommended, options, false));

        _mockConfigLoadService
            .Setup(l => l.LoadRecommendedConfigurationAsync())
            .ReturnsAsync((WinhanceConfigFile?)null);

        var service = CreateService();
        await service.ImportConfigurationAsync();

        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<ImportOptions>(), It.IsAny<string?>()),
            Times.Never);
        _mockConfigReviewOrchestrationService.Verify(
            r => r.EnterReviewModeAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<bool>(), It.IsAny<string?>()),
            Times.Never);
    }

    [Fact]
    public async Task ImportConfigurationAsync_WithReviewBeforeApplying_EntersReviewMode()
    {
        var config = new WinhanceConfigFile();
        var options = new ImportOptions { ReviewBeforeApplying = true };

        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportOwn, options, false));

        _mockConfigLoadService
            .Setup(l => l.PickConfigurationFileAsync())
            .ReturnsAsync(PickedPath);
        _mockConfigLoadService
            .Setup(l => l.LoadAndValidateConfigurationAsync(PickedPath))
            .ReturnsAsync(config);

        var service = CreateService();
        await service.ImportConfigurationAsync();

        _mockConfigReviewOrchestrationService.Verify(
            r => r.EnterReviewModeAsync(config, false, PickedPath),
            Times.Once);
        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<ImportOptions>(), It.IsAny<string?>()),
            Times.Never);
    }

    [Fact]
    public async Task ImportConfigurationAsync_WithoutReview_ExecutesDirectly()
    {
        var config = new WinhanceConfigFile();
        var options = new ImportOptions { ReviewBeforeApplying = false };

        _mockDialogService
            .Setup(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()))
            .ReturnsAsync((ImportOption.ImportOwn, options, false));

        _mockConfigLoadService
            .Setup(l => l.PickConfigurationFileAsync())
            .ReturnsAsync(PickedPath);
        _mockConfigLoadService
            .Setup(l => l.LoadAndValidateConfigurationAsync(PickedPath))
            .ReturnsAsync(config);

        var service = CreateService();
        await service.ImportConfigurationAsync();

        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(config, options, PickedPath),
            Times.Once);
        _mockConfigReviewOrchestrationService.Verify(
            r => r.EnterReviewModeAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<bool>(), It.IsAny<string?>()),
            Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ImportFromFile_MissingDiagnostics_OnlyAppliesWhenAlreadyEnabled(bool enabled)
    {
        _stateProvider.Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                ["privacy-diagnostics"] = new() { Success = true, IsEnabled = enabled },
            });
        _mockCatalogSettingsRegistry.Setup(r => r.GetById(It.IsAny<string>(), It.IsAny<CatalogScope>()))
            .Returns((string id, CatalogScope _) => SettingCatalog.Find(id));
        _mockCatalogSettingsRegistry.Setup(r => r.GetFeatureIdForSetting("privacy-diagnostics")).Returns(FeatureIds.Privacy);
        var config = Winhance.TestSupport.ConfigFile.Optimize(FeatureIds.Privacy,
            new ConfigurationItem { Id = "privacy-improve-inking-typing", IsSelected = true });
        _mockConfigLoadService.Setup(l => l.LoadAndValidateConfigurationAsync(PickedPath)).ReturnsAsync(config);

        await CreateService().ImportConfigurationFromFileAsync(PickedPath);

        if (enabled)
        {
            config.Optimize.Features[FeatureIds.Privacy].Items.Should().ContainSingle();
            _mockConfigExecutionService.Verify(e => e.ExecuteConfigImportAsync(config, It.IsAny<ImportOptions>(), PickedPath), Times.Once);
            return;
        }

        _mockLogService.Verify(l => l.Log(LogLevel.Error, It.Is<string>(m => m.Contains("review the dependencies")),
            null, It.IsAny<string>()), Times.Once);
        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<ImportOptions>(), It.IsAny<string?>()),
            Times.Never);
    }

    [Fact]
    public async Task ImportFromFile_AppliesTheFileWithoutAskingOrReviewing()
    {
        var config = FileWith(new ConfigurationItem { Id = "taskbar-clean", IsSelected = true });
        _mockConfigLoadService.Setup(l => l.LoadAndValidateConfigurationAsync(PickedPath)).ReturnsAsync(config);

        await CreateService().ImportConfigurationFromFileAsync(PickedPath);

        _mockCatalogSettingsRegistry.Verify(r => r.InitializeAsync(), Times.Once);
        _mockDialogService.Verify(d => d.ShowConfigImportOptionsDialogAsync(It.IsAny<ModeEntryNotes>()), Times.Never);
        _mockConfigReviewOrchestrationService.Verify(
            r => r.EnterReviewModeAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(config, It.Is<ImportOptions>(o =>
                o.ProcessWindowsAppsRemoval && o.ProcessExternalAppsInstallation
                && o.ApplyCleanTaskbar && !o.ApplyCleanStartMenu && !o.ReviewBeforeApplying), PickedPath),
            Times.Once);
    }

    [Fact]
    public async Task ImportFromFile_WhenTheFileDoesNotLoad_AppliesNothing()
    {
        _mockConfigLoadService
            .Setup(l => l.LoadAndValidateConfigurationAsync(PickedPath))
            .ReturnsAsync((WinhanceConfigFile?)null);

        await CreateService().ImportConfigurationFromFileAsync(PickedPath);

        _mockConfigExecutionService.Verify(
            e => e.ExecuteConfigImportAsync(It.IsAny<WinhanceConfigFile>(), It.IsAny<ImportOptions>(), It.IsAny<string?>()),
            Times.Never);
    }

    [Fact]
    public async Task Backup_UsesInstalledApps_AndTheBackupFolder()
    {
        var set = SetWith(OneWindowsApp);
        _mockSelections.Setup(s => s.FromMachineForBackupAsync()).ReturnsAsync(set);

        _mockInteractiveUserService
            .Setup(s => s.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData))
            .Returns(LocalAppData);

        _mockFileSystemService
            .Setup(fs => fs.CombinePath(WinhanceDir, "Backup"))
            .Returns(BackupDir);
        _mockFileSystemService
            .Setup(fs => fs.CombinePath(BackupDir, It.IsAny<string>()))
            .Returns(BackupFile);

        await CreateService().CreateUserBackupConfigAsync();

        _mockSelections.Verify(s => s.FromMachineForBackupAsync(), Times.Once);
        _mockSelections.Verify(s => s.FromMachineAsync(), Times.Never);
        _mockFileSystemService.Verify(fs => fs.CombinePath(WinhanceDir, "Backup"), Times.Once);
        _mockFileSystemService.Verify(fs => fs.CreateDirectory(BackupDir), Times.Once);

        // The generated file name is the part this service owns; CombinePath is mocked, so assert it here.
        _mockFileSystemService.Verify(
            fs => fs.CombinePath(BackupDir, It.Is<string>(name =>
                name.StartsWith("UserBackup_", StringComparison.Ordinal) && name.EndsWith(".winhance", StringComparison.Ordinal))),
            Times.Once);
        _mockSaves.Verify(
            s => s.SaveAsync(BuilderTarget.Config, set, It.Is<SelectionSaveOptions>(o =>
                o.FixedPath == BackupFile && !o.ReportSuccessInDialog)),
            Times.Once);
    }

    [Fact]
    public async Task ApplyReviewedConfigAsync_DelegatesToOrchestrationService()
    {
        var service = CreateService();
        await service.ApplyReviewedConfigAsync();

        _mockConfigReviewOrchestrationService.Verify(
            r => r.ApplyReviewedConfigAsync(),
            Times.Once);
    }

    [Fact]
    public async Task CancelReviewModeAsync_DelegatesToOrchestrationService()
    {
        var service = CreateService();
        await service.CancelReviewModeAsync();

        _mockConfigReviewOrchestrationService.Verify(
            r => r.CancelReviewModeAsync(),
            Times.Once);
    }

    [Fact]
    public async Task Backup_WhenTheWriterThrows_LogsAndShowsNoDialog()
    {
        _mockSelections.Setup(s => s.FromMachineForBackupAsync()).ReturnsAsync(SetWith(OneWindowsApp));
        _mockInteractiveUserService
            .Setup(s => s.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData))
            .Returns(LocalAppData);
        _mockFileSystemService.Setup(fs => fs.CombinePath(It.IsAny<string[]>())).Returns(BackupFile);
        _mockSaves
            .Setup(s => s.SaveAsync(It.IsAny<BuilderTarget>(), It.IsAny<SelectionSet>(), It.IsAny<SelectionSaveOptions>()))
            .ThrowsAsync(new IOException("disk full"));

        await CreateService().CreateUserBackupConfigAsync();

        _mockLogService.Verify(l => l.Log(LogLevel.Error, It.Is<string>(m => m.Contains("disk full")), null, It.IsAny<string>()), Times.Once);
        _mockDialogService.Verify(d => d.ShowErrorAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    private static WinhanceConfigFile FileWith(params ConfigurationItem[] items) => new()
    {
        Customize = new FeatureGroupSection
        {
            IsIncluded = true,
            Features = new Dictionary<string, ConfigSection>
            {
                ["WindowsTheme"] = new ConfigSection { IsIncluded = true, Items = items },
            },
        },
    };

    private static readonly ImportOptions AllTicked = new()
    {
        ApplyCleanTaskbar = true,
        ApplyCleanStartMenu = true,
    };

    [Fact]
    public void PreTickFrom_DropsACleanActionTheFileLeftUnselected()
    {
        var file = FileWith(new ConfigurationItem { Id = "taskbar-clean", IsSelected = false });

        var result = ConfigurationService.PreTickFrom(file, AllTicked);

        result.ApplyCleanTaskbar.Should().BeFalse();
        result.ApplyCleanStartMenu.Should().BeFalse();
    }

    [Fact]
    public void PreTickFrom_NeverTicksSomethingTheUserUnticked()
    {
        var file = FileWith(new ConfigurationItem { Id = "taskbar-clean", IsSelected = true });

        var result = ConfigurationService.PreTickFrom(file, new ImportOptions());

        result.ApplyCleanTaskbar.Should().BeFalse();
    }
}
