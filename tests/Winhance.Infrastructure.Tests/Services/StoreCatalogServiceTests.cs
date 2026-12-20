using System.Net;
using System.Text;
using FluentAssertions;
using Moq;
using Moq.Protected;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;
using Winhance.Infrastructure.Features.SoftwareApps.Services;
using Xunit;

namespace Winhance.Infrastructure.Tests.Services;

public class StoreCatalogServiceTests
{
    private const string CalcFamily = "Microsoft.WindowsCalculator_8wekyb3d8bbwe";
    private const string NotepadFamily = "Microsoft.WindowsNotepad_8wekyb3d8bbwe";

    private readonly Mock<HttpMessageHandler> _handler = new();
    private readonly Mock<IWindowsRegistryService> _registry = new();
    private readonly Mock<IInteractiveUserService> _interactiveUser = new();
    private readonly Mock<IFileSystemService> _fileSystem = new();
    private readonly Mock<ILogService> _log = new();
    private readonly List<HttpRequestMessage> _requests = [];

    private static readonly StoreCatalogApp[] Apps =
    [
        new("9WZDNCRFHVN5", CalcFamily),
        new("9MSMLRH6LZF3", NotepadFamily),
        new("9NBLGGH4NNS1", "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe"),
    ];

    private static string Packed(string dotted)
    {
        PackedVersion.TryFromDotted(dotted, out var packed);
        return packed.ToString();
    }

    private static readonly string Windows10 = Packed("10.0.17763.0");

    private static string Package(string family, string version, int rank = 30000) =>
        $$"""
        {"PackageFamilyName":"{{family}}","Version":"{{Packed(version)}}","PackageRank":{{rank}},"PackageFormat":"MsixBundle","Architectures":["neutral"],
         "PlatformDependencies":[{"PlatformName":"Windows.Universal","MinVersion":"{{Windows10}}"}]}
        """;

    private static string Catalog(params string[] packages) =>
        """{"Products":[{"DisplaySkuAvailabilities":[{"Sku":{"Properties":{"Packages":[@PACKAGES@]}}}]}]}"""
            .Replace("@PACKAGES@", string.Join(',', packages));

    private StoreCatalogService Sut(HttpResponseMessage? response = null, Exception? failure = null)
    {
        var setup = _handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
        if (failure is not null)
            setup.ThrowsAsync(failure);
        else
            setup.Callback<HttpRequestMessage, CancellationToken>((request, _) => _requests.Add(request)).ReturnsAsync(response!);
        return new StoreCatalogService(new HttpClient(_handler.Object), _registry.Object, _interactiveUser.Object, _fileSystem.Object, _log.Object);
    }

    private static HttpResponseMessage Ok(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private void Installed(params string[] keys) =>
        _registry.Setup(r => r.GetSubKeyNames(InstalledStoreVersions.Applications)).Returns(keys);

    [Fact]
    public async Task GetCatalogUpdatesAsync_WithMultipleIds_RequestsOnceAndNamesOnlyNewerApps()
    {
        Installed(
            "Microsoft.WindowsCalculator_2021.2502.2.0_neutral_~_8wekyb3d8bbwe",
            "Microsoft.WindowsNotepad_11.2607.14.0_neutral_~_8wekyb3d8bbwe");
        var sut = Sut(Ok(Catalog(Package(CalcFamily, "2021.2607.0.0"), Package(NotepadFamily, "11.2607.14.0"))));

        var check = await sut.GetCatalogUpdatesAsync(Apps);

        check.Status.Should().Be(StoreCheckStatus.Complete);
        check.Updates.Should().ContainSingle().Which.Should().Be(
            new KeyValuePair<string, StoreCatalogUpdate>(CalcFamily, new StoreCatalogUpdate("2021.2502.2.0", "2021.2607.0.0")));
        _requests.Should().ContainSingle().Which.RequestUri!.ToString().Should().Be(
            "https://displaycatalog.mp.microsoft.com/v7.0/products?bigIds=9WZDNCRFHVN5,9MSMLRH6LZF3,9NBLGGH4NNS1&market=US&languages=en-us");
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_InstalledHigherThanTheCatalog_IsNotAnUpdate()
    {
        Installed("Microsoft.WindowsCalculator_2021.2700.0.0_neutral_~_8wekyb3d8bbwe");
        var sut = Sut(Ok(Catalog(Package(CalcFamily, "2021.2607.0.0"))));

        var check = await sut.GetCatalogUpdatesAsync(Apps);

        check.Status.Should().Be(StoreCheckStatus.Complete);
        check.Updates.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_InstalledEqualToTheCatalog_IsNotAnUpdate()
    {
        Installed("Microsoft.WindowsCalculator_2021.2607.0.0_neutral_~_8wekyb3d8bbwe");
        var sut = Sut(Ok(Catalog(Package(CalcFamily, "2021.2607.0.0"))));

        var check = await sut.GetCatalogUpdatesAsync(Apps);

        check.Status.Should().Be(StoreCheckStatus.Complete);
        check.Updates.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_NoProductsForAnId_OffersNoUpdate()
    {
        Installed("Microsoft.DesktopAppInstaller_2025.926.104.0_neutral_~_8wekyb3d8bbwe");
        var sut = Sut(Ok("""{"Products":[]}"""));

        var check = await sut.GetCatalogUpdatesAsync(Apps);

        check.Status.Should().Be(StoreCheckStatus.Complete);
        check.Updates.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_AppWithNoRegistryKey_MakesNoClaim()
    {
        Installed();
        var sut = Sut(Ok(Catalog(Package(CalcFamily, "2021.2607.0.0"))));

        var check = await sut.GetCatalogUpdatesAsync(Apps);

        check.Status.Should().Be(StoreCheckStatus.Complete);
        check.Updates.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_ServerError_ReportsFailure()
    {
        Installed("Microsoft.WindowsCalculator_2021.2502.2.0_neutral_~_8wekyb3d8bbwe");
        var sut = Sut(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        (await sut.GetCatalogUpdatesAsync(Apps)).Status.Should().Be(StoreCheckStatus.Failed);
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_NetworkFailure_ReportsFailure()
    {
        Installed("Microsoft.WindowsCalculator_2021.2502.2.0_neutral_~_8wekyb3d8bbwe");
        var sut = Sut(failure: new HttpRequestException("offline"));

        (await sut.GetCatalogUpdatesAsync(Apps)).Status.Should().Be(StoreCheckStatus.Failed);
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_UnreadableBody_ReportsFailure()
    {
        Installed("Microsoft.WindowsCalculator_2021.2502.2.0_neutral_~_8wekyb3d8bbwe");
        var sut = Sut(Ok("<html>not json</html>"));

        (await sut.GetCatalogUpdatesAsync(Apps)).Status.Should().Be(StoreCheckStatus.Failed);
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_NoApps_MakesNoRequest()
    {
        var sut = Sut(Ok(Catalog()));

        (await sut.GetCatalogUpdatesAsync([])).Status.Should().Be(StoreCheckStatus.Skipped);
        _requests.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_CallerCancellation_IsNotSwallowed()
    {
        Installed("Microsoft.WindowsCalculator_2021.2502.2.0_neutral_~_8wekyb3d8bbwe");
        var sut = Sut(failure: new OperationCanceledException());
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var act = () => sut.GetCatalogUpdatesAsync(Apps, cancelled.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private string SetupStoreCli(InteractiveProcessResult? result = null, Exception? failure = null)
    {
        var localAppData = Path.Combine("C:", "Users", "Marco", "AppData", "Local");
        var exePath = Path.Combine(localAppData, "Microsoft", "WindowsApps", "store.exe");
        _interactiveUser.Setup(u => u.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData)).Returns(localAppData);
        _fileSystem.Setup(f => f.FileExists(exePath)).Returns(true);
        var setup = _interactiveUser.Setup(u => u.RunProcessAsShellUserAsync(
            exePath, "updates --format jsonl", null, null, It.IsAny<CancellationToken>(), 10_000, null));
        if (failure is not null)
            setup.ThrowsAsync(failure);
        else
            setup.ReturnsAsync(result);
        return exePath;
    }

    [Fact]
    public async Task MergeUpdates_WithFlightedApps_PrefersExactCatalogVersion()
    {
        const string phoneLinkFamily = "Microsoft.YourPhone_8wekyb3d8bbwe";
        Installed("Microsoft.WindowsCalculator_2021.2502.2.0_neutral_~_8wekyb3d8bbwe");
        SetupStoreCli(new InteractiveProcessResult(0,
            $$$"""
            {"schemaVersion":1,"command":"updates","type":"item","data":{"packageId":"{{{CalcFamily}}}","version":"2021.2502.2.0","status":"StoreUpdateAvailable"}}
            {"schemaVersion":1,"command":"updates","type":"item","data":{"packageId":"{{{phoneLinkFamily}}}","version":"0.26102.184.0","status":"StoreUpdateAvailable"}}
            """, string.Empty));
        var sut = Sut(Ok(Catalog(Package(CalcFamily, "2021.2607.0.0"))));

        var catalog = await sut.GetCatalogUpdatesAsync(Apps);
        var cli = await sut.GetCliUpdatesAsync();
        var merged = StoreCatalogService.MergeUpdates(catalog, cli);

        cli.Status.Should().Be(StoreCheckStatus.Complete);
        merged.Updates.Should().BeEquivalentTo(new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase)
        {
            [CalcFamily] = new("2021.2502.2.0", "2021.2607.0.0"),
            [phoneLinkFamily] = new("0.26102.184.0", null),
        });
    }

    [Fact]
    public async Task GetCliUpdatesAsync_WhenMissing_SkipsWithoutWarning()
    {
        var sut = Sut(Ok(Catalog()));

        (await sut.GetCliUpdatesAsync()).Status.Should().Be(StoreCheckStatus.Skipped);
        _log.Verify(l => l.LogWarning(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetCliUpdatesAsync_WhenShellTokenIsNull_LogsDebugAndSkips()
    {
        SetupStoreCli(result: null);
        var sut = Sut(Ok(Catalog()));

        (await sut.GetCliUpdatesAsync()).Status.Should().Be(StoreCheckStatus.Skipped);
        _log.Verify(l => l.LogDebug(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        _log.Verify(l => l.LogWarning(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetCliUpdatesAsync_WhenNonZeroExit_LogsDebugAndReportsFailure()
    {
        SetupStoreCli(new InteractiveProcessResult(1, string.Empty, "error"));
        var sut = Sut(Ok(Catalog()));

        (await sut.GetCliUpdatesAsync()).Status.Should().Be(StoreCheckStatus.Failed);
        _log.Verify(l => l.LogDebug(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        _log.Verify(l => l.LogWarning(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetCliUpdatesAsync_WhenProcessThrows_LogsWarningAndReportsFailure()
    {
        SetupStoreCli(failure: new InvalidOperationException("boom"));
        var sut = Sut(Ok(Catalog()));

        (await sut.GetCliUpdatesAsync()).Status.Should().Be(StoreCheckStatus.Failed);
        _log.Verify(l => l.LogWarning(It.Is<string>(m => m.StartsWith("Store CLI update check failed:")), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task GetCliUpdatesAsync_CallerCancellation_IsNotSwallowed()
    {
        SetupStoreCli(failure: new OperationCanceledException());
        var sut = Sut(Ok(Catalog()));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var act = () => sut.GetCliUpdatesAsync(cancelled.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_WhenAppsExceedTwenty_ChunksBigIdsByTwentyAndMergesBatches()
    {
        var apps = Enumerable.Range(1, 25)
            .Select(i => new StoreCatalogApp($"9NTEST0000{i:D2}", $"Contoso.App{i:D2}_8wekyb3d8bbwe"))
            .ToList();
        Installed(
            "Contoso.App01_1.0.0.0_neutral_~_8wekyb3d8bbwe",
            "Contoso.App25_1.0.0.0_neutral_~_8wekyb3d8bbwe");
        _handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Callback<HttpRequestMessage, CancellationToken>((request, _) => _requests.Add(request))
            .ReturnsAsync((HttpRequestMessage request, CancellationToken _) =>
            {
                var query = request.RequestUri!.Query;
                return query.Contains("9NTEST000001")
                    ? Ok(Catalog(Package(apps[0].FamilyName, "2.0.0.0")))
                    : Ok(Catalog(Package(apps[24].FamilyName, "3.0.0.0")));
            });
        var sut = new StoreCatalogService(new HttpClient(_handler.Object), _registry.Object, _interactiveUser.Object, _fileSystem.Object, _log.Object);

        var check = await sut.GetCatalogUpdatesAsync(apps);

        _requests.Should().HaveCount(2);
        Uri.UnescapeDataString(_requests[0].RequestUri!.Query).Split("bigIds=")[1].Split('&')[0].Split(',').Should().HaveCount(20);
        Uri.UnescapeDataString(_requests[1].RequestUri!.Query).Split("bigIds=")[1].Split('&')[0].Split(',').Should().HaveCount(5);
        check.Status.Should().Be(StoreCheckStatus.Complete);
        check.Updates.Should().BeEquivalentTo(new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase)
        {
            [apps[0].FamilyName] = new("1.0.0.0", "2.0.0.0"),
            [apps[24].FamilyName] = new("1.0.0.0", "3.0.0.0"),
        });
    }

    [Fact]
    public async Task GetCatalogUpdatesAsync_WhenOneBatchFails_KeepsOtherOffersAndReportsFailure()
    {
        var apps = Enumerable.Range(1, 21)
            .Select(i => new StoreCatalogApp($"9NTEST0000{i:D2}", $"Contoso.App{i:D2}_8wekyb3d8bbwe"))
            .ToList();
        Installed("Contoso.App21_1.0.0.0_neutral_~_8wekyb3d8bbwe");
        _handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage request, CancellationToken _) => request.RequestUri!.Query.Contains(apps[20].StoreId)
                ? Ok(Catalog(Package(apps[20].FamilyName, "2.0.0.0")))
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var sut = new StoreCatalogService(new HttpClient(_handler.Object), _registry.Object, _interactiveUser.Object, _fileSystem.Object, _log.Object);

        var check = await sut.GetCatalogUpdatesAsync(apps);

        check.Status.Should().Be(StoreCheckStatus.Failed);
        check.Updates.Should().ContainSingle().Which.Key.Should().Be(apps[20].FamilyName);
    }

    [Fact]
    public void MergeUpdates_WithBothChecksSkipped_DoesNotReportFailure()
    {
        var check = StoreCatalogService.MergeUpdates(StoreUpdateCheck.Skipped, StoreUpdateCheck.Skipped);

        check.Status.Should().Be(StoreCheckStatus.Skipped);
        check.Updates.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCliUpdatesAsync_WhenInstalled_PassesBoundedTenSecondTimeoutToInteractiveRunner()
    {
        var exePath = SetupStoreCli(new InteractiveProcessResult(0, string.Empty, string.Empty));
        var sut = Sut(Ok(Catalog()));

        var check = await sut.GetCliUpdatesAsync();

        check.Status.Should().Be(StoreCheckStatus.Complete);
        check.Updates.Should().BeEmpty();
        _interactiveUser.Verify(u => u.RunProcessAsShellUserAsync(
            exePath, "updates --format jsonl", null, null, It.IsAny<CancellationToken>(), 10_000, null), Times.Once);
    }

    [Fact]
    public void MergeUpdates_WithOverlappingOffers_PrefersCatalogUpdateAndAddsCliOnlyApps()
    {
        var catalog = new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase)
        {
            [CalcFamily] = new("2021.2502.2.0", "2021.2607.0.0"),
        };
        var cli = new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase)
        {
            [CalcFamily] = new("2021.2502.2.0", null, "9WZDNCRFHVN5"),
            [NotepadFamily] = new("11.2500.0.0", null, "9MSMLRH6LZF3"),
        };

        var merged = StoreCatalogService.MergeUpdates(new StoreUpdateCheck(catalog), new StoreUpdateCheck(cli));

        merged.Updates.Should().BeEquivalentTo(new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase)
        {
            [CalcFamily] = new("2021.2502.2.0", "2021.2607.0.0"),
            [NotepadFamily] = new("11.2500.0.0", null, "9MSMLRH6LZF3"),
        });
    }
}
