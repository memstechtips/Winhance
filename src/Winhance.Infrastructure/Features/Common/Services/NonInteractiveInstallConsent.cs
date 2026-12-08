using Winhance.Core.Features.SoftwareApps.Interfaces;

namespace Winhance.Infrastructure.Features.Common.Services;

internal sealed class NonInteractiveInstallConsent : IInstallConsent
{
    public Task<bool> AllowUpdatePolicyChangeAsync(string appName) => Task.FromResult(false);
}
