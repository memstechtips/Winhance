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

public sealed record ExtraPartitionSpec(
    string Label,
    ExtraPartitionFormat Format,
    string SizeExpr,
    string MinSizeExpr,
    string PreferredLetter,
    ExtraPartitionConflictBehavior OnConflict);

public static class ExtraPartitionLayout
{
    public const long OneMib = 1024L * 1024L;
    public const long MinStaticWindowsMegabytes = 20480L;

    public static bool TryParseFixedMegabytes(string? expr, out long megabytes)
    {
        megabytes = 0;
        if (string.IsNullOrWhiteSpace(expr))
            return false;

        var trimmed = expr.Trim();
        if (TextRule.IsVariable(trimmed) || trimmed.EndsWith('%'))
            return false;

        long unitBytes = 1024L * OneMib;
        string digits = trimmed;
        if (trimmed.EndsWith("GB", StringComparison.OrdinalIgnoreCase))
            digits = trimmed[..^2];
        else if (trimmed.EndsWith("MB", StringComparison.OrdinalIgnoreCase))
        {
            digits = trimmed[..^2];
            unitBytes = OneMib;
        }

        if (double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0)
        {
            megabytes = (long)(value * unitBytes) / OneMib;
            return megabytes > 0;
        }

        return false;
    }
}
