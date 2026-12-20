using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Infrastructure.Features.SoftwareApps.Services.WinGet.Utilities;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services.WinGet;

internal class WinGetPackageInstaller(
    WinGetComSession comSession,
    ITaskProgressService taskProgressService,
    ILogService logService,
    ILocalizationService localization,
    IInteractiveUserService interactiveUserService,
    IFileSystemService fileSystemService) : IWinGetPackageInstaller
{
    private async Task<bool> IsWinGetInstalledAsync(CancellationToken cancellationToken)
    {
        // Bundled CLI is always available if the app is correctly installed
        var exePath = WinGetCliRunner.GetWinGetExePath(interactiveUserService);
        if (exePath != null && fileSystemService.FileExists(exePath))
            return true;

        try
        {
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, timeoutCts.Token);

            return await Task.Run(() => comSession.EnsureComInitialized(), linkedCts.Token).ConfigureAwait(false);
        }
        catch
        {
            return false;
        }
    }

    public Task<PackageInstallResult> InstallPackageAsync(string packageId, string? source, string? displayName, string? installerOverride, InstallOptions options, CancellationToken cancellationToken)
        => InstallCoreAsync(packageId, source, InstallArguments(packageId, source, installerOverride, options), displayName, WinGetOperation.Install, cancellationToken);

    public async Task<PackageInstallResult> UpgradePackageAsync(string packageId, string? source, string? displayName, CancellationToken cancellationToken)
    {
        if (IsAppInstaller(packageId))
            await ReleaseWinGetServerAsync(cancellationToken).ConfigureAwait(false);
        return await InstallCoreAsync(packageId, source, UpgradeArguments(packageId, source), displayName, WinGetOperation.Upgrade, cancellationToken).ConfigureAwait(false);
    }

    // winget's upgrade verb never finds a Store app's update, so this runs a forced install and reports it as an update.
    public async Task<PackageInstallResult> UpdateFromStoreAsync(string storeId, string? displayName, CancellationToken cancellationToken)
    {
        if (IsAppInstaller(storeId))
            await ReleaseWinGetServerAsync(cancellationToken).ConfigureAwait(false);
        return await InstallCoreAsync(storeId, WinGetSources.MsStore, InstallArguments(storeId, WinGetSources.MsStore, null, InstallOptions.Default), displayName, WinGetOperation.Upgrade, cancellationToken).ConfigureAwait(false);
    }

    internal static bool IsAppInstaller(string packageId)
        => packageId.Equals("Microsoft.AppInstaller", StringComparison.OrdinalIgnoreCase)
            || packageId.Equals("9NBLGGH4NNS1", StringComparison.OrdinalIgnoreCase);

    // The next winget lookup reconnects on its own once the update has registered.
    private async Task ReleaseWinGetServerAsync(CancellationToken cancellationToken)
    {
        comSession.Release();
        for (int i = 0; i < 20 && WinGetComSession.IsServerRunning(); i++)
            await Task.Delay(500, cancellationToken).ConfigureAwait(false);
        logService.LogInformation(WinGetComSession.IsServerRunning()
            ? "WinGet COM server still running; App Installer may only stage its update"
            : "Released the WinGet COM server before updating App Installer");
    }

    // --exact so an id like Git.Git never upgrades Git.GitLFS instead.
    internal static string UpgradeArguments(string packageId, string? source)
    {
        var arguments = $"upgrade --id {packageId} --exact --silent --accept-package-agreements --accept-source-agreements --disable-interactivity";
        return string.IsNullOrEmpty(source) ? arguments : arguments + $" --source {source}";
    }

    private static string ScopeFlag(InstallScope scope) => scope switch
    {
        InstallScope.Machine => " --scope machine",
        InstallScope.User => " --scope user",
        _ => "",
    };

    // --interactive shows the installer's own screens; --disable-interactivity only stops winget itself prompting.
    internal static string InstallArguments(string packageId, string? source, string? installerOverride, InstallOptions options)
    {
        var mode = options.Interactive ? "--interactive" : "--silent";
        var arguments = $"install --id {packageId} --exact {mode} --accept-package-agreements --accept-source-agreements --force --disable-interactivity";
        if (!string.IsNullOrEmpty(source))
            arguments += $" --source {source}";
        if (!string.IsNullOrWhiteSpace(installerOverride))
            arguments += $" --override \"{installerOverride}\"";
        arguments += ScopeFlag(options.Scope);
        arguments += options.Architecture switch
        {
            InstallArchitecture.X64 => " --architecture x64",
            InstallArchitecture.X86 => " --architecture x86",
            InstallArchitecture.Arm64 => " --architecture arm64",
            _ => "",
        };
        return arguments;
    }

    internal static string UninstallArguments(string packageId, string? source, InstallScope scope = InstallScope.Default)
    {
        var arguments = $"uninstall --id {packageId} --exact --silent --accept-source-agreements --force --disable-interactivity";
        if (!string.IsNullOrEmpty(source))
            arguments += $" --source {source}";
        return arguments + ScopeFlag(scope);
    }

    internal static string ListArguments(string packageId, string? source)
    {
        var arguments = $"list --id {packageId} --exact --accept-source-agreements --disable-interactivity";
        return string.IsNullOrEmpty(source) ? arguments : arguments + $" --source {source}";
    }

    // Each scope's run on its own: a scope with nothing installed reports PackageNotFound, which is not a failure.
    internal static int CombineScopedUninstalls(int machineExitCode, int userExitCode)
    {
        bool Removed(int code) => WinGetExitCodes.IsSuccess(code) || code == WinGetExitCodes.PackageNotFound;
        return !Removed(machineExitCode) ? machineExitCode : !Removed(userExitCode) ? userExitCode : WinGetExitCodes.Ok;
    }

    // --skip-dependencies: the staged installer runs on its own on the new PC, so dependency installers would never
    // run. An app that needs them fails its staged install and the online route installs it with them.
    internal static string DownloadArguments(string packageId, string architecture, bool forAllUsers, string destinationFolder)
    {
        var arguments = $"download --id {packageId} --exact --source winget --architecture {architecture} --download-directory \"{destinationFolder}\" --skip-dependencies --accept-package-agreements --accept-source-agreements --disable-interactivity";
        return forAllUsers ? arguments + " --scope machine" : arguments;
    }

    private static async Task<WinGetCliRunner.WinGetCliResult> RunStreamedAsync(
        WinGetOutputStream output,
        string headerExe,
        string arguments,
        CancellationToken cancellationToken,
        int stallTimeoutMs = 0,
        bool asShellUser = false,
        string? exePathOverride = null,
        IInteractiveUserService? userService = null)
    {
        output.WriteHeader(headerExe, arguments);
        var result = await WinGetCliRunner.RunAsync(
            arguments,
            onOutputLine: output.HandleOutputLine,
            onErrorLine: output.HandleErrorLine,
            cancellationToken: cancellationToken,
            timeoutMs: 0,
            exePathOverride: exePathOverride,
            interactiveUserService: userService,
            onProgressLine: output.ForwardProgressLine,
            onStall: output.ReportStall,
            stallTimeoutMs: stallTimeoutMs,
            asShellUser: asShellUser).ConfigureAwait(false);
        output.WriteFooter(result);
        return result;
    }

    public async Task<PackageInstallResult> DownloadPackageAsync(string packageId, string architecture, bool forAllUsers, string destinationFolder, string? displayName, CancellationToken cancellationToken)
    {
        var arguments = DownloadArguments(packageId, architecture, forAllUsers, destinationFolder);
        var exePath = WinGetCliRunner.GetBundledWinGetExePath();
        var output = new WinGetOutputStream(
            WinGetOperation.Download, displayName ?? packageId, taskProgressService, localization, logService);

        try
        {
            // null interactiveUserService keeps winget in this elevated process; under OTS it would run as the signed-in standard user.
            var result = await RunStreamedAsync(
                output, exePath ?? "winget", arguments, cancellationToken, exePathOverride: exePath).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (result.ExitCode == 0)
                return PackageInstallResult.Succeeded();

            var text = string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError;
            var tail = (text.Length > 500 ? text[^500..] : text).Trim();
            // Staging asks for each architecture in turn, so a package without one is expected, not a failure.
            if (result.ExitCode == WinGetExitCodes.NoApplicableInstallers)
                logService?.LogInformation($"{packageId} has no {architecture} installer");
            else
                logService?.LogWarning($"winget download of {packageId} ({architecture}) failed with exit code 0x{result.ExitCode:X8}: {tail}");
            return PackageInstallResult.Failed(WinGetExitCodes.MapExitCode(result.ExitCode), tail);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logService?.LogWarning($"winget download of {packageId} ({architecture}) failed: {ex.Message}");
            return PackageInstallResult.Failed(InstallFailureReason.Other, ex.Message);
        }
    }

    private async Task<PackageInstallResult> InstallCoreAsync(string packageId, string? source, string arguments, string? displayName, WinGetOperation operation, CancellationToken cancellationToken)
    {
        var isUpgrade = operation == WinGetOperation.Upgrade;
        if (string.IsNullOrWhiteSpace(packageId))
            throw new ArgumentException("Package ID cannot be null or empty", nameof(packageId));

        displayName ??= packageId;

        taskProgressService?.UpdateProgress(10, localization.GetString(isUpgrade ? "Progress_Updating" : "Progress_WinGet_CheckingPrerequisites", displayName));

        if (!await IsWinGetInstalledAsync(cancellationToken).ConfigureAwait(false))
        {
            taskProgressService?.UpdateProgress(0, localization.GetString("Progress_WinGet_FailedInstallManager", displayName));
            return PackageInstallResult.Failed(InstallFailureReason.WinGetNotAvailable, "WinGet CLI not found");
        }

        try
        {
            taskProgressService?.UpdateProgress(20, localization.GetString(isUpgrade ? "Progress_Updating" : "Progress_WinGet_StartingInstallation", displayName));

            var wingetExe = WinGetCliRunner.GetWinGetExePath(interactiveUserService) ?? "winget";
            var output = new WinGetOutputStream(
                operation, displayName, taskProgressService, localization, logService);

            var isMsStore = string.Equals(source, WinGetSources.MsStore, StringComparison.OrdinalIgnoreCase);
            var result = await RunStreamedAsync(
                output,
                wingetExe,
                arguments,
                cancellationToken,
                stallTimeoutMs: isMsStore ? WinGetCliRunner.StoreStallTimeoutMs : 0,
                userService: interactiveUserService).ConfigureAwait(false);

            // If the user cancelled while the process was running, throw before
            // checking the exit code so the OperationCanceledException handler fires
            // and the Chocolatey fallback prompt is never reached.
            cancellationToken.ThrowIfCancellationRequested();

            if (WinGetExitCodes.IsSuccess(result.ExitCode) && output.RegistrationDeferred)
            {
                logService?.LogInformation($"{packageId} was open, so Windows finishes installing the new version the next time it starts");
                taskProgressService?.UpdateProgress(100, localization.GetString("Progress_UpdateFinishesOnNextStart", displayName));
                return PackageInstallResult.Succeeded() with { RegistrationDeferred = true };
            }

            if (WinGetExitCodes.IsSuccess(result.ExitCode))
            {
                taskProgressService?.UpdateProgress(isUpgrade ? 95 : 100, localization.GetString(isUpgrade ? "Progress_VerifyingUpdate" : "Progress_WinGet_InstalledSuccess", displayName));
                return PackageInstallResult.Succeeded();
            }

            if (result.Termination == WinGetCliRunner.TerminationReason.StallTimeout)
            {
                var timeoutMessage = localization.GetString("Progress_WinGet_Error_StoreTimedOut", displayName);
                logService?.LogError($"Installation timed out with no progress for {packageId}: {timeoutMessage}");
                taskProgressService?.UpdateProgress(0, timeoutMessage);
                return PackageInstallResult.Failed(InstallFailureReason.TimedOut, timeoutMessage);
            }

            var failureReason = WinGetExitCodes.MapExitCode(result.ExitCode);
            var errorMessage = GetInstallErrorMessageCli(packageId, failureReason, result.ExitCode, result.StandardOutput, result.StandardError);
            logService?.LogError($"Installation failed for {packageId}: {errorMessage} (exit code: 0x{result.ExitCode:X8})");
            taskProgressService?.UpdateProgress(0, errorMessage);
            return PackageInstallResult.Failed(failureReason, errorMessage);
        }
        catch (OperationCanceledException)
        {
            taskProgressService?.UpdateProgress(0, localization.GetString("Progress_WinGet_InstallationCancelled", displayName));
            throw;
        }
        catch (Exception ex)
        {
            logService?.LogError($"Error installing {packageId}: {ex.Message}");

            var errorMessage = localization.GetString("Progress_WinGet_InstallationError", displayName, ex.Message);
            taskProgressService?.UpdateProgress(0, errorMessage);
            return PackageInstallResult.Failed(InstallFailureReason.Other, errorMessage);
        }
    }

    public async Task<bool> UninstallPackageAsync(string packageId, string? source = null, string? displayName = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(packageId))
            throw new ArgumentException("Package ID cannot be null or empty", nameof(packageId));

        displayName ??= packageId;

        taskProgressService?.UpdateProgress(10, localization.GetString("Progress_WinGet_CheckingPrerequisitesUninstall", displayName));

        if (!await IsWinGetInstalledAsync(cancellationToken).ConfigureAwait(false))
        {
            taskProgressService?.UpdateProgress(0, localization.GetString("Progress_WinGet_NotInstalled"));
            return false;
        }

        try
        {
            taskProgressService?.UpdateProgress(20, localization.GetString("Progress_WinGet_StartingUninstallation", displayName));

            var wingetExe = WinGetCliRunner.GetWinGetExePath(interactiveUserService) ?? "winget";
            var output = new WinGetOutputStream(
                WinGetOperation.Uninstall, displayName, taskProgressService, localization, logService);

            async Task<WinGetCliRunner.WinGetCliResult> UninstallScopeAsync(InstallScope scope)
            {
                var arguments = UninstallArguments(packageId, source, scope);
                var run = await RunStreamedAsync(output, wingetExe, arguments, cancellationToken, userService: interactiveUserService).ConfigureAwait(false);
                if (run.ExitCode != WinGetExitCodes.NoAdminUninstallForUserScope)
                    return run;
                logService?.LogInformation($"{packageId} is installed for the signed-in user only - retrying the uninstall unelevated");
                return await RunStreamedAsync(output, wingetExe, arguments, cancellationToken, asShellUser: true, userService: interactiveUserService).ConfigureAwait(false);
            }

            var result = await UninstallScopeAsync(InstallScope.Default).ConfigureAwait(false);
            // winget refuses an id that matches a per-machine and a per-user install; one scope at a time matches one each.
            if (result.ExitCode == WinGetExitCodes.MultiplePackagesFound)
            {
                logService?.LogInformation($"{packageId} is installed more than once - uninstalling the machine and the user install in turn");
                var machine = await UninstallScopeAsync(InstallScope.Machine).ConfigureAwait(false);
                var user = await UninstallScopeAsync(InstallScope.User).ConfigureAwait(false);
                result = result with { ExitCode = CombineScopedUninstalls(machine.ExitCode, user.ExitCode) };
            }

            if (WinGetExitCodes.IsSuccess(result.ExitCode))
            {
                // Verify the package is actually gone — some uninstallers are interactive
                // and WinGet reports success as soon as it launches them.
                bool stillInstalled = await WaitUntilUninstalledAsync(
                    packageId, source, displayName,
                    $"{packageId} still detected after uninstall — waiting for interactive uninstaller",
                    cancellationToken).ConfigureAwait(false);

                if (stillInstalled)
                    logService?.LogWarning($"{packageId} still detected after 60s wait — uninstaller may require user interaction");

                taskProgressService?.UpdateProgress(100, localization.GetString("Progress_WinGet_UninstalledSuccess", displayName));
                return true; // WinGet did report success; don't block the UI
            }

            // WinGet wraps any non-zero exit code from the underlying uninstaller
            // into EXEC_UNINSTALL_COMMAND_FAILED (0x8A150030), even when the uninstall
            // actually succeeded (e.g. Chromium-based apps always return exit code 19).
            // Before declaring failure, verify whether the package is actually still installed.
            if (WinGetExitCodes.IsUninstallVerifiable(result.ExitCode))
            {
                logService?.LogInformation($"{packageId} returned 0x{result.ExitCode:X8} — verifying whether package was actually removed");
                bool stillInstalled = await WaitUntilUninstalledAsync(
                    packageId, source, displayName,
                    $"{packageId} still detected after failed uninstall — waiting for interactive uninstaller",
                    cancellationToken,
                    $" (despite exit code 0x{result.ExitCode:X8})").ConfigureAwait(false);

                if (!stillInstalled)
                {
                    logService?.LogInformation($"{packageId} verified as uninstalled despite WinGet exit code 0x{result.ExitCode:X8}");
                    taskProgressService?.UpdateProgress(100, localization.GetString("Progress_WinGet_UninstalledSuccess", displayName));
                    return true;
                }

                logService?.LogWarning($"{packageId} is still installed after verification — uninstall truly failed");
            }

            var failureReason = WinGetExitCodes.MapExitCode(result.ExitCode);
            var errorMessage = GetUninstallErrorMessageCli(packageId, failureReason, result.ExitCode, result.StandardOutput, result.StandardError);
            logService?.LogError($"Uninstallation failed for {packageId}: {errorMessage} (exit code: 0x{result.ExitCode:X8})");
            taskProgressService?.UpdateProgress(0, errorMessage);
            return false;
        }
        catch (OperationCanceledException)
        {
            taskProgressService?.UpdateProgress(0, localization.GetString("Progress_WinGet_UninstallationCancelled", displayName));
            throw;
        }
        catch (Exception ex)
        {
            logService?.LogError($"Error uninstalling {packageId}: {ex.Message}");
            taskProgressService?.UpdateProgress(0, localization.GetString("Progress_WinGet_UninstallationError", displayName, ex.Message));
            return false;
        }
    }

    private async Task<bool> WaitUntilUninstalledAsync(
        string packageId,
        string? source,
        string displayName,
        string stillWaitingLog,
        CancellationToken cancellationToken,
        string confirmedSuffix = "")
    {
        taskProgressService?.UpdateProgress(95, localization.GetString("Progress_WinGet_VerifyingUninstall", displayName));

        if (!await IsPackageStillInstalledAsync(packageId, source, cancellationToken).ConfigureAwait(false))
            return false;

        logService?.LogInformation(stillWaitingLog);
        taskProgressService?.UpdateProgress(95, localization.GetString("Progress_WinGet_WaitingForUninstaller", displayName));

        const int pollIntervalMs = 3000;
        const int maxWaitMs = 60_000;
        for (int elapsed = 0; elapsed < maxWaitMs;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Delay(pollIntervalMs, cancellationToken).ConfigureAwait(false);
            elapsed += pollIntervalMs;

            if (!await IsPackageStillInstalledAsync(packageId, source, cancellationToken).ConfigureAwait(false))
            {
                logService?.LogInformation($"{packageId} confirmed uninstalled after {elapsed / 1000}s{confirmedSuffix}");
                return false;
            }
        }

        return true;
    }

    private async Task<bool> IsPackageStillInstalledAsync(string packageId, string? source, CancellationToken cancellationToken)
    {
        try
        {
            var result = await WinGetCliRunner.RunAsync(
                ListArguments(packageId, source),
                cancellationToken: cancellationToken,
                timeoutMs: 10_000,
                interactiveUserService: interactiveUserService).ConfigureAwait(false);

            // Exit code 0 = found (still installed), non-zero = not found
            return result.ExitCode == 0;
        }
        catch
        {
            // If the check fails, assume it's gone to avoid blocking
            return false;
        }
    }

    private string GetInstallErrorMessageCli(string packageId, InstallFailureReason reason, int exitCode, string? standardOutput, string? standardError)
    {
        return reason switch
        {
            InstallFailureReason.PackageNotFound => localization.GetString("Progress_WinGet_PackageNotFound", packageId),
            InstallFailureReason.BlockedByPolicy => localization.GetString("Progress_WinGet_Error_BlockedByPolicy", packageId),
            InstallFailureReason.NoApplicableInstallers => localization.GetString("Progress_WinGet_Error_NoApplicableInstallers", packageId),
            InstallFailureReason.AgreementsNotAccepted => localization.GetString("Progress_WinGet_Error_AgreementsNotAccepted", packageId),
            InstallFailureReason.NetworkError => localization.GetString("Progress_WinGet_NetworkError", packageId),
            _ => WinGetExitCodes.DescribeFailure(exitCode, standardOutput, standardError),
        };
    }

    private string GetUninstallErrorMessageCli(string packageId, InstallFailureReason reason, int exitCode, string? standardOutput, string? standardError)
    {
        return reason switch
        {
            InstallFailureReason.PackageNotFound => localization.GetString("Progress_WinGet_PackageNotInstalled", packageId),
            InstallFailureReason.BlockedByPolicy => localization.GetString("Progress_WinGet_Error_UninstallBlockedByPolicy", packageId),
            _ => localization.GetString("Progress_WinGet_Error_UninstallFailed", packageId, WinGetExitCodes.DescribeFailure(exitCode, standardOutput, standardError))
        };
    }
}
