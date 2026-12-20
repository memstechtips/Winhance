using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;

namespace Winhance.Infrastructure.Features.Common.Services;

internal class ConfigMigrationService : IConfigMigrationService
{
    private readonly ILogService _logService;

    private readonly Dictionary<string, Action<ConfigurationItem>> _migrations;

    // Taken from the card itself so the two cannot drift; the order IS the old index order.
    private static readonly IReadOnlyList<string> ShortDateKeys =
        SettingCatalog.Find("region-short-date")?.Options?.Keys ?? [];

    // The three "DoH" DNS options became their plain servers, each encrypted with the template Windows knows for it.
    private static readonly Dictionary<int, (string Preferred, string Alternate)> DnsDohOptions = new()
    {
        [7] = ("1.1.1.1", "1.0.0.1"),
        [8] = ("8.8.8.8", "8.8.4.4"),
        [9] = ("9.9.9.9", "149.112.112.112"),
    };

    public ConfigMigrationService(ILogService logService)
    {
        _logService = logService;

        _migrations = new Dictionary<string, Action<ConfigurationItem>>
        {
            ["taskbar-transparent"] = item => MigrateToggleToSelection(item, whenTrue: 1, whenFalse: 0),
            ["explorer-customization-shortcut-suffix"] = item => MigrateToggleToSelection(item, whenTrue: 1, whenFalse: 0),
            ["explorer-customization-shortcut-arrow"] = item => MigrateToggleToSelection(item, whenTrue: 1, whenFalse: 0),
            ["gaming-background-apps"] = item => MigrateToggleToSelection(item, whenTrue: 0, whenFalse: 2),
            ["gaming-explorer-alt-tab-filter"] = MigrateAltTabFilter,
            ["updates-notification-level"] = item => MigrateToggleToSelection(item, whenTrue: 0, whenFalse: 0),
            ["region-short-date"] = MigrateShortDateToKey,
            ["gaming-dns-server"] = MigrateDnsDohOption,
            ["gaming-performance-autostart-delay"] = item => MigrateToggleToNumeric(item, onValue: 10000, offValue: 0),
            ["gaming-performance-explorer-menu-show-delay"] = item => MigrateToggleToNumeric(item, onValue: 400, offValue: 0),
        };
    }

    public void MigrateConfig(WinhanceConfigFile config)
    {
        if (config == null) return;

        DropGaps(config);
        RenameRetiredFeatures(config.Customize);
        RenameRetiredFeatures(config.Optimize);

        foreach (var group in new[] { config.Customize, config.Optimize })
        {
            if (group?.Features == null) continue;
            foreach (var kvp in group.Features)
                MigrateSection(kvp.Value, kvp.Key);
        }

        // Review claims the first occurrence in Optimize then Customize order. Apply that same
        // value even if an older file also lists a retired alias or the setting's previous feature.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, _, section, items) in config.SettingSections())
            section.Items = items.Where(item => seen.Add(item.Id)).ToList();

        MigrateSection(config.WindowsApps, "WindowsApps");

        MigrateSection(config.ExternalApps, "ExternalApps");
    }

    // A hand-edited file can say "Optimize": null, a feature: null or "Items": null, each replacing the empty default,
    // and an item can be null or have no id. Every reader walks the migrated file, so the gaps go here once.
    private static void DropGaps(WinhanceConfigFile config)
    {
        config.WindowsApps = DropGaps(config.WindowsApps);
        config.ExternalApps = DropGaps(config.ExternalApps);
        foreach (var group in new[] { config.Customize ??= new(), config.Optimize ??= new(), config.Autounattend ??= new() })
        {
            group.Features = (group.Features ?? new Dictionary<string, ConfigSection>())
                .Where(feature => feature.Value is not null)
                .ToDictionary(feature => feature.Key, feature => DropGaps(feature.Value), StringComparer.Ordinal);
        }
    }

    private static ConfigSection DropGaps(ConfigSection? section)
    {
        section ??= new ConfigSection();
        section.Items = section.Items?.Where(item => !string.IsNullOrEmpty(item?.Id)).ToList() ?? [];
        return section;
    }

    // A feature id is a dictionary KEY, so unlike a setting id it cannot be normalized in place; the group gets a
    // rebuilt dictionary. Runs before the id-keyed migrations so every downstream consumer sees the current id.
    private static void RenameRetiredFeatures(FeatureGroupSection? group)
    {
        if (group?.Features is not { Count: > 0 } features) return;
        if (features.Keys.All(id => FeatureIdAliases.Normalize(id) == id)) return;

        var renamed = new Dictionary<string, ConfigSection>(features.Count, StringComparer.Ordinal);
        foreach (var (id, section) in features)
            renamed[FeatureIdAliases.Normalize(id)] = section;
        group.Features = renamed;
    }

    private void MigrateSection(ConfigSection? section, string sectionName)
    {
        if (section?.Items == null) return;

        if (section.Items.Any(IsInvalidAltTabChoice))
        {
            section.Items = section.Items.Where(item => !IsInvalidAltTabChoice(item)).ToList();
            _logService.Log(LogLevel.Warning, "Skipped an Alt+Tab entry without a valid saved choice");
        }

        foreach (var item in section.Items)
        {
            if (item?.Id == null) continue;

            // Normalize a retired config id (SettingIdAliases) to its canonical catalog id BEFORE any id-keyed
            // migration runs, so every downstream consumer (build-gating, apply, export round-trip) sees the
            // canonical id.
            item.Id = SettingIdAliases.Normalize(item.Id);

            if (_migrations.TryGetValue(item.Id, out var migration))
            {
                try
                {
                    migration(item);
                }
                catch (Exception ex)
                {
                    _logService.Log(
                        LogLevel.Warning,
                        $"Config migration failed for '{item.Id}' in section '{sectionName}': {ex.Message}");
                }
            }
        }
    }

    private static bool IsInvalidAltTabChoice(ConfigurationItem item) =>
        item is { Id: "gaming-explorer-alt-tab-filter" } && item.InputType switch
        {
            InputType.Toggle => item.IsSelected is null,
            InputType.Selection => item.CustomStateValues is { Count: > 0 } custom
                ? !custom.ContainsKey("MultiTaskingAltTabFilter")
                : item.SelectedIndex is not (>= 0 and <= 3),
            _ => true,
        };

    private static void MigrateToggleToNumeric(ConfigurationItem item, int onValue, int offValue)
    {
        if (item.InputType != InputType.Toggle || item.IsSelected is not { } on)
            return;

        item.InputType = InputType.NumericRange;
        item.IsSelected = null;
        item.PowerSettings = new Dictionary<string, object> { ["Value"] = on ? onValue : offValue };
    }

    private static void MigrateAltTabFilter(ConfigurationItem item)
    {
        if (item.InputType != InputType.Toggle || item.IsSelected is not { } windowsOnly)
            return;

        item.CustomStateValues = null;
        item.PowerSettings = null;
        item.SelectedIndex = windowsOnly ? 3 : 0;
        item.InputType = InputType.Selection;
        item.IsSelected = null;
    }

    private void MigrateDnsDohOption(ConfigurationItem item)
    {
        if (item.SelectedIndex is not { } index || !DnsDohOptions.TryGetValue(index, out var servers))
            return;

        item.SelectedIndex = null;
        item.CustomStateValues = new Dictionary<string, object>
        {
            ["primary"] = servers.Preferred,
            ["primaryDoh"] = ((int)DohMode.Automatic).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["secondary"] = servers.Alternate,
            ["secondaryDoh"] = ((int)DohMode.Automatic).ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        _logService.Log(LogLevel.Info, $"Migrated config item '{item.Id}' from DoH option {index} to its servers, encrypted");
    }

    // The card was five fixed states and is now keyed on the pattern itself, because region-format writes
    // patterns the five never covered. An older file carries the index those five had.
    private void MigrateShortDateToKey(ConfigurationItem item)
    {
        if (item.SelectedKey is { Length: > 0 }) return;
        if (item.SelectedIndex is not { } index || index < 0 || index >= ShortDateKeys.Count) return;

        item.SelectedKey = ShortDateKeys[index];
        item.SelectedKeyLabel = ShortDateKeys[index];
        item.SelectedIndex = null;

        _logService.Log(
            LogLevel.Info,
            $"Migrated config item '{item.Id}' from Selection index {index} to key '{item.SelectedKey}'");
    }

    // Maps legacy Toggle states to Selection indices (e.g. Force Deny=2 when IsSelected=false on background apps,
    // or always 0 on updates-notification-level where SetUpdateNotificationLevel=2 is obsolete).
    private void MigrateToggleToSelection(ConfigurationItem item, int whenTrue, int whenFalse)
    {
        if (item.InputType != InputType.Toggle)
            return;

        // A missing choice keeps the Windows default, even when false means Force Deny.
        item.SelectedIndex = item.IsSelected switch { true => whenTrue, false => whenFalse, null => 0 };
        item.InputType = InputType.Selection;
        item.IsSelected = null;

        _logService.Log(
            LogLevel.Info,
            $"Migrated config item '{item.Id}' from Toggle to Selection (SelectedIndex={item.SelectedIndex})");
    }
}
