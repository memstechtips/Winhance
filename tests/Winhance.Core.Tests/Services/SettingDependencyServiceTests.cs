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
    public async Task WriteAsync_BuilderDependency_RecordsPrerequisiteAndReversesDependent(string dependent, string prerequisite)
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

    private static SettingChoice Choice(Setting setting, LocKey label) =>
        new(setting.Id, SettingDependencyService.ChoiceFor(setting, label)
            ?? throw new InvalidOperationException($"No authored value for {setting.Id} / {label}"));

    [Fact]
    public async Task Catalog_EveryForwardLinkAndControlledChoice_SurvivesBuilderAndFileMapping()
    {
        var draft = Draft();
        var sut = CreateSut();
        var build = new WinBuild(26300);
        foreach (var setting in SettingCatalog.All)
        foreach (var state in setting.States.Where(s => s.Links.Count > 0 || s.Controls?.Count > 0))
        {
            draft.Clear();
            var edit = Choice(setting, state.Label);
            draft[setting.Id] = edit;
            await sut.RecordRelatedEditsAsync(edit, default, build);

            var expected = state.Links.Select(l => (Id: l.OtherId, Label: l.RequiredState))
                .Concat(state.Controls?.Select(kv => (Id: kv.Key, Label: kv.Value)) ?? []);
            var plan = RelationshipPlan.For(setting, state.Label, _ => true);
            var actions = plan.Resolve(_ => null, build).ToDictionary(a => a.SettingId);
            foreach (var (id, label) in expected)
            {
                var target = SettingCatalog.ById[id];
                Assert.Equal(label, actions[id].StateLabel);
                var item = new ConfigurationItem { Id = id };
                ConfigFileMapper.WriteValue(item, target, draft[id].Value);
                Assert.Equal(label, ConfigRequirements.LabelOf(target, item));
            }
            foreach (var link in state.Links.Where(l => l.Kind == LinkKind.Enables))
                Assert.True(actions[link.OtherId].Force);

            // A controlled child can itself need a setting on a different page.
            foreach (var (id, label) in expected)
            foreach (var link in SettingCatalog.ById[id].States.Single(s => s.Label == label).Links
                         .Where(l => l.Kind == LinkKind.Requires))
                Assert.Equal(Choice(SettingCatalog.ById[link.OtherId], link.RequiredState), draft[link.OtherId]);
        }
    }

    [Fact]
    public async Task Catalog_EveryRequirement_IsResolvedInReviewAndHonorsItsReversePolicyInBuilder()
    {
        var draft = Draft();
        var sut = CreateSut();
        var build = new WinBuild(26300);
        _catalogRegistry.Setup(r => r.GetFeatureIdForSetting(It.IsAny<string>()))
            .Returns((string id) => SettingCatalog.FeatureById[id]);

        foreach (var setting in SettingCatalog.All)
        foreach (var state in setting.States)
        foreach (var link in state.Links.Where(l => l.Kind == LinkKind.Requires))
        {
            var edit = Choice(setting, state.Label);
            var prerequisite = SettingCatalog.ById[link.OtherId];
            var file = ConfigFileMapper.ToFile(new SelectionSet([edit], [], []), SettingCatalog.ByFeature);
            Assert.True(ConfigRequirements.Reconcile(file, _catalogRegistry.Object, build), setting.Id);
            var added = file.SettingSections().SelectMany(s => s.Items).Single(i => i.Id == prerequisite.Id);
            Assert.Equal(link.RequiredState, ConfigRequirements.LabelOf(prerequisite, added));
            Assert.False(ConfigRequirements.Reconcile(file, _catalogRegistry.Object, build), setting.Id);

            foreach (var other in prerequisite.States.Where(s => !s.IsDetectOnly && s.Label != link.RequiredState))
            {
                draft.Clear();
                draft[setting.Id] = edit;
                var change = Choice(prerequisite, other.Label);
                draft[prerequisite.Id] = change;
                await sut.RecordRelatedEditsAsync(change, default, build);

                var actual = SettingDependencyService.ResolveChoiceLabel(setting, draft[setting.Id].Value);
                if (!link.ReverseCascade)
                    Assert.Equal(state.Label, actual);
                else
                {
                    var fallback = setting.States.Single(s => s.Label == actual);
                    Assert.False(fallback.IsDetectOnly, setting.Id);
                    Assert.DoesNotContain(fallback.Links, l => l.Kind == LinkKind.Requires
                        && l.OtherId == prerequisite.Id && l.RequiredState != other.Label);
                }
            }
        }
    }

    [Fact]
    public async Task Builder_HidingRecommendationsAfterAllowingAds_ChangesTheMasterToCustom()
    {
        const string master = "privacy-ads-promotional-master";
        const string recommendations = "start-recommended-section";
        var allow = new SettingChoice(master, new ChoiceValue.Option(0));
        var draft = Draft(allow);
        var service = CreateSut();
        var build = new WinBuild(26300);
        await service.RecordRelatedEditsAsync(allow, default, build);
        draft[recommendations].Value.Should().Be(new ChoiceValue.Option(0));

        var hide = new SettingChoice(recommendations, new ChoiceValue.Option(1));
        draft[recommendations] = hide;
        await service.RecordRelatedEditsAsync(hide, default, build);

        draft["privacy-rotating-lock-screen"].Value.Should().Be(new ChoiceValue.Toggle(false));
        draft["privacy-settings-content"].Value.Should().Be(new ChoiceValue.Toggle(false));
        draft["privacy-subscribed-content"].Value.Should().Be(new ChoiceValue.Toggle(true));
        draft[master].Value.Should().Be(new ChoiceValue.Option(2));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task PrepareImportAsync_PartialLockScreenFile_RespectsLiveNotificationGate(bool forward, bool pushEnabled)
    {
        const string push = "windows-pushnotifications";
        const string toast = "notifications-toast-above-lock";
        const string screen = "privacy-lock-screen";
        var requested = new SettingChoice(forward ? toast : screen, new ChoiceValue.Toggle(forward));
        var file = ConfigFileMapper.ToFile(new SelectionSet([requested], [], []), SettingCatalog.ByFeature);
        _catalogRegistry.Setup(r => r.GetFeatureIdForSetting(It.IsAny<string>()))
            .Returns((string id) => SettingCatalog.FeatureById[id]);
        _stateProvider.Setup(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()))
            .ReturnsAsync((IReadOnlyList<Setting> settings) => settings.ToDictionary(s => s.Id, s => new SettingStateResult
            {
                Success = true,
                IsEnabled = s.Id switch { push => pushEnabled, toast => true, screen => !forward, _ => false },
            }));

        var changed = await ConfigRequirements.PrepareImportAsync(file, _catalogRegistry.Object,
            new WinBuild(26300), _stateProvider.Object, hasBattery: false);

        changed.Should().Be(pushEnabled);
        var items = file.SettingSections().SelectMany(s => s.Items).ToList();
        items.Should().HaveCount(pushEnabled ? 2 : 1);
        if (pushEnabled)
            items.Single(i => i.Id == (forward ? screen : toast)).IsSelected.Should().Be(forward);
    }

    [Fact]
    public async Task Builder_ExcludedPromotionalChildren_DoNotChangeStartRecommendations()
    {
        var edit = new SettingChoice("privacy-ads-promotional-master", new ChoiceValue.Option(0));
        var draft = Draft(edit);
        _modeService.Setup(m => m.IsIncluded("privacy-rotating-lock-screen")).Returns(false);
        _modeService.Setup(m => m.IsIncluded("privacy-settings-content")).Returns(false);

        await CreateSut().RecordRelatedEditsAsync(edit, default, new WinBuild(26300));

        Assert.DoesNotContain("start-recommended-section", draft.Keys);
    }

    [Fact]
    public async Task RecordRelatedEditsAsync_ExcludedPrerequisiteWithCorrectValue_IncludesPrerequisite()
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
    public async Task RecordRelatedEditsAsync_PrerequisiteOutsideTargetScope_SkipsPrerequisite()
    {
        var scope = new CatalogScope(false, true, TargetBuild: new WinBuild(19045));
        var edit = new SettingChoice(DependentId, new ChoiceValue.Toggle(true));
        var draft = Draft(edit);
        _catalogRegistry.Setup(r => r.GetById(PrerequisiteId, scope)).Returns((Setting?)null);

        await CreateSut().RecordRelatedEditsAsync(edit, scope, default);

        draft.Should().NotContainKey(PrerequisiteId);
    }

    [Fact]
    public async Task RecordRelatedEditsAsync_BuilderExitedBeforeLiveSeedArrives_IgnoresLateResult()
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
    public async Task GetConflictAsync_PendingReviewChoices_OverrideLiveStateForBothBanners()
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
    public void Reconcile_ExplicitlyDisabledPrerequisite_DisablesActiveDependentsAndPreservesDormantValues(string dependent, string prerequisite, bool active)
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
    public async Task RecordRelatedEditsAsync_OneThemeFacetChanged_SetsMasterPresetToMixed()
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
    public async Task GetConflictAsync_WhenChildAlsoRequiresAnotherCard_OnlyWarnsForThatCard(bool lockScreenEnabled)
    {
        const string child = "notifications-toast-above-lock";
        const string parent = "windows-pushnotifications";
        const string other = "privacy-lock-screen";
        _modeService.Setup(m => m.GetBuilderEdit(child)).Returns(new SettingChoice(child, new ChoiceValue.Toggle(true)));
        _modeService.Setup(m => m.GetBuilderEdit(parent)).Returns(new SettingChoice(parent, new ChoiceValue.Toggle(false)));
        _modeService.Setup(m => m.GetBuilderEdit(other)).Returns(new SettingChoice(other, new ChoiceValue.Toggle(lockScreenEnabled)));

        var sut = CreateSut();

        (await sut.GetConflictAsync(parent)).Should().BeNull();
        var conflict = await sut.GetConflictAsync(child);
        if (lockScreenEnabled)
            conflict.Should().BeNull();
        else
            conflict.Should().Be(new SettingDependencyConflict(other, LocKey.Common.Enabled, IsDependentSide: true));
    }

    [Fact]
    public async Task GetConflictAsync_WhenDependentIsOutsideScope_ReturnsNull()
    {
        const string compressToId = "context-menu-compress-to";
        const string classicMenuId = "context-menu-classic";

        _modeService.Setup(m => m.CurrentMode).Returns(WinhanceMode.Normal);
        _catalogRegistry
            .Setup(r => r.GetById(compressToId, CatalogScope.CurrentMachine))
            .Returns((Setting?)null);

        var sut = CreateSut();

        (await sut.GetConflictAsync(classicMenuId, LocKey.Common.Disabled, CatalogScope.CurrentMachine))
            .Should().BeNull();
        _stateProvider.Verify(p => p.GetStatesAsync(It.IsAny<IReadOnlyList<Setting>>()), Times.Never);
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
