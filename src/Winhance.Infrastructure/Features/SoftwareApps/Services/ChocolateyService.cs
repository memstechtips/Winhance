using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.Infrastructure.Features.Common.Utilities;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal class ChocolateyService : IChocolateyService
{
    private readonly ILogService _logService;
    private readonly ITaskProgressService _taskProgressService;
    private readonly ILocalizationService _localization;
    private readonly IProcessExecutor _processExecutor;
    private readonly IFileSystemService _fileSystemService;
    private readonly IUserPreferencesService _preferences;
    // Null where nothing can ask the user (the tray and maintenance hosts), so a checksum failure just fails.
    private readonly IDialogService? _dialogService;
    private readonly object _installCheckLock = new();
    private bool? _isInstalled;
    private const int SearchPageSize = 30;
    private const string IgnoreChecksumsFlag = " --ignore-checksums";
    // Pre-Windows-10 KB packages pulled by vcredist140; their ChocolateyInstall.ps1 scripts fail on Win 10/11.
    private static readonly string[] LegacyKbDependencies =
    [
        "KB2919442",
        "KB2919355",
        "KB2999226",
        "KB3035131",
        "KB3033929",
    ];
    private static readonly HashSet<string> LegacyKbDependencySet = new(LegacyKbDependencies, StringComparer.OrdinalIgnoreCase);

    public ChocolateyService(
        ILogService logService,
        ITaskProgressService taskProgressService,
        ILocalizationService localization,
        IProcessExecutor processExecutor,
        IFileSystemService fileSystemService,
        IUserPreferencesService preferences,
        IDialogService? dialogService = null)
    {
        _logService = logService;
        _taskProgressService = taskProgressService;
        _localization = localization;
        _processExecutor = processExecutor;
        _fileSystemService = fileSystemService;
        _preferences = preferences;
        _dialogService = dialogService;
    }

    public Task<bool> IsChocolateyInstalledAsync(CancellationToken cancellationToken = default)
    {
        lock (_installCheckLock)
        {
            if (_isInstalled.HasValue)
                return Task.FromResult(_isInstalled.Value);

            _isInstalled = FindChocoExecutable() != null;
            return Task.FromResult(_isInstalled.Value);
        }
    }

    public async Task<bool> InstallChocolateyAsync(CancellationToken cancellationToken = default)
    {
        if (await IsChocolateyInstalledAsync(cancellationToken).ConfigureAwait(false))
            return true;

        try
        {
            var statusText = _localization.GetString("Progress_Choco_Installing");
            _taskProgressService?.UpdateDetailedProgress(new TaskProgressDetail
            {
                Progress = 10,
                StatusText = statusText,
                TerminalOutput = "Installing Chocolatey package manager..."
            });
            _logService.LogInformation("Installing Chocolatey package manager...");

            var arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" +
                "[System.Net.ServicePointManager]::SecurityProtocol = [System.Net.ServicePointManager]::SecurityProtocol -bor 3072; " +
                "iex ((New-Object System.Net.WebClient).DownloadString('https://community.chocolatey.org/install.ps1'))\"";

            var result = await _processExecutor.ExecuteWithStreamingAsync(
                "powershell.exe",
                arguments,
                onOutputLine: line =>
                {
                    _logService.LogInformation(line);
                    _taskProgressService?.UpdateDetailedProgress(new TaskProgressDetail
                    {
                        Progress = 50,
                        StatusText = statusText,
                        TerminalOutput = line
                    });
                },
                ct: cancellationToken).ConfigureAwait(false);

            if (result.ExitCode == 0)
            {
                lock (_installCheckLock) { _isInstalled = true; }
                _logService.LogInformation("Chocolatey installed successfully");
                _taskProgressService?.UpdateDetailedProgress(new TaskProgressDetail
                {
                    Progress = 100,
                    StatusText = _localization.GetString("Progress_Choco_Installed"),
                    TerminalOutput = "Chocolatey installed successfully"
                });
                return true;
            }

            _logService.LogError($"Chocolatey installation failed (exit code {result.ExitCode}): {result.StandardError}");
            return false;
        }
        catch (Exception ex)
        {
            _logService.LogError($"Failed to install Chocolatey: {ex.Message}");
            return false;
        }
    }

    public async Task<bool> InstallPackageAsync(string chocoPackageId, string? displayName, InstallOptions options, CancellationToken cancellationToken)
    {
        displayName ??= chocoPackageId;

        var chocoPath = FindChocoExecutable();
        if (chocoPath == null)
        {
            _logService.LogError("Chocolatey executable not found");
            return false;
        }

        try
        {
            _taskProgressService?.UpdateProgress(10, _localization.GetString("Progress_Choco_InstallingPackage", displayName));
            _logService.LogInformation($"Installing '{chocoPackageId}' via Chocolatey...");

            var arguments = InstallArguments(chocoPackageId, options);
            var (success, alreadyInstalled, checksumFailed, legacyKbFailed) = await RunChocoInstallAsync(chocoPath, chocoPackageId, arguments, displayName, cancellationToken).ConfigureAwait(false);

            if (!success && legacyKbFailed)
            {
                _logService.LogWarning($"Legacy Windows 7/8.1 KB dependencies failed while installing '{chocoPackageId}'. Registering legacy KBs with --skip-powershell and retrying.");
                await RegisterLegacyKbDependenciesAsync(chocoPath, cancellationToken).ConfigureAwait(false);
                (success, alreadyInstalled, checksumFailed, _) = await RunChocoInstallAsync(chocoPath, chocoPackageId, arguments, displayName, cancellationToken).ConfigureAwait(false);
            }

            if (!success && checksumFailed && await AllowIgnoreChecksumsAsync(displayName).ConfigureAwait(false))
            {
                _logService.LogWarning($"Retrying '{chocoPackageId}' without the Chocolatey checksum check.");
                arguments += IgnoreChecksumsFlag;
                (success, alreadyInstalled, _, _) = await RunChocoInstallAsync(chocoPath, chocoPackageId, arguments, displayName, cancellationToken).ConfigureAwait(false);
            }

            // Choco exits 0 with "xxx already installed" when its lib folder still has the
            // package record even though the actual app is gone. We're in the install path
            // specifically because Winhance detection saw the app as NOT installed — so this
            // is a stale-ghost case (typically a prior out-of-band uninstall that didn't
            // reach Chocolatey's bookkeeping). Clear the record(s) and try once more.
            if (success && alreadyInstalled)
            {
                _logService.LogWarning($"Chocolatey reports '{chocoPackageId}' as already-installed but Winhance detection saw it as missing. Clearing stale record and retrying install.");
                await CleanupStalePackageRecordAsync(chocoPackageId, displayName, cancellationToken).ConfigureAwait(false);
                (success, alreadyInstalled, _, _) = await RunChocoInstallAsync(chocoPath, chocoPackageId, arguments, displayName, cancellationToken).ConfigureAwait(false);

                if (alreadyInstalled)
                {
                    _logService.LogError($"Chocolatey still reports '{chocoPackageId}' as already-installed after ghost-cleanup. Install did not run.");
                    return false;
                }
            }

            if (success)
            {
                _logService.LogInformation($"Chocolatey successfully installed '{chocoPackageId}'");
                _taskProgressService?.UpdateProgress(100, _localization.GetString("Progress_InstalledSuccess", displayName));
                return true;
            }

            return false;
        }
        catch (OperationCanceledException)
        {
            _logService.LogInformation($"Chocolatey install of '{chocoPackageId}' was cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logService.LogError($"Error installing '{chocoPackageId}' via Chocolatey: {ex.Message}");
            return false;
        }
    }

    // Chocolatey has no scope or architecture switch beyond forcing the 32-bit installer.
    internal static string InstallArguments(string chocoPackageId, InstallOptions options)
    {
        var arguments = $"install {chocoPackageId} -y --no-progress";
        if (options.Architecture == InstallArchitecture.X86)
            arguments += " --forcex86";
        if (options.Interactive)
            arguments += " --not-silent";
        return arguments;
    }

    // A failed checksum is only retried without the check when the user has said so, now or earlier.
    private async Task<bool> AllowIgnoreChecksumsAsync(string displayName)
    {
        if (_preferences.GetPreference(UserPreferenceKeys.ChocolateyIgnoreChecksums, false))
            return true;

        if (_dialogService == null)
            return false;

        var response = await _dialogService.ShowConfirmationAsync(new ConfirmationRequest
        {
            Title = _localization.GetString("Dialog_ChocoChecksum_Title"),
            Message = _localization.GetString("Dialog_ChocoChecksum_Message", displayName),
            CheckboxText = _localization.GetString("Dialog_ChocoChecksum_Remember"),
            ConfirmButtonText = _localization.GetString("Button_Yes"),
            CancelButtonText = _localization.GetString("Button_No"),
        }).ConfigureAwait(false);

        if (response.Confirmed && response.CheckboxChecked)
            await _preferences.SetPreferenceAsync(UserPreferenceKeys.ChocolateyIgnoreChecksums, true).ConfigureAwait(false);

        return response.Confirmed;
    }

    internal static bool HasLegacyKbDependencyFailure(string text, string requestedPackageId)
    {
        if (string.IsNullOrWhiteSpace(text) || LegacyKbDependencySet.Contains(requestedPackageId))
            return false;

        foreach (var kb in LegacyKbDependencies)
        {
            if (text.Contains($"The install of {kb} was NOT successful", StringComparison.OrdinalIgnoreCase))
                return true;

            if (text.Contains("Error while running '", StringComparison.OrdinalIgnoreCase)
                && text.Contains("ChocolateyInstall.ps1", StringComparison.OrdinalIgnoreCase)
                && (text.Contains($"\\{kb}\\", StringComparison.OrdinalIgnoreCase)
                    || text.Contains($"/{kb}/", StringComparison.OrdinalIgnoreCase)))
                return true;
        }

        return false;
    }

    // Chocolatey prints "<pkg> vX.Y already installed." for dependencies too; only the requested package indicates a stale ghost.
    internal static bool IsRequestedPackageAlreadyInstalled(string line, string requestedPackageId)
    {
        if (string.IsNullOrWhiteSpace(line) || string.IsNullOrWhiteSpace(requestedPackageId))
            return false;

        if (!line.Contains("already installed", StringComparison.OrdinalIgnoreCase))
            return false;

        ReadOnlySpan<char> trimmed = line.AsSpan().Trim();
        ReadOnlySpan<char> id = requestedPackageId.AsSpan().Trim();
        if (id.IsEmpty)
            return false;

        if (trimmed.Length >= id.Length + 2
            && trimmed[0] is '\'' or '"'
            && trimmed[id.Length + 1] == trimmed[0]
            && trimmed.Slice(1, id.Length).Equals(id, StringComparison.OrdinalIgnoreCase))
        {
            return trimmed.Length == id.Length + 2 || char.IsWhiteSpace(trimmed[id.Length + 2]);
        }

        return trimmed.StartsWith(id, StringComparison.OrdinalIgnoreCase)
            && (trimmed.Length == id.Length || char.IsWhiteSpace(trimmed[id.Length]));
    }

    private async Task RegisterLegacyKbDependenciesAsync(string chocoPath, CancellationToken cancellationToken)
    {
        foreach (var kb in LegacyKbDependencies)
        {
            var result = await _processExecutor.ExecuteAsync(
                chocoPath,
                $"install {kb} -y --skip-powershell --ignore-dependencies --no-progress",
                cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (result.ExitCode != 0)
                _logService.LogWarning($"Pre-registration of legacy KB '{kb}' exited with code {result.ExitCode}: {result.StandardError}");
        }
    }

    private async Task<(bool success, bool alreadyInstalled, bool checksumFailed, bool legacyKbFailed)> RunChocoInstallAsync(
        string chocoPath, string chocoPackageId, string arguments, string displayName, CancellationToken ct)
    {
        bool alreadyInstalled = false;
        bool checksumFailed = false;
        bool legacyKbFailed = false;
        var result = await _processExecutor.ExecuteWithStreamingAsync(
            chocoPath,
            arguments,
            onOutputLine: line =>
            {
                _logService.LogInformation(line);
                _taskProgressService?.UpdateDetailedProgress(new TaskProgressDetail
                {
                    Progress = 50,
                    StatusText = _localization.GetString("Progress_Choco_InstallingPackage", displayName),
                    TerminalOutput = line
                });
                if (IsRequestedPackageAlreadyInstalled(line, chocoPackageId))
                    alreadyInstalled = true;
                if (line.Contains("checksum", StringComparison.OrdinalIgnoreCase))
                    checksumFailed = true;
                if (HasLegacyKbDependencyFailure(line, chocoPackageId))
                    legacyKbFailed = true;
            },
            ct: ct).ConfigureAwait(false);

        ct.ThrowIfCancellationRequested();

        bool succeeded = InstallerExitCode.IsSuccess(result.ExitCode);
        if (!succeeded)
            _logService.LogError($"Chocolatey install of '{chocoPackageId}' failed (exit code {result.ExitCode}): {result.StandardError}");
        else if (result.ExitCode != 0)
            _logService.LogInformation($"Chocolatey install of '{chocoPackageId}' succeeded with reboot required (exit code {result.ExitCode}).");

        checksumFailed |= result.StandardError.Contains("checksum", StringComparison.OrdinalIgnoreCase);
        legacyKbFailed |= HasLegacyKbDependencyFailure(result.StandardError, chocoPackageId);

        return (succeeded, alreadyInstalled, checksumFailed, legacyKbFailed);
    }

    public async Task<bool> UninstallPackageAsync(string chocoPackageId, string? displayName = null, CancellationToken cancellationToken = default)
    {
        displayName ??= chocoPackageId;

        if (FindChocoExecutable() == null)
        {
            _logService.LogError("Chocolatey executable not found");
            return false;
        }

        try
        {
            _taskProgressService?.UpdateProgress(10, _localization.GetString("Progress_Choco_UninstallingPackage", displayName));

            void OnOutput(string line)
            {
                _logService.LogInformation(line);
                _taskProgressService?.UpdateDetailedProgress(new TaskProgressDetail
                {
                    Progress = 50,
                    StatusText = _localization.GetString("Progress_Choco_UninstallingPackage", displayName),
                    TerminalOutput = line
                });
            }

            // Primary uninstall keeps the autouninstaller so the app's real uninstaller runs.
            // --remove-dependencies cascades the meta -> .install/.portable bundle siblings,
            // auto-answering the interactive metapackage prompt that -y can't handle.
            const string flags = "-y --remove-dependencies --ignore-detected-reboot --no-progress";

            var (succeeded, failed, attempted) =
                await SweepChocoUninstallVariantsAsync(chocoPackageId, flags, OnOutput, cancellationToken)
                    .ConfigureAwait(false);

            // Fallback: installed-list lookup may have returned empty (timeout / choco glitch).
            // Try the bare ID directly when the variant sweep can't see anything to act on.
            if (!attempted)
            {
                _logService.LogInformation($"Uninstalling '{chocoPackageId}' via Chocolatey (bare-ID fallback)...");
                var fallback = await RunChocoUninstallAsync(chocoPackageId, flags, OnOutput, cancellationToken).ConfigureAwait(false);
                if (fallback) succeeded++; else failed++;
            }

            var allOk = failed == 0 && (succeeded > 0 || !attempted);
            if (allOk)
            {
                _taskProgressService?.UpdateProgress(100, _localization.GetString("Progress_UninstalledSuccess", displayName));
            }
            return allOk;
        }
        catch (OperationCanceledException)
        {
            _logService.LogInformation($"Chocolatey uninstall of '{chocoPackageId}' was cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logService.LogError($"Error uninstalling '{chocoPackageId}' via Chocolatey: {ex.Message}");
            return false;
        }
    }

    // Meta-first so --remove-dependencies cascades cleanly without the interactive "uninstall sibling as well?"
    // prompt. attempted=false means the installed-list lookup was empty and the caller should consider its own fallback.
    private async Task<(int succeeded, int failed, bool attempted)> SweepChocoUninstallVariantsAsync(
        string chocoPackageId,
        string flags,
        Action<string> onOutputLine,
        CancellationToken cancellationToken)
    {
        var installed = await GetInstalledPackageIdsAsync(cancellationToken).ConfigureAwait(false);

        // Meta first: --remove-dependencies cascades to siblings, no prompt fires.
        // .install / .portable fallbacks catch the edge case where the user installed
        // a suffix variant directly without the meta.
        var variantOrder = new[]
        {
            chocoPackageId,
            $"{chocoPackageId}.install",
            $"{chocoPackageId}.portable",
        };

        int succeeded = 0;
        int failed = 0;
        bool attempted = false;

        foreach (var candidate in variantOrder)
        {
            if (!installed.Contains(candidate))
                continue;

            attempted = true;
            _logService.LogInformation($"Uninstalling '{candidate}' via Chocolatey...");

            if (await RunChocoUninstallAsync(candidate, flags, onOutputLine, cancellationToken).ConfigureAwait(false))
            {
                succeeded++;
                // Cascade may have removed the .install/.portable sibling — refresh so
                // we don't try (and fail with "not installed") on the next iteration.
                installed = await GetInstalledPackageIdsAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                failed++;
            }
        }

        return (succeeded, failed, attempted);
    }

    private async Task<bool> RunChocoUninstallAsync(
        string chocoPackageId,
        string flags,
        Action<string> onOutputLine,
        CancellationToken cancellationToken)
    {
        var chocoPath = FindChocoExecutable();
        if (chocoPath == null) return false;

        var result = await _processExecutor.ExecuteWithStreamingAsync(
            chocoPath,
            $"uninstall {chocoPackageId} {flags}",
            onOutputLine: onOutputLine,
            ct: cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        if (InstallerExitCode.IsSuccess(result.ExitCode))
        {
            if (result.ExitCode != 0)
                _logService.LogInformation($"Chocolatey uninstalled '{chocoPackageId}' with reboot required (exit code {result.ExitCode}).");
            else
                _logService.LogInformation($"Chocolatey successfully uninstalled '{chocoPackageId}'");
            return true;
        }

        _logService.LogWarning($"Chocolatey uninstall of '{chocoPackageId}' exited with code {result.ExitCode}: {result.StandardError}");
        return false;
    }

    public async Task<bool> CleanupStalePackageRecordAsync(string chocoPackageId, string? displayName = null, CancellationToken cancellationToken = default)
    {
        displayName ??= chocoPackageId;

        if (FindChocoExecutable() == null)
            return true;

        try
        {
            // --skip-autouninstaller / --skip-hooks: the app's uninstaller is already gone
            // (or not needed); we only want to clear Chocolatey's lib record so detection
            // stops reporting the ghost. --remove-dependencies cascades the meta -> .install
            // sibling so we don't leave the actual package half-cleaned.
            const string flags = "-y --remove-dependencies --skip-autouninstaller --skip-hooks --ignore-detected-reboot --no-progress";

            void OnOutput(string line)
            {
                _logService.LogInformation(line);
            }

            var (succeeded, failed, _) =
                await SweepChocoUninstallVariantsAsync(chocoPackageId, flags, OnOutput, cancellationToken)
                    .ConfigureAwait(false);

            if (failed > 0)
            {
                _logService.LogWarning($"Chocolatey cleanup for '{chocoPackageId}' had {failed} failure(s); ghost record may persist.");
                return false;
            }

            if (succeeded > 0)
                _logService.LogInformation($"Chocolatey record for '{chocoPackageId}' cleaned up ({succeeded} variant(s)).");

            return true;
        }
        catch (OperationCanceledException)
        {
            _logService.LogInformation($"Chocolatey cleanup for '{chocoPackageId}' was cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logService.LogWarning($"Chocolatey cleanup for '{chocoPackageId}' errored: {ex.Message}");
            return false;
        }
    }

    public async Task<HashSet<string>> GetInstalledPackageIdsAsync(CancellationToken cancellationToken = default)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var chocoPath = FindChocoExecutable();
        if (chocoPath == null)
            return result;

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(15));

            var execResult = await _processExecutor.ExecuteAsync(chocoPath, "list -r", cts.Token).ConfigureAwait(false);

            result.UnionWith(ParseIds(execResult.StandardOutput));

            _logService.LogInformation($"Chocolatey: Found {result.Count} installed packages");
        }
        catch (OperationCanceledException)
        {
            _logService.LogWarning("Chocolatey package list timed out");
        }
        catch (Exception ex)
        {
            _logService.LogWarning($"Error querying Chocolatey packages: {ex.Message}");
        }

        return result;
    }

    public async Task<IReadOnlyList<string>> SearchPackagesAsync(string query, CancellationToken cancellationToken = default)
    {
        var chocoPath = FindChocoExecutable();
        var term = SearchTerm(query);
        if (chocoPath == null || term.Length == 0)
            return [];

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(20));
            var execResult = await _processExecutor.ExecuteAsync(chocoPath, $"search \"{term}\" -r --page-size={SearchPageSize}", cts.Token).ConfigureAwait(false);
            return ParseIds(execResult.StandardOutput);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logService.LogWarning($"Chocolatey search for '{term}' timed out");
            return [];
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logService.LogWarning($"Chocolatey search for '{term}' failed: {ex.Message}");
            return [];
        }
    }

    public async Task<IReadOnlyDictionary<string, string>?> GetOutdatedPackagesAsync(CancellationToken cancellationToken = default)
    {
        var chocoPath = FindChocoExecutable();
        if (chocoPath == null)
            return new Dictionary<string, string>();

        try
        {
            // outdated asks the feed about every installed package, so it takes much longer than list.
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(90));
            var execResult = await _processExecutor.ExecuteAsync(chocoPath, "outdated -r --ignore-unfound", cts.Token).ConfigureAwait(false);
            var outdated = ParseOutdated(execResult.StandardOutput);
            _logService.LogInformation($"Chocolatey: {outdated.Count} packages have updates");
            return outdated;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logService.LogWarning("Chocolatey update check timed out");
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logService.LogWarning($"Chocolatey update check failed: {ex.Message}");
            return null;
        }
    }

    // -r prints id|installed|available|pinned per outdated package. Only a feed version newer than the installed one
    // counts, so a feed that went back a version never shows as an update.
    internal static IReadOnlyDictionary<string, string> ParseOutdated(string output)
    {
        var outdated = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Trim().Split('|');
            if (parts.Length >= 4 && parts[0].Length > 0 && parts[2].Length > 0
                && !string.Equals(parts[3], "true", StringComparison.OrdinalIgnoreCase)
                && PackageVersion.IsUpdate(parts[2], parts[1]))
                outdated[parts[0]] = parts[2];
        }
        return outdated;
    }

    public async Task<bool> UpgradePackageAsync(string chocoPackageId, string? displayName = null, CancellationToken cancellationToken = default)
    {
        displayName ??= chocoPackageId;

        var chocoPath = FindChocoExecutable();
        if (chocoPath == null)
        {
            _logService.LogError("Chocolatey executable not found");
            return false;
        }

        try
        {
            var status = _localization.GetString("Progress_Updating", displayName);
            _taskProgressService?.UpdateProgress(10, status);
            var result = await _processExecutor.ExecuteWithStreamingAsync(
                chocoPath,
                $"upgrade {chocoPackageId} -y --no-progress",
                onOutputLine: line =>
                {
                    _logService.LogInformation(line);
                    _taskProgressService?.UpdateDetailedProgress(new TaskProgressDetail
                    {
                        Progress = 50,
                        StatusText = status,
                        TerminalOutput = line,
                    });
                },
                ct: cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (result.ExitCode != 0)
            {
                _logService.LogError($"Chocolatey upgrade of '{chocoPackageId}' failed (exit code {result.ExitCode}): {result.StandardError}");
                return false;
            }

            _taskProgressService?.UpdateProgress(100, _localization.GetString("Progress_UpdatedSuccess", displayName));
            return true;
        }
        catch (OperationCanceledException)
        {
            _logService.LogInformation($"Chocolatey upgrade of '{chocoPackageId}' was cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logService.LogError($"Error upgrading '{chocoPackageId}' via Chocolatey: {ex.Message}");
            return false;
        }
    }

    // The term goes inside quotes on choco's command line, so only characters a package name can hold survive.
    internal static string SearchTerm(string query) =>
        new string(query.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '.' or '-' or '_' or '+').ToArray()).Trim();

    // -r prints one id|version line per package.
    internal static IReadOnlyList<string> ParseIds(string output) =>
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('|'))
            .Where(parts => parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[0]))
            .Select(parts => parts[0].Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private string? FindChocoExecutable()
    {
        var standardPath = @"C:\ProgramData\chocolatey\bin\choco.exe";
        if (_fileSystemService.FileExists(standardPath))
            return standardPath;

        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv))
            return null;

        return pathEnv
            .Split(Path.PathSeparator)
            .Select(dir => _fileSystemService.CombinePath(dir, "choco.exe"))
            .FirstOrDefault(_fileSystemService.FileExists);
    }
}
