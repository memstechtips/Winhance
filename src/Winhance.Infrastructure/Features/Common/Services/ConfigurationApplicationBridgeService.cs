using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.Common.Selections;

namespace Winhance.Infrastructure.Features.Common.Services;

internal class ConfigurationApplicationBridgeService : IConfigurationApplicationBridgeService
{
    private readonly ISettingApplicationService _settingApplicationService;
    private readonly ICatalogSettingsRegistry _catalogSettingsRegistry;
    private readonly ILogService _logService;
    private readonly IConfigImportState _configImportState;
    private readonly IFileStore _fileStore;

    public ConfigurationApplicationBridgeService(
        ISettingApplicationService settingApplicationService,
        ICatalogSettingsRegistry catalogSettingsRegistry,
        ILogService logService,
        IConfigImportState configImportState,
        IFileStore fileStore)
    {
        _settingApplicationService = settingApplicationService;
        _catalogSettingsRegistry = catalogSettingsRegistry;
        _logService = logService;
        _configImportState = configImportState;
        _fileStore = fileStore;
    }

    public async Task<bool> ApplyConfigurationSectionAsync(
        ConfigSection section,
        string sectionName,
        Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>? confirmationHandler = null)
    {
        if (section?.Items == null || !section.Items.Any())
        {
            _logService.Log(LogLevel.Warning, $"Section '{sectionName}' is empty or null");
            return false;
        }

        _logService.Log(LogLevel.Info, $"Applying {section.Items.Count} settings from {sectionName} section");

        // Individual powercfg items in the file make the import the source of truth for power values, so the
        // power-plan activation skips its recommended re-apply, which would race these items in the same wave.
        // The flag lives on the import's Begin() scope and ends with it, so this only ever sets it (other
        // sections run in parallel).
        if (section.Items.Any(i =>
                !string.IsNullOrEmpty(i.Id) &&
                i.Id != "power-plan-selection" &&
                i.PowerSettings != null))
        {
            _configImportState.ImportSuppliesPowerValues = true;
        }

        var waves = BuildDependencyWaves(section.Items);
        _logService.Log(LogLevel.Info, $"Organized {section.Items.Count} settings into {waves.Count} parallel wave(s)");

        var materialized = await MaterializeCarriedFilesAsync(waves.SelectMany(wave => wave).ToList())
            .ConfigureAwait(false);

        int appliedCount = 0;
        int skippedOsCount = 0;
        int failCount = 0;

        foreach (var wave in waves)
        {
            var tasks = wave.Select(tuple =>
                ApplySettingItemAsync(tuple.item, tuple.setting, materialized, confirmationHandler));
            var results = await Task.WhenAll(tasks).ConfigureAwait(false);

            foreach (var result in results)
            {
                switch (result.status)
                {
                    case ApplyStatus.Applied:
                        appliedCount++;
                        break;
                    case ApplyStatus.SkippedOsIncompatible:
                        skippedOsCount++;
                        break;
                    case ApplyStatus.Failed:
                        failCount++;
                        break;
                }
            }

            _logService.Log(LogLevel.Debug, $"Wave completed: {results.Count(r => r.status == ApplyStatus.Applied)}/{wave.Count} applied");
        }

        if (skippedOsCount > 0)
        {
            _logService.Log(LogLevel.Info,
                $"Section '{sectionName}': {appliedCount} applied, {skippedOsCount} skipped (OS incompatible), {failCount} failed");
        }
        else
        {
            _logService.Log(LogLevel.Info,
                $"Section '{sectionName}': {appliedCount} applied, {failCount} failed");
        }

        return failCount == 0;
    }

    private async Task<IReadOnlyDictionary<string, ChoiceValue>> MaterializeCarriedFilesAsync(
        IReadOnlyList<(ConfigurationItem item, Setting setting)> pairs)
    {
        // A config can list one id twice with a file each, which would write the same destination twice and
        // land two choices under one id.
        var carrying = pairs
            .Where(pair => pair.item.File is { Base64.Length: > 0 })
            .GroupBy(pair => pair.item.Id!, StringComparer.Ordinal)
            .Select(group => group.Last())
            .ToList();
        if (carrying.Count == 0)
            return new Dictionary<string, ChoiceValue>(StringComparer.Ordinal);

        var choices = new List<SettingChoice>();
        var files = new List<CarriedFile>();
        foreach (var (item, setting) in carrying)
        {
            if (ConfigFileMapper.DecodeValue(setting, item) is not { } value)
                continue;
            choices.Add(new SettingChoice(item.Id!, value));
            files.Add(new CarriedFile(item.Id!, item.File!.Destination, item.File.Base64));
        }

        var landed = await _fileStore
            .MaterializeAsync(SelectionSet.Empty with { Settings = choices, Files = files })
            .ConfigureAwait(false);

        return landed.Settings.ToDictionary(choice => choice.SettingId, choice => choice.Value, StringComparer.Ordinal);
    }

    private object ResolveSelectionValue(
        Setting setting, ConfigurationItem item, IReadOnlyDictionary<string, ChoiceValue> materialized)
    {
        switch (Decoded(setting, item, materialized))
        {
            case ChoiceValue.CustomValues c:
                return new Dictionary<string, object>(c.Values);
            case ChoiceValue.AcDcOption a:
                return (a.AcIndex, a.DcIndex);
            case ChoiceValue.Option o:
                return o.Index;
            case ChoiceValue.Keyed k:
                return k.Key;
            default:
                _logService.Log(LogLevel.Warning,
                    $"Config item '{item.Id}' is a selection but carries no resolvable value " +
                    "(no SelectedIndex, PowerSettings, or CustomStateValues); defaulting to option index 0. " +
                    "This usually means a stale toggle-era config entry for a setting that is now a selection.");
                return 0;
        }
    }

    // Decoding a carried file's item again would hand the apply the authoring PC's path.
    private static ChoiceValue? Decoded(
        Setting setting, ConfigurationItem item, IReadOnlyDictionary<string, ChoiceValue> materialized) =>
        item.Id is { Length: > 0 } id && materialized.TryGetValue(id, out var value)
            ? value
            : ConfigFileMapper.DecodeValue(setting, item);

    // Handed over in the file's system units; a round trip through display units would round 90 seconds to a minute.
    private static ChoiceValue? ResolveNumericRangeValue(Setting setting, ConfigurationItem item)
    {
        var value = ConfigFileMapper.DecodeValue(setting, item);
        return value is ChoiceValue.AcDcNumber or ChoiceValue.Number ? value : null;
    }

    private enum ApplyStatus
    {
        Applied,
        SkippedOsIncompatible,
        Failed
    }

    private List<List<(ConfigurationItem item, Setting setting)>> BuildDependencyWaves(IReadOnlyList<ConfigurationItem> items)
    {
        var waves = new List<List<(ConfigurationItem, Setting)>>();
        var processedIds = new HashSet<string>();
        var remainingItems = new List<(ConfigurationItem item, Setting setting)>();

        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.Id))
                continue;

            // Pair via the registry (alias-normalized + current-OS/hardware/existence scoped). A miss
            // drops silently.
            var setting = _catalogSettingsRegistry.GetById(item.Id);
            if (setting != null)
            {
                remainingItems.Add((item, setting));
            }
        }

        while (remainingItems.Count > 0)
        {
            var currentWave = new List<(ConfigurationItem, Setting)>();

            var remainingIds = remainingItems.Select(x => x.setting.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var (item, setting) in remainingItems.ToList())
            {
                var dependencies = GetWaveDependencyIds(setting);

                bool waitsForSystemLocale = setting.Id == "region-unicode-utf8"
                    && remainingIds.Contains("region-system-locale");
                bool canProcess = !waitsForSystemLocale && dependencies.All(depId => processedIds.Contains(depId));

                if (canProcess)
                {
                    currentWave.Add((item, setting));
                    processedIds.Add(item.Id);
                    remainingItems.Remove((item, setting));
                }
            }

            if (currentWave.Count == 0 && remainingItems.Count > 0)
            {
                var circularSettingIds = string.Join(", ", remainingItems.Select(x => x.setting.Id));
                _logService.Log(LogLevel.Warning, $"Circular dependency detected in settings: {circularSettingIds}. Processing anyway.");
                currentWave.AddRange(remainingItems);
                remainingItems.Clear();
            }

            if (currentWave.Count > 0)
            {
                waves.Add(currentWave);
            }
        }

        return waves;
    }

    private static List<string> GetWaveDependencyIds(Setting setting)
        => setting.States
            .SelectMany(st => st.Links)
            .Where(l => l.Kind == LinkKind.Requires)
            .Select(l => l.OtherId)
            .Distinct()
            .ToList();

    private async Task<(ApplyStatus status, string itemName)> ApplySettingItemAsync(
        ConfigurationItem item,
        Setting setting,
        IReadOnlyDictionary<string, ChoiceValue> materialized,
        Func<string, object?, Task<(bool confirmed, bool checkboxResult)>>? confirmationHandler)
    {
        try
        {
            if (string.IsNullOrEmpty(item.Id))
            {
                _logService.Log(LogLevel.Warning, $"Skipping item '{item.Name}' - no ID");
                return (ApplyStatus.Failed, item.Name);
            }

            if (setting == null)
            {
                _logService.Log(LogLevel.Debug, $"Setting '{item.Id}' skipped (not compatible with this Windows version)");
                return (ApplyStatus.SkippedOsIncompatible, item.Name);
            }

            bool isSelection = setting.Control is ControlKind.Selection or ControlKind.KeyedSelection;
            object? selectionValue = isSelection ? ResolveSelectionValue(setting, item, materialized) : null;
            bool isNoOpSelection = setting.Control == ControlKind.Selection
                && selectionValue is int idx
                && idx >= 0 && idx < setting.States.Count
                && setting.States[idx] is { Set.Count: 0, Effects.Count: 0 };
            bool requiresConfirmation = setting.Apply.RequiresConfirmation && !isNoOpSelection;
            bool isNumericRange = setting.Control == ControlKind.Slider;
            bool isAction = setting.Control == ControlKind.Action;
            bool isText = setting.Control == ControlKind.TextBox;

            bool checkboxResult = false;
            if (requiresConfirmation && confirmationHandler != null)
            {
                var value = isSelection
                    ? selectionValue!
                    : (object)(item.IsSelected ?? false);

                var (confirmed, checkbox) = await confirmationHandler(item.Id, value).ConfigureAwait(false);

                if (!confirmed)
                {
                    _logService.Log(LogLevel.Info, $"User skipped setting '{item.Id}' during config import");
                    return (ApplyStatus.Applied, item.Name);
                }

                checkboxResult = checkbox;
            }

            object? valueToApply = null;

            if (isSelection)
            {
                valueToApply = selectionValue;
            }
            else if (isNumericRange)
            {
                valueToApply = ResolveNumericRangeValue(setting, item);
            }
            else if (isText)
            {
                // An empty box is an answer (it clears the setting) and travels as ""; only a missing entry is null.
                valueToApply = (Decoded(setting, item, materialized) as ChoiceValue.Text)?.Value;
            }

            OperationResult result;
            if (isAction)
            {
                // Action settings only apply when explicitly selected. An unselected Action has
                // no "reverse" semantic — falling through with Enable=false would write
                // DisabledValue (delete the keys the action set), which is destructive.
                if (!(item.IsSelected ?? false))
                {
                    _logService.Log(LogLevel.Debug, $"Skipping unselected Action setting: {item.Name}");
                    return (ApplyStatus.Applied, item.Name);
                }

                // Enable=true matches the runtime button-click flow (RunActionAsync).
                result = await _settingApplicationService.ApplySettingAsync(new ApplySettingRequest
                {
                    SettingId = item.Id,
                    Enable = true,
                    CheckboxResult = checkboxResult,
                    SkipValuePrerequisites = true
                }).ConfigureAwait(false);
            }
            else
            {
                result = await _settingApplicationService.ApplySettingAsync(new ApplySettingRequest
                {
                    SettingId = item.Id,
                    Enable = item.IsSelected ?? false,
                    Value = valueToApply,
                    CheckboxResult = checkboxResult,
                    SkipValuePrerequisites = true
                }).ConfigureAwait(false);
            }

            if (!result.Success)
            {
                _logService.Log(LogLevel.Warning, $"Setting '{item.Name}' was not applied: {result.ErrorMessage}");
                return (ApplyStatus.Failed, item.Name);
            }

            _logService.Log(LogLevel.Debug, $"Applied setting: {item.Name}");
            return (ApplyStatus.Applied, item.Name);
        }
        catch (Exception ex)
        {
            _logService.Log(LogLevel.Error, $"Failed to apply setting '{item.Name}': {ex.Message}");
            return (ApplyStatus.Failed, item.Name);
        }
    }

}
