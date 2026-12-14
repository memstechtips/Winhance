using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Infrastructure.Features.SoftwareApps.Services;
using Xunit;

namespace Winhance.Infrastructure.Tests.Services;

public class StoreCliUpdatesTests
{
    [Fact]
    public void FindExecutablePath_WhenStoreExeExists_ReturnsCombinedPath()
    {
        var interactiveUser = new Mock<IInteractiveUserService>();
        var fileSystem = new Mock<IFileSystemService>();
        var localAppData = Path.Combine("C:", "Users", "Marco", "AppData", "Local");
        var expected = Path.Combine(localAppData, "Microsoft", "WindowsApps", "store.exe");
        interactiveUser.Setup(u => u.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData)).Returns(localAppData);
        fileSystem.Setup(f => f.FileExists(expected)).Returns(true);

        StoreCliUpdates.FindExecutablePath(interactiveUser.Object, fileSystem.Object).Should().Be(expected);
    }

    [Fact]
    public void FindExecutablePath_WhenMissing_ReturnsNull()
    {
        var interactiveUser = new Mock<IInteractiveUserService>();
        var fileSystem = new Mock<IFileSystemService>();
        var localAppData = Path.Combine("C:", "Users", "Marco", "AppData", "Local");
        interactiveUser.Setup(u => u.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData)).Returns(localAppData);
        fileSystem.Setup(f => f.FileExists(It.IsAny<string>())).Returns(false);

        StoreCliUpdates.FindExecutablePath(interactiveUser.Object, fileSystem.Object).Should().BeNull();
    }

    [Fact]
    public void FindExecutablePath_WhenLocalAppDataIsEmpty_ReturnsNull()
    {
        var interactiveUser = new Mock<IInteractiveUserService>();
        var fileSystem = new Mock<IFileSystemService>();

        StoreCliUpdates.FindExecutablePath(interactiveUser.Object, fileSystem.Object).Should().BeNull();
    }

    [Fact]
    public void ParseJsonLines_ExtractsStoreUpdateAvailableItemsAndIgnoresOthers()
    {
        const string stdout = """
            not json at all
            {"schemaVersion":1,"command":"updates","type":"item","data":{"packageId":"Microsoft.YourPhone_8wekyb3d8bbwe","storeId":"9NMPJ99VJBWV","version":"0.26102.184.0","status":"StoreUpdateAvailable"}}
            {"schemaVersion":1,"command":"updates","type":"item","data":{"packageId":"Microsoft.ScreenSketch_8wekyb3d8bbwe","storeId":null,"version":"Unknown","status":"storeupdateavailable"}}
            {"schemaVersion":1,"command":"updates","type":"item","data":{"packageId":"Microsoft.WindowsCalculator_8wekyb3d8bbwe","version":"11.2502.2.0","status":"AlreadyUpToDate"}}
            {"schemaVersion":1,"command":"updates","type":"item","data":{"packageId":"Contoso.External_8wekyb3d8bbwe","version":"1.0.0.0","status":"ExternalUpdateAvailable"}}
            {"schemaVersion":1,"command":"updates","type":"item","data":{"packageId":"","version":"1.0.0.0","status":"StoreUpdateAvailable"}}
            {"schemaVersion":1,"command":"updates","type":"completed","data":{"status":"succeeded","count":2,"partial":false}}
            [1, 2, 3]
            """;

        var parsed = StoreCliUpdates.ParseJsonLines(stdout);

        parsed.Should().BeEquivalentTo(new Dictionary<string, StoreCatalogUpdate>(StringComparer.OrdinalIgnoreCase)
        {
            ["Microsoft.YourPhone_8wekyb3d8bbwe"] = new("0.26102.184.0", null, "9NMPJ99VJBWV"),
            ["Microsoft.ScreenSketch_8wekyb3d8bbwe"] = new(null, null, null),
        });
    }
}
