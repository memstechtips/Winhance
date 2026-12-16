using FluentAssertions;
using Microsoft.UI.Dispatching;
using Moq;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Events;
using Winhance.Core.Features.Common.Events.Settings;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;
using Winhance.TestSupport;
using Winhance.UI.Features.Common.Helpers;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Models;
using Winhance.UI.Features.Optimize.ViewModels;
using Winhance.UI.Tests.Helpers;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class SettingItemViewModelDependencyTests
{
    private const string DependentId = "region-set-time-zone-automatically";
    private const string PrerequisiteId = "privacy-location-services";

    private readonly Mock<ILogService> _log = new();
    private readonly Mock<IDispatcherService> _dispatcher = new();
    private readonly Mock<IDialogService> _dialog = new();
    private readonly Mock<ILocalizationService> _localization = new();
    private readonly Mock<IApplicationModeService> _mode = new();
    private readonly Mock<ISettingDependencyService> _dependency = new();
    private readonly Mock<IEventBus> _eventBus = new();
    private readonly Mock<ICatalogScopeProvider> _scopeProvider = new();
    private readonly Mock<ICatalogSettingsRegistry> _catalogRegistry = new();

    public SettingItemViewModelDependencyTests()
    {
        _dispatcher.Inline(withEnqueue: false);
        _localization.PassThrough();
        _mode.Setup(m => m.CurrentMode).Returns(WinhanceMode.Builder);
        _mode.Setup(m => m.IsIncluded(It.IsAny<string>())).Returns(true);
        _dependency.Setup(d => d.HasRequiresInvolvement(DependentId)).Returns(true);
        _dependency.Setup(d => d.HasRequiresInvolvement(PrerequisiteId)).Returns(true);
        _dependency.Setup(d => d.AreRelated(DependentId, PrerequisiteId)).Returns(true);
        _dependency.Setup(d => d.AreRelated(PrerequisiteId, DependentId)).Returns(true);
        _eventBus.Setup(e => e.Subscribe(It.IsAny<Action<SettingAppliedEvent>>()))
            .Returns(new Mock<ISubscriptionToken>().Object);
        _scopeProvider.Setup(p => p.Current).Returns(CatalogScope.CurrentMachine);
        _catalogRegistry
            .Setup(r => r.GetById(It.IsAny<string>(), It.IsAny<CatalogScope>()))
            .Returns((string id, CatalogScope _) => SettingCatalog.Find(id));
    }

    private SettingItemViewModel CreateCard(
        string settingId,
        bool isSelected,
        ICatalogScopeProvider? scopeProvider = null,
        ICatalogSettingsRegistry? catalogRegistry = null)
    {
        var setting = SettingCatalog.Find(settingId)!;
        var config = new SettingItemViewModelConfig
        {
            Setting = setting,
            SettingId = setting.Id,
            Name = setting.Id,
            Description = setting.Id,
            GroupName = "Group",
            InputType = InputType.Toggle,
            IsSelected = isSelected,
            Outcome = SettingDetectionOutcome.Resolved,
        };

        return new SettingItemViewModel(
            config,
            SettingWriteStrategies.Selector(
                new Mock<ISettingApplicationService>().Object,
                _dialog.Object,
                _localization.Object,
                _log.Object,
                _mode.Object),
            _log.Object,
            _dispatcher.Object,
            _dialog.Object,
            _localization.Object,
            applicationModeService: _mode.Object,
            dependencyService: _dependency.Object,
            eventBus: _eventBus.Object,
            scopeProvider: scopeProvider,
            catalogSettingsRegistry: catalogRegistry);
    }

    [Fact]
    public async Task RefreshDependencyWarningAsync_WhenDependentConflictDetected_SetsInlineLinkAndNavigates()
    {
        _localization.Setup(l => l.GetString("Setting_Dependency_Requires"))
            .Returns("{0} must be {1} for this setting to work.");
        _localization.Setup(l => l.GetString("Setting_privacy-location-services_Name"))
            .Returns("Location Services");
        _localization.Setup(l => l.GetString("Common_Enabled"))
            .Returns("Enabled");
        _localization.MirrorTryGetString();

        _dependency.Setup(d => d.GetConflictAsync(DependentId, It.IsAny<LocKey?>(), It.IsAny<CatalogScope>()))
            .ReturnsAsync(new SettingDependencyConflict(PrerequisiteId, LocKey.Common.Enabled, IsDependentSide: true));

        var vm = CreateCard(DependentId, isSelected: true);

        await vm.RefreshDependencyWarningAsync();

        vm.HasDependencyWarning.Should().BeTrue();
        vm.DependencyWarning.Should().NotBeNull();
        vm.DependencyWarning!.Before.Should().BeEmpty();
        vm.DependencyWarning.Link.Should().Be("Location Services");
        vm.DependencyWarning.After.Should().Be(" must be Enabled for this setting to work.");
        vm.DependencyWarning.PlainText.Should().Be("Location Services must be Enabled for this setting to work.");
        vm.DependencyWarning.OnClick.Should().NotBeNull();

        vm.DependencyWarning.OnClick!.Invoke();

        _eventBus.Verify(e => e.Publish(It.Is<SettingLinkRequestedEvent>(
            evt => evt.SettingId == PrerequisiteId && evt.SettingName == "Location Services")), Times.Once);
    }

    [Fact]
    public async Task RefreshDependencyWarningAsync_WhenPrerequisiteConflictDetected_SetsInlineLinkAndNavigates()
    {
        _dependency.Setup(d => d.GetConflictAsync(PrerequisiteId, It.IsAny<LocKey?>(), It.IsAny<CatalogScope>()))
            .ReturnsAsync(new SettingDependencyConflict(DependentId, LocKey.Common.Enabled, IsDependentSide: false));

        var vm = CreateCard(PrerequisiteId, isSelected: false);

        await vm.RefreshDependencyWarningAsync();

        vm.HasDependencyWarning.Should().BeTrue();
        vm.DependencyWarning.Should().NotBeNull();
        vm.DependencyWarning!.OnClick.Should().NotBeNull();

        vm.DependencyWarning.OnClick!.Invoke();

        _eventBus.Verify(e => e.Publish(It.Is<SettingLinkRequestedEvent>(
            evt => evt.SettingId == DependentId && !string.IsNullOrEmpty(evt.SettingName))), Times.Once);
    }

    [Fact]
    public async Task RefreshDependencyWarningAsync_WhenConflictCleared_ClearsBanner()
    {
        _dependency.SetupSequence(d => d.GetConflictAsync(DependentId, It.IsAny<LocKey?>(), It.IsAny<CatalogScope>()))
            .ReturnsAsync(new SettingDependencyConflict(PrerequisiteId, LocKey.Common.Enabled, IsDependentSide: true))
            .ReturnsAsync((SettingDependencyConflict?)null);

        var vm = CreateCard(DependentId, isSelected: true);

        await vm.RefreshDependencyWarningAsync();
        vm.HasDependencyWarning.Should().BeTrue();

        await vm.RefreshDependencyWarningAsync();
        vm.HasDependencyWarning.Should().BeFalse();
        vm.DependencyWarning.Should().BeNull();
    }

    [Fact]
    public async Task BuilderStateChanged_WhenRelatedSettingChanges_RefreshesDependencyWarning()
    {
        _dependency.Setup(d => d.GetConflictAsync(DependentId, It.IsAny<LocKey?>(), It.IsAny<CatalogScope>()))
            .ReturnsAsync(new SettingDependencyConflict(PrerequisiteId, LocKey.Common.Enabled, IsDependentSide: true));

        var vm = CreateCard(DependentId, isSelected: true);

        _mode.Raise(m => m.BuilderStateChanged += null, _mode.Object, PrerequisiteId);
        await Task.Delay(50);

        vm.HasDependencyWarning.Should().BeTrue();
    }

    [Fact]
    public void BuilderStateChanged_RepaintsTheLinkedCardFromTheSameEditThatSaveUses()
    {
        using var card = CreateCard(PrerequisiteId, isSelected: false);
        _mode.Setup(m => m.GetBuilderEdit(PrerequisiteId))
            .Returns(new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(true)));

        _mode.Raise(m => m.BuilderStateChanged += null, _mode.Object, PrerequisiteId);

        card.IsSelected.Should().BeTrue();
        _mode.Verify(m => m.RecordBuilderEdit(It.IsAny<SettingChoice>()), Times.Never);
    }

    [Fact]
    public void DisposedCard_NoLongerReceivesBuilderOrReviewEvents()
    {
        var card = CreateCard(PrerequisiteId, isSelected: false);
        card.IsInReviewMode = true;
        card.HasReviewDiff = true;
        card.Dispose();
        _mode.Setup(m => m.GetBuilderEdit(PrerequisiteId))
            .Returns(new SettingChoice(PrerequisiteId, new ChoiceValue.Toggle(true)));

        _mode.Raise(m => m.BuilderStateChanged += null, _mode.Object, PrerequisiteId);
        _mode.Raise(m => m.ReviewDecisionChanged += null, _mode.Object,
            new ConfigReviewDiff { SettingId = PrerequisiteId, IsReviewed = true, IsApproved = true });

        card.IsSelected.Should().BeFalse();
        card.IsReviewApproved.Should().BeFalse();
    }

    [Fact]
    public void LinkedReviewDecision_RepaintsWithoutSubmittingAnotherVote()
    {
        using var card = CreateCard(PrerequisiteId, isSelected: false);
        card.IsInReviewMode = true;
        card.HasReviewDiff = true;
        var votes = 0;
        card.ReviewApprovalChanged += (_, _) => votes++;

        _mode.Raise(m => m.ReviewDecisionChanged += null, _mode.Object,
            new ConfigReviewDiff { SettingId = PrerequisiteId, IsReviewed = true, IsApproved = true });

        card.IsReviewApproved.Should().BeTrue();
        card.IsReviewRejected.Should().BeFalse();
        votes.Should().Be(0);
    }

    [Fact]
    public void InlineLinkText_FromTemplate_PreservesLocalizedWordOrder()
    {
        var link = InlineLinkText.FromTemplate(
            "Aby toto nastavení fungovalo, musí být {0} {1}.",
            "Služby určování polohy",
            "Povoleno");

        link.Before.Should().Be("Aby toto nastavení fungovalo, musí být ");
        link.Link.Should().Be("Služby určování polohy");
        link.After.Should().Be(" Povoleno.");
        link.PlainText.Should().Be("Aby toto nastavení fungovalo, musí být Služby určování polohy Povoleno.");
    }

    [Fact]
    public async Task RefreshDependencyWarningAsync_PassesCurrentScopeToDependencyService()
    {
        var expandedScope = new CatalogScope(IncludeOtherOsVersions: true, IncludeOtherHardware: false);
        _scopeProvider.Setup(p => p.Current).Returns(expandedScope);
        _dependency.Setup(d => d.GetConflictAsync(DependentId, It.IsAny<LocKey?>(), expandedScope))
            .ReturnsAsync(new SettingDependencyConflict(PrerequisiteId, LocKey.Common.Enabled, IsDependentSide: true));

        var vm = CreateCard(DependentId, isSelected: true, _scopeProvider.Object, _catalogRegistry.Object);
        await vm.RefreshDependencyWarningAsync();

        _dependency.Verify(d => d.GetConflictAsync(DependentId, It.IsAny<LocKey?>(), expandedScope), Times.Once);
        vm.HasDependencyWarning.Should().BeTrue();
    }

    [Fact]
    public void RefreshTechnicalDetails_OmitsOutOfScopeLinksAndRestoresWhenScopeExpands()
    {
        const string repairMenuId = "context-menu-repair-menu";
        const string classicMenuId = "context-menu-classic";

        _dispatcher
            .Setup(d => d.RunOnUIThread(It.IsAny<DispatcherQueuePriority>(), It.IsAny<Action>()))
            .Callback<DispatcherQueuePriority, Action>((_, action) => action());

        var expandedScope = new CatalogScope(IncludeOtherOsVersions: true, IncludeOtherHardware: false);
        _catalogRegistry
            .Setup(r => r.GetById(classicMenuId, CatalogScope.CurrentMachine))
            .Returns((Setting?)null);

        var vm = CreateCard(repairMenuId, isSelected: true, _scopeProvider.Object, _catalogRegistry.Object);
        vm.RefreshTechnicalDetails();

        vm.TechnicalDetailMatrix!.OptionLinks.SelectMany(r => r.Chips).Select(c => c.LinkSettingId)
            .Should().NotContain(classicMenuId);

        _scopeProvider.Setup(p => p.Current).Returns(expandedScope);
        vm.RefreshTechnicalDetails();

        vm.TechnicalDetailMatrix!.OptionLinks.SelectMany(r => r.Chips).Select(c => c.LinkSettingId)
            .Should().Contain(classicMenuId);
    }
}
