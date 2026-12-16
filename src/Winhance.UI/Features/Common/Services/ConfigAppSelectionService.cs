using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.SoftwareApps.ViewModels;

namespace Winhance.UI.Features.Common.Services;

public class ConfigAppSelectionService : IConfigAppSelectionService
{
    private readonly ILogService _logService;
    private readonly IWindowsAppsItemsProvider _windowsAppsVM;
    private readonly IExternalAppsItemsProvider _externalAppsVM;

    public ConfigAppSelectionService(
        ILogService logService,
        IWindowsAppsItemsProvider windowsAppsVM,
        IExternalAppsItemsProvider externalAppsVM)
    {
        _logService = logService;
        _windowsAppsVM = windowsAppsVM;
        _externalAppsVM = externalAppsVM;
    }

    public async Task SelectWindowsAppsFromConfigAsync(ConfigSection windowsAppsSection)
    {
        if (!_windowsAppsVM.IsInitialized)
            await _windowsAppsVM.LoadItemsAsync();

        _windowsAppsVM.ChangeSelection(() =>
        {
            foreach (var vmItem in _windowsAppsVM.Items)
                vmItem.IsSelected = false;

            if (windowsAppsSection?.Items != null)
            {
                foreach (var configItem in windowsAppsSection.Items)
                {
                    var vmItem = FindMatchingWindowsApp(_windowsAppsVM.Items, configItem);
                    if (vmItem != null)
                        vmItem.IsSelected = configItem.IsSelected ?? true;
                }
            }
        });

        var selectedCount = _windowsAppsVM.Items.Count(i => i.IsSelected);
        _logService.Log(LogLevel.Info, $"Selected {selectedCount} Windows Apps from config");
    }

    public async Task<(bool shouldContinue, bool saveScripts)> ConfirmWindowsAppsRemovalAsync()
    {
        var selectedCount = _windowsAppsVM.Items.Count(i => i.IsSelected);
        if (selectedCount == 0) return (true, true);

        var (confirmed, saveScripts) = await _windowsAppsVM.ShowRemovalSummaryAndConfirm();
        return (confirmed, saveScripts);
    }

    // For Builder: a Windows app is ticked to be removed, so every one this PC no longer has is ticked; an external
    // app is ticked to be installed, so every one it has is. An app no package manager offers cannot be installed on
    // another PC, so it stays unticked.
    public async Task SelectInstalledStateAsync()
    {
        if (!_windowsAppsVM.IsInitialized)
            await _windowsAppsVM.LoadItemsAsync();
        if (!_externalAppsVM.IsInitialized)
            await _externalAppsVM.LoadItemsAsync();

        _windowsAppsVM.ChangeSelection(() =>
        {
            foreach (var vmItem in _windowsAppsVM.Items)
                vmItem.IsSelected = !vmItem.IsInstalled;
        });

        _externalAppsVM.ChangeSelection(() =>
        {
            foreach (var vmItem in _externalAppsVM.Items)
                vmItem.IsSelected = vmItem.IsInstalled
                    && !(vmItem.IsOtherInstalled && vmItem.PackageId is null)
                    && !WinhancePackageIdentity.IsSelf(vmItem.Definition)
                    && !WinhancePackageIdentity.IsSelf(vmItem.PackageId);
        });

        _logService.Log(LogLevel.Info,
            $"Selected {_windowsAppsVM.Items.Count(i => i.IsSelected)} missing Windows Apps and {_externalAppsVM.Items.Count(i => i.IsSelected)} installed External Apps from this PC");
    }

    public Task ClearWindowsAppsSelectionAsync()
    {
        _windowsAppsVM.ChangeSelection(() =>
        {
            foreach (var vmItem in _windowsAppsVM.Items)
                vmItem.IsSelected = false;
        });

        return Task.CompletedTask;
    }

    public async Task SelectExternalAppsFromConfigAsync(ConfigSection externalAppsSection)
    {
        if (!_externalAppsVM.IsInitialized)
            await _externalAppsVM.LoadItemsAsync();

        SelectExternalApps(externalAppsSection);

        var selectedCount = _externalAppsVM.Items.Count(i => i.IsSelected);
        _logService.Log(LogLevel.Info, $"Selected {selectedCount} External Apps from config");
    }

    private void SelectExternalApps(ConfigSection externalAppsSection) => _externalAppsVM.ChangeSelection(() =>
    {
        foreach (var vmItem in _externalAppsVM.Items)
            vmItem.IsSelected = false;

        if (externalAppsSection?.Items != null)
        {
            _externalAppsVM.AddSearchItems(externalAppsSection.Items.Select(configItem => configItem.Id));
            foreach (var configItem in externalAppsSection.Items)
            {
                var vmItem = FindMatchingExternalApp(_externalAppsVM.Items, configItem);
                if (vmItem != null)
                    vmItem.IsSelected = true;
            }
        }
    });

    public Task ClearExternalAppsSelectionAsync()
    {
        _externalAppsVM.ChangeSelection(() =>
        {
            foreach (var vmItem in _externalAppsVM.Items)
                vmItem.IsSelected = false;
        });

        return Task.CompletedTask;
    }

    public async Task ProcessExternalAppsInstallationAsync(ConfigSection externalAppsSection)
    {
        if (!_externalAppsVM.IsInitialized)
            await _externalAppsVM.LoadItemsAsync();

        SelectExternalApps(externalAppsSection);

        var selectedCount = _externalAppsVM.Items.Count(i => i.IsSelected);
        if (selectedCount > 0)
        {
            _logService.Log(LogLevel.Info, "Starting external apps installation in background");
            await _externalAppsVM.InstallApps(skipConfirmation: true);
        }
    }

    public async Task ProcessExternalAppsRemovalAsync(ConfigSection externalAppsSection)
    {
        if (!_externalAppsVM.IsInitialized)
            await _externalAppsVM.LoadItemsAsync();

        SelectExternalApps(externalAppsSection);

        var selectedCount = _externalAppsVM.Items.Count(i => i.IsSelected);
        if (selectedCount > 0)
        {
            _logService.Log(LogLevel.Info, "Starting external apps uninstallation");
            await _externalAppsVM.UninstallAppsAsync();
        }
    }

    public async Task ProcessExternalAppsFromUserSelectionAsync(List<string> selectedAppIds, bool remove)
    {
        if (!_externalAppsVM.IsInitialized)
            await _externalAppsVM.LoadItemsAsync();

        _externalAppsVM.AddSearchItems(selectedAppIds);
        // Exiting review restores the individual uninstall registrations. Consume each approved package once.
        var pending = selectedAppIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var vmItem in _externalAppsVM.Items)
            vmItem.IsSelected = pending.Remove(vmItem.Id) || (vmItem.PackageId is { } packageId && pending.Remove(packageId));

        var selectedCount = _externalAppsVM.Items.Count(i => i.IsSelected);
        if (selectedCount == 0)
            return;

        if (remove)
        {
            _logService.Log(LogLevel.Info, $"Starting external apps uninstallation for {selectedCount} user-selected apps");
            await _externalAppsVM.UninstallAppsAsync();
        }
        else
        {
            _logService.Log(LogLevel.Info, $"Starting external apps installation for {selectedCount} user-selected apps");
            await _externalAppsVM.InstallApps(skipConfirmation: true);
        }
    }

    private static AppItemViewModel? FindMatchingWindowsApp(IEnumerable<AppItemViewModel> vmItems, ConfigurationItem configItem)
    {
        return vmItems.FirstOrDefault(i =>
            (configItem.AppxPackageName?.Length > 0 && i.Definition?.AppxPackageName?.Length > 0 && configItem.AppxPackageName.First() == i.Definition.AppxPackageName.First()) ||
            (!string.IsNullOrEmpty(configItem.CapabilityName) && i.Definition?.CapabilityName == configItem.CapabilityName) ||
            (!string.IsNullOrEmpty(configItem.OptionalFeatureName) && i.Definition?.OptionalFeatureName == configItem.OptionalFeatureName) ||
            i.Id == configItem.Id);
    }

    private static AppItemViewModel? FindMatchingExternalApp(IEnumerable<AppItemViewModel> vmItems, ConfigurationItem configItem)
    {
        return vmItems.FirstOrDefault(i =>
            (!string.IsNullOrEmpty(configItem.WinGetPackageId) &&
             i.Definition?.WinGetPackageId != null &&
             i.Definition.WinGetPackageId.Contains(configItem.WinGetPackageId, StringComparer.OrdinalIgnoreCase)) ||
            string.Equals(i.Id, configItem.Id, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(i.PackageId, configItem.Id, StringComparison.OrdinalIgnoreCase));
    }
}
