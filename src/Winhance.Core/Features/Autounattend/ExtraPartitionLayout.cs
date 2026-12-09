using System.Globalization;
using Winhance.Core.Features.Common.Catalog;

namespace Winhance.Core.Features.Autounattend;

public enum ExtraPartitionFormat
{
    Ntfs,
    DevDrive,
    Refs,
    ExFat,
    Fat32,
}

public enum ExtraPartitionConflictBehavior
{
    Next,
    Fail,
}

public enum PartitionSizeKind
{
    Remaining,
    Percentage,
    FixedBytes,
    Variable,
}

public readonly record struct PartitionSizeSpec(PartitionSizeKind Kind, double Percent, long FixedBytes)
{
    public static PartitionSizeSpec Remaining => new(PartitionSizeKind.Remaining, 0, 0);
    public static PartitionSizeSpec Variable => new(PartitionSizeKind.Variable, 0, 0);
    public static PartitionSizeSpec OfPercent(double percent) => new(PartitionSizeKind.Percentage, percent, 0);
    public static PartitionSizeSpec OfBytes(long bytes) => new(PartitionSizeKind.FixedBytes, 0, bytes);
}

public sealed record ExtraPartitionSpec(
    string Label,
    ExtraPartitionFormat Format,
    string SizeExpr,
    string MinSizeExpr,
    string PreferredLetter,
    ExtraPartitionConflictBehavior OnConflict);

public sealed record ExtraPartitionResolution(long WindowsBytes, IReadOnlyList<long?> ExtraBytes);

public static class ExtraPartitionLayout
{
    public const long OneMib = 1024L * 1024L;
    public const long OneGib = 1024L * 1024L * 1024L;
    public const long MinPartitionBytes = 16L * OneMib;
    public const long DevDriveMinBytes = 50L * OneGib;
    public const long MinStaticWindowsMegabytes = 20480L;

    public static bool TryParseSize(string? expr, out PartitionSizeSpec spec)
    {
        if (string.IsNullOrWhiteSpace(expr))
        {
            spec = PartitionSizeSpec.Remaining;
            return true;
        }

        var trimmed = expr.Trim();
        if (TextRule.IsVariable(trimmed))
        {
            spec = PartitionSizeSpec.Variable;
            return true;
        }

        if (trimmed.EndsWith('%'))
        {
            var numberPart = trimmed[..^1];
            if (double.TryParse(numberPart, NumberStyles.Float, CultureInfo.InvariantCulture, out var pct) && pct > 0)
            {
                spec = PartitionSizeSpec.OfPercent(pct);
                return true;
            }

            spec = default;
            return false;
        }

        long unitBytes = OneGib;
        string digits = trimmed;
        if (trimmed.EndsWith("GB", StringComparison.OrdinalIgnoreCase))
        {
            digits = trimmed[..^2];
            unitBytes = OneGib;
        }
        else if (trimmed.EndsWith("MB", StringComparison.OrdinalIgnoreCase))
        {
            digits = trimmed[..^2];
            unitBytes = OneMib;
        }

        if (double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0)
        {
            spec = PartitionSizeSpec.OfBytes((long)(value * unitBytes));
            return true;
        }

        spec = default;
        return false;
    }

    public static bool TryParseFixedMegabytes(string? expr, out long megabytes)
    {
        if (TryParseSize(expr, out var spec) && spec.Kind == PartitionSizeKind.FixedBytes)
        {
            megabytes = spec.FixedBytes / OneMib;
            return megabytes > 0;
        }

        megabytes = 0;
        return false;
    }

    public static ExtraPartitionResolution Resolve(
        long poolBytes,
        string? windowsSizeExpr,
        IReadOnlyList<ExtraPartitionSpec> extras)
    {
        var winSpec = TryParseSize(windowsSizeExpr, out var parsedWin) ? parsedWin : PartitionSizeSpec.Remaining;
        var extraSpecs = new PartitionSizeSpec[extras.Count];
        var minBytes = new long[extras.Count];

        for (int i = 0; i < extras.Count; i++)
        {
            extraSpecs[i] = TryParseSize(extras[i].SizeExpr, out var s) ? s : PartitionSizeSpec.Remaining;
            long configuredMin = TryParseSize(extras[i].MinSizeExpr, out var m) && m.Kind == PartitionSizeKind.FixedBytes
                ? m.FixedBytes
                : 0L;
            long devDriveFloor = extras[i].Format == ExtraPartitionFormat.DevDrive ? DevDriveMinBytes : 0L;
            minBytes[i] = Math.Max(Math.Max(configuredMin, devDriveFloor), MinPartitionBytes);
        }

        var skipped = new bool[extras.Count];
        long winBytes = 0;
        var currentExtras = new long[extras.Count];

        while (true)
        {
            long totalFixed = winSpec.Kind == PartitionSizeKind.FixedBytes ? winSpec.FixedBytes : 0L;
            double totalPercent = winSpec.Kind == PartitionSizeKind.Percentage ? winSpec.Percent : 0.0;
            int remainingCount = winSpec.Kind is PartitionSizeKind.Remaining or PartitionSizeKind.Variable ? 1 : 0;

            for (int i = 0; i < extras.Count; i++)
            {
                if (skipped[i])
                    continue;

                switch (extraSpecs[i].Kind)
                {
                    case PartitionSizeKind.FixedBytes:
                        totalFixed += extraSpecs[i].FixedBytes;
                        break;
                    case PartitionSizeKind.Percentage:
                        totalPercent += extraSpecs[i].Percent;
                        break;
                    default:
                        remainingCount++;
                        break;
                }
            }

            long remainingForDynamic = Math.Max(0L, poolBytes - totalFixed);

            winBytes = AlignDownMib(ComputeBytes(winSpec, remainingForDynamic, totalPercent, remainingCount));
            int lastFailing = -1;

            for (int i = 0; i < extras.Count; i++)
            {
                if (skipped[i])
                    continue;

                long computed = AlignDownMib(ComputeBytes(extraSpecs[i], remainingForDynamic, totalPercent, remainingCount));
                currentExtras[i] = computed;
                if (computed < minBytes[i])
                    lastFailing = i;
            }

            if (lastFailing >= 0)
            {
                skipped[lastFailing] = true;
                continue;
            }

            break;
        }

        var resultExtras = new long?[extras.Count];
        for (int i = 0; i < extras.Count; i++)
            resultExtras[i] = skipped[i] ? null : currentExtras[i];

        return new ExtraPartitionResolution(winBytes, resultExtras);
    }

    private static long ComputeBytes(
        PartitionSizeSpec spec,
        long remainingForDynamic,
        double totalPercent,
        int remainingCount)
    {
        return spec.Kind switch
        {
            PartitionSizeKind.FixedBytes => spec.FixedBytes,
            PartitionSizeKind.Percentage => remainingCount > 0 && totalPercent < 100.0
                ? (long)(remainingForDynamic * (spec.Percent / 100.0))
                : (long)(remainingForDynamic * (spec.Percent / totalPercent)),
            _ => totalPercent > 0.0
                ? (totalPercent < 100.0 && remainingCount > 0
                    ? (long)(remainingForDynamic * ((100.0 - totalPercent) / 100.0) / remainingCount)
                    : 0L)
                : (remainingCount > 0 ? remainingForDynamic / remainingCount : 0L),
        };
    }

    private static long AlignDownMib(long bytes) => bytes <= 0 ? 0L : (bytes / OneMib) * OneMib;
}
