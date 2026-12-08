using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Extensions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Catalogs;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Infrastructure.Features.Autounattend.Helpers;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal class ExternalAppsService(
    ILogService logService,
    IWinGetPackageInstaller winGetPackageInstaller,
    IWinGetDetectionService winGetDetectionService,
    IExternalAppUninstallService externalAppUninstallService,
    IDirectDownloadService directDownloadService,
    ITaskProgressService taskProgressService,
    IChocolateyService chocolateyService,
    IInteractiveUserService interactiveUserService,
    IFileSystemService fileSystemService,
    IProcessExecutor processExecutor,
    IChangeHistoryService changeHistory,
    IInstallOptionsService installOptions,
    IInstallConsent? installConsent = null,
    ISettingApplicationService? settingApplicationService = null,
    ICatalogSettingStateProvider? settingStateProvider = null) : IExternalAppsService
{
    public Task<IEnumerable<ItemDefinition>> GetAppsAsync()
    {
        return Task.FromResult<IEnumerable<ItemDefinition>>(ExternalAppDefinitions.GetExternalApps().Items);
    }

    // winget first; Chocolatey adds only what neither winget nor the catalog has. The two name the same app differently
    // (VideoLAN.VLC / vlc, Notepad++ / notepadplusplus), so a Chocolatey id is compared with the catalog's Chocolatey
    // ids and with each winget result's name and last id segment, all squashed to letters and digits.
    public async Task<PackageSearchResult> SearchPackagesAsync(string query, CancellationToken cancellationToken = default)
    {
        var catalog = ExternalAppDefinitions.GetExternalApps().Items;
        var catalogPackageIds = catalog.SelectMany(item => item.WinGetPackageId ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var searchChocolatey = await chocolateyService.IsChocolateyInstalledAsync(cancellationToken).ConfigureAwait(false);
        var winGetSearch = winGetDetectionService.SearchPackagesAsync(query, cancellationToken);
        var chocoSearch = searchChocolatey ? chocolateyService.SearchPackagesAsync(query, cancellationToken) : Task.FromResult<IReadOnlyList<string>>([]);
        await Task.WhenAll(winGetSearch, chocoSearch).ConfigureAwait(false);

        var winGetResults = winGetSearch.Result.Where(match => !catalogPackageIds.Contains(match.Id)).ToList();
        var known = catalog.Select(item => item.ChocoPackageId).OfType<string>()
            .Concat(catalog.Select(item => item.Name))
            .Concat(winGetSearch.Result.Select(match => match.Name))
            .Concat(winGetSearch.Result.Select(match => match.Id[(match.Id.LastIndexOf('.') + 1)..]))
            .Select(Squash)
            .ToHashSet(StringComparer.Ordinal);

        // A pick is saved by its id, so a result whose id a saved file could not carry is not offered.
        var items = winGetResults.Select(match => WinGetPackageItem.Create(match.Id, match.Name))
            .Concat(chocoSearch.Result.Where(id => !known.Contains(Squash(id))).Select(ChocoPackageItem.Create))
            .Where(item => PackageSearchItem.FromId(item.Id) is not null)
            .ToList();
        return new PackageSearchResult(items, searchChocolatey);
    }

    internal static string Squash(string name) =>
        new string(name.Replace("+", "plus", StringComparison.Ordinal).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    public async Task<IReadOnlyCollection<string>> GetUnavailableAppIdsAsync(IEnumerable<ItemDefinition> items, CancellationToken cancellationToken = default)
    {
        var wingetOnly = items
            .Where(item => item.WinGetPackageId is { Length: > 0 }
                && string.IsNullOrEmpty(item.MsStoreId)
                && string.IsNullOrEmpty(item.ChocoPackageId)
                && item.ExternalApp?.RequiresDirectDownload != true
                && !WinGetPackageItem.Is(item.Id))
            .ToList();
        if (wingetOnly.Count == 0)
            return [];

        var packageIds = wingetOnly.SelectMany(item => item.WinGetPackageId!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var missing = (await winGetDetectionService.FindMissingPackageIdsAsync(packageIds, cancellationToken).ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var unavailable = wingetOnly
            .Where(item => item.WinGetPackageId!.All(missing.Contains))
            .Select(item => item.Id)
            .ToList();
        foreach (var id in unavailable)
            logService.LogWarning($"'{id}' is hidden: winget no longer has its package and it has no other source");

        return unavailable;
    }

    public Task<OperationResult<bool>> InstallAppAsync(ItemDefinition item, IProgress<TaskProgressDetail>? progress = null)
        => InstallAsync(item, progress, installOptions.EffectiveFor(item.Id));

    // An answer file installs for everyone on the new PC unless its install options chose a scope.
    public Task<OperationResult<bool>> InstallAppOnNewPcAsync(ItemDefinition item, IProgress<TaskProgressDetail>? progress = null)
    {
        var options = installOptions.EffectiveFor(item.Id);
        return InstallAsync(item, progress, options.Scope == InstallScope.Default ? options with { Scope = InstallScope.Machine } : options);
    }

    private async Task<OperationResult<bool>> InstallAsync(ItemDefinition item, IProgress<TaskProgressDetail>? progress, InstallOptions options)
    {
        var cancellationToken = taskProgressService.GetCurrentCancellationToken();

        try
        {
            if (item.ExternalApp?.RequiresDirectDownload == true)
            {
                logService.LogInformation($"Installing {item.Name} via direct download");
                var success = await directDownloadService.DownloadAndInstallAsync(item, progress, cancellationToken).ConfigureAwait(false);
                return success
                    ? OperationResult<bool>.Succeeded(true)
                    : OperationResult<bool>.Failed("Direct download installation failed");
            }

            var sources = new List<(string packageId, string source)>();

            if (item.WinGetPackageId != null && item.WinGetPackageId.Length > 0)
                sources.Add((item.WinGetPackageId[0], WinGetSources.WinGet));
            if (!string.IsNullOrEmpty(item.MsStoreId))
                sources.Add((item.MsStoreId, WinGetSources.MsStore));

            PackageInstallResult? lastResult = null;
            string? failedStoreId = null;

            foreach (var (pkgId, src) in sources)
            {
                try
                {
                    var installerType = await winGetDetectionService.GetInstallerTypeAsync(pkgId, cancellationToken).ConfigureAwait(false);
                    var isPortable = IsPortableInstallerType(installerType);

                    // The Store installs per user whatever winget is asked.
                    var sourceOptions = src == WinGetSources.MsStore ? InstallOptions.Default
                        : isPortable ? options with { Scope = options.ScopeForPortable() }
                        : options;

                    lastResult = await winGetPackageInstaller.InstallPackageAsync(pkgId, src, item.Name, item.WinGetInstallerOverride, sourceOptions, cancellationToken).ConfigureAwait(false);

                    // Any failure with a chosen scope gets the default-scope attempt whatever the exit code, so an app
                    // that only ships an installer for the other scope still installs.
                    if (!lastResult.Success && sourceOptions.Scope != InstallScope.Default)
                    {
                        logService.LogWarning($"Install for scope {sourceOptions.Scope} failed for '{item.Name}' ({lastResult.FailureReason}), trying the default scope");
                        lastResult = await winGetPackageInstaller.InstallPackageAsync(pkgId, src, item.Name, item.WinGetInstallerOverride, sourceOptions with { Scope = InstallScope.Default }, cancellationToken).ConfigureAwait(false);
                    }

                    if (lastResult.Success)
                    {
                        if (isPortable)
                            await CreateStartMenuShortcutForPortableAppAsync(item, options.ScopeForPortable()).ConfigureAwait(false);

                        return OperationResult<bool>.Succeeded(true);
                    }

                    if (src == WinGetSources.MsStore)
                        failedStoreId = pkgId;
                    logService.LogWarning($"Install failed for '{item.Name}' via {src}/{pkgId}: {lastResult.FailureReason}");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logService.LogError($"Exception installing '{item.Name}' via {src}/{pkgId}: {ex.Message}");
                    lastResult = PackageInstallResult.Failed(InstallFailureReason.Other, ex.Message);
                }
            }

            if (!string.IsNullOrEmpty(item.ChocoPackageId))
            {
                logService.LogInformation($"Attempting Chocolatey install for '{item.Name}' with '{item.ChocoPackageId}'");

                try
                {
                    var chocoReady = await chocolateyService.IsChocolateyInstalledAsync(cancellationToken).ConfigureAwait(false)
                        || await chocolateyService.InstallChocolateyAsync(cancellationToken).ConfigureAwait(false);

                    if (chocoReady)
                    {
                        var chocoSuccess = await chocolateyService.InstallPackageAsync(item.ChocoPackageId, item.Name, options, cancellationToken).ConfigureAwait(false);
                        if (chocoSuccess)
                        {
                            if (IsChocoPortablePackage(item.ChocoPackageId))
                                await CreateStartMenuShortcutForChocoPortableAppAsync(item).ConfigureAwait(false);

                            return OperationResult<bool>.Succeeded(true);
                        }

                        logService.LogWarning($"Chocolatey install failed for '{item.Name}'");
                    }
                    else
                    {
                        logService.LogError("Failed to install Chocolatey, cannot proceed with Chocolatey install");
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logService.LogWarning($"Chocolatey install failed for '{item.Name}': {ex.Message}");
                }
            }

            if (item.ExternalApp?.DownloadUrl != null)
            {
                logService.LogInformation($"All package manager installs failed for '{item.Name}', attempting direct download fallback");

                try
                {
                    var success = await directDownloadService.DownloadAndInstallAsync(item, progress, cancellationToken).ConfigureAwait(false);
                    if (success)
                        return OperationResult<bool>.Succeeded(true);

                    logService.LogWarning($"Direct download fallback failed for '{item.Name}'");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logService.LogWarning($"Direct download fallback failed for '{item.Name}': {ex.Message}");
                }
            }

            if (failedStoreId is not null && await IsUpdatePolicyDisabledAsync().ConfigureAwait(false))
            {
                logService.LogWarning($"Windows Update is Disabled while installing Store app '{item.Name}'. Offering to switch to Paused...");
                if (installConsent is not null
                    && settingApplicationService is not null
                    && await installConsent.AllowUpdatePolicyChangeAsync(item.Name).ConfigureAwait(false))
                {
                    try
                    {
                        await settingApplicationService.ApplySettingAsync(new ApplySettingRequest
                        {
                            SettingId = "updates-policy-mode",
                            Enable = true,
                            Value = 2,
                        }).ConfigureAwait(false);
                        logService.LogInformation($"Update policy changed to Paused. Retrying Store install for '{item.Name}'...");
                        var retryResult = await winGetPackageInstaller.InstallPackageAsync(
                            failedStoreId, WinGetSources.MsStore, item.Name, item.WinGetInstallerOverride, InstallOptions.Default, cancellationToken).ConfigureAwait(false);
                        if (retryResult.Success)
                            return OperationResult<bool>.Succeeded(true);
                        lastResult = retryResult;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        logService.LogError($"Failed to change update policy or retry Store install for '{item.Name}': {ex.Message}");
                    }
                }
            }

            return OperationResult<bool>.Failed(lastResult?.ErrorMessage ?? "Installation failed");
        }
        catch (OperationCanceledException)
        {
            logService.LogInformation($"Installation of {item.Name} was cancelled");
            return OperationResult<bool>.Cancelled("Operation was cancelled");
        }
        catch (Exception ex)
        {
            logService.LogError($"Failed to install {item.Name}: {ex.Message}");
            return OperationResult<bool>.Failed(ex.Message);
        }
    }

    private async Task<bool> IsUpdatePolicyDisabledAsync()
    {
        if (settingStateProvider is null)
            return false;

        try
        {
            var policySetting = SettingCatalog.Find("updates-policy-mode");
            if (policySetting is null)
                return false;

            var states = await settingStateProvider.GetStatesAsync(new[] { policySetting }).ConfigureAwait(false);
            return states.TryGetValue("updates-policy-mode", out var state)
                && state.Success
                && state.CurrentValue is int index
                && index == 3;
        }
        catch (Exception ex)
        {
            logService.LogError($"Failed to check update policy state: {ex.Message}");
            return false;
        }
    }

    private static bool IsPortableInstallerType(string? installerType)
    {
        if (string.IsNullOrEmpty(installerType))
            return false;

        var lower = installerType.ToLowerInvariant();
        return lower.Contains("portable") || lower == "zip";
    }

    private async Task CreateStartMenuShortcutForPortableAppAsync(ItemDefinition item, InstallScope scope)
    {
        try
        {
            logService.LogInformation($"Creating Start Menu shortcuts for portable {item.Name} (scope {scope})");
            if (FindPortableAppDirectory(item, scope) is not { } located)
            {
                logService.LogWarning($"Could not find installation directory for {item.Name}");
                return;
            }

            var (installDir, forAllUsers) = located;

            var exeFiles = fileSystemService.GetFiles(installDir, "*.exe", SearchOption.AllDirectories).ToList();
            if (exeFiles.Count == 0)
            {
                logService.LogWarning($"No executables found for {item.Name}");
                return;
            }

            // The shortcuts go where the files are: the shared Start menu for an everyone install.
            var startMenuFolder = fileSystemService.CombinePath(
                forAllUsers
                    ? Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
                    : interactiveUserService.GetInteractiveUserFolderPath(Environment.SpecialFolder.Programs),
                item.Name);

            fileSystemService.CreateDirectory(startMenuFolder);

            foreach (var exePath in exeFiles)
            {
                var exeName = fileSystemService.GetFileNameWithoutExtension(exePath);
                var shortcutPath = fileSystemService.CombinePath(startMenuFolder, $"{exeName}.lnk");

                await CreateShortcutAsync(shortcutPath, exePath, fileSystemService.GetDirectoryName(exePath)!, item.Name).ConfigureAwait(false);
            }

            logService.LogInformation($"Created Start Menu folder {startMenuFolder} with {exeFiles.Count} shortcuts for {item.Name}");
        }
        catch (Exception ex)
        {
            logService.LogWarning($"Error creating Start Menu shortcuts for {item.Name}: {ex.Message}");
        }
    }

    private static bool IsChocoPortablePackage(string chocoPackageId)
    {
        return chocoPackageId.EndsWith(".portable", StringComparison.OrdinalIgnoreCase)
            || chocoPackageId.Contains(".portable.", StringComparison.OrdinalIgnoreCase);
    }

    private async Task CreateStartMenuShortcutForChocoPortableAppAsync(ItemDefinition item)
    {
        try
        {
            var installDir = FindChocoPackageDirectory(item.ChocoPackageId!);
            if (string.IsNullOrEmpty(installDir))
            {
                logService.LogWarning($"Could not find Chocolatey install directory for {item.Name}");
                return;
            }

            var exeFiles = fileSystemService.GetFiles(installDir, "*.exe", SearchOption.AllDirectories)
                .Where(f => !fileSystemService.GetFileName(f).Equals("ChocolateyInstall.ps1", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (exeFiles.Count == 0)
            {
                logService.LogWarning($"No executables found in Chocolatey package for {item.Name}");
                return;
            }

            var startMenuFolder = fileSystemService.CombinePath(
                interactiveUserService.GetInteractiveUserFolderPath(Environment.SpecialFolder.Programs),
                item.Name);

            fileSystemService.CreateDirectory(startMenuFolder);

            foreach (var exePath in exeFiles)
            {
                var exeName = fileSystemService.GetFileNameWithoutExtension(exePath);
                var shortcutPath = fileSystemService.CombinePath(startMenuFolder, $"{exeName}.lnk");
                await CreateShortcutAsync(shortcutPath, exePath, fileSystemService.GetDirectoryName(exePath)!, item.Name).ConfigureAwait(false);
            }

            logService.LogInformation($"Created Start Menu folder with {exeFiles.Count} shortcuts for {item.Name} (Chocolatey portable)");
        }
        catch (Exception ex)
        {
            logService.LogWarning($"Error creating Start Menu shortcuts for Chocolatey package {item.Name}: {ex.Message}");
        }
    }

    private string? FindChocoPackageDirectory(string chocoPackageId)
    {
        var searchPaths = new[]
        {
            @"C:\ProgramData\chocolatey\lib",
            fileSystemService.CombinePath(interactiveUserService.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "UniGetUI", "Chocolatey", "lib")
        };

        foreach (var basePath in searchPaths)
        {
            if (!fileSystemService.DirectoryExists(basePath))
                continue;

            var packageDir = fileSystemService.CombinePath(basePath, chocoPackageId, "tools");
            if (fileSystemService.DirectoryExists(packageDir))
                return packageDir;

            packageDir = fileSystemService.CombinePath(basePath, chocoPackageId);
            if (fileSystemService.DirectoryExists(packageDir))
                return packageDir;
        }

        return null;
    }

    // winget lays a portable out under the user's LocalAppData or under Program Files, by scope; the scope asked for is looked at first.
    private (string Directory, bool ForAllUsers)? FindPortableAppDirectory(ItemDefinition item, InstallScope scope)
    {
        var userRoots = new List<string>
        {
            fileSystemService.CombinePath(interactiveUserService.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WinGet", "Packages"),
        };

        // Under OTS, also search the process user's (admin) AppData since WinGet runs as admin
        if (interactiveUserService.IsOtsElevation)
        {
            userRoots.Add(fileSystemService.CombinePath(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WinGet", "Packages"));
        }

        var machineRoots = new[]
        {
            fileSystemService.CombinePath(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WinGet", "Packages"),
            fileSystemService.CombinePath(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "WinGet", "Packages"),
        };

        var searchPaths = (scope == InstallScope.User
                ? userRoots.Select(root => (root, false)).Concat(machineRoots.Select(root => (root, true)))
                : machineRoots.Select(root => (root, true)).Concat(userRoots.Select(root => (root, false))))
            .ToList();

        foreach (var (basePath, forAllUsers) in searchPaths)
        {
            if (!fileSystemService.DirectoryExists(basePath))
                continue;

            var matchingDir = item.WinGetPackageId!
                .SelectMany(pkgId => fileSystemService.GetDirectories(basePath, $"{pkgId}*"))
                .Distinct()
                .FirstOrDefault();

            if (matchingDir != null)
                return (matchingDir, forAllUsers);
        }

        return null;
    }

    private async Task CreateShortcutAsync(string shortcutPath, string targetPath, string workingDir, string description)
    {
        var args = PowerShellScriptUtilities.CreateShortcutArguments(shortcutPath, targetPath, workingDir, description);
        var result = await processExecutor.ExecuteAsync("powershell", args, CancellationToken.None).ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            logService.LogWarning($"Failed to create shortcut at {shortcutPath}: {result.StandardError}");
        }
    }

    public async Task<OperationResult<bool>> UninstallAppAsync(ItemDefinition item, IProgress<TaskProgressDetail>? progress = null)
    {
        try
        {
            var cancellationToken = taskProgressService.GetCurrentCancellationToken();
            var result = await externalAppUninstallService.UninstallAsync(item, progress, cancellationToken).ConfigureAwait(false);

            if (result.Success)
            {
                changeHistory.LogAppChange(item.Name, AppChangeKind.Removed);
                RemoveStartMenuShortcutIfExists(item.Name);
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            logService.LogInformation($"Uninstall of {item.Name} was cancelled by user");
            return OperationResult<bool>.Cancelled("Uninstall cancelled by user");
        }
        catch (Exception ex)
        {
            logService.LogError($"Failed to uninstall {item.Name}: {ex.Message}");
            return OperationResult<bool>.Failed(ex.Message);
        }
    }

    // The signed-in user's Start menu and the shared one, since a portable installed for everyone has its folder there.
    private void RemoveStartMenuShortcutIfExists(string appName)
    {
        // The name can come from an installed app's DisplayName, so it must name one folder directly under Programs.
        if (appName != Path.GetFileName(appName)
            || appName is "" or "." or ".."
            || appName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            logService.LogWarning($"Skipped Start Menu cleanup: '{appName}' is not a plain folder name.");
            return;
        }

        try
        {
            foreach (var programs in new[]
            {
                interactiveUserService.GetInteractiveUserFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            })
            {
                var startMenuFolder = fileSystemService.CombinePath(programs, appName);
                if (fileSystemService.DirectoryExists(startMenuFolder))
                {
                    if (fileSystemService.GetFileAttributes(startMenuFolder).HasFlag(FileAttributes.ReparsePoint))
                    {
                        logService.LogWarning($"Skipped Start Menu folder for {appName}: it is a link, not a folder.");
                        continue;
                    }

                    fileSystemService.DeleteDirectory(startMenuFolder, true);
                    logService.LogInformation($"Removed Start Menu folder for {appName}");
                }
            }
        }
        catch (Exception ex)
        {
            logService.LogWarning($"Could not remove Start Menu folder for {appName}: {ex.Message}");
        }
    }
}