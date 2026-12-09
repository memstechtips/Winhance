using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Enums;
using static Winhance.Core.Features.Common.Catalog.StateValue;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Customize.Catalogs;

public static class TimeRegionLanguageCatalog
{
    public const string FeatureId = FeatureIds.TimeRegionLanguage;

    // Every target is REG_SZ: Windows stores the code pages, the GeoId and iFirstDayOfWeek as strings.
    public static IReadOnlyList<Setting> All { get; } = new Setting[]
    {
        new()
        {
            Id = "region-time-zone",
            Display = new()
            {
                Name = LocKey.Setting.RegionTimeZone.Name,
                Description = LocKey.Setting.RegionTimeZone.Description,
                GroupName = LocKey.SettingGroup.Time,
                Icon = FluentIcons.GlobeClock,
                AddedInVersion = "26.09.05",
                IsSubjectivePreference = true,
            },
            Options = new(OptionSource.TimeZones) { Path = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Time Zones", LabelValue = "Display" },
            // The answer file's TimeZone takes the same Windows time-zone id the registry stores.
            Targets = new Target[]
            {
                new RegTarget("TimeZoneKeyName", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\TimeZoneInformation" }, "TimeZoneKeyName", RegistryValueKind.String),
                new AutounattendElement("zone-element", "specialize", "Microsoft-Windows-Shell-Setup", "TimeZone"),
            },
        },
        new()
        {
            Id = "region-set-time-automatically",
            Display = new()
            {
                Name = LocKey.Setting.RegionSetTimeAutomatically.Name,
                Description = LocKey.Setting.RegionSetTimeAutomatically.Description,
                GroupName = LocKey.SettingGroup.Time,
                Icon = FluentIcons.CalendarClock,
                AddedInVersion = "26.11.17",
                IsSubjectivePreference = true,
            },
            Targets = new Target[]
            {
                new RegTarget("Type", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\W32Time\Parameters" }, "Type", RegistryValueKind.String),
                new RegTarget("Start", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\W32Time" }, "Start", RegistryValueKind.DWord),
            },
            States = new[]
            {
                new SettingState
                {
                    Label = LocKey.Common.Enabled,
                    Roles = new[] { StateRole.WindowsDefault },
                    Effects = new Effect[] { new ScriptEffect("Start-Service w32time -ErrorAction SilentlyContinue; w32tm /resync /nowait | Out-Null", RunContext.System) },
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Type"] = OneOf("NTP", "NT5DS", "AllSync"),
                        ["Start"] = OneOf(3, 2),
                    },
                },
                new SettingState
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Effects = new Effect[] { new ScriptEffect("Stop-Service w32time -Force -ErrorAction SilentlyContinue", RunContext.System) },
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Type"] = Of("NoSync"),
                        ["Start"] = Of(4),
                    },
                },
            },
        },
        new()
        {
            Id = "region-set-time-zone-automatically",
            Display = new()
            {
                Name = LocKey.Setting.RegionSetTimeZoneAutomatically.Name,
                Description = LocKey.Setting.RegionSetTimeZoneAutomatically.Description,
                GroupName = LocKey.SettingGroup.Time,
                Icon = FluentIcons.GlobeClock,
                AddedInVersion = "26.11.17",
                IsSubjectivePreference = true,
            },
            Targets = new Target[]
            {
                new RegTarget("Start", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\tzautoupdate" }, "Start", RegistryValueKind.DWord),
            },
            States = new[]
            {
                new SettingState
                {
                    Label = LocKey.Common.Enabled,
                    // The time zone comes from the device's location, so the updater does nothing while location is off.
                    Links = new[] { new Link("privacy-location-services", LinkKind.Requires, LocKey.Common.Enabled) },
                    Effects = new Effect[] { new ScriptEffect("Start-Service tzautoupdate -ErrorAction SilentlyContinue", RunContext.System) },
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) },
                },
                new SettingState
                {
                    Label = LocKey.Common.Disabled,
                    Roles = new[] { StateRole.WindowsDefault },
                    IsFallback = true,
                    Effects = new Effect[] { new ScriptEffect("Stop-Service tzautoupdate -Force -ErrorAction SilentlyContinue", RunContext.System) },
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
            },
        },
        new()
        {
            Id = "region-format",
            Display = new()
            {
                Name = LocKey.Setting.RegionFormat.Name,
                Description = LocKey.Setting.RegionFormat.Description,
                GroupName = LocKey.SettingGroup.Region,
                Icon = FluentIcons.LocalLanguageGlobe,
                AddedInVersion = "26.09.05",
                IsSubjectivePreference = true,
            },
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Options = new(OptionSource.RegionalFormats),
            Targets = new Target[]
            {
                new RegTarget("LocaleName", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "LocaleName", RegistryValueKind.String),
                new RegTarget("Locale", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "Locale", RegistryValueKind.String) { From = OptionValue.LocaleId },
                new RegTarget("sDecimal", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sDecimal", RegistryValueKind.String) { From = OptionValue.DecimalSeparator },
                new RegTarget("sThousand", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sThousand", RegistryValueKind.String) { From = OptionValue.GroupSeparator },
                new RegTarget("sList", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sList", RegistryValueKind.String) { From = OptionValue.ListSeparator },
                new RegTarget("sShortDate", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sShortDate", RegistryValueKind.String) { From = OptionValue.ShortDate },
                new RegTarget("sLongDate", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sLongDate", RegistryValueKind.String) { From = OptionValue.LongDate },
                new RegTarget("sTimeFormat", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sTimeFormat", RegistryValueKind.String) { From = OptionValue.LongTime },
                new RegTarget("sShortTime", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sShortTime", RegistryValueKind.String) { From = OptionValue.ShortTime },
                new RegTarget("iFirstDayOfWeek", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iFirstDayOfWeek", RegistryValueKind.String) { From = OptionValue.FirstDayOfWeek },
                new RegTarget("iMeasure", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iMeasure", RegistryValueKind.String) { From = OptionValue.MeasurementSystem },
                new RegTarget("sMonDecimalSep", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sMonDecimalSep", RegistryValueKind.String) { From = OptionValue.CurrencyDecimalSeparator },
                new RegTarget("sMonThousandSep", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sMonThousandSep", RegistryValueKind.String) { From = OptionValue.CurrencyGroupSeparator },
                new RegTarget("sCurrency", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sCurrency", RegistryValueKind.String) { From = OptionValue.CurrencySymbol },
                new RegTarget("sNegativeSign", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sNegativeSign", RegistryValueKind.String) { From = OptionValue.NegativeSign },
                new RegTarget("sGrouping", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sGrouping", RegistryValueKind.String) { From = OptionValue.GroupSizes },
                new RegTarget("sMonGrouping", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sMonGrouping", RegistryValueKind.String) { From = OptionValue.CurrencyGroupSizes },
                new RegTarget("iCurrDigits", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iCurrDigits", RegistryValueKind.String) { From = OptionValue.CurrencyDecimalDigits },
                new RegTarget("iCurrency", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iCurrency", RegistryValueKind.String) { From = OptionValue.CurrencyPositivePattern },
                new RegTarget("iNegCurr", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iNegCurr", RegistryValueKind.String) { From = OptionValue.CurrencyNegativePattern },
                new RegTarget("iNegNumber", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iNegNumber", RegistryValueKind.String) { From = OptionValue.NumberNegativePattern },
                new RegTarget("s1159", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "s1159", RegistryValueKind.String) { From = OptionValue.AmDesignator },
                new RegTarget("s2359", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "s2359", RegistryValueKind.String) { From = OptionValue.PmDesignator },
                new RegTarget("sDate", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sDate", RegistryValueKind.String) { From = OptionValue.DateSeparator },
                new RegTarget("sTime", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sTime", RegistryValueKind.String) { From = OptionValue.TimeSeparator },
                new RegTarget("sYearMonth", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sYearMonth", RegistryValueKind.String) { From = OptionValue.YearMonth },
                new RegTarget("iDate", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iDate", RegistryValueKind.String) { From = OptionValue.DateOrder },
                new RegTarget("iTime", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iTime", RegistryValueKind.String) { From = OptionValue.HourClock },
                new RegTarget("iTLZero", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iTLZero", RegistryValueKind.String) { From = OptionValue.HourLeadingZero },
                new RegTarget("iTimePrefix", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iTimePrefix", RegistryValueKind.String) { From = OptionValue.TimeMarkerPosition },
                new RegTarget("iFirstWeekOfYear", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iFirstWeekOfYear", RegistryValueKind.String) { From = OptionValue.FirstWeekOfYear },
                new RegTarget("iDigits", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iDigits", RegistryValueKind.String) { From = OptionValue.DecimalDigits },
                new RegTarget("iLZero", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iLZero", RegistryValueKind.String) { From = OptionValue.LeadingZero },
                new RegTarget("iCountry", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iCountry", RegistryValueKind.String) { From = OptionValue.CountryCode },
                new RegTarget("iPaperSize", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iPaperSize", RegistryValueKind.String) { From = OptionValue.PaperSize },
                new RegTarget("iCalendarType", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iCalendarType", RegistryValueKind.String) { From = OptionValue.CalendarType },
                new RegTarget("sLanguage", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sLanguage", RegistryValueKind.String) { From = OptionValue.AbbreviatedLanguage },
                new RegTarget("sNativeDigits", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sNativeDigits", RegistryValueKind.String) { From = OptionValue.NativeDigits },
                new RegTarget("NumShape", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "NumShape", RegistryValueKind.String) { From = OptionValue.DigitSubstitution },
                new RegTarget("sPositiveSign", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sPositiveSign", RegistryValueKind.String) { From = OptionValue.PositiveSign },
                new AutounattendElement("format-element", "oobeSystem", "Microsoft-Windows-International-Core", "UserLocale"),
            },
        },
        new()
        {
            Id = "region-home-location",
            Display = new()
            {
                Name = LocKey.Setting.RegionHomeLocation.Name,
                Description = LocKey.Setting.RegionHomeLocation.Description,
                GroupName = LocKey.SettingGroup.Region,
                Icon = FluentIcons.Location,
                AddedInVersion = "26.09.05",
                IsSubjectivePreference = true,
            },
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Options = new(OptionSource.Countries),
            Targets = new Target[]
            {
                new RegTarget("Nation", new[] { @"HKEY_CURRENT_USER\Control Panel\International\Geo" }, "Nation", RegistryValueKind.String) { From = OptionValue.GeoId },
                new RegTarget("Name", new[] { @"HKEY_CURRENT_USER\Control Panel\International\Geo" }, "Name", RegistryValueKind.String),
            },
        },
        new()
        {
            Id = "region-display-language",
            Display = new()
            {
                Name = LocKey.Setting.RegionDisplayLanguage.Name,
                Description = LocKey.Setting.RegionDisplayLanguage.Description,
                GroupName = LocKey.SettingGroup.LanguageAndKeyboard,
                Icon = FluentIcons.LocalLanguage,
                AddedInVersion = "26.09.22",
                IsSubjectivePreference = true,
            },
            // The packs this PC has. Winhance switches between them and never downloads one, so a machine with
            // one language installed has nothing to choose and the card says so instead of offering a dead list.
            Options = new(OptionSource.DisplayLanguages)
            {
                Path = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\MUI\UILanguages",
                SingleOptionWarning = LocKey.Setting.RegionDisplayLanguage.Warning,
            },
            Targets = new Target[]
            {
                // REG_MULTI_SZ has no single-value write, so the service applies this one through a .reg effect.
                new RegTarget("PreferredUILanguages", new[] { @"HKEY_CURRENT_USER\Control Panel\Desktop" }, "PreferredUILanguages", RegistryValueKind.MultiString) { ReadOnly = true },
                new AutounattendElement("ui-language-element", "oobeSystem", "Microsoft-Windows-International-Core", "UILanguage"),
            },
        },
        new()
        {
            Id = "region-keyboard-layout",
            Display = new()
            {
                Name = LocKey.Setting.RegionKeyboardLayout.Name,
                Description = LocKey.Setting.RegionKeyboardLayout.Description,
                GroupName = LocKey.SettingGroup.LanguageAndKeyboard,
                Icon = FluentIcons.Keyboard,
                AddedInVersion = "26.09.05",
                IsSubjectivePreference = true,
            },
            Options = new(OptionSource.KeyboardLayouts) { Path = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Keyboard Layouts", LabelValue = "Layout Text" },
            Targets = new Target[]
            {
                new RegTarget("Preload1", new[] { @"HKEY_CURRENT_USER\Keyboard Layout\Preload" }, "1", RegistryValueKind.String),
                // The value under this key is named by the Preload id, so the service looks it up per key.
                new RegTarget("Substitutes", new[] { @"HKEY_CURRENT_USER\Keyboard Layout\Substitutes" }, null, RegistryValueKind.String) { ReadOnly = true, ClearedOnApply = true },
            },
        },
        new()
        {
            Id = "region-system-locale",
            Display = new()
            {
                Name = LocKey.Setting.RegionSystemLocale.Name,
                Description = LocKey.Setting.RegionSystemLocale.Description,
                GroupName = LocKey.SettingGroup.LanguageAndKeyboard,
                Icon = FluentIcons.Translate,
                AddedInVersion = "26.09.05",
                IsSubjectivePreference = true,
            },
            Apply = new() { RequiresReboot = true },
            Options = new(OptionSource.SystemLocales),
            Targets = new Target[]
            {
                new RegTarget("Default", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\Language" }, "Default", RegistryValueKind.String) { From = OptionValue.SystemLocaleId },
                new RegTarget("ACP", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage" }, "ACP", RegistryValueKind.String) { From = OptionValue.AnsiCodePage },
                new RegTarget("OEMCP", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage" }, "OEMCP", RegistryValueKind.String) { From = OptionValue.OemCodePage },
                new RegTarget("MACCP", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage" }, "MACCP", RegistryValueKind.String) { From = OptionValue.MacCodePage },
                new AutounattendElement("locale-element", "oobeSystem", "Microsoft-Windows-International-Core", "SystemLocale"),
            },
        },
        new()
        {
            Id = "region-unicode-utf8",
            Display = new()
            {
                Name = LocKey.Setting.RegionUnicodeUtf8.Name,
                Description = LocKey.Setting.RegionUnicodeUtf8.Description,
                GroupName = LocKey.SettingGroup.LanguageAndKeyboard,
                Icon = FluentIcons.LocalLanguageGlobe,
                AddedInVersion = "26.12.08",
                IsSubjectivePreference = true,
            },
            Apply = new() { RequiresReboot = true },
            Targets = new Target[]
            {
                new RegTarget("ACP", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage" }, "ACP", RegistryValueKind.String),
                new RegTarget("OEMCP", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage" }, "OEMCP", RegistryValueKind.String),
                new RegTarget("MACCP", new[] { @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage" }, "MACCP", RegistryValueKind.String),
            },
            States = new[]
            {
                new SettingState
                {
                    Label = LocKey.Common.Enabled,
                    Set = new Dictionary<string, StateValue>
                    {
                        ["ACP"] = Of("65001"),
                        ["OEMCP"] = Of("65001"),
                        ["MACCP"] = Of("65001"),
                    },
                },
                new SettingState
                {
                    Label = LocKey.Common.Disabled,
                    Roles = new[] { StateRole.WindowsDefault },
                    IsFallback = true,
                    // Restores the active system locale's code pages so turning UTF-8 off matches Windows Settings on every locale.
                    Effects = new Effect[]
                    {
                        new ScriptEffect(
                            @"$acp = 1252; $oem = 437; $mac = 10000; $lcid = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Nls\Language' -Name Default -ErrorAction SilentlyContinue).Default; try { if ($lcid -match '^[0-9a-fA-F]+$') { $ti = [System.Globalization.CultureInfo]::GetCultureInfo([Convert]::ToInt32($lcid, 16)).TextInfo; if ($ti.ANSICodePage -gt 3) { $acp = $ti.ANSICodePage }; if ($ti.OEMCodePage -gt 3) { $oem = $ti.OEMCodePage }; if ($ti.MacCodePage -gt 3) { $mac = $ti.MacCodePage } } } catch {}; Set-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Nls\CodePage' -Name ACP -Value ([string]$acp) -Type String; Set-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Nls\CodePage' -Name OEMCP -Value ([string]$oem) -Type String; Set-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Nls\CodePage' -Name MACCP -Value ([string]$mac) -Type String",
                            RunContext.System),
                    },
                },
            },
        },
        new()
        {
            Id = "region-short-date",
            Display = new()
            {
                Name = LocKey.Setting.RegionShortDate.Name,
                Description = LocKey.Setting.RegionShortDate.Description,
                GroupName = LocKey.SettingGroup.Formats,
                Icon = FluentIcons.CalendarMonth,
                AddedInVersion = "26.04.10",
                IsSubjectivePreference = true,
            },
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            // Keyed rather than five fixed states: region-format writes whatever Windows writes for the chosen
            // locale, and five fixed states would leave de-DE (dd.MM.yyyy) or hi-IN (dd-MM-yyyy) reading
            // "Not recognized" right after a successful apply. The labels are the patterns themselves.
            Options = new(OptionSource.LocaleValues)
            {
                Value = OptionValue.ShortDate,
                Keys = ["M/d/yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "yyyy/MM/dd", "dd MMM yyyy"],
            },
            Targets = new Target[]
            {
                new RegTarget("sShortDate", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sShortDate", RegistryValueKind.String),
            },
        },
        new()
        {
            Id = "region-first-day-of-week",
            Display = new()
            {
                Name = LocKey.Setting.RegionFirstDayOfWeek.Name,
                Description = LocKey.Setting.RegionFirstDayOfWeek.Description,
                GroupName = LocKey.SettingGroup.Formats,
                Icon = FluentIcons.CalendarWeekStart,
                AddedInVersion = "26.04.10",
                IsSubjectivePreference = true,
            },
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = new Target[]
            {
                new RegTarget("iFirstDayOfWeek", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iFirstDayOfWeek", RegistryValueKind.String),
            },
            States = new[]
            {
                new SettingState
                {
                    Label = LocKey.Setting.RegionFirstDayOfWeek.Option0,
                    Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("6").OrAbsent() },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionFirstDayOfWeek.Option1,
                    Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("0") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionFirstDayOfWeek.Option2,
                    Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("1") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionFirstDayOfWeek.Option3,
                    Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("2") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionFirstDayOfWeek.Option4,
                    Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("3") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionFirstDayOfWeek.Option5,
                    Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("4") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionFirstDayOfWeek.Option6,
                    Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("5") },
                },
            },
        },
        new()
        {
            Id = "region-number-decimal",
            Display = new()
            {
                Name = LocKey.Setting.RegionNumberDecimal.Name,
                Description = LocKey.Setting.RegionNumberDecimal.Description,
                GroupName = LocKey.SettingGroup.Formats,
                Icon = FluentIcons.Keyboard123,
                AddedInVersion = "26.04.10",
                IsSubjectivePreference = true,
            },
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = new Target[]
            {
                new RegTarget("sDecimal", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sDecimal", RegistryValueKind.String),
            },
            States = new[]
            {
                new SettingState
                {
                    Label = LocKey.Setting.RegionNumberDecimal.Option0,
                    Set = new Dictionary<string, StateValue> { ["sDecimal"] = Of(".").OrAbsent() },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionNumberDecimal.Option1,
                    Set = new Dictionary<string, StateValue> { ["sDecimal"] = Of(",") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionNumberDecimal.Option2,
                    Set = new Dictionary<string, StateValue> { ["sDecimal"] = Of(" ") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionNumberDecimal.Option3,
                    Set = new Dictionary<string, StateValue> { ["sDecimal"] = Of("'") },
                },
            },
        },
        new()
        {
            Id = "region-list-separator",
            Display = new()
            {
                Name = LocKey.Setting.RegionListSeparator.Name,
                Description = LocKey.Setting.RegionListSeparator.Description,
                GroupName = LocKey.SettingGroup.Formats,
                Icon = FluentIcons.TextBulletList,
                AddedInVersion = "26.04.10",
                IsSubjectivePreference = true,
            },
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = new Target[]
            {
                new RegTarget("sList", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sList", RegistryValueKind.String),
            },
            States = new[]
            {
                new SettingState
                {
                    Label = LocKey.Setting.RegionListSeparator.Option0,
                    Set = new Dictionary<string, StateValue> { ["sList"] = Of(",").OrAbsent() },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionListSeparator.Option1,
                    Set = new Dictionary<string, StateValue> { ["sList"] = Of(";") },
                },
            },
        },
        new()
        {
            Id = "region-measurement-system",
            Display = new()
            {
                Name = LocKey.Setting.RegionMeasurementSystem.Name,
                Description = LocKey.Setting.RegionMeasurementSystem.Description,
                GroupName = LocKey.SettingGroup.Formats,
                Icon = FluentIcons.Ruler,
                AddedInVersion = "26.04.10",
                IsSubjectivePreference = true,
            },
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = new Target[]
            {
                new RegTarget("iMeasure", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "iMeasure", RegistryValueKind.String),
            },
            States = new[]
            {
                new SettingState
                {
                    Label = LocKey.Setting.RegionMeasurementSystem.Option0,
                    Set = new Dictionary<string, StateValue> { ["iMeasure"] = Of("0").OrAbsent() },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionMeasurementSystem.Option1,
                    Set = new Dictionary<string, StateValue> { ["iMeasure"] = Of("1") },
                },
            },
        },
        new()
        {
            Id = "region-currency-decimal",
            Display = new()
            {
                Name = LocKey.Setting.RegionCurrencyDecimal.Name,
                Description = LocKey.Setting.RegionCurrencyDecimal.Description,
                GroupName = LocKey.SettingGroup.Formats,
                Icon = FluentIcons.CurrencyDollarEuro,
                AddedInVersion = "26.04.10",
                IsSubjectivePreference = true,
            },
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = new Target[]
            {
                new RegTarget("sMonDecimalSep", new[] { @"HKEY_CURRENT_USER\Control Panel\International" }, "sMonDecimalSep", RegistryValueKind.String),
            },
            States = new[]
            {
                new SettingState
                {
                    Label = LocKey.Setting.RegionCurrencyDecimal.Option0,
                    Set = new Dictionary<string, StateValue> { ["sMonDecimalSep"] = Of(".").OrAbsent() },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionCurrencyDecimal.Option1,
                    Set = new Dictionary<string, StateValue> { ["sMonDecimalSep"] = Of(",") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionCurrencyDecimal.Option2,
                    Set = new Dictionary<string, StateValue> { ["sMonDecimalSep"] = Of(" ") },
                },
                new SettingState
                {
                    Label = LocKey.Setting.RegionCurrencyDecimal.Option3,
                    Set = new Dictionary<string, StateValue> { ["sMonDecimalSep"] = Of("'") },
                },
            },
        },
    };
}
