using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Catalogs;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal class WindowsAppsService(
    ILogService logService,
    IWinGetPackageInstaller winGetPackageInstaller,
    IInstallConsent installConsent,
    ITaskProgressService taskProgressService,
    ISettingApplicationService settingApplicationService,
    ICatalogSettingStateProvider settingStateProvider,
    IWindowsRegistryService registry) : IWindowsAppsService
{
    public Task<IEnumerable<ItemDefinition>> GetAppsAsync()
    {
        var allItems = new List<ItemDefinition>();
        allItems.AddRange(WindowsAppDefinitions.GetWindowsApps().Items);
        allItems.AddRange(CapabilityDefinitions.GetWindowsCapabilities().Items);
        allItems.AddRange(OptionalFeatureDefinitions.GetWindowsOptionalFeatures().Items);
        return Task.FromResult<IEnumerable<ItemDefinition>>(allItems.Select(item =>
            item.MachineWarning is { } warning && registry.KeyExists(warning.RegistryKey)
                ? item with { HasInstabilityWarning = true }
                : item).ToList());
    }

    public async Task<ItemDefinition?> GetAppByIdAsync(string appId)
    {
        var apps = await GetAppsAsync().ConfigureAwait(false);
        return apps.FirstOrDefault(app => app.Id == appId);
    }

    public async Task<OperationResult<bool>> InstallAppAsync(ItemDefinition item, IProgress<TaskProgressDetail>? progress = null)
    {
        try
        {
            if (!string.IsNullOrEmpty(item.MsStoreId) || (item.WinGetPackageId != null && item.WinGetPackageId.Length > 0) || item.AppxPackageName?.Length > 0)
            {
                string? packageId = null;
                string? source = null;

                if (!string.IsNullOrEmpty(item.MsStoreId))
                {
                    packageId = item.MsStoreId;
                    source = WinGetSources.MsStore;
                }
                else if (item.WinGetPackageId != null && item.WinGetPackageId.Length > 0)
                {
                    packageId = item.WinGetPackageId.FirstOrDefault();
                    source = WinGetSources.WinGet;
                }
                else
                {
                    packageId = item.AppxPackageName?.FirstOrDefault();
                }

                logService?.LogInformation($"Attempting to install {item.Name} using WinGet...");
                var cancellationToken = taskProgressService.GetCurrentCancellationToken();
                var installResult = await winGetPackageInstaller.InstallPackageAsync(packageId!, source, item.Name, null, InstallOptions.Default, cancellationToken).ConfigureAwait(false);

                if (installResult.Success)
                {
                    return OperationResult<bool>.Succeeded(true);
                }

                var lastErrorMessage = installResult.ErrorMessage;
                var retryResult = await StoreUpdatePolicyRecovery.TryRecoverAndRetryAsync(
                    item.Name,
                    settingStateProvider,
                    installConsent,
                    settingApplicationService,
                    logService,
                    () => winGetPackageInstaller.InstallPackageAsync(
                        packageId!, source, item.Name, null, InstallOptions.Default, taskProgressService.GetCurrentCancellationToken())).ConfigureAwait(false);
                if (retryResult is not null)
                {
                    if (retryResult.Success)
                    {
                        return OperationResult<bool>.Succeeded(true);
                    }
                    lastErrorMessage = retryResult.ErrorMessage ?? lastErrorMessage;
                    logService?.LogWarning($"Retry after policy change also failed for {item.Name}. Giving up.");
                }

                return OperationResult<bool>.Failed(!string.IsNullOrWhiteSpace(lastErrorMessage)
                    ? lastErrorMessage
                    : $"WinGet could not install {item.Name}");
            }

            return OperationResult<bool>.Failed($"App type not supported: {item.Name}");
        }
        catch (OperationCanceledException)
        {
            logService?.LogInformation($"Installation of {item.Name} was cancelled by user");
            return OperationResult<bool>.Cancelled("Installation cancelled by user");
        }
        catch (Exception ex)
        {
            logService.LogError($"Failed to install {item.Name}: {ex.Message}");
            return OperationResult<bool>.Failed(ex.Message);
        }
    }

}
