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
    public static IReadOnlyList<Setting> All { get; } =
    [
        new()
        {
            Id = "region-time-zone",
            Display = Display.Of(LocKey.Setting.RegionTimeZone.Text, LocKey.SettingGroup.Time, FluentIcons.GlobeClock, "26.09.05", true),
            Options = new(OptionSource.TimeZones) { Path = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Time Zones", LabelValue = "Display" },
            // The answer file's TimeZone takes the same Windows time-zone id the registry stores.
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\TimeZoneInformation", "TimeZoneKeyName", RegistryValueKind.String),
                new AutounattendElement("zone-element", "specialize", "Microsoft-Windows-Shell-Setup", "TimeZone"),
            ],
        },
        new()
        {
            Id = "region-set-time-automatically",
            Display = Display.Of(LocKey.Setting.RegionSetTimeAutomatically.Text, LocKey.SettingGroup.Time, FluentIcons.CalendarClock, "26.11.17", true),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\W32Time\Parameters", "Type", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\W32Time", "Start"),
            ],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    Roles = [StateRole.WindowsDefault],
                    Effects = [new ScriptEffect("Start-Service w32time -ErrorAction SilentlyContinue; w32tm /resync /nowait | Out-Null", RunContext.System)],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Type"] = OneOf("NTP", "NT5DS", "AllSync"),
                        ["Start"] = OneOf(3, 2),
                    },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    IsFallback = true,
                    Effects = [new ScriptEffect("Stop-Service w32time -Force -ErrorAction SilentlyContinue", RunContext.System)],
                    Set = new Dictionary<string, StateValue>
                    {
                        ["Type"] = Of("NoSync"),
                        ["Start"] = Of(4),
                    },
                },
            ],
        },
        new()
        {
            Id = "region-set-time-zone-automatically",
            Display = Display.Of(LocKey.Setting.RegionSetTimeZoneAutomatically.Text, LocKey.SettingGroup.Time, FluentIcons.GlobeClock, "26.11.17", true),
            Targets = [new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\tzautoupdate", "Start")],
            States =
            [
                new()
                {
                    Label = LocKey.Common.Enabled,
                    // The time zone comes from the device's location, so the updater does nothing while location is off.
                    Links = [new Link("privacy-location-services", LinkKind.Requires, LocKey.Common.Enabled)],
                    Effects = [new ScriptEffect("Start-Service tzautoupdate -ErrorAction SilentlyContinue", RunContext.System)],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(3) },
                },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    Effects = [new ScriptEffect("Stop-Service tzautoupdate -Force -ErrorAction SilentlyContinue", RunContext.System)],
                    Set = new Dictionary<string, StateValue> { ["Start"] = Of(4) },
                },
            ],
        },
        new()
        {
            Id = "region-format",
            Display = Display.Of(LocKey.Setting.RegionFormat.Text, LocKey.SettingGroup.Region, FluentIcons.LocalLanguageGlobe, "26.09.05", true),
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Options = new(OptionSource.RegionalFormats),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "LocaleName", RegistryValueKind.String),
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "Locale", RegistryValueKind.String) { From = OptionValue.LocaleId },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sDecimal", RegistryValueKind.String) { From = OptionValue.DecimalSeparator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sThousand", RegistryValueKind.String) { From = OptionValue.GroupSeparator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sList", RegistryValueKind.String) { From = OptionValue.ListSeparator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sShortDate", RegistryValueKind.String) { From = OptionValue.ShortDate },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sLongDate", RegistryValueKind.String) { From = OptionValue.LongDate },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sTimeFormat", RegistryValueKind.String) { From = OptionValue.LongTime },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sShortTime", RegistryValueKind.String) { From = OptionValue.ShortTime },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iFirstDayOfWeek", RegistryValueKind.String) { From = OptionValue.FirstDayOfWeek },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iMeasure", RegistryValueKind.String) { From = OptionValue.MeasurementSystem },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sMonDecimalSep", RegistryValueKind.String) { From = OptionValue.CurrencyDecimalSeparator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sMonThousandSep", RegistryValueKind.String) { From = OptionValue.CurrencyGroupSeparator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sCurrency", RegistryValueKind.String) { From = OptionValue.CurrencySymbol },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sNegativeSign", RegistryValueKind.String) { From = OptionValue.NegativeSign },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sGrouping", RegistryValueKind.String) { From = OptionValue.GroupSizes },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sMonGrouping", RegistryValueKind.String) { From = OptionValue.CurrencyGroupSizes },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iCurrDigits", RegistryValueKind.String) { From = OptionValue.CurrencyDecimalDigits },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iCurrency", RegistryValueKind.String) { From = OptionValue.CurrencyPositivePattern },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iNegCurr", RegistryValueKind.String) { From = OptionValue.CurrencyNegativePattern },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iNegNumber", RegistryValueKind.String) { From = OptionValue.NumberNegativePattern },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "s1159", RegistryValueKind.String) { From = OptionValue.AmDesignator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "s2359", RegistryValueKind.String) { From = OptionValue.PmDesignator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sDate", RegistryValueKind.String) { From = OptionValue.DateSeparator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sTime", RegistryValueKind.String) { From = OptionValue.TimeSeparator },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sYearMonth", RegistryValueKind.String) { From = OptionValue.YearMonth },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iDate", RegistryValueKind.String) { From = OptionValue.DateOrder },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iTime", RegistryValueKind.String) { From = OptionValue.HourClock },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iTLZero", RegistryValueKind.String) { From = OptionValue.HourLeadingZero },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iTimePrefix", RegistryValueKind.String) { From = OptionValue.TimeMarkerPosition },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iFirstWeekOfYear", RegistryValueKind.String) { From = OptionValue.FirstWeekOfYear },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iDigits", RegistryValueKind.String) { From = OptionValue.DecimalDigits },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iLZero", RegistryValueKind.String) { From = OptionValue.LeadingZero },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iCountry", RegistryValueKind.String) { From = OptionValue.CountryCode },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iPaperSize", RegistryValueKind.String) { From = OptionValue.PaperSize },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iCalendarType", RegistryValueKind.String) { From = OptionValue.CalendarType },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sLanguage", RegistryValueKind.String) { From = OptionValue.AbbreviatedLanguage },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sNativeDigits", RegistryValueKind.String) { From = OptionValue.NativeDigits },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "NumShape", RegistryValueKind.String) { From = OptionValue.DigitSubstitution },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sPositiveSign", RegistryValueKind.String) { From = OptionValue.PositiveSign },
                new AutounattendElement("format-element", "oobeSystem", "Microsoft-Windows-International-Core", "UserLocale"),
            ],
        },
        new()
        {
            Id = "region-home-location",
            Display = Display.Of(LocKey.Setting.RegionHomeLocation.Text, LocKey.SettingGroup.Region, FluentIcons.Location, "26.09.05", true),
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Options = new(OptionSource.Countries),
            Targets =
            [
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International\Geo", "Nation", RegistryValueKind.String) { From = OptionValue.GeoId },
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International\Geo", "Name", RegistryValueKind.String),
            ],
        },
        new()
        {
            Id = "region-display-language",
            Display = Display.Of(LocKey.Setting.RegionDisplayLanguage.Text, LocKey.SettingGroup.LanguageAndKeyboard, FluentIcons.LocalLanguage, "26.09.22", true),
            // The packs this PC has. Winhance switches between them and never downloads one, so a machine with
            // one language installed has nothing to choose and the card says so instead of offering a dead list.
            Options = new(OptionSource.DisplayLanguages)
            {
                Path = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\MUI\UILanguages",
                SingleOptionWarning = LocKey.Setting.RegionDisplayLanguage.Warning,
            },
            Targets =
            [
                // REG_MULTI_SZ has no single-value write, so the service applies this one through a .reg effect.
                new RegTarget(@"HKEY_CURRENT_USER\Control Panel\Desktop", "PreferredUILanguages", RegistryValueKind.MultiString) { ReadOnly = true },
                new AutounattendElement("ui-language-element", "oobeSystem", "Microsoft-Windows-International-Core", "UILanguage"),
            ],
        },
        new()
        {
            Id = "region-keyboard-layout",
            Display = Display.Of(LocKey.Setting.RegionKeyboardLayout.Text, LocKey.SettingGroup.LanguageAndKeyboard, FluentIcons.Keyboard, "26.09.05", true),
            Options = new(OptionSource.KeyboardLayouts) { Path = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Keyboard Layouts", LabelValue = "Layout Text" },
            Targets =
            [
                new RegTarget("Preload1", [@"HKEY_CURRENT_USER\Keyboard Layout\Preload"], "1", RegistryValueKind.String),
                // The value under this key is named by the Preload id, so the service looks it up per key.
                new RegTarget("Substitutes", [@"HKEY_CURRENT_USER\Keyboard Layout\Substitutes"], null, RegistryValueKind.String) { ReadOnly = true, ClearedOnApply = true },
            ],
        },
        new()
        {
            Id = "region-system-locale",
            Display = Display.Of(LocKey.Setting.RegionSystemLocale.Text, LocKey.SettingGroup.LanguageAndKeyboard, FluentIcons.Translate, "26.09.05", true),
            Apply = new() { RequiresReboot = true },
            Options = new(OptionSource.SystemLocales),
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\Language", "Default", RegistryValueKind.String) { From = OptionValue.SystemLocaleId },
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage", "ACP", RegistryValueKind.String) { From = OptionValue.AnsiCodePage },
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage", "OEMCP", RegistryValueKind.String) { From = OptionValue.OemCodePage },
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage", "MACCP", RegistryValueKind.String) { From = OptionValue.MacCodePage },
                new AutounattendElement("locale-element", "oobeSystem", "Microsoft-Windows-International-Core", "SystemLocale"),
            ],
        },
        new()
        {
            Id = "region-unicode-utf8",
            Display = Display.Of(LocKey.Setting.RegionUnicodeUtf8.Text, LocKey.SettingGroup.LanguageAndKeyboard, FluentIcons.LocalLanguageGlobe, "26.12.08", true),
            Apply = new() { RequiresReboot = true },
            Targets =
            [
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage", "ACP", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage", "OEMCP", RegistryValueKind.String),
                new RegTarget(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\CodePage", "MACCP", RegistryValueKind.String),
            ],
            States =
            [
                new() { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["ACP"] = Of("65001"), ["OEMCP"] = Of("65001"), ["MACCP"] = Of("65001") } },
                new()
                {
                    Label = LocKey.Common.Disabled,
                    Roles = [StateRole.WindowsDefault],
                    IsFallback = true,
                    // Restores the active system locale's code pages so turning UTF-8 off matches Windows Settings on every locale.
                    Effects =
                    [
                        new ScriptEffect(
                            @"$acp = 1252; $oem = 437; $mac = 10000; $lcid = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Nls\Language' -Name Default -ErrorAction SilentlyContinue).Default; try { if ($lcid -match '^[0-9a-fA-F]+$') { $ti = [System.Globalization.CultureInfo]::GetCultureInfo([Convert]::ToInt32($lcid, 16)).TextInfo; if ($ti.ANSICodePage -gt 3) { $acp = $ti.ANSICodePage }; if ($ti.OEMCodePage -gt 3) { $oem = $ti.OEMCodePage }; if ($ti.MacCodePage -gt 3) { $mac = $ti.MacCodePage } } } catch {}; Set-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Nls\CodePage' -Name ACP -Value ([string]$acp) -Type String; Set-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Nls\CodePage' -Name OEMCP -Value ([string]$oem) -Type String; Set-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Nls\CodePage' -Name MACCP -Value ([string]$mac) -Type String",
                            RunContext.System),
                    ],
                },
            ],
        },
        new()
        {
            Id = "region-short-date",
            Display = Display.Of(LocKey.Setting.RegionShortDate.Text, LocKey.SettingGroup.Formats, FluentIcons.CalendarMonth, "26.04.10", true),
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            // Keyed rather than five fixed states: region-format writes whatever Windows writes for the chosen
            // locale, and five fixed states would leave de-DE (dd.MM.yyyy) or hi-IN (dd-MM-yyyy) reading
            // "Not recognized" right after a successful apply. The labels are the patterns themselves.
            Options = new(OptionSource.LocaleValues)
            {
                Value = OptionValue.ShortDate,
                Keys = ["M/d/yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "yyyy/MM/dd", "dd MMM yyyy"],
            },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sShortDate", RegistryValueKind.String)],
        },
        new()
        {
            Id = "region-first-day-of-week",
            Display = Display.Of(LocKey.Setting.RegionFirstDayOfWeek.Text, LocKey.SettingGroup.Formats, FluentIcons.CalendarWeekStart, "26.04.10", true),
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iFirstDayOfWeek", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Setting.RegionFirstDayOfWeek.Option0, Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("6").OrAbsent() } },
                new() { Label = LocKey.Setting.RegionFirstDayOfWeek.Option1, Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("0") } },
                new() { Label = LocKey.Setting.RegionFirstDayOfWeek.Option2, Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("1") } },
                new() { Label = LocKey.Setting.RegionFirstDayOfWeek.Option3, Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("2") } },
                new() { Label = LocKey.Setting.RegionFirstDayOfWeek.Option4, Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("3") } },
                new() { Label = LocKey.Setting.RegionFirstDayOfWeek.Option5, Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("4") } },
                new() { Label = LocKey.Setting.RegionFirstDayOfWeek.Option6, Set = new Dictionary<string, StateValue> { ["iFirstDayOfWeek"] = Of("5") } },
            ],
        },
        new()
        {
            Id = "region-number-decimal",
            Display = Display.Of(LocKey.Setting.RegionNumberDecimal.Text, LocKey.SettingGroup.Formats, FluentIcons.Keyboard123, "26.04.10", true),
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sDecimal", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Setting.RegionNumberDecimal.Option0, Set = new Dictionary<string, StateValue> { ["sDecimal"] = Of(".").OrAbsent() } },
                new() { Label = LocKey.Setting.RegionNumberDecimal.Option1, Set = new Dictionary<string, StateValue> { ["sDecimal"] = Of(",") } },
                new() { Label = LocKey.Setting.RegionNumberDecimal.Option2, Set = new Dictionary<string, StateValue> { ["sDecimal"] = Of(" ") } },
                new() { Label = LocKey.Setting.RegionNumberDecimal.Option3, Set = new Dictionary<string, StateValue> { ["sDecimal"] = Of("'") } },
            ],
        },
        new()
        {
            Id = "region-list-separator",
            Display = Display.Of(LocKey.Setting.RegionListSeparator.Text, LocKey.SettingGroup.Formats, FluentIcons.TextBulletList, "26.04.10", true),
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sList", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Setting.RegionListSeparator.Option0, Set = new Dictionary<string, StateValue> { ["sList"] = Of(",").OrAbsent() } },
                new() { Label = LocKey.Setting.RegionListSeparator.Option1, Set = new Dictionary<string, StateValue> { ["sList"] = Of(";") } },
            ],
        },
        new()
        {
            Id = "region-measurement-system",
            Display = Display.Of(LocKey.Setting.RegionMeasurementSystem.Text, LocKey.SettingGroup.Formats, FluentIcons.Ruler, "26.04.10", true),
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "iMeasure", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Setting.RegionMeasurementSystem.Option0, Set = new Dictionary<string, StateValue> { ["iMeasure"] = Of("0").OrAbsent() } },
                new() { Label = LocKey.Setting.RegionMeasurementSystem.Option1, Set = new Dictionary<string, StateValue> { ["iMeasure"] = Of("1") } },
            ],
        },
        new()
        {
            Id = "region-currency-decimal",
            Display = Display.Of(LocKey.Setting.RegionCurrencyDecimal.Text, LocKey.SettingGroup.Formats, FluentIcons.CurrencyDollarEuro, "26.04.10", true),
            Apply = new() { Restart = new RestartProcess(RestartProcess.IntlName) },
            Targets = [new RegTarget(@"HKEY_CURRENT_USER\Control Panel\International", "sMonDecimalSep", RegistryValueKind.String)],
            States =
            [
                new() { Label = LocKey.Setting.RegionCurrencyDecimal.Option0, Set = new Dictionary<string, StateValue> { ["sMonDecimalSep"] = Of(".").OrAbsent() } },
                new() { Label = LocKey.Setting.RegionCurrencyDecimal.Option1, Set = new Dictionary<string, StateValue> { ["sMonDecimalSep"] = Of(",") } },
                new() { Label = LocKey.Setting.RegionCurrencyDecimal.Option2, Set = new Dictionary<string, StateValue> { ["sMonDecimalSep"] = Of(" ") } },
                new() { Label = LocKey.Setting.RegionCurrencyDecimal.Option3, Set = new Dictionary<string, StateValue> { ["sMonDecimalSep"] = Of("'") } },
            ],
        },
    ];
}
