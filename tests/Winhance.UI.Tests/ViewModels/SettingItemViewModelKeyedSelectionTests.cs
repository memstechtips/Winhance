using FluentAssertions;
using Microsoft.UI.Xaml.Controls;
using Moq;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;
using Winhance.UI.Features.Common.Controls;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Models;
using Winhance.UI.Features.Optimize.ViewModels;
using Winhance.TestSupport;
using Winhance.UI.Tests.Helpers;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class SettingItemViewModelKeyedSelectionTests
{
    private readonly SettingItemTestHarness _h = new SettingItemTestHarness().UseBuilderMode();
    private Mock<ISettingApplicationService> _applyService => _h.ApplyService;
    private Mock<ILocalizationService> _localizationService => _h.LocalizationService;
    private Mock<IApplicationModeService> _modeService => _h.ModeService;
    private Dictionary<string, SettingChoice> _authored => _h.Authored;

    private SettingItemViewModel CreateSut(SettingItemViewModelConfig config) => _h.Create(config);

    private static SettingItemViewModelConfig Config(Setting setting, InputType inputType) =>
        new()
        {
            Setting = setting,
            SettingId = setting.Id,
            Name = setting.Display.Name.Value,
            Description = setting.Display.Description.Value,
            InputType = inputType,
        };

    private static SettingStateResult KeyedState(string selected) => FakeOptionProvider.StateOn(selected);

    private SettingItemViewModel KeyedCard()
    {
        var sut = CreateSut(Config(FakeOptionProvider.SettingFor(), InputType.Selection));
        sut.TryApplyKeyedOptions(KeyedState("beta"));
        return sut;
    }

    public static TheoryData<OptionSource> SourcesOtherThanPowerPlans()
    {
        var data = new TheoryData<OptionSource>();
        foreach (var source in Enum.GetValues<OptionSource>())
        {
            if (source != OptionSource.PowerPlans)
                data.Add(source);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(SourcesOtherThanPowerPlans))]
    public void ShowsOptionStatus_OptionListOtherThanPowerPlans_IsFalse(OptionSource source)
    {
        var sut = CreateSut(Config(FakeOptionProvider.SettingFor() with { Options = new(source) }, InputType.Selection));
        sut.TryApplyKeyedOptions(KeyedState("beta"));

        sut.ShowsOptionStatus.Should().BeFalse(
            because: "only a power plan list offers an option the machine does not have, so an installed dot would say nothing");
    }

    [Fact]
    public void ShowsOptionStatus_PowerPlanList_IsTrue()
    {
        var offered = new[]
        {
            new DynamicOption("Balanced", "g-bal", ExistsOnSystem: true, CanDelete: true),
            new DynamicOption("Ultimate Performance", "g-ult", ExistsOnSystem: false),
        };
        var sut = CreateSut(Config(
            FakeOptionProvider.SettingFor("power-plan-card") with { Options = new(OptionSource.PowerPlans) },
            InputType.Selection));

        sut.TryApplyKeyedOptions(new SettingStateResult
        {
            Success = true,
            CurrentValue = 0,
            Outcome = SettingDetectionOutcome.Resolved,
            DynamicOptions = offered,
            DynamicSelection = "g-bal",
        }).Should().BeTrue();

        sut.ShowsOptionStatus.Should().BeTrue();
        // The control draws the dot and the trash button off the option itself, so each row has to carry it.
        sut.ComboBoxOptions.Select(o => o.Tag).Should().Equal(offered[0], offered[1]);
    }

    [Fact]
    public void TryApplyKeyedOptions_PowerPlanList_EachOptionCarriesItsRowParts()
    {
        var sut = CreateSut(Config(
            FakeOptionProvider.SettingFor("power-plan-card") with { Options = new(OptionSource.PowerPlans) },
            InputType.Selection));

        sut.TryApplyKeyedOptions(new SettingStateResult
        {
            Success = true,
            CurrentValue = 0,
            Outcome = SettingDetectionOutcome.Resolved,
            DynamicOptions =
            [
                new DynamicOption("Balanced", "g-bal", ExistsOnSystem: true, CanDelete: true),
                new DynamicOption("Ultimate Performance", "g-ult", ExistsOnSystem: false),
            ],
            DynamicSelection = "G-BAL",
        });

        sut.ComboBoxOptions.Select(o => (o.ShowsStatus, o.ExistsOnSystem, o.StatusTooltip, o.IsActive, o.CanDelete))
            .Should().Equal(
                (true, true, "PowerPlan_Status_Exists", true, true),
                (true, false, "PowerPlan_Status_NotExists", false, false));
        sut.ComboBoxOptions.Should().AllSatisfy(o =>
        {
            o.ActiveBadgeText.Should().Be("PowerPlan_Active_Badge");
            o.DeleteTooltip.Should().Be("PowerPlan_Delete_Tooltip");
        });
    }

    [Fact]
    public void TryApplyKeyedOptions_ListWithoutStatus_DrawsNoRowParts()
    {
        var sut = KeyedCard();

        sut.ComboBoxOptions.Should().AllSatisfy(o =>
        {
            o.ShowsStatus.Should().BeFalse();
            o.IsActive.Should().BeFalse(because: "the Active badge belongs to the power plan list only");
            o.CanDelete.Should().BeFalse();
        });
    }

    [Fact]
    public void ComboBoxOptions_Always_AreSourceOptionsLabelledAsMachineGaveThem()
    {
        var sut = KeyedCard();

        sut.ComboBoxOptions.Select(o => o.DisplayText).Should().Equal("Alpha zone", "Beta zone", "Gamma zone");
        sut.ComboBoxOptions.Select(o => o.Value).Should().Equal("alpha", "beta", "gamma");
    }

    [Fact]
    public void SelectedValue_Always_IsKeyAndComboBoxSelectsItByPosition()
    {
        var sut = KeyedCard();

        sut.SelectedValue.Should().Be("beta");
        sut.ComboIndexForMode(SettingInputMode.Single).Should().Be(1);
    }

    [Fact]
    public void TryApplyKeyedOptions_AfterRebuild_ReEnumeratesSourceInsteadOfReusingFirstList()
    {
        var sut = KeyedCard();

        sut.TryApplyKeyedOptions(new SettingStateResult
        {
            Success = true,
            CurrentValue = 0,
            Outcome = SettingDetectionOutcome.Resolved,
            DynamicOptions = [new DynamicOption("Zone alpha", "alpha")],
            DynamicSelection = "alpha",
        });

        sut.ComboBoxOptions.Should().ContainSingle().Which.DisplayText.Should().Be("Zone alpha");
        sut.SelectedValue.Should().Be("alpha");
    }

    [Fact]
    public void UpdateStateFromSystemState_AuthoredKeyMachineDoesNotOffer_StaysSelectedAndMarkedUnavailable()
    {
        _localizationService.PresentKey("Setting_KeyedOption_Unavailable", "{0} (not available on this PC)");
        var sut = KeyedCard();
        _authored["fake-keyed"] = new SettingChoice("fake-keyed", new ChoiceValue.Keyed("delta", "Delta zone"));

        sut.UpdateStateFromSystemState(KeyedState("beta"));

        sut.SelectedValue.Should().Be("delta", because: "Save must still write the key the user authored");
        sut.ComboBoxOptions.Should().HaveCount(4);
        sut.ComboBoxOptions[3].Value.Should().Be("delta");
        sut.ComboBoxOptions[3].DisplayText.Should().Be("delta (not available on this PC)");
        sut.ComboIndexForMode(SettingInputMode.Single).Should().Be(3);
    }

    [Fact]
    public void UpdateStateFromSystemState_RefreshOntoSameKey_EditsTheListInPlace()
    {
        var sut = KeyedCard();
        var options = sut.ComboBoxOptions;
        var raised = new List<string?>();
        var edits = 0;
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        options.CollectionChanged += (_, _) => edits++;

        sut.UpdateStateFromSystemState(KeyedState("beta"));

        sut.ComboBoxOptions.Should().BeSameAs(options);
        edits.Should().BePositive(because: "SettingComboBox re-pushes its index from the list's own change");
        raised.Should().NotContain(nameof(SettingItemViewModel.ComboBoxOptions));
        sut.ComboIndexForMode(SettingInputMode.Single).Should().Be(1);
    }

    [Fact]
    public void CommitComboBoxSelection_Option_RecordsKeyAndShownLabel()
    {
        var sut = KeyedCard();

        sut.CommitComboBoxSelection("gamma");

        _authored.Should().ContainKey("fake-keyed");
        _authored["fake-keyed"].Value.Should().Be(new ChoiceValue.Keyed("gamma", "Gamma zone"));
    }

    [Fact]
    public void CommitComboBoxSelection_AuthoredPick_RemembersLiveKeyApart()
    {
        var sut = KeyedCard();

        sut.CommitComboBoxSelection("gamma");

        sut.SelectedValue.Should().Be("gamma");
        sut.LiveKeyedSelection.Should().Be("beta",
            because: "the Active badge names what the machine is on, not what Builder authored over it");
    }

    [Fact]
    public void UpdateStateFromSystemState_NoOptionsRead_KeepsLastLiveKey()
    {
        var sut = KeyedCard();

        sut.UpdateStateFromSystemState(new SettingStateResult
        {
            Success = true,
            CurrentValue = 0,
            Outcome = SettingDetectionOutcome.Resolved,
            DynamicOptions = null,
            DynamicSelection = null,
        });

        sut.LiveKeyedSelection.Should().Be("beta",
            because: "a refresh that read nothing is not evidence the machine moved off it");
    }

    [Fact]
    public void KeyedActiveBadgeText_Always_ComesFromSharedPowerPlanKeysLikeItsSiblings()
    {
        var sut = KeyedCard();

        sut.KeyedActiveBadgeText.Should().Be("PowerPlan_Active_Badge");
        sut.KeyedDeleteTooltipText.Should().Be("PowerPlan_Delete_Tooltip");
        sut.KeyedInstalledTooltipText.Should().Be("PowerPlan_Status_Exists");
        sut.KeyedNotInstalledTooltipText.Should().Be("PowerPlan_Status_NotExists");
    }

    [Fact]
    public void UpdateStateFromSystemState_NoOptionsRead_LeavesCardOnItsKey()
    {
        var sut = KeyedCard();

        sut.UpdateStateFromSystemState(new SettingStateResult
        {
            Success = true,
            CurrentValue = 0,
            Outcome = SettingDetectionOutcome.Resolved,
            DynamicOptions = null,
            DynamicSelection = null,
        });

        sut.SelectedValue.Should().Be("beta", because: "the placeholder index is not a key and must not become one");
        sut.ComboIndexForMode(SettingInputMode.Single).Should().Be(1);
    }

    [Fact]
    public void UpdateStateFromSystemState_EmptyOptionList_EmptiesDropdown()
    {
        var sut = KeyedCard();

        sut.UpdateStateFromSystemState(new SettingStateResult
        {
            Success = true,
            CurrentValue = 0,
            Outcome = SettingDetectionOutcome.Resolved,
            DynamicOptions = [],
            DynamicSelection = null,
        });

        sut.ComboBoxOptions.Should().BeEmpty();
        sut.LiveKeyedSelection.Should().BeNull(because: "nothing is offered, so nothing is live");
        sut.SelectedValue.Should().Be("beta", because: "an empty list is no more a key than the placeholder index is");
    }

    [Fact]
    public void Display_KeyedSetting_CarriesOnlyNameAndDescription()
    {
        var setting = FakeOptionProvider.SettingFor();

        setting.States.Should().BeEmpty();
        setting.Display.GroupName.Should().BeNull();
    }

    [Fact]
    public void TryApplyKeyedOptions_SingleOptionWarningWithOneOption_DisablesCardShowsInfoBannerAndSelectsKey()
    {
        var setting = FakeOptionProvider.SettingFor("region-display-language") with
        {
            Options = new(OptionSource.DisplayLanguages)
            {
                Path = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\MUI\UILanguages",
                SingleOptionWarning = LocKey.Setting.RegionDisplayLanguage.Warning,
            },
        };
        var sut = CreateSut(Config(setting, InputType.Selection));

        sut.TryApplyKeyedOptions(new SettingStateResult
        {
            Success = true,
            CurrentValue = 0,
            Outcome = SettingDetectionOutcome.Resolved,
            DynamicOptions = [new DynamicOption("English (United Kingdom)", "en-GB")],
            DynamicSelection = "en-GB",
        }).Should().BeTrue();

        sut.IsEnabled.Should().BeFalse();
        sut.CompatibilitySeverity.Should().Be(InfoBarSeverity.Informational);
        sut.StatusBannerSeverity.Should().Be(InfoBarSeverity.Informational);
        sut.SelectedValue.Should().Be("en-GB");
        sut.ComboBoxOptions.Should().ContainSingle().Which.DisplayText.Should().Be("English (United Kingdom)");
    }
}
