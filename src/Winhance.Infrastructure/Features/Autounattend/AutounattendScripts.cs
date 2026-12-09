using System.Reflection;
using Winhance.Core.Features.Autounattend;
using Winhance.Infrastructure.Features.Autounattend.Helpers;

namespace Winhance.Infrastructure.Features.Autounattend;

internal static class AutounattendScripts
{
    public const string ExtractDescription = "Loads Scripts in this XML File";

    // Windows Setup caches the answer file at C:\Windows\Panther\unattend.xml before specialize runs.
    public const string ExtractCommand =
        "powershell.exe -NoProfile -WindowStyle Hidden -Command \"$xml = [xml]::new(); $xml.Load('C:\\Windows\\Panther\\unattend.xml'); $sb = [scriptblock]::Create( $xml.unattend.Extensions.ExtractScript ); Invoke-Command -ScriptBlock $sb -ArgumentList $xml;\"";

    private const string ExtractScriptResource = "Winhance.Infrastructure.Resources.Autounattend.ExtractScript.ps1";

    private const string SetComputerNameResource = "Winhance.Infrastructure.Resources.Autounattend.SetComputerName.ps1";

    private const string ExtraPartitionsResource = "Winhance.Infrastructure.Resources.Autounattend.ExtraPartitions.ps1";

    private const string DesktopBackgroundResource = "Winhance.Infrastructure.Resources.Native.DesktopBackgroundInterop.cs";

    private static readonly Lazy<string> ExtractScriptBody = new(() => Read(ExtractScriptResource));

    private static readonly Lazy<string> SetComputerNameBody = new(() => Read(SetComputerNameResource));

    private static readonly Lazy<string> ExtraPartitionsBody = new(() => Read(ExtraPartitionsResource));

    // The C# the app compiles for IDesktopWallpaper, shipped as text so Add-Type compiles the same source
    // on the new PC. One implementation, two compilers.
    private static readonly Lazy<string> DesktopBackgroundBody = new(() => Read(DesktopBackgroundResource));

    public static string ExtractScript => ExtractScriptBody.Value;

    public static string DesktopBackgroundInterop => DesktopBackgroundBody.Value;

    // The prefix keeps only letters, digits and dashes, so it sits safely inside the script's quotes.
    public static string SetComputerName(string? typedName) => SetComputerNameBody.Value
        .Replace("{{prefix}}", UniqueComputerName.Prefix(typedName), StringComparison.Ordinal)
        .Replace("{{placeholder-serials}}", string.Join(", ", UniqueComputerName.PlaceholderSerials.Select(s => $"'{s}'")), StringComparison.Ordinal);

    public static string ExtraPartitions(string? windowsSizeSpec, IReadOnlyList<ExtraPartitionSpec> extras)
    {
        var entries = extras.Select(e =>
        {
            var format = e.Format switch
            {
                ExtraPartitionFormat.DevDrive => "DevDrive",
                ExtraPartitionFormat.Refs => "ReFS",
                ExtraPartitionFormat.ExFat => "exFAT",
                ExtraPartitionFormat.Fat32 => "FAT32",
                _ => "NTFS",
            };
            var onConflict = e.OnConflict == ExtraPartitionConflictBehavior.Fail ? "fail" : "next";
            return $"    @{{ Label = '{Esc(e.Label)}'; Format = '{format}'; SizeSpec = '{Esc(e.SizeExpr)}'; MinSizeSpec = '{Esc(e.MinSizeExpr)}'; PreferredLetter = '{Esc(e.PreferredLetter)}'; OnConflict = '{onConflict}' }}";
        });

        return ExtraPartitionsBody.Value
            .Replace("{{windows-size-spec}}", Esc(windowsSizeSpec), StringComparison.Ordinal)
            .Replace("{{extra-partitions}}", string.Join("\r\n", entries), StringComparison.Ordinal);

        static string Esc(string? value) => PowerShellScriptUtilities.EscapePowerShellString(value) ?? string.Empty;
    }

    private static string Read(string resource)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new FileNotFoundException($"Embedded resource not found: {resource}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
