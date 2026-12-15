using FluentAssertions;
using Winhance.Core.Features.Autounattend.Catalogs;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Selections;
using Winhance.UI.Features.Optimize.ViewModels;
using Winhance.UI.Tests.Helpers;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class SettingItemViewModelCheckListTests
{
    private static readonly string[] Editions = ["Windows 11 Home", "Windows 11 Home Single Language", "Windows 11 Pro"];

    private readonly SettingItemTestHarness _h = new SettingItemTestHarness().UseBuilderMode(BuilderTarget.Autounattend, recordGetEdits: false);
    private Dictionary<string, SettingChoice> _authored => _h.Authored;

    private static readonly Setting CheckListSetting =
        AutounattendCatalog.All.Single(s => s.Id == "autounattend-media-editions-list");

    private SettingItemViewModel CreateSut() => _h.Create(CheckListSetting, InputType.CheckList);

    [Fact]
    public void SetCheckListEntries_Always_TicksEveryEntryAndRecordsNothing()
    {
        var sut = CreateSut();

        sut.SetCheckListEntries(Editions);

        sut.CheckItems.Select(item => item.Key).Should().Equal(Editions);
        sut.CheckItems.Should().OnlyContain(item => item.IsChecked);
        _authored.Should().BeEmpty();
    }

    [Fact]
    public void CheckItems_UntickingAnEntry_RecordsTheOnesStillTickedInListOrder()
    {
        var sut = CreateSut();
        sut.SetCheckListEntries(Editions);

        sut.CheckItems[1].IsChecked = false;

        _authored[CheckListSetting.Id].Value.Should().Be(new ChoiceValue.Keys(["Windows 11 Home", "Windows 11 Pro"]));
    }

    [Fact]
    public void ApplyAuthoredOverlay_EntriesArrivingLater_TicksOnlyTheRecordedEntries()
    {
        _authored[CheckListSetting.Id] = new SettingChoice(CheckListSetting.Id, new ChoiceValue.Keys(["Windows 11 Pro"]));
        var sut = CreateSut();

        sut.ApplyAuthoredOverlay();
        sut.SetCheckListEntries(Editions);

        sut.CheckItems.Where(item => item.IsChecked).Select(item => item.Key).Should().Equal("Windows 11 Pro");
    }

    [Fact]
    public void ApplyAuthoredOverlay_EntriesAlreadyOnTheCard_ReticksTheRecordedEntries()
    {
        var sut = CreateSut();
        sut.SetCheckListEntries(Editions);
        _authored[CheckListSetting.Id] = new SettingChoice(CheckListSetting.Id, new ChoiceValue.Keys(["Windows 11 Home"]));

        sut.ApplyAuthoredOverlay();

        sut.CheckItems.Where(item => item.IsChecked).Select(item => item.Key).Should().Equal("Windows 11 Home");
        sut.CheckItems.Select(item => item.Key).Should().Equal(Editions);
    }
}
