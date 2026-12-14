using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Power;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Optimize.Models;
using System.Runtime.InteropServices;

namespace Winhance.Infrastructure.Features.Common.Services;

internal class PowerSettingsQueryService(ILogService logService) : IPowerSettingsQueryService
{
    private volatile List<PowerPlan>? _cachedPlans;
    private DateTime _cacheTime;
    private readonly TimeSpan _cacheTimeout = TimeSpan.FromSeconds(2);
    private readonly object _cacheLock = new();
    private readonly Dictionary<string, (int? min, int? max)> _capabilityCache = new();
    // NO_SUBGROUP_GUID (SUB_NONE) is omitted by ACCESS_SUBGROUP enumeration, so top-level settings like ConnectivityInStandby need an explicit pass.
    private static readonly Guid NoSubgroupGuid = new("fea3413e-7e05-4911-9a71-700331f1c294");
    private readonly Dictionary<string, IReadOnlyList<PowerSettingOption>> _possibleValueCache = new(StringComparer.Ordinal);

    public async Task<List<PowerPlan>> GetAvailablePowerPlansAsync()
    {
        var cached = _cachedPlans;
        if (cached != null)
        {
            lock (_cacheLock)
            {
                if (DateTime.UtcNow - _cacheTime < _cacheTimeout)
                {
                    logService.Log(LogLevel.Debug, $"Using cached power plans ({cached.Count} plans)");
                    return cached;
                }
            }
        }

        try
        {
            logService.Log(LogLevel.Info, "Enumerating power plans via Native API");
            var sortedPlans = EnumeratePowerPlans().OrderByDescending(p => p.IsActive).ThenBy(p => p.Name).ToList();
            lock (_cacheLock)
            {
                _cachedPlans = sortedPlans;
                _cacheTime = DateTime.UtcNow;
            }

            var activePlan = sortedPlans.FirstOrDefault(p => p.IsActive);
            logService.Log(LogLevel.Info, $"Discovered {sortedPlans.Count} system power plans. Active: {activePlan?.Name ?? "None"} ({activePlan?.Guid ?? "N/A"})");

            return sortedPlans;
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Warning, $"Error getting available power plans: {ex.Message}");
            return new List<PowerPlan>();
        }
    }

    private unsafe List<PowerPlan> EnumeratePowerPlans()
    {
        var plans = new List<PowerPlan>();
        var activeGuid = GetActivePowerSchemeGuid();
        byte* buffer = stackalloc byte[16];
        uint index = 0;
        uint bufferSize = 16;

        while (true)
        {
            var ret = PInvoke.PowerEnumerate(null, null, null, POWER_DATA_ACCESSOR.ACCESS_SCHEME, index, buffer, ref bufferSize);
            if (ret == WIN32_ERROR.ERROR_NO_MORE_ITEMS)
                break;

            if (ret == WIN32_ERROR.ERROR_SUCCESS)
            {
                var guid = new Guid(new ReadOnlySpan<byte>(buffer, 16));
                plans.Add(new PowerPlan
                {
                    Guid = guid.ToString(),
                    Name = GetPowerPlanName(guid),
                    IsActive = guid == activeGuid
                });
            }

            index++;
            bufferSize = 16;
        }

        return plans;
    }

    private unsafe Guid GetActivePowerSchemeGuid()
    {
        Guid* active = null;
        try
        {
            if (PInvoke.PowerGetActiveScheme(null, out active) == WIN32_ERROR.ERROR_SUCCESS && active is not null)
            {
                return *active;
            }
            return Guid.Empty;
        }
        finally
        {
            if (active is not null)
            {
                PInvoke.LocalFree((HLOCAL)(IntPtr)active);
            }
        }
    }

    // Windows answers a min/max for a setting that takes a RANGE and nothing for one that takes a list, and that
    // is the discriminator this has to use: for a range setting the possible-setting walk never ends - every index
    // answers success, echoing the index back under the setting's own name ("Turn off display after"). Measured on
    // 24H2 across all 41 power cards: the 15 that report a range are exactly the 15 whose walk runs away.
    public async Task<IReadOnlyList<PowerSettingOption>> GetPossibleValuesAsync(string subgroupGuid, string settingGuid)
    {
        var cacheKey = subgroupGuid + "/" + settingGuid;
        lock (_cacheLock)
        {
            if (_possibleValueCache.TryGetValue(cacheKey, out var cached))
                return cached;
        }

        var (min, max) = await GetPowerSettingCapabilitiesAsync(subgroupGuid, settingGuid).ConfigureAwait(false);

        IReadOnlyList<PowerSettingOption> options = min is null && max is null
            ? await Task.Run(() => ReadPossibleOptions(Guid.Parse(subgroupGuid), Guid.Parse(settingGuid))).ConfigureAwait(false)
            : Array.Empty<PowerSettingOption>();

        lock (_cacheLock)
        {
            _possibleValueCache[cacheKey] = options;
        }
        return options;
    }

    // Walked by NAME, not by value: PowerReadPossibleValue answers a number from a different space than the index
    // powercfg writes (the power button's five choices are indices 0-4 and values 0, 2, 3, 6, 8) and fails outright
    // for settings whose names Windows does have, such as the wireless adapter's power mode. The cap is a guard - no
    // power setting has anywhere near that many choices - so a Windows that stops saying no cannot hang the caller.
    private IReadOnlyList<PowerSettingOption> ReadPossibleOptions(Guid subgroup, Guid setting)
    {
        const uint maxChoices = 64;
        var options = new List<PowerSettingOption>();
        for (uint index = 0; index < maxChoices; index++)
        {
            if (ReadPossibleName(subgroup, setting, index) is not { } name)
                break;
            options.Add(new PowerSettingOption((int)index, name));
        }
        return options;
    }

    // The name Windows shows for one choice, in the language Windows is installed in; null once the index runs past
    // the list, which is what ends the walk.
    private unsafe string? ReadPossibleName(Guid subgroup, Guid setting, uint index)
    {
        uint size = 0;
        if (PInvoke.PowerReadPossibleFriendlyName(null, subgroup, setting, index, null, ref size) != WIN32_ERROR.ERROR_SUCCESS
            || size == 0)
        {
            return null;
        }

        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            return PInvoke.PowerReadPossibleFriendlyName(null, subgroup, setting, index, (byte*)buffer, ref size) == WIN32_ERROR.ERROR_SUCCESS
                ? Marshal.PtrToStringUni(buffer)
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private unsafe string GetPowerPlanName(Guid schemeGuid)
    {
        uint bufferSize = 0;
        // First call to get size
        _ = PInvoke.PowerReadFriendlyName(null, schemeGuid, null, null, null, ref bufferSize);

        if (bufferSize == 0) return "Unknown Power Plan";

        IntPtr buffer = Marshal.AllocHGlobal((int)bufferSize);
        try
        {
            var ret = PInvoke.PowerReadFriendlyName(null, schemeGuid, null, null, (byte*)buffer, ref bufferSize);
            if (ret == WIN32_ERROR.ERROR_SUCCESS)
            {
                return Marshal.PtrToStringUni(buffer) ?? "Unknown Power Plan";
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        return "Unknown Power Plan";
    }

    public void InvalidateCache()
    {
        lock (_cacheLock)
        {
            _cachedPlans = null;
            _capabilityCache.Clear();
            _possibleValueCache.Clear();
        }
    }

    public async Task<PowerPlan> GetActivePowerPlanAsync()
    {
        try
        {
            var activeGuid = GetActivePowerSchemeGuid();
            if (activeGuid == Guid.Empty)
            {
                return new PowerPlan { Guid = "", Name = "Unknown", IsActive = true };
            }

            var name = GetPowerPlanName(activeGuid);
            return new PowerPlan
            {
                Guid = activeGuid.ToString(),
                Name = name,
                IsActive = true
            };
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Warning, $"Error getting active power plan: {ex.Message}");
            return new PowerPlan { Guid = "", Name = "Unknown", IsActive = true };
        }
    }

    // Reads only what the caller asked for: two native calls per setting against one scheme lookup, where
    // GetAllPowerSettingsACDCAsync below costs ~225 PowerEnumerate + ~400 PowerRead* no matter how small the
    // batch. Keyed and filtered identically to it, so a caller can swap between the two.
    public async Task<Dictionary<string, (int? acValue, int? dcValue)>> GetPowerSettingsACDCAsync(IReadOnlyCollection<(string subgroupGuid, string settingGuid)> settings)
    {
        try
        {
            return await Task.Run(() =>
            {
                var results = new Dictionary<string, (int? acValue, int? dcValue)>(StringComparer.OrdinalIgnoreCase);

                var schemeGuid = GetActivePowerSchemeGuid();
                if (schemeGuid == Guid.Empty) return results;

                foreach (var (subgroup, setting) in settings)
                {
                    if (!Guid.TryParse(subgroup, out var subGuid) || !Guid.TryParse(setting, out var setGuid))
                        continue;

                    ReadAcDcInto(schemeGuid, subGuid, setGuid, results);
                }

                return results;
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Error, $"Error in GetPowerSettingsACDCAsync: {ex.Message}");
            return new Dictionary<string, (int?, int?)>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public async Task<Dictionary<string, (int? acValue, int? dcValue)>> GetAllPowerSettingsACDCAsync(string powerPlanGuid = "SCHEME_CURRENT")
    {
        try
        {
            return await Task.Run(() => ReadAllPowerSettings(powerPlanGuid)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Error, $"Error in GetAllPowerSettingsACDCAsync: {ex.Message}");
            return new Dictionary<string, (int?, int?)>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private unsafe Dictionary<string, (int? acValue, int? dcValue)> ReadAllPowerSettings(string powerPlanGuid)
    {
        var results = new Dictionary<string, (int? acValue, int? dcValue)>(StringComparer.OrdinalIgnoreCase);

        Guid schemeGuid;
        if (string.Equals(powerPlanGuid, "SCHEME_CURRENT", StringComparison.OrdinalIgnoreCase))
            schemeGuid = GetActivePowerSchemeGuid();
        else if (!Guid.TryParse(powerPlanGuid, out schemeGuid))
            return results;

        if (schemeGuid == Guid.Empty)
            return results;

        uint subIndex = 0;
        uint bufferSize = 16;
        byte* buffer = stackalloc byte[16];
        while (true)
        {
            var ret = PInvoke.PowerEnumerate(null, schemeGuid, null, POWER_DATA_ACCESSOR.ACCESS_SUBGROUP, subIndex, buffer, ref bufferSize);
            if (ret == WIN32_ERROR.ERROR_NO_MORE_ITEMS) break;
            if (ret == WIN32_ERROR.ERROR_SUCCESS)
                EnumerateSubgroupSettings(schemeGuid, new Guid(new ReadOnlySpan<byte>(buffer, 16)), results);
            subIndex++;
            bufferSize = 16;
        }

        EnumerateSubgroupSettings(schemeGuid, NoSubgroupGuid, results);
        return results;
    }

    private static unsafe void EnumerateSubgroupSettings(Guid schemeGuid, Guid subGuid, Dictionary<string, (int? acValue, int? dcValue)> results)
    {
        uint setIndex = 0;
        uint setBufferSize = 16;
        byte* setBuffer = stackalloc byte[16];
        while (true)
        {
            var setRet = PInvoke.PowerEnumerate(null, schemeGuid, subGuid, POWER_DATA_ACCESSOR.ACCESS_INDIVIDUAL_SETTING, setIndex, setBuffer, ref setBufferSize);
            if (setRet == WIN32_ERROR.ERROR_NO_MORE_ITEMS) break;
            if (setRet == WIN32_ERROR.ERROR_SUCCESS)
                ReadAcDcInto(schemeGuid, subGuid, new Guid(new ReadOnlySpan<byte>(setBuffer, 16)), results);
            setIndex++;
            setBufferSize = 16;
        }
    }

    // Absent readings are omitted so callers share the same "missing on machine" contract across paths.
    private static void ReadAcDcInto(
        Guid schemeGuid, Guid subGuid, Guid setGuid,
        Dictionary<string, (int? acValue, int? dcValue)> results)
    {
        int? ac = PInvoke.PowerReadACValueIndex(null, schemeGuid, subGuid, setGuid, out uint acIndex) == WIN32_ERROR.ERROR_SUCCESS
            ? (int)acIndex : null;
        int? dc = PInvoke.PowerReadDCValueIndex(null, schemeGuid, subGuid, setGuid, out uint dcIndex) == (uint)WIN32_ERROR.ERROR_SUCCESS
            ? (int)dcIndex : null;
        if (ac.HasValue || dc.HasValue)
            results[setGuid.ToString()] = (ac, dc);
    }

    private async Task<(int? minValue, int? maxValue)> GetPowerSettingCapabilitiesAsync(string subgroupGuid, string settingGuid)
    {
        var cacheKey = settingGuid;

        lock (_cacheLock)
        {
            if (_capabilityCache.TryGetValue(cacheKey, out var cached))
            {
                logService.Log(LogLevel.Debug, $"Using cached capabilities for {cacheKey}");
                return cached;
            }
        }

        try
        {
            var capabilities = await Task.Run(() =>
            {
                var subGuid = Guid.Parse(subgroupGuid);
                var setGuid = Guid.Parse(settingGuid);

                int? min = null, max = null;

                if (PInvoke.PowerReadValueMin(null, subGuid, setGuid, out uint minVal) == WIN32_ERROR.ERROR_SUCCESS)
                    min = (int)minVal;

                if (PInvoke.PowerReadValueMax(null, subGuid, setGuid, out uint maxVal) == WIN32_ERROR.ERROR_SUCCESS)
                    max = (int)maxVal;

                return (min, max);
            }).ConfigureAwait(false);

            lock (_cacheLock)
            {
                _capabilityCache[cacheKey] = capabilities;
            }

            logService.Log(LogLevel.Info,
                $"Power setting '{cacheKey}' capabilities: Min={capabilities.min}, Max={capabilities.max}");

            return capabilities;
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Error,
                $"Error querying capabilities for {cacheKey}: {ex.Message}");
            return (null, null);
        }
    }

    public async Task<bool> IsSettingHardwareControlledAsync(string subgroupGuid, string settingGuid)
    {
        var (minValue, maxValue) = await GetPowerSettingCapabilitiesAsync(subgroupGuid, settingGuid).ConfigureAwait(false);

        bool isHardwareControlled = minValue == 0 && maxValue == 0;

        if (isHardwareControlled)
        {
            logService.Log(LogLevel.Info,
                $"Setting '{settingGuid}' is hardware-controlled (Min=0, Max=0)");
        }

        return isHardwareControlled;
    }

}