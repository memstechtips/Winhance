using FluentAssertions;
using Microsoft.UI.Dispatching;
using Moq;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Models;
using Winhance.UI.Features.Common.Services;
using Winhance.UI.Features.Optimize.ViewModels;
using Xunit;
using Winhance.TestSupport;

namespace Winhance.UI.Tests.Services;

public class SettingsLoadingServiceTests
{
    private readonly Mock<ICatalogSettingStateProvider> _mockSettingStateProvider = new();
    private readonly Mock<ILogService> _mockLogService = new();
    private readonly Mock<ICatalogSettingsRegistry> _mockCatalogSettingsRegistry = new();
    private readonly Mock<ICatalogScopeProvider> _mockScopeProvider = new();
    private readonly Mock<IWindowsVersionService> _mockWindowsVersionService = new();
    private readonly Mock<IUserPreferencesService> _mockUserPreferencesService = new();
    private readonly Mock<ISettingViewModelFactory> _mockViewModelFactory = new();
    private readonly Mock<ISettingLocalizationService> _mockSettingLocalizationService = new();
    private readonly Mock<ILocalizationService> _mockLocalization = new();
    private readonly Mock<ISettingViewModelEnricher> _mockEnricher = new();

    private readonly SettingsLoadingService _sut;

    public SettingsLoadingServiceTests()
    {
        _mockSettingStateProvider
            .Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>());

        // Both filters ON is the default: the service must request the current-machine scope.
        // Relaxed-scope facts override per-test.
        _mockScopeProvider.Setup(p => p.Current).Returns(CatalogScope.CurrentMachine);

        // A fixed live build for compatibility-message derivation (Windows 11 24H2).
        _mockWindowsVersionService.Setup(v => v.GetWindowsBuildNumber()).Returns(26100);
        _mockWindowsVersionService.Setup(v => v.GetWindowsBuildRevision()).Returns(0);

        _sut = new SettingsLoadingService(
            _mockSettingStateProvider.Object,
            _mockLogService.Object,
            _mockCatalogSettingsRegistry.Object,
            _mockScopeProvider.Object,
            _mockWindowsVersionService.Object,
            _mockUserPreferencesService.Object,
            _mockViewModelFactory.Object,
            _mockSettingLocalizationService.Object,
            _mockLocalization.Object,
            _mockEnricher.Object);
    }

    [Fact]
    public async Task LoadConfiguredSettingsAsync_ReturnsViewModelsForAllSettings()
    {
        var settings = new List<Setting>
        {
            CreateCatalogSetting("security-workplace-join-messages"),
            CreateCatalogSetting("start-disable-bing-search-results")
        };

        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("TestFeature", CatalogScope.CurrentMachine))
            .Returns(settings);

        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                { "security-workplace-join-messages", new SettingStateResult { Success = true, IsEnabled = true } },
                { "start-disable-bing-search-results", new SettingStateResult { Success = true, IsEnabled = false } }
            });

        _mockUserPreferencesService
            .Setup(u => u.GetPreference(It.IsAny<string>(), false))
            .Returns(false);

        var mockVm1 = CreateMockSettingItemViewModel("security-workplace-join-messages");
        var mockVm2 = CreateMockSettingItemViewModel("start-disable-bing-search-results");

        _mockViewModelFactory
            .SetupSequence(f => f.CreateAsync(
                It.IsAny<Setting>(),
                It.IsAny<SettingStateResult>(),
                It.IsAny<ISettingsFeatureViewModel?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<WinBuild>()))
            .ReturnsAsync(mockVm1)
            .ReturnsAsync(mockVm2);

        var result = await _sut.LoadConfiguredSettingsAsync(
            "TestFeature", "Loading...", null);

        result.Should().HaveCount(2);

        // Mode pin: both filters ON (the default here) must request the current-machine scope.
        _mockCatalogSettingsRegistry.Verify(r => r.GetByFeature("TestFeature", CatalogScope.CurrentMachine), Times.Once);
    }

    [Fact]
    public async Task LoadConfiguredSettingsAsync_SkipsSettingsWithFailedState()
    {
        var settings = new List<Setting>
        {
            CreateCatalogSetting("security-workplace-join-messages"),
            CreateCatalogSetting("BadSetting")
        };

        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("TestFeature", CatalogScope.CurrentMachine))
            .Returns(settings);

        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                { "security-workplace-join-messages", new SettingStateResult { Success = true, IsEnabled = true } },
                { "BadSetting", new SettingStateResult { Success = false, ErrorMessage = "Not found" } }
            });

        _mockUserPreferencesService
            .Setup(u => u.GetPreference(It.IsAny<string>(), false))
            .Returns(false);

        var mockVm = CreateMockSettingItemViewModel("security-workplace-join-messages");
        _mockViewModelFactory
            .Setup(f => f.CreateAsync(
                It.IsAny<Setting>(),
                It.IsAny<SettingStateResult>(),
                It.IsAny<ISettingsFeatureViewModel?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<WinBuild>()))
            .ReturnsAsync(mockVm);

        var result = await _sut.LoadConfiguredSettingsAsync(
            "TestFeature", "Loading...", null);

        result.Should().HaveCount(1);
    }

    [Fact]
    public async Task LoadConfiguredSettingsAsync_WithEmptySettings_ReturnsEmptyCollection()
    {

        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("EmptyFeature", It.IsAny<CatalogScope>()))
            .Returns(new List<Setting>());

        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>());

        _mockUserPreferencesService
            .Setup(u => u.GetPreference(It.IsAny<string>(), false))
            .Returns(false);

        var result = await _sut.LoadConfiguredSettingsAsync(
            "EmptyFeature", "Loading...", null);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task LoadConfiguredSettingsAsync_WhenFilterDisabled_LoadsTheOtherOsVersionsScope()
    {
        // STRICT filter-OFF pin: ONLY the other-OS-versions scope is set up. If the service failed to
        // thread the provider's scope through to GetByFeature, the current-machine call would return Moq's
        // empty default and the count assert below would fail - the scope threading is load-bearing.
        _mockScopeProvider.Setup(p => p.Current).Returns(new CatalogScope(true, false));

        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("TestFeature", new CatalogScope(true, false)))
            .Returns(new List<Setting> { CreateCatalogSetting("security-workplace-join-messages") });

        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                { "security-workplace-join-messages", new SettingStateResult { Success = true, IsEnabled = true } }
            });

        _mockUserPreferencesService
            .Setup(u => u.GetPreference(It.IsAny<string>(), false))
            .Returns(false);

        var mockVm = CreateMockSettingItemViewModel("security-workplace-join-messages");
        _mockViewModelFactory
            .Setup(f => f.CreateAsync(
                It.IsAny<Setting>(),
                It.IsAny<SettingStateResult>(),
                It.IsAny<ISettingsFeatureViewModel?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<WinBuild>()))
            .ReturnsAsync(mockVm);

        var result = await _sut.LoadConfiguredSettingsAsync(
            "TestFeature", "Loading...", null);

        result.Should().HaveCount(1);
        _mockCatalogSettingsRegistry.Verify(r => r.GetByFeature("TestFeature", new CatalogScope(true, false)), Times.Once);
    }

    [Fact]
    public async Task LoadConfiguredSettingsAsync_DerivesAndLocalizesCompatibilityMessage_ForOsGatedSetting()
    {
        // Filter OFF surfaces other-OS settings; a Windows-10-only setting on the mocked 26100 build derives
        // "Compatibility_Windows10Only" (AvailabilityCompatibility), which the service localizes before the
        // factory call. GetString is mocked key-verbatim (this file's convention), so the factory receives
        // the key itself.
        _mockScopeProvider.Setup(p => p.Current).Returns(new CatalogScope(true, false));
        _mockLocalization.Setup(l => l.GetString(It.IsAny<string>())).Returns((string k) => k);
        // Mirrors the stub above onto TryGetString - an unstubbed Moq answers "missing" for every key.
        _mockLocalization.MirrorTryGetString();

        var win10Only = new Setting
        {
            Id = "legacy-win10-setting",
            Display = new() { Name = TestKeys.Of("Legacy"), Description = TestKeys.Of("Windows 10 only") },
            Availability = new Availability { Builds = new[] { BuildRange.Windows10 } }
        };

        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("TestFeature", new CatalogScope(true, false)))
            .Returns(new List<Setting> { win10Only });

        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                { "legacy-win10-setting", new SettingStateResult { Success = true, IsEnabled = true } }
            });

        _mockUserPreferencesService
            .Setup(u => u.GetPreference(It.IsAny<string>(), false))
            .Returns(false);

        string? receivedCompatibilityMessage = null;
        var mockVm = CreateMockSettingItemViewModel("legacy-win10-setting");
        _mockViewModelFactory
            .Setup(f => f.CreateAsync(
                It.IsAny<Setting>(),
                It.IsAny<SettingStateResult>(),
                It.IsAny<ISettingsFeatureViewModel?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<WinBuild>()))
            .Callback<Setting, SettingStateResult, ISettingsFeatureViewModel?, string?, string?, WinBuild>(
                (_, _, _, _, compatibilityMessage, _) => receivedCompatibilityMessage = compatibilityMessage)
            .ReturnsAsync(mockVm);

        await _sut.LoadConfiguredSettingsAsync(
            "TestFeature", "Loading...", null);

        receivedCompatibilityMessage.Should().Be("Compatibility_Windows10Only");
    }

    [Fact]
    public async Task RefreshSettingStatesAsync_WithNoSettings_ReturnsEmptyDictionary()
    {
        var settings = Enumerable.Empty<SettingItemViewModel>();

        var result = await _sut.RefreshSettingStatesAsync(settings);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshSettingStatesAsync_WithSettingsHavingNoParentModule_ReturnsEmptyDictionary()
    {
        // No ParentFeatureViewModel means no owning module to re-source catalog Settings from.
        var mockVm = CreateMockSettingItemViewModel("Setting1");

        var result = await _sut.RefreshSettingStatesAsync(new[] { mockVm });

        result.Should().BeNullOrEmpty();
    }

    [Fact]
    public async Task LoadConfiguredSettingsAsync_ResolvesComboBoxForSelectionTypeSettings()
    {
        var selectionSetting = CreateCatalogSetting("region-measurement-system");

        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("TestFeature", CatalogScope.CurrentMachine))
            .Returns(new List<Setting> { selectionSetting });

        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                { "region-measurement-system", new SettingStateResult
                    { Success = true, CurrentValue = 1 } }
            });

        _mockUserPreferencesService
            .Setup(u => u.GetPreference(It.IsAny<string>(), false))
            .Returns(false);

        var mockVm = CreateMockSettingItemViewModel("region-measurement-system");
        _mockViewModelFactory
            .Setup(f => f.CreateAsync(
                It.IsAny<Setting>(),
                It.IsAny<SettingStateResult>(),
                It.IsAny<ISettingsFeatureViewModel?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<WinBuild>()))
            .ReturnsAsync(mockVm);

        await _sut.LoadConfiguredSettingsAsync(
            "TestFeature", "Loading...", null);

        // A Selection's CurrentValue comes from GetStatesAsync (its ResolveRawValuesToIndex) plus the catalog
        // detection overlay, so asserting the detection path ran is what pins combo-box resolution.
        _mockSettingStateProvider.Verify(
            d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Once);
    }

    [Fact]
    public async Task RefreshSettingStatesAsync_SelectionSettings_ResolvesComboBoxValues()
    {
        var selectionSetting = CreateCatalogSetting("SelectSetting");

        var parent = new Mock<ISettingsFeatureViewModel>();
        parent.Setup(p => p.ModuleId).Returns("TestModule");
        // Exact-arg setup doubles as the refresh-path filter-ON pin: a relaxed-scope call would return
        // Moq's empty default and the lookup below would fail.
        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("TestModule", CatalogScope.CurrentMachine))
            .Returns(new List<Setting> { selectionSetting });

        var vm = CreateMockSettingItemViewModel("SelectSetting", parent.Object);
        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                { "SelectSetting", new SettingStateResult { Success = true, CurrentValue = 1 } }
            });

        var result = await _sut.RefreshSettingStatesAsync(new[] { vm });

        // CurrentValue comes straight from GetStatesAsync (1 here), with the catalog overlay (a no-op in this
        // test) refining paired settings; no separate resolver pass may overwrite it.
        result["SelectSetting"].CurrentValue.Should().Be(1);
    }

    [Fact]
    public async Task RefreshSettingStatesAsync_WithMultipleSettings_ReturnsStatesForAll()
    {
        var toggleSetting = CreateCatalogSetting("Toggle1");
        var selectionSetting = CreateCatalogSetting("Select1");
        var numericSetting = CreateCatalogSetting("Numeric1");

        var parent = new Mock<ISettingsFeatureViewModel>();
        parent.Setup(p => p.ModuleId).Returns("TestModule");
        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("TestModule", CatalogScope.CurrentMachine))
            .Returns(new List<Setting> { toggleSetting, selectionSetting, numericSetting });

        var vms = new[]
        {
            CreateMockSettingItemViewModel("Toggle1", parent.Object),
            CreateMockSettingItemViewModel("Select1", parent.Object),
            CreateMockSettingItemViewModel("Numeric1", parent.Object)
        };

        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                { "Toggle1", new SettingStateResult { Success = true, IsEnabled = true } },
                { "Select1", new SettingStateResult { Success = true, CurrentValue = 1 } },
                { "Numeric1", new SettingStateResult { Success = true, CurrentValue = 300 } }
            });

        var result = await _sut.RefreshSettingStatesAsync(vms);

        result.Should().HaveCount(3);
        result["Toggle1"].IsEnabled.Should().BeTrue();
        result["Select1"].CurrentValue.Should().Be(1);
        result["Numeric1"].CurrentValue.Should().Be(300);
    }

    [Fact]
    public async Task RefreshSettingStatesAsync_CallsStateProviderExactlyOnce()
    {
        var setting1 = CreateCatalogSetting("S1");
        var setting2 = CreateCatalogSetting("S2");
        var setting3 = CreateCatalogSetting("S3");

        var parent = new Mock<ISettingsFeatureViewModel>();
        parent.Setup(p => p.ModuleId).Returns("TestModule");
        _mockCatalogSettingsRegistry
            .Setup(r => r.GetByFeature("TestModule", CatalogScope.CurrentMachine))
            .Returns(new List<Setting> { setting1, setting2, setting3 });

        var vms = new[]
        {
            CreateMockSettingItemViewModel("S1", parent.Object),
            CreateMockSettingItemViewModel("S2", parent.Object),
            CreateMockSettingItemViewModel("S3", parent.Object)
        };

        _mockSettingStateProvider
            .Setup(d => d.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                { "S1", new SettingStateResult { Success = true } },
                { "S2", new SettingStateResult { Success = true } },
                { "S3", new SettingStateResult { Success = true } }
            });

        await _sut.RefreshSettingStatesAsync(vms);

        _mockSettingStateProvider.Verify(
            d => d.GetStatesAsync(It.Is<IReadOnlyList<Setting>>(l => l.Count == 3)),
            Times.Once);
    }

    private static Setting CreateCatalogSetting(string id)
    {
        return new Setting { Id = id, Display = new() { Name = TestKeys.Of(id), Description = TestKeys.Of("Test") } };
    }

    // A card that survives a scope change keeps its old label unless the refresh re-derives it.
    [Fact]
    public async Task RefreshScopeDerivedStateAsync_LabelsASurvivorWhileEveryVersionIsShown_AndClearsItAfter()
    {
        _mockLocalization.Setup(l => l.GetString(It.IsAny<string>())).Returns((string k) => k);
        var vm = CreateMockSettingItemViewModel("win11-only", availability: new Availability { Builds = new[] { BuildRange.Windows11 } });

        _mockScopeProvider.Setup(p => p.Current).Returns(new CatalogScope(true, false));
        await _sut.RefreshScopeDerivedStateAsync([vm]);
        vm.StatusBannerMessage.Should().Be("Compatibility_Windows11Only");

        _mockScopeProvider.Setup(p => p.Current).Returns(CatalogScope.CurrentMachine);
        await _sut.RefreshScopeDerivedStateAsync([vm]);
        vm.HasStatusBanner.Should().BeFalse();
    }

    [Fact]
    public async Task RefreshScopeDerivedStateAsync_SurvivingRows_RefreshesDependencyWarningAndTechnicalDetails()
    {
        const string compressToId = "context-menu-compress-to";
        const string classicMenuId = "context-menu-classic";
        var expandedScope = new CatalogScope(IncludeOtherOsVersions: true, IncludeOtherHardware: false);

        var mockDependency = new Mock<ISettingDependencyService>();
        mockDependency.Setup(d => d.HasRequiresInvolvement(compressToId)).Returns(true);
        mockDependency
            .Setup(d => d.GetConflictAsync(compressToId, It.IsAny<LocKey?>(), expandedScope))
            .ReturnsAsync(new SettingDependencyConflict(classicMenuId, LocKey.Common.Enabled, IsDependentSide: true));
        mockDependency
            .Setup(d => d.GetConflictAsync(compressToId, It.IsAny<LocKey?>(), CatalogScope.CurrentMachine))
            .ReturnsAsync((SettingDependencyConflict?)null);

        _mockCatalogSettingsRegistry
            .Setup(r => r.GetById(It.IsAny<string>(), It.IsAny<CatalogScope>()))
            .Returns((string id, CatalogScope _) => SettingCatalog.Find(id));
        _mockCatalogSettingsRegistry
            .Setup(r => r.GetById(classicMenuId, CatalogScope.CurrentMachine))
            .Returns((Setting?)null);

        var vm = CreateMockSettingItemViewModel(
            compressToId,
            catalogSetting: SettingCatalog.Find(compressToId),
            isSelected: true,
            outcome: SettingDetectionOutcome.Resolved,
            dependencyService: mockDependency.Object,
            scopeProvider: _mockScopeProvider.Object,
            catalogSettingsRegistry: _mockCatalogSettingsRegistry.Object);

        _mockScopeProvider.Setup(p => p.Current).Returns(expandedScope);
        await _sut.RefreshScopeDerivedStateAsync([vm]);

        vm.HasDependencyWarning.Should().BeTrue();
        vm.TechnicalDetailMatrix!.OptionLinks.SelectMany(r => r.Chips).Select(c => c.LinkSettingId)
            .Should().Contain(classicMenuId);

        _mockScopeProvider.Setup(p => p.Current).Returns(CatalogScope.CurrentMachine);
        await _sut.RefreshScopeDerivedStateAsync([vm]);

        vm.HasDependencyWarning.Should().BeFalse();
        vm.TechnicalDetailMatrix!.OptionLinks.SelectMany(r => r.Chips).Select(c => c.LinkSettingId)
            .Should().NotContain(classicMenuId);
    }

    private static SettingItemViewModel CreateMockSettingItemViewModel(
        string settingId,
        ISettingsFeatureViewModel? parent = null,
        Availability? availability = null,
        Setting? catalogSetting = null,
        bool isSelected = false,
        SettingDetectionOutcome outcome = SettingDetectionOutcome.Custom,
        ISettingDependencyService? dependencyService = null,
        ICatalogScopeProvider? scopeProvider = null,
        ICatalogSettingsRegistry? catalogSettingsRegistry = null)
    {
        var config = new SettingItemViewModelConfig
        {
            Setting = catalogSetting ?? new Setting { Id = settingId, Display = new() { Name = TestKeys.Of(settingId), Description = TestKeys.Of("Test") }, Availability = availability ?? Availability.Everywhere },
            ParentFeatureViewModel = parent,
            SettingId = settingId,
            Name = settingId,
            Description = "Test",
            GroupName = string.Empty,
            Icon = string.Empty,
            IconPack = "Fluent",
            InputType = InputType.Toggle,
            IsSelected = isSelected,
            Outcome = outcome,
            OnText = "On",
            OffText = "Off",
            ActionButtonText = "Apply"
        };

        var mockSettingApp = new Mock<ISettingApplicationService>();
        var mockLog = new Mock<ILogService>();
        var mockDispatcher = new Mock<IDispatcherService>();
        mockDispatcher.Setup(d => d.RunOnUIThread(It.IsAny<Action>())).Callback<Action>(a => a());
        mockDispatcher.Setup(d => d.RunOnUIThread(It.IsAny<DispatcherQueuePriority>(), It.IsAny<Action>())).Callback<DispatcherQueuePriority, Action>((_, a) => a());
        var mockDialog = new Mock<IDialogService>();
        var mockLocalization = new Mock<ILocalizationService>();
        mockLocalization.Setup(l => l.GetString(It.IsAny<string>())).Returns((string k) => k);
        // Mirrors the stub above onto TryGetString - an unstubbed Moq answers "missing" for every key.
        mockLocalization.MirrorTryGetString();
        var mockUserPrefs = new Mock<IUserPreferencesService>();
        var mockRegeditLauncher = new Mock<IRegeditLauncher>();

        return new SettingItemViewModel(
            config,
            SettingWriteStrategies.Selector(
                mockSettingApp.Object, mockDialog.Object, mockLocalization.Object, mockLog.Object),
            mockLog.Object,
            mockDispatcher.Object,
            mockDialog.Object,
            mockLocalization.Object,
            mockUserPrefs.Object,
            mockRegeditLauncher.Object,
            dependencyService: dependencyService,
            scopeProvider: scopeProvider,
            catalogSettingsRegistry: catalogSettingsRegistry);
    }
}
