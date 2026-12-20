using FluentAssertions;
using Winhance.Core.Features.Autounattend;
using Xunit;

namespace Winhance.Core.Tests.Autounattend;

public class ExtraPartitionLayoutTests
{
    [Fact]
    public void TryParseFixedMegabytes_PartitionSize_AcceptsFixedUnitsAndRejectsDynamicValues()
    {
        ExtraPartitionLayout.TryParseFixedMegabytes("256", out var gbImplicit).Should().BeTrue();
        gbImplicit.Should().Be(262144);

        ExtraPartitionLayout.TryParseFixedMegabytes("256GB", out var winMb).Should().BeTrue();
        winMb.Should().Be(262144);

        ExtraPartitionLayout.TryParseFixedMegabytes("51200MB", out var mb).Should().BeTrue();
        mb.Should().Be(51200);

        ExtraPartitionLayout.TryParseFixedMegabytes("", out _).Should().BeFalse();
        ExtraPartitionLayout.TryParseFixedMegabytes("$$WinSize$$", out _).Should().BeFalse();
        ExtraPartitionLayout.TryParseFixedMegabytes("50%", out _).Should().BeFalse();
    }
}
