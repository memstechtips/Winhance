using FluentAssertions;
using Windows.Win32.Foundation;
using Moq;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Optimize.Models;
using Winhance.Infrastructure.Features.Optimize.Services;
using Xunit;

namespace Winhance.Infrastructure.Tests.Services;

public class PowerServiceTests
{
    private readonly Mock<ILogService> _logService;
    private readonly Mock<IPowerSettingsQueryService> _powerSettingsQueryService;
    private readonly Mock<IPowerSchemeOperations> _powerSchemeOperations;
    private readonly PowerService _sut;

    public PowerServiceTests()
    {
        _logService = new Mock<ILogService>();
        _powerSettingsQueryService = new Mock<IPowerSettingsQueryService>();
        _powerSchemeOperations = new Mock<IPowerSchemeOperations>();

        _sut = new PowerService(
            _logService.Object,
            _powerSettingsQueryService.Object,
            _powerSchemeOperations.Object);
    }

    [Fact]
    public async Task CleanupCorruptWinhancePlanAsync_CorruptWinhancePlanActive_DeletesGhostAndSwitchesToBalanced()
    {
        // Ghost Winhance plan: the Winhance GUID with the wrong name
        var winhanceGuid = "57696e68-616e-6365-506f-776572000000";
        var balancedGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";

        var ghostPlan = new PowerPlan
        {
            Name = "Unknown Power Plan",
            Guid = winhanceGuid,
            IsActive = true
        };

        var balancedPlan = new PowerPlan
        {
            Name = "Balanced",
            Guid = balancedGuid,
            IsActive = false
        };

        _powerSettingsQueryService
            .Setup(s => s.GetAvailablePowerPlansAsync())
            .ReturnsAsync(new List<PowerPlan> { balancedPlan, ghostPlan });

        // After cleanup, active plan is Balanced
        _powerSettingsQueryService
            .Setup(s => s.GetActivePowerPlanAsync())
            .ReturnsAsync(balancedPlan);

        _powerSchemeOperations
            .Setup(s => s.SetActiveScheme(Guid.Parse(balancedGuid)))
            .Returns((uint)WIN32_ERROR.ERROR_SUCCESS);

        _powerSchemeOperations
            .Setup(s => s.DeleteScheme(Guid.Parse(winhanceGuid)))
            .Returns((uint)WIN32_ERROR.ERROR_SUCCESS);

        await _sut.CleanupCorruptWinhancePlanAsync();

        _powerSchemeOperations.Verify(
            s => s.SetActiveScheme(Guid.Parse(balancedGuid)),
            Times.Once);

        _powerSchemeOperations.Verify(
            s => s.DeleteScheme(Guid.Parse(winhanceGuid)),
            Times.Once);

        _powerSettingsQueryService.Verify(
            s => s.InvalidateCache(),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task CleanupCorruptWinhancePlanAsync_ValidWinhancePlanActive_DoesNotDelete()
    {
        var winhanceGuid = "57696e68-616e-6365-506f-776572000000";

        var validPlan = new PowerPlan
        {
            Name = "Winhance Power Plan",
            Guid = winhanceGuid,
            IsActive = true
        };

        _powerSettingsQueryService
            .Setup(s => s.GetAvailablePowerPlansAsync())
            .ReturnsAsync(new List<PowerPlan> { validPlan });

        _powerSettingsQueryService
            .Setup(s => s.GetActivePowerPlanAsync())
            .ReturnsAsync(validPlan);

        await _sut.CleanupCorruptWinhancePlanAsync();

        _powerSchemeOperations.Verify(
            s => s.DeleteScheme(It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task CleanupCorruptWinhancePlanAsync_PlanNamedAroundTheBrand_DoesNotDelete()
    {
        // fa.json's name for the plan.
        var persianPlan = new PowerPlan
        {
            Name = "\u0637\u0631\u062D \u0627\u0646\u0631\u0698\u06CC Winhance",
            Guid = "57696e68-616e-6365-506f-776572000000",
            IsActive = true
        };

        _powerSettingsQueryService
            .Setup(s => s.GetAvailablePowerPlansAsync())
            .ReturnsAsync(new List<PowerPlan> { persianPlan });

        await _sut.CleanupCorruptWinhancePlanAsync();

        _powerSchemeOperations.Verify(
            s => s.DeleteScheme(It.IsAny<Guid>()),
            Times.Never);
    }
}
