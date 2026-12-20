using Winhance.Core.Features.SoftwareApps.Models;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

internal enum StoreCheckStatus { Skipped, Complete, Failed }

// A failed batch can still leave offers from other batches. Only a complete check can rule out an update.
internal sealed record StoreUpdateCheck(
    IReadOnlyDictionary<string, StoreCatalogUpdate> Updates,
    StoreCheckStatus Status = StoreCheckStatus.Complete)
{
    internal static StoreUpdateCheck Skipped { get; } = new(new Dictionary<string, StoreCatalogUpdate>(), StoreCheckStatus.Skipped);
    internal static StoreUpdateCheck Failed { get; } = new(new Dictionary<string, StoreCatalogUpdate>(), StoreCheckStatus.Failed);
}

internal interface IStoreCatalogService
{
    Task<StoreUpdateCheck> GetCatalogUpdatesAsync(IReadOnlyList<StoreCatalogApp> apps, CancellationToken cancellationToken = default);

    Task<StoreUpdateCheck> GetCliUpdatesAsync(CancellationToken cancellationToken = default);
}
