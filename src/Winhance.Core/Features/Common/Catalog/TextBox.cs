using System.Text.RegularExpressions;
using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Common.Catalog;

public sealed record TextBox(
    TextRule Rule,
    string? Default = null,
    string? SeedKey = null,
    PickerKind Picker = PickerKind.None,
    LocKey? Placeholder = null);

public enum PickerKind
{
    None,
    Folder,
    File,
}

public sealed record TextRule(
    string Pattern,
    bool UpperCase,
    LocKey Message,
    bool AllowVariables = false,
    bool AllowEmbeddedVariables = false)
{
    private static readonly Regex WholeVariable = new(
        @"^\$\$[^\s<>]{1,124}\$\$$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex EmbeddedVariable = new(
        @"\$\$[^\s<>]+\$\$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SafeEmbeddedValue = new(
        @"^[^\s<>]{1,128}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsVariable(string? value) =>
        !string.IsNullOrEmpty(value) && WholeVariable.IsMatch(value.Trim());

    public static bool ContainsVariable(string? value) =>
        !string.IsNullOrEmpty(value) && EmbeddedVariable.IsMatch(value);

    // Deployment variables (e.g. Ventoy $$ProductKey$$) are case-sensitive, so UpperCase must not alter them.
    public string Normalize(string value)
    {
        var trimmed = value.Trim();
        return UpperCase && !(AllowVariables && ContainsVariable(trimmed))
            ? trimmed.ToUpperInvariant()
            : trimmed;
    }

    public bool Matches(string value)
    {
        var normalized = Normalize(value);
        if (Regex.IsMatch(normalized, Pattern))
            return true;

        if (!AllowVariables)
            return false;

        if (WholeVariable.IsMatch(normalized))
            return true;

        return AllowEmbeddedVariables && ContainsVariable(normalized) && SafeEmbeddedValue.IsMatch(normalized);
    }
}
