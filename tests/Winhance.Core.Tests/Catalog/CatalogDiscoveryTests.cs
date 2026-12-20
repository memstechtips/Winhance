using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Interfaces;
using Xunit;
using Winhance.TestSupport;

using Winhance.Core.Features.Common.Localization;
namespace Winhance.Core.Tests.Catalog;

public class CatalogDiscoveryTests
{
    private static readonly string[] TestPaths = [@"HKEY_LOCAL_MACHINE\TEST"];

    private static FakeDetectionContext FakeCtx(Func<string, string?, object?>? get = null, bool? taskEnabled = null) =>
        new() { CurrentBuild = new(int.MaxValue), OnGetValue = get ?? ((_, _) => null), ScheduledTaskResult = taskEnabled };

    private sealed class FixedDetector : IStateDetector
    {
        private readonly string? _r;
        public FixedDetector(string? r) => _r = r;
        public string? Detect(Setting setting, IDetectionContext context) => _r;
    }

    private static RegTarget Reg(string key, string valueName) =>
        new(key, TestPaths, valueName, RegistryValueKind.DWord);

    [Fact]
    public void Detect_RegistryReads_ResolvesTheMatchingState()
    {
        var setting = new Setting
        {
            Id = "s", Display = new() { Name = TestKeys.Of("s"), Description = TestKeys.Of("s") },
            Targets = new[] { Reg("Mode", "SearchboxTaskbarMode") },
            States = new[]
            {
                new SettingState { Label = TestKeys.Of("Hide"), Set = new Dictionary<string, StateValue> { ["Mode"] = StateValue.Of(0) } },
                new SettingState { Label = TestKeys.Of("Box"),  Set = new Dictionary<string, StateValue> { ["Mode"] = StateValue.Of(2) } },
            },
        };
        var state = CatalogDiscovery.Detect(setting, FakeCtx((p, v) => 2)).Label;
        Assert.Equal("Box", state);
    }

    [Fact]
    public void Detect_AbsentRead_ResolvesViaTheOrAbsentState()
    {
        var setting = new Setting
        {
            Id = "s", Display = new() { Name = TestKeys.Of("s"), Description = TestKeys.Of("s") },
            Targets = new[] { Reg("Start", "Start") },
            States = new[]
            {
                new SettingState { Label = TestKeys.Of("Manual"), Set = new Dictionary<string, StateValue> { ["Start"] = StateValue.Of(3).OrAbsent() } },
            },
        };
        var state = CatalogDiscovery.Detect(setting, FakeCtx((p, v) => null)).Label;
        Assert.Equal("Manual", state);
    }

    [Fact]
    public void Detect_NoStateMatches_ReturnsNullLabel()
    {
        var setting = new Setting
        {
            Id = "s", Display = new() { Name = TestKeys.Of("s"), Description = TestKeys.Of("s") },
            Targets = new[] { Reg("K", "V") },
            States = new[]
            {
                new SettingState { Label = TestKeys.Of("On"), Set = new Dictionary<string, StateValue> { ["K"] = StateValue.Of(1) } },
            },
        };
        Assert.Null(CatalogDiscovery.Detect(setting, FakeCtx((p, v) => 99)).Label);
    }

    [Fact]
    public void Detect_ScheduledTask_ResolvesStateFromContext()
    {
        var setting = new Setting
        {
            Id = "s", Display = new() { Name = TestKeys.Of("s"), Description = TestKeys.Of("s") },
            Targets = new[] { new TaskTarget("Task", @"\MS\Task") },
            States = new[]
            {
                new SettingState { Label = LocKey.Common.Enabled, Set = new Dictionary<string, StateValue> { ["Task"] = StateValue.Of(true) } },
                new SettingState { Label = LocKey.Common.Disabled, Set = new Dictionary<string, StateValue> { ["Task"] = StateValue.Of(false) }, IsFallback = true },
            },
        };

        Assert.Equal(LocKey.Common.Enabled.Value, CatalogDiscovery.Detect(setting, FakeCtx(taskEnabled: true)).Label);
        Assert.Equal(LocKey.Common.Disabled.Value, CatalogDiscovery.Detect(setting, FakeCtx(taskEnabled: false)).Label);
        // An absent task is not present, so nothing matches and the engine falls back to Disabled. (The
        // harness never reaches this path - it treats an absent task as Unavailable before calling the engine.)
        Assert.Equal(LocKey.Common.Disabled.Value, CatalogDiscovery.Detect(setting, FakeCtx(taskEnabled: null)).Label);
    }

    [Fact]
    public void Detect_SettingWithCustomDetector_UsesTheDetector()
    {
        var setting = new Setting
        {
            Id = "s", Display = new() { Name = TestKeys.Of("s"), Description = TestKeys.Of("s") },
            Detector = new FixedDetector("Show all"),
            // targets/states are ignored when a detector is present
        };
        Assert.Equal("Show all", CatalogDiscovery.Detect(setting, FakeCtx()).Label);
    }

    [Fact]
    public void Detect_CustomDetectorWithMalformedRegTarget_ReportsMalformedBeforeDetectorRuns()
    {
        var setting = new Setting
        {
            Id = "s", Display = new() { Name = TestKeys.Of("s"), Description = TestKeys.Of("s") },
            Targets = new Target[]
            {
                new RegTarget("FolderType", TestPaths, "FolderType", RegistryValueKind.String) { CompositeStringKey = "Type" },
            },
            Detector = new FixedDetector("Custom"),
        };

        var detection = CatalogDiscovery.Detect(setting, FakeCtx((_, _) => 1));

        Assert.Equal(SettingDetectionOutcome.Malformed, detection.Outcome);
        Assert.Null(detection.Label);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    [InlineData(null, 10000)]
    public void DetectValue_AutostartDelayDWord_ReadsValueOrFallsBackToWindowsDefault(object? rawValue, int expected)
    {
        var setting = SettingCatalog.Find("gaming-performance-autostart-delay")!;
        var value = CatalogDiscovery.DetectValue(setting, FakeCtx((_, _) => rawValue));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("150", 150)]
    [InlineData("400", 400)]
    [InlineData("0", 0)]
    public void DetectValue_MenuShowDelayString_ParsesIntegerReading(string rawValue, int expected)
    {
        var setting = SettingCatalog.Find("gaming-performance-explorer-menu-show-delay")!;
        var value = CatalogDiscovery.DetectValue(setting, FakeCtx((_, _) => rawValue));
        Assert.Equal(expected, value);
    }
}
