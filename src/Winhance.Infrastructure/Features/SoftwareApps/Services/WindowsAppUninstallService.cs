using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Enums;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal class WindowsAppUninstallService(
    ILogService logService,
    IBloatRemovalService bloatRemovalService,
    IBackgroundTaskService backgroundTaskService,
    IMultiScriptProgressService multiScriptProgressService,
    IChangeHistoryService changeHistory,
    ISettingApplicationService settingApplicationService,
    IPendingRestartService pendingRestartService) : IWindowsAppUninstallService
{
    public async Task<OperationResult<int>> UninstallAppsInParallelAsync(List<ItemDefinition> apps, bool saveRemovalScripts = true)
    {
        if (apps == null || apps.Count == 0)
            return OperationResult<int>.Failed("No apps provided");

        logService.LogInformation($"START: {apps.Count} total apps to process");
        var installedCount = apps.Count(a => a.IsInstalled);

        var scriptApps = DedicatedRemovalScripts.OnePerScript(apps);
        var regularApps = apps.Where(a => a.RemovalScript == null).ToList();

        logService.LogInformation($"ScriptApps={scriptApps.Count}, RegularApps={regularApps.Count}");

        var slotNames = new List<string>();
        foreach (var app in scriptApps)
            slotNames.Add(app.RemovalScriptName!);
        if (regularApps.Count > 0)
            slotNames.Add(BloatRemovalScriptGenerator.ScriptName);

        try
        {
            var cts = multiScriptProgressService.StartMultiScriptTask(slotNames.ToArray());
            var cancellationToken = cts.Token;

            try
            {
                var progressReporters = new List<IProgress<TaskProgressDetail>>();
                for (int i = 0; i < slotNames.Count; i++)
                    progressReporters.Add(multiScriptProgressService.CreateScriptProgress(i));

                var tasks = new List<Task<RemovalOutcome>>();
                int slotIndex = 0;

                foreach (var app in scriptApps)
                {
                    var progress = progressReporters[slotIndex];
                    var ct = cancellationToken;
                    var appName = app.Name;
                    tasks.Add(Task.Run(async () =>
                    {
                        var result = await bloatRemovalService.ExecuteDedicatedScriptAsync(app, progress, ct).ConfigureAwait(false);
                        progress.Report(new TaskProgressDetail { Progress = 100, StatusText = appName, IsCompletion = true });
                        return result;
                    }, ct));
                    slotIndex++;
                }

                if (regularApps.Count > 0)
                {
                    var progress = progressReporters[slotIndex];
                    var ct = cancellationToken;
                    tasks.Add(Task.Run(async () =>
                    {
                        var result = await bloatRemovalService.ExecuteBloatRemovalAsync(regularApps, progress, ct).ConfigureAwait(false);
                        progress.Report(new TaskProgressDetail { Progress = 100, StatusText = "Removing Apps", IsCompletion = true });
                        return result;
                    }, ct));
                }

                var results = await Task.WhenAll(tasks).ConfigureAwait(false);

                for (int i = 0; i < scriptApps.Count; i++)
                    RecordOutcome(RemovedByScript(scriptApps[i], apps), results[i]);
                if (regularApps.Count > 0)
                    await RecordRegularOutcomeAsync(regularApps, results[scriptApps.Count]).ConfigureAwait(false);

                await UpdateKeepRemovedStateAsync(apps, saveRemovalScripts).ConfigureAwait(false);
                return ResolveBulkOutcome(results, apps, installedCount);
            }
            finally
            {
                multiScriptProgressService.CompleteMultiScriptTask();
            }
        }
        catch (OperationCanceledException)
        {
            logService.Log(LogLevel.Info, "Parallel removal was cancelled");
            return OperationResult<int>.Cancelled("Operation was cancelled");
        }
        catch (Exception ex)
        {
            logService.LogError($"Failed to remove apps in parallel: {ex.Message}");
            return OperationResult<int>.Failed(ex.Message);
        }
    }

    // A failure here is logged, not returned: the apps are already gone, and the Game DVR card still offers the switch.
    private async Task TurnOffGameDvrIfGameBarRemovedAsync(IEnumerable<ItemDefinition> removed)
    {
        if (!GameBarRemoval.Includes(removed.SelectMany(app => app.AppxPackageName ?? [])))
            return;

        logService.LogInformation("Game Bar was removed, turning Game DVR off");
        try
        {
            var result = await settingApplicationService.ApplySettingAsync(new ApplySettingRequest
            {
                SettingId = GameBarRemoval.GameDvrSettingId,
                Enable = false,
            }).ConfigureAwait(false);
            if (!result.Success)
                logService.LogWarning($"Could not turn Game DVR off after removing Game Bar: {result.ErrorMessage}");
        }
        catch (Exception ex)
        {
            logService.LogWarning($"Could not turn Game DVR off after removing Game Bar: {ex.Message}");
        }
    }

    // Winhance mode only records the apps; Scripts mode also leaves the scripts and their startup tasks.
    private async Task KeepRemovedAsync(List<ItemDefinition> apps)
    {
        var result = await backgroundTaskService.AddKeptAppsAsync(apps.Select(a => a.Id)).ConfigureAwait(false);
        if (!result.Success)
            logService.LogWarning($"Could not keep the apps removed: {result.ErrorMessage}");

        if (backgroundTaskService.GetMode() == KeepRemovedMode.Scripts)
            await bloatRemovalService.PersistRemovalScriptsAsync(apps).ConfigureAwait(false);
    }

    private async Task StopKeepingRemovedAsync(List<ItemDefinition> apps)
    {
        foreach (var app in apps)
            backgroundTaskService.RemoveKeptApp(app.Id);

        if (backgroundTaskService.GetMode() == KeepRemovedMode.Scripts)
        {
            if (backgroundTaskService.GetKeptApps().Count == 0)
                await bloatRemovalService.CleanupAllRemovalArtifactsAsync().ConfigureAwait(false);
            else
            {
                // A dedicated script is shared by its category (Edge and WebView2, for example).
                // Remove that category, not every other user's selected script.
                foreach (var name in apps.Where(a => a.RemovalScriptName is not null)
                             .Select(a => a.RemovalScriptName!).Distinct(StringComparer.Ordinal))
                {
                    var result = await backgroundTaskService.RemoveRemovalTaskAsync(name).ConfigureAwait(false);
                    if (!result.Success)
                        logService.LogWarning($"Could not stop keeping '{name}' removed: {result.ErrorMessage}");
                }

                await bloatRemovalService.RemoveItemsFromScriptAsync(apps.Where(a => a.RemovalScriptName is null).ToList()).ConfigureAwait(false);
            }
        }
    }

    // A deferred removal has not happened yet, so only a finished one raises the bar.
    private void RaiseExplorerRestartIfNeeded(IEnumerable<ItemDefinition> removed)
    {
        foreach (var app in removed.Where(a => a.RequiresExplorerRestart))
            pendingRestartService.Register(app.Id);
    }

    // IsInstalled is the last scan's answer; an app that was never there is skipped by the script, not removed.
    private OperationResult<int> Done(List<ItemDefinition> apps, int installedCount)
    {
        if (installedCount == 0)
            logService.LogInformation($"DONE: nothing to remove, none of the {apps.Count} apps were installed");
        else if (installedCount < apps.Count)
            logService.Log(LogLevel.Success, $"DONE: removed {installedCount} of {apps.Count} apps, the rest were not installed");
        else
            logService.Log(LogLevel.Success, $"DONE: removed {installedCount} apps");
        return OperationResult<int>.Succeeded(apps.Count);
    }

    private void RecordOutcome(IEnumerable<ItemDefinition> removed, RemovalOutcome outcome)
    {
        if (outcome is RemovalOutcome.Success or RemovalOutcome.DeferredToScheduledTask)
        {
            foreach (var item in removed)
                changeHistory.LogAppChange(item.Name, AppChangeKind.Removed);
        }
        if (outcome == RemovalOutcome.Success)
            RaiseExplorerRestartIfNeeded(removed);
    }

    private async Task RecordRegularOutcomeAsync(IReadOnlyList<ItemDefinition> regularApps, RemovalOutcome outcome)
    {
        RecordOutcome(regularApps, outcome);
        if (outcome is RemovalOutcome.Success or RemovalOutcome.DeferredToScheduledTask)
            await TurnOffGameDvrIfGameBarRemovedAsync(regularApps).ConfigureAwait(false);
    }

    private async Task UpdateKeepRemovedStateAsync(List<ItemDefinition> apps, bool saveRemovalScripts)
    {
        if (saveRemovalScripts)
        {
            logService.LogInformation("Keeping the apps removed...");
            await KeepRemovedAsync(apps).ConfigureAwait(false);
        }
        else
        {
            logService.LogInformation("Cleaning up all removal artifacts...");
            await StopKeepingRemovedAsync(apps).ConfigureAwait(false);
        }
    }

    private OperationResult<int> ResolveBulkOutcome(IReadOnlyCollection<RemovalOutcome> outcomes, List<ItemDefinition> apps, int installedCount)
    {
        if (outcomes.Any(r => r == RemovalOutcome.Failed))
            return OperationResult<int>.Failed("Some apps could not be removed. Check the removal logs for details.");

        if (outcomes.Any(r => r == RemovalOutcome.DeferredToScheduledTask))
        {
            logService.LogWarning($"DONE: {apps.Count} apps deferred to scheduled task");
            return OperationResult<int>.DeferredSuccess(apps.Count, "Items will be removed at next startup");
        }

        return Done(apps, installedCount);
    }

    private static List<ItemDefinition> RemovedByScript(ItemDefinition scriptApp, List<ItemDefinition> apps) =>
        [scriptApp, .. apps.Where(a => scriptApp.AlsoRemoves?.Contains(a.Id) == true)];
}
