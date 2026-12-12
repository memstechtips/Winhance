using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Winhance.Core.Features.Common.Events;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Customize.Interfaces;
using Winhance.Core.Features.Optimize.Interfaces;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Infrastructure.Features.Common.Catalog;
using Winhance.Infrastructure.Features.Common.Events;
using Winhance.Infrastructure.Features.Common.Services;
using Winhance.Infrastructure.Features.Customize.Services;
using Winhance.Infrastructure.Features.Optimize.Services;
using Winhance.Infrastructure.Features.SoftwareApps.Services;
using Winhance.Infrastructure.Features.SoftwareApps.Services.WinGet;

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

        services.AddSingleton<IInitializationService, Winhance.Core.Features.Common.Services.InitializationService>();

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
        services.AddSingleton<IAutounattendWriter, Winhance.Infrastructure.Features.Autounattend.Services.AutounattendWriter>();
        services.AddSingleton<IAutounattendReader, Winhance.Infrastructure.Features.Autounattend.Services.AutounattendReader>();
        services.AddSingleton<IBuilderSeedSource, BuilderSeedSource>();

        services.AddSingleton<IPolicyCleanupService, PolicyCleanupService>();

        services.AddSingleton<IConfigMigrationService, ConfigMigrationService>();
        services.TryAddSingleton<IInstallConsent, NonInteractiveInstallConsent>();
        services.AddSingleton<IHeadlessCliService, HeadlessCliService>();

        services.AddSingleton<IDismProcessRunner, DismProcessRunner>();

        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IDismImageInfoReader,
            Winhance.Infrastructure.Features.WimUtil.Services.DismImageInfoReader>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IWimImageService,
            Winhance.Infrastructure.Features.WimUtil.Services.WimImageService>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IVirtualDiskNative,
            Winhance.Infrastructure.Features.WimUtil.Services.VirtualDiskNative>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IIsoImageReader,
            Winhance.Infrastructure.Features.WimUtil.Services.VirtualDiskIsoImageReader>();
        services.AddSingleton<Func<Winhance.Infrastructure.Features.WimUtil.Services.IFileSystemImageWrapper>>(
            _ => () => new Winhance.Infrastructure.Features.WimUtil.Services.Imapi2FileSystemImage());
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IIsoImageWriter,
            Winhance.Infrastructure.Features.WimUtil.Services.Imapi2IsoImageWriter>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IFileCopyNative,
            Winhance.Infrastructure.Features.WimUtil.Services.FileCopyNative>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IMediaCopier,
            Winhance.Infrastructure.Features.WimUtil.Services.MediaCopier>();
        services.AddSingleton<Winhance.Infrastructure.Features.Common.Services.IWmiApi,
            Winhance.Infrastructure.Features.Common.Services.WmiManagementApi>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IStorageOperations,
            Winhance.Infrastructure.Features.WimUtil.Services.WmiStorageService>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IUsbMediaWriter,
            Winhance.Infrastructure.Features.WimUtil.Services.StorageApiUsbMediaWriter>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IIsoService,
            Winhance.Infrastructure.Features.WimUtil.Services.IsoService>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IWimFileExtractor,
            Winhance.Infrastructure.Features.WimUtil.Services.WimgApiFileExtractor>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.ISecureBootDatabase,
            Winhance.Infrastructure.Features.WimUtil.Services.FirmwareSecureBootDatabase>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IBootManagerService,
            Winhance.Infrastructure.Features.WimUtil.Services.BootManagerService>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IDriverInstallStepWriter,
            Winhance.Infrastructure.Features.WimUtil.Services.DriverInstallStepWriter>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IUpdateInstallStepWriter,
            Winhance.Infrastructure.Features.WimUtil.Services.UpdateInstallStepWriter>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IAuthenticodeVerifier,
            Winhance.Infrastructure.Features.WimUtil.Services.AuthenticodeVerifier>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IWindowsUpdateListService,
            Winhance.Infrastructure.Features.WimUtil.Services.WindowsUpdateListService>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IWindowsUpdateStager,
            Winhance.Infrastructure.Features.WimUtil.Services.WindowsUpdateStager>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IAnswerFileValidator,
            Winhance.Infrastructure.Features.WimUtil.Services.AnswerFileValidator>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IWimCustomizationService,
            Winhance.Infrastructure.Features.WimUtil.Services.WimCustomizationService>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IOfflineServicingService,
            Winhance.Infrastructure.Features.WimUtil.Services.OfflineServicingService>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IRegistryHiveNative,
            Winhance.Infrastructure.Features.WimUtil.Services.RegistryHiveNative>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IOfflineHiveLoader,
            Winhance.Infrastructure.Features.WimUtil.Services.OfflineHiveLoader>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IOfflineAppRemover,
            Winhance.Infrastructure.Features.WimUtil.Services.OfflineAppRemover>();
        services.AddSingleton<Winhance.Infrastructure.Features.WimUtil.Services.IOfflineSettingsApplier,
            Winhance.Infrastructure.Features.WimUtil.Services.OfflineSettingsApplier>();
        services.AddSingleton<Winhance.Core.Features.WimUtil.Interfaces.IAppStagingService,
            Winhance.Infrastructure.Features.WimUtil.Services.AppStagingService>();
        services.AddSingleton<Winhance.Core.Features.Autounattend.Interfaces.IWinhancementsScriptBuilder,
            Winhance.Infrastructure.Features.Autounattend.Services.WinhancementsScriptBuilder>();
        services.AddSingleton<Winhance.Infrastructure.Features.Autounattend.Services.VolumeLabelService>();
        services.AddSingleton<IOptionProvider>(sp =>
            sp.GetRequiredService<Winhance.Infrastructure.Features.Autounattend.Services.VolumeLabelService>());

        services.TryAddSingleton<System.Net.Http.HttpClient>();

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
            new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler
            { AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate }),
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
