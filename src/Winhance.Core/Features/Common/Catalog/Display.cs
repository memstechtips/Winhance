using Winhance.Core.Features.Common.Localization;

namespace Winhance.Core.Features.Common.Catalog;

public sealed record Display
{
    public required LocKey Name { get; init; }
    public required LocKey Description { get; init; }
    public LocKey? GroupName { get; init; }
    public Icon? Icon { get; init; }
    public string? AddedInVersion { get; init; }         // drives the NEW badge
    public bool IsSubjectivePreference { get; init; }    // Preference badge instead of Recommended/Default

    public IReadOnlyDictionary<string, LocKey>? CrossGroupChildSettings { get; init; }

    public bool CompactChildren { get; init; }

    public OptionTiles Tiles { get; init; }

    public static Display Of(
        SettingText text,
        LocKey? group = null,
        Icon? icon = null,
        string? addedIn = null,
        bool preference = false,
        bool compactChildren = false,
        OptionTiles tiles = OptionTiles.None,
        IReadOnlyDictionary<string, LocKey>? crossGroupChildSettings = null) => new()
    {
        Name = text.Name,
        Description = text.Description,
        GroupName = group,
        Icon = icon,
        AddedInVersion = addedIn,
        IsSubjectivePreference = preference,
        CompactChildren = compactChildren,
        Tiles = tiles,
        CrossGroupChildSettings = crossGroupChildSettings,
    };
}

public enum OptionTiles
{
    None,
    Pictures,
    Colors,
}
