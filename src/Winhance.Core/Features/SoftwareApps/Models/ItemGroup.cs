using Winhance.Core.Features.SoftwareApps.Enums;

namespace Winhance.Core.Features.SoftwareApps.Models;

public record ItemGroup
{
    private IReadOnlyList<ItemDefinition> _items = [];
    private IReadOnlyList<ItemDefinition>? _resolved;

    public required string Name { get; init; }
    public string? Icon { get; init; }
    public required string FeatureId { get; init; }
    public WindowsAppKind? DefaultKind { get; init; }
    public bool InheritGroupName { get; init; }

    public required IReadOnlyList<ItemDefinition> Items
    {
        get => _resolved ??= ApplyDefaults();
        init => _items = value;
    }

    private IReadOnlyList<ItemDefinition> ApplyDefaults()
    {
        if (DefaultKind is null && !InheritGroupName)
            return _items;

        return _items.Select(item => item with
        {
            Kind = item.Kind ?? DefaultKind,
            GroupName = item.GroupName ?? (InheritGroupName ? Name : null),
        }).ToList();
    }
}
