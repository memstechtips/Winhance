using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Events;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Optimize.Interfaces;
using Winhance.TestSupport;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Optimize.ViewModels;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class PowerOptimizationsViewModelTests
{
    private readonly Mock<ISettingsLoadingService> _mockSettingsLoadingService;
    private readonly Mock<ILogService> _mockLogService;
    private readonly Mock<ILocalizationService> _mockLocalizationService;
    private readonly Mock<IDispatcherService> _mockDispatcherService;
    private readonly Mock<IDialogService> _mockDialogService;
    private readonly Mock<IEventBus> _mockEventBus;
    private readonly Mock<IApplicationModeService> _mockApplicationModeService;
    private readonly Mock<IPowerService> _mockPowerService;

    public PowerOptimizationsViewModelTests()
    {
        _mockSettingsLoadingService = new Mock<ISettingsLoadingService>();
        _mockLogService = new Mock<ILogService>();
        _mockLocalizationService = new Mock<ILocalizationService>();
        _mockDispatcherService = new Mock<IDispatcherService>();
        _mockDialogService = new Mock<IDialogService>();
        _mockEventBus = new Mock<IEventBus>();
        _mockApplicationModeService = new Mock<IApplicationModeService>();
        _mockPowerService = new Mock<IPowerService>();

        _mockLocalizationService
            .Setup(l => l.GetString(It.IsAny<string>()))
            .Returns((string key) => key);
        _mockLocalizationService.MirrorTryGetString();

        _mockDispatcherService
            .Setup(d => d.RunOnUIThread(It.IsAny<Action>()))
            .Callback<Action>(action => action());

        _mockDispatcherService
            .Setup(d => d.RunOnUIThreadAsync(It.IsAny<Func<Task>>()))
            .Returns<Func<Task>>(asyncAction => asyncAction());
    }

    private PowerOptimizationsViewModel CreateViewModel()
    {
        return new PowerOptimizationsViewModel(
            _mockSettingsLoadingService.Object,
            _mockLogService.Object,
            _mockLocalizationService.Object,
            _mockDispatcherService.Object,
            _mockDialogService.Object,
            _mockEventBus.Object,
            _mockPowerService.Object,
            _mockApplicationModeService.Object);
    }

    [Fact]
    public void ModuleId_ReturnsPower()
    {
        var vm = CreateViewModel();

        vm.ModuleId.Should().Be(FeatureIds.Power);
    }

    [Fact]
    public void DisplayName_ReturnsLocalizedPowerName()
    {
        _mockLocalizationService
            .Setup(l => l.GetString("Feature_Power_Name"))
            .Returns("Power");

        var vm = CreateViewModel();

        vm.DisplayName.Should().Be("Power");
    }

    [Fact]
    public void DeletePowerPlanCommand_IsNotNull()
    {
        var vm = CreateViewModel();

        vm.DeletePowerPlanCommand.Should().NotBeNull();
    }

    [Fact]
    public async Task DeletePowerPlanAsync_WithNullPlan_ReturnsWithoutAction()
    {
        var vm = CreateViewModel();

        await vm.DeletePowerPlanAsync(null);

        _mockDialogService.Verify(
            d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()),
            Times.Never);
    }

    [Theory]
    [InlineData("Active Plan", "g-active", true, false)]
    [InlineData("Offline Plan", "g-off", false, false)]
    public async Task DeletePowerPlanAsync_WithNonDeletablePlan_ShowsInformationDialog(string name, string guid, bool existsOnSystem, bool canDelete)
    {
        var vm = CreateViewModel();
        var plan = new DynamicOption(name, guid, ExistsOnSystem: existsOnSystem, CanDelete: canDelete);

        await vm.DeletePowerPlanAsync(plan);

        _mockDialogService.Verify(
            d => d.ShowInformationAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task DeletePowerPlanAsync_WithDeletablePlan_ConfirmsThenDeletesByKey()
    {
        var vm = CreateViewModel();
        _mockDialogService
            .Setup(d => d.ShowConfirmationAsync(It.IsAny<ConfirmationRequest>()))
            .ReturnsAsync(new ConfirmationResponse { Confirmed = true });
        _mockPowerService.Setup(p => p.DeletePowerPlanAsync("g-del")).ReturnsAsync(true);

        await vm.DeletePowerPlanAsync(new DynamicOption("Spare Plan", "g-del", ExistsOnSystem: true, CanDelete: true));

        _mockPowerService.Verify(p => p.DeletePowerPlanAsync("g-del"), Times.Once);
    }

}
