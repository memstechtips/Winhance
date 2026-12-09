using FluentAssertions;
using Winhance.Core.Features.Autounattend;
using Xunit;

namespace Winhance.Core.Tests.Autounattend;

public class ExtraPartitionLayoutTests
{
    private const long GiB = ExtraPartitionLayout.OneGib;
    private const long MiB = ExtraPartitionLayout.OneMib;

    [Fact]
    public void Resolve_FixedWindowsAndTwoFiftyPercentExtras_SplitsRemainingEvenly()
    {
        var extras = new List<ExtraPartitionSpec>
        {
            new("DevDrive", ExtraPartitionFormat.DevDrive, "50%", "", "D", ExtraPartitionConflictBehavior.Next),
            new("Data", ExtraPartitionFormat.Ntfs, "50%", "", "E", ExtraPartitionConflictBehavior.Next),
        };

        var result = ExtraPartitionLayout.Resolve(512 * GiB, "256GB", extras);

        result.WindowsBytes.Should().Be(256 * GiB);
        result.ExtraBytes.Should().Equal(128 * GiB, 128 * GiB);
    }

    [Fact]
    public void Resolve_ConditionalMinSizeNotMet_SkipsFailingPartitionAndRedistributes()
    {
        var extras = new List<ExtraPartitionSpec>
        {
            new("DevDrive", ExtraPartitionFormat.DevDrive, "50%", "50GB", "D", ExtraPartitionConflictBehavior.Next),
            new("Data", ExtraPartitionFormat.Ntfs, "50%", "", "E", ExtraPartitionConflictBehavior.Next),
        };

        var result = ExtraPartitionLayout.Resolve(336 * GiB, "256GB", extras);

        result.WindowsBytes.Should().Be(256 * GiB);
        result.ExtraBytes[0].Should().BeNull();
        result.ExtraBytes[1].Should().Be(80 * GiB);
    }

    [Fact]
    public void Resolve_DevDriveWithEmptyMinSize_StillEnforces50GbFloor()
    {
        var extras = new List<ExtraPartitionSpec>
        {
            new("DevDrive", ExtraPartitionFormat.DevDrive, "50%", "", "D", ExtraPartitionConflictBehavior.Next),
            new("Data", ExtraPartitionFormat.Ntfs, "50%", "", "E", ExtraPartitionConflictBehavior.Next),
        };

        var result = ExtraPartitionLayout.Resolve(336 * GiB, "256GB", extras);

        result.ExtraBytes[0].Should().BeNull();
        result.ExtraBytes[1].Should().Be(80 * GiB);
    }

    [Fact]
    public void Resolve_PercentageWindowsAndBlankExtra_GivesRemainderToExtra()
    {
        var extras = new List<ExtraPartitionSpec>
        {
            new("Data", ExtraPartitionFormat.Ntfs, "", "", "", ExtraPartitionConflictBehavior.Next),
        };

        var result = ExtraPartitionLayout.Resolve(400 * GiB, "60%", extras);

        result.WindowsBytes.Should().Be(240 * GiB);
        result.ExtraBytes.Should().Equal(160 * GiB);
    }

    [Fact]
    public void Resolve_BlankWindowsAndFixedExtra_GivesRemainderToWindows()
    {
        var extras = new List<ExtraPartitionSpec>
        {
            new("Data", ExtraPartitionFormat.Ntfs, "100GB", "", "D", ExtraPartitionConflictBehavior.Next),
        };

        var result = ExtraPartitionLayout.Resolve(500 * GiB, "", extras);

        result.WindowsBytes.Should().Be(400 * GiB);
        result.ExtraBytes.Should().Equal(100 * GiB);
    }

    [Fact]
    public void TryParseSize_HandlesFixedPercentRemainingAndVariables()
    {
        ExtraPartitionLayout.TryParseSize("", out var rem).Should().BeTrue();
        rem.Kind.Should().Be(PartitionSizeKind.Remaining);

        ExtraPartitionLayout.TryParseSize("50%", out var pct).Should().BeTrue();
        pct.Kind.Should().Be(PartitionSizeKind.Percentage);
        pct.Percent.Should().Be(50.0);

        ExtraPartitionLayout.TryParseSize("256", out var gbImplicit).Should().BeTrue();
        gbImplicit.Kind.Should().Be(PartitionSizeKind.FixedBytes);
        gbImplicit.FixedBytes.Should().Be(256 * GiB);

        ExtraPartitionLayout.TryParseSize("51200MB", out var mb).Should().BeTrue();
        mb.Kind.Should().Be(PartitionSizeKind.FixedBytes);
        mb.FixedBytes.Should().Be(51200 * MiB);

        ExtraPartitionLayout.TryParseSize("$$WinSize$$", out var variable).Should().BeTrue();
        variable.Kind.Should().Be(PartitionSizeKind.Variable);

        ExtraPartitionLayout.TryParseFixedMegabytes("256GB", out var winMb).Should().BeTrue();
        winMb.Should().Be(262144);
        ExtraPartitionLayout.TryParseFixedMegabytes("$$WinSize$$", out _).Should().BeFalse();
        ExtraPartitionLayout.TryParseFixedMegabytes("50%", out _).Should().BeFalse();
    }
}
