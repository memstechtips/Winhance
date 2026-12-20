using Winhance.Core.Features.Common.Catalog;
using Xunit;
using Winhance.TestSupport;

namespace Winhance.Core.Tests.Catalog;

public class SystemRestoreDetectorTests
{


    private static readonly Setting Dummy = new() { Id = "d", Display = new() { Name = TestKeys.Of("d"), Description = TestKeys.Of("d") } };

    private static readonly SystemRestoreDetector Restore = new(TestKeys.Of("On"), TestKeys.Of("Off"));

    [Fact]
    public void Detect_RestoreEnabled_ResolvesToOn()
        => Assert.Equal("On", Restore.Detect(Dummy, new FakeDetectionContext { CurrentBuild = new(int.MaxValue), RestoreEnabled = true }));

    [Fact]
    public void Detect_RestoreDisabled_ResolvesToOff()
        => Assert.Equal("Off", Restore.Detect(Dummy, new FakeDetectionContext { CurrentBuild = new(int.MaxValue), RestoreEnabled = false }));
}
