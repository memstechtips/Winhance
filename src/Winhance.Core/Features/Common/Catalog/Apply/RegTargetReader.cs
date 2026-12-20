using Winhance.Core.Features.Common.Interfaces;

namespace Winhance.Core.Features.Common.Catalog;

// Mirror paths fold HKLM-first to the first non-null read. A present value of the wrong CLR type reads as
// Malformed, never as the raw value: a wrong-format value must not surface as "Custom".
public static class RegTargetReader
{
    public static TargetReading Read(RegTarget target, IDetectionContext ctx)
    {
        if (target.ValueName is null)
            return OrderHklmFirst(target.Paths).Any(ctx.KeyExists) ? TargetReading.Of(null) : TargetReading.Absent;

        if (target.PerNetworkInterface || target.PerMonitor)
            return ReadPerSubkey(target, ctx);

        var raw = OrderHklmFirst(target.Paths).Select(path => ReadValue(target, path, ctx)).FirstOrDefault(v => v is not null);

        if (raw is null)
            return TargetReading.Absent;

        if (target.CompositeStringKey is { } compositeKey)
        {
            if (raw is not string composite)
                return TargetReading.Malformed; // packed sub-keys can only live in a string
            foreach (var entry in composite.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = entry.IndexOf('=');
                if (eq > 0 && string.Equals(entry[..eq], compositeKey, StringComparison.OrdinalIgnoreCase))
                    return TargetReading.Of(entry[(eq + 1)..]);
            }
            return TargetReading.Absent; // sub-key not present -> absent (the string itself is fine)
        }

        // ";"-separated list after a fixed prefix -> bool. A "showonly:" allow-list is the same fact inverted: the
        // item is listed (hidden) when it is NOT in the allow-list. An empty allow-list hides every page: Settings
        // will not open at all while it is set.
        if (target.ListItem is { } listItem)
        {
            if (raw is not string list)
                return TargetReading.Malformed;
            if (ListItems(list, target.ListPrefix) is { } items)
                return TargetReading.Of(items.Contains(listItem, StringComparer.OrdinalIgnoreCase));
            if (ShowOnlyItems(list) is { } allowed)
                return TargetReading.Of(!allowed.Contains(listItem, StringComparer.OrdinalIgnoreCase));
            return TargetReading.Of(false);
        }

        // Decimal-string flags bit test -> bool (e.g. accessibility Flags "62")
        if (target.StringFlagMask is { } flagMask)
        {
            if (raw is not string flagStr)
                return TargetReading.Malformed;
            if (long.TryParse(flagStr, out var flags))
                return TargetReading.Of((flags & flagMask) == flagMask);
            return TargetReading.Absent; // right type, unparseable content - treat as absent
        }

        if (target.BitMask is { } mask && target.ByteIndex is { } maskIdx)
        {
            if (raw is not byte[] maskBlob)
                return TargetReading.Malformed;
            if (maskBlob.Length > maskIdx)
                return TargetReading.Of((maskBlob[maskIdx] & mask) == mask);
            return TargetReading.Absent; // right type, blob too short
        }

        if (target.ByteOnly && target.ByteIndex is { } byteIdx)
        {
            if (raw is not byte[] byteBlob)
                return TargetReading.Malformed;
            if (byteBlob.Length > byteIdx)
                return TargetReading.Of(byteBlob[byteIdx]);
            return TargetReading.Absent; // right type, blob too short
        }

        // Plain value: not type-checked against RegTarget.Type because CatalogValueComparer is numeric-lenient.
        return TargetReading.Of(raw);
    }

    // The writer puts the value under every sub-key of the path, never on the parent, so the read looks there. Sub-keys
    // without the value are skipped (an adapter or monitor added after the apply must not undo it); sub-keys holding
    // disagreeing values return TargetReading.Absent, which resolves through the setting's absent or fallback state.
    private static TargetReading ReadPerSubkey(RegTarget target, IDetectionContext ctx)
    {
        foreach (var path in OrderHklmFirst(target.Paths))
        {
            var values = ctx.GetSubKeyNames(path)
                .Select(subKey => ctx.GetValue($@"{path}\{subKey}", target.ValueName))
                .OfType<object>()
                .ToList();
            if (values.Count == 0)
                continue;
            return values.All(v => Equals(v, values[0])) ? TargetReading.Of(values[0]) : TargetReading.Absent;
        }
        return TargetReading.Absent;
    }

    public static object? ReadValue(RegTarget target, string path, IDetectionContext ctx) =>
        target is MessageDurationTarget duration ? ctx.GetMessageDuration(duration) : ctx.GetValue(path, target.ValueName);

    // Null when the value does not start with the prefix, so a writer can leave a list it does not own alone.
    public static List<string>? ListItems(string value, string prefix) =>
        value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? value[prefix.Length..].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
            : null;

    public const string ShowOnlyPrefix = "showonly:";

    public static List<string>? ShowOnlyItems(string value) => ListItems(value, ShowOnlyPrefix);

    public static RegTarget Target(Setting setting, string key) => setting.Targets.OfType<RegTarget>().First(t => t.Key == key);

    public static object? Read(Setting setting, string key, IDetectionContext ctx) => Read(Target(setting, key), ctx).Value;

    // Internal so CatalogDiscovery can name the same winning path when describing a malformed value.
    internal static IEnumerable<string> OrderHklmFirst(IReadOnlyList<string> paths)
        => paths.OrderByDescending(p => p.StartsWith("HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase));
}

// Present is false when the target is absent OR unusable, so no matcher sees a value it cannot interpret.
// KindMismatch: the value exists but its CLR type cannot satisfy the target's shape - malformed, not absent.
public readonly record struct TargetReading(object? Value, bool Present, bool KindMismatch)
{
    public static readonly TargetReading Absent = new(null, false, false);

    public static TargetReading Of(object? value) => new(value, true, false);

    // Never Present: a malformed value must not reach the matchers.
    public static readonly TargetReading Malformed = new(null, false, true);
}
