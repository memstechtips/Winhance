using System.Text.Json;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal static class StoreCliUpdates
{
    internal static string? FindExecutablePath(IInteractiveUserService interactiveUser, IFileSystemService fileSystem)
    {
        var localAppData = interactiveUser.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            return null;
        var path = Path.Combine(localAppData, "Microsoft", "WindowsApps", "store.exe");
        return fileSystem.FileExists(path) ? path : null;
    }

    internal static Dictionary<string, StoreCatalogUpdate> ParseJsonLines(string stdout)
    {
        var updates = new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(stdout))
            return updates;

        foreach (var rawLine in stdout.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
                continue;

            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    continue;

                if (!root.TryGetProperty("type", out var typeProp)
                    || typeProp.ValueKind != JsonValueKind.String
                    || !string.Equals(typeProp.GetString(), "item", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                    continue;

                if (!data.TryGetProperty("status", out var statusProp)
                    || statusProp.ValueKind != JsonValueKind.String
                    || !string.Equals(statusProp.GetString(), "StoreUpdateAvailable", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!data.TryGetProperty("packageId", out var packageIdProp)
                    || packageIdProp.ValueKind != JsonValueKind.String)
                    continue;

                var packageId = packageIdProp.GetString()?.Trim();
                if (string.IsNullOrEmpty(packageId))
                    continue;

                string? installedVersion = null;
                if (data.TryGetProperty("version", out var versionProp) && versionProp.ValueKind == JsonValueKind.String)
                {
                    var v = versionProp.GetString()?.Trim();
                    if (!string.IsNullOrEmpty(v) && !string.Equals(v, "Unknown", StringComparison.OrdinalIgnoreCase))
                        installedVersion = v;
                }

                string? storeId = null;
                if (data.TryGetProperty("storeId", out var storeIdProp) && storeIdProp.ValueKind == JsonValueKind.String)
                {
                    var s = storeIdProp.GetString()?.Trim();
                    if (!string.IsNullOrEmpty(s))
                        storeId = s;
                }

                updates[packageId] = new StoreCatalogUpdate(installedVersion, null, storeId);
            }
            catch (JsonException)
            {
                // Skip non-JSON or malformed lines from CLI output.
            }
        }

        return updates;
    }
}
