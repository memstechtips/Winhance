namespace Winhance.Core.Features.Common.Catalog;

// Recovers REG_BINARY blobs mis-saved as REG_SZ without clobbering packed bits (null = refuse write).
public static class BinaryValueRecovery
{
    public const int MinimumLength = 12;

    public static byte[]? Resolve(object? currentValue, int byteIndex)
    {
        int minLength = Math.Max(MinimumLength, byteIndex + 1);
        return currentValue switch
        {
            byte[] bytes => bytes,
            null => new byte[minLength],
            // UTF-16LE string bytes preserve the original payload except trailing null-terminator zeros.
            string text => RecoverUtf16Bytes(text, minLength),
            _ => null,
        };
    }

    private static byte[] RecoverUtf16Bytes(string text, int minLength)
    {
        var recovered = System.Text.Encoding.Unicode.GetBytes(text);
        var buffer = new byte[Math.Max(minLength, recovered.Length)];
        Array.Copy(recovered, buffer, recovered.Length);
        return buffer;
    }

    public static bool IsRecoveredFromString(object? currentValue) => currentValue is string;
}
