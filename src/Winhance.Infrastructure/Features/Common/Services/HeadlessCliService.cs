using System.Globalization;
using System.Text.Json;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.Core.Features.WimUtil.Interfaces;
using Winhance.Core.Features.WimUtil.Models;
using Winhance.Infrastructure.Features.Autounattend.Helpers;

namespace Winhance.Infrastructure.Features.Common.Services;

internal sealed class HeadlessCliService(
    ICatalogSettingsRegistry registry,
    IConfigMigrationService migration,
    IFileSystemService files,
    IFileStore fileStore,
    IAutounattendReader autounattendReader,
    IAutounattendWriter autounattendWriter,
    IAnswerFileValidator validator,
    IConfigImportState configImportState,
    IConfigurationApplicationBridgeService applicationBridge,
    IWindowsAppsService windowsAppsService,
    IWindowsAppUninstallService windowsAppUninstallService,
    IExternalAppsService externalAppsService,
    IInstallOptionsService installOptionsService,
    IAppInstallationService appInstallationService,
    IWindowsUIManagementService uiManagement,
    IExplorerRestartService explorerRestartService,
    IPendingRestartService pendingRestartService,
    IProcessRestartManager processRestartManager,
    ILogService log) : IHeadlessCliService
{
    private const string SystemUserScriptSettingId = "autounattend-user-script-system";
    private const string UserUserScriptSettingId = "autounattend-user-script-user";

    private static readonly HashSet<string> ConfigEnvelopeProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(WinhanceConfigFile.Autounattend),
        nameof(WinhanceConfigFile.Optimize),
        nameof(WinhanceConfigFile.Customize),
        nameof(WinhanceConfigFile.WinhanceVersion),
        nameof(WinhanceConfigFile.WindowsApps),
        nameof(WinhanceConfigFile.ExternalApps),
    };

    public async Task<int> GenerateAutounattendAsync(
        HeadlessAutounattendRequest request,
        TextWriter output,
        TextWriter error,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(request.OutputPath))
        {
            await error.WriteLineAsync("Output path for autounattend.xml is required.").ConfigureAwait(false);
            return 1;
        }

        await registry.InitializeAsync().ConfigureAwait(false);

        WinhanceConfigFile? config = null;
        if (!string.IsNullOrWhiteSpace(request.ConfigPath))
        {
            if (!files.FileExists(request.ConfigPath))
            {
                await error.WriteLineAsync($"Config file not found: {request.ConfigPath}").ConfigureAwait(false);
                return 1;
            }

            if (request.ConfigPath.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            {
                config = await ReadAnswerFileConfigAsync(request.ConfigPath, error).ConfigureAwait(false);
                if (config is null)
                    return 1;
            }
            else
            {
                config = await ReadConfigFileAsync(request.ConfigPath, error).ConfigureAwait(false);
                if (config is null)
                    return 1;
            }
        }

        WinhanceConfigFile? overlayConfig = null;
        IReadOnlyList<SettingChoice>? flatOverlayChoices = null;
        if (!string.IsNullOrWhiteSpace(request.AutounattendConfigPath))
        {
            if (!files.FileExists(request.AutounattendConfigPath))
            {
                await error.WriteLineAsync($"Autounattend config file not found: {request.AutounattendConfigPath}").ConfigureAwait(false);
                return 1;
            }

            if (request.AutounattendConfigPath.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            {
                overlayConfig = await ReadAnswerFileConfigAsync(request.AutounattendConfigPath, error).ConfigureAwait(false);
                if (overlayConfig is null)
                    return 1;
            }
            else
            {
                var (loadedConfig, loadedFlat, ok) = await ReadAutounattendOverlayAsync(request.AutounattendConfigPath, error, ct).ConfigureAwait(false);
                if (!ok)
                    return 1;
                overlayConfig = loadedConfig;
                flatOverlayChoices = loadedFlat;
            }
        }

        int? targetBuild = request.TargetBuild ?? overlayConfig?.TargetBuild ?? config?.TargetBuild;
        var scope = targetBuild is { } build
            ? new CatalogScope(
                IncludeOtherOsVersions: false,
                IncludeOtherHardware: true,
                IncludeAnswerFileOnly: true,
                TargetBuild: WindowsReleases.TargetOf(build))
            : new CatalogScope(
                IncludeOtherOsVersions: true,
                IncludeOtherHardware: true,
                IncludeAnswerFileOnly: true);

        var byFeature = registry.GetAll(scope);
        var set = config is not null ? ConfigFileMapper.FromFile(config, byFeature) : SelectionSet.Empty;

        if (overlayConfig is not null)
        {
            var overlaySet = ConfigFileMapper.FromFile(overlayConfig, byFeature);
            set = config is null ? overlaySet : MergeSelectionSets(set, overlaySet);
        }

        if (flatOverlayChoices is not null)
        {
            foreach (var choice in flatOverlayChoices)
                set = ReplaceChoice(set, choice.SettingId, choice.Value);
        }

        foreach (var entry in request.SettingOverrides ?? [])
        {
            if (!TryApplySettingOverride(set, entry, out var updated, out var overrideError))
            {
                await error.WriteLineAsync(overrideError).ConfigureAwait(false);
                return 1;
            }

            set = updated;
        }

        var (withSystemScripts, systemOk, systemError) =
            await AppendUserScriptsAsync(set, SystemUserScriptSettingId, request.SystemScripts, ct).ConfigureAwait(false);
        if (!systemOk)
        {
            await error.WriteLineAsync(systemError).ConfigureAwait(false);
            return 1;
        }

        var (withAllScripts, userOk, userError) =
            await AppendUserScriptsAsync(withSystemScripts, UserUserScriptSettingId, request.UserScripts, ct).ConfigureAwait(false);
        if (!userOk)
        {
            await error.WriteLineAsync(userError).ConfigureAwait(false);
            return 1;
        }

        set = (await fileStore.LoadAsync(withAllScripts).ConfigureAwait(false)).WithOnlySelectedPicture();

        var fullOutput = Path.GetFullPath(request.OutputPath);
        if (Path.GetDirectoryName(fullOutput) is { Length: > 0 } outputDir)
            files.CreateDirectory(outputDir);

        if (request.Validate)
        {
            string tempPath = request.OutputPath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                await autounattendWriter.WriteAsync(set, scope, tempPath).ConfigureAwait(false);

                var report = await validator.ValidateAsync(tempPath, ct).ConfigureAwait(false);
                bool hasErrors = false;
                foreach (var finding in report.Findings)
                {
                    string line = $"[{finding.Severity}] {finding.Rule} ({finding.Location}): {finding.Detail}";
                    if (finding.Severity == AnswerFileSeverity.Error)
                    {
                        hasErrors = true;
                        await error.WriteLineAsync(line).ConfigureAwait(false);
                    }
                    else
                    {
                        await output.WriteLineAsync(line).ConfigureAwait(false);
                    }
                }

                if (hasErrors)
                    return 1;

                if (files.FileExists(request.OutputPath))
                    files.SetFileAttributes(request.OutputPath, FileAttributes.Normal);
                files.MoveFileReplacing(tempPath, request.OutputPath);
            }
            finally
            {
                if (files.FileExists(tempPath))
                    files.DeleteFile(tempPath);
            }
        }
        else
        {
            await autounattendWriter.WriteAsync(set, scope, request.OutputPath).ConfigureAwait(false);
        }

        await output.WriteLineAsync($"Generated autounattend.xml: {request.OutputPath}").ConfigureAwait(false);
        return 0;
    }

    public async Task<int> ApplyConfigAsync(
        string configPath,
        TextWriter output,
        TextWriter error,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(configPath) || !files.FileExists(configPath))
        {
            await error.WriteLineAsync($"Config file not found: {configPath}").ConfigureAwait(false);
            return 1;
        }

        var config = await ReadConfigFileAsync(configPath, error).ConfigureAwait(false);
        if (config is null)
            return 1;

        await registry.InitializeAsync().ConfigureAwait(false);

        // Non-interactive: confirm gated settings without opting into the "also apply recommended" pass.
        static Task<(bool confirmed, bool checkboxResult)> ConfirmAsync(string settingId, object? value) =>
            Task.FromResult((true, false));

        bool allSucceeded = true;
        int sectionsApplied = 0;
        IReadOnlyList<string> notApplied;

        var importScope = configImportState.Begin();
        configImportState.SourceName = Path.GetFileName(configPath);
        try
        {
            using (processRestartManager.CoalesceBroadcasts())
            {
                foreach (var (group, feature, section, items) in config.SettingSections())
                {
                    ct.ThrowIfCancellationRequested();
                    if (section is null || items.Count == 0)
                        continue;

                    var sectionToApply = section.Items is null || section.Items.Count != items.Count
                        ? new ConfigSection { IsIncluded = section.IsIncluded, Items = items }
                        : section;

                    bool sectionOk = await applicationBridge
                        .ApplyConfigurationSectionAsync(sectionToApply, $"{group}.{feature}", ConfirmAsync)
                        .ConfigureAwait(false);
                    sectionsApplied++;
                    if (!sectionOk)
                    {
                        allSucceeded = false;
                        await error.WriteLineAsync($"Failed to apply one or more settings in {group}.{feature}.").ConfigureAwait(false);
                    }
                }
            }
        }
        finally
        {
            notApplied = configImportState.TakeNotApplied();
            importScope.Dispose();
        }

        foreach (var item in notApplied)
            await output.WriteLineAsync($"Not applied: {item}").ConfigureAwait(false);

        if (sectionsApplied > 0)
        {
            uiManagement.BroadcastRegionalSettingChange();
            if (processRestartManager is ProcessRestartManager restartManager)
                await restartManager.LastBroadcastTask.ConfigureAwait(false);
        }

        if (sectionsApplied > 0 || pendingRestartService.IsPending)
        {
            if (uiManagement.IsProcessRunning("explorer"))
            {
                var restartResult = await explorerRestartService.RestartAsync().ConfigureAwait(false);
                if (restartResult?.Success == true)
                {
                    await output.WriteLineAsync("Restarted Explorer.").ConfigureAwait(false);
                }
                else
                {
                    await output.WriteLineAsync(
                        $"Warning: Explorer restart did not complete ({restartResult?.ErrorMessage ?? "unknown error"}); restart Explorer or sign out for shell changes to take effect.")
                        .ConfigureAwait(false);
                }
            }
            else
            {
                await output.WriteLineAsync(
                    "Explorer is not running; skipped Explorer restart. Shell changes will take effect when Explorer starts.")
                    .ConfigureAwait(false);
            }
        }

        if (config.WindowsApps?.Items is { Count: > 0 } windowsAppItems)
        {
            var selectedIds = windowsAppItems
                .Where(item => item is not null && item.IsSelected != false && !string.IsNullOrEmpty(item.Id))
                .Select(item => item.Id!)
                .ToList();

            var toRemove = new List<ItemDefinition>();
            foreach (var appId in selectedIds)
            {
                ct.ThrowIfCancellationRequested();
                var app = await windowsAppsService.GetAppByIdAsync(appId).ConfigureAwait(false);
                if (app is not null)
                    toRemove.Add(app);
                else
                    log.Log(LogLevel.Warning, $"Windows app '{appId}' from config was not found in catalog");
            }

            if (toRemove.Count > 0)
            {
                var removalResult = await windowsAppUninstallService
                    .UninstallAppsInParallelAsync(toRemove, saveRemovalScripts: true)
                    .ConfigureAwait(false);
                if (!removalResult.Success)
                {
                    allSucceeded = false;
                    await error.WriteLineAsync($"Failed to remove Windows apps: {removalResult.ErrorMessage}").ConfigureAwait(false);
                }
                else
                {
                    await output.WriteLineAsync($"Removed {toRemove.Count} Windows app(s).").ConfigureAwait(false);
                }
            }
        }

        if (config.ExternalApps?.Items is { Count: > 0 } externalAppItems)
        {
            var selectedIds = externalAppItems
                .Where(item => item is not null && item.IsSelected != false && !string.IsNullOrEmpty(item.Id))
                .Select(item => item.Id!)
                .ToList();

            if (selectedIds.Count > 0)
            {
                var catalog = (await externalAppsService.GetAppsAsync().ConfigureAwait(false)).ToList();

                if (config.AppInstallOptions is { } carriedInstallOptions)
                    installOptionsService.BeginSession(carriedInstallOptions);

                try
                {
                    int installedCount = 0;
                    foreach (var appId in selectedIds)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (WinhancePackageIdentity.IsSelf(appId))
                        {
                            await output.WriteLineAsync($"Skipping self-installation for '{appId}'.").ConfigureAwait(false);
                            continue;
                        }

                        var app = catalog.FirstOrDefault(item => string.Equals(item.Id, appId, StringComparison.Ordinal))
                            ?? PackageSearchItem.FromId(appId);
                        if (app is null)
                        {
                            allSucceeded = false;
                            await error.WriteLineAsync($"External app '{appId}' was not found in catalog.").ConfigureAwait(false);
                            continue;
                        }

                        if (WinhancePackageIdentity.IsSelf(app))
                        {
                            await output.WriteLineAsync($"Skipping self-installation for '{app.Name}' ({app.Id}).").ConfigureAwait(false);
                            continue;
                        }

                        var installResult = await appInstallationService
                            .InstallAppAsync(app, shouldRemoveFromBloatScript: false)
                            .ConfigureAwait(false);
                        if (!installResult.Success)
                        {
                            allSucceeded = false;
                            await error.WriteLineAsync($"Failed to install '{app.Name}': {installResult.ErrorMessage}").ConfigureAwait(false);
                        }
                        else
                        {
                            installedCount++;
                        }
                    }

                    if (installedCount > 0)
                        await output.WriteLineAsync($"Installed {installedCount} external app(s).").ConfigureAwait(false);
                }
                finally
                {
                    if (config.AppInstallOptions is not null)
                        installOptionsService.EndSession();
                }
            }
        }

        await output.WriteLineAsync($"Applied config '{configPath}' ({sectionsApplied} setting section(s)).").ConfigureAwait(false);
        return allSucceeded ? 0 : 1;
    }

    private async Task<WinhanceConfigFile?> ReadAnswerFileConfigAsync(string xmlPath, TextWriter error)
    {
        var answerFile = await autounattendReader.ReadAsync(xmlPath).ConfigureAwait(false);
        if (answerFile?.Config is null)
        {
            await error.WriteLineAsync($"Could not read embedded Winhance configuration from '{xmlPath}'.").ConfigureAwait(false);
            return null;
        }

        return answerFile.Config;
    }

    private async Task<WinhanceConfigFile?> ReadConfigFileAsync(string configPath, TextWriter error)
    {
        try
        {
            string json = await files.ReadAllTextAsync(configPath).ConfigureAwait(false);
            return await DeserializeConfigFileAsync(json, configPath, error).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await error.WriteLineAsync($"Could not read config file '{configPath}': {ex.Message}").ConfigureAwait(false);
            return null;
        }
    }

    private async Task<WinhanceConfigFile?> DeserializeConfigFileAsync(string json, string configPath, TextWriter error)
    {
        var config = JsonSerializer.Deserialize<WinhanceConfigFile>(json, ConfigFileConstants.JsonOptions);
        if (config is null)
        {
            await error.WriteLineAsync($"Config file '{configPath}' is empty or invalid.").ConfigureAwait(false);
            return null;
        }

        if (!string.Equals(config.Version, "2.0", StringComparison.Ordinal))
        {
            string versionText = string.IsNullOrWhiteSpace(config.Version) ? "unknown" : config.Version;
            await error.WriteLineAsync(
                $"Unsupported configuration file version ({versionText}) in '{configPath}'. Expected version 2.0.")
                .ConfigureAwait(false);
            return null;
        }

        migration.MigrateConfig(config);
        return config;
    }

    private async Task<(WinhanceConfigFile? Config, IReadOnlyList<SettingChoice>? FlatChoices, bool Success)> ReadAutounattendOverlayAsync(
        string path,
        TextWriter error,
        CancellationToken ct)
    {
        try
        {
            string json = await files.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                await error.WriteLineAsync($"Autounattend config '{path}' must be a JSON object or .xml file.").ConfigureAwait(false);
                return (null, null, false);
            }

            if (HasWinhanceConfigEnvelope(document.RootElement))
            {
                var config = await DeserializeConfigFileAsync(json, path, error).ConfigureAwait(false);
                return (config, null, config is not null);
            }

            var choices = new List<SettingChoice>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                string rawId = property.Name;
                string id = SettingIdAliases.Normalize(rawId);
                var setting = SettingCatalog.Find(id);
                if (setting is null)
                {
                    await error.WriteLineAsync($"Unknown setting ID '{rawId}' in '{path}'.").ConfigureAwait(false);
                    return (null, null, false);
                }

                if (!TryParseFlatJsonValue(setting, property.Value, out var choiceValue, out var valueError))
                {
                    await error.WriteLineAsync($"{valueError} (in '{path}').").ConfigureAwait(false);
                    return (null, null, false);
                }

                choices.Add(new SettingChoice(id, choiceValue!));
            }

            return (null, choices, true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await error.WriteLineAsync($"Could not read autounattend config '{path}': {ex.Message}").ConfigureAwait(false);
            return (null, null, false);
        }
    }

    private static bool HasWinhanceConfigEnvelope(JsonElement root)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (ConfigEnvelopeProperties.Contains(property.Name))
                return true;
        }

        return false;
    }

    private static SelectionSet MergeSelectionSets(SelectionSet baseSet, SelectionSet overlaySet)
    {
        var merged = baseSet;
        foreach (var choice in overlaySet.Settings)
            merged = ReplaceChoice(merged, choice.SettingId, choice.Value);

        if (overlaySet.Files.Count > 0)
        {
            var overlayFileIds = overlaySet.Files
                .Select(file => SettingIdAliases.Normalize(file.SettingId))
                .ToHashSet(StringComparer.Ordinal);
            var mergedFiles = merged.Files
                .Where(file => !overlayFileIds.Contains(SettingIdAliases.Normalize(file.SettingId)))
                .Concat(overlaySet.Files)
                .ToList();
            merged = merged with { Files = mergedFiles };
        }

        return merged;
    }

    private static bool TryParseFlatJsonValue(
        Setting setting,
        JsonElement element,
        out ChoiceValue? value,
        out string errorMessage)
    {
        value = null;
        errorMessage = string.Empty;

        switch (setting.Control)
        {
            case ControlKind.Toggle:
            case ControlKind.Action:
                if (!TryParseJsonBool(element, out bool on))
                {
                    errorMessage = $"Invalid boolean value '{element.GetRawText()}' for '{setting.Id}'. Use true/false or on/off.";
                    return false;
                }
                value = new ChoiceValue.Toggle(on);
                return true;

            case ControlKind.CheckBox:
                if (!TryParseJsonBool(element, out bool isChecked))
                {
                    errorMessage = $"Invalid boolean value '{element.GetRawText()}' for '{setting.Id}'. Use true/false or on/off.";
                    return false;
                }
                value = new ChoiceValue.CheckBox(isChecked);
                return true;

            case ControlKind.Selection:
                if (!TryParseJsonInt(element, out int index) || index < 0 || index >= setting.States.Count)
                {
                    errorMessage = $"Invalid option index '{element.GetRawText()}' for '{setting.Id}'. Expected 0..{setting.States.Count - 1}.";
                    return false;
                }
                value = new ChoiceValue.Option(index);
                return true;

            case ControlKind.KeyedSelection:
                if (element.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(element.GetString()))
                {
                    errorMessage = $"Value for '{setting.Id}' must be a non-empty string.";
                    return false;
                }
                string keyedText = element.GetString()!;
                value = new ChoiceValue.Keyed(keyedText, keyedText);
                return true;

            case ControlKind.TextBox:
                if (element.ValueKind == JsonValueKind.String)
                {
                    value = new ChoiceValue.Text(element.GetString()!);
                    return true;
                }
                if (element.ValueKind == JsonValueKind.Number)
                {
                    value = new ChoiceValue.Text(element.GetRawText());
                    return true;
                }
                errorMessage = $"Invalid text value '{element.GetRawText()}' for '{setting.Id}'.";
                return false;

            case ControlKind.Slider:
                if (!TryParseJsonInt(element, out int number))
                {
                    errorMessage = $"Invalid integer value '{element.GetRawText()}' for '{setting.Id}'.";
                    return false;
                }
                value = new ChoiceValue.Number(number);
                return true;

            case ControlKind.CheckList:
                if (element.ValueKind == JsonValueKind.Array)
                {
                    var keys = new List<string>();
                    foreach (var item in element.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.String)
                        {
                            errorMessage = $"Invalid checklist value for '{setting.Id}'. Expected an array of strings.";
                            return false;
                        }
                        string entry = item.GetString()!.Trim();
                        if (entry.Length > 0)
                            keys.Add(entry);
                    }
                    value = new ChoiceValue.Keys(keys);
                    return true;
                }
                if (element.ValueKind == JsonValueKind.String)
                {
                    var keys = element.GetString()!
                        .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .ToList();
                    value = new ChoiceValue.Keys(keys);
                    return true;
                }
                errorMessage = $"Invalid checklist value '{element.GetRawText()}' for '{setting.Id}'. Expected an array of strings or comma-separated string.";
                return false;

            case ControlKind.List:
                if (element.ValueKind != JsonValueKind.Array)
                {
                    errorMessage = $"Invalid list value '{element.GetRawText()}' for '{setting.Id}'. Expected an array of objects.";
                    return false;
                }
                var rows = new List<ChoiceValue.ListRow>();
                foreach (var item in element.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        errorMessage = $"Invalid list row in '{setting.Id}'. Expected an object.";
                        return false;
                    }

                    var rowValues = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (var field in item.EnumerateObject())
                    {
                        switch (field.Value.ValueKind)
                        {
                            case JsonValueKind.String:
                                rowValues[field.Name] = field.Value.GetString()!;
                                break;
                            case JsonValueKind.True:
                                rowValues[field.Name] = "true";
                                break;
                            case JsonValueKind.False:
                                rowValues[field.Name] = "false";
                                break;
                            case JsonValueKind.Number:
                                rowValues[field.Name] = field.Value.GetRawText();
                                break;
                            default:
                                errorMessage = $"Invalid field '{field.Name}' in '{setting.Id}'. Expected a string, boolean, or number.";
                                return false;
                        }
                    }
                    rows.Add(new ChoiceValue.ListRow(rowValues));
                }

                bool savePasswords = setting.List?.Fields.Any(field =>
                    field.Kind == FieldKind.Password
                    && rows.Any(row => row.Values.TryGetValue(field.Key, out var secret) && secret.Length > 0)) ?? false;
                value = new ChoiceValue.List(rows, savePasswords);
                return true;

            default:
                errorMessage = $"Setting '{setting.Id}' ({setting.Control}) does not support flat JSON overrides.";
                return false;
        }
    }

    private static bool TryParseJsonBool(JsonElement element, out bool result)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.True:
                result = true;
                return true;
            case JsonValueKind.False:
                result = false;
                return true;
            case JsonValueKind.String:
                return TryParseBool(element.GetString()!, out result);
            case JsonValueKind.Number:
                return TryParseBool(element.GetRawText(), out result);
            default:
                result = false;
                return false;
        }
    }

    private static bool TryParseJsonInt(JsonElement element, out int result)
    {
        if (element.ValueKind == JsonValueKind.Number)
            return element.TryGetInt32(out result);

        if (element.ValueKind == JsonValueKind.String)
            return int.TryParse(element.GetString()!.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);

        result = 0;
        return false;
    }

    private static bool TryApplySettingOverride(
        SelectionSet set,
        string entry,
        out SelectionSet updated,
        out string errorMessage)
    {
        updated = set;
        errorMessage = string.Empty;

        int eq = entry.IndexOf('=');
        if (eq <= 0)
        {
            errorMessage = $"Invalid --set override '{entry}'. Expected 'setting-id=value'.";
            return false;
        }

        string rawId = entry[..eq].Trim();
        string rawValue = entry[(eq + 1)..];
        string id = SettingIdAliases.Normalize(rawId);

        var setting = SettingCatalog.Find(id);
        if (setting is null)
        {
            errorMessage = $"Unknown setting ID '{rawId}'.";
            return false;
        }

        if (!TryParseChoiceValue(setting, rawValue, out var choiceValue, out errorMessage))
            return false;

        updated = ReplaceChoice(set, id, choiceValue!);
        return true;
    }

    private static bool TryParseChoiceValue(
        Setting setting,
        string rawValue,
        out ChoiceValue? value,
        out string errorMessage)
    {
        value = null;
        errorMessage = string.Empty;

        switch (setting.Control)
        {
            case ControlKind.Toggle:
            case ControlKind.Action:
                if (!TryParseBool(rawValue, out bool on))
                {
                    errorMessage = $"Invalid boolean value '{rawValue}' for '{setting.Id}'. Use true/false or on/off.";
                    return false;
                }
                value = new ChoiceValue.Toggle(on);
                return true;

            case ControlKind.CheckBox:
                if (!TryParseBool(rawValue, out bool isChecked))
                {
                    errorMessage = $"Invalid boolean value '{rawValue}' for '{setting.Id}'. Use true/false or on/off.";
                    return false;
                }
                value = new ChoiceValue.CheckBox(isChecked);
                return true;

            case ControlKind.Selection:
                if (!int.TryParse(rawValue.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                    || index < 0 || index >= setting.States.Count)
                {
                    errorMessage = $"Invalid option index '{rawValue}' for '{setting.Id}'. Expected 0..{setting.States.Count - 1}.";
                    return false;
                }
                value = new ChoiceValue.Option(index);
                return true;

            case ControlKind.KeyedSelection:
                if (string.IsNullOrWhiteSpace(rawValue))
                {
                    errorMessage = $"Value for '{setting.Id}' cannot be empty.";
                    return false;
                }
                value = new ChoiceValue.Keyed(rawValue, rawValue);
                return true;

            case ControlKind.TextBox:
                value = new ChoiceValue.Text(rawValue);
                return true;

            case ControlKind.Slider:
                if (!int.TryParse(rawValue.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                {
                    errorMessage = $"Invalid integer value '{rawValue}' for '{setting.Id}'.";
                    return false;
                }
                value = new ChoiceValue.Number(number);
                return true;

            case ControlKind.CheckList:
                var keys = rawValue
                    .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .ToList();
                value = new ChoiceValue.Keys(keys);
                return true;

            default:
                errorMessage = $"Setting '{setting.Id}' ({setting.Control}) does not support --set overrides.";
                return false;
        }
    }

    private static bool TryParseBool(string rawValue, out bool result)
    {
        switch (rawValue.Trim().ToLowerInvariant())
        {
            case "true":
            case "on":
            case "1":
                result = true;
                return true;
            case "false":
            case "off":
            case "0":
                result = false;
                return true;
            default:
                result = false;
                return false;
        }
    }

    private async Task<(SelectionSet Set, bool Success, string Error)> AppendUserScriptsAsync(
        SelectionSet set,
        string settingId,
        IReadOnlyList<string>? scriptPaths,
        CancellationToken ct)
    {
        if (scriptPaths is null || scriptPaths.Count == 0)
            return (set, true, string.Empty);

        var existing = set.Value(settingId) as ChoiceValue.List;
        var rows = existing?.Rows.ToList() ?? [];
        bool savePasswords = existing?.SavePasswords ?? false;

        foreach (var path in scriptPaths)
        {
            ct.ThrowIfCancellationRequested();
            if (!files.FileExists(path))
                return (set, false, $"Script file not found: {path}");

            string ext = Path.GetExtension(path);
            int typeIndex = Array.FindIndex(
                UserScriptFiles.Extensions,
                supported => string.Equals(supported, ext, StringComparison.OrdinalIgnoreCase));
            if (typeIndex < 0)
                return (set, false, $"Unsupported script extension '{ext}' for '{path}'. Supported: {string.Join(", ", UserScriptFiles.Extensions)}.");

            string content = await files.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            rows.Add(new ChoiceValue.ListRow(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["type"] = typeIndex.ToString(CultureInfo.InvariantCulture),
                ["script"] = content,
            }));
        }

        return (ReplaceChoice(set, settingId, new ChoiceValue.List(rows, savePasswords)), true, string.Empty);
    }

    private static SelectionSet ReplaceChoice(SelectionSet set, string settingId, ChoiceValue value)
    {
        string normalized = SettingIdAliases.Normalize(settingId);
        var updated = set.Settings
            .Where(choice => SettingIdAliases.Normalize(choice.SettingId) != normalized)
            .Append(new SettingChoice(normalized, value))
            .ToList();
        return set with { Settings = updated };
    }
}
