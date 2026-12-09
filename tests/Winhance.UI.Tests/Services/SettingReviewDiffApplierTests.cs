using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Catalog;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Models;
using Winhance.UI.Features.Common.Services;
using Winhance.UI.Features.Optimize.ViewModels;
using System.Collections.ObjectModel;
using Xunit;
using Winhance.TestSupport;

namespace Winhance.UI.Tests.Services;

public class SettingReviewDiffApplierTests
{
    private readonly Mock<IConfigReviewModeService> _mockConfigReviewModeService = new();
    private readonly Mock<IConfigReviewDiffService> _mockConfigReviewDiffService = new();
    private readonly Mock<ILocalizationService> _mockLocalizationService = new();
    private readonly Mock<ISettingApplicationService> _mockSettingApplicationService = new();
    private readonly Mock<ILogService> _mockLogService = new();
    private readonly Mock<IDispatcherService> _mockDispatcher = new();
    private readonly Mock<IDialogService> _mockDialogService = new();

    public SettingReviewDiffApplierTests()
    {
        _mockDispatcher
            .Setup(d => d.RunOnUIThread(It.IsAny<Action>()))
            .Callback<Action>(action => action());

        _mockDispatcher
            .Setup(d => d.RunOnUIThreadAsync(It.IsAny<Func<Task>>()))
            .Returns<Func<Task>>(action => action());

        _mockLocalizationService
            .Setup(l => l.GetString(It.IsAny<string>()))
            .Returns((string key) => key);
        // Mirrors the stub above onto TryGetString - an unstubbed Moq answers "missing" for every key.
        _mockLocalizationService.MirrorTryGetString();

        _mockLocalizationService
            .Setup(l => l.GetString("Review_Mode_Diff_Toggle"))
            .Returns("Current: {0} -> Config: {1}");

        _mockLocalizationService
            .Setup(l => l.GetString("Common_On"))
            .Returns("On");

        _mockLocalizationService
            .Setup(l => l.GetString("Common_Off"))
            .Returns("Off");
    }

    private SettingReviewDiffApplier CreateService()
    {
        return new SettingReviewDiffApplier(
            _mockConfigReviewModeService.Object,
            _mockConfigReviewDiffService.Object,
            _mockLocalizationService.Object);
    }

    private SettingItemViewModel CreateSettingViewModel(
        string settingId = "test-setting",
        string name = "Test Setting",
        InputType inputType = InputType.Toggle,
        bool isSelected = false,
        object? selectedValue = null,
        Setting? setting = null,
        string onText = "On",
        string offText = "Off")
    {
        var config = new SettingItemViewModelConfig
        {
            Setting = setting ?? new Setting
            {
                Id = settingId,
                Display = new() { Name = TestKeys.Of(name), Description = TestKeys.Of("Test") },
                Numeric = inputType == InputType.NumericRange ? new Numeric { Min = 0, Max = 100 } : null,
            },
            SettingId = settingId,
            Name = name,
            Description = "Test",
            InputType = inputType,
            IsSelected = isSelected,
            OnText = onText,
            OffText = offText
        };

        var vm = new SettingItemViewModel(
            config,
            SettingWriteStrategies.Selector(
                _mockSettingApplicationService.Object, _mockDialogService.Object, _mockLocalizationService.Object, _mockLogService.Object),
            _mockLogService.Object,
            _mockDispatcher.Object,
            _mockDialogService.Object,
            _mockLocalizationService.Object);

        if (selectedValue != null)
            vm.SelectedValue = selectedValue;

        return vm;
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_WhenNoActiveConfig_DoesNothing()
    {
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig)
            .Returns((WinhanceConfigFile?)null);

        var vm = CreateSettingViewModel();
        var state = new SettingStateResult { IsEnabled = true };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.IsInReviewMode.Should().BeFalse();
        vm.HasReviewDiff.Should().BeFalse();
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_WithExistingDiff_SetsReviewModeProperties()
    {
        var activeConfig = new WinhanceConfigFile();
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);

        var diff = new ConfigReviewDiff
        {
            SettingId = "test-setting",
            CurrentValueDisplay = "Off",
            ConfigValueDisplay = "On",
            IsReviewed = false,
            IsApproved = false
        };
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("test-setting"))
            .Returns(diff);

        var vm = CreateSettingViewModel();
        var state = new SettingStateResult { IsEnabled = false };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.IsInReviewMode.Should().BeTrue();
        vm.HasReviewDiff.Should().BeTrue();
        vm.ReviewDiffMessage.Should().Contain("Off").And.Contain("On");
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_AppliedTwice_ForwardsEachApprovalOnce()
    {
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(new WinhanceConfigFile());
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("test-setting"))
            .Returns(new ConfigReviewDiff { SettingId = "test-setting", CurrentValueDisplay = "Off", ConfigValueDisplay = "On" });
        var vm = CreateSettingViewModel();
        var service = CreateService();

        service.ApplyReviewDiffToViewModel(vm, new SettingStateResult());
        service.ApplyReviewDiffToViewModel(vm, new SettingStateResult());
        vm.IsReviewApproved = true;

        _mockConfigReviewDiffService.Verify(d => d.SetSettingApproval("test-setting", true), Times.Once);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_WithExistingDiff_ActionSetting_ShowsActionMessage()
    {
        var activeConfig = new WinhanceConfigFile();
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);

        var diff = new ConfigReviewDiff
        {
            SettingId = "taskbar-clean",
            IsActionSetting = true,
            ActionConfirmationMessage = "Clean the taskbar?",
            CurrentValueDisplay = "",
            ConfigValueDisplay = ""
        };
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("taskbar-clean"))
            .Returns(diff);

        var vm = CreateSettingViewModel(settingId: "taskbar-clean", name: "Clean Taskbar");
        var state = new SettingStateResult();

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeTrue();
        vm.ReviewDiffMessage.Should().Be("Clean the taskbar?");
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_WithReviewedApprovedDiff_RestoresDecisionState()
    {
        var activeConfig = new WinhanceConfigFile();
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);

        var diff = new ConfigReviewDiff
        {
            SettingId = "test-setting",
            CurrentValueDisplay = "Off",
            ConfigValueDisplay = "On",
            IsReviewed = true,
            IsApproved = true
        };
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("test-setting"))
            .Returns(diff);

        var vm = CreateSettingViewModel();
        var state = new SettingStateResult { IsEnabled = false };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.IsReviewApproved.Should().BeTrue();
        vm.IsReviewRejected.Should().BeFalse();
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_WithReviewedRejectedDiff_RestoresDecisionState()
    {
        var activeConfig = new WinhanceConfigFile();
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);

        var diff = new ConfigReviewDiff
        {
            SettingId = "test-setting",
            CurrentValueDisplay = "Off",
            ConfigValueDisplay = "On",
            IsReviewed = true,
            IsApproved = false
        };
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("test-setting"))
            .Returns(diff);

        var vm = CreateSettingViewModel();
        var state = new SettingStateResult { IsEnabled = false };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.IsReviewRejected.Should().BeTrue();
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_SettingNotInConfig_OnlySetsReviewMode()
    {
        var activeConfig = new WinhanceConfigFile();
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("test-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel();
        var state = new SettingStateResult { IsEnabled = true };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.IsInReviewMode.Should().BeTrue();
        vm.HasReviewDiff.Should().BeFalse();
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_Toggle_WithDiff_RegistersDiff()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "test-setting",
                                Name = "Test",
                                IsSelected = true,
                                InputType = InputType.Toggle
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("test-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel();
        var state = new SettingStateResult { IsEnabled = false };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeTrue();
        vm.ReviewDiffMessage.Should().Contain("Off").And.Contain("On");

        _mockConfigReviewDiffService.Verify(
            d => d.RegisterDiff(It.Is<ConfigReviewDiff>(diff =>
                diff.SettingId == "test-setting" &&
                diff.FeatureModuleId == "Privacy")),
            Times.Once);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_CheckBox_WithDiff_UsesTheCardsOwnTexts()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "check-setting",
                                Name = "Check",
                                IsSelected = true,
                                InputType = InputType.CheckBox
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("check-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "check-setting",
            name: "Check",
            inputType: InputType.CheckBox,
            onText: "Checked",
            offText: "Unchecked");
        var state = new SettingStateResult { IsEnabled = false };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeTrue();
        vm.ReviewDiffMessage.Should().Be("Current: Unchecked -> Config: Checked");
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_Toggle_NoDiff_DoesNotRegister()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Privacy"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "test-setting",
                                Name = "Test",
                                IsSelected = true,
                                InputType = InputType.Toggle
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("test-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(isSelected: true);
        var state = new SettingStateResult { IsEnabled = true };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeFalse();
        _mockConfigReviewDiffService.Verify(
            d => d.RegisterDiff(It.IsAny<ConfigReviewDiff>()),
            Times.Never);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_Selection_WithDifferentIndex_RegistersDiff()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Taskbar"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "selection-setting",
                                Name = "Selection",
                                InputType = InputType.Selection,
                                SelectedIndex = 2
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("selection-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "selection-setting",
            name: "Selection",
            inputType: InputType.Selection,
            selectedValue: 0);

        vm.ComboBoxOptions = new ObservableCollection<ComboBoxDisplayOption>
        {
            new ComboBoxDisplayOption("Option A", 0),
            new ComboBoxDisplayOption("Option B", 1),
            new ComboBoxDisplayOption("Option C", 2)
        };

        var state = new SettingStateResult { CurrentValue = 0 };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeTrue();
        _mockConfigReviewDiffService.Verify(
            d => d.RegisterDiff(It.Is<ConfigReviewDiff>(diff =>
                diff.SettingId == "selection-setting")),
            Times.Once);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_KeyedSelection_WithLegacyIndexInConfig_NoDiff()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Taskbar"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "fake-keyed",
                                Name = "Keyed",
                                InputType = InputType.Selection,
                                SelectedIndex = 1
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("fake-keyed"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "fake-keyed",
            name: "Keyed",
            inputType: InputType.Selection,
            setting: FakeOptionProvider.SettingFor());

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, new SettingStateResult());

        vm.HasReviewDiff.Should().BeFalse();
        _mockConfigReviewDiffService.Verify(
            d => d.RegisterDiff(It.IsAny<ConfigReviewDiff>()), Times.Never);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_Selection_SameIndex_NoDiff()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Taskbar"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "selection-setting",
                                Name = "Selection",
                                InputType = InputType.Selection,
                                SelectedIndex = 1
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("selection-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "selection-setting",
            name: "Selection",
            inputType: InputType.Selection,
            selectedValue: 1);

        vm.ComboBoxOptions = new ObservableCollection<ComboBoxDisplayOption>
        {
            new ComboBoxDisplayOption("Option A", 0),
            new ComboBoxDisplayOption("Option B", 1)
        };

        var state = new SettingStateResult { CurrentValue = 1 };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeFalse();
    }

    [Theory]
    [InlineData("192.168.10.1", false)]
    [InlineData("10.0.0.1", true)]
    public void ApplyReviewDiffToViewModel_Selection_CustomValues_DiffOnlyWhenThePcReadsOtherValues(string pcServer, bool expectDiff)
    {
        var activeConfig = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Taskbar"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "selection-setting",
                                Name = "Selection",
                                InputType = InputType.Selection,
                                CustomStateValues = new Dictionary<string, object> { ["Preferred"] = "192.168.10.1" }
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("selection-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "selection-setting",
            name: "Selection",
            inputType: InputType.Selection,
            selectedValue: ComboBoxConstants.CustomStateIndex);

        vm.ComboBoxOptions = new ObservableCollection<ComboBoxDisplayOption>
        {
            new ComboBoxDisplayOption("Option A", 0),
            new ComboBoxDisplayOption("Option B", 1)
        };

        var state = new SettingStateResult
        {
            CurrentValue = ComboBoxConstants.CustomStateIndex,
            Readings = new Dictionary<string, object?> { ["Preferred"] = pcServer },
        };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().Be(expectDiff);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_Selection_WithNullSelectedIndex_NoDiff()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Power"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "selection-setting",
                                Name = "Selection",
                                InputType = InputType.Selection,
                                SelectedIndex = null
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("selection-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "selection-setting",
            name: "Selection",
            inputType: InputType.Selection,
            selectedValue: 0);

        var state = new SettingStateResult { CurrentValue = 0 };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeFalse();
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_FindsSettingInCustomizeSection()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Customize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["WindowsTheme"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "theme-setting",
                                Name = "Theme",
                                IsSelected = true,
                                InputType = InputType.Toggle
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("theme-setting"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(settingId: "theme-setting", name: "Theme");
        var state = new SettingStateResult { IsEnabled = false };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeTrue();
        _mockConfigReviewDiffService.Verify(
            d => d.RegisterDiff(It.Is<ConfigReviewDiff>(diff =>
                diff.FeatureModuleId == "WindowsTheme")),
            Times.Once);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_NumericRange_WithACValueDiff_SetsHasReviewDiff()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Power"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "numeric-power",
                                Name = "Numeric Power",
                                InputType = InputType.NumericRange,
                                PowerSettings = new Dictionary<string, object>
                                {
                                    ["ACValue"] = 60
                                }
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("numeric-power"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "numeric-power",
            name: "Numeric Power",
            inputType: InputType.NumericRange);
        vm.NumericValue = 30;

        var state = new SettingStateResult { CurrentValue = 30 };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeTrue();
        vm.ReviewDiffMessage.Should().Contain("30").And.Contain("60");
        _mockConfigReviewDiffService.Verify(
            d => d.RegisterDiff(It.Is<ConfigReviewDiff>(diff =>
                diff.SettingId == "numeric-power" &&
                diff.FeatureModuleId == "Power")),
            Times.Once);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_NumericRange_SameACValue_NoReviewDiff()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Power"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "numeric-same",
                                Name = "Numeric Same",
                                InputType = InputType.NumericRange,
                                PowerSettings = new Dictionary<string, object>
                                {
                                    ["ACValue"] = 30
                                }
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("numeric-same"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "numeric-same",
            name: "Numeric Same",
            inputType: InputType.NumericRange);
        vm.NumericValue = 30;

        var state = new SettingStateResult { CurrentValue = 30 };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeFalse();
        _mockConfigReviewDiffService.Verify(
            d => d.RegisterDiff(It.IsAny<ConfigReviewDiff>()),
            Times.Never);
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_NumericRange_NoPowerSettings_NoReviewDiff()
    {
        var activeConfig = new WinhanceConfigFile
        {
            Optimize = new FeatureGroupSection
            {
                Features = new Dictionary<string, ConfigSection>
                {
                    ["Power"] = new ConfigSection
                    {
                        Items = new List<ConfigurationItem>
                        {
                            new ConfigurationItem
                            {
                                Id = "numeric-nopower",
                                Name = "Numeric No Power",
                                InputType = InputType.NumericRange,
                                PowerSettings = null
                            }
                        }
                    }
                }
            }
        };
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("numeric-nopower"))
            .Returns((ConfigReviewDiff?)null);

        var vm = CreateSettingViewModel(
            settingId: "numeric-nopower",
            name: "Numeric No Power",
            inputType: InputType.NumericRange);
        vm.NumericValue = 50;

        var state = new SettingStateResult { CurrentValue = 50 };

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.HasReviewDiff.Should().BeFalse();
    }

    [Fact]
    public void ApplyReviewDiffToViewModel_Action_InConfig_SetsReviewMode()
    {
        var activeConfig = new WinhanceConfigFile();
        _mockConfigReviewModeService.Setup(r => r.ActiveConfig).Returns(activeConfig);

        var diff = new ConfigReviewDiff
        {
            SettingId = "taskbar-clean",
            IsActionSetting = true,
            ActionConfirmationMessage = "Apply taskbar cleanup?",
            CurrentValueDisplay = "",
            ConfigValueDisplay = "",
            IsReviewed = false,
            IsApproved = false
        };
        _mockConfigReviewDiffService
            .Setup(d => d.GetDiffForSetting("taskbar-clean"))
            .Returns(diff);

        var vm = CreateSettingViewModel(
            settingId: "taskbar-clean",
            name: "Clean Taskbar",
            inputType: InputType.Action);

        var state = new SettingStateResult();

        var service = CreateService();
        service.ApplyReviewDiffToViewModel(vm, state);

        vm.IsInReviewMode.Should().BeTrue();
        vm.HasReviewDiff.Should().BeTrue();
        vm.ReviewDiffMessage.Should().Be("Apply taskbar cleanup?");
    }
}
