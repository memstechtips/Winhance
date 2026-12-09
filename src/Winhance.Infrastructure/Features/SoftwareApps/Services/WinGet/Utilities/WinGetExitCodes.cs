using System.ComponentModel;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services.WinGet.Utilities;

// Values and names from winget-cli doc/windows/package-manager/winget/returnCodes.md.
internal static class WinGetExitCodes
{
    public const int Ok = 0;

    public const int CancelSignalReceived = unchecked((int)0x8A150005);
    // SHELLEXEC_INSTALL_FAILED: the package's own installer ran and returned an error.
    public const int InstallerFailed = unchecked((int)0x8A150006);
    public const int DownloadFailed = unchecked((int)0x8A150008);
    public const int NoApplicableInstallers = unchecked((int)0x8A150010);
    public const int InstallerHashMismatch = unchecked((int)0x8A150011);
    public const int PackageNotFound = unchecked((int)0x8A150014);
    // The id matched more than one installed package, such as a per-machine and a per-user install of one app.
    public const int MultiplePackagesFound = unchecked((int)0x8A150016);
    public const int StoreBlockedByPolicy = unchecked((int)0x8A15001B);
    public const int StoreAppBlockedByPolicy = unchecked((int)0x8A15001C);
    public const int UpdateNotApplicable = unchecked((int)0x8A15002B);
    public const int NoUninstallInfoFound = unchecked((int)0x8A15002F);
    public const int ExecUninstallCommandFailed = unchecked((int)0x8A150030);
    public const int BlockedByPolicy = unchecked((int)0x8A15003A);
    public const int PackageAgreementsNotAccepted = unchecked((int)0x8A150041);
    public const int SourceAgreementsNotAccepted = unchecked((int)0x8A150046);
    public const int FailedToOpenAllSources = unchecked((int)0x8A15004B);
    public const int PackageAlreadyInstalled = unchecked((int)0x8A150061);
    public const int ZeroByteInstaller = unchecked((int)0x8A150086);
    public const int NoNetwork = unchecked((int)0x8A150107);
    public const int RebootRequiredToFinish = unchecked((int)0x8A150109);
    public const int RebootInitiated = unchecked((int)0x8A15010B);
    public const int CancelledByUser = unchecked((int)0x8A15010C);
    public const int InstallBlockedByPolicy = unchecked((int)0x8A15010F);

    // winget will not remove a user-scope package from an elevated session; the same command run unelevated works.
    public const int NoAdminUninstallForUserScope = unchecked((int)0x8A15007D);

    // Windows FACILITY_HTTP (25 = 0x19) encodes HTTP status codes in the low 16 bits of 0x8019xxxx HRESULTs.
    private const int FacilityHttp = 25;

    public static bool IsSuccess(int exitCode)
        => exitCode is Ok or RebootRequiredToFinish or RebootInitiated or PackageAlreadyInstalled or UpdateNotApplicable;

    // WinGet wraps any non-zero uninstaller exit into EXEC_UNINSTALL_COMMAND_FAILED even when the uninstall
    // succeeded (Chromium-based apps always return 19), so these are verified by checking whether the package is still installed.
    public static bool IsUninstallVerifiable(int exitCode)
        => exitCode == ExecUninstallCommandFailed || exitCode == NoUninstallInfoFound;

    public static bool TryGetHttpStatusCode(int exitCode, out int statusCode)
    {
        var hr = (uint)exitCode;
        var isFailure = (hr & 0x80000000u) != 0;
        var facility = (int)((hr >> 16) & 0x1FFFu);
        var code = (int)(hr & 0xFFFFu);
        if (isFailure && facility == FacilityHttp && code is >= 400 and <= 599)
        {
            statusCode = code;
            return true;
        }
        statusCode = 0;
        return false;
    }

    public static InstallFailureReason MapExitCode(int exitCode) => exitCode switch
    {
        _ when IsSuccess(exitCode) => InstallFailureReason.None,
        PackageNotFound => InstallFailureReason.PackageNotFound,
        InstallerFailed or InstallerHashMismatch => InstallFailureReason.HashMismatchOrInstallError,
        DownloadFailed or ZeroByteInstaller => InstallFailureReason.DownloadError,
        _ when TryGetHttpStatusCode(exitCode, out _) => InstallFailureReason.DownloadError,
        NoNetwork => InstallFailureReason.NetworkError,
        BlockedByPolicy or InstallBlockedByPolicy or StoreBlockedByPolicy or StoreAppBlockedByPolicy => InstallFailureReason.BlockedByPolicy,
        NoApplicableInstallers => InstallFailureReason.NoApplicableInstallers,
        PackageAgreementsNotAccepted or SourceAgreementsNotAccepted => InstallFailureReason.AgreementsNotAccepted,
        CancelSignalReceived or CancelledByUser => InstallFailureReason.UserCancelled,
        _ => InstallFailureReason.Other
    };

    // Generic 3-tier failure reason so new WinGet/HTTP/Windows errors stay readable without maintaining an endless code table:
    // 1) Last meaningful diagnostic line winget itself printed (e.g. "Error: Forbidden (403)." or "Error: Not found (404).")
    // 2) Decoded FACILITY_HTTP status code (e.g. "HTTP 403 (0x80190193)")
    // 3) Windows localized Win32/HRESULT message with hex code (never a raw negative decimal integer).
    public static string DescribeFailure(int exitCode, string? standardOutput, string? standardError)
    {
        if (ExtractDiagnosticLine(standardError) is { } errLine)
            return errLine;

        if (ExtractDiagnosticLine(standardOutput) is { } outLine)
            return outLine;

        if (TryGetHttpStatusCode(exitCode, out var httpStatus))
            return $"HTTP {httpStatus} (0x{exitCode:X8})";

        var winMessage = new Win32Exception(exitCode).Message?.Trim();
        if (!string.IsNullOrEmpty(winMessage)
            && !winMessage.StartsWith("Unknown error", StringComparison.OrdinalIgnoreCase))
        {
            return $"{winMessage} (0x{exitCode:X8})";
        }

        return $"0x{exitCode:X8}";
    }

    internal static string? ExtractDiagnosticLine(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
            return null;

        var lines = output.Replace('\r', '\n').Split('\n');
        for (int i = lines.Length - 1; i >= 0; i--)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 || IsNoiseLine(line))
                continue;

            return line.Length > 200 ? line[..200].TrimEnd() + "..." : line;
        }

        return null;
    }

    private static bool IsNoiseLine(string line)
    {
        if (line.All(c => char.IsWhiteSpace(c)
            || c is '-' or '\\' or '|' or '/' or '.' or '\u2591' or '\u2592' or '\u2593'
            || (c >= '\u2588' && c <= '\u258F')))
            return true;

        if (WinGetProgressParser.ParseLine(line) is { Phase: not WinGetProgressParser.WinGetPhase.Error })
            return true;

        return line.StartsWith("Downloading ", StringComparison.OrdinalIgnoreCase)
            || line.StartsWith("Found ", StringComparison.OrdinalIgnoreCase)
            || line.StartsWith("Successfully verified", StringComparison.OrdinalIgnoreCase)
            || line.StartsWith("Starting package", StringComparison.OrdinalIgnoreCase)
            || line.StartsWith("Installing dependencies", StringComparison.OrdinalIgnoreCase)
            || line.StartsWith("- PackageDependencies", StringComparison.OrdinalIgnoreCase)
            || line.Equals("Unexpected error", StringComparison.OrdinalIgnoreCase);
    }
}
