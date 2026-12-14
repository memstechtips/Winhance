using System.Net;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Winhance.Core.Features.Autounattend.Interfaces;
using Winhance.Core.Features.Common.Events;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Customize.Interfaces;
using Winhance.Core.Features.Optimize.Interfaces;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.WimUtil.Interfaces;
using Winhance.Infrastructure.Features.Autounattend.Services;
using Winhance.Infrastructure.Features.Common.Catalog;
using Winhance.Infrastructure.Features.Common.Events;
using Winhance.Infrastructure.Features.Common.Services;
using Winhance.Infrastructure.Features.Customize.Services;
using Winhance.Infrastructure.Features.Optimize.Services;
using Winhance.Infrastructure.Features.SoftwareApps.Services;
using Winhance.Infrastructure.Features.SoftwareApps.Services.WinGet;
using Winhance.Infrastructure.Features.WimUtil.Services;

namespace Winhance.Infrastructure.Extensions.DI;

public static class InfrastructureServicesExtensions
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddSingleton<IConfigImportState, ConfigImportState>();
        services.AddSingleton<IProcessExecutor, ProcessExecutor>();
        services.AddSingleton<ILogService, Winhance.Core.Features.Common.Services.LogService>();
        services.AddSingleton<IInteractiveUserService, InteractiveUserService>();
        services.AddSingleton<ISystemInfoProvider, SystemInfoProvider>();
        services.AddSingleton<IWindowsRegistryService, WindowsRegistryService>();

        services.AddSingleton<IWindowsVersionService, WindowsVersionService>();
        services.AddSingleton<IWindowsUIManagementService, WindowsUIManagementService>();

        services.AddSingleton<IUserPreferencesService, UserPreferencesService>();

        services.AddSingleton<INewBadgeService, NewBadgeService>();
        services.AddSingleton<ISupportAskSchedule, SupportAskSchedule>();

        services.AddSingleton<ILocalizationService, LocalizationService>();

        services.AddSingleton<IEventBus, EventBus>();

        services.AddSingleton<IFileSystemService, FileSystemService>();
        services.AddSingleton<IPortableDataCopy, Winhance.Infrastructure.Features.Common.Utilities.PortableDataCopy>();

        services.AddSingleton<IPowerSchemeOperations, PowerSchemeOperations>();

        // Power-plan activation orchestration (six leaf deps, no PowerService/IStateWriter reference so it
        // is DI-cycle-safe). Consumed by WindowsStateWriter.ActivatePowerPlan.
        services.AddSingleton<IPowerPlanActivationService, PowerPlanActivationService>();

        services.AddSingleton<IExplorerWindowManager, ExplorerWindowManager>();

        services.AddSingleton<IChangeHistoryService, ChangeHistoryService>();

        services.AddSingleton<ISystemParametersService, SystemParametersService>();
        services.AddSingleton<IServiceStartControl, ServiceStartControl>();

        services.AddSingleton<IPowerShellRunner, Winhance.Infrastructure.Features.Common.Utilities.PowerShellRunner>();

        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IDriverCategorizer,
            Winhance.Infrastructure.Features.WimUtil.Helpers.DriverCategorizer>();

        // power-plan-selection is NOT registered as an apply handler, so the apply funnel falls through to the
        // catalog engine (ApplyRequestResolver -> PowerPlanEffect -> WindowsStateWriter.ActivatePowerPlan ->
        // IPowerPlanActivationService.EnsureActivatedAsync).
        services.AddSingleton<ISpecialSettingHandlerRegistry>(sp =>
            new SpecialSettingHandlerRegistry(() => new Dictionary<string, ISpecialSettingHandler>
            {
                ["updates-policy-mode"]  = sp.GetRequiredService<UpdateService>(),
            }));
        services.AddSingleton<IOptionProviderRegistry>(sp =>
            new OptionProviderRegistry(() => sp.GetServices<IOptionProvider>()));
        // Pending Explorer restart state (observed by the bottom bar; cleared by ExplorerRestartService)
        services.AddSingleton<IPendingRestartService, PendingRestartService>();

        // The single owner of restarting Explorer (single-flight, elevation-safe relaunch)
        services.AddSingleton<IExplorerRestartService, ExplorerRestartService>();

        services.AddSingleton<IProcessRestartManager, ProcessRestartManager>();
        services.AddSingleton<IPowerCfgApplier, PowerCfgApplier>();
        services.AddSingleton<IRecommendedSettingsApplier, RecommendedSettingsApplier>();
        services.AddSingleton<IBulkSettingsActionService, BulkSettingsActionService>();
        services.AddSingleton<ISettingApplicationService, SettingApplicationService>();

        // Catalog detection context: a factory, because each detection batch needs a fresh
        // context to hold its own pre-fetched async reads.
        services.AddSingleton<ISystemDetectionContextFactory, SystemDetectionContextFactory>();
        services.AddSingleton<ICatalogDetectionService, CatalogDetectionService>();
        services.AddSingleton<ICatalogSettingStateProvider, CatalogSettingStateProvider>();
        services.AddSingleton<IRegImportService, RegImportService>();
        services.AddSingleton<INetworkAdapters, NetworkAdapters>();
        services.AddSingleton<IDnsSettingsService, DnsSettingsService>();
        services.AddSingleton<IStateWriter, WindowsStateWriter>();
        services.AddSingleton<IAsyncEffectRunner, WindowsAsyncEffectRunner>();

        services.AddSingleton<IComboBoxResolver, ComboBoxResolver>();

        services.AddSingleton<IHardwareDetectionService, HardwareDetectionService>();

        services.AddSingleton<IPowerSettingsQueryService, PowerSettingsQueryService>();
        services.AddSingleton<ICatalogPowerExistenceFilter, CatalogPowerExistenceFilter>();
        services.AddSingleton<ICatalogSettingsRegistry, CatalogSettingsRegistry>();

        // One COM adapter, two contracts: Winhance's own tasks, and the state of tasks Windows owns.
        services.AddSingleton<ScheduledTaskService>();
        services.AddSingleton<IScheduledTaskService>(sp => sp.GetRequiredService<ScheduledTaskService>());
        services.AddSingleton<IScheduledTaskStateService>(sp => sp.GetRequiredService<ScheduledTaskService>());
        services.AddSingleton<ISystemRestorePointWriter, NativeSystemRestorePointWriter>();
        services.AddSingleton<ISystemBackupService, SystemBackupService>();
        services.AddSingleton<ISystemRestoreService, SystemRestoreService>();
        services.AddSingleton<IVersionService, VersionService>();
        services.AddSingleton<ISponsorsService, SponsorsService>();

        services.AddSingleton<IBackgroundTaskService, BackgroundTaskService>();
        services.AddSingleton<IScriptMigrationService, ScriptMigrationService>();
        services.AddSingleton<IRemovalScriptUpdateService, RemovalScriptUpdateService>();

        services.AddSingleton<TaskProgressService>();
        services.AddSingleton<ITaskProgressService>(sp => sp.GetRequiredService<TaskProgressService>());
        services.AddSingleton<IMultiScriptProgressService>(sp => sp.GetRequiredService<TaskProgressService>());

        services.AddSingleton<IConfigurationApplicationBridgeService, ConfigurationApplicationBridgeService>();
        services.AddSingleton<ISettingSnapshotSource, SettingSnapshotSource>();
        services.AddSingleton<IConfigFileWriter, ConfigFileWriter>();
        services.AddSingleton<IFileStore, FileStore>();
        services.AddSingleton<IAutounattendWriter, AutounattendWriter>();
        services.AddSingleton<IAutounattendReader, AutounattendReader>();
        services.AddSingleton<IBuilderSeedSource, BuilderSeedSource>();

        services.AddSingleton<IPolicyCleanupService, PolicyCleanupService>();

        services.AddSingleton<IConfigMigrationService, ConfigMigrationService>();
        services.TryAddSingleton<IInstallConsent, NonInteractiveInstallConsent>();
        services.AddSingleton<IHeadlessCliService, HeadlessCliService>();

        services.AddSingleton<IDismProcessRunner, DismProcessRunner>();

        services.AddSingleton<IDismImageInfoReader, DismImageInfoReader>();
        services.AddSingleton<IWimImageService, WimImageService>();
        services.AddSingleton<IVirtualDiskNative, VirtualDiskNative>();
        services.AddSingleton<IIsoImageReader, VirtualDiskIsoImageReader>();
        services.AddSingleton<Func<IFileSystemImageWrapper>>(_ => () => new Imapi2FileSystemImage());
        services.AddSingleton<IIsoImageWriter, Imapi2IsoImageWriter>();
        services.AddSingleton<IFileCopyNative, FileCopyNative>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IMediaCopier, MediaCopier>();
        services.AddSingleton<IWmiApi, WmiManagementApi>();
        services.AddSingleton<IStorageOperations, WmiStorageService>();
        services.AddSingleton<IUsbMediaWriter, StorageApiUsbMediaWriter>();
        services.AddSingleton<IIsoService, IsoService>();
        services.AddSingleton<IWimFileExtractor, WimgApiFileExtractor>();
        services.AddSingleton<ISecureBootDatabase, FirmwareSecureBootDatabase>();
        services.AddSingleton<IBootManagerService, BootManagerService>();
        services.AddSingleton<IDriverInstallStepWriter, DriverInstallStepWriter>();
        services.AddSingleton<IUpdateInstallStepWriter, UpdateInstallStepWriter>();
        services.AddSingleton<IAuthenticodeVerifier, AuthenticodeVerifier>();
        services.AddSingleton<IWindowsUpdateListService, WindowsUpdateListService>();
        services.AddSingleton<IWindowsUpdateStager, WindowsUpdateStager>();
        services.AddSingleton<IAnswerFileValidator, AnswerFileValidator>();
        services.AddSingleton<IWimCustomizationService, WimCustomizationService>();
        services.AddSingleton<IOfflineServicingService, OfflineServicingService>();
        services.AddSingleton<IRegistryHiveNative, RegistryHiveNative>();
        services.AddSingleton<IOfflineHiveLoader, OfflineHiveLoader>();
        services.AddSingleton<IOfflineAppRemover, OfflineAppRemover>();
        services.AddSingleton<IOfflineSettingsApplier, OfflineSettingsApplier>();
        services.AddSingleton<IAppStagingService, AppStagingService>();
        services.AddSingleton<IWinhancementsScriptBuilder, WinhancementsScriptBuilder>();
        services.AddSingleton<VolumeLabelService>();
        services.AddSingleton<IOptionProvider>(sp => sp.GetRequiredService<VolumeLabelService>());

        services.TryAddSingleton<HttpClient>();

        return services
            .AddCustomizationServices()
            .AddOptimizationServices()
            .AddSoftwareAppServices();
    }

    private static IServiceCollection AddCustomizationServices(this IServiceCollection services)
    {
        services.AddSingleton<WindowsThemeService>();
        services.AddSingleton<IWindowsThemeService>(sp => sp.GetRequiredService<WindowsThemeService>());
        services.AddSingleton<IOptionProvider>(sp => sp.GetRequiredService<WindowsThemeService>());
        services.AddSingleton<IDesktopSlideshow, DesktopSlideshow>();

        services.AddSingleton<TimeRegionLanguageService>();
        services.AddSingleton<IOptionProvider>(sp => sp.GetRequiredService<TimeRegionLanguageService>());

        return services;
    }

    private static IServiceCollection AddOptimizationServices(this IServiceCollection services)
    {
        services.AddSingleton<PowerService>();
        services.AddSingleton<IPowerService>(sp => sp.GetRequiredService<PowerService>());
        services.AddSingleton<IOptionProvider>(sp => sp.GetRequiredService<PowerService>());

        services.AddSingleton<UpdateService>();

        return services;
    }

    private static IServiceCollection AddSoftwareAppServices(this IServiceCollection services)
    {
        services.AddSingleton<IWindowsAppsService, WindowsAppsService>();
        services.AddSingleton<IExternalAppsService, ExternalAppsService>();
        services.AddSingleton<IInstallOptionsService, InstallOptionsService>();
        services.AddSingleton<IIgnoredAppUpdatesService, IgnoredAppUpdatesService>();
        services.AddSingleton<IAppInstallationService, AppInstallationService>();
        services.AddSingleton<IWindowsAppUninstallService, WindowsAppUninstallService>();

        services.AddSingleton<IAppxPackageSource, AppxPackageSource>();
        services.AddSingleton<IDismComponentReader, DismComponentReader>();

        services.AddSingleton<IAppxIconSource, AppxIconSource>();

        services.AddSingleton<IRepoIconSource, RepoIconSource>();
        services.AddSingleton<IIconManifestService, IconManifestService>();

        services.AddSingleton<IAppIconResolver, AppIconResolver>();

        services.AddSingleton<WinGetComSession>();
        services.AddSingleton<IWinGetBootstrapper, WinGetBootstrapper>();
        services.AddSingleton<IWinGetDetectionService, WinGetDetectionService>();
        services.AddSingleton<IWinGetPackageInstaller, WinGetPackageInstaller>();

        services.AddSingleton<IChocolateyService, ChocolateyService>();

        services.AddSingleton<IExternalAppUninstallService, ExternalAppUninstallService>();
        services.AddSingleton<IInstalledAppsService, InstalledAppsService>();
        services.AddSingleton<IStoreCatalogService>(sp => new StoreCatalogService(
            new HttpClient(new HttpClientHandler
            { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate }),
            sp.GetRequiredService<IWindowsRegistryService>(),
            sp.GetRequiredService<IInteractiveUserService>(),
            sp.GetRequiredService<IFileSystemService>(),
            sp.GetRequiredService<ILogService>()));

        services.AddSingleton<IDirectDownloadService, DirectDownloadService>();
        services.AddSingleton<IStagedAppInstaller, StagedAppInstaller>();

        services.AddSingleton<ILegacyCapabilityService, LegacyCapabilityService>();
        services.AddSingleton<IOptionalFeatureService, OptionalFeatureService>();
        services.AddSingleton<IServicingSession, ServicingSession>();

        services.AddSingleton<IBloatRemovalService, BloatRemovalService>();

        return services;
    }
}
