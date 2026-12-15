using Winhance.Core.Features.Common.Catalog;
using Xunit;
using Winhance.TestSupport;

namespace Winhance.Core.Tests.Catalog;

public class SystemTrayDetectorTests
{
    private static FakeDetectionContext TrayCtx(params (string SubKey, int? IsPromoted)[] entries)
    {
        var ctx = new FakeDetectionContext { CurrentBuild = new(int.MaxValue) }
            .Sub(Key, entries.Select(e => e.SubKey).ToArray());
        foreach (var (sub, val) in entries)
        {
            if (val is int v)
                ctx.Set($@"{Key}\{sub}", "IsPromoted", v);
        }
        return ctx;
    }

    private const string Key = @"HKEY_CURRENT_USER\Control Panel\NotifyIconSettings";
    private static readonly Setting Dummy = new() { Id = "tray", Display = new() { Name = TestKeys.Of("t"), Description = TestKeys.Of("t") } };
    private static readonly SystemTrayDetector Det = new(TestKeys.Of("Show all"), TestKeys.Of("Hide all"), TestKeys.Of("Custom"));

    [Fact]
    public void Detect_AllPromoted_ReturnsShowAll()
    {
        Assert.Equal("Show all", Det.Detect(Dummy, TrayCtx(("a", 1), ("b", 1))));
    }

    [Fact]
    public void Detect_NonePromoted_ReturnsHideAll()
    {
        Assert.Equal("Hide all", Det.Detect(Dummy, TrayCtx(("a", 0), ("b", 0))));
    }

    [Fact]
    public void Detect_MixedPromotion_ReturnsCustom()
    {
        Assert.Equal("Custom", Det.Detect(Dummy, TrayCtx(("a", 1), ("b", 0))));
    }

    [Fact]
    public void Detect_NoSubkeys_ReturnsCustom()
    {
        Assert.Equal("Custom", Det.Detect(Dummy, TrayCtx()));
    }

    [Fact]
    public void Detect_NoIsPromotedValues_ReturnsCustom()
    {
        Assert.Equal("Custom", Det.Detect(Dummy, TrayCtx(("a", null))));
    }

    [Fact]
    public void CatalogEntry_NothingWritten_DetectsTheCustomState()
    {
        var setting = SettingCatalog.All.Single(s => s.Id == "taskbar-system-tray-icons-11");

        var label = Assert.IsType<SystemTrayDetector>(setting.Detector).Detect(setting, TrayCtx());

        Assert.Equal(2, setting.States.ToList().FindIndex(s => s.Label.Value == label));
    }

    [Fact]
    public void Detect_PromotedPlusUnsetSubkeys_ReturnsCustom()
    {
        Assert.Equal("Custom", Det.Detect(Dummy, TrayCtx(("onedrive", 1), ("winhance", null), ("security", null))));
    }

    [Fact]
    public void CatalogEntry_AllPromoted_DetectsShowAll()
    {
        var setting = SettingCatalog.All.Single(s => s.Id == "taskbar-system-tray-icons-11");
        var ctx = TrayCtx(("a", 1));

        var label = setting.Detector!.Detect(setting, ctx);

        Assert.Equal(0, setting.States.ToList().FindIndex(s => s.Label.Value == label));
    }
}
