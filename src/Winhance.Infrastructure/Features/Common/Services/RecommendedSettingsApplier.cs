using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Infrastructure.Features.Common.Helpers;

namespace Winhance.Infrastructure.Features.Common.Services;

internal class RecommendedSettingsApplier(
    ICatalogSettingsRegistry catalogSettingsRegistry,
    IWindowsVersionService versionService,
    IProcessRestartManager processRestartManager,
    IPowerCfgApplier powerCfgApplier,
    ILogService logService) : IRecommendedSettingsApplier
{
    public async Task<IReadOnlyList<Setting>> ApplyRecommendedToSettingsAsync(
        IReadOnlyList<Setting> settings,
        ISettingApplicationService apply,
        IProgress<TaskProgressDetail>? progress = null)
    {
        // A feature's worth of powercfg settings is one logical change, and re-activating the scheme
        // after each write costs ~80ms apiece. One commit at the end covers all of them.
        using var powerBatch = powerCfgApplier.BeginBatch();

        var appliedForRestart = new List<Setting>(settings.Count);
        int total = settings.Count;
        var currentBuild = new WinBuild(versionService.GetWindowsBuildNumber(), versionService.GetWindowsBuildRevision());

        // Suppress per-setting restarts; the CALLER flushes the coalesced restart.
        using (processRestartManager.SuppressRestarts())
        {
            for (int i = 0; i < total; i++)
            {
                var setting = settings[i];

                // A one-shot Action is not a stateful setting to bulk-recommend (mirrors BulkSettingsActionService's
                // reset-loop exclusion). The else branch's BuildPowerCfgApplyValue would return null for it anyway;
                // this guard is the explicit exclusion, and it also covers ApplyRecommendedForFeatureAsync, which
                // does not go through ResolveSettings.
                if (setting.Control is ControlKind.Action)
                    continue;

                try
                {
                    progress?.Report(new TaskProgressDetail
                    {
                        Progress = (double)i / total * 100,
                        StatusText = $"Applying recommended: {setting.Display.Name}",
                        QueueCurrent = i + 1,
                        QueueTotal = total,
                        IsActive = true
                    });

                    bool wroteNothing = false;
                    if (TwoState.Is(setting.Control))
                    {
                        if (TwoState.GetRecommended(setting, currentBuild) is not bool enableValue) continue;
                        await apply.ApplySettingAsync(new ApplySettingRequest
                        {
                            SettingId = setting.Id, Enable = enableValue, SkipValuePrerequisites = true
                        }).ConfigureAwait(false);
                    }
                    else if (setting.Control == ControlKind.Selection)
                    {
                        var powerCfgValue = RecommendedSettingsResolver.BuildPowerCfgApplyValue(setting, useRecommended: true);
                        if (powerCfgValue != null)
                        {
                            await apply.ApplySettingAsync(new ApplySettingRequest
                            {
                                SettingId = setting.Id, Enable = true, Value = powerCfgValue, SkipValuePrerequisites = true
                            }).ConfigureAwait(false);
                        }
                        else
                        {
                            var idx = RecommendedSettingsResolver.GetRecommendedIndex(setting);
                            if (idx is not int recommendedIndex) continue;
                            wroteNothing = recommendedIndex >= 0 && recommendedIndex < setting.States.Count && setting.States[recommendedIndex].WritesNothing && setting.States.Any(s => !s.WritesNothing);
                            await apply.ApplySettingAsync(new ApplySettingRequest
                            {
                                SettingId = setting.Id, Enable = true, Value = recommendedIndex, SkipValuePrerequisites = true
                            }).ConfigureAwait(false);
                        }
                    }
                    else
                    {
                        var valueToApply = RecommendedSettingsResolver.BuildNumericApplyValue(setting, useRecommended: true);
                        if (valueToApply == null) continue;
                        await apply.ApplySettingAsync(new ApplySettingRequest
                        {
                            SettingId = setting.Id, Enable = true, Value = valueToApply, SkipValuePrerequisites = true
                        }).ConfigureAwait(false);
                    }

                    if (!wroteNothing)
                        appliedForRestart.Add(setting);
                    logService.Log(LogLevel.Debug, $"Applied recommended for '{setting.Id}'");
                }
                catch (Exception ex)
                {
                    logService.Log(LogLevel.Warning, $"Failed to apply recommended for '{setting.Id}': {ex.Message}");
                }
            }
        }

        return appliedForRestart;
    }

    public async Task<IReadOnlyList<Setting>> ApplyRecommendedForFeatureAsync(
        string triggerSettingId, ISettingApplicationService apply)
    {
        var featureId = catalogSettingsRegistry.GetFeatureIdForSetting(triggerSettingId)
            ?? throw new InvalidOperationException($"Setting '{triggerSettingId}' has no feature mapping");

        // The catalog registry is current-OS scoped (OS build + hardware + existence), so it already
        // excludes OS-incompatible settings.
        var settings = catalogSettingsRegistry.GetByFeature(featureId)
            .Where(s => s.Id != triggerSettingId)
            .ToList();

        logService.Log(LogLevel.Info, $"Applying recommended for feature '{featureId}' ({settings.Count} candidate settings)");
        return await ApplyRecommendedToSettingsAsync(settings, apply, null).ConfigureAwait(false);
    }

    public async Task ApplyRecommendedSettingsForFeatureAsync(string settingId, ISettingApplicationService apply)
    {
        var applied = await ApplyRecommendedForFeatureAsync(settingId, apply).ConfigureAwait(false);
        await processRestartManager.FlushCoalescedRestartsAsync(applied).ConfigureAwait(false);
    }
}
