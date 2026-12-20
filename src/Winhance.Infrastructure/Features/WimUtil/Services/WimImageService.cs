using Winhance.Core.Features.Common.Exceptions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.WimUtil.Interfaces;
using Winhance.Core.Features.WimUtil.Models;

namespace Winhance.Infrastructure.Features.WimUtil.Services;

internal class WimImageService : IWimImageService
{
    private readonly IFileSystemService _fileSystemService;
    private readonly ILogService _logService;
    private readonly ILocalizationService _localization;
    private readonly IDismProcessRunner _dismProcessRunner;
    private readonly IDismImageInfoReader _dismImageInfoReader;

    internal TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(2);

    public WimImageService(
        IFileSystemService fileSystemService,
        ILogService logService,
        ILocalizationService localization,
        IDismProcessRunner dismProcessRunner,
        IDismImageInfoReader dismImageInfoReader)
    {
        _fileSystemService = fileSystemService;
        _logService = logService;
        _localization = localization;
        _dismProcessRunner = dismProcessRunner;
        _dismImageInfoReader = dismImageInfoReader;
    }

    public async Task<ImageFormatInfo?> DetectImageFormatAsync(string workingDirectory)
    {
        try
        {
            var sourcesPath = _fileSystemService.CombinePath(workingDirectory, "sources");
            if (!_fileSystemService.DirectoryExists(sourcesPath))
            {
                _logService.LogWarning($"Sources directory not found: {sourcesPath}");
                return null;
            }

            if (await TryReadSourcesImageAsync(sourcesPath, ImageFormat.Wim).ConfigureAwait(false) is { } wim)
                return wim;

            if (await TryReadSourcesImageAsync(sourcesPath, ImageFormat.Esd).ConfigureAwait(false) is { } esd)
                return esd;

            _logService.LogWarning("No install.wim or install.esd found");
            return null;
        }
        catch (Exception ex)
        {
            _logService.LogError($"Error detecting image format: {ex.Message}", ex);
            return null;
        }
    }

    public async Task<ImageDetectionResult> DetectAllImageFormatsAsync(string workingDirectory)
    {
        ImageFormatInfo? wimInfo = null;
        ImageFormatInfo? esdInfo = null;

        try
        {
            var sourcesPath = _fileSystemService.CombinePath(workingDirectory, "sources");
            if (!_fileSystemService.DirectoryExists(sourcesPath))
            {
                _logService.LogWarning($"Sources directory not found: {sourcesPath}");
                return new ImageDetectionResult();
            }

            wimInfo = await TryReadSourcesImageAsync(sourcesPath, ImageFormat.Wim).ConfigureAwait(false);
            esdInfo = await TryReadSourcesImageAsync(sourcesPath, ImageFormat.Esd).ConfigureAwait(false);

            var result = new ImageDetectionResult { WimInfo = wimInfo, EsdInfo = esdInfo };

            if (result.BothExist)
            {
                _logService.LogWarning("Both install.wim and install.esd found - only one should exist");
            }
            else if (result.NeitherExists)
            {
                _logService.LogWarning("No install.wim or install.esd found");
            }
            else
            {
                var format = result.WimInfo != null ? "WIM" : "ESD";
                _logService.LogInformation($"Found {format} format");
            }

            return result;
        }
        catch (Exception ex)
        {
            _logService.LogError($"Error detecting image formats: {ex.Message}", ex);
        }

        return new ImageDetectionResult { WimInfo = wimInfo, EsdInfo = esdInfo };
    }

    public async Task<bool> ConvertImageAsync(
        string workingDirectory,
        ImageFormat targetFormat,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string targetFile = string.Empty;

        try
        {
            var currentInfo = await DetectImageFormatAsync(workingDirectory).ConfigureAwait(false);
            if (currentInfo == null)
            {
                _logService.LogError("Could not detect current image format");
                return false;
            }

            if (currentInfo.Format == targetFormat)
            {
                _logService.LogInformation($"Image is already in {targetFormat} format");
                return true;
            }

            var sourcesPath = _fileSystemService.CombinePath(workingDirectory, "sources");
            var sourceFile = currentInfo.FilePath;
            targetFile = _fileSystemService.CombinePath(sourcesPath, $"install.{ExtensionOf(targetFormat)}");

            var requiredSpace = currentInfo.FileSizeBytes * 2;
            await _dismProcessRunner.CheckDiskSpaceAsync(workingDirectory, requiredSpace, "Image conversion").ConfigureAwait(false);

            progress?.Report(new TaskProgressDetail
            {
                StatusText = _localization.GetString("Progress_ConvertingFormat", currentInfo.Format.ToString(), targetFormat.ToString()),
                TerminalOutput = "This may take 10-20 minutes"
            });

            _logService.LogInformation($"Starting conversion: {currentInfo.Format} → {targetFormat}");

            var editions = currentInfo.Editions;
            _logService.LogInformation($"Converting {editions.Count} image(s)");

            for (var i = 0; i < editions.Count; i++)
            {
                var status = _localization.GetString("Progress_ConvertingEdition", (i + 1).ToString(), editions.Count.ToString());
                await ExportAsync(sourceFile, editions[i], targetFile, CompressionFor(targetFormat), status, progress, cancellationToken).ConfigureAwait(false);
            }

            await Task.Delay(2000, cancellationToken).ConfigureAwait(false);

            if (!_fileSystemService.FileExists(targetFile))
            {
                _logService.LogError($"Target file not found: {targetFile}");
                return false;
            }

            progress?.Report(new TaskProgressDetail
            {
                StatusText = _localization.GetString("Progress_RemovingOldFile"),
                TerminalOutput = $"Deleting {_fileSystemService.GetFileName(sourceFile)}"
            });

            var deleted = await DeleteWithRetryAsync(sourceFile, cancellationToken).ConfigureAwait(false);

            var targetFileSize = _fileSystemService.GetFileSize(targetFile);

            if (!deleted && _fileSystemService.FileExists(sourceFile))
            {
                _logService.LogWarning($"Could not delete source file after multiple attempts: {sourceFile}");

                progress?.Report(new TaskProgressDetail
                {
                    StatusText = _localization.GetString("Progress_ConversionCompleted"),
                    TerminalOutput = $"Conversion succeeded! New size: {targetFileSize / (1024.0 * 1024 * 1024):F2} GB\n\n" +
                                   $"However, the source file is still in use and could not be deleted automatically.\n\n" +
                                   $"Please manually delete:\n{sourceFile}"
                });

                return true;
            }

            var sizeDiff = currentInfo.FileSizeBytes - targetFileSize;
            var savedSpace = sizeDiff > 0
                ? $"Saved {sizeDiff / (1024.0 * 1024 * 1024):F2} GB"
                : $"Used {Math.Abs(sizeDiff) / (1024.0 * 1024 * 1024):F2} GB more";

            progress?.Report(new TaskProgressDetail
            {
                StatusText = _localization.GetString("Progress_ConversionCompleted"),
                TerminalOutput = $"New size: {targetFileSize / (1024.0 * 1024 * 1024):F2} GB\n{savedSpace}"
            });

            _logService.LogInformation($"Conversion successful: {currentInfo.Format} → {targetFormat}");
            return true;
        }
        catch (OperationCanceledException)
        {
            _logService.LogInformation("Image conversion was cancelled");

            DeleteIncompleteFile(targetFile);

            throw;
        }
        catch (Exception ex) when (ex is not InsufficientDiskSpaceException)
        {
            _logService.LogError($"Error converting image: {ex.Message}", ex);

            DeleteIncompleteFile(targetFile);

            progress?.Report(new TaskProgressDetail
            {
                StatusText = _localization.GetString("Progress_ConversionFailed"),
                TerminalOutput = ex.Message
            });
            return false;
        }
    }

    public Task<EditionRemovalResult> KeepEditionsAsync(
        string workingDirectory,
        IReadOnlyCollection<string> editionNames,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default) =>
        RewriteKeepingAsync(workingDirectory, editionNames, null, false, progress, cancellationToken);

    public async Task<bool> ExportEditionToWimAsync(
        string workingDirectory,
        string editionName,
        string destinationPath,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var currentInfo = await DetectImageFormatAsync(workingDirectory).ConfigureAwait(false);
            if (currentInfo == null)
            {
                _logService.LogError("Could not detect the image to export an edition from");
                return false;
            }

            var edition = currentInfo.Editions.FirstOrDefault(e => e.Name == editionName);
            if (edition == null)
            {
                _logService.LogError($"Edition '{editionName}' not found in {currentInfo.FilePath}");
                return false;
            }

            var requiredSpace = currentInfo.Format == ImageFormat.Wim
                ? currentInfo.FileSizeBytes
                : currentInfo.FileSizeBytes * 2;
            await _dismProcessRunner.CheckDiskSpaceAsync(destinationPath, requiredSpace, "Image preparation").ConfigureAwait(false);

            // /Export-Image appends to an existing destination, so any leftover staging WIM must be removed first.
            if (!await DeleteWithRetryAsync(destinationPath, cancellationToken).ConfigureAwait(false))
            {
                _logService.LogError($"Could not delete existing staged image at {destinationPath}");
                return false;
            }

            var status = _localization.GetString("Progress_KeepingEdition", "1", "1");
            await ExportAsync(currentInfo.FilePath, edition, destinationPath, CompressionFor(ImageFormat.Wim), status, progress, cancellationToken).ConfigureAwait(false);

            if (!_fileSystemService.FileExists(destinationPath))
            {
                _logService.LogError($"Export finished but {destinationPath} is missing");
                return false;
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            DeleteIncompleteFile(destinationPath);
            throw;
        }
        catch (Exception ex) when (ex is not InsufficientDiskSpaceException)
        {
            _logService.LogError($"Error exporting edition to staging WIM: {ex.Message}", ex);
            DeleteIncompleteFile(destinationPath);
            return false;
        }
    }

    public Task<EditionRemovalResult> ReplaceFromWimAsync(
        string workingDirectory,
        string sourceWimPath,
        ImageFormat targetFormat,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return ExportAndSwapAsync(
            workingDirectory,
            async () =>
            {
                var currentInfo = await DetectImageFormatAsync(workingDirectory).ConfigureAwait(false);
                if (currentInfo == null)
                {
                    _logService.LogError("Could not detect the image to replace");
                    return (EditionRemovalResult.Failed, null);
                }

                if (!_fileSystemService.FileExists(sourceWimPath))
                {
                    _logService.LogError($"Staged image not found: {sourceWimPath}");
                    return (EditionRemovalResult.Failed, null);
                }

                var edition = new ImageEdition(1, _fileSystemService.GetFileName(sourceWimPath), string.Empty);
                return (null, new ExportPlan(
                    currentInfo,
                    sourceWimPath,
                    targetFormat,
                    [edition],
                    _fileSystemService.GetFileSize(sourceWimPath),
                    "Image export",
                    "Image replaced from serviced WIM",
                    "A file left by an earlier image export could not be deleted"));
            },
            "replacing image from staged WIM",
            null,
            progress,
            cancellationToken);
    }

    public Task<EditionRemovalResult> RewriteAsync(
        string workingDirectory,
        ImageFormat targetFormat,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default) =>
        RewriteKeepingAsync(workingDirectory, null, targetFormat, true, progress, cancellationToken);

    // A null targetFormat keeps the image in the format it is in, and null editionNames keeps every edition. A forced
    // rewrite exports even when nothing is removed.
    private Task<EditionRemovalResult> RewriteKeepingAsync(
        string workingDirectory,
        IReadOnlyCollection<string>? editionNames,
        ImageFormat? targetFormat,
        bool force,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        return ExportAndSwapAsync(
            workingDirectory,
            async () =>
            {
                var currentInfo = await DetectImageFormatAsync(workingDirectory).ConfigureAwait(false);
                if (currentInfo == null)
                {
                    _logService.LogError("Could not detect the image to remove editions from");
                    return (EditionRemovalResult.Failed, null);
                }

                var kept = currentInfo.Editions.Where(e => editionNames?.Contains(e.Name) ?? true).ToList();
                if (kept.Count == 0)
                {
                    _logService.LogError("No edition was chosen to keep");
                    return (EditionRemovalResult.Failed, null);
                }

                var format = targetFormat ?? currentInfo.Format;
                if (!force && kept.Count == currentInfo.Editions.Count && format == currentInfo.Format)
                {
                    _logService.LogInformation("Every edition is kept, nothing to remove");
                    return (new EditionRemovalResult(true), null);
                }

                _logService.LogInformation($"Keeping {kept.Count} of {currentInfo.Editions.Count} editions: {string.Join(", ", kept.Select(e => e.Name))}");
                // An ESD exported to a WIM roughly doubles in size, the same factor ConvertImageAsync reserves.
                var requiredSpace = format == currentInfo.Format ? currentInfo.FileSizeBytes : currentInfo.FileSizeBytes * 2;
                return (null, new ExportPlan(
                    currentInfo,
                    currentInfo.FilePath,
                    format,
                    kept,
                    requiredSpace,
                    "Edition removal",
                    $"Image now holds {kept.Count} edition(s)",
                    "A file left by an earlier edition removal could not be deleted"));
            },
            "removing editions",
            "Edition removal was cancelled",
            progress,
            cancellationToken);
    }

    private sealed record ExportPlan(
        ImageFormatInfo CurrentInfo,
        string SourceFile,
        ImageFormat Format,
        IReadOnlyList<ImageEdition> Editions,
        long RequiredSpace,
        string SpaceLabel,
        string SwapSummary,
        string StaleDeleteError);

    private async Task<EditionRemovalResult> ExportAndSwapAsync(
        string workingDirectory,
        Func<Task<(EditionRemovalResult? EarlyReturn, ExportPlan? Plan)>> prepare,
        string errorContext,
        string? cancelLog,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        var tempFile = string.Empty;
        try
        {
            var (earlyReturn, plan) = await prepare().ConfigureAwait(false);
            if (plan is null)
                return earlyReturn ?? EditionRemovalResult.Failed;

            await _dismProcessRunner.CheckDiskSpaceAsync(workingDirectory, plan.RequiredSpace, plan.SpaceLabel).ConfigureAwait(false);

            var sourcesPath = _fileSystemService.CombinePath(workingDirectory, "sources");
            var targetFile = _fileSystemService.CombinePath(sourcesPath, $"install.{ExtensionOf(plan.Format)}");
            tempFile = _fileSystemService.CombinePath(sourcesPath, $"install.keep.{ExtensionOf(plan.Format)}");
            var backupFile = _fileSystemService.CombinePath(sourcesPath, $"install.old.{ExtensionOf(plan.CurrentInfo.Format)}");

            if (!await DeleteWithRetryAsync(tempFile, cancellationToken).ConfigureAwait(false)
                || !await DeleteWithRetryAsync(backupFile, cancellationToken).ConfigureAwait(false))
            {
                _logService.LogError(plan.StaleDeleteError);
                return EditionRemovalResult.Failed;
            }

            for (var i = 0; i < plan.Editions.Count; i++)
            {
                var status = _localization.GetString("Progress_KeepingEdition", (i + 1).ToString(), plan.Editions.Count.ToString());
                await ExportAsync(plan.SourceFile, plan.Editions[i], tempFile, CompressionFor(plan.Format), status, progress, cancellationToken).ConfigureAwait(false);
            }

            return await SwapImageFileAsync(plan.CurrentInfo.FilePath, tempFile, targetFile, backupFile, plan.SwapSummary, progress, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (cancelLog is not null)
                _logService.LogInformation(cancelLog);
            DeleteIncompleteFile(tempFile);
            throw;
        }
        catch (Exception ex) when (ex is not InsufficientDiskSpaceException)
        {
            _logService.LogError($"Error {errorContext}: {ex.Message}", ex);
            DeleteIncompleteFile(tempFile);
            return EditionRemovalResult.Failed;
        }
    }

    public async Task<bool> DeleteImageFileAsync(
        string workingDirectory,
        ImageFormat format,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var sourcesPath = _fileSystemService.CombinePath(workingDirectory, "sources");
            var fileName = $"install.{ExtensionOf(format)}";
            var filePath = _fileSystemService.CombinePath(sourcesPath, fileName);

            if (!_fileSystemService.FileExists(filePath))
            {
                _logService.LogWarning($"File not found for deletion: {filePath}");
                return false;
            }

            var fileSizeGB = _fileSystemService.GetFileSize(filePath) / (1024.0 * 1024 * 1024);

            progress?.Report(new TaskProgressDetail
            {
                StatusText = _localization.GetString("Progress_DeletingImageFile"),
                TerminalOutput = $"Deleting {fileName} ({fileSizeGB:F2} GB)..."
            });

            _logService.LogInformation($"Deleting {fileName} from {sourcesPath}");

            var deleted = await DeleteWithRetryAsync(filePath, cancellationToken).ConfigureAwait(false);
            if (deleted)
            {
                progress?.Report(new TaskProgressDetail
                {
                    StatusText = _localization.GetString("Progress_ImageFileDeleted"),
                    TerminalOutput = $"{fileName} deleted successfully"
                });
            }
            else
            {
                progress?.Report(new TaskProgressDetail
                {
                    StatusText = _localization.GetString("Progress_ImageFileDeletionFailed"),
                    TerminalOutput = $"Could not delete {fileName} after 5 attempts. File may be in use."
                });
            }

            return deleted;
        }
        catch (Exception ex)
        {
            _logService.LogError($"Error deleting image file: {ex.Message}", ex);
            progress?.Report(new TaskProgressDetail
            {
                StatusText = _localization.GetString("Progress_ImageFileDeletionFailed"),
                TerminalOutput = ex.Message
            });
            return false;
        }
    }

    private async Task<EditionRemovalResult> SwapImageFileAsync(
        string sourceFile,
        string tempFile,
        string targetFile,
        string backupFile,
        string logSummary,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        if (!_fileSystemService.FileExists(tempFile))
        {
            _logService.LogError($"Export finished but {tempFile} is missing");
            return EditionRemovalResult.Failed;
        }

        cancellationToken.ThrowIfCancellationRequested();

        progress?.Report(new TaskProgressDetail
        {
            StatusText = _localization.GetString("Progress_RemovingOldFile"),
            TerminalOutput = $"Replacing {_fileSystemService.GetFileName(sourceFile)}"
        });

        // The original steps aside before the new file takes its name, so no failure point leaves the media without an image.
        if (!await RetryAsync($"move {sourceFile} aside", () => _fileSystemService.MoveFile(sourceFile, backupFile), cancellationToken).ConfigureAwait(false))
        {
            DeleteIncompleteFile(tempFile);
            return EditionRemovalResult.Failed;
        }

        try
        {
            _fileSystemService.MoveFile(tempFile, targetFile);
        }
        catch
        {
            _fileSystemService.MoveFile(backupFile, sourceFile);
            throw;
        }

        // The new image has the name by now, so a cancel has nothing left to undo and must not skip the clean-up.
        var oldImageDeleted = await DeleteWithRetryAsync(backupFile, CancellationToken.None).ConfigureAwait(false);
        if (!oldImageDeleted)
            _logService.LogWarning($"Could not delete {backupFile}; it would go onto the ISO");

        _logService.LogInformation($"{logSummary}, {_fileSystemService.GetFileSize(targetFile):N0} bytes");
        return new EditionRemovalResult(true, oldImageDeleted ? null : backupFile);
    }

    private static string CompressionFor(ImageFormat format) => format == ImageFormat.Esd ? "recovery" : "max";

    private static string ExtensionOf(ImageFormat format) => format == ImageFormat.Esd ? "esd" : "wim";

    private async Task ExportAsync(
        string sourceFile,
        ImageEdition edition,
        string targetFile,
        string compression,
        string status,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        progress?.Report(new TaskProgressDetail { StatusText = status, TerminalOutput = edition.Name });

        // dism.exe, not the DISM API: DismApi.dll services images, it cannot export one.
        // There is no DismExportImage, and WIMGAPI ships with the ADK rather than the SDK
        // and cannot open an ESD at all. This shell-out is permanent.
        var arguments = $"/Export-Image /SourceImageFile:\"{sourceFile}\" /SourceIndex:{edition.Index} /DestinationImageFile:\"{targetFile}\" /Compress:{compression} /CheckIntegrity";

        _logService.LogInformation($"Exporting index {edition.Index}: dism.exe {arguments}");

        var (exitCode, _) = await _dismProcessRunner.RunProcessWithProgressAsync("dism.exe", arguments, progress, cancellationToken).ConfigureAwait(false);
        if (exitCode != 0)
        {
            throw new Exception($"DISM failed with exit code: {exitCode}");
        }
    }

    private Task<bool> DeleteWithRetryAsync(string path, CancellationToken cancellationToken) =>
        RetryAsync($"delete {path}", () =>
        {
            if (!_fileSystemService.FileExists(path))
                return;
            _fileSystemService.SetFileAttributes(path, FileAttributes.Normal);
            _fileSystemService.DeleteFile(path);
            _logService.LogInformation($"Deleted {path}");
        }, cancellationToken);

    // DISM can hold an image open for a few seconds after it exits.
    private async Task<bool> RetryAsync(string what, Action action, CancellationToken cancellationToken)
    {
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception ex)
            {
                _logService.LogWarning($"Attempt {attempt}/5 to {what} failed: {ex.Message}");
                if (attempt < 5)
                {
                    await Task.Delay(RetryDelay, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        return false;
    }

    private void DeleteIncompleteFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !_fileSystemService.FileExists(path))
            return;

        try
        {
            _fileSystemService.DeleteFile(path);
            _logService.LogInformation($"Deleted incomplete file: {path}");
        }
        catch (Exception ex)
        {
            _logService.LogWarning($"Could not delete incomplete file {path}: {ex.Message}");
        }
    }

    private async Task<ImageFormatInfo?> TryReadSourcesImageAsync(string sourcesPath, ImageFormat format)
    {
        var path = _fileSystemService.CombinePath(sourcesPath, $"install.{ExtensionOf(format)}");
        return _fileSystemService.FileExists(path) ? await GetImageInfoAsync(path, format).ConfigureAwait(false) : null;
    }

    private async Task<ImageFormatInfo?> GetImageInfoAsync(string imagePath, ImageFormat format)
    {
        IReadOnlyList<DismImageEntry> entries;

        try
        {
            entries = await Task.Run(() => _dismImageInfoReader.GetImageInfo(imagePath)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logService.LogError($"Could not read image info for {imagePath}: {ex.Message}", ex);
            return null;
        }

        if (entries.Count == 0)
        {
            _logService.LogWarning($"DISM reported no images inside {imagePath}");
            return null;
        }

        long fileSizeBytes = _fileSystemService.GetFileSize(imagePath);
        _logService.LogInformation($"Image: {format}, {entries.Count} editions, {fileSizeBytes:N0} bytes");

        return new ImageFormatInfo
        {
            Format = format,
            FilePath = imagePath,
            FileSizeBytes = fileSizeBytes,
            Editions = entries.Select(e => new ImageEdition(e.Index, e.Name, e.EditionId)).ToList(),
            Build = entries[0].Build,
            Ubr = entries[0].Ubr,
            Architecture = entries[0].Architecture,
        };
    }
}
