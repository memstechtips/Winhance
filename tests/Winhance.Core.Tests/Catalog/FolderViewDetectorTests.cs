using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Localization;
using Winhance.TestSupport;
using Xunit;

namespace Winhance.Core.Tests.Catalog;

public class FolderViewDetectorTests
{
    private static FakeDetectionContext NewCtx() => new() { CurrentBuild = new(int.MaxValue) };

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
        var ctx = NewCtx();

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option0.Value, detected.Label);
    }

    [Fact]
    public void Detect_PerFolderBagsSubkeyWithNoAllFolders_ReturnsOption9Custom()
    {
        var setting = FolderViewSetting();
        var ctx = NewCtx();
        ctx.Sub(BagsPath, "AllFolders", "1");

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option9.Value, detected.Label);
    }

    [Fact]
    public void Detect_BagMruExistsWithNoAllFolders_ReturnsOption9Custom()
    {
        var setting = FolderViewSetting();
        var ctx = NewCtx();
        ctx.Key(BagMruPath);

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option9.Value, detected.Label);
    }

    [Fact]
    public void Detect_AllFoldersDetails_ReturnsOption6()
    {
        var setting = FolderViewSetting();
        var ctx = NewCtx();
        ctx.Set(AllFoldersShellPath, "FolderType", "NotSpecified")
            .Set(GeneralViewPath, "Mode", 4)
            .Set(GeneralViewPath, "LogicalViewMode", 1)
            .Set(GeneralViewPath, "IconSize", 16);

        var detected = CatalogDiscovery.Detect(setting, ctx);

        Assert.Equal(LocKey.Setting.ExplorerCustomizationFolderView.Option6.Value, detected.Label);
    }

    [Fact]
    public void Detect_AllFoldersNonPresetCombination_ReturnsOption9Custom()
    {
        var setting = FolderViewSetting();
        var ctx = NewCtx();
        ctx.Set(AllFoldersShellPath, "FolderType", "Documents")
            .Set(GeneralViewPath, "Mode", 4);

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
        var ctx = NewCtx();
        ctx.Set(AllFoldersShellPath, "FolderType", 1);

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
