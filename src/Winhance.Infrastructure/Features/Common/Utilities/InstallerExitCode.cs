namespace Winhance.Infrastructure.Features.Common.Utilities;

// DISM, msiexec, and Chocolatey exit 3010 (ERROR_SUCCESS_REBOOT_REQUIRED) or 1641 (ERROR_SUCCESS_REBOOT_INITIATED) for an operation that worked and wants a restart.
internal static class InstallerExitCode
{
    public const int RebootRequired = 3010;
    public const int RebootInitiated = 1641;

    public static bool IsSuccess(int exitCode) => exitCode is 0 or RebootRequired or RebootInitiated;
}
