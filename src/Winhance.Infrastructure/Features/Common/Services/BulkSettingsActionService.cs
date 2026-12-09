using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Infrastructure.Features.Common.Helpers;

namespace Winhance.Infrastructure.Features.Common.Services;

internal class BulkSettingsActionService(
    ICatalogSettingsRegistry settingsRegistry,
    IWindowsVersionService versionService,
    ISettingApplicationService settingApplicationService,
    IProcessRestartManager processRestartManager,
    IRecommendedSettingsApplier recommendedSettingsApplier,
    ILogService logService,
    IChangeHistoryService changeHistory,
    ILocalizationService localizationService) : IBulkSettingsActionService
{
    public async Task<int> ApplyRecommendedAsync(
        IEnumerable<string> settingIds,
        IProgress<TaskProgressDetail>? progress = null)
    {
        using var changeBatch = changeHistory.BeginBatch(localizationService.GetString("QuickActions_ApplyRecommended"));
        var settings = ResolveSettings(settingIds);
        var applied = await recommendedSettingsApplier
            .ApplyRecommendedToSettingsAsync(settings, settingApplicationService, progress).ConfigureAwait(false);
        await processRestartManager.FlushCoalescedRestartsAsync(applied).ConfigureAwait(false);
        progress?.Report(new TaskProgressDetail { Progress = 100, StatusText = $"Applied {applied.Count} of {settings.Count} settings", IsCompletion = true, IsActive = false });
        return applied.Count;
    }

    public async Task<int> ResetToDefaultsAsync(
        IEnumerable<string> settingIds,
        IProgress<TaskProgressDetail>? progress = null)
    {
        using var changeBatch = changeHistory.BeginBatch(localizationService.GetString("QuickActions_ResetDefaults"));
        var settings = ResolveSettings(settingIds);
        var currentBuild = new WinBuild(versionService.GetWindowsBuildNumber(), versionService.GetWindowsBuildRevision());
        int applied = 0;
        int total = settings.Count;
        var appliedForRestart = new List<Setting>(total);

        using (processRestartManager.SuppressRestarts())
        {
            for (int i = 0; i < total; i++)
            {
                var setting = settings[i];
                try
                {
                    progress?.Report(new TaskProgressDetail
                    {
                        Progress = (double)i / total * 100,
                        StatusText = $"Resetting to default: {setting.Display.Name}",
                        QueueCurrent = i + 1,
                        QueueTotal = total,
                        IsActive = true
                    });

                    bool wroteNothing = false;
                    if (TwoState.Is(setting.Control))
                    {
                        // The build-aware reset engine (ApplyRequestResolver) resolves the per-OS default from its
                        // WindowsDefault-roled state, and the bulk loop only gates on whether a default EXISTS on this
                        // build. GetDefault is build-aware.
                        if (TwoState.GetDefault(setting, currentBuild) is not bool enableValue)
                        {
                            logService.Log(LogLevel.Debug, $"Skipping '{setting.Id}' - no default two-state value");
                            continue;
                        }

                        // The build-aware apply pipeline derives the per-OS registry write from the WindowsDefault state.
                        await settingApplicationService.ApplySettingAsync(new ApplySettingRequest
                        {
                            SettingId = setting.Id,
                            Enable = enableValue,
                            ResetToDefault = true,
                            SkipValuePrerequisites = true
                        }).ConfigureAwait(false);
                    }
                    else if (setting.Control == ControlKind.Selection)
                    {
                        var powerCfgValue = RecommendedSettingsResolver.BuildPowerCfgApplyValue(setting, useRecommended: false);
                        if (powerCfgValue != null)
                        {
                            await settingApplicationService.ApplySettingAsync(new ApplySettingRequest
                            {
                                SettingId = setting.Id,
                                Enable = true,
                                Value = powerCfgValue,
                                ResetToDefault = true,
                                SkipValuePrerequisites = true
                            }).ConfigureAwait(false);
                        }
                        else
                        {
                            var defaultIndex = RecommendedSettingsResolver.GetDefaultIndex(setting, currentBuild);
                            if (defaultIndex is int idx)
                            {
                                wroteNothing = idx >= 0 && idx < setting.States.Count && setting.States[idx].WritesNothing && setting.States.Any(s => !s.WritesNothing);
                                await settingApplicationService.ApplySettingAsync(new ApplySettingRequest
                                {
                                    SettingId = setting.Id,
                                    Enable = true,
                                    Value = idx,
                                    ResetToDefault = true,
                                    SkipValuePrerequisites = true
                                }).ConfigureAwait(false);
                            }
                            // No else: catalog validator guarantees every registry-backed Selection has
                            // exactly one IsDefault option.
                        }
                    }
                    else if (setting.Control == ControlKind.Slider)
                    {
                        // Slider (NumericRange) reset. Population here is powercfg NumericRange only, so it uses
                        // BuildPowerCfgApplyValue. GATED to Slider so power-plan-selection - whose DERIVED Control is
                        // KeyedSelection (Options) - is NOT reset here (no static default), and is likewise
                        // left out of the affected list (HasDefaultValue is false for it).
                        var valueToApply = RecommendedSettingsResolver.BuildNumericApplyValue(setting, useRecommended: false);
                        await settingApplicationService.ApplySettingAsync(new ApplySettingRequest
                        {
                            SettingId = setting.Id,
                            Enable = valueToApply != null,
                            Value = valueToApply,
                            ResetToDefault = true,
                            SkipValuePrerequisites = true
                        }).ConfigureAwait(false);
                    }

                    applied++;
                    if (!wroteNothing)
                        appliedForRestart.Add(setting);
                    logService.Log(LogLevel.Debug, $"Reset to default for '{setting.Id}'");
                }
                catch (Exception ex)
                {
                    logService.Log(LogLevel.Warning, $"Failed to reset default for '{setting.Id}': {ex.Message}");
                }
            }
        }

        await processRestartManager.FlushCoalescedRestartsAsync(appliedForRestart).ConfigureAwait(false);

        progress?.Report(new TaskProgressDetail
        {
            Progress = 100,
            StatusText = $"Reset {applied} of {total} settings",
            IsCompletion = true,
            IsActive = false
        });

        return applied;
    }

    public Task<IReadOnlyList<string>> GetAffectedSettingIdsAsync(
        IEnumerable<string> settingIds,
        BulkActionType actionType)
    {
        var settings = ResolveSettings(settingIds);
        var currentBuild = new WinBuild(versionService.GetWindowsBuildNumber(), versionService.GetWindowsBuildRevision());
        var affected = new List<string>(settings.Count);

        foreach (var setting in settings)
        {
            try
            {
                // Must agree with the apply path. HasRecommendedValue / HasDefaultValue resolve the toggle
                // contribution from the catalog (build-aware), the same source the reset/recommended loops use,
                // so the list never names a setting the loop would skip.
                bool wouldChange = actionType switch
                {
                    BulkActionType.ApplyRecommended => RecommendedSettingsResolver.HasRecommendedValue(setting, currentBuild),
                    BulkActionType.ResetToDefaults => RecommendedSettingsResolver.HasDefaultValue(setting, currentBuild),
                    _ => false
                };

                if (wouldChange)
                {
                    affected.Add(setting.Id);
                }
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Debug, $"Error checking affected state for '{setting.Id}': {ex.Message}");
            }
        }

        return Task.FromResult<IReadOnlyList<string>>(affected);
    }

    private List<Setting> ResolveSettings(IEnumerable<string> settingIds)
    {
        var result = new List<Setting>();
        var idSet = settingIds.ToHashSet();

        foreach (var settingId in idSet)
        {
            try
            {
                // The catalog registry is current-OS scoped (OS build + hardware + existence) and
                // alias-normalizes the id, so an OS-incompatible setting returns null here.
                var setting = settingsRegistry.GetById(settingId);
                if (setting == null)
                {
                    logService.Log(LogLevel.Warning, $"Setting '{settingId}' not found in registry");
                    continue;
                }

                // A one-shot Action has no default or recommended state, so the bulk ops and the affected list skip it.
                if (setting.Control is ControlKind.Action)
                {
                    continue;
                }

                result.Add(setting);
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Warning, $"Failed to resolve setting '{settingId}': {ex.Message}");
            }
        }

        return result;
    }
}
