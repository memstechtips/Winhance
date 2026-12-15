using FluentAssertions;
using Moq;
using Winhance.Core.Features.Autounattend.Catalogs;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Selections;
using Winhance.Core.Features.Customize.Catalogs;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Optimize.ViewModels;
using Winhance.UI.Tests.Helpers;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class SettingItemViewModelTextBoxTests
{
    private readonly SettingItemTestHarness _h = new SettingItemTestHarness().UseBuilderMode(recordGetEdits: false);
    private Mock<IApplicationModeService> _modeService => _h.ModeService;
    private Dictionary<string, SettingChoice> _authored => _h.Authored;

    private static readonly Setting ProductKey =
        AutounattendCatalog.All.Single(s => s.Id == "autounattend-product-key");

    private static readonly Setting ComputerName =
        AutounattendCatalog.All.Single(s => s.Id == "autounattend-computer-name");

    private static readonly Setting SlideshowAlbum =
        WindowsThemeCustomizationsCatalog.All.Single(s => s.Id == "theme-wallpaper-album");

    private SettingItemViewModel CreateSut(Setting setting, IFilePickerService? picker = null) =>
        _h.Create(setting, InputType.TextBox, customPicker: picker);

    private ChoiceValue Recorded(string settingId) => _authored[settingId].Value;

    [Fact]
    public void OnTextBoxChanged_WithAValueTheRuleRefuses_ShowsItAndRecordsNothing()
    {
        var sut = CreateSut(ProductKey);

        sut.OnTextBoxChanged("not-a-key");

        sut.TextValue.Should().Be("not-a-key");
        sut.HasTextError.Should().BeTrue();
        _authored.Should().NotContainKey("autounattend-product-key");
    }

    [Fact]
    public void OnTextBoxChanged_WithAValueTheRuleAccepts_RecordsItNormalized()
    {
        var sut = CreateSut(ProductKey);

        sut.OnTextBoxChanged("vk7jg-nphtm-c97jm-9mpgt-3v66t");

        sut.HasTextError.Should().BeFalse();
        sut.TextValue.Should().Be("vk7jg-nphtm-c97jm-9mpgt-3v66t",
            because: "the box keeps what was typed; only the record is normalized");
        Recorded("autounattend-product-key").Should().BeOfType<ChoiceValue.Text>()
            .Which.Value.Should().Be("VK7JG-NPHTM-C97JM-9MPGT-3V66T");
    }

    [Fact]
    public void OnTextBoxChanged_WhenTheBoxIsCleared_RecordsAnEmptyValue()
    {
        var sut = CreateSut(ComputerName);
        sut.OnTextBoxChanged("MYPC");

        sut.OnTextBoxChanged("");

        sut.HasTextError.Should().BeFalse();
        Recorded("autounattend-computer-name").Should().BeOfType<ChoiceValue.Text>()
            .Which.Value.Should().BeEmpty();
    }

    // A typed album path would apply at every parent folder on the way, so the box takes only what Browse returns.
    [Fact]
    public void TextBoxPicker_WhenTheBoxNamesAPicker_MakesItReadOnly()
    {
        var album = CreateSut(SlideshowAlbum);

        album.TextBoxPicker.Should().Be(PickerKind.Folder);
        album.HasTextBoxPicker.Should().BeTrue();
        CreateSut(ComputerName).HasTextBoxPicker.Should().BeFalse(
            because: "a computer name is typed, so read-only would leave it unfillable");
    }

    [Fact]
    public void OnTextBoxChanged_WithTheSameValueTwice_RecordsItOnce()
    {
        var sut = CreateSut(ComputerName);

        sut.OnTextBoxChanged("MYPC");
        sut.OnTextBoxChanged("MYPC");

        _modeService.Verify(m => m.RecordBuilderEdit(It.IsAny<SettingChoice>()), Times.Once);
    }

    [Fact]
    public void OnTextBoxChanged_WhenTheKeystrokeNormalizesOntoTheRecordedValue_RecordsNothingNew()
    {
        var sut = CreateSut(ProductKey);
        sut.OnTextBoxChanged("VK7JG-NPHTM-C97JM-9MPGT-3V66T");

        sut.OnTextBoxChanged("vk7jg-nphtm-c97jm-9mpgt-3v66t");

        sut.TextValue.Should().Be("vk7jg-nphtm-c97jm-9mpgt-3v66t");
        _modeService.Verify(m => m.RecordBuilderEdit(It.IsAny<SettingChoice>()), Times.Once);
    }

    // A pick is deliberate, and picking the album the box already shows is how a slideshow is started again.
    [Fact]
    public void BrowseForText_WithTheFolderTheBoxAlreadyShows_StillRecordsIt()
    {
        var picker = new Mock<IFilePickerService>();
        picker.Setup(p => p.PickFolder(It.IsAny<string?>())).Returns(@"D:\Pictures\Holiday");
        var album = CreateSut(SlideshowAlbum, picker.Object);
        album.SeedText(@"D:\Pictures\Holiday");

        album.BrowseForText();

        Recorded("theme-wallpaper-album").Should().BeOfType<ChoiceValue.Text>()
            .Which.Value.Should().Be(@"D:\Pictures\Holiday");
    }

    [Fact]
    public void BrowseForText_WhenCancelled_RecordsNothing()
    {
        var picker = new Mock<IFilePickerService>();
        var album = CreateSut(SlideshowAlbum, picker.Object);
        album.SeedText(@"D:\Pictures\Holiday");

        album.BrowseForText();

        _authored.Should().NotContainKey("theme-wallpaper-album");
    }
}
