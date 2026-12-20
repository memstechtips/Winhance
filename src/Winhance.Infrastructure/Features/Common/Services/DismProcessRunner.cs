using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Winhance.Core.Features.Common.Exceptions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;

namespace Winhance.Infrastructure.Features.Common.Services;

internal class DismProcessRunner : IDismProcessRunner
{
    private readonly IProcessExecutor _processExecutor;
    private readonly ILogService _logService;
    private readonly IFileSystemService _fileSystemService;

    internal TimeSpan UpdateStatusInterval { get; init; } = TimeSpan.FromSeconds(30);

    private static readonly Regex ProgressRegex =
        new(@"(\d+\.?\d*)\s*%", RegexOptions.Compiled);

    public DismProcessRunner(
        IProcessExecutor processExecutor,
        ILogService logService,
        IFileSystemService fileSystemService)
    {
        _processExecutor = processExecutor;
        _logService = logService;
        _fileSystemService = fileSystemService;
    }

    public async Task<(int ExitCode, string Output)> RunProcessWithProgressAsync(
        string fileName,
        string arguments,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken cancellationToken)
    {
        var stdoutBuilder = new StringBuilder();
        var stderrBuilder = new StringBuilder();

        var started = System.Diagnostics.Stopwatch.StartNew();
        long lastOutput = 0;
        var process = _processExecutor.ExecuteWithStreamingAsync(
            fileName,
            arguments,
            onOutputLine: line =>
            {
                Interlocked.Exchange(ref lastOutput, started.Elapsed.Ticks);
                stdoutBuilder.AppendLine(line);
                var match = ProgressRegex.Match(line);
                if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
                {
                    // Every percent update arrives as its own line, and a 20-minute conversion
                    // prints hundreds of them; the flag is what lets the terminal redraw one bar
                    // instead of stacking them.
                    progress?.Report(new TaskProgressDetail
                    {
                        TerminalOutput = line,
                        Progress = pct,
                        IsProgressIndicator = true
                    });
                }
                else
                {
                    progress?.Report(new TaskProgressDetail { TerminalOutput = line });
                }
            },
            onErrorLine: line =>
            {
                Interlocked.Exchange(ref lastOutput, started.Elapsed.Ticks);
                stderrBuilder.AppendLine(line);
                progress?.Report(new TaskProgressDetail { TerminalOutput = line });
            },
            ct: cancellationToken);

        // 100% can be the end of one package, long before servicing the image finishes.
        // Report elapsed time during silence without declaring success or interrupting a commit.
        bool addingUpdate = arguments.Contains("/Add-Package", StringComparison.OrdinalIgnoreCase);
        if (addingUpdate && progress is not null)
        {
            using var timer = new PeriodicTimer(UpdateStatusInterval);
            while (!process.IsCompleted)
            {
                // The executor handles cancellation. Still wait for it to exit before the image is unmounted.
                var tick = timer.WaitForNextTickAsync(CancellationToken.None).AsTask();
                if (await Task.WhenAny(process, tick).ConfigureAwait(false) == process || process.IsCompleted)
                    break;
                if (started.Elapsed.Ticks - Interlocked.Read(ref lastOutput) < UpdateStatusInterval.Ticks)
                    continue;

                progress.Report(new TaskProgressDetail
                {
                    TerminalOutput = $"DISM /Add-Package  {started.Elapsed:c}",
                    IsProgressIndicator = true,
                    IsIndeterminate = true,
                });
            }
        }
        var result = await process.ConfigureAwait(false);
        if (addingUpdate)
            _logService.LogInformation($"DISM /Add-Package exited with {result.ExitCode} after {started.Elapsed:c}.");

        cancellationToken.ThrowIfCancellationRequested();

        var combinedOutput = stdoutBuilder.ToString();
        if (stderrBuilder.Length > 0)
            combinedOutput += stderrBuilder.ToString();

        return (result.ExitCode, combinedOutput);
    }

    public Task<bool> CheckDiskSpaceAsync(string path, long requiredBytes, string operationName)
    {
        try
        {
            var drive = new DriveInfo(_fileSystemService.GetPathRoot(path)!);
            var availableBytes = drive.AvailableFreeSpace;

            var availableGB = availableBytes / (1024.0 * 1024 * 1024);
            var requiredGB = requiredBytes / (1024.0 * 1024 * 1024);

            _logService.LogInformation(
                $"Disk space check for {operationName}: " +
                $"Required: {requiredGB:F2} GB, Available: {availableGB:F2} GB on {drive.Name}"
            );

            if (availableBytes < requiredBytes)
            {
                _logService.LogError(
                    $"Insufficient disk space for {operationName}. " +
                    $"Required: {requiredGB:F2} GB, Available: {availableGB:F2} GB"
                );

                throw new InsufficientDiskSpaceException(
                    drive.Name,
                    requiredGB,
                    availableGB,
                    operationName
                );
            }

            return Task.FromResult(true);
        }
        catch (Exception ex) when (ex is not InsufficientDiskSpaceException)
        {
            _logService.LogWarning($"Could not check disk space: {ex.Message}");
            return Task.FromResult(true);
        }
    }
}
