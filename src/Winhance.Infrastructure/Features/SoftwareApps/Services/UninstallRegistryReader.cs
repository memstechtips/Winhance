using System.Globalization;
using Winhance.Core.Features.Common.Interfaces;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

// One key under an Uninstall root. DisplayName and UninstallString are empty when the key has none.
internal sealed record UninstallEntry(string KeyName, bool PerUser, string DisplayName, string UninstallString)
{
    public bool IsSystemComponent { get; init; }

    public bool IsUpdate { get; init; }

    public bool IsListed =>
        !string.IsNullOrWhiteSpace(DisplayName) && !string.IsNullOrWhiteSpace(UninstallString) && !IsSystemComponent && !IsUpdate;

    public string? Publisher { get; init; }

    public string? Version { get; init; }

    public DateTime? InstalledOn { get; init; }

    public long? SizeBytes { get; init; }
}

internal static class UninstallRegistryReader
{
    internal const string WebViewKey = "Microsoft EdgeWebView";
    private const string WebViewClient = @"\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
    internal const string Machine = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    internal const string Machine32 = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
    internal const string User = @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    private static readonly HashSet<string> UpdateReleaseTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Update", "Hotfix", "Security Update", "Service Pack",
    };

    private static readonly (string Root, bool PerUser)[] Roots = [(Machine, false), (Machine32, false), (User, true)];

    // The rows Programs and Features lists: a name and an uninstall command, not a system component, not an update
    // hanging off another program. EstimatedSize is in KB; InstallDate is yyyyMMdd text.
    internal static IReadOnlyList<UninstallEntry> Read(IWindowsRegistryService registry) => Listed(registry, Keys(registry));

    // Every key, hidden ones included, machine keys before the user's: detection matches on key names Programs and
    // Features never shows, and an uninstall takes the first matching key that has a command.
    internal static IEnumerable<UninstallEntry> ReadAll(IWindowsRegistryService registry) => Keys(registry).Select(key => key.Entry);

    // Both lists from one walk of the keys.
    internal static (IReadOnlyList<UninstallEntry> All, IReadOnlyList<UninstallEntry> Listed) ReadBoth(IWindowsRegistryService registry)
    {
        var keys = Keys(registry).ToList();
        return (keys.Select(key => key.Entry).ToList(), Listed(registry, keys));
    }

    private static IReadOnlyList<UninstallEntry> Listed(IWindowsRegistryService registry, IEnumerable<(string Path, UninstallEntry Entry)> keys) =>
        keys
            .Where(key => key.Entry.IsListed)
            .Select(key => key.Entry with
            {
                DisplayName = key.Entry.DisplayName.Trim(),
                Publisher = Text(registry.GetValue(key.Path, "Publisher")),
                Version = ReadVersion(registry, key.Path, key.Entry),
                InstalledOn = DateTime.TryParseExact(Text(registry.GetValue(key.Path, "InstallDate")), "yyyyMMdd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null,
                SizeBytes = registry.GetValue(key.Path, "EstimatedSize") is int kb and > 0 ? kb * 1024L : null,
            })
            .ToList();

    private static IEnumerable<(string Path, UninstallEntry Entry)> Keys(IWindowsRegistryService registry)
    {
        foreach (var (root, perUser) in Roots)
        {
            foreach (var keyName in registry.GetSubKeyNames(root))
            {
                var path = $@"{root}\{keyName}";
                yield return (path, new UninstallEntry(
                    keyName,
                    perUser,
                    registry.GetValue(path, "DisplayName") as string ?? string.Empty,
                    registry.GetValue(path, "UninstallString") as string ?? string.Empty)
                {
                    IsSystemComponent = registry.GetValue(path, "SystemComponent") is 1,
                    IsUpdate = registry.GetValue(path, "ParentKeyName") is string { Length: > 0 }
                        || (registry.GetValue(path, "ReleaseType") is string releaseType && UpdateReleaseTypes.Contains(releaseType)),
                });
            }
        }
    }

    // WinGet and Apps & Features can both repeat an old DisplayVersion after an Evergreen
    // update. Edge Update records the runtime version separately for each installation scope.
    private static string? ReadVersion(IWindowsRegistryService registry, string path, UninstallEntry entry)
    {
        var display = Text(registry.GetValue(path, "DisplayVersion"));
        if (!entry.KeyName.Equals(WebViewKey, StringComparison.OrdinalIgnoreCase))
            return display;

        var root = entry.PerUser ? @"HKEY_CURRENT_USER\Software"
            : Environment.Is64BitOperatingSystem ? @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node" : @"HKEY_LOCAL_MACHINE\SOFTWARE";
        var registered = Text(registry.GetValue(root + WebViewClient, "pv"));
        return Version.TryParse(registered, out var runtime) && runtime.Revision >= 0 && runtime.Major > 0
            && (!Version.TryParse(display, out var listed) || runtime > listed) ? registered : display;
    }

    private static string? Text(object? value) => value is string s && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;
}
