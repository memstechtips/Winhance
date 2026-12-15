using FluentAssertions;
using Winhance.UI.Features.WimUtil.Models;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class WizardActionCardTests
{
    [Fact]
    public void Constructor_SetsDefaultValues()
    {
        var card = new WizardActionCard();

        card.Title.Should().BeEmpty();
        card.Description.Should().BeEmpty();
        card.ButtonText.Should().BeEmpty();
        card.IsEnabled.Should().BeTrue();
        card.IsComplete.Should().BeFalse();
        card.HasFailed.Should().BeFalse();
        card.IsProcessing.Should().BeFalse();
        card.ButtonCommand.Should().BeNull();
    }

    [Fact]
    public void IsComplete_SetTrue_ClearsIsProcessingAndHasFailed()
    {
        var card = new WizardActionCard { IsProcessing = true };

        card.IsComplete = true;

        card.IsProcessing.Should().BeFalse();
        card.HasFailed.Should().BeFalse();
        card.IsComplete.Should().BeTrue();

        card.HasFailed = true;
        card.IsComplete = true;

        card.HasFailed.Should().BeFalse();
        card.IsProcessing.Should().BeFalse();
        card.IsComplete.Should().BeTrue();
    }

    [Fact]
    public void HasFailed_SetTrue_ClearsIsProcessingAndIsComplete()
    {
        var card = new WizardActionCard();
        card.IsProcessing = true;

        card.HasFailed = true;

        card.IsProcessing.Should().BeFalse();
        card.IsComplete.Should().BeFalse();
        card.HasFailed.Should().BeTrue();
    }

    [Fact]
    public void IsProcessing_SetTrue_ClearsIsCompleteAndHasFailed()
    {
        var card = new WizardActionCard();
        card.IsComplete = true;

        card.IsProcessing = true;

        card.IsComplete.Should().BeFalse();
        card.HasFailed.Should().BeFalse();
        card.IsProcessing.Should().BeTrue();
    }

    [Fact]
    public void IsComplete_SetFalse_DoesNotResetOtherFlags()
    {
        var card = new WizardActionCard();
        card.IsProcessing = true;

        card.IsComplete = false;

        card.IsProcessing.Should().BeTrue();
    }

    [Fact]
    public void HasFailed_SetFalse_DoesNotResetOtherFlags()
    {
        var card = new WizardActionCard();
        card.IsProcessing = true;

        card.HasFailed = false;

        card.IsProcessing.Should().BeTrue();
    }

    [Fact]
    public void IsProcessing_SetFalse_DoesNotResetOtherFlags()
    {
        var card = new WizardActionCard();
        card.IsComplete = true;

        card.IsProcessing = false;

        card.IsComplete.Should().BeTrue();
    }

    [Fact]
    public void IsComplete_SetTrue_RaisesPropertyChangedForCleared_IsProcessing()
    {
        var card = new WizardActionCard();
        card.IsProcessing = true;

        var changedProperties = new List<string>();
        card.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        card.IsComplete = true;

        changedProperties.Should().Contain(nameof(card.IsProcessing));
    }

    [Fact]
    public void HasFailed_SetTrue_RaisesPropertyChangedForCleared_IsProcessing()
    {
        var card = new WizardActionCard();
        card.IsProcessing = true;

        var changedProperties = new List<string>();
        card.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        card.HasFailed = true;

        changedProperties.Should().Contain(nameof(card.IsProcessing));
    }

    [Fact]
    public void IsProcessing_SetTrue_RaisesPropertyChangedForCleared_IsComplete()
    {
        var card = new WizardActionCard();
        card.IsComplete = true;

        var changedProperties = new List<string>();
        card.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        card.IsProcessing = true;

        changedProperties.Should().Contain(nameof(card.IsComplete));
    }
}
