using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;

namespace Winhance.Infrastructure.Features.Optimize.Services;

internal class UpdateService(
    ILogService logService,
    IProcessExecutor processExecutor,
    IPowerShellRunner powerShellRunner,
    IFileSystemService fileSystemService,
    IStateWriter stateWriter,
    IAsyncEffectRunner asyncEffectRunner) : ISpecialSettingHandler
{
    public async Task<bool> TryApplySpecialSettingAsync(string settingId, object value, ISettingApplicationService? settingApplicationService = null)
    {
        if (settingId == "updates-policy-mode" && value is int index)
        {
            await ApplyUpdatesPolicyModeAsync(index, settingApplicationService).ConfigureAwait(false);
            return true;
        }
        return false;
    }

    public async Task ApplyUpdatesPolicyModeAsync(object value, ISettingApplicationService? settingApplicationService = null)
    {
        if (value is not int selectionIndex)
            throw new ArgumentException("Expected integer selection index");

        logService.Log(LogLevel.Info, $"Applying updates-policy-mode with index: {selectionIndex}");

        switch (selectionIndex)
        {
            case 0:
            case 1:
            case 4:
                await ApplyActiveModeAsync(selectionIndex).ConfigureAwait(false);
                break;
            case 2:
                await ApplyPausedModeAsync(settingApplicationService).ConfigureAwait(false);
                break;
            case 3:
                await ApplyDisabledModeAsync(settingApplicationService).ConfigureAwait(false);
                break;
            default:
                throw new ArgumentException($"Invalid selection index: {selectionIndex}");
        }

        logService.Log(LogLevel.Info, $"Successfully applied updates-policy-mode index {selectionIndex}");
    }

    private static readonly string[] UpdateServices = ["wuauserv", "UsoSvc", "WaaSMedicSvc"];
    private static readonly (string Service, string StartType)[] EnabledServiceStartTypes =
        [("wuauserv", "auto"), ("UsoSvc", "auto"), ("WaaSMedicSvc", "demand")];
    private static readonly string[] CriticalDlls = ["WaaSMedicSvc.dll", "wuaueng.dll"];
    private static readonly string[] DisableTaskFolders =
    [
        @"\Microsoft\Windows\InstallService\",
        @"\Microsoft\Windows\UpdateOrchestrator\",
        @"\Microsoft\Windows\UpdateAssistant\",
        @"\Microsoft\Windows\WaaSMedic\",
        @"\Microsoft\Windows\WindowsUpdate\",
    ];
    private static readonly string[] EnableTaskFolders =
    [
        @"\Microsoft\Windows\UpdateOrchestrator\",
        @"\Microsoft\Windows\WindowsUpdate\",
    ];

    private async Task ApplyActiveModeAsync(int index)
    {
        await RestoreCriticalDllsAsync().ConfigureAwait(false);
        await EnableUpdateServicesAsync().ConfigureAwait(false);
        await SetUpdateTasksEnabledAsync(EnableTaskFolders, enable: true).ConfigureAwait(false);
        await ApplyRegistrySettingsForIndexAsync(index).ConfigureAwait(false);
    }

    // Based on Aetherinox: https://github.com/Aetherinox/pause-windows-updates/blob/main/windows-updates-pause.reg
    private async Task ApplyPausedModeAsync(ISettingApplicationService? settingApplicationService)
    {
        await ApplyRecommendedBestEffortAsync(settingApplicationService, "pausing updates").ConfigureAwait(false);
        await RestoreCriticalDllsAsync().ConfigureAwait(false);
        await SetUpdateServicesManualAsync().ConfigureAwait(false);
        await SetUpdateTasksEnabledAsync(EnableTaskFolders, enable: true).ConfigureAwait(false);
        await ApplyRegistrySettingsForIndexAsync(2).ConfigureAwait(false);
    }

    // Based on Chris Titus: https://github.com/ChrisTitusTech/winutil/blob/main/functions/public/Invoke-WPFUpdatesdisable.ps1
    private async Task ApplyDisabledModeAsync(ISettingApplicationService? settingApplicationService)
    {
        await ApplyRecommendedBestEffortAsync(settingApplicationService, "disabling updates").ConfigureAwait(false);
        await DisableUpdateServicesAsync().ConfigureAwait(false);
        await SetUpdateTasksEnabledAsync(DisableTaskFolders, enable: false).ConfigureAwait(false);
        await RenameCriticalDllsAsync().ConfigureAwait(false);
        await CleanupUpdateFilesAsync().ConfigureAwait(false);
        await ApplyRegistrySettingsForIndexAsync(3).ConfigureAwait(false);
    }

    private async Task ApplyRecommendedBestEffortAsync(ISettingApplicationService? settingApplicationService, string phase)
    {
        logService.Log(LogLevel.Info, $"Applying recommended settings before {phase}");
        try
        {
            if (settingApplicationService == null)
                throw new InvalidOperationException("settingApplicationService is required for applying recommended settings");
            await settingApplicationService.ApplyRecommendedSettingsForFeatureAsync("updates-policy-mode").ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Warning, $"Failed to apply some recommended settings: {ex.Message}");
        }
    }

    private async Task RunCommandAsync(string command)
    {
        try
        {
            await processExecutor.ExecuteAsync("cmd.exe", $"/c chcp 65001 && {command}").ConfigureAwait(false);
        }
        catch
        {
        }
    }

    private async Task TakeOwnershipAndGrantAsync(string path)
    {
        await RunCommandAsync($"takeown /f \"{path}\"").ConfigureAwait(false);
        await RunCommandAsync($"icacls \"{path}\" /grant *S-1-1-0:F").ConfigureAwait(false);
    }

    private async Task DisableUpdateServicesAsync()
    {
        foreach (var service in UpdateServices)
        {
            await RunCommandAsync($"net stop {service}").ConfigureAwait(false);
            await RunCommandAsync($"sc config {service} start= disabled").ConfigureAwait(false);
            await RunCommandAsync($"sc failure {service} reset= 0 actions= \"\"").ConfigureAwait(false);
            logService.Log(LogLevel.Info, $"Disabled service: {service}");
        }
    }

    private async Task EnableUpdateServicesAsync()
    {
        foreach (var (service, startType) in EnabledServiceStartTypes)
        {
            await RunCommandAsync($"sc config {service} start= {startType}").ConfigureAwait(false);
            await RunCommandAsync($"net start {service}").ConfigureAwait(false);
            logService.Log(LogLevel.Info, $"Enabled service: {service}");
        }
    }

    private async Task SetUpdateServicesManualAsync()
    {
        foreach (var service in UpdateServices)
        {
            await RunCommandAsync($"sc config {service} start= demand").ConfigureAwait(false);
            logService.Log(LogLevel.Info, $"Set {service} to manual");
        }
    }

    private async Task SetUpdateTasksEnabledAsync(string[] folderPaths, bool enable)
    {
        var cmdlet = enable ? "Enable-ScheduledTask" : "Disable-ScheduledTask";
        foreach (var folderPath in folderPaths)
        {
            try
            {
                var script = $"Get-ScheduledTask -TaskPath '{folderPath}' -ErrorAction SilentlyContinue | {cmdlet} -ErrorAction SilentlyContinue";
                await powerShellRunner.RunScriptAsync(script).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Warning, $"Failed to process tasks in {folderPath}: {ex.Message}");
            }
        }
    }

    private (string DllPath, string BackupPath) GetDllPaths(string dll) =>
        ($@"C:\Windows\System32\{dll}", $@"C:\Windows\System32\{fileSystemService.GetFileNameWithoutExtension(dll)}_BAK.dll");

    private async Task RenameCriticalDllsAsync()
    {
        foreach (var dll in CriticalDlls)
        {
            try
            {
                var (dllPath, backupPath) = GetDllPaths(dll);
                if (fileSystemService.FileExists(backupPath))
                {
                    if (!fileSystemService.FileExists(dllPath))
                        continue;

                    logService.Log(LogLevel.Info, $"Conflict detected for {dll}. Deleting stale backup.");
                    await TakeOwnershipAndGrantAsync(backupPath).ConfigureAwait(false);
                    fileSystemService.DeleteFile(backupPath);
                }

                if (!fileSystemService.FileExists(dllPath) || fileSystemService.FileExists(backupPath))
                    continue;

                await TakeOwnershipAndGrantAsync(dllPath).ConfigureAwait(false);
                fileSystemService.MoveFile(dllPath, backupPath);
                logService.Log(LogLevel.Info, $"Renamed {dll} to backup");
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Warning, $"Failed to rename {dll}: {ex.Message}");
            }
        }
    }

    private async Task RestoreCriticalDllsAsync()
    {
        foreach (var dll in CriticalDlls)
        {
            try
            {
                var (dllPath, backupPath) = GetDllPaths(dll);
                if (!fileSystemService.FileExists(backupPath))
                    continue;

                await TakeOwnershipAndGrantAsync(backupPath).ConfigureAwait(false);
                if (fileSystemService.FileExists(dllPath))
                {
                    logService.Log(LogLevel.Info, $"System already restored {dll}. Removing backup.");
                    fileSystemService.DeleteFile(backupPath);
                }
                else
                {
                    fileSystemService.MoveFile(backupPath, dllPath);
                    logService.Log(LogLevel.Info, $"Restored {dll} from backup");
                }
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Warning, $"Failed to restore {dll}: {ex.Message}");
            }
        }
    }

    private async Task CleanupUpdateFilesAsync()
    {
        try
        {
            var script = "Remove-Item 'C:\\Windows\\SoftwareDistribution\\*' -Recurse -Force -ErrorAction SilentlyContinue";
            await powerShellRunner.RunScriptAsync(script).ConfigureAwait(false);
            logService.Log(LogLevel.Info, "Cleaned SoftwareDistribution folder");
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Warning, $"Failed to cleanup update files: {ex.Message}");
        }
    }

    private async Task ApplyRegistrySettingsForIndexAsync(int index)
    {
        // The updates-policy-mode Setting's States are authored one-per-option in option order, so States[index] is
        // the chosen mode; its Set encodes that mode's per-option registry writes.
        var catalogSetting = SettingCatalog.Find("updates-policy-mode");
        if (catalogSetting == null || index < 0 || index >= catalogSetting.States.Count)
        {
            logService.Log(LogLevel.Warning,
                $"updates-policy-mode missing from the catalog or index {index} out of range - registry block skipped");
            return;
        }

        var plan = ApplyPlan.From(ApplyPlanBuilder.Build(catalogSetting, catalogSetting.States[index].Label));
        var result = ApplyExecutor.Execute(plan, stateWriter);
        var failures = result.Failures.Concat(await asyncEffectRunner.RunAllAsync(plan.AsyncEffects).ConfigureAwait(false)).ToList();
        if (failures.Count > 0)
            logService.Log(LogLevel.Warning,
                $"{failures.Count}/{plan.Total} update-policy apply op(s) failed: {string.Join("; ", failures)}");
    }
}
