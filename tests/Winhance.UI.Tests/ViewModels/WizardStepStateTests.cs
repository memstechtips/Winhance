using FluentAssertions;
using Winhance.UI.Features.WimUtil.Models;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class WizardStepStateTests
{
    private WizardStepState CreateState()
    {
        return new WizardStepState
        {
            StepNumber = 1,
            Title = "Step One",
        };
    }

    [Fact]
    public void DefaultState_NewWizardStep_HasExpectedValues()
    {
        var state = new WizardStepState();

        state.IsExpanded.Should().BeFalse();
        state.IsAvailable.Should().BeFalse();
        state.IsComplete.Should().BeFalse();
        state.StatusText.Should().BeEmpty();
        state.IsLocked.Should().BeTrue();
    }

    [Fact]
    public void IsAvailable_SetTrue_RaisesPropertyChanged()
    {
        var state = CreateState();
        var changedProperties = new List<string>();
        state.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        state.IsAvailable = true;

        changedProperties.Should().Contain(nameof(state.IsAvailable));
        changedProperties.Should().Contain(nameof(state.IsLocked));
    }

    [Fact]
    public void TransitionFromLockedToAvailable_UnlocksTheStep()
    {
        var state = CreateState();
        state.IsAvailable = false;

        state.IsLocked.Should().BeTrue();

        state.IsAvailable = true;

        state.IsLocked.Should().BeFalse();
    }
}
