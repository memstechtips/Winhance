using System.Runtime.InteropServices;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

// winget's msstore source reports every package as Version Unknown, so the Store's own catalog and the Windows 11
// Store CLI are the only places a Store-only app's update can be read. displaycatalog is anonymous and carries exact
// versions, while store.exe also sees gradual-rollout and Insider-ring updates.
internal sealed class StoreCatalogService(
    HttpClient httpClient,
    IWindowsRegistryService registry,
    IInteractiveUserService interactiveUser,
    IFileSystemService fileSystem,
    ILogService logService) : IStoreCatalogService
{
    private const string Endpoint = "https://displaycatalog.mp.microsoft.com/v7.0/products";
    private const int MaxBigIdsPerRequest = 20;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan CliTimeout = TimeSpan.FromSeconds(10);

    public async Task<IReadOnlyDictionary<string, StoreCatalogUpdate>> GetUpdatesAsync(IReadOnlyList<StoreCatalogApp> apps, CancellationToken cancellationToken = default)
    {
        var catalogTask = GetCatalogUpdatesAsync(apps, cancellationToken);
        var cliTask = GetCliUpdatesAsync(cancellationToken);
        await Task.WhenAll(catalogTask, cliTask).ConfigureAwait(false);

        return MergeUpdates(catalogTask.Result, cliTask.Result);
    }

    internal static IReadOnlyDictionary<string, StoreCatalogUpdate> MergeUpdates(
        IReadOnlyDictionary<string, StoreCatalogUpdate> catalog,
        IReadOnlyDictionary<string, StoreCatalogUpdate> cli)
    {
        var updates = new Dictionary<string, StoreCatalogUpdate>(catalog, StringComparer.OrdinalIgnoreCase);
        foreach (var (familyName, update) in cli)
            updates.TryAdd(familyName, update);

        return updates;
    }

    public async Task<IReadOnlyDictionary<string, StoreCatalogUpdate>> GetCatalogUpdatesAsync(IReadOnlyList<StoreCatalogApp> apps, CancellationToken cancellationToken = default)
    {
        var updates = new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase);
        if (apps.Count == 0)
            return updates;

        try
        {
            var installed = InstalledStoreVersions.Read(registry);
            var available = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
            var distinctIds = apps.Select(a => a.StoreId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            foreach (var batch in distinctIds.Chunk(MaxBigIdsPerRequest))
            {
                var batchAvailable = await FetchCatalogBatchAsync(batch, cancellationToken).ConfigureAwait(false);
                foreach (var (familyName, version) in batchAvailable)
                {
                    if (!available.TryGetValue(familyName, out var existing) || version > existing)
                        available[familyName] = version;
                }
            }

            foreach (var app in apps)
            {
                if (available.TryGetValue(app.FamilyName, out var pick) && installed.TryGetValue(app.FamilyName, out var current) && pick > current)
                    updates[app.FamilyName] = new StoreCatalogUpdate(PackedVersion.ToDotted(current), PackedVersion.ToDotted(pick));
            }

            return updates;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logService.LogWarning($"Store catalog check failed: {ex.Message}");
            return new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private async Task<Dictionary<string, ulong>> FetchCatalogBatchAsync(string[] storeIds, CancellationToken cancellationToken)
    {
        var ids = string.Join(',', storeIds);
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(RequestTimeout);

            using var response = await httpClient.GetAsync($"{Endpoint}?bigIds={ids}&market=US&languages=en-us", limit.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                logService.LogWarning($"Store catalog answered HTTP {(int)response.StatusCode}");
                return new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
            }

            await using var body = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            return StoreCatalogPackages.PickVersionByFamily(body, OsArchitecture, PackedVersion.FromVersion(Environment.OSVersion.Version));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logService.LogWarning($"Store catalog check failed: {ex.Message}");
            return new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public async Task<IReadOnlyDictionary<string, StoreCatalogUpdate>> GetCliUpdatesAsync(CancellationToken cancellationToken = default)
    {
        var exePath = StoreCliUpdates.FindExecutablePath(interactiveUser, fileSystem);
        if (exePath is null)
            return new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(CliTimeout);

            var result = await interactiveUser.RunProcessAsShellUserAsync(
                exePath,
                "updates --format jsonl",
                cancellationToken: limit.Token,
                timeoutMs: (int)CliTimeout.TotalMilliseconds).ConfigureAwait(false);
            if (result is null)
            {
                logService.LogDebug("Store CLI update check skipped: no interactive shell user token.");
                return new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase);
            }
            if (result.ExitCode != 0)
            {
                logService.LogDebug($"Store CLI exited with code {result.ExitCode}");
                return new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase);
            }

            var updates = StoreCliUpdates.ParseJsonLines(result.StandardOutput);
            logService.LogDebug($"Store CLI found {updates.Count} update(s)");
            return updates;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logService.LogWarning($"Store CLI update check failed: {ex.Message}");
            return new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string OsArchitecture => RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();
}
