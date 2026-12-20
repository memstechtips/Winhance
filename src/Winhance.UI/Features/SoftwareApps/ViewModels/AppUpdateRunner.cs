using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.UI.Features.SoftwareApps.ViewModels;

// Updates the given rows one by one under the shared progress bar.
// With a dialog service the user is asked once, before anything runs, to let Winhance close the apps that are open;
// without one (the tray's unattended run) an open app is left alone and its update lands when it next starts.
internal static class AppUpdateRunner
{
    internal static async Task<AppUpdateRun> RunAsync(
        IReadOnlyList<AppItemViewModel> apps,
        IInstalledAppsService installedAppsService,
        ITaskProgressService progressService,
        ILocalizationService localization,
        ILogService logService,
        Func<Task<IReadOnlyList<AppItemViewModel>?>> refresh,
        IDialogService? dialogService = null)
    {
        if (dialogService is not null)
            await CloseOpenAppsAsync(apps, installedAppsService, dialogService, localization, logService);

        var completed = new List<(AppItemViewModel Row, InstalledApp Before)>();
        bool failed = false;
        bool cancelled = false;
        CancellationTokenSource? cancellation = null;
        try
        {
            cancellation = progressService.StartTask(localization.GetString("Progress_Task_UpdatingApps"), false);
            var progress = progressService.CreateDetailedProgress();

            for (int i = 0; i < apps.Count; i++)
            {
                cancellation.Token.ThrowIfCancellationRequested();

                var app = apps[i];
                progress.Report(new TaskProgressDetail
                {
                    StatusText = localization.GetString("Progress_Updating", app.Name),
                    QueueTotal = apps.Count,
                    QueueCurrent = i + 1,
                    QueueNextItemName = i + 1 < apps.Count ? apps[i + 1].Name : null,
                });

                var before = app.Installed!;
                var result = await installedAppsService.UpdateAsync(before, cancellation.Token);
                if (!result.Success)
                {
                    failed = true;
                    logService.LogWarning($"Update of {app.Name} failed: {result.ErrorMessage}");
                }
                else if (result.Result)
                {
                    completed.Add((app, before));
                }
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }
        catch (Exception ex)
        {
            failed = true;
            logService.LogError("Error updating apps", ex);
        }

        // Refresh even after cancellation. A package may have changed before its installer stopped.
        var rows = await refresh();
        cancelled |= cancellation?.IsCancellationRequested == true;
        var unchanged = new List<string>();
        int updated = 0;
        if (rows is not null && !cancelled)
        {
            foreach (var (row, before) in completed)
            {
                if (!rows.Contains(row) || row.Installed is not { } after || after.Key != before.Key)
                    continue;

                if (!after.HasUpdate)
                {
                    updated++;
                    progressService.UpdateProgress(100, localization.GetString("Progress_UpdatedSuccess", row.Name));
                }
                else if (SameOffer(before, after))
                {
                    failed = true;
                    logService.LogWarning($"{after.Name} still has an update after {before.UpdateVia} reported success: "
                        + $"installed {after.Version}, offered {after.AvailableVersion}");
                    unchanged.Add($"{row.Name} ({after.UpdateVia})\n{row.UpdateAvailableTooltip}");
                }
            }
        }

        if (cancelled)
        {
            progressService.CancelTask();
        }
        else if (failed || rows is null)
        {
            if (unchanged.Count > 0)
                progressService.UpdateProgress(0, localization.GetString("Notify_UpdatesAvailable_Title"));
            else if (rows is null)
                progressService.UpdateProgress(0, localization.GetString("Notify_CheckFailed_Title"));
            progressService.FailTask();
        }
        else
        {
            progressService.CompleteTask();
        }

        if (unchanged.Count > 0 && dialogService is not null)
            await dialogService.ShowWarningAsync(string.Join("\n\n", unchanged), localization.GetString("Notify_UpdatesAvailable_Title"));

        return new AppUpdateRun(true, cancelled, rows is not null, updated, failed);
    }

    private static bool SameOffer(InstalledApp before, InstalledApp after) =>
        !string.IsNullOrWhiteSpace(before.Version) && before.Version == after.Version
        && !string.IsNullOrWhiteSpace(before.AvailableVersion) && before.AvailableVersion == after.AvailableVersion
        && before.UpdateVia == after.UpdateVia
        && (before.UpdateVia switch
        {
            PackageSources.WinGet => string.Equals(before.WinGetId, after.WinGetId, StringComparison.OrdinalIgnoreCase),
            PackageSources.MsStore => string.Equals(before.MsStoreId, after.MsStoreId, StringComparison.OrdinalIgnoreCase),
            PackageSources.Chocolatey => string.Equals(before.ChocoId, after.ChocoId, StringComparison.OrdinalIgnoreCase),
            _ => false,
        });

    private static async Task CloseOpenAppsAsync(
        IReadOnlyList<AppItemViewModel> apps,
        IInstalledAppsService installedAppsService,
        IDialogService dialogService,
        ILocalizationService localization,
        ILogService logService)
    {
        try
        {
            var open = await installedAppsService.FindOpenAppsAsync(apps.Select(a => a.Installed!).ToList());
            if (open.Length == 0)
                return;

            var names = string.Join(Environment.NewLine, open.Select(a => $"\u2022 {a.Name}"));
            var choice = await dialogService.ShowConfirmationAsync(new ConfirmationRequest
            {
                Title = localization.GetString("AppUpdate_CloseOpenApps_Title"),
                Message = localization.GetString("AppUpdate_CloseOpenApps_Message", names),
                ConfirmButtonText = localization.GetString("AppUpdate_CloseOpenApps_Confirm"),
                CancelButtonText = localization.GetString("AppUpdate_CloseOpenApps_Cancel"),
            });
            if (choice.Confirmed)
                await installedAppsService.CloseAsync(open);
        }
        catch (Exception ex)
        {
            logService.LogWarning($"Could not check for open apps before updating: {ex.Message}");
        }
    }
}
