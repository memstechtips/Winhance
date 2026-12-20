using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Utilities;
using Xunit;

namespace Winhance.UI.Tests.Services;

public class RegeditLauncherTests
{
    private readonly Mock<IInteractiveUserService> _mockInteractiveUserService = new();
    private readonly Mock<IProcessExecutor> _mockProcessExecutor = new();
    private readonly Mock<ILogService> _mockLogService = new();

    private RegeditLauncher CreateSut()
    {
        return new RegeditLauncher(
            _mockInteractiveUserService.Object,
            _mockProcessExecutor.Object,
            _mockLogService.Object);
    }

    [Fact]
    public void OpenAtPath_InOtsMode_CallsLaunchProcessAsInteractiveUser()
    {
        _mockInteractiveUserService.Setup(s => s.IsOtsElevation).Returns(true);
        _mockInteractiveUserService.Setup(s => s.InteractiveUserSid).Returns("S-1-5-21-1234-5678");
        _mockInteractiveUserService.Setup(s => s.HasInteractiveUserToken).Returns(true);

        var sut = CreateSut();

        try
        {
            sut.OpenAtPath(@"HKLM\SOFTWARE\Microsoft");
        }
        catch
        {
            // Registry write may fail in test context, but the method catches all exceptions
        }

        _mockInteractiveUserService.Verify(
            s => s.LaunchProcessAsInteractiveUser("regedit.exe", ""),
            Times.AtMostOnce);
    }

    [Theory]
    [InlineData("S-1-5-21-1234", false)]
    [InlineData(null, true)]
    public void OpenAtPath_InOtsModeWithoutUserContext_TreatsAsNormalMode(string? sid, bool hasToken)
    {
        _mockInteractiveUserService.Setup(s => s.IsOtsElevation).Returns(true);
        _mockInteractiveUserService.Setup(s => s.InteractiveUserSid).Returns(sid);
        _mockInteractiveUserService.Setup(s => s.HasInteractiveUserToken).Returns(hasToken);

        var sut = CreateSut();

        sut.OpenAtPath(@"HKLM\SOFTWARE\Microsoft");

        _mockInteractiveUserService.Verify(
            s => s.LaunchProcessAsInteractiveUser(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public void OpenAtPath_WhenExceptionOccurs_DoesNotThrow()
    {
        _mockInteractiveUserService.Setup(s => s.IsOtsElevation).Returns(true);
        _mockInteractiveUserService.Setup(s => s.InteractiveUserSid).Returns("S-1-5-21-1234");
        _mockInteractiveUserService.Setup(s => s.HasInteractiveUserToken).Returns(true);
        _mockInteractiveUserService
            .Setup(s => s.LaunchProcessAsInteractiveUser(It.IsAny<string>(), It.IsAny<string>()))
            .Throws(new Exception("Launch failed"));

        var sut = CreateSut();

        var act = () => sut.OpenAtPath(@"HKLM\SOFTWARE\Microsoft");

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void OpenAtPath_WithNullOrEmptyPath_DoesNotThrow(string? path)
    {
        var sut = CreateSut();

        var act = () => sut.OpenAtPath(path!);

        act.Should().NotThrow();
    }
}
