using System.Globalization;
using System.Xml.Linq;
using Winhance.Core.Features.Common.Localization;
using Winhance.Infrastructure.Features.Customize.Services;

namespace Winhance.Infrastructure.Features.Autounattend.Writers;

// Setup takes InputLocale as a pair, so no single setting can name it.
internal sealed class TimeRegionLanguageWriter : IAutounattendElementWriter
{
    private static readonly Lazy<HashSet<string>> SpecificCultureNames = new(
        () => CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase));

    public IReadOnlyCollection<string> Handles => ["region-keyboard-layout"];

    public void Write(XDocument doc, AutounattendRenderContext context)
    {
        var inputLocale = InputLocale(context.Key("region-format"), context.Key("region-keyboard-layout"));
        if (inputLocale is not null)
        {
            doc.Pass("oobeSystem").Component("Microsoft-Windows-International-Core")
                .Child("InputLocale").Value = inputLocale;
        }

        WriteSetupScreen(doc, context, inputLocale);

        // oobeSystem's <SystemLocale> runs after specialize Winhancements.ps1 and resets Nls\CodePage to the
        // locale's legacy ANSI/OEM/MAC code pages, so re-apply UTF-8 (65001) on first logon when both are chosen.
        if (context.Key("region-system-locale") is not null
            && context.StateOf("region-unicode-utf8")?.Label == LocKey.Common.Enabled)
        {
            doc.Pass("oobeSystem").Component("Microsoft-Windows-Shell-Setup").AddFirstLogonCommand(
                @"cmd.exe /c ""reg add HKLM\SYSTEM\CurrentControlSet\Control\Nls\CodePage /v ACP /t REG_SZ /d 65001 /f & reg add HKLM\SYSTEM\CurrentControlSet\Control\Nls\CodePage /v OEMCP /t REG_SZ /d 65001 /f & reg add HKLM\SYSTEM\CurrentControlSet\Control\Nls\CodePage /v MACCP /t REG_SZ /d 65001 /f""",
                "Apply Unicode UTF-8 system code pages");
        }
    }

    // Setup's first screen asks for the language, the regional format and the keyboard, and skips itself only when
    // windowsPE answers all of them. The setup-language card has already put its own two elements there through the
    // generic writer; the other three are the same choices the installed Windows gets, so they come from the region
    // cards. With no setup language chosen the pass stays empty and Setup asks.
    // Windows PE on standard media has no input profile for the pair and rejects it, so Setup stops on its first
    // screen. It accepts the format's culture name instead, and the installed Windows still gets the pair.
    private static void WriteSetupScreen(XDocument doc, AutounattendRenderContext context, string? inputLocale)
    {
        if (context.Key("autounattend-setup-language") is null)
            return;

        var setup = doc.Pass("windowsPE").Component("Microsoft-Windows-International-Core-WinPE");

        if (inputLocale is not null && context.Key("region-format") is { } inputCulture)
            setup.Child("InputLocale").Value = inputCulture;

        if (context.Key("region-system-locale") is { } systemLocale)
            setup.Child("SystemLocale").Value = systemLocale;

        if (context.Key("region-format") is { } userLocale)
            setup.Child("UserLocale").Value = userLocale;
    }

    // Microsoft documents the pair as the regional format's LCID in four hex digits, a colon, and the layout id.
    private static string? InputLocale(string? formatCulture, string? klid)
    {
        if (string.IsNullOrWhiteSpace(formatCulture) || string.IsNullOrWhiteSpace(klid))
            return null;

        try
        {
            var culture = CultureInfo.GetCultureInfo(formatCulture);
            // A culture this Windows does not know throws or reports NoLcid, depending on the globalization backend.
            if (culture.LCID == TimeRegionLanguageService.NoLcid
                && !SpecificCultureNames.Value.Contains(culture.Name))
            {
                return null;
            }

            return ResolveInputLcid(culture, klid) is { } lcid
                ? lcid.ToString("X4", CultureInfo.InvariantCulture) + ":" + klid
                : null;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private static int? ResolveInputLcid(CultureInfo culture, string klid)
    {
        if (culture.LCID != TimeRegionLanguageService.NoLcid)
            return culture.LCID;

        try
        {
            // Valid NoLcid formats like en-150 still need a 16-bit LCID prefix in oobeSystem.
            var languageLcid = CultureInfo.CreateSpecificCulture(culture.TwoLetterISOLanguageName).LCID;
            if (languageLcid != TimeRegionLanguageService.NoLcid)
                return languageLcid;
        }
        catch (CultureNotFoundException)
        {
        }

        if (klid.Length == 8
            && klid.All(char.IsAsciiHexDigit)
            && int.TryParse(klid.AsSpan(4, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var klidLcid)
            && klidLcid != 0
            && klidLcid != TimeRegionLanguageService.NoLcid)
        {
            return klidLcid;
        }

        return null;
    }
}
