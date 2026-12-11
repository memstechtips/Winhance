using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;
using Winhance.Infrastructure.Features.SoftwareApps.Services;
using Xunit;

namespace Winhance.Infrastructure.Tests.Services;

public class IgnoredAppUpdatesServiceTests
{
    private readonly Mock<IUserPreferencesService> _preferences = new();
    private Dictionary<string, string>? _saved;

    public IgnoredAppUpdatesServiceTests()
    {
        _preferences
            .Setup(p => p.SetPreferenceAsync(UserPreferenceKeys.IgnoredAppUpdates, It.IsAny<Dictionary<string, string>>()))
            .Callback<string, Dictionary<string, string>>((_, map) => _saved = map)
            .ReturnsAsync(OperationResult.Succeeded());
    }

    private IgnoredAppUpdatesService CreateSut() => new(_preferences.Object);

    [Fact]
    public async Task IgnoreAsync_PersistsEntryAndRaisesChanged()
    {
        var sut = CreateSut();
        var changedCount = 0;
        sut.Changed += (_, _) => changedCount++;

        await sut.IgnoreAsync("winget:Python.Python.3.12", "Python 3.12");

        sut.IsIgnored("winget:Python.Python.3.12").Should().BeTrue();
        sut.IsIgnored("WINGET:python.python.3.12").Should().BeTrue();
        sut.IsIgnored("other", "winget:Python.Python.3.12").Should().BeTrue();
        sut.GetAll().Should().ContainSingle(e => e.Key == "winget:Python.Python.3.12" && e.Name == "Python 3.12");
        _saved.Should().ContainKey("winget:Python.Python.3.12").WhoseValue.Should().Be("Python 3.12");
        changedCount.Should().Be(1);
    }

    [Fact]
    public async Task AllowAsync_RemovesMatchingKeyOrFallbackAndRaisesChanged()
    {
        _preferences
            .Setup(p => p.GetPreference<Dictionary<string, string>?>(UserPreferenceKeys.IgnoredAppUpdates, null))
            .Returns(new Dictionary<string, string>
            {
                ["winget:Python.Python.3.12"] = "Python 3.12",
                ["Git"] = "Git",
            });
        var sut = CreateSut();
        var changedCount = 0;
        sut.Changed += (_, _) => changedCount++;

        await sut.AllowAsync("WINGET:PYTHON.PYTHON.3.12");

        sut.IsIgnored("winget:Python.Python.3.12").Should().BeFalse();
        sut.IsIgnored("Git").Should().BeTrue();
        _saved.Should().ContainKey("Git").And.NotContainKey("winget:Python.Python.3.12");
        changedCount.Should().Be(1);

        await sut.AllowAsync("winget:Git.Git", "Git");
        sut.IsIgnored("Git").Should().BeFalse();
        _saved.Should().BeEmpty();
        changedCount.Should().Be(2);
    }

    [Fact]
    public void GetAll_ReturnsEntriesSortedByName()
    {
        _preferences
            .Setup(p => p.GetPreference<Dictionary<string, string>?>(UserPreferenceKeys.IgnoredAppUpdates, null))
            .Returns(new Dictionary<string, string>
            {
                ["z"] = "Zoom",
                ["a"] = "7-Zip",
                ["p"] = "Python",
            });

        var sut = CreateSut();

        sut.GetAll().Select(e => e.Name).Should().Equal("7-Zip", "Python", "Zoom");
    }
}
