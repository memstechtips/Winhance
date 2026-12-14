using System.Globalization;
using Winhance.Core.Features.Common.Interfaces;

namespace Winhance.Core.Features.Common.Catalog;

// Only targets live on the context's current build are read (Target.AppliesTo); PowerCfg targets are read by a later wiring step.
public static class CatalogDiscovery
{
    public static SettingDetection Detect(Setting setting, IDetectionContext context, PowerContext powerContext = PowerContext.AC)
    {
        if (setting.Detector is { } detector)
        {
            foreach (var target in setting.Targets)
            {
                if (!target.IsActiveOn(context.CurrentBuild))
                    continue;
                if (target is RegTarget reg && !reg.ApplyOnly && RegTargetReader.Read(reg, context).KindMismatch)
                    return SettingDetection.Malformed(DescribeKindMismatch(reg, context));
            }
            return SettingDetection.FromLabel(detector.Detect(setting, context));
        }

        var readings = new DictReadings();
        var activeKeys = new HashSet<string>();
        var regReadTargets = new List<RegTarget>(); // active, read-authoritative registry targets, in order
        bool allRegistry = true;
        foreach (var target in setting.Targets)
        {
            if (!target.IsActiveOn(context.CurrentBuild))
                continue;

            activeKeys.Add(target.Key);

            if (target is RegTarget reg)
            {
                var reading = RegTargetReader.Read(reg, context);

                // Short-circuit malformed values on readable targets before running either matcher.
                if (reading.KindMismatch && !reg.ApplyOnly)
                    return SettingDetection.Malformed(DescribeKindMismatch(reg, context));

                readings.Set(reg.Key, reading.Value, reading.Present);
                if (!reg.ApplyOnly)
                    regReadTargets.Add(reg);
            }
            else if (target is TaskTarget task)
            {
                // A scheduled task reads as its enabled flag; an absent task (null) reads as not present.
                bool? enabled = context.ScheduledTaskEnabled(task.TaskPath);
                readings.Set(task.Key, enabled, present: enabled.HasValue);
                allRegistry = false;
            }
            else if (target is PowerCfgTarget power)
            {
                int? value = context.PowerCfgValue(power.SubgroupGuid, power.SettingGuid, powerContext);
                readings.Set(power.Key, value, present: value.HasValue);
                allRegistry = false;
            }
            else if (target is DnsTarget dns)
            {
                var (value, present) = ReadDns(dns, context);
                readings.Set(dns.Key, value, present);
                allRegistry = false;
            }
        }

        // Single non-override read target uses precedence; multi-key registry and non-registry use full matching.
        bool precedenceShaped = regReadTargets.Count(t => !IsOverride(t)) == 1;
        if (allRegistry && regReadTargets.Count > 0 && precedenceShaped)
            return SettingDetection.FromLabel(DetectByPrecedence(setting.States, readings, regReadTargets));

        var (label, catchAll) = StateDetectionEngine.Match(setting.States, readings, activeKeys);
        return SettingDetection.FromLabel(label) with { CatchAll = catchAll };
    }

    // A server's encryption parts read as absent while it is Off, so only a choice the user made shows up in a saved
    // config's custom values.
    public static (object? Value, bool Present) ReadDns(DnsTarget target, IDetectionContext context)
    {
        bool ipv6 = target.Slot is DnsSlot.Preferred6 or DnsSlot.Alternate6;
        int index = target.Slot is DnsSlot.Preferred or DnsSlot.Preferred6 ? 0 : 1;
        if (context.DnsServersOfActiveAdapter().Where(s => s.IsIPv6 == ipv6).ElementAtOrDefault(index) is not { } server)
            return (null, false);

        return target.Part switch
        {
            DnsPart.Address => (server.Address, true),
            _ when server.Doh == DohMode.Off => (null, false),
            DnsPart.Encryption => ((int)server.Doh, true),
            DnsPart.Template => (server.Template, server.Template is not null),
            _ => (server.Fallback, true),
        };
    }

    // Only runs on the malformed path, so the extra re-read costs nothing in the normal case.
    private static string DescribeKindMismatch(RegTarget reg, IDetectionContext context)
    {
        foreach (var path in RegTargetReader.OrderHklmFirst(reg.Paths))
        {
            var raw = context.GetValue(path, reg.ValueName);
            if (raw is null)
                continue;

            string actual = context.GetValueKind(path, reg.ValueName)?.ToString() ?? raw.GetType().Name;
            return $"'{reg.ValueName}' under '{path}' is stored as {actual} but the catalog expects {reg.Type}";
        }

        return $"'{reg.ValueName}' is stored under a type the catalog ({reg.Type}) cannot read";
    }

    private static bool IsOverride(RegTarget target) => target.IsGroupPolicy || target.Overrides;

    // Precedence: a present override target wins, else the first present target, else the first target. A PRESENT
    // value Winhance does not recognize reports Custom (null); an ABSENT deciding value falls to the IsFallback state.
    private static string? DetectByPrecedence(
        IReadOnlyList<SettingState> states, IStateReadings readings, IReadOnlyList<RegTarget> regTargets)
    {
        bool Present(string key)
        {
            readings.TryGet(key, out _, out var present);
            return present;
        }

        RegTarget deciding =
            regTargets.FirstOrDefault(t => IsOverride(t) && Present(t.Key))
            ?? regTargets.FirstOrDefault(t => Present(t.Key))
            ?? regTargets[0];

        SettingState? fallback = null;
        foreach (var state in states)
        {
            if (state.IsFallback)
                fallback = state;
            if (state.Set.TryGetValue(deciding.Key, out var expected))
            {
                readings.TryGet(deciding.Key, out var current, out var present);
                if (expected.Matches(current, present))
                    return state.Label.Value;
            }
        }

        // Nothing matched. A present deciding value that no state recognizes is genuinely Custom (null);
        // an absent deciding value still falls to the IsFallback state.
        return Present(deciding.Key) ? null : fallback?.Label.Value;
    }

    public static int? DetectValue(Setting setting, IDetectionContext context, PowerContext powerContext = PowerContext.AC)
    {
        foreach (var target in setting.Targets)
        {
            if (!target.IsActiveOn(context.CurrentBuild))
                continue;
            if (target is PowerCfgTarget power)
                return context.PowerCfgValue(power.SubgroupGuid, power.SettingGuid, powerContext);
            if (target is RegTarget reg && !reg.ReadOnly)
            {
                var reading = RegTargetReader.Read(reg, context);
                if (reading.KindMismatch)
                    return null;
                if (reading.Present)
                    return ParseNumericReading(reading.Value);
                return setting.Numeric?.WindowsDefault
                    .FirstOrDefault(cv => cv.Context is PowerContext.Always or PowerContext.AC)?.Value;
            }
        }
        return null;
    }

    private static int? ParseNumericReading(object? value) => value switch
    {
        int i => i,
        long l => (int)l,
        short s => s,
        byte b => b,
        uint ui => (int)ui,
        string str when int.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => null,
    };

    internal sealed class DictReadings : IStateReadings
    {
        private readonly Dictionary<string, (object? Value, bool Present)> _readings = new();

        public void Set(string targetKey, object? value, bool present) => _readings[targetKey] = (value, present);

        public bool TryGet(string targetKey, out object? value, out bool present)
        {
            if (_readings.TryGetValue(targetKey, out var entry))
            {
                value = entry.Value;
                present = entry.Present;
                return true;
            }
            value = null;
            present = false;
            return false;
        }
    }
}
