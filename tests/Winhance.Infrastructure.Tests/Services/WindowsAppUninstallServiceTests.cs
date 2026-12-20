using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Enums;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.Infrastructure.Features.SoftwareApps.Services;
using Xunit;

namespace Winhance.Infrastructure.Tests.Services;

public class WindowsAppUninstallServiceTests
{
    private readonly Mock<ILogService> _logService = new();
    private readonly Mock<IBloatRemovalService> _bloatRemovalService = new();
    private readonly Mock<IBackgroundTaskService> _backgroundTaskService = new();
    private readonly Mock<IMultiScriptProgressService> _multiScriptProgressService = new();
    private readonly Mock<IChangeHistoryService> _changeHistoryService = new();
    private readonly Mock<ISettingApplicationService> _settingApplicationService = new();
    private readonly Mock<IPendingRestartService> _pendingRestartService = new();

    public WindowsAppUninstallServiceTests()
    {
        _backgroundTaskService.Setup(x => x.GetMode()).Returns(KeepRemovedMode.Scripts);
        _backgroundTaskService.Setup(x => x.GetKeptApps()).Returns([]);
        _backgroundTaskService.Setup(x => x.AddKeptAppsAsync(It.IsAny<IEnumerable<string>>())).ReturnsAsync(OperationResult.Succeeded());
    }

    private WindowsAppUninstallService CreateSut() => new(
        _logService.Object,
        _bloatRemovalService.Object,
        _backgroundTaskService.Object,
        _multiScriptProgressService.Object,
        _changeHistoryService.Object,
        _settingApplicationService.Object,
        _pendingRestartService.Object);

    private void SetupMultiScript()
    {
        _multiScriptProgressService.Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>())).Returns(new CancellationTokenSource());
        _multiScriptProgressService.Setup(x => x.CreateScriptProgress(It.IsAny<int>())).Returns(new Progress<TaskProgressDetail>());
    }

    private static readonly ItemDefinition GameBar = new()
    {
        Id = "windows-app-xbox-game-bar", Name = "Xbox Game Bar", Description = "", AppxPackageName = ["Microsoft.XboxGamingOverlay"]
    };

    private static readonly ItemDefinition Cortana = new()
    {
        Id = "windows-app-cortana", Name = "Cortana", Description = "", AppxPackageName = ["Microsoft.549981C3F5F10"]
    };

    private static readonly ItemDefinition Widgets = new()
    {
        Id = "windows-app-widgets", Name = "Widgets", Description = "", AppxPackageName = ["MicrosoftWindows.Client.WebExperience"],
        RequiresExplorerRestart = true
    };

    private void BloatRemovalReturns(RemovalOutcome outcome) =>
        _bloatRemovalService
            .Setup(x => x.ExecuteBloatRemovalAsync(
                It.IsAny<List<ItemDefinition>>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(outcome);

    private void VerifyGameDvrTurnedOff(Times times) =>
        _settingApplicationService.Verify(
            x => x.ApplySettingAsync(It.Is<ApplySettingRequest>(r => r.SettingId == GameBarRemoval.GameDvrSettingId && !r.Enable)),
            times);

    [Fact]
    public async Task UninstallAppsInParallelAsync_RemovingWidgets_RaisesTheExplorerRestartBar()
    {
        SetupMultiScript();
        BloatRemovalReturns(RemovalOutcome.Success);

        await CreateSut().UninstallAppsInParallelAsync([Cortana, Widgets]);

        _pendingRestartService.Verify(p => p.Register("windows-app-widgets"), Times.Once);
        _pendingRestartService.Verify(p => p.Register("windows-app-cortana"), Times.Never);
    }

    [Theory]
    [InlineData(RemovalOutcome.DeferredToScheduledTask)]
    [InlineData(RemovalOutcome.Failed)]
    public async Task UninstallAppsInParallelAsync_UnfinishedWidgetsRemoval_RaisesNoBar(RemovalOutcome outcome)
    {
        SetupMultiScript();
        BloatRemovalReturns(outcome);

        await CreateSut().UninstallAppsInParallelAsync([Widgets]);

        _pendingRestartService.Verify(p => p.Register(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_RemovingOtherApps_LeavesGameDvrAlone()
    {
        SetupMultiScript();
        BloatRemovalReturns(RemovalOutcome.Success);

        await CreateSut().UninstallAppsInParallelAsync([Cortana]);

        _settingApplicationService.Verify(x => x.ApplySettingAsync(It.IsAny<ApplySettingRequest>()), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_FailedGameBarRemoval_LeavesGameDvrAlone()
    {
        SetupMultiScript();
        BloatRemovalReturns(RemovalOutcome.Failed);

        await CreateSut().UninstallAppsInParallelAsync([GameBar]);

        _settingApplicationService.Verify(x => x.ApplySettingAsync(It.IsAny<ApplySettingRequest>()), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_RemovingGameBar_TurnsGameDvrOff()
    {
        _settingApplicationService.Setup(x => x.ApplySettingAsync(It.IsAny<ApplySettingRequest>()))
            .ReturnsAsync(OperationResult.Succeeded());
        SetupMultiScript();
        BloatRemovalReturns(RemovalOutcome.Success);

        await CreateSut().UninstallAppsInParallelAsync([Cortana, GameBar]);

        VerifyGameDvrTurnedOff(Times.Once());
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_GameDvrFailure_DoesNotFailTheRemoval()
    {
        _settingApplicationService.Setup(x => x.ApplySettingAsync(It.IsAny<ApplySettingRequest>()))
            .ThrowsAsync(new InvalidOperationException("registry locked"));
        SetupMultiScript();
        BloatRemovalReturns(RemovalOutcome.Success);

        var result = await CreateSut().UninstallAppsInParallelAsync([GameBar]);

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_EdgeAndWebView2Together_RunOneScriptAndLogBoth()
    {
        var edge = new ItemDefinition { Id = "windows-app-edge", Name = "Edge", Description = "", RemovalScript = () => "edge", RemovalScriptName = "EdgeRemoval" };
        var webView = new ItemDefinition { Id = "windows-app-edge-webview", Name = "WebView2", Description = "", RemovalScript = () => "full", RemovalScriptName = "EdgeRemoval", AlsoRemoves = ["windows-app-edge"] };
        SetupMultiScript();
        _bloatRemovalService
            .Setup(x => x.ExecuteDedicatedScriptAsync(It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.Success);

        var result = await CreateSut().UninstallAppsInParallelAsync([edge, webView]);

        result.Success.Should().BeTrue();
        _bloatRemovalService.Verify(
            x => x.ExecuteDedicatedScriptAsync(It.IsAny<ItemDefinition>(), It.IsAny<IProgress<TaskProgressDetail>?>(), It.IsAny<CancellationToken>()),
            Times.Once);
        _bloatRemovalService.Verify(
            x => x.ExecuteDedicatedScriptAsync(webView, It.IsAny<IProgress<TaskProgressDetail>?>(), It.IsAny<CancellationToken>()),
            Times.Once);
        _changeHistoryService.Verify(x => x.LogAppChange("Edge", AppChangeKind.Removed), Times.Once);
        _changeHistoryService.Verify(x => x.LogAppChange("WebView2", AppChangeKind.Removed), Times.Once);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_SaveRemovalScripts_WinhanceMode_RecordsTheAppsAndWritesNoScripts()
    {
        _backgroundTaskService.Setup(x => x.GetMode()).Returns(KeepRemovedMode.Winhance);
        var apps = new List<ItemDefinition>
        {
            new() { Id = "app1", Name = "App1", Description = "Desc1", AppxPackageName = ["Microsoft.App1"] }
        };
        SetupMultiScript();
        BloatRemovalReturns(RemovalOutcome.Success);

        await CreateSut().UninstallAppsInParallelAsync(apps, saveRemovalScripts: true);

        _backgroundTaskService.Verify(x => x.AddKeptAppsAsync(It.Is<IEnumerable<string>>(ids => ids.Single() == "app1")), Times.Once);
        _bloatRemovalService.Verify(x => x.PersistRemovalScriptsAsync(It.IsAny<List<ItemDefinition>>()), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_DontSaveRemovalScripts_WinhanceMode_StopsKeepingThemWithoutTouchingScripts()
    {
        _backgroundTaskService.Setup(x => x.GetMode()).Returns(KeepRemovedMode.Winhance);
        var apps = new List<ItemDefinition>
        {
            new() { Id = "app1", Name = "App1", Description = "Desc1", AppxPackageName = ["Microsoft.App1"] }
        };
        SetupMultiScript();
        BloatRemovalReturns(RemovalOutcome.Success);

        await CreateSut().UninstallAppsInParallelAsync(apps, saveRemovalScripts: false);

        _backgroundTaskService.Verify(x => x.RemoveKeptApp("app1"), Times.Once);
        _bloatRemovalService.Verify(x => x.CleanupAllRemovalArtifactsAsync(), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_DontSaveRemovalScripts_LeavesUnrelatedKeptAppsAlone()
    {
        _backgroundTaskService.Setup(x => x.GetKeptApps()).Returns([new KeptApp("other", "Other", null, 0)]);
        SetupMultiScript();
        BloatRemovalReturns(RemovalOutcome.Success);

        await CreateSut().UninstallAppsInParallelAsync([Cortana], saveRemovalScripts: false);

        _bloatRemovalService.Verify(x => x.CleanupAllRemovalArtifactsAsync(), Times.Never);
        _bloatRemovalService.Verify(x => x.RemoveItemsFromScriptAsync(It.Is<List<ItemDefinition>>(items => items.Count == 1 && items[0].Id == Cortana.Id)), Times.Once);
        _backgroundTaskService.Verify(x => x.RemoveKeptApp("other"), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_OperationCancelled_ReturnsCancelled()
    {
        var apps = new List<ItemDefinition>
        {
            new() { Id = "app1", Name = "App1", Description = "Desc1", AppxPackageName = ["Microsoft.App1"] }
        };
        SetupMultiScript();

        _bloatRemovalService
            .Setup(x => x.ExecuteBloatRemovalAsync(
                It.IsAny<List<ItemDefinition>>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        var result = await CreateSut().UninstallAppsInParallelAsync(apps);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("cancelled");
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_EmptyList_ReturnsFailed()
    {
        var sut = CreateSut();

        var result = await sut.UninstallAppsInParallelAsync(new List<ItemDefinition>());

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("No apps provided");
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_NullList_ReturnsFailed()
    {
        var sut = CreateSut();

        var result = await sut.UninstallAppsInParallelAsync(null!);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("No apps provided");
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_RegularApps_ExecutesBloatRemovalInParallel()
    {
        var sut = CreateSut();
        var apps = new List<ItemDefinition>
        {
            new() { Id = "app1", Name = "App1", Description = "Desc1", AppxPackageName = ["Microsoft.App1"] },
            new() { Id = "app2", Name = "App2", Description = "Desc2", AppxPackageName = ["Microsoft.App2"] }
        };

        var cts = new CancellationTokenSource();
        _multiScriptProgressService
            .Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>()))
            .Returns(cts);

        _multiScriptProgressService
            .Setup(x => x.CreateScriptProgress(It.IsAny<int>()))
            .Returns(new Progress<TaskProgressDetail>());

        _bloatRemovalService
            .Setup(x => x.ExecuteBloatRemovalAsync(
                It.IsAny<List<ItemDefinition>>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.Success);

        var result = await sut.UninstallAppsInParallelAsync(apps);

        result.Success.Should().BeTrue();
        result.Result.Should().Be(2);
        _multiScriptProgressService.Verify(x => x.CompleteMultiScriptTask(), Times.Once);
    }

    [Theory]
    [InlineData(false, false, "DONE: nothing to remove, none of the 2 apps were installed")]
    [InlineData(true, false, "DONE: removed 1 of 2 apps, the rest were not installed")]
    [InlineData(true, true, "DONE: removed 2 apps")]
    public async Task UninstallAppsInParallelAsync_LogsOnlyTheAppsThatWereInstalled(bool firstInstalled, bool secondInstalled, string expected)
    {
        var apps = new List<ItemDefinition>
        {
            new() { Id = "app1", Name = "App1", Description = "Desc1", AppxPackageName = ["Microsoft.App1"], IsInstalled = firstInstalled },
            new() { Id = "app2", Name = "App2", Description = "Desc2", AppxPackageName = ["Microsoft.App2"], IsInstalled = secondInstalled }
        };
        _multiScriptProgressService
            .Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>()))
            .Returns(new CancellationTokenSource());
        _multiScriptProgressService
            .Setup(x => x.CreateScriptProgress(It.IsAny<int>()))
            .Returns(new Progress<TaskProgressDetail>());
        _bloatRemovalService
            .Setup(x => x.ExecuteBloatRemovalAsync(
                It.IsAny<List<ItemDefinition>>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.Success);

        await CreateSut().UninstallAppsInParallelAsync(apps);

        _logService.Invocations.Should().Contain(i => i.Arguments.Any(a => a as string == expected));
        _logService.Invocations.Should().NotContain(i => i.Arguments.Any(a => (a as string ?? "").StartsWith("DONE: Successfully")));
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_ScriptApps_ExecutesDedicatedScriptsInParallel()
    {
        var sut = CreateSut();
        var apps = new List<ItemDefinition>
        {
            new()
            {
                Id = "windows-app-edge",
                Name = "Edge",
                Description = "Edge",
                RemovalScript = () => "echo edge",
                RemovalScriptName = "EdgeRemoval"
            },
            new()
            {
                Id = "windows-app-onedrive",
                Name = "OneDrive",
                Description = "OneDrive",
                RemovalScript = () => "echo onedrive",
                RemovalScriptName = "OneDriveRemoval"
            }
        };

        var cts = new CancellationTokenSource();
        _multiScriptProgressService
            .Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>()))
            .Returns(cts);

        _multiScriptProgressService
            .Setup(x => x.CreateScriptProgress(It.IsAny<int>()))
            .Returns(new Progress<TaskProgressDetail>());

        _bloatRemovalService
            .Setup(x => x.ExecuteDedicatedScriptAsync(
                It.IsAny<ItemDefinition>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.Success);

        var result = await sut.UninstallAppsInParallelAsync(apps);

        result.Success.Should().BeTrue();
        result.Result.Should().Be(2);
        _multiScriptProgressService.Verify(
            x => x.StartMultiScriptTask(It.Is<string[]>(s => s.Length == 2)),
            Times.Once);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_MixedApps_HandlesScriptsAndRegularInParallel()
    {
        var sut = CreateSut();
        var apps = new List<ItemDefinition>
        {
            new()
            {
                Id = "windows-app-edge",
                Name = "Edge",
                Description = "Edge",
                RemovalScript = () => "echo edge",
                RemovalScriptName = "EdgeRemoval"
            },
            new()
            {
                Id = "app1",
                Name = "App1",
                Description = "Desc1",
                AppxPackageName = ["Microsoft.App1"]
            }
        };

        var cts = new CancellationTokenSource();
        _multiScriptProgressService
            .Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>()))
            .Returns(cts);

        _multiScriptProgressService
            .Setup(x => x.CreateScriptProgress(It.IsAny<int>()))
            .Returns(new Progress<TaskProgressDetail>());

        _bloatRemovalService
            .Setup(x => x.ExecuteDedicatedScriptAsync(
                It.IsAny<ItemDefinition>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.Success);

        _bloatRemovalService
            .Setup(x => x.ExecuteBloatRemovalAsync(
                It.IsAny<List<ItemDefinition>>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.Success);

        var result = await sut.UninstallAppsInParallelAsync(apps);

        result.Success.Should().BeTrue();
        result.Result.Should().Be(2);
        _multiScriptProgressService.Verify(
            x => x.StartMultiScriptTask(It.Is<string[]>(s =>
                s.Length == 2 && s[0] == "EdgeRemoval" && s[1] == "BloatRemoval")),
            Times.Once);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_SaveRemovalScripts_PersistsScripts()
    {
        var sut = CreateSut();
        var apps = new List<ItemDefinition>
        {
            new() { Id = "app1", Name = "App1", Description = "Desc1", AppxPackageName = ["Microsoft.App1"] }
        };

        var cts = new CancellationTokenSource();
        _multiScriptProgressService
            .Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>()))
            .Returns(cts);

        _multiScriptProgressService
            .Setup(x => x.CreateScriptProgress(It.IsAny<int>()))
            .Returns(new Progress<TaskProgressDetail>());

        _bloatRemovalService
            .Setup(x => x.ExecuteBloatRemovalAsync(
                It.IsAny<List<ItemDefinition>>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.Success);

        await sut.UninstallAppsInParallelAsync(apps, saveRemovalScripts: true);

        _bloatRemovalService.Verify(x => x.PersistRemovalScriptsAsync(apps), Times.Once);
        _bloatRemovalService.Verify(x => x.CleanupAllRemovalArtifactsAsync(), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_DontSaveRemovalScripts_CleansUp()
    {
        var sut = CreateSut();
        var apps = new List<ItemDefinition>
        {
            new() { Id = "app1", Name = "App1", Description = "Desc1", AppxPackageName = ["Microsoft.App1"] }
        };

        var cts = new CancellationTokenSource();
        _multiScriptProgressService
            .Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>()))
            .Returns(cts);

        _multiScriptProgressService
            .Setup(x => x.CreateScriptProgress(It.IsAny<int>()))
            .Returns(new Progress<TaskProgressDetail>());

        _bloatRemovalService
            .Setup(x => x.ExecuteBloatRemovalAsync(
                It.IsAny<List<ItemDefinition>>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.Success);

        await sut.UninstallAppsInParallelAsync(apps, saveRemovalScripts: false);

        _bloatRemovalService.Verify(x => x.CleanupAllRemovalArtifactsAsync(), Times.Once);
        _bloatRemovalService.Verify(x => x.PersistRemovalScriptsAsync(It.IsAny<List<ItemDefinition>>()), Times.Never);
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_DeferredOutcome_ReturnsDeferredSuccess()
    {
        var sut = CreateSut();
        var apps = new List<ItemDefinition>
        {
            new()
            {
                Id = "windows-app-edge",
                Name = "Edge",
                Description = "Edge",
                RemovalScript = () => "echo edge",
                RemovalScriptName = "EdgeRemoval"
            }
        };

        var cts = new CancellationTokenSource();
        _multiScriptProgressService
            .Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>()))
            .Returns(cts);

        _multiScriptProgressService
            .Setup(x => x.CreateScriptProgress(It.IsAny<int>()))
            .Returns(new Progress<TaskProgressDetail>());

        _bloatRemovalService
            .Setup(x => x.ExecuteDedicatedScriptAsync(
                It.IsAny<ItemDefinition>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(RemovalOutcome.DeferredToScheduledTask);

        var result = await sut.UninstallAppsInParallelAsync(apps);

        result.Success.Should().BeTrue();
        result.InfoMessage.Should().Contain("next startup");
    }

    [Fact]
    public async Task UninstallAppsInParallelAsync_AlwaysCallsCompleteMultiScriptTask()
    {
        var sut = CreateSut();
        var apps = new List<ItemDefinition>
        {
            new() { Id = "app1", Name = "App1", Description = "Desc1", AppxPackageName = ["Microsoft.App1"] }
        };

        var cts = new CancellationTokenSource();
        _multiScriptProgressService
            .Setup(x => x.StartMultiScriptTask(It.IsAny<string[]>()))
            .Returns(cts);

        _multiScriptProgressService
            .Setup(x => x.CreateScriptProgress(It.IsAny<int>()))
            .Returns(new Progress<TaskProgressDetail>());

        _bloatRemovalService
            .Setup(x => x.ExecuteBloatRemovalAsync(
                It.IsAny<List<ItemDefinition>>(),
                It.IsAny<IProgress<TaskProgressDetail>?>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Test error"));

        var result = await sut.UninstallAppsInParallelAsync(apps);

        result.Success.Should().BeFalse();
        _multiScriptProgressService.Verify(x => x.CompleteMultiScriptTask(), Times.Once);
    }
}
