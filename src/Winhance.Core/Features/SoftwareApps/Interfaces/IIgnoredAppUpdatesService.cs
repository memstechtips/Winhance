namespace Winhance.Core.Features.SoftwareApps.Interfaces;

public sealed record IgnoredAppUpdateEntry(string Key, string Name);

public interface IIgnoredAppUpdatesService
{
    event EventHandler? Changed;

    bool IsIgnored(string? key, string? fallbackKey = null);

    IReadOnlyList<IgnoredAppUpdateEntry> GetAll();

    Task IgnoreAsync(string key, string displayName);

    Task AllowAsync(string key, string? fallbackKey = null);
}
