using Winhance.Core.Features.Common.Models;

namespace Winhance.Core.Features.SoftwareApps.Interfaces;

public sealed record IgnoredAppUpdateEntry(string Key, string Name);

public interface IIgnoredAppUpdatesService
{
    event EventHandler? Changed;

    bool IsIgnored(string? key, string? fallbackKey = null, string? legacyKey = null);

    IReadOnlyList<IgnoredAppUpdateEntry> GetAll();

    Task<OperationResult> IgnoreAsync(string key, string displayName);

    Task<OperationResult> AllowAsync(string key, string? fallbackKey = null, string? legacyKey = null);
}
