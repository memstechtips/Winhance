using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal sealed class IgnoredAppUpdatesService(IUserPreferencesService preferences) : IIgnoredAppUpdatesService
{
    private readonly object _lock = new();
    private readonly SemaphoreSlim _writer = new(1, 1);
    private Dictionary<string, string>? _entries;

    public event EventHandler? Changed;

    public bool IsIgnored(string? key, string? fallbackKey = null, string? legacyKey = null)
    {
        lock (_lock)
        {
            var entries = EnsureLoaded();
            return (!string.IsNullOrWhiteSpace(key) && entries.ContainsKey(key))
                || (!string.IsNullOrWhiteSpace(fallbackKey) && entries.ContainsKey(fallbackKey))
                || (!string.IsNullOrWhiteSpace(legacyKey) && entries.ContainsKey(legacyKey));
        }
    }

    public IReadOnlyList<IgnoredAppUpdateEntry> GetAll()
    {
        lock (_lock)
        {
            return EnsureLoaded()
                .Select(kvp => new IgnoredAppUpdateEntry(kvp.Key, string.IsNullOrWhiteSpace(kvp.Value) ? kvp.Key : kvp.Value))
                .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(e => e.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    public Task<OperationResult> IgnoreAsync(string key, string displayName) => SaveChangeAsync(entries =>
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var name = string.IsNullOrWhiteSpace(displayName) ? key : displayName;
        if (entries.TryGetValue(key, out var existing) && string.Equals(existing, name, StringComparison.Ordinal))
            return false;

        entries[key] = name;
        return true;
    });

    public Task<OperationResult> AllowAsync(string key, string? fallbackKey = null, string? legacyKey = null) => SaveChangeAsync(entries =>
    {
        var removed = entries.Remove(key);
        if (fallbackKey is not null)
            removed |= entries.Remove(fallbackKey);
        if (legacyKey is not null)
            removed |= entries.Remove(legacyKey);
        return removed;
    });

    // Readers keep the last saved list while a write is in progress. Start the next change from that write's outcome.
    private async Task<OperationResult> SaveChangeAsync(Func<Dictionary<string, string>, bool> change)
    {
        await _writer.WaitAsync();
        try
        {
            Dictionary<string, string> snapshot;
            lock (_lock)
                snapshot = new Dictionary<string, string>(EnsureLoaded(), StringComparer.OrdinalIgnoreCase);

            if (!change(snapshot))
                return OperationResult.Succeeded();

            var result = await preferences.SetPreferenceAsync(UserPreferenceKeys.IgnoredAppUpdates, snapshot);
            if (!result.Success)
                return result;

            lock (_lock)
                _entries = snapshot;
        }
        finally
        {
            _writer.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return OperationResult.Succeeded();
    }

    private Dictionary<string, string> EnsureLoaded()
    {
        if (_entries is not null)
            return _entries;

        var saved = preferences.GetPreference<Dictionary<string, string>?>(UserPreferenceKeys.IgnoredAppUpdates, null);
        _entries = saved is not null
            ? new Dictionary<string, string>(saved, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        return _entries;
    }
}
