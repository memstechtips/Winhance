using Moq;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Events;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Selections;
using Winhance.TestSupport;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Models;
using Winhance.UI.Features.Optimize.ViewModels;

namespace Winhance.UI.Tests.Helpers;

public static class DispatcherMock
{
    public static Mock<IDispatcherService> Inline(
        this Mock<IDispatcherService> mock,
        bool runWithContext = false,
        bool withEnqueue = true,
        bool withDebounce = false,
        bool syncAsync = false)
    {
        mock.Setup(d => d.RunOnUIThread(It.IsAny<Action>()))
            .Callback<Action>(action => action());
        if (syncAsync)
        {
            mock.Setup(d => d.RunOnUIThreadAsync(It.IsAny<Func<Task>>()))
                .Callback<Func<Task>>(f => f().GetAwaiter().GetResult())
                .Returns(Task.CompletedTask);
        }
        else
        {
            mock.Setup(d => d.RunOnUIThreadAsync(It.IsAny<Func<Task>>()))
                .Returns<Func<Task>>(asyncAction => asyncAction());
        }
        if (runWithContext)
        {
            mock.Setup(d => d.RunOnUIThreadWithContextAsync(It.IsAny<Func<Task>>()))
                .Callback<Func<Task>>(f => f().GetAwaiter().GetResult())
                .Returns(Task.CompletedTask);
        }
        if (withEnqueue)
        {
            mock.Setup(d => d.Enqueue(It.IsAny<Action>()))
                .Callback<Action>(action => action());
        }
        if (withDebounce)
        {
            mock.Setup(d => d.CreateDebounceTimer(It.IsAny<TimeSpan>(), It.IsAny<Action>()))
                .Returns<TimeSpan, Action>((_, tick) =>
                {
                    var timer = new Mock<IDebounceTimer>();
                    timer.Setup(t => t.Restart()).Callback(tick);
                    return timer.Object;
                });
        }
        return mock;
    }
}

public sealed class SettingItemTestHarness
{
    public Mock<ISettingApplicationService> ApplyService { get; } = new();
    public Mock<ILogService> LogService { get; } = new();
    public Mock<IDispatcherService> DispatcherService { get; } = new();
    public Mock<IDialogService> DialogService { get; } = new();
    public Mock<ILocalizationService> LocalizationService { get; } = new();
    public Mock<IApplicationModeService> ModeService { get; } = new();
    public Mock<IFilePickerService> FilePicker { get; } = new();
    public Mock<ISettingDependencyService> DependencyService { get; } = new();
    public Mock<IEventBus> EventBus { get; } = new();
    public Dictionary<string, SettingChoice> Authored { get; } = new();

    public SettingItemTestHarness(bool passThroughLocalization = true, bool inlineDispatcher = false)
    {
        if (passThroughLocalization)
            LocalizationService.PassThrough();
        if (inlineDispatcher)
            DispatcherService.Inline(withEnqueue: false);
    }

    public SettingItemTestHarness UseBuilderMode(BuilderTarget target = BuilderTarget.Config, bool recordGetEdits = true)
    {
        ModeService.SetupGet(m => m.CurrentMode).Returns(WinhanceMode.Builder);
        ModeService.SetupGet(m => m.CurrentBuilderTarget).Returns(target);
        ModeService.Setup(m => m.RecordBuilderEdit(It.IsAny<SettingChoice>()))
            .Callback<SettingChoice>(e => Authored[e.SettingId] = e);
        ModeService.Setup(m => m.GetBuilderEdit(It.IsAny<string>()))
            .Returns<string>(id => Authored.TryGetValue(id, out var e) ? e : null);
        if (recordGetEdits)
            ModeService.Setup(m => m.GetBuilderEdits()).Returns(() => Authored.Values.ToList());
        ModeService.Setup(m => m.IsIncluded(It.IsAny<string>())).Returns(true);
        return this;
    }

    public SettingItemViewModel Create(
        SettingItemViewModelConfig config,
        bool withMode = true,
        bool withFilePicker = false,
        bool withDependency = false,
        bool withEventBus = false,
        IFilePickerService? customPicker = null) =>
        new(
            config,
            SettingWriteStrategies.Selector(
                ApplyService.Object, DialogService.Object, LocalizationService.Object,
                LogService.Object, withMode ? ModeService.Object : null),
            LogService.Object,
            DispatcherService.Object,
            DialogService.Object,
            LocalizationService.Object,
            null,
            null,
            null,
            withMode ? ModeService.Object : null,
            customPicker ?? (withFilePicker ? FilePicker.Object : null),
            dependencyService: withDependency ? DependencyService.Object : null,
            eventBus: withEventBus ? EventBus.Object : null);

    public SettingItemViewModel Create(
        Setting setting,
        InputType inputType,
        bool isSelected = false,
        bool withMode = true,
        bool withFilePicker = false,
        IFilePickerService? customPicker = null) =>
        Create(new SettingItemViewModelConfig
        {
            Setting = setting,
            SettingId = setting.Id,
            Name = setting.Display.Name.Value,
            Description = setting.Display.Description.Value,
            InputType = inputType,
            IsSelected = isSelected,
        }, withMode: withMode, withFilePicker: withFilePicker, customPicker: customPicker);
}
