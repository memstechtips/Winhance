using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;
using Winhance.Core.Features.Common.Services;
using Xunit;

namespace Winhance.Core.Tests.Services;

public class SettingDependencyServiceTests
{
    private const string DependentId = "region-set-time-zone-automatically";
    private const string PrerequisiteId = "privacy-location-services";

    private readonly Mock<IApplicationModeService> _modeService = new();
    private readonly Mock<ICatalogSettingStateProvider> _stateProvider = new();
    private readonly Mock<ICatalogSettingsRegistry> _catalogRegistry = new();

    public SettingDependencyServiceTests()
    {
        _modeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Builder);
        _modeService.Setup(m => m.IsIncluded(It.IsAny<string>())).Returns(true);
        _stateProvider
            .Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>());
        _catalogRegistry
            .Setup(r => r.GetById(It.IsAny<string>(), It.IsAny<CatalogScope>()))
            .Returns((string id, CatalogScope _) => SettingCatalog.Find(id));
    }

    private Dictionary<string, SettingChoice> Draft(params SettingChoice[] edits)
    {
        var draft = edits.ToDictionary(e => e.SettingId);
        _modeService.Setup(m => m.GetBuilderEdit(It.IsAny<string>()))
            .Returns((string id) => draft.GetValueOrDefault(id));
        _modeService.Setup(m => m.RecordBuilderEdit(It.IsAny<SettingChoice>()))
            .Callback((SettingChoice edit) => draft[edit.SettingId] = edit);
        return draft;
    }

    [Theory]
    [InlineData("privacy-improve-inking-typing", "privacy-diagnostics")]
    [InlineData("theme-signin-acrylic-blur", "theme-transparency")]
    [InlineData(DependentId, PrerequisiteId)]
    public async Task Builder_RecordsPrerequisiteAndReversesItsDependent(string dependent, string prerequisite)
    {
        var draft = Draft(new SettingChoice(prerequisite, new ChoiceValue.Toggle(false)));
        var strategy = new BuilderSettingWriteStrategy(_modeService.Object, Mock.Of<ILogService>(), CreateSut());
        Task Write(string id, bool on) => strategy.WriteAsync(new SettingWriteRequest
        {
            SystemRequest = new ApplySettingRequest { SettingId = id, Enable = on },
            AuthoredEdit = new SettingChoice(id, new ChoiceValue.Toggle(on)),
            Description = id,
            Build = new WinBuild(26200)
        }, Mock.Of<ISettingWriteProgress>());

        await Write(dependent, true);
        draft[prerequisite].Value.Should().Be(new ChoiceValue.Toggle(true));
        await Write(prerequisite, false);
        draft[dependent].Value.Should().Be(new ChoiceValue.Toggle(false));
    }

    [Fact]
    public async Task Builder_IncludesAnExcludedPrerequisiteEvenWhenItsValueWasAlreadyCorrect()
    {
        var edit = new SettingChoice(DependentId, new ChoiceValue.Toggle(true));
        var draft = Draft(edit, new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(true)));
        bool included = false;
        _modeService.Setup(m => m.IsIncluded(PrerequisiteId)).Returns(() => included);
        _modeService.Setup(m => m.SetIncluded(PrerequisiteId, true)).Callback(() => included = true);

        await CreateSut().RecordRelatedEditsAsync(edit, default, default);

        included.Should().BeTrue();
        draft[PrerequisiteId].Value.Should().Be(new ChoiceValue.Toggle(true));
    }

    [Fact]
    public async Task Builder_RespectsTargetScopeAndSkipsUnavailablePrerequisites()
    {
        var scope = new CatalogScope(false, true, TargetBuild: new WinBuild(19045));
        var edit = new SettingChoice(DependentId, new ChoiceValue.Toggle(true));
        var draft = Draft(edit);
        _catalogRegistry.Setup(r => r.GetById(PrerequisiteId, scope)).Returns((Setting?)null);

        await CreateSut().RecordRelatedEditsAsync(edit, scope, default);

        draft.Should().NotContainKey(PrerequisiteId);
    }

    [Fact]
    public async Task Builder_UsesLiveSeedForUneditedDependentsButIgnoresALateResultAfterExit()
    {
        var edit = new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(false));
        var draft = Draft(edit);
        var detection = new TaskCompletionSource<Dictionary<string, SettingStateResult>>();
        _stateProvider.Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>())).Returns(detection.Task);

        var task = CreateSut().RecordRelatedEditsAsync(edit, default, default);
        _modeService.SetupGet(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        detection.SetResult(new() { [DependentId] = new SettingStateResult { Success = true, IsEnabled = true } });
        await task;

        draft.Should().NotContainKey(DependentId);
        _stateProvider.Verify(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Once);
    }

    [Fact]
    public async Task Review_PendingChoicesTakePrecedenceOverLiveStateForBothBanners()
    {
        _modeService.SetupGet(m => m.CurrentMode).Returns(WinhanceMode.ConfigReview);
        _modeService.Setup(m => m.PendingReviewItem(DependentId)).Returns(new ConfigurationItem { Id = DependentId, IsSelected = true });
        _modeService.Setup(m => m.PendingReviewItem(PrerequisiteId)).Returns(new ConfigurationItem { Id = PrerequisiteId, IsSelected = true });

        var sut = CreateSut();
        (await sut.GetConflictAsync(DependentId, LocKey.Common.Disabled)).Should().BeNull();
        (await sut.GetConflictAsync(PrerequisiteId, LocKey.Common.Disabled)).Should().BeNull();
        _stateProvider.Verify(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Never);
    }

    [Theory]
    [InlineData("privacy-improve-inking-typing", "privacy-diagnostics", true)]
    [InlineData("theme-signin-acrylic-blur", "theme-transparency", true)]
    [InlineData("power-fast-startup", "power-hibernation-enable", false)]
    public void Import_ExplicitOffWinsButDormantChildValuesArePreserved(string dependent, string prerequisite, bool active)
    {
        var requested = new ConfigurationItem { Id = dependent, IsSelected = true };
        var off = new ConfigurationItem { Id = prerequisite, IsSelected = false };
        var config = new WinhanceConfigFile();
        var group = dependent.StartsWith("theme-", StringComparison.Ordinal) ? config.Customize : config.Optimize;
        group.IsIncluded = true;
        group.Features = new Dictionary<string, ConfigSection>
        {
            [SettingCatalog.FeatureById[dependent]] = new() { IsIncluded = true, Items = [requested, off] },
        };

        ConfigRequirements.Reconcile(config, _catalogRegistry.Object, new WinBuild(26200)).Should().Be(active);

        off.IsSelected.Should().BeFalse();
        requested.IsSelected.Should().Be(!active);
        ConfigRequirements.Reconcile(config, _catalogRegistry.Object, new WinBuild(26200)).Should().BeFalse();
    }

    [Fact]
    public async Task Builder_ChangingOneThemeFacetReplacesTheStaleMasterPresetWithMixedState()
    {
        var edit = new SettingChoice("theme-mode-apps", new ChoiceValue.Toggle(true));
        var draft = Draft(edit, new SettingChoice("theme-mode-system", new ChoiceValue.Toggle(false)),
            new SettingChoice("theme-mode-windows", new ChoiceValue.Option(1)));

        await CreateSut().RecordRelatedEditsAsync(edit, default, new WinBuild(26200));

        draft["theme-mode-windows"].Value.Should().Be(new ChoiceValue.Option(2));
        draft["theme-mode-system"].Value.Should().Be(new ChoiceValue.Toggle(false));
    }

    private SettingDependencyService CreateSut() => new(_modeService.Object, _stateProvider.Object, _catalogRegistry.Object);

    [Fact]
    public async Task GetConflictAsync_WhenDependentEnabledAndPrerequisiteDisabledInBuilderMode_ReturnsConflictOnBothSides()
    {
        _modeService.Setup(m => m.GetBuilderEdit(DependentId))
            .Returns(new SettingChoice(DependentId, new ChoiceValue.Toggle(true)));
        _modeService.Setup(m => m.GetBuilderEdit(PrerequisiteId))
            .Returns(new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(false)));

        var sut = CreateSut();

        var dependentConflict = await sut.GetConflictAsync(DependentId);
        dependentConflict.Should().Be(new SettingDependencyConflict(PrerequisiteId, LocKey.Common.Enabled, IsDependentSide: true));

        var prerequisiteConflict = await sut.GetConflictAsync(PrerequisiteId);
        prerequisiteConflict.Should().Be(new SettingDependencyConflict(DependentId, LocKey.Common.Enabled, IsDependentSide: false));
    }

    [Fact]
    public async Task GetConflictAsync_WhenBothEnabledInBuilderMode_ReturnsNullOnBothSides()
    {
        _modeService.Setup(m => m.GetBuilderEdit(DependentId))
            .Returns(new SettingChoice(DependentId, new ChoiceValue.Toggle(true)));
        _modeService.Setup(m => m.GetBuilderEdit(PrerequisiteId))
            .Returns(new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(true)));

        var sut = CreateSut();

        (await sut.GetConflictAsync(DependentId)).Should().BeNull();
        (await sut.GetConflictAsync(PrerequisiteId)).Should().BeNull();
    }

    [Fact]
    public async Task GetConflictAsync_WhenDependentDisabledInBuilderMode_ReturnsNullOnBothSides()
    {
        _modeService.Setup(m => m.GetBuilderEdit(DependentId))
            .Returns(new SettingChoice(DependentId, new ChoiceValue.Toggle(false)));
        _modeService.Setup(m => m.GetBuilderEdit(PrerequisiteId))
            .Returns(new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(false)));

        var sut = CreateSut();

        (await sut.GetConflictAsync(DependentId)).Should().BeNull();
        (await sut.GetConflictAsync(PrerequisiteId)).Should().BeNull();
    }

    [Fact]
    public async Task GetConflictAsync_WhenEitherSettingExcludedInBuilderMode_ReturnsNullOnBothSides()
    {
        _modeService.Setup(m => m.GetBuilderEdit(DependentId))
            .Returns(new SettingChoice(DependentId, new ChoiceValue.Toggle(true)));
        _modeService.Setup(m => m.GetBuilderEdit(PrerequisiteId))
            .Returns(new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(false)));
        _modeService.Setup(m => m.IsIncluded(PrerequisiteId)).Returns(false);

        var sut = CreateSut();

        (await sut.GetConflictAsync(DependentId)).Should().BeNull();
        (await sut.GetConflictAsync(PrerequisiteId)).Should().BeNull();
    }

    [Fact]
    public async Task GetConflictAsync_InNormalMode_UsesLiveDetectedState()
    {
        _modeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _stateProvider
            .Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync((IReadOnlyList<Setting> settings) => settings.ToDictionary(
                s => s.Id,
                s => new SettingStateResult
                {
                    Success = true,
                    Outcome = SettingDetectionOutcome.Resolved,
                    IsEnabled = s.Id == DependentId,
                }));

        var sut = CreateSut();

        var dependentConflict = await sut.GetConflictAsync(DependentId);
        dependentConflict.Should().Be(new SettingDependencyConflict(PrerequisiteId, LocKey.Common.Enabled, IsDependentSide: true));

        var prerequisiteConflict = await sut.GetConflictAsync(PrerequisiteId);
        prerequisiteConflict.Should().Be(new SettingDependencyConflict(DependentId, LocKey.Common.Enabled, IsDependentSide: false));
    }

    [Fact]
    public void HasRequiresInvolvement_And_AreRelated_ReflectCatalogLinks()
    {
        var sut = CreateSut();

        sut.HasRequiresInvolvement(DependentId).Should().BeTrue();
        sut.HasRequiresInvolvement(PrerequisiteId).Should().BeTrue();
        sut.AreRelated(DependentId, PrerequisiteId).Should().BeTrue();
        sut.AreRelated(PrerequisiteId, DependentId).Should().BeTrue();
        sut.AreRelated(DependentId, "sound-startup").Should().BeFalse();
    }

    [Fact]
    public async Task GetConflictAsync_InBuilderMode_PrefersRecordedBuilderEditOverStaleKnownState()
    {
        _modeService.Setup(m => m.GetBuilderEdit(DependentId))
            .Returns(new SettingChoice(DependentId, new ChoiceValue.Toggle(true)));
        _modeService.Setup(m => m.GetBuilderEdit(PrerequisiteId))
            .Returns(new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(false)));
        var sut = CreateSut();

        // BuilderStateChanged fires inside RecordBuilderEdit before the ViewModel flips IsSelected.
        var conflict = await sut.GetConflictAsync(DependentId, knownState: LocKey.Common.Disabled);

        conflict.Should().Be(new SettingDependencyConflict(PrerequisiteId, LocKey.Common.Enabled, IsDependentSide: true));
    }

    [Theory]
    [InlineData(WinhanceMode.Normal)]
    [InlineData(WinhanceMode.Builder)]
    public async Task GetConflictAsync_WhenImproveInkingAndDiagnosticsAreBothOff_ReturnsNullOnBothSides(WinhanceMode mode)
    {
        const string inkingId = "privacy-improve-inking-typing";
        const string diagnosticsId = "privacy-diagnostics";

        _modeService.Setup(m => m.CurrentMode).Returns(mode);
        if (mode == WinhanceMode.Builder)
        {
            _modeService.Setup(m => m.GetBuilderEdit(inkingId))
                .Returns(new SettingChoice(inkingId, new ChoiceValue.Toggle(false)));
            _modeService.Setup(m => m.GetBuilderEdit(diagnosticsId))
                .Returns(new SettingChoice(diagnosticsId, new ChoiceValue.Toggle(false)));
        }
        else
        {
            _stateProvider
                .Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
                .ReturnsAsync((IReadOnlyList<Setting> settings) => settings.ToDictionary(
                    s => s.Id,
                    _ => new SettingStateResult
                    {
                        Success = true,
                        Outcome = SettingDetectionOutcome.Resolved,
                        IsEnabled = false,
                    }));
        }

        var sut = CreateSut();

        (await sut.GetConflictAsync(inkingId, LocKey.Common.Disabled)).Should().BeNull();
        (await sut.GetConflictAsync(diagnosticsId, LocKey.Common.Disabled)).Should().BeNull();
    }

    [Fact]
    public async Task GetConflictAsync_WhenImproveInkingEnabledAndDiagnosticsOff_ReturnsConflictOnBothSides()
    {
        const string inkingId = "privacy-improve-inking-typing";
        const string diagnosticsId = "privacy-diagnostics";

        _modeService.Setup(m => m.GetBuilderEdit(inkingId))
            .Returns(new SettingChoice(inkingId, new ChoiceValue.Toggle(true)));
        _modeService.Setup(m => m.GetBuilderEdit(diagnosticsId))
            .Returns(new SettingChoice(diagnosticsId, new ChoiceValue.Toggle(false)));

        var sut = CreateSut();

        (await sut.GetConflictAsync(inkingId))
            .Should().Be(new SettingDependencyConflict(diagnosticsId, LocKey.Common.Enabled, IsDependentSide: true));
        (await sut.GetConflictAsync(diagnosticsId))
            .Should().Be(new SettingDependencyConflict(inkingId, LocKey.Common.Enabled, IsDependentSide: false));
    }

    [Fact]
    public async Task GetConflictAsync_WhenDependentIsOutsideScope_ReturnsNullWithoutDetecting_AndAppearsWhenScopeExpands()
    {
        const string transparencyId = "theme-transparency";
        const string taskbarTransparentId = "taskbar-transparent";
        var allVersionsScope = new CatalogScope(IncludeOtherOsVersions: true, IncludeOtherHardware: false);

        _modeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _catalogRegistry
            .Setup(r => r.GetById("theme-signin-acrylic-blur", It.IsAny<CatalogScope>()))
            .Returns((Setting?)null);
        _catalogRegistry
            .Setup(r => r.GetById(taskbarTransparentId, CatalogScope.CurrentMachine))
            .Returns((Setting?)null);
        _stateProvider
            .Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync((IReadOnlyList<Setting> settings) => settings.ToDictionary(
                s => s.Id,
                s => new SettingStateResult
                {
                    Success = true,
                    Outcome = SettingDetectionOutcome.Resolved,
                    IsEnabled = s.Id != transparencyId,
                    CurrentValue = s.Id == taskbarTransparentId ? 1 : null,
                }));

        var sut = CreateSut();

        (await sut.GetConflictAsync(transparencyId, LocKey.Common.Disabled, CatalogScope.CurrentMachine))
            .Should().BeNull();
        _stateProvider.Verify(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Never);

        (await sut.GetConflictAsync(transparencyId, LocKey.Common.Disabled, allVersionsScope))
            .Should().Be(new SettingDependencyConflict(taskbarTransparentId, LocKey.Common.Enabled, IsDependentSide: false));
        (await sut.GetConflictAsync(taskbarTransparentId, LocKey.Setting.TaskbarTransparent.Option1, allVersionsScope))
            .Should().Be(new SettingDependencyConflict(transparencyId, LocKey.Common.Enabled, IsDependentSide: true));
    }

    [Fact]
    public async Task GetConflictAsync_WhenOnlyNestedChildrenRemain_SkipsDetection()
    {
        const string repairMenuId = "context-menu-repair-menu";
        const string classicMenuId = "context-menu-classic";

        _modeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _catalogRegistry
            .Setup(r => r.GetById(classicMenuId, CatalogScope.CurrentMachine))
            .Returns((Setting?)null);

        var sut = CreateSut();

        (await sut.GetConflictAsync(repairMenuId, LocKey.Common.Enabled, CatalogScope.CurrentMachine))
            .Should().BeNull();
        _stateProvider.Verify(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Never);
    }

    [Fact]
    public async Task GetConflictAsync_WhenOnlyPrerequisiteIsOutsideScope_ReturnsNullWithoutDetecting()
    {
        const string spotlightId = "privacy-rotating-lock-screen";
        const string recommendedSectionId = "start-recommended-section";

        _modeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _catalogRegistry
            .Setup(r => r.GetById(recommendedSectionId, CatalogScope.CurrentMachine))
            .Returns((Setting?)null);

        var sut = CreateSut();

        (await sut.GetConflictAsync(spotlightId, LocKey.Common.Enabled, CatalogScope.CurrentMachine))
            .Should().BeNull();
        _stateProvider.Verify(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Never);
    }

    [Theory]
    [InlineData(WinhanceMode.Normal)]
    [InlineData(WinhanceMode.Builder)]
    public async Task GetConflictAsync_WhenHybridSleepIsOnAndHibernationIsOff_SuppressesBothBanners(WinhanceMode mode)
    {
        const string child = "power-hybrid-sleep";
        const string parent = "power-hibernation-enable";
        _modeService.Setup(m => m.CurrentMode).Returns(mode);
        _stateProvider.Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync(new Dictionary<string, SettingStateResult>
            {
                [child] = new() { Success = true, Outcome = SettingDetectionOutcome.Resolved, CurrentValue = 1 },
                [parent] = new() { Success = true, Outcome = SettingDetectionOutcome.Resolved, IsEnabled = false },
            });

        var sut = CreateSut();

        (await sut.GetConflictAsync(child, LocKey.Template.OnOffOption1)).Should().BeNull();
        (await sut.GetConflictAsync(parent, LocKey.Common.Disabled)).Should().BeNull();
        sut.AreRelated(child, parent).Should().BeFalse();
        _stateProvider.Verify(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetConflictAsync_WhenChildAlsoRequiresAnotherCard_OnlyWarnsForThatCard(bool classicEnabled)
    {
        const string child = "context-menu-sfc";
        const string parent = "context-menu-repair-menu";
        const string other = "context-menu-classic";
        _modeService.Setup(m => m.GetBuilderEdit(child)).Returns(new SettingChoice(child, new ChoiceValue.Toggle(true)));
        _modeService.Setup(m => m.GetBuilderEdit(parent)).Returns(new SettingChoice(parent, new ChoiceValue.Toggle(false)));
        _modeService.Setup(m => m.GetBuilderEdit(other)).Returns(new SettingChoice(other, new ChoiceValue.Toggle(classicEnabled)));

        var sut = CreateSut();

        (await sut.GetConflictAsync(parent)).Should().BeNull();
        var conflict = await sut.GetConflictAsync(child);
        if (classicEnabled)
            conflict.Should().BeNull();
        else
            conflict.Should().Be(new SettingDependencyConflict(other, LocKey.Common.Enabled, IsDependentSide: true));
    }

    [Fact]
    public async Task GetConflictAsync_WhenHardwareDependentIsOutsideScope_ReturnsNull()
    {
        const string batteryReportId = "context-menu-battery-report";
        const string classicMenuId = "context-menu-classic";

        _modeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _catalogRegistry
            .Setup(r => r.GetById(batteryReportId, CatalogScope.CurrentMachine))
            .Returns((Setting?)null);
        _stateProvider
            .Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync((IReadOnlyList<Setting> settings) => settings.ToDictionary(
                s => s.Id,
                s => new SettingStateResult
                {
                    Success = true,
                    Outcome = SettingDetectionOutcome.Resolved,
                    IsEnabled = s.Id == batteryReportId,
                }));

        var sut = CreateSut();

        (await sut.GetConflictAsync(classicMenuId, LocKey.Common.Disabled, CatalogScope.CurrentMachine))
            .Should().BeNull();
        _stateProvider.Verify(
            p => p.GetStatesAsync(It.Is<IReadOnlyList<Setting>>(batch => batch.All(s => s.Id != batteryReportId))),
            Times.Once);
    }

    [Fact]
    public async Task GetConflictAsync_WhenSelfIsOutsideScope_ReturnsNullWithoutDetecting()
    {
        const string taskbarTransparentId = "taskbar-transparent";

        _modeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _catalogRegistry
            .Setup(r => r.GetById(taskbarTransparentId, CatalogScope.CurrentMachine))
            .Returns((Setting?)null);

        var sut = CreateSut();

        (await sut.GetConflictAsync(taskbarTransparentId, LocKey.Setting.TaskbarTransparent.Option1, CatalogScope.CurrentMachine))
            .Should().BeNull();
        _stateProvider.Verify(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Never);
    }
}
