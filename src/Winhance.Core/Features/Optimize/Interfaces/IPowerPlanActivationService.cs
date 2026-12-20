namespace Winhance.Core.Features.Optimize.Interfaces;

// Leaf of IStateWriter (no PowerService back-reference) so DI stays cycle-safe.
public interface IPowerPlanActivationService
{
    // Final activated GUID can differ from requested when imported/duplicated under a new GUID.
    Task<(bool Success, string ActivatedGuid)> EnsureActivatedAsync(string powerPlanGuid, string? planName = null);
}
