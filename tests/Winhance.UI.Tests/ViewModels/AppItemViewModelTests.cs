using FluentAssertions;
using Winhance.UI.Glyphs;
using Microsoft.UI.Xaml;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.SoftwareApps.Enums;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.SoftwareApps.ViewModels;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class AppItemViewModelTests
{
    private readonly Mock<ILocalizationService> _mockLocalization = new();
    private readonly Mock<IDispatcherService> _mockDispatcher = new();
    private readonly Mock<IThemeService> _mockThemeService = new();
    private readonly ItemDefinition _defaultDefinition;

    public AppItemViewModelTests()
    {
        _mockDispatcher
            .Setup(d => d.RunOnUIThread(It.IsAny<Action>()))
            .Callback<Action>(action => action());

        _mockLocalization
            .Setup(l => l.GetString(It.IsAny<string>()))
            .Returns((string key) => key);

        // Default to dark theme so existing tests are unaffected.
        _mockThemeService
            .Setup(t => t.GetEffectiveTheme())
            .Returns(ElementTheme.Dark);

        _defaultDefinition = new ItemDefinition
        {
            Id = "test-app",
            Name = "Test App",
            Description = "A test application",
            GroupName = "TestGroup",
            IsInstalled = false,
            CanBeReinstalled = true,
        };
    }

    private AppItemViewModel CreateViewModel(ItemDefinition? definition = null)
    {
        return new AppItemViewModel(
            definition ?? _defaultDefinition,
            _mockLocalization.Object,
            _mockDispatcher.Object,
            _mockThemeService.Object);
    }

    [Fact]
    public void Constructor_SetsPropertiesFromDefinition()
    {
        var vm = CreateViewModel();

        vm.Name.Should().Be("Test App");
        vm.Description.Should().Be("A test application");
        vm.GroupName.Should().Be("TestGroup");
        vm.Id.Should().Be("test-app");
        vm.Definition.Should().BeSameAs(_defaultDefinition);
    }

    [Fact]
    public void Constructor_SubscribesToLanguageChanged()
    {
        var vm = CreateViewModel();

        var changedProperties = new List<string>();
        vm.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        _mockLocalization.Raise(l => l.LanguageChanged += null, EventArgs.Empty);

        changedProperties.Should().Contain(nameof(vm.InstalledStatusText));
        changedProperties.Should().Contain(nameof(vm.ReinstallableStatusText));
        changedProperties.Should().Contain(nameof(vm.StatusTooltip));
    }

    [Fact]
    public void CategoryDisplayName_UsesTheTranslatedGroupName()
    {
        var translated = "Navigateurs";
        _mockLocalization.Setup(l => l.TryGetString("ExternalApps_Category_Browsers", out translated)).Returns(true);

        CreateViewModel(_defaultDefinition with { GroupName = "Browsers" }).CategoryDisplayName.Should().Be("Navigateurs");
    }

    [Fact]
    public void CategoryDisplayName_WithoutATranslation_ShowsTheGroupName()
    {
        CreateViewModel(_defaultDefinition with { GroupName = "3D/Mixed Reality" })
            .CategoryDisplayName.Should().Be("3D/Mixed Reality");
    }

    [Fact]
    public void GroupName_WhenNull_ReturnsEmptyString()
    {
        var def = new ItemDefinition
        {
            Id = "no-group",
            Name = "NoGroup",
            Description = "desc",
            GroupName = null,
        };

        var vm = CreateViewModel(def);

        vm.GroupName.Should().BeEmpty();
    }

    [Fact]
    public void IsSelected_DefaultIsFalse()
    {
        var vm = CreateViewModel();

        vm.IsSelected.Should().BeFalse();
    }

    [Fact]
    public void IsSelected_SetTrue_RaisesPropertyChanged()
    {
        var vm = CreateViewModel();
        var raised = false;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.IsSelected))
                raised = true;
        };

        vm.IsSelected = true;

        vm.IsSelected.Should().BeTrue();
        raised.Should().BeTrue();
    }

    [Fact]
    public void IsInstalled_SetToNewValue_UpdatesDefinitionAndRaisesPropertyChanged()
    {
        var vm = CreateViewModel();
        var changedProperties = new List<string>();
        vm.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        vm.IsInstalled = true;

        vm.IsInstalled.Should().BeTrue();
        _defaultDefinition.IsInstalled.Should().BeTrue();
        changedProperties.Should().Contain(nameof(vm.InstalledStatusText));
    }

    [Fact]
    public void IsInstalled_SetToSameValue_DoesNotRaisePropertyChanged()
    {
        _defaultDefinition.IsInstalled = false;
        var vm = CreateViewModel();
        var changedProperties = new List<string>();
        vm.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        vm.IsInstalled = false;

        changedProperties.Should().BeEmpty();
    }

    [Fact]
    public void IsInstalled_SetTrue_RaisesEveryStatusProperty()
    {
        var vm = CreateViewModel();
        var changedProperties = new List<string>();
        vm.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        vm.IsInstalled = true;

        changedProperties.Should().BeEquivalentTo(
            nameof(vm.IsInstalled), nameof(vm.InstalledStatusText), nameof(vm.InstalledStatusTooltip), nameof(vm.HasUpdate),
            nameof(vm.IsInstalledUpToDate), nameof(vm.AvailableVersion), nameof(vm.ShowUpdateIgnoredBadge), nameof(vm.CanToggleIgnoreUpdates),
            nameof(vm.StatusColumnText), nameof(vm.StatusIcon), nameof(vm.StatusIconVariant), nameof(vm.StatusTooltip));
    }

    [Fact]
    public void InstalledStatusText_WhenInstalled_ReturnsInstalledKey()
    {
        _mockLocalization
            .Setup(l => l.GetString("Status_Installed"))
            .Returns("Installed");
        _mockLocalization
            .Setup(l => l.GetString("Status_NotInstalled"))
            .Returns("Not Installed");

        var def = new ItemDefinition
        {
            Id = "x",
            Name = "x",
            Description = "x",
            IsInstalled = true,
        };
        var vm = CreateViewModel(def);

        vm.InstalledStatusText.Should().Be("Installed");
    }

    [Fact]
    public void InstalledStatusText_WhenNotInstalled_ReturnsNotInstalledKey()
    {
        _mockLocalization
            .Setup(l => l.GetString("Status_NotInstalled"))
            .Returns("Not Installed");

        var def = new ItemDefinition
        {
            Id = "x",
            Name = "x",
            Description = "x",
            IsInstalled = false,
        };
        var vm = CreateViewModel(def);

        vm.InstalledStatusText.Should().Be("Not Installed");
    }

    [Fact]
    public void ReinstallableStatusText_WhenCanReinstall_ReturnsCanReinstallKey()
    {
        _mockLocalization
            .Setup(l => l.GetString("Status_CanReinstall"))
            .Returns("Can Reinstall");

        var def = new ItemDefinition
        {
            Id = "x",
            Name = "x",
            Description = "x",
            CanBeReinstalled = true,
        };
        var vm = CreateViewModel(def);

        vm.ReinstallableStatusText.Should().Be("Can Reinstall");
    }

    [Fact]
    public void ReinstallableStatusText_WhenCannotReinstall_ReturnsCannotReinstallKey()
    {
        _mockLocalization
            .Setup(l => l.GetString("Status_CannotReinstall"))
            .Returns("Cannot Reinstall");

        var def = new ItemDefinition
        {
            Id = "x",
            Name = "x",
            Description = "x",
            CanBeReinstalled = false,
        };
        var vm = CreateViewModel(def);

        vm.ReinstallableStatusText.Should().Be("Cannot Reinstall");
    }

    [Theory]
    [InlineData(WindowsAppKind.AppxPackage, "SoftwareApps_Type_AppxPackage")]
    [InlineData(WindowsAppKind.Capability, "SoftwareApps_Type_LegacyCapability")]
    [InlineData(WindowsAppKind.OptionalFeature, "SoftwareApps_Type_OptionalFeature")]
    [InlineData(WindowsAppKind.DesktopApp, "SoftwareApps_Type_DesktopApp")]
    public void ItemTypeDescription_ShowsTheCatalogKind(WindowsAppKind kind, string key)
    {
        var vm = CreateViewModel(new ItemDefinition { Id = "x", Name = "x", Description = "x", Kind = kind });

        vm.ItemTypeDescription.Should().Be(key);
    }

    [Fact]
    public void ItemTypeDescription_WithoutAKind_IsEmpty()
    {
        var vm = CreateViewModel(new ItemDefinition { Id = "x", Name = "x", Description = "x" });

        vm.ItemTypeDescription.Should().BeEmpty();
    }

    [Fact]
    public void WebsiteUrl_ReflectsDefinition()
    {
        var def = new ItemDefinition
        {
            Id = "x",
            Name = "x",
            Description = "x",
            WebsiteUrl = "https://example.com",
        };
        var vm = CreateViewModel(def);

        vm.WebsiteUrl.Should().Be("https://example.com");
    }

    [Fact]
    public void WebsiteUrl_WhenNull_ReturnsNull()
    {
        var vm = CreateViewModel();

        vm.WebsiteUrl.Should().BeNull();
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("example.com", false)]
    public void HasWebsite_OnlyForAnAbsoluteUrl(string? url, bool expected)
    {
        var vm = CreateViewModel(new ItemDefinition { Id = "x", Name = "x", Description = "x", WebsiteUrl = url });

        vm.HasWebsite.Should().Be(expected);
        (vm.WebsiteUri is not null).Should().Be(expected);
    }

    [Fact]
    public void Dispose_UnsubscribesFromLanguageChanged()
    {
        var vm = CreateViewModel();
        vm.Dispose();

        var changedProperties = new List<string>();
        vm.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        _mockLocalization.Raise(l => l.LanguageChanged += null, EventArgs.Empty);

        changedProperties.Should().BeEmpty();
    }

    [Fact]
    public void Dispose_CalledTwice_DoesNotThrow()
    {
        var vm = CreateViewModel();

        var act = () =>
        {
            vm.Dispose();
            vm.Dispose();
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void CanBeReinstalled_ReflectsDefinition()
    {
        var def = new ItemDefinition
        {
            Id = "x",
            Name = "x",
            Description = "x",
            CanBeReinstalled = false,
        };
        var vm = CreateViewModel(def);

        vm.CanBeReinstalled.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, null, Icon.Apps)]
    [InlineData("App.Support.IE.Mode", null, Icon.PuzzlePiece)]
    [InlineData(null, "Containers-DisposableClientVM", Icon.StarSettings)]
    public void FallbackIcon_FollowsTheItemKind(string? capability, string? optionalFeature, Icon expected)
    {
        var vm = CreateViewModel(new ItemDefinition
        {
            Id = "x",
            Name = "X",
            Description = "",
            CapabilityName = capability,
            OptionalFeatureName = optionalFeature,
        });

        vm.FallbackIcon.Should().Be(expected);
        vm.NeedsFallbackIcon.Should().BeTrue();
    }

    [Fact]
    public void NeedsFallbackIcon_IsFalse_WhenIconResolved()
    {
        var def = new ItemDefinition
        {
            Id = "app1",
            Name = "App 1",
            Description = "",
            AppxPackageName = new[] { "Microsoft.App1" },
            IconPath = @"C:\Users\test\AppData\Local\Winhance\IconCache\Microsoft.App1.png",
        };
        var vm = CreateViewModel(def);

        vm.NeedsFallbackIcon.Should().BeFalse();
    }

    [Fact]
    public void HasDescription_IsTrue_WhenDescriptionPresent()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "An app" };
        var vm = CreateViewModel(def);
        vm.HasDescription.Should().BeTrue();
    }

    [Fact]
    public void HasDescription_IsFalse_WhenDescriptionNull()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = null! };
        var vm = CreateViewModel(def);
        vm.HasDescription.Should().BeFalse();
    }

    [Fact]
    public void HasDescription_IsFalse_WhenDescriptionEmpty()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "" };
        var vm = CreateViewModel(def);
        vm.HasDescription.Should().BeFalse();
    }

    [Fact]
    public void WebsiteUrl_IsExposed_WhenWebsiteSet()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "", WebsiteUrl = "https://example.com" };
        var vm = CreateViewModel(def);
        vm.WebsiteUrl.Should().Be("https://example.com");
    }

    [Fact]
    public void WebsiteUrl_IsNullOrEmpty_WhenWebsiteNull()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "" };
        var vm = CreateViewModel(def);
        vm.WebsiteUrl.Should().BeNullOrEmpty();
    }

    [Fact]
    public void HasInstabilityWarning_IsTrue_WhenFlagSet()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "", HasInstabilityWarning = true };
        var vm = CreateViewModel(def);
        vm.HasInstabilityWarning.Should().BeTrue();
    }

    [Theory]
    [InlineData(null, "Card_Pill_InstabilityWarning_Tooltip")]
    [InlineData("Card_Pill_X3DGameBarWarning_Tooltip", "Card_Pill_X3DGameBarWarning_Tooltip")]
    public void InstabilityWarningTooltip_Always_IsMachineWarningTextWhenAppHasOne(string? machineKey, string shownKey)
    {
        var def = new ItemDefinition
        {
            Id = "a", Name = "A", Description = "", HasInstabilityWarning = true,
            MachineWarning = machineKey is null ? null : new(@"HKEY_LOCAL_MACHINE\SOFTWARE\X", machineKey),
        };
        _mockLocalization.Setup(l => l.GetString(shownKey)).Returns("shown");

        CreateViewModel(def).InstabilityWarningTooltip.Should().Be("shown");
    }

    [Theory]
    [InlineData(null, null, "Card_Pill_InstalledUpToDate_Tooltip")]
    [InlineData("SomeCapability", null, "Card_Pill_Installed_Tooltip")]
    [InlineData(null, "SomeFeature", "Card_Pill_Installed_Tooltip")]
    public void InstalledStatusTooltip_Always_ClaimsUpToDateOnlyForItemsThatCanBeUpdated(
        string? capability, string? feature, string expectedKey)
    {
        var def = new ItemDefinition
        {
            Id = "a", Name = "A", Description = "", IsInstalled = true,
            CapabilityName = capability, OptionalFeatureName = feature,
        };

        CreateViewModel(def).InstalledStatusTooltip.Should().Be(expectedKey);
    }

    [Fact]
    public void HasInstabilityWarning_IsFalse_WhenUnset()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "" };
        var vm = CreateViewModel(def);
        vm.HasInstabilityWarning.Should().BeFalse();
    }

    [Fact]
    public void InstabilityWarningLabel_PullsLocalizedCardPillWarningKey()
    {
        // Localization mock in this fixture returns the key as the value, so a
        // matching key here just confirms the property reaches that key.
        var vm = CreateViewModel();
        vm.InstabilityWarningLabel.Should().Be("Card_Pill_Warning");
        _mockLocalization.Verify(l => l.GetString("Card_Pill_Warning"), Times.AtLeastOnce);
    }

    [Fact]
    public void InstabilityWarningTooltip_PullsLocalizedTooltipKey()
    {
        var vm = CreateViewModel();
        vm.InstabilityWarningTooltip.Should().Be("Card_Pill_InstabilityWarning_Tooltip");
        _mockLocalization.Verify(l => l.GetString("Card_Pill_InstabilityWarning_Tooltip"), Times.AtLeastOnce);
    }

    [Fact]
    public void InstabilityWarningProperties_FireOnLanguageChanged()
    {
        var vm = CreateViewModel();
        var changedProperties = new List<string>();
        vm.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName!);

        _mockLocalization.Raise(l => l.LanguageChanged += null, EventArgs.Empty);

        changedProperties.Should().Contain(nameof(vm.InstabilityWarningLabel));
        changedProperties.Should().Contain(nameof(vm.InstabilityWarningTooltip));
    }

    [Fact]
    public void DescriptionTooltip_AddsTheReinstallStatus_WhenCannotBeReinstalled()
    {
        _mockLocalization.Setup(l => l.GetString("Status_CannotReinstall")).Returns("Cannot reinstall");
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "Desc", CanBeReinstalled = false };
        var vm = CreateViewModel(def);
        vm.DescriptionTooltip.Should().Be("Desc" + Environment.NewLine + "Cannot reinstall");
    }

    [Fact]
    public void DescriptionTooltip_IsTheDescription_WhenCanBeReinstalled()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "Desc", CanBeReinstalled = true };
        var vm = CreateViewModel(def);
        vm.DescriptionTooltip.Should().Be("Desc");
    }

    [Fact]
    public void DescriptionTooltip_IsNull_WhenNothingToShow()
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "", CanBeReinstalled = true };
        var vm = CreateViewModel(def);
        vm.DescriptionTooltip.Should().BeNull();
    }

    private AppItemViewModel CreateInstalledWithUpdate(bool hasUpdate)
    {
        var def = new ItemDefinition { Id = "a", Name = "A", Description = "", IsInstalled = true };
        return CreateViewModel(def, new InstalledApp("a", "A", InstalledAppKind.Program)
        {
            Version = "1.0",
            AvailableVersion = hasUpdate ? "2.0" : null,
            UpdateVia = hasUpdate ? PackageSources.WinGet : PackageSources.None,
        });
    }

    private AppItemViewModel CreateViewModel(ItemDefinition definition, InstalledApp installed)
    {
        var vm = CreateViewModel(definition);
        vm.Installed = installed;
        return vm;
    }

    [Fact]
    public void IsInstalledUpToDate_IsTrue_WhenInstalledWithoutUpdate()
    {
        var vm = CreateInstalledWithUpdate(hasUpdate: false);
        vm.IsInstalledUpToDate.Should().BeTrue();
        vm.HasUpdate.Should().BeFalse();
    }

    [Fact]
    public void IsInstalledUpToDate_IsFalse_WhenInstalledWithUpdate()
    {
        var vm = CreateInstalledWithUpdate(hasUpdate: true);
        vm.IsInstalledUpToDate.Should().BeFalse();
        vm.HasUpdate.Should().BeTrue();
    }

    [Fact]
    public void IsInstalledUpToDate_IsFalse_WhenNotInstalled()
    {
        var vm = CreateViewModel();
        vm.IsInstalledUpToDate.Should().BeFalse();
    }

    [Fact]
    public void IsInstalledUpToDate_Notifies_WhenInstalledOrScanChanges()
    {
        var vm = CreateViewModel();
        var changed = new List<string>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        vm.IsInstalled = true;
        vm.Installed = new InstalledApp("a", "A", InstalledAppKind.Program) { UpdateVia = PackageSources.WinGet };

        changed.Count(n => n == nameof(vm.IsInstalledUpToDate)).Should().Be(2);
    }

    [Fact]
    public void StatusIcon_ShowsOneOfInstalledUpdateOrNotInstalled()
    {
        CreateInstalledWithUpdate(hasUpdate: true).StatusIcon.Should().Be(Icon.Clock);
        CreateInstalledWithUpdate(hasUpdate: false).StatusIcon.Should().Be(Icon.CheckmarkCircle);
        CreateViewModel().StatusIcon.Should().Be(Icon.DismissCircle);
        var withUpdate = CreateInstalledWithUpdate(hasUpdate: true);
        withUpdate.StatusTooltip.Should().Be(withUpdate.UpdateAvailableTooltip);
        CreateViewModel().StatusTooltip.Should().Be("Card_Pill_NotInstalled_Tooltip");
    }

    [Fact]
    public void StatusIcon_Notifies_WhenInstalledOrScanChanges()
    {
        var vm = CreateViewModel();
        var changed = new List<string>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        vm.IsInstalled = true;
        vm.Installed = new InstalledApp("a", "A", InstalledAppKind.Program) { UpdateVia = PackageSources.WinGet };

        changed.Count(n => n == nameof(vm.StatusIcon)).Should().Be(2);
        changed.Count(n => n == nameof(vm.StatusIconVariant)).Should().Be(2);
        changed.Count(n => n == nameof(vm.StatusTooltip)).Should().Be(2);
    }

    [Fact]
    public void StatusColumnText_ShowsUpdateAvailable_OnlyWhenThereIsAnUpdate()
    {
        CreateInstalledWithUpdate(hasUpdate: true).StatusColumnText.Should().Be("Card_Pill_UpdateAvailable");
        CreateInstalledWithUpdate(hasUpdate: false).StatusColumnText.Should().Be("Status_Installed");
    }

    [Fact]
    public void HasIcon_NullIconPath_IsFalse()
    {
        var def = new ItemDefinition
        {
            Id = "app1",
            Name = "App 1",
            Description = "",
            AppxPackageName = new[] { "Microsoft.App1" },
            IconPath = null,
        };
        var vm = CreateViewModel(def);

        vm.HasIcon.Should().BeFalse();
    }

    [Fact]
    public void HasIcon_PopulatedIconPath_IsTrue()
    {
        var def = new ItemDefinition
        {
            Id = "app1",
            Name = "App 1",
            Description = "",
            AppxPackageName = new[] { "Microsoft.App1" },
            IconPath = @"C:\Users\test\AppData\Local\Winhance\IconCache\Microsoft.App1_1.0.0.png",
        };
        var vm = CreateViewModel(def);

        vm.HasIcon.Should().BeTrue();
    }

    [Fact]
    public void IconSource_LightTheme_WithLightSibling_ResolvesLightPath()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), "WinhanceTest_" + Path.GetRandomFileName());
        Directory.CreateDirectory(tmpDir);
        try
        {
            var primaryPath = Path.Combine(tmpDir, "icon.f7a3.png");
            var lightPath = Path.Combine(tmpDir, "icon.f7a3.light.png");
            File.WriteAllBytes(primaryPath, MinimalPng());
            File.WriteAllBytes(lightPath, MinimalPng());

            var def = new ItemDefinition { Id = "x", Name = "X", Description = "X", IconPath = primaryPath };
            _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Light);

            var vm = CreateViewModel(def);

            vm.ResolvedIconPath.Should().Be(lightPath);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void IconSource_LightTheme_NoLightSibling_FallsBackToPrimary()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), "WinhanceTest_" + Path.GetRandomFileName());
        Directory.CreateDirectory(tmpDir);
        try
        {
            var primaryPath = Path.Combine(tmpDir, "icon.b8e1.png");
            File.WriteAllBytes(primaryPath, MinimalPng());

            var def = new ItemDefinition { Id = "x", Name = "X", Description = "X", IconPath = primaryPath };
            _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Light);

            var vm = CreateViewModel(def);
            vm.ResolvedIconPath.Should().Be(primaryPath);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void IconSource_DarkTheme_NoDarkSibling_UsesPrimary()
    {
        // Mono-light source (white): no .dark.png written; primary is the
        // correct dark-mode rendering.
        var tmpDir = Path.Combine(Path.GetTempPath(), "WinhanceTest_" + Path.GetRandomFileName());
        Directory.CreateDirectory(tmpDir);
        try
        {
            var primaryPath = Path.Combine(tmpDir, "icon.f7a3.png");
            var lightPath = Path.Combine(tmpDir, "icon.f7a3.light.png");
            File.WriteAllBytes(primaryPath, MinimalPng());
            File.WriteAllBytes(lightPath, MinimalPng());

            var def = new ItemDefinition { Id = "x", Name = "X", Description = "X", IconPath = primaryPath };
            _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Dark);

            var vm = CreateViewModel(def);
            vm.ResolvedIconPath.Should().Be(primaryPath);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void IconSource_DarkTheme_WithDarkSibling_ResolvesDarkPath()
    {
        // Mono-dark source (e.g. Xbox Game Bar #333): synthesizer wrote a
        // .dark.png; the VM must prefer it in dark mode.
        var tmpDir = Path.Combine(Path.GetTempPath(), "WinhanceTest_" + Path.GetRandomFileName());
        Directory.CreateDirectory(tmpDir);
        try
        {
            var primaryPath = Path.Combine(tmpDir, "icon.7c44.png");
            var lightPath = Path.Combine(tmpDir, "icon.7c44.light.png");
            var darkPath = Path.Combine(tmpDir, "icon.7c44.dark.png");
            File.WriteAllBytes(primaryPath, MinimalPng());
            File.WriteAllBytes(lightPath, MinimalPng());
            File.WriteAllBytes(darkPath, MinimalPng());

            var def = new ItemDefinition { Id = "x", Name = "X", Description = "X", IconPath = primaryPath };
            _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Dark);

            var vm = CreateViewModel(def);
            vm.ResolvedIconPath.Should().Be(darkPath);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void ResolvedIconPath_IsCachedUntilThemeOrIconChanges()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), "WinhanceTest_" + Path.GetRandomFileName());
        Directory.CreateDirectory(tmpDir);
        try
        {
            var primaryPath = Path.Combine(tmpDir, "icon.png");
            var lightPath = Path.Combine(tmpDir, "icon.light.png");
            var darkPath = Path.Combine(tmpDir, "icon.dark.png");
            File.WriteAllBytes(primaryPath, MinimalPng());
            File.WriteAllBytes(lightPath, MinimalPng());

            var def = new ItemDefinition { Id = "x", Name = "X", Description = "X", IconPath = primaryPath };
            _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Dark);
            var vm = CreateViewModel(def);
            vm.ResolvedIconPath.Should().Be(primaryPath);

            File.WriteAllBytes(darkPath, MinimalPng());
            vm.ResolvedIconPath.Should().Be(primaryPath);
            _mockThemeService.Verify(t => t.GetEffectiveTheme(), Times.Once);

            vm.NotifyIconChanged();
            vm.ResolvedIconPath.Should().Be(darkPath);

            _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Light);
            _mockThemeService.Raise(t => t.ThemeChanged += null, this, WinhanceTheme.LightNative);
            vm.ResolvedIconPath.Should().Be(lightPath);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void ResolvedIconPath_FollowsANewIconPath()
    {
        var def = new ItemDefinition { Id = "x", Name = "X", Description = "X", IconPath = "C:\\fake\\a.png" };
        _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Dark);
        var vm = CreateViewModel(def);
        vm.ResolvedIconPath.Should().Be("C:\\fake\\a.png");

        def.IconPath = "C:\\fake\\b.png";

        vm.ResolvedIconPath.Should().Be("C:\\fake\\b.png");
    }

    [Fact]
    public void ThemeChanged_RaisesPropertyChangedForIconSource()
    {
        var def = new ItemDefinition { Id = "x", Name = "X", Description = "X", IconPath = "C:\\fake\\icon.png" };
        _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Dark);

        var vm = CreateViewModel(def);

        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        _mockThemeService.Raise(t => t.ThemeChanged += null, this, WinhanceTheme.LightNative);

        raised.Should().Contain(nameof(AppItemViewModel.IconSource));
    }

    [Fact]
    public void Dispose_UnsubscribesFromThemeChanged()
    {
        var def = new ItemDefinition { Id = "x", Name = "X", Description = "X", IconPath = "C:\\fake\\icon.png" };
        _mockThemeService.Setup(t => t.GetEffectiveTheme()).Returns(ElementTheme.Dark);

        var vm = CreateViewModel(def);
        vm.Dispose();

        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        _mockThemeService.Raise(t => t.ThemeChanged += null, this, WinhanceTheme.LightNative);

        raised.Should().NotContain(nameof(AppItemViewModel.IconSource));
    }

    [Fact]
    public void IsUpdateIgnored_PendingUpdate_SuppressesUpdateAndShowsIgnoredBadge()
    {
        var def = new ItemDefinition { Id = "Python", Name = "Python", Description = "Python", IsInstalled = true };
        var vm = CreateViewModel(def);
        vm.Installed = new InstalledApp("winget:Python.Python.3.12", "Python", InstalledAppKind.Program)
        {
            Version = "3.12.0",
            AvailableVersion = "3.12.1",
            UpdateVia = PackageSources.WinGet,
        };

        vm.HasAvailableUpdate.Should().BeTrue();
        vm.HasUpdate.Should().BeTrue();
        vm.ShowUpdateIgnoredBadge.Should().BeFalse();
        vm.IsInstalledUpToDate.Should().BeFalse();
        vm.StatusColumnText.Should().Be("Card_Pill_UpdateAvailable");
        vm.StatusIconVariant.Should().Be(IconVariant.Color);

        vm.IsUpdateIgnored = true;

        vm.HasAvailableUpdate.Should().BeTrue();
        vm.HasUpdate.Should().BeFalse();
        vm.ShowUpdateIgnoredBadge.Should().BeTrue();
        vm.IsInstalledUpToDate.Should().BeFalse();
        vm.StatusColumnText.Should().Be("Card_Pill_UpdatesIgnored");
        vm.StatusIcon.Should().Be(Icon.Prohibited);
        vm.StatusIconVariant.Should().Be(IconVariant.Regular);
        vm.IgnoreUpdatesMenuText.Should().Be("SoftwareApps_Menu_AllowUpdates");
        vm.CanToggleIgnoreUpdates.Should().BeTrue();

        vm.AuthorsIntent = true;
        vm.CanToggleIgnoreUpdates.Should().BeFalse();

        vm.IsUpdateIgnored = false;
        vm.StatusIcon.Should().Be(Icon.Clock);
        vm.StatusIconVariant.Should().Be(IconVariant.Color);
    }

    [Fact]
    public void CanToggleIgnoreUpdates_ForCapabilityAndOptionalFeature_IsFalse()
    {
        var capability = CreateViewModel(new ItemDefinition
        {
            Id = "cap",
            Name = "OpenSSH Client",
            Description = "",
            CapabilityName = "OpenSSH.Client~~~~0.0.1.0",
            IsInstalled = true,
        });
        var feature = CreateViewModel(new ItemDefinition
        {
            Id = "feature",
            Name = "Hyper-V",
            Description = "",
            OptionalFeatureName = "Microsoft-Hyper-V",
            IsInstalled = true,
        });

        capability.CanToggleIgnoreUpdates.Should().BeFalse();
        feature.CanToggleIgnoreUpdates.Should().BeFalse();
    }

    [Fact]
    public void StoreCliUpdate_WithoutAvailableVersion_UsesUnknownVersionLabelAndTooltip()
    {
        _mockLocalization
            .Setup(l => l.GetString("Card_Pill_UpdateAvailable_UnknownVersion_Tooltip", "11.2610.25.0"))
            .Returns("A newer version is available, but its version number could not be determined. You have 11.2610.25.0.");
        var def = new ItemDefinition { Id = "snip", Name = "Snipping Tool", Description = "", IsInstalled = true };
        var vm = CreateViewModel(def, new InstalledApp("appx:Microsoft.ScreenSketch_8wekyb3d8bbwe", "Snipping Tool", InstalledAppKind.StoreApp)
        {
            Version = "11.2610.25.0",
            AvailableVersion = null,
            UpdateVia = PackageSources.MsStore,
        });

        vm.HasUpdate.Should().BeTrue();
        vm.AvailableVersion.Should().Be("AppUpdate_UnknownVersion");
        vm.UpdateAvailableTooltip.Should().Be("A newer version is available, but its version number could not be determined. You have 11.2610.25.0.");
    }

    // PNG-ish junk: the tests only inspect BitmapImage.UriSource.LocalPath, so the decoder never runs over these bytes.
    private static byte[] MinimalPng() => new byte[]
    {
        0x89,0x50,0x4E,0x47,0x0D,0x0A,0x1A,0x0A,
        0x00,0x00,0x00,0x0D,0x49,0x48,0x44,0x52,
        0x00,0x00,0x00,0x01,0x00,0x00,0x00,0x01,
        0x08,0x06,0x00,0x00,0x00,0x1F,0x15,0xC4,
        0x89,0x00,0x00,0x00,0x0D,0x49,0x44,0x41,
        0x54,0x78,0x9C,0x62,0x00,0x01,0x00,0x00,
        0x05,0x00,0x01,0x0D,0x0A,0x2D,0xB4,0x00,
        0x00,0x00,0x00,0x49,0x45,0x4E,0x44,0xAE,
        0x42,0x60,0x82
    };
}
