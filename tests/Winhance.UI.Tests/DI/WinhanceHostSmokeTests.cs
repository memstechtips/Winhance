using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Infrastructure.Extensions.DI;
using Winhance.UI.Features.Common.Extensions.DI;
using Winhance.UI.Features.SoftwareApps.Services;
using Xunit;

namespace Winhance.UI.Tests.DI;

// Builds the exact containers the app builds (both the full UI CompositionRoot and the Infrastructure-only headless CLI
// host with ValidateOnBuild + ValidateScopes on), so a service registered with an unsatisfied dependency fails here.
// Infrastructure registers NonInteractiveInstallConsent via TryAddSingleton<IInstallConsent, ...>, and UI overrides it
// with DialogInstallConsent.
public class WinhanceHostSmokeTests
{
    [Fact]
    public void ProductionHost_BuildsWithFullGraphValidation()
    {
        var build = () =>
        {
            using var services = CompositionRoot.BuildWinhanceServices();
        };

        build.Should().NotThrow();
    }

    [Fact]
    public void HeadlessInfrastructureHost_ValidateOnBuild_ResolvesHeadlessCliService()
    {
        using var services = new ServiceCollection()
            .AddInfrastructureServices()
            .BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });

        services.GetRequiredService<IHeadlessCliService>().Should().NotBeNull();
        services.GetRequiredService<IInstallConsent>().GetType().Name.Should().Be("NonInteractiveInstallConsent");
    }

    [Fact]
    public void ProductionHost_ConfigureServices_OverridesInstallConsentWithDialogInstallConsent()
    {
        var services = new ServiceCollection().ConfigureWinhanceServices();

        services.Last(d => d.ServiceType == typeof(IInstallConsent))
            .ImplementationType.Should().Be<DialogInstallConsent>();
    }
}
