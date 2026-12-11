using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.SoftwareApps.Interfaces;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal sealed class IgnoredAppUpdatesService(IUserPreferencesService preferences) : IIgnoredAppUpdatesService
{
    private readonly object _lock = new();
    private Dictionary<string, string>? _entries;

    public event EventHandler? Changed;

    public bool IsIgnored(string? key, string? fallbackKey = null)
    {
        lock (_lock)
        {
            var entries = EnsureLoaded();
            return (!string.IsNullOrWhiteSpace(key) && entries.ContainsKey(key))
                || (!string.IsNullOrWhiteSpace(fallbackKey) && entries.ContainsKey(fallbackKey));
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

    public async Task IgnoreAsync(string key, string displayName)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        Dictionary<string, string> snapshot;
        var name = string.IsNullOrWhiteSpace(displayName) ? key : displayName;
        lock (_lock)
        {
            var entries = EnsureLoaded();
            if (entries.TryGetValue(key, out var existing) && string.Equals(existing, name, StringComparison.Ordinal))
                return;

            entries[key] = name;
            snapshot = new Dictionary<string, string>(entries, StringComparer.OrdinalIgnoreCase);
        }

        await preferences.SetPreferenceAsync(UserPreferenceKeys.IgnoredAppUpdates, snapshot);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task AllowAsync(string key, string? fallbackKey = null)
    {
        Dictionary<string, string> snapshot;
        var removed = false;
        lock (_lock)
        {
            var entries = EnsureLoaded();
            if (!string.IsNullOrWhiteSpace(key))
                removed |= entries.Remove(key);
            if (!string.IsNullOrWhiteSpace(fallbackKey))
                removed |= entries.Remove(fallbackKey);

            if (!removed)
                return;

            snapshot = new Dictionary<string, string>(entries, StringComparer.OrdinalIgnoreCase);
        }

        await preferences.SetPreferenceAsync(UserPreferenceKeys.IgnoredAppUpdates, snapshot);
        Changed?.Invoke(this, EventArgs.Empty);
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
