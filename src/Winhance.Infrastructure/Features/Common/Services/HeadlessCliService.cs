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
using Winhance.Core.Features.WimUtil.Interfaces;
using Winhance.Core.Features.WimUtil.Models;
using Winhance.Infrastructure.Features.Autounattend.Helpers;

namespace Winhance.Infrastructure.Features.Common.Services;

internal sealed class HeadlessCliService(
    ICatalogSettingsRegistry registry,
    IConfigMigrationService migration,
    IFileSystemService files,
    IAutounattendReader autounattendReader,
    IAutounattendWriter autounattendWriter,
    IAnswerFileValidator validator,
    IConfigImportState configImportState,
    IConfigurationApplicationBridgeService applicationBridge,
    IWindowsAppsService windowsAppsService,
    IWindowsAppUninstallService windowsAppUninstallService,
    IExternalAppsService externalAppsService,
    IAppInstallationService appInstallationService,
    ILogService log) : IHeadlessCliService
{
    private const string SystemUserScriptSettingId = "autounattend-user-script-system";
    private const string UserUserScriptSettingId = "autounattend-user-script-user";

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
                var answerFile = await autounattendReader.ReadAsync(request.ConfigPath).ConfigureAwait(false);
                if (answerFile?.Config is null)
                {
                    await error.WriteLineAsync($"Could not read embedded Winhance configuration from '{request.ConfigPath}'.").ConfigureAwait(false);
                    return 1;
                }

                config = answerFile.Config;
            }
            else
            {
                config = await ReadConfigFileAsync(request.ConfigPath, error).ConfigureAwait(false);
                if (config is null)
                    return 1;
            }
        }

        int? targetBuild = request.TargetBuild ?? config?.TargetBuild;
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

        set = withAllScripts;

        var fullOutput = Path.GetFullPath(request.OutputPath);
        if (Path.GetDirectoryName(fullOutput) is { Length: > 0 } outputDir)
            files.CreateDirectory(outputDir);

        await autounattendWriter.WriteAsync(set, scope, request.OutputPath).ConfigureAwait(false);

        if (request.Validate)
        {
            var report = await validator.ValidateAsync(request.OutputPath, ct).ConfigureAwait(false);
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

        using var _ = configImportState.Begin();
        // Non-interactive: confirm gated settings without opting into the "also apply recommended" pass.
        static Task<(bool confirmed, bool checkboxResult)> ConfirmAsync(string settingId, object? value) =>
            Task.FromResult((true, false));

        bool allSucceeded = true;
        int sectionsApplied = 0;

        foreach (var (group, feature, section, _) in config.SettingSections())
        {
            ct.ThrowIfCancellationRequested();
            if (!section.IsIncluded || section.Items.Count == 0)
                continue;

            bool sectionOk = await applicationBridge
                .ApplyConfigurationSectionAsync(section, $"{group}.{feature}", ConfirmAsync)
                .ConfigureAwait(false);
            sectionsApplied++;
            if (!sectionOk)
            {
                allSucceeded = false;
                await error.WriteLineAsync($"Failed to apply one or more settings in {group}.{feature}.").ConfigureAwait(false);
            }
        }

        if (config.WindowsApps.IsIncluded && config.WindowsApps.Items.Count > 0)
        {
            var selectedIds = config.WindowsApps.Items
                .Where(item => item.IsSelected == true && !string.IsNullOrEmpty(item.Id))
                .Select(item => item.Id)
                .ToList();

            var toRemove = new List<ItemDefinition>();
            foreach (var appId in selectedIds)
            {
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

        if (config.ExternalApps.IsIncluded && config.ExternalApps.Items.Count > 0)
        {
            var catalog = (await externalAppsService.GetAppsAsync().ConfigureAwait(false)).ToList();
            var selectedIds = config.ExternalApps.Items
                .Where(item => item.IsSelected == true && !string.IsNullOrEmpty(item.Id))
                .Select(item => item.Id)
                .ToList();

            int installedCount = 0;
            foreach (var appId in selectedIds)
            {
                ct.ThrowIfCancellationRequested();
                var app = catalog.FirstOrDefault(item => string.Equals(item.Id, appId, StringComparison.Ordinal))
                    ?? PackageSearchItem.FromId(appId);
                if (app is null)
                {
                    allSucceeded = false;
                    await error.WriteLineAsync($"External app '{appId}' was not found in catalog.").ConfigureAwait(false);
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

        await output.WriteLineAsync($"Applied config '{configPath}' ({sectionsApplied} setting section(s)).").ConfigureAwait(false);
        return allSucceeded ? 0 : 1;
    }

    private async Task<WinhanceConfigFile?> ReadConfigFileAsync(string configPath, TextWriter error)
    {
        try
        {
            string json = await files.ReadAllTextAsync(configPath).ConfigureAwait(false);
            var config = JsonSerializer.Deserialize<WinhanceConfigFile>(json, ConfigFileConstants.JsonOptions);
            if (config is null)
            {
                await error.WriteLineAsync($"Config file '{configPath}' is empty or invalid.").ConfigureAwait(false);
                return null;
            }

            migration.MigrateConfig(config);
            return config;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await error.WriteLineAsync($"Could not read config file '{configPath}': {ex.Message}").ConfigureAwait(false);
            return null;
        }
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
