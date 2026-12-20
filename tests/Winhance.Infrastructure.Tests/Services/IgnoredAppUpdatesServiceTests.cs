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
    public async Task IgnoreAsync_NewEntry_PersistsAndRaisesChanged()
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
    public async Task AllowAsync_MatchingKeyOrFallback_RemovesEntryAndRaisesChanged()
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
    public void GetAll_SavedEntries_SortsByName()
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveChangeAsync_WriteFails_LeavesTheLastSavedChoiceUntilRetryAndReload(bool ignore)
    {
        _saved = ignore ? [] : new Dictionary<string, string> { ["Git"] = "Git" };
        _preferences.Setup(p => p.GetPreference<Dictionary<string, string>?>(UserPreferenceKeys.IgnoredAppUpdates, null))
            .Returns(() => _saved);
        var attempts = 0;
        _preferences.Setup(p => p.SetPreferenceAsync(UserPreferenceKeys.IgnoredAppUpdates, It.IsAny<Dictionary<string, string>>()))
            .Returns<string, Dictionary<string, string>>((_, entries) =>
            {
                if (++attempts == 1)
                    return Task.FromResult(OperationResult.Failed("disk full"));
                _saved = entries;
                return Task.FromResult(OperationResult.Succeeded());
            });
        var sut = CreateSut();
        var changes = 0;
        sut.Changed += (_, _) => changes++;
        Task<OperationResult> SaveAsync() => ignore ? sut.IgnoreAsync("Git", "Git") : sut.AllowAsync("Git");

        (await SaveAsync()).Success.Should().BeFalse();

        changes.Should().Be(0);
        sut.IsIgnored("Git").Should().Be(!ignore);
        CreateSut().IsIgnored("Git").Should().Be(!ignore);

        (await SaveAsync()).Success.Should().BeTrue();

        attempts.Should().Be(2);
        changes.Should().Be(1);
        sut.IsIgnored("Git").Should().Be(ignore);
        CreateSut().IsIgnored("Git").Should().Be(ignore);
    }

    [Fact]
    public async Task IgnoreAsync_TwoOverlappingWrites_PublishesOnlySavedChoicesAndKeepsBoth()
    {
        var firstSave = new TaskCompletionSource<OperationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _preferences.SetupSequence(p => p.SetPreferenceAsync(UserPreferenceKeys.IgnoredAppUpdates, It.IsAny<Dictionary<string, string>>()))
            .Returns(firstSave.Task)
            .ReturnsAsync(OperationResult.Succeeded());
        var sut = CreateSut();

        var first = sut.IgnoreAsync("Git", "Git");
        var second = sut.IgnoreAsync("Firefox", "Firefox");

        sut.GetAll().Should().BeEmpty();
        _preferences.Verify(p => p.SetPreferenceAsync(UserPreferenceKeys.IgnoredAppUpdates, It.IsAny<Dictionary<string, string>>()), Times.Once);
        firstSave.SetResult(OperationResult.Succeeded());
        await Task.WhenAll(first, second);

        sut.GetAll().Select(e => e.Key).Should().BeEquivalentTo("Git", "Firefox");
        _preferences.Verify(p => p.SetPreferenceAsync(UserPreferenceKeys.IgnoredAppUpdates,
            It.Is<Dictionary<string, string>>(map => map.ContainsKey("Git") && map.ContainsKey("Firefox"))), Times.Once);
    }

    [Fact]
    public async Task AllowAsync_LegacyAndCurrentKeysExist_RemovesAllAliasesTogether()
    {
        var sut = CreateSut();
        await sut.IgnoreAsync("program:user:firefox", "Firefox");
        await sut.IgnoreAsync("reg:user:Firefox 1", "Firefox");
        await sut.IgnoreAsync("firefox", "Firefox");

        sut.IsIgnored("missing", null, "reg:user:Firefox 1").Should().BeTrue();
        await sut.AllowAsync("program:user:firefox", "firefox", "reg:user:Firefox 1");

        sut.GetAll().Should().BeEmpty();
        _saved.Should().BeEmpty();
    }
}
