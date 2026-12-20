using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.IO.Compression;
using Windows.Win32;
using Windows.Win32.System.ApplicationInstallationAndServicing;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Infrastructure.Features.Common.Utilities;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal class DirectDownloadService(
    ILogService logService,
    ILocalizationService localization,
    IInteractiveUserService interactiveUserService,
    IProcessExecutor processExecutor,
    IFileSystemService fileSystemService,
    HttpClient httpClient) : IDirectDownloadService
{
    private static readonly string UserAgent = "Winhance-Download-Manager";
    private static readonly ConcurrentDictionary<string, Regex> PatternCache = new();

    private static void Report(
        IProgress<TaskProgressDetail>? progress,
        int percent,
        string statusText,
        string? terminalOutput = null,
        bool isActive = true) =>
        progress?.Report(new TaskProgressDetail
        {
            Progress = percent,
            StatusText = statusText,
            TerminalOutput = terminalOutput,
            IsActive = isActive
        });

    public async Task<bool> DownloadAndInstallAsync(
        ItemDefinition item,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var tempPath = fileSystemService.CombinePath(fileSystemService.GetTempPath(), $"Winhance_{item.Id}_{Guid.NewGuid():N}");

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            fileSystemService.CreateDirectory(tempPath);
            logService?.LogInformation($"Created temporary directory: {tempPath}");

            Report(progress, 5, localization.GetString("Progress_PreparingDownload", item.Name), "Resolving download URL...");

            cancellationToken.ThrowIfCancellationRequested();

            var downloadedFile = await DownloadWithFallbackAsync(
                item, ArchitectureHelper.GetCurrentArchitecture(), tempPath, progress, reportPrepare: true, cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrEmpty(downloadedFile))
            {
                Report(progress, 0, localization.GetString("Progress_FailedDownload", item.Name), isActive: false);
                return false;
            }

            logService?.LogInformation($"Successfully downloaded: {downloadedFile}");

            cancellationToken.ThrowIfCancellationRequested();

            Report(progress, 80, localization.GetString("Progress_Installing", item.Name), "Starting installation...");

            var installSuccess = await InstallDownloadedFileAsync(downloadedFile, item.Name, progress, cancellationToken).ConfigureAwait(false);

            if (installSuccess)
            {
                Report(progress, 100, localization.GetString("Progress_InstalledSuccess", item.Name), "Installation complete", isActive: false);
                return true;
            }

            Report(progress, 0, localization.GetString("Progress_FailedInstall", item.Name), isActive: false);
            return false;
        }
        catch (OperationCanceledException)
        {
            logService?.LogInformation($"Download of {item.Name} was cancelled");
            Report(progress, 0, localization.GetString("Progress_DownloadCancelled", item.Name), isActive: false);
            throw;
        }
        catch (Exception ex)
        {
            logService?.LogError($"Error downloading/installing {item.Name}: {ex.Message}");
            Report(progress, 0, localization.GetString("Progress_Error", ex.Message), isActive: false);
            return false;
        }
    }

    public async Task<string?> DownloadAsync(
        ItemDefinition item,
        string architecture,
        string destinationFolder,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await DownloadWithFallbackAsync(
                item, architecture, destinationFolder, progress, reportPrepare: false, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logService?.LogWarning($"Could not download {item.Name} for {architecture}: {ex.Message}");
            return null;
        }
    }

    private async Task<string?> DownloadWithFallbackAsync(
        ItemDefinition item,
        string architecture,
        string destinationFolder,
        IProgress<TaskProgressDetail>? progress,
        bool reportPrepare,
        CancellationToken cancellationToken)
    {
        var downloadUrl = await ResolveDownloadUrlAsync(item, architecture, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(downloadUrl))
        {
            if (reportPrepare)
                Report(progress, 0, localization.GetString("Progress_FailedResolveUrl", item.Name), isActive: false);
            return null;
        }

        if (reportPrepare)
        {
            logService?.LogInformation($"Resolved download URL: {downloadUrl}");
            cancellationToken.ThrowIfCancellationRequested();
            Report(progress, 10, localization.GetString("Progress_Downloading", item.Name), "Starting download...");
        }

        var downloadedFile = await DownloadFileAsync(downloadUrl, destinationFolder, item.Name, progress, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(downloadedFile) && !string.IsNullOrEmpty(item.ExternalApp?.FallbackDownloadUrl))
        {
            logService?.LogInformation($"Primary download failed for {item.Name}, trying fallback URL: {item.ExternalApp.FallbackDownloadUrl}");
            downloadedFile = await DownloadFileAsync(item.ExternalApp.FallbackDownloadUrl, destinationFolder, item.Name, progress, cancellationToken).ConfigureAwait(false);
        }

        return downloadedFile;
    }

    public async Task<bool> InstallFileAsync(
        string filePath,
        string displayName,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await InstallDownloadedFileAsync(filePath, displayName, progress, cancellationToken).ConfigureAwait(false);
        }
        catch (NotSupportedException ex)
        {
            logService?.LogError($"Cannot install {displayName}: {ex.Message}");
            return false;
        }
    }

    private async Task<string> ResolveDownloadUrlAsync(ItemDefinition item, string architecture, CancellationToken cancellationToken)
    {
        var externalApp = item.ExternalApp
            ?? throw new Exception($"No ExternalApp metadata found for {item.Name}");

        if (externalApp.IsGitHubRelease && externalApp.DownloadUrl != null && externalApp.AssetPattern != null)
        {
            return await ResolveGitHubReleaseUrlAsync(
                externalApp.DownloadUrl,
                externalApp.AssetPattern,
                cancellationToken).ConfigureAwait(false);
        }

        logService?.LogInformation($"Selecting the download URL for {architecture}");
        var archUrl = externalApp.GetDownloadUrlForArchitecture(architecture);
        if (archUrl != null)
        {
            logService?.LogInformation($"Found download URL for {architecture}");
            return archUrl;
        }

        logService?.LogError($"No download URL found for {item.Name} (architecture: {architecture})");
        throw new Exception($"No download URL found for {item.Name}. This app may not support {architecture} architecture.");
    }

    private async Task<string> ResolveGitHubReleaseUrlAsync(
        string githubUrl,
        string assetPattern,
        CancellationToken cancellationToken)
    {
        logService?.LogInformation($"Resolving GitHub release URL from: {githubUrl}");

        var apiUrl = githubUrl.Replace("github.com", "api.github.com/repos");

        using var apiRequest = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        apiRequest.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        using var response = await httpClient.SendAsync(apiRequest, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);

        var assets = doc.RootElement.GetProperty("assets").EnumerateArray();
        foreach (var asset in assets)
        {
            var name = asset.GetProperty("name").GetString();
            var downloadUrl = asset.GetProperty("browser_download_url").GetString();

            if (MatchesPattern(name!, assetPattern))
            {
                logService?.LogInformation($"Matched asset: {name} -> {downloadUrl}");
                return downloadUrl!;
            }
        }

        throw new Exception($"No matching GitHub release asset found for pattern: {assetPattern}");
    }

    private bool MatchesPattern(string fileName, string pattern)
    {
        var regex = PatternCache.GetOrAdd(pattern, p =>
        {
            var regexPattern = "^" + Regex.Escape(p)
                .Replace("\\*", ".*")
                .Replace("\\?", ".") + "$";
            return new Regex(regexPattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);
        });

        return regex.IsMatch(fileName);
    }

    public async Task<string?> DownloadFileAsync(
        string url,
        string destinationFolder,
        string displayName,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var fileName = fileSystemService.GetFileName(new Uri(url).LocalPath);
        var filePath = fileSystemService.CombinePath(destinationFolder, fileName);

        try
        {
            fileSystemService.CreateDirectory(destinationFolder);
            logService?.LogInformation($"Downloading {displayName} from {url}...");

            using var downloadRequest = new HttpRequestMessage(HttpMethod.Get, url);
            downloadRequest.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            using var response = await httpClient.SendAsync(downloadRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var totalMB = await SaveWithProgressAsync(response, filePath, 10, 70, (percent, downloadedMB, sizeMB) =>
                Report(progress, percent, localization.GetString("Progress_Downloading", displayName), $"{downloadedMB:F2} / {sizeMB:F2} MB"), cancellationToken).ConfigureAwait(false);

            logService?.LogInformation($"Downloaded {fileName} successfully ({totalMB:F2} MB)");
            return filePath;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logService?.LogError($"Failed to download {displayName} from {url}: {ex.Message}");
            return null;
        }
    }

    // Streams the response body to disk and maps download progress onto [startPercent, endPercent] of the caller's
    // task, reporting each new whole percent with the MB done and the MB total. Returns the total size in MB.
    internal static async Task<double> SaveWithProgressAsync(
        HttpResponseMessage response,
        string filePath,
        int startPercent,
        int endPercent,
        Action<int, double, double> report,
        CancellationToken cancellationToken)
    {
        const double BytesPerMB = 1024.0 * 1024.0;
        var totalBytes = response.Content.Headers.ContentLength ?? 0;
        var totalMB = totalBytes / BytesPerMB;

        using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

        var buffer = new byte[8192];
        long totalRead = 0;
        int bytesRead;
        var lastProgress = 0;

        while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
            totalRead += bytesRead;

            if (totalBytes > 0)
            {
                var percent = (int)((totalRead * (double)(endPercent - startPercent) / totalBytes) + startPercent);
                if (percent > lastProgress)
                {
                    lastProgress = percent;
                    report(percent, totalRead / BytesPerMB, totalMB);
                }
            }
        }

        return totalMB;
    }

    private async Task<bool> InstallDownloadedFileAsync(
        string filePath,
        string displayName,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        var extension = fileSystemService.GetExtension(filePath).ToLowerInvariant();

        Report(progress, 80, localization.GetString("Progress_Installing", displayName), $"Installing {extension} file...");

        return extension switch
        {
            ".msi" => await InstallMsiAsync(filePath, displayName, progress, cancellationToken).ConfigureAwait(false),
            ".exe" => await InstallExeAsync(filePath, displayName, progress, cancellationToken).ConfigureAwait(false),
            ".zip" => await InstallZipAsync(filePath, displayName, progress, cancellationToken).ConfigureAwait(false),
            _ => throw new NotSupportedException($"File type {extension} is not supported for installation")
        };
    }

    private async Task<bool> InstallMsiAsync(
        string msiPath,
        string displayName,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            var logPath = fileSystemService.CombinePath(fileSystemService.GetTempPath(), $"Winhance_MSI_{Guid.NewGuid():N}.log");
            logService?.LogInformation($"Installing MSI: {msiPath} (log: {logPath})");

            var exitCode = await RunMsiExecAsync(
                $"/i \"{msiPath}\" /qn /norestart /l*v \"{logPath}\"",
                cancellationToken).ConfigureAwait(false);

            // 1612 = "Installation source not available" — stale registration from a previous
            // install whose temp directory was cleaned up. Uninstall the stale entry using
            // the ProductCode GUID (which doesn't need source files), then retry fresh.
            if (exitCode == 1612)
            {
                logService?.LogInformation($"MSI returned 1612 (stale source). Removing old registration and retrying...");
                Report(progress, 85, localization.GetString("Progress_Installing", displayName), "Removing stale registration...");

                // Read the ProductCode from the new MSI so we can uninstall by GUID.
                // Uninstalling by GUID bypasses the stale source check entirely.
                var productCode = GetProductCodeFromMsi(msiPath);
                if (!string.IsNullOrEmpty(productCode))
                {
                    logService?.LogInformation($"Found ProductCode {productCode}, uninstalling stale registration by GUID...");
                    await RunMsiExecAsync($"/x {productCode} /qn /norestart", cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    logService?.LogWarning("Could not read ProductCode from MSI, falling back to file-based uninstall");
                    await RunMsiExecAsync($"/x \"{msiPath}\" /qn /norestart", cancellationToken).ConfigureAwait(false);
                }

                logPath = fileSystemService.CombinePath(fileSystemService.GetTempPath(), $"Winhance_MSI_{Guid.NewGuid():N}.log");
                exitCode = await RunMsiExecAsync(
                    $"/i \"{msiPath}\" /qn /norestart /l*v \"{logPath}\"",
                    cancellationToken).ConfigureAwait(false);
            }

            if (!InstallerExitCode.IsSuccess(exitCode))
            {
                logService?.LogError($"MSI installation failed with exit code {exitCode}. See log: {logPath}");
                return false;
            }

            if (exitCode == InstallerExitCode.RebootRequired)
            {
                logService?.LogInformation($"MSI installed successfully (reboot required). Log: {logPath}");
            }

            Report(progress, 95, localization.GetString("Progress_Installing", displayName), "MSI installation completed");

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logService?.LogError($"Failed to install MSI {displayName}: {ex.Message}");
            return false;
        }
    }

    private async Task<int> RunMsiExecAsync(string arguments, CancellationToken cancellationToken)
    {
        var result = await processExecutor.ExecuteAsync("msiexec.exe", arguments, cancellationToken).ConfigureAwait(false);
        return result.ExitCode;
    }

    // Query-only mode (IGNOREMACHINESTATE) so no install logic runs.
    private static unsafe string? GetProductCodeFromMsi(string msiPath)
    {
        const uint ignoreMachineState = (uint)MSIOPENPACKAGEFLAGS.MSIOPENPACKAGEFLAGS_IGNOREMACHINESTATE;
        uint result = PInvoke.MsiOpenPackageEx(msiPath, ignoreMachineState, out MsiCloseHandleSafeHandle hProduct);
        if (result != 0)
            return null;

        using (hProduct)
        {
            var buffer = new char[39]; // GUID format {xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx} = 38 chars + null
            uint bufferSize = (uint)buffer.Length;
            result = PInvoke.MsiGetProductProperty(hProduct, "ProductCode", buffer, &bufferSize);
            return result == 0 ? new string(buffer, 0, (int)bufferSize) : null;
        }
    }

    private async Task<bool> InstallExeAsync(
        string exePath,
        string displayName,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            logService?.LogInformation($"Installing EXE: {exePath}");

            var silentArgs = new[] { "/S", "/SILENT /NORESTART", "/VERYSILENT /NORESTART", "/quiet /norestart" };

            foreach (var args in silentArgs)
            {
                try
                {
                    logService?.LogInformation($"Trying silent install with args: {args}");

                    var result = await processExecutor.ExecuteAsync(exePath, args, cancellationToken).ConfigureAwait(false);

                    if (result.ExitCode == 0)
                    {
                        Report(progress, 95, localization.GetString("Progress_Installing", displayName), "EXE installation completed");
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    logService?.LogWarning($"Silent install attempt with '{args}' failed: {ex.Message}");
                }
            }

            logService?.LogWarning($"All silent installation attempts failed for {displayName}, launching interactive installer");

            Report(progress, 90, localization.GetString("Progress_LaunchingInstaller", displayName), "Launching interactive installer (requires user interaction)");

            await processExecutor.ShellExecuteAsync(exePath, ct: cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logService?.LogError($"Failed to install EXE {displayName}: {ex.Message}");
            return false;
        }
    }

    private async Task<bool> InstallZipAsync(
        string zipPath,
        string displayName,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            logService?.LogInformation($"Extracting ZIP: {zipPath}");

            var extractPath = fileSystemService.CombinePath(
                interactiveUserService.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Winhance",
                "Apps",
                displayName
            );

            await Task.Run(() =>
            {
                if (fileSystemService.DirectoryExists(extractPath))
                    fileSystemService.DeleteDirectory(extractPath, true);

                fileSystemService.CreateDirectory(extractPath);
                ZipFile.ExtractToDirectory(zipPath, extractPath, overwriteFiles: true);
            }, cancellationToken).ConfigureAwait(false);

            Report(progress, 95, localization.GetString("Progress_Extracting", displayName), $"Extracted to: {extractPath}");

            logService?.LogInformation($"ZIP extracted to {extractPath}. Manual setup may be required.");

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logService?.LogError($"Failed to extract ZIP {displayName}: {ex.Message}");
            return false;
        }
    }
}
