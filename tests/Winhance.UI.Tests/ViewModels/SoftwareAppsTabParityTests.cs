using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Core.Features.SoftwareApps.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.TestSupport;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.SoftwareApps.Models;
using Winhance.UI.Features.SoftwareApps.ViewModels;
using Winhance.UI.Tests.Helpers;
using Xunit;

namespace Winhance.UI.Tests.ViewModels;

public class SoftwareAppsTabParityTests
{
    public const string WindowsTab = "Windows";
    public const string ExternalTab = "External";

    private sealed class FakeIgnoredAppUpdatesService : IIgnoredAppUpdatesService
    {
        private readonly Dictionary<string, string> _entries = new(StringComparer.OrdinalIgnoreCase);

        public event EventHandler? Changed;

        public bool IsIgnored(string? key, string? fallbackKey = null, string? legacyKey = null) =>
            (!string.IsNullOrWhiteSpace(key) && _entries.ContainsKey(key))
            || (!string.IsNullOrWhiteSpace(fallbackKey) && _entries.ContainsKey(fallbackKey))
            || (!string.IsNullOrWhiteSpace(legacyKey) && _entries.ContainsKey(legacyKey));

        public IReadOnlyList<IgnoredAppUpdateEntry> GetAll() =>
            _entries.Select(e => new IgnoredAppUpdateEntry(e.Key, e.Value)).ToList();

        public Task<OperationResult> IgnoreAsync(string key, string displayName)
        {
            _entries[key] = displayName;
            Changed?.Invoke(this, EventArgs.Empty);
            return Task.FromResult(OperationResult.Succeeded());
        }

        public Task<OperationResult> AllowAsync(string key, string? fallbackKey = null, string? legacyKey = null)
        {
            _entries.Remove(key);
            if (!string.IsNullOrWhiteSpace(fallbackKey))
                _entries.Remove(fallbackKey);
            if (legacyKey is not null)
                _entries.Remove(legacyKey);
            Changed?.Invoke(this, EventArgs.Empty);
            return Task.FromResult(OperationResult.Succeeded());
        }
    }

    private static ItemDefinition AppDef(string id, string name, bool isWindows) => isWindows
        ? new ItemDefinition { Id = id, Name = name, Description = name, AppxPackageName = [$"Pkg.{id}"] }
        : new ItemDefinition { Id = id, Name = name, Description = name, GroupName = "Browsers", WinGetPackageId = [$"Vendor.{id}"] };

    private static InstalledApp ScanRow(string id, string? availableVersion) =>
        new($"key:{id}", id, InstalledAppKind.StoreApp)
        {
            CatalogId = id,
            Version = "1.0.0",
            AvailableVersion = availableVersion,
            UpdateVia = availableVersion is null ? PackageSources.None : PackageSources.WinGet,
        };

    private static async Task<(AppListViewModelBase Tab, FakeIgnoredAppUpdatesService Ignored)> CreateLoadedTabAsync(
        string tab,
        params (string Id, string Name, string? AvailableVersion)[] extraApps)
    {
        var isWindows = tab == WindowsTab;
        var dispatcher = new Mock<IDispatcherService>();
        dispatcher.Inline(runWithContext: true, withEnqueue: false, syncAsync: true);

        var localization = new Mock<ILocalizationService>();
        localization.Setup(l => l.GetString(It.IsAny<string>())).Returns<string>(k => k);
        localization.MirrorTryGetString();

        var defs = new List<ItemDefinition>
        {
            AppDef("alpha", "Alpha", isWindows),
            AppDef("beta", "Beta", isWindows),
            AppDef("gamma", "Gamma", isWindows),
        };
        var scanRows = new List<InstalledApp> { ScanRow("beta", "2.0.0"), ScanRow("gamma", null) };
        var installedMap = new Dictionary<string, bool> { ["alpha"] = false, ["beta"] = true, ["gamma"] = true };
        foreach (var (id, name, availableVersion) in extraApps)
        {
            defs.Add(AppDef(id, name, isWindows));
            scanRows.Add(ScanRow(id, availableVersion));
            installedMap[id] = true;
        }
        var scan = new InstalledAppsScan(scanRows, true, installedMap);

        var installedService = new Mock<IInstalledAppsService>();
        installedService.Setup(s => s.GetInstalledAppsAsync(It.IsAny<IReadOnlyList<ItemDefinition>>(), It.IsAny<StatusRules>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(scan);

        var progress = new Mock<ITaskProgressService>();
        var log = new Mock<ILogService>();
        var dialog = new Mock<IDialogService>();
        var theme = new Mock<IThemeService>();
        var ignored = new FakeIgnoredAppUpdatesService();

        AppListViewModelBase vm;
        if (isWindows)
        {
            var winService = new Mock<IWindowsAppsService>();
            winService.Setup(s => s.GetAppsAsync()).ReturnsAsync(defs);
            vm = new WindowsAppsViewModel(
                winService.Object,
                installedService.Object,
                new Mock<IAppInstallationService>().Object,
                new Mock<IWindowsAppUninstallService>().Object,
                progress.Object, log.Object, dialog.Object, localization.Object, dispatcher.Object, theme.Object,
                ignoredAppUpdates: ignored);
        }
        else
        {
            var extService = new Mock<IExternalAppsService>();
            extService.Setup(s => s.GetAppsAsync()).ReturnsAsync(defs);
            extService.Setup(s => s.GetUnavailableAppIdsAsync(It.IsAny<IEnumerable<ItemDefinition>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);
            vm = new ExternalAppsViewModel(
                extService.Object,
                installedService.Object,
                new Mock<IAppInstallationService>().Object,
                new Mock<IStagedAppInstaller>().Object,
                new Mock<IInstallOptionsService>().Object,
                progress.Object, log.Object, dialog.Object, localization.Object, dispatcher.Object, theme.Object,
                ignoredAppUpdates: ignored);
        }

        await vm.LoadAppsAndCheckInstallationStatusAsync();
        if (vm is WindowsAppsViewModel winVm)
            await winVm.RefreshUpdatesAsync();

        return (vm, ignored);
    }

    [Theory]
    [InlineData(WindowsTab)]
    [InlineData(ExternalTab)]
    public async Task Filter_AllInstalledAndUpdates_ProduceMatchingVisibleRowsAndGroups(string tab)
    {
        var (sut, _) = await CreateLoadedTabAsync(tab);

        sut.Filter = AppFilter.All;
        sut.ItemsView.Cast<AppItemViewModel>().Select(i => i.Id).Should().Equal("beta", "gamma", "alpha");
        sut.Groups.SelectMany(g => g.Apps).Select(a => a.Id).Should().Equal("beta", "gamma", "alpha");

        sut.Filter = AppFilter.Installed;
        sut.ItemsView.Cast<AppItemViewModel>().Select(i => i.Id).Should().Equal("beta", "gamma");
        sut.Groups.SelectMany(g => g.Apps).Select(a => a.Id).Should().Equal("beta", "gamma");

        sut.Filter = AppFilter.UpdatesAvailable;
        sut.ItemsView.Cast<AppItemViewModel>().Select(i => i.Id).Should().Equal("beta");
        sut.Groups.SelectMany(g => g.Apps).Select(a => a.Id).Should().Equal("beta");
    }

    [Theory]
    [InlineData(WindowsTab)]
    [InlineData(ExternalTab)]
    public async Task SortMode_BothTabs_ReordersItemsAndGroupsConsistently(string tab)
    {
        var (sut, _) = await CreateLoadedTabAsync(tab);

        sut.SortMode = AppSortMode.NameDesc;
        sut.ItemsView.Cast<AppItemViewModel>().Select(i => i.Id).Should().Equal("gamma", "beta", "alpha");
        sut.Groups.SelectMany(g => g.Apps).Select(a => a.Id).Should().Equal("gamma", "beta", "alpha");

        sut.SortMode = AppSortMode.NameAsc;
        sut.ItemsView.Cast<AppItemViewModel>().Select(i => i.Id).Should().Equal("alpha", "beta", "gamma");
        sut.Groups.SelectMany(g => g.Apps).Select(a => a.Id).Should().Equal("alpha", "beta", "gamma");
    }

    [Theory]
    [InlineData(WindowsTab)]
    [InlineData(ExternalTab)]
    public async Task SelectAllCommands_FilterActive_SelectsVisibleRowsOnly(string tab)
    {
        var (sut, _) = await CreateLoadedTabAsync(tab);
        sut.Filter = AppFilter.Installed;

        sut.ToggleSelectAllCommand.Execute(null);
        sut.IsAllSelected.Should().BeTrue();
        sut.Items.Single(i => i.Id == "alpha").IsSelected.Should().BeFalse();
        sut.Items.Where(i => i.IsInstalled).Should().OnlyContain(i => i.IsSelected);

        sut.ClearSelections();
        sut.ToggleSelectAllWithUpdatesCommand.Execute(null);
        sut.IsAllSelectedWithUpdates.Should().BeTrue();
        sut.Items.Single(i => i.Id == "beta").IsSelected.Should().BeTrue();
        sut.Items.Single(i => i.Id == "gamma").IsSelected.Should().BeFalse();
    }

    [Theory]
    [InlineData(WindowsTab)]
    [InlineData(ExternalTab)]
    public async Task ToggleIgnoreUpdatesCommand_BothTabs_PersistsAndClearsPreference(string tab)
    {
        var (sut, ignored) = await CreateLoadedTabAsync(tab);
        var beta = sut.Items.Single(i => i.Id == "beta");
        beta.HasUpdate.Should().BeTrue();

        await sut.ToggleIgnoreUpdatesCommand.ExecuteAsync(beta);

        beta.IsUpdateIgnored.Should().BeTrue();
        beta.HasUpdate.Should().BeFalse();
        ignored.IsIgnored(beta.Installed?.Key, beta.Id).Should().BeTrue();

        await sut.ToggleIgnoreUpdatesCommand.ExecuteAsync(beta);

        beta.IsUpdateIgnored.Should().BeFalse();
        beta.HasUpdate.Should().BeTrue();
        ignored.IsIgnored(beta.Installed?.Key, beta.Id).Should().BeFalse();
    }

    [Theory]
    [InlineData(WindowsTab)]
    [InlineData(ExternalTab)]
    public async Task TableColumnSort_BothTabs_StoresStateOnTabBaseViewModel(string tab)
    {
        var (sut, _) = await CreateLoadedTabAsync(tab);

        sut.TableColumnSort.Should().BeNull();
        sut.TableColumnSort = ("VersionSortKey", true);
        sut.TableColumnSort.Should().Be(("VersionSortKey", true));
    }

    [Theory]
    [InlineData(WindowsTab)]
    [InlineData(ExternalTab)]
    public async Task Filter_IgnoredUpdates_ShowsSingleIgnoredGroupAndDropsRowWhenUnignored(string tab)
    {
        var (sut, _) = await CreateLoadedTabAsync(tab);
        var beta = sut.Items.Single(i => i.Id == "beta");
        await sut.ToggleIgnoreUpdatesCommand.ExecuteAsync(beta);

        sut.Filter = AppFilter.IgnoredUpdates;

        sut.ItemsView.Cast<AppItemViewModel>().Select(i => i.Id).Should().Equal("beta");
        var group = sut.Groups.Should().ContainSingle().Subject;
        group.GroupName.Should().Be("IgnoredUpdates");
        group.DisplayName.Should().Be("SoftwareApps_Group_IgnoredUpdates");
        group.Apps.Select(a => a.Id).Should().Equal("beta");

        await sut.ToggleIgnoreUpdatesCommand.ExecuteAsync(beta);

        sut.ItemsView.Cast<AppItemViewModel>().Should().BeEmpty();
        sut.Groups.Should().BeEmpty();
    }

    [Theory]
    [InlineData(WindowsTab)]
    [InlineData(ExternalTab)]
    public async Task ToggleIgnoreUpdatesCommand_NewlyIgnoredUpdate_DeselectsApp(string tab)
    {
        var (sut, _) = await CreateLoadedTabAsync(tab, ("delta", "Delta", "3.0.0"));
        var beta = sut.Items.Single(i => i.Id == "beta");
        var delta = sut.Items.Single(i => i.Id == "delta");

        sut.ToggleSelectAllWithUpdatesCommand.Execute(null);
        beta.IsSelected.Should().BeTrue();
        delta.IsSelected.Should().BeTrue();
        sut.UpdatesCount.Should().Be(2);

        var selectionNotifications = 0;
        sut.SelectedItemsChanged += (_, _) => selectionNotifications++;

        await sut.ToggleIgnoreUpdatesCommand.ExecuteAsync(beta);

        beta.IsUpdateIgnored.Should().BeTrue();
        beta.HasUpdate.Should().BeFalse();
        beta.IsSelected.Should().BeFalse();
        delta.IsSelected.Should().BeTrue();
        sut.UpdatesCount.Should().Be(1);
        sut.IsAllSelectedWithUpdates.Should().BeTrue();
        selectionNotifications.Should().Be(1);
    }

    [Theory]
    [InlineData(WindowsTab)]
    [InlineData(ExternalTab)]
    public async Task ToggleIgnoreUpdatesCommand_AlreadyIgnoredAllowedOrInBuilder_PreservesSelection(string tab)
    {
        var (sut, ignored) = await CreateLoadedTabAsync(tab, ("delta", "Delta", "3.0.0"));
        var beta = sut.Items.Single(i => i.Id == "beta");
        var delta = sut.Items.Single(i => i.Id == "delta");

        await sut.ToggleIgnoreUpdatesCommand.ExecuteAsync(beta);
        beta.IsSelected = true;
        delta.IsSelected = true;

        await sut.ToggleIgnoreUpdatesCommand.ExecuteAsync(delta);

        delta.IsSelected.Should().BeFalse();
        beta.IsSelected.Should().BeTrue();

        await sut.ToggleIgnoreUpdatesCommand.ExecuteAsync(beta);

        beta.IsUpdateIgnored.Should().BeFalse();
        beta.IsSelected.Should().BeTrue();

        sut.AuthorsIntent = true;
        await ignored.IgnoreAsync(beta.Installed!.Key, beta.Name);

        beta.IsUpdateIgnored.Should().BeTrue();
        beta.IsSelected.Should().BeTrue();
    }
}
