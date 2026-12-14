using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Exceptions;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Catalogs;
using Winhance.Core.Features.SoftwareApps.Enums;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.Infrastructure.Features.Common.Utilities;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal class BloatRemovalService(
    ILogService logService,
    IScheduledTaskService scheduledTaskService,
    IPowerShellRunner powerShellRunner,
    IFileSystemService fileSystemService,
    IWindowsRegistryService registry) : IBloatRemovalService
{
    private const string BloatScriptFileName = BloatRemovalScriptGenerator.ScriptName + ".ps1";

    public async Task<RemovalOutcome> ExecuteDedicatedScriptAsync(
        ItemDefinition app,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken ct = default)
    {
        var label = $"dedicated script for '{app.Name}'";
        try
        {
            var scriptPath = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, app.RemovalScriptFileName!);
            var scriptContent = app.RemovalScript!();
            var viaStdin = KeepRemovedModeStore.Read(registry, fileSystemService) == KeepRemovedMode.Winhance;
            if (!viaStdin)
            {
                fileSystemService.CreateDirectory(ScriptPaths.ScriptsDirectory);
                await fileSystemService.WriteAllTextAsync(scriptPath, scriptContent, ct).ConfigureAwait(false);
            }

            return await ExecuteScriptWithProgressAsync(
                scriptContent, scriptPath, viaStdin, progress, ct,
                startLog: $"Executing dedicated removal script for '{app.Name}' {(viaStdin ? "in memory" : $"from {scriptPath}")}...",
                successLog: $"Dedicated removal script for '{app.Name}' completed successfully",
                cancelLog: $"Dedicated script execution for '{app.Name}' was cancelled",
                policyLogPrefix: $"Execution policy blocked {label}, deferring to scheduled task",
                warningLogPrefix: $"Dedicated script for '{app.Name}' completed with warnings",
                onWarning: _ => RemovalOutcome.Success).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logService.LogError($"Error executing {label}: {ex.Message}", ex);
            return RemovalOutcome.Failed;
        }
    }

    public async Task<RemovalOutcome> ExecuteBloatRemovalAsync(
        List<ItemDefinition> apps,
        IProgress<TaskProgressDetail>? progress = null,
        CancellationToken ct = default)
    {
        try
        {
            var (packages, capabilities, optionalFeatures, specialApps) = CategorizeApps(apps);
            if (packages.Count + capabilities.Count + optionalFeatures.Count + specialApps.Count == 0)
            {
                logService.LogInformation("No items to process in BloatRemoval");
                return RemovalOutcome.Success;
            }

            var viaStdin = KeepRemovedModeStore.Read(registry, fileSystemService) == KeepRemovedMode.Winhance;
            var scriptPath = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, BloatScriptFileName);
            var scriptContent = viaStdin
                ? GenerateScriptContent(packages, capabilities, optionalFeatures, specialApps)
                : await WriteBloatScriptAsync(scriptPath, packages, capabilities, optionalFeatures, specialApps, ct).ConfigureAwait(false);

            return await ExecuteScriptWithProgressAsync(
                scriptContent, scriptPath, viaStdin, progress, ct,
                startLog: $"Executing BloatRemoval script {(viaStdin ? "in memory" : $"from {scriptPath}")} ({packages.Count} packages, {capabilities.Count} capabilities, {optionalFeatures.Count} features, {specialApps.Count} special)...",
                successLog: "BloatRemoval script completed successfully",
                cancelLog: "BloatRemoval script execution was cancelled",
                policyLogPrefix: "Execution policy blocked BloatRemoval script, deferring to scheduled task",
                warningLogPrefix: "BloatRemoval script completed with warnings",
                onWarning: ex => ex.Message.Contains("App removal incomplete", StringComparison.OrdinalIgnoreCase)
                    || apps.Any(a => PhotosRemovalScript.Includes(a.AppxPackageName ?? []) || CopilotRemovalScript.Includes(a.AppxPackageName ?? []))
                    ? RemovalOutcome.Failed : RemovalOutcome.Success).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logService.LogError($"Error executing BloatRemoval script: {ex.Message}", ex);
            return RemovalOutcome.Failed;
        }
    }

    private async Task<RemovalOutcome> ExecuteScriptWithProgressAsync(
        string scriptContent,
        string scriptPath,
        bool viaStdin,
        IProgress<TaskProgressDetail>? progress,
        CancellationToken ct,
        string startLog,
        string successLog,
        string cancelLog,
        string policyLogPrefix,
        string warningLogPrefix,
        Func<InvalidOperationException, RemovalOutcome> onWarning)
    {
        static void ReportFooter(IProgress<TaskProgressDetail>? p, string statusLine)
        {
            if (p is null) return;
            p.Report(new TaskProgressDetail { TerminalOutput = "---" });
            p.Report(new TaskProgressDetail { TerminalOutput = $"End Time: \"{DateTime.Now:yyyy/MM/dd HH:mm:ss}\"" });
            p.Report(new TaskProgressDetail { TerminalOutput = statusLine });
        }

        try
        {
            progress?.Report(new TaskProgressDetail
            {
                TerminalOutput = viaStdin
                    ? "Command: powershell.exe -ExecutionPolicy Bypass -NoProfile -EncodedCommand (script on stdin)"
                    : $"Command: powershell.exe -ExecutionPolicy Bypass -NoProfile -File \"{scriptPath}\""
            });
            progress?.Report(new TaskProgressDetail { TerminalOutput = $"Start Time: \"{DateTime.Now:yyyy/MM/dd HH:mm:ss}\"" });
            progress?.Report(new TaskProgressDetail { TerminalOutput = "---" });

            logService.LogInformation(startLog);
            if (viaStdin)
                await powerShellRunner.RunScriptFromStdinAsync(scriptContent, progress, ct).ConfigureAwait(false);
            else
                await powerShellRunner.RunScriptFileAsync(scriptPath, progress: progress, ct: ct).ConfigureAwait(false);
            logService.LogInformation(successLog);

            ReportFooter(progress, "Process return value: \"0\" (0x00000000)");
            return RemovalOutcome.Success;
        }
        catch (OperationCanceledException)
        {
            logService.LogInformation(cancelLog);
            return RemovalOutcome.Failed;
        }
        catch (ExecutionPolicyException ex)
        {
            ReportFooter(progress, "Execution policy blocked script - removal deferred to scheduled task");
            logService.LogWarning($"{policyLogPrefix}: {ex.Message}");
            return RemovalOutcome.DeferredToScheduledTask;
        }
        catch (InvalidOperationException ex)
        {
            ReportFooter(progress, $"Process return value: \"{ex.Message}\"");
            logService.LogWarning($"{warningLogPrefix}: {ex.Message}");
            return onWarning(ex);
        }
    }

    public async Task WriteRemovalScriptsAsync(List<ItemDefinition> apps, CancellationToken ct = default)
    {
        fileSystemService.CreateDirectory(ScriptPaths.ScriptsDirectory);
        foreach (var app in DedicatedRemovalScripts.OnePerScript(apps))
        {
            var path = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, app.RemovalScriptFileName!);
            await fileSystemService.WriteAllTextAsync(path, app.RemovalScript!(), ct).ConfigureAwait(false);
        }

        var (packages, capabilities, optionalFeatures, specialApps) = CategorizeApps(apps.Where(a => a.RemovalScript == null).ToList());
        if (packages.Count + capabilities.Count + optionalFeatures.Count + specialApps.Count > 0)
        {
            var bloatPath = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, BloatScriptFileName);
            await WriteBloatScriptAsync(bloatPath, packages, capabilities, optionalFeatures, specialApps, ct).ConfigureAwait(false);
        }
    }

    private async Task<string> WriteBloatScriptAsync(
        string scriptPath, List<string> packages, List<string> capabilities, List<string> optionalFeatures, List<string> specialApps, CancellationToken ct)
    {
        fileSystemService.CreateDirectory(ScriptPaths.ScriptsDirectory);
        var content = fileSystemService.FileExists(scriptPath)
            ? await MergeWithExistingScript(scriptPath, packages, capabilities, optionalFeatures, specialApps).ConfigureAwait(false)
            : GenerateScriptContent(packages, capabilities, optionalFeatures, specialApps);
        await fileSystemService.WriteAllTextAsync(scriptPath, content, ct).ConfigureAwait(false);
        return content;
    }

    public async Task PersistRemovalScriptsAsync(List<ItemDefinition> allApps)
    {
        // Scripts are already on disk from ExecuteDedicatedScriptAsync / ExecuteBloatRemovalAsync.
        // Here we just register the scheduled tasks so they run on startup/login.

        // Edge and WebView2 share EdgeRemoval.ps1, so one task covers both
        foreach (var app in allApps.Where(a => a.RemovalScript != null).DistinctBy(a => a.RemovalScriptName))
        {
            var taskName = app.RemovalScriptName!;
            var scriptPath = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, app.RemovalScriptFileName!);

            if (!fileSystemService.FileExists(scriptPath))
            {
                logService.LogWarning($"Script not found for task registration: {scriptPath}");
                continue;
            }

            var scriptContent = await fileSystemService.ReadAllTextAsync(scriptPath).ConfigureAwait(false);
            await RegisterRemovalTaskAsync(taskName, scriptContent, scriptPath, app.RemovalScriptRunsAtStartup).ConfigureAwait(false);
            logService.LogInformation($"Registered scheduled task for: {taskName}");
        }

        var bloatScriptPath = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, BloatScriptFileName);
        if (fileSystemService.FileExists(bloatScriptPath))
        {
            var bloatContent = await fileSystemService.ReadAllTextAsync(bloatScriptPath).ConfigureAwait(false);
            await RegisterRemovalTaskAsync(BloatRemovalScriptGenerator.ScriptName, bloatContent, bloatScriptPath, runOnStartup: false).ConfigureAwait(false);
            logService.LogInformation($"Registered scheduled task for: {BloatRemovalScriptGenerator.ScriptName}");
        }
    }

    public async Task CleanupAllRemovalArtifactsAsync()
    {
        var dedicated = WindowsAppDefinitions.GetWindowsApps().Items
            .Where(a => a.RemovalScriptName != null).DistinctBy(a => a.RemovalScriptName);
        foreach (var app in dedicated)
        {
            var path = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, app.RemovalScriptFileName!);
            await CleanupExistingScheduledTaskAsync(app.RemovalScriptName!, path).ConfigureAwait(false);
        }

        await CleanupBloatRemovalArtifactsAsync().ConfigureAwait(false);
    }

    public async Task<bool> RemoveItemsFromScriptAsync(List<ItemDefinition> itemsToRemove)
    {
        try
        {
            var scriptPath = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, BloatScriptFileName);

            if (!fileSystemService.FileExists(scriptPath))
            {
                logService.LogInformation("BloatRemoval.ps1 does not exist, nothing to clean up.");
                return true;
            }

            var existingContent = await fileSystemService.ReadAllTextAsync(scriptPath).ConfigureAwait(false);
            var itemsToRemoveNames = GetItemNames(itemsToRemove);

            var updatedContent = RemoveItemsFromScriptContent(existingContent, itemsToRemoveNames);

            if (updatedContent != existingContent)
            {
                logService.LogInformation($"Removed {itemsToRemoveNames.Count} items from BloatRemoval.ps1");

                if (IsScriptEmpty(updatedContent))
                {
                    logService.LogInformation("BloatRemoval script has no remaining items, cleaning up artifacts");
                    await CleanupBloatRemovalArtifactsAsync().ConfigureAwait(false);
                }
                else
                {
                    await fileSystemService.WriteAllTextAsync(scriptPath, updatedContent).ConfigureAwait(false);
                    await RegisterRemovalTaskAsync(BloatRemovalScriptGenerator.ScriptName, updatedContent, scriptPath, runOnStartup: false).ConfigureAwait(false);
                }

                return true;
            }

            return true;
        }
        catch (Exception ex)
        {
            logService.LogError($"Error removing items from script: {ex.Message}", ex);
            return false;
        }
    }

    private Task RegisterRemovalTaskAsync(string taskName, string content, string scriptPath, bool runOnStartup) =>
        scheduledTaskService.RegisterScheduledTaskAsync(new RemovalScript
        {
            Name = taskName,
            Content = content,
            TargetScheduledTaskName = taskName,
            RunOnStartup = runOnStartup,
            ActualScriptPath = scriptPath
        });

    private async Task CleanupBloatRemovalArtifactsAsync()
    {
        var scriptPath = fileSystemService.CombinePath(ScriptPaths.ScriptsDirectory, BloatScriptFileName);
        await CleanupExistingScheduledTaskAsync(BloatRemovalScriptGenerator.ScriptName, scriptPath).ConfigureAwait(false);
    }

    private static (List<string> packages, List<string> capabilities, List<string> optionalFeatures, List<string> specialApps)
        CategorizeApps(List<ItemDefinition> apps)
    {
        var packages = new List<string>();
        var capabilities = new List<string>();
        var optionalFeatures = new List<string>();
        var specialApps = new List<string>();

        foreach (var app in apps.Where(a => a.RemovalScript == null))
        {
            var name = GetAppName(app);
            if (string.IsNullOrEmpty(name)) continue;

            if (!string.IsNullOrEmpty(app.CapabilityName))
                capabilities.Add(name);
            else if (!string.IsNullOrEmpty(app.OptionalFeatureName))
                optionalFeatures.Add(name);
            else if (app.AppxPackageName?.Length > 0)
            {
                packages.AddRange(app.AppxPackageName);
                if (IsOneNote(app))
                    specialApps.Add("OneNote");
            }
        }

        return (packages, capabilities, optionalFeatures, specialApps);
    }

    private async Task CleanupExistingScheduledTaskAsync(string taskName, string scriptPath)
    {
        try
        {
            if (await scheduledTaskService.IsTaskRegisteredAsync(taskName).ConfigureAwait(false))
            {
                await scheduledTaskService.UnregisterScheduledTaskAsync(taskName).ConfigureAwait(false);
                logService.LogInformation($"Unregistered existing scheduled task: {taskName}");
            }

            if (fileSystemService.FileExists(scriptPath))
            {
                fileSystemService.DeleteFile(scriptPath);
                logService.LogInformation($"Deleted existing script: {scriptPath}");
            }
        }
        catch (Exception ex)
        {
            logService.LogError($"Error cleaning up existing script/task '{taskName}': {ex.Message}");
        }
    }

    private async Task<string> MergeWithExistingScript(string scriptPath, List<string> packages, List<string> capabilities, List<string> optionalFeatures, List<string> specialApps)
    {
        var existingContent = await fileSystemService.ReadAllTextAsync(scriptPath).ConfigureAwait(false);

        var existingPackages = ExtractArrayFromScript(existingContent, BloatRemovalScriptGenerator.PackagesArray);
        var existingCapabilities = ExtractArrayFromScript(existingContent, BloatRemovalScriptGenerator.CapabilitiesArray);
        var existingFeatures = ExtractArrayFromScript(existingContent, BloatRemovalScriptGenerator.OptionalFeaturesArray);
        var existingSpecialApps = ExtractArrayFromScript(existingContent, "specialApps");

        var mergedPackages = existingPackages.Union(packages).Distinct().ToList();
        var mergedCapabilities = existingCapabilities.Union(capabilities).Distinct().ToList();
        var mergedFeatures = existingFeatures.Union(optionalFeatures).Distinct().ToList();
        var mergedSpecialApps = existingSpecialApps.Union(specialApps).Distinct().ToList();

        return GenerateScriptContent(mergedPackages, mergedCapabilities, mergedFeatures, mergedSpecialApps);
    }

    private List<string> GetItemNames(List<ItemDefinition> items)
    {
        var names = new List<string>();
        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.CapabilityName))
                names.Add(item.CapabilityName);
            else if (!string.IsNullOrEmpty(item.OptionalFeatureName))
                names.Add(item.OptionalFeatureName);
            else if (item.AppxPackageName?.Length > 0)
                names.AddRange(item.AppxPackageName);
        }
        return names;
    }

    private bool IsScriptEmpty(string content)
    {
        return ExtractArrayFromScript(content, BloatRemovalScriptGenerator.PackagesArray).Count == 0
            && ExtractArrayFromScript(content, BloatRemovalScriptGenerator.CapabilitiesArray).Count == 0
            && ExtractArrayFromScript(content, BloatRemovalScriptGenerator.OptionalFeaturesArray).Count == 0
            && ExtractArrayFromScript(content, "specialApps").Count == 0;
    }

    private string RemoveItemsFromScriptContent(string content, List<string> itemsToRemove)
    {
        var existingPackages = ExtractArrayFromScript(content, BloatRemovalScriptGenerator.PackagesArray);
        var existingCapabilities = ExtractArrayFromScript(content, BloatRemovalScriptGenerator.CapabilitiesArray);
        var existingFeatures = ExtractArrayFromScript(content, BloatRemovalScriptGenerator.OptionalFeaturesArray);
        var existingSpecialApps = ExtractArrayFromScript(content, "specialApps");

        var cleanedPackages = existingPackages.Except(itemsToRemove, StringComparer.OrdinalIgnoreCase).ToList();
        var cleanedCapabilities = existingCapabilities.Except(itemsToRemove, StringComparer.OrdinalIgnoreCase).ToList();
        var cleanedFeatures = existingFeatures.Except(itemsToRemove, StringComparer.OrdinalIgnoreCase).ToList();
        var cleanedSpecialApps = existingSpecialApps.Where(specialApp =>
        {
            if (itemsToRemove.Any(item => specialApp.Equals(item, StringComparison.OrdinalIgnoreCase)))
                return false;

            return !itemsToRemove.Any(item => IsOneNotePackage(item, specialApp));
        }).ToList();

        return GenerateScriptContent(cleanedPackages, cleanedCapabilities, cleanedFeatures, cleanedSpecialApps);
    }

    private static List<string> ExtractArrayFromScript(string content, string arrayName)
        => BloatRemovalScriptGenerator.ExtractArrayFromScript(content, arrayName);

    private static string? GetAppName(ItemDefinition app)
    {
        if (!string.IsNullOrEmpty(app.CapabilityName))
            return app.CapabilityName;

        if (!string.IsNullOrEmpty(app.OptionalFeatureName))
            return app.OptionalFeatureName;

        return app.AppxPackageName?.FirstOrDefault();
    }

    private string GenerateScriptContent(List<string> packages, List<string> capabilities, List<string> features, List<string>? specialApps = null)
    {
        var includeXboxFix = GameBarRemoval.Includes(packages);
        var includeTeamsKill = packages.Any(p => p.Equals("MSTeams", StringComparison.OrdinalIgnoreCase));

        return BloatRemovalScriptGenerator.GenerateScript(
            packages,
            capabilities,
            features,
            specialApps ?? new List<string>(),
            includeXboxFix,
            includeTeamsKill);
    }

    private static bool IsOneNote(ItemDefinition app)
    {
        return app.AppxPackageName?.Any(name => name.Contains("OneNote", StringComparison.OrdinalIgnoreCase)) == true;
    }

    private static bool IsOneNotePackage(string packageName, string specialAppType)
    {
        return specialAppType.Equals("OneNote", StringComparison.OrdinalIgnoreCase) &&
               packageName.Contains("OneNote", StringComparison.OrdinalIgnoreCase);
    }
}
