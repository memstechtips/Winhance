using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Localization;
using Xunit;

namespace Winhance.Core.Tests.Catalog;

public class FolderViewDetectorTests
{
    private sealed class FakeCtx : IDetectionContext
    {
        public WinBuild CurrentBuild => new(int.MaxValue);
        public Dictionary<string, string[]> SubKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ExistingKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<(string Path, string? Name), object?> Values { get; } = new();

        public string[] GetSubKeyNames(string keyPath) =>
            SubKeys.TryGetValue(keyPath, out var names) ? names : System.Array.Empty<string>();

        public object? GetValue(string keyPath, string? valueName) =>
            Values.TryGetValue((keyPath, valueName), out var v) ? v : null;

        public bool KeyExists(string keyPath) => ExistingKeys.Contains(keyPath);
        public bool? ScheduledTaskEnabled(string taskPath) => null;
        public IReadOnlyList<DnsServer> DnsServersOfActiveAdapter() => System.Array.Empty<DnsServer>();
        public bool IsSystemRestoreEnabled() => false;
        public int? PowerCfgValue(string subgroupGuid, string settingGuid, PowerContext context) => null;
        public string? ActivePowerPlanGuid() => null;
    }

    private const string BagsPath = @"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags";
    private const string BagMruPath = @"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\BagMRU";
    private const string AllFoldersShellPath = BagsPath + @"\AllFolders\Shell";
    private const string GeneralViewPath = AllFoldersShellPath + @"\{5C4F28B5-F869-4E84-8E60-F11DB97C5CC7}";

    private static Setting FolderViewSetting() =>
        SettingCatalog.All.Single(s => s.Id == "explorer-customization-folder-view");

    [Fact]
    public void Detect_CleanMachine_ReturnsOption0Automatic()
    {
        var setting = FolderViewSetting();
        var ctx = new FakeCtx();

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option0.Value, detected.Label);
    }

    [Fact]
    public void Detect_PerFolderBagsSubkeyWithNoAllFolders_ReturnsOption9Custom()
    {
        var setting = FolderViewSetting();
        var ctx = new FakeCtx();
        ctx.SubKeys[BagsPath] = new[] { "AllFolders", "1" };

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option9.Value, detected.Label);
    }

    [Fact]
    public void Detect_BagMruExistsWithNoAllFolders_ReturnsOption9Custom()
    {
        var setting = FolderViewSetting();
        var ctx = new FakeCtx();
        ctx.ExistingKeys.Add(BagMruPath);

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option9.Value, detected.Label);
    }

    [Fact]
    public void Detect_AllFoldersDetails_ReturnsOption6()
    {
        var setting = FolderViewSetting();
        var ctx = new FakeCtx();
        ctx.Values[(AllFoldersShellPath, "FolderType")] = "NotSpecified";
        ctx.Values[(GeneralViewPath, "Mode")] = 4;
        ctx.Values[(GeneralViewPath, "LogicalViewMode")] = 1;
        ctx.Values[(GeneralViewPath, "IconSize")] = 16;

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option6.Value, detected.Label);
    }

    [Fact]
    public void Detect_AllFoldersNonPresetCombination_ReturnsOption9Custom()
    {
        var setting = FolderViewSetting();
        var ctx = new FakeCtx();
        ctx.Values[(AllFoldersShellPath, "FolderType")] = "Documents";
        ctx.Values[(GeneralViewPath, "Mode")] = 4;

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option9.Value, detected.Label);
    }

    [Fact]
    public void Detect_KindMismatchOnRegTarget_ReturnsMalformedNotCustom()
    {
        var baseSetting = FolderViewSetting();
        var targets = baseSetting.Targets
            .Select(t => t is RegTarget { Key: "FolderType" } reg ? reg with { ListItem = "NotSpecified" } : t)
            .ToArray();
        var setting = baseSetting with { Targets = targets };
        var ctx = new FakeCtx();
        ctx.Values[(AllFoldersShellPath, "FolderType")] = 1;

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(SettingDetectionOutcome.Malformed, detected.Outcome);
        Assert.Null(detected.Label);
    }

    [Fact]
    public void Apply_Option9Custom_ResolvesToEmptyPlan()
    {
        var plan = ApplyRequestResolver.Resolve("explorer-customization-folder-view", true, 9, false);

        Assert.NotNull(plan);
        Assert.Empty(plan);
    }
}
