using Microsoft.Win32;
using Winhance.Core.Features.Common.Catalog;
using Xunit;
using Winhance.TestSupport;

using Winhance.Core.Features.Common.Localization;
namespace Winhance.Core.Tests.Catalog;

public class BuildContextDetectionTests
{
    private static readonly string[] HklmK = [@"HKLM\K"];

    // A setting with two build-gated targets on the same key: a HiddenByDefault value-toggle on Win11,
    // a key-existence toggle on Win10. Mirrors the merged ThisPC-folder shape.
    private static Setting TwoMechanismSetting() => new()
    {
        Id = "x",
        Display = new() { Name = TestKeys.Of("X"), Description = TestKeys.Of("X") },
        Targets = new Target[]
        {
            new RegTarget("value", HklmK, "HiddenByDefault", RegistryValueKind.DWord) { AppliesTo = new[] { BuildRange.Windows11 } },
            new RegTarget("exists", HklmK, null, RegistryValueKind.None) { AppliesTo = new[] { BuildRange.Windows10 } },
        },
        States = new[]
        {
            new SettingState { Label = LocKey.Common.Enabled,  Set = new Dictionary<string, StateValue> { ["value"] = StateValue.Of(0), ["exists"] = StateValue.Exists } },
            new SettingState { Label = LocKey.Common.Disabled, IsFallback = true, Set = new Dictionary<string, StateValue> { ["value"] = StateValue.Of(1), ["exists"] = StateValue.Absent } },
        },
    };

    private static FakeDetectionContext Ctx(int build, object? value, bool keyPresent) =>
        new() { CurrentBuild = new(build), OnGetValue = (_, _) => value, OnKeyExists = _ => keyPresent };

    [Fact]
    public void Detect_OnWindows11_UsesTheValueTarget()
    {
        var s = TwoMechanismSetting();
        Assert.Equal(LocKey.Common.Enabled.Value,CatalogDiscovery.Detect(s, Ctx(22631, 0, false)).Label);
        Assert.Equal(LocKey.Common.Disabled.Value,CatalogDiscovery.Detect(s, Ctx(22631, 1, false)).Label);
    }

    [Fact]
    public void Detect_OnWindows10_UsesTheKeyExistenceTarget()
    {
        var s = TwoMechanismSetting();
        Assert.Equal(LocKey.Common.Enabled.Value,CatalogDiscovery.Detect(s, Ctx(19045, null, true)).Label);
        Assert.Equal(LocKey.Common.Disabled.Value,CatalogDiscovery.Detect(s, Ctx(19045, null, false)).Label);
    }

    [Fact]
    public void Build_ForWindows11_EmitsOnlyTheBuildActiveTarget()
    {
        var s = TwoMechanismSetting();
        var win11 = ApplyPlanBuilder.Build(s, LocKey.Common.Enabled, new WinBuild(22631));
        Assert.Single(win11); // only the value write, not the key-existence op
    }
}
