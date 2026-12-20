using FluentAssertions;
using Winhance.Core.Features.Common.Catalog;
using Winhance.TestSupport;
using Xunit;

namespace Winhance.Core.Tests.Catalog;

public class PowerCfgValuesTests
{
    // "milliseconds" passes through 1:1 because Win32 powercfg stores USB selective suspend natively in ms.
    [Theory]
    [InlineData(0, "minutes", 0)]
    [InlineData(59, "minutes", 0)]
    [InlineData(60, "minutes", 1)]
    [InlineData(90, "minutes", 1)]
    [InlineData(120, "minutes", 2)]
    [InlineData(300, "minutes", 5)]
    [InlineData(1200, "minutes", 20)]
    [InlineData(3600, "minutes", 60)]
    [InlineData(-120, "minutes", -2)]
    [InlineData(120, "MINUTES", 2)]
    [InlineData(120, "Minutes", 2)]
    [InlineData(120, "mInUtEs", 2)]
    [InlineData(0, "hours", 0)]
    [InlineData(3599, "hours", 0)]
    [InlineData(3600, "hours", 1)]
    [InlineData(7200, "hours", 2)]
    [InlineData(36000, "hours", 10)]
    [InlineData(-7200, "hours", -2)]
    [InlineData(3600, "HOURS", 1)]
    [InlineData(7200, "Hours", 2)]
    [InlineData(0, "milliseconds", 0)]
    [InlineData(1, "milliseconds", 1)]
    [InlineData(5, "milliseconds", 5)]
    [InlineData(10, "milliseconds", 10)]
    [InlineData(100, "milliseconds", 100)]
    [InlineData(1000, "milliseconds", 1000)]
    [InlineData(-5, "milliseconds", -5)]
    [InlineData(5, "MILLISECONDS", 5)]
    [InlineData(5, "Milliseconds", 5)]
    [InlineData(0, null, 0)]
    [InlineData(42, null, 42)]
    [InlineData(-42, null, -42)]
    [InlineData(42, "", 42)]
    [InlineData(42, "fathoms", 42)]
    [InlineData(99, "seconds", 99)]
    [InlineData(99, "bytes", 99)]
    [InlineData(99, "percent", 99)]
    [InlineData(99, "unknown", 99)]
    public void ToDisplay_RawPowerValue_ConvertsExpectedUnits(int systemValue, string? units, int expected)
    {
        PowerCfgValues.ToDisplay(systemValue, units).Should().Be(expected);
    }

    [Theory]
    [InlineData(1200, "minutes")]
    [InlineData(7200, "hours")]
    [InlineData(1000, "milliseconds")]
    [InlineData(42, null)]
    public void ToSystem_AfterToDisplay_RoundTripsWholeUnits(int systemValue, string? units)
    {
        PowerCfgValues.ToSystem(PowerCfgValues.ToDisplay(systemValue, units), units).Should().Be(systemValue);
    }

    [Theory]
    [InlineData(600, 1)]
    [InlineData(480, null)]
    [InlineData(null, null)]
    public void OptionIndex_PowerValue_ResolvesMatchingOptionOrNull(int? reading, int? expected)
    {
        PowerCfgValues.OptionIndex(PowerSelection(), reading).Should().Be(expected);
    }

    private static Setting PowerSelection() => new()
    {
        Id = "power-selection",
        Display = new() { Name = TestKeys.Of("n"), Description = TestKeys.Of("d") },
        Targets = new Target[] { new PowerCfgTarget("Power", "sub-guid", "set-guid", PowerModeSupport.Separate) },
        States = new[]
        {
            new SettingState { Label = TestKeys.Of("Never"), Set = new Dictionary<string, StateValue> { ["Power"] = StateValue.Of(0) } },
            new SettingState { Label = TestKeys.Of("Ten"), Set = new Dictionary<string, StateValue> { ["Power"] = StateValue.Of(600) } },
        },
    };
}
