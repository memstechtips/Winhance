using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal static class StoreUpdatePolicyRecovery
{
    internal const string PolicySettingId = "updates-policy-mode";
    internal const int PausedIndex = 2;
    internal const int DisabledIndex = 3;

    public static async Task<bool> IsUpdatePolicyDisabledAsync(
        ICatalogSettingStateProvider? settingStateProvider,
        ILogService? logService)
    {
        if (settingStateProvider is null)
            return false;

        try
        {
            var policySetting = SettingCatalog.Find(PolicySettingId);
            if (policySetting is null)
                return false;

            // Read the update-policy state from the full-state provider. UpdatePolicyDetector applies the
            // precedence where renamed DLLs -> Disabled = index 3, so the DLL-rename signal is preserved,
            // unlike a registry-only read.
            var states = await settingStateProvider.GetStatesAsync(new[] { policySetting }).ConfigureAwait(false);
            if (states.TryGetValue(PolicySettingId, out var state) && state.Success)
            {
                // Always record what was discovered, so support transcripts show why
                // the "updates disabled" dialog did or didn't appear after a failed install.
                logService?.LogInformation(
                    $"Update policy state at install-failure check: index={state.CurrentValue ?? "(null)"} (dialog fires only on index {DisabledIndex} = Disabled)");
                return state.CurrentValue is int index && index == DisabledIndex;
            }

            logService?.LogWarning("Update policy state could not be determined at install-failure check");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logService?.LogError($"Failed to check update policy state: {ex.Message}");
        }

        return false;
    }

    // Offers to switch Windows Update from Disabled to Paused and retries the failed install once.
    // Returns null when recovery was not attempted (not disabled, declined, or switching failed).
    public static async Task<PackageInstallResult?> TryRecoverAndRetryAsync(
        string appName,
        ICatalogSettingStateProvider? settingStateProvider,
        IInstallConsent? installConsent,
        ISettingApplicationService? settingApplicationService,
        ILogService? logService,
        Func<Task<PackageInstallResult>> retryInstallAsync)
    {
        if (installConsent is null || settingApplicationService is null)
            return null;

        if (!await IsUpdatePolicyDisabledAsync(settingStateProvider, logService).ConfigureAwait(false))
            return null;

        logService?.LogWarning($"Windows Update is Disabled while installing '{appName}'. Offering to switch to Paused...");

        if (!await installConsent.AllowUpdatePolicyChangeAsync(appName).ConfigureAwait(false))
        {
            logService?.LogInformation($"User declined update policy change for {appName}");
            return null;
        }

        logService?.LogInformation("User accepted update policy change. Switching to 'Paused for a long time'...");
        try
        {
            var applyResult = await settingApplicationService.ApplySettingAsync(new ApplySettingRequest
            {
                SettingId = PolicySettingId,
                Enable = true,
                Value = PausedIndex,
            }).ConfigureAwait(false);

            if (applyResult is not { Success: true })
            {
                logService?.LogWarning($"Failed to change update policy to Paused for '{appName}': {applyResult?.ErrorMessage ?? "unknown error"}");
                return null;
            }

            logService?.LogInformation($"Update policy changed to Paused. Retrying installation for '{appName}'...");
            return await retryInstallAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logService?.LogError($"Failed to change update policy or retry install for '{appName}': {ex.Message}");
            return null;
        }
    }
}
