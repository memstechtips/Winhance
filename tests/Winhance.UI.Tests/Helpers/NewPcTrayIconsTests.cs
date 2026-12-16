using Microsoft.Win32;
using Moq;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.UI.Helpers;
using Xunit;

namespace Winhance.UI.Tests.Helpers;

public class NewPcTrayIconsTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(null, false)]
    public void Refresh_OnlyPromotesUnsetRegisteredIconsWhileShowAllIsActive(int? chevron, bool expected)
    {
        var registry = new Mock<IWindowsRegistryService>();
        registry.Setup(r => r.GetValue(NewPcTrayIcons.Tray, "SystemTrayChevronVisibility")).Returns(chevron);
        registry.Setup(r => r.GetSubKeyNames(NewPcTrayIcons.Icons)).Returns(["new", "hidden", "visible", "empty"]);
        foreach (var id in new[] { "new", "hidden", "visible" })
        {
            var path = NewPcTrayIcons.Icons + @"\" + id;
            registry.Setup(r => r.GetValue(path, "ExecutablePath")).Returns(id + ".exe");
            registry.Setup(r => r.ValueExists(path, "IsPromoted")).Returns(id != "new");
        }

        NewPcTrayIcons.Refresh(registry.Object, Mock.Of<ILogService>());

        registry.Verify(r => r.SetValue(NewPcTrayIcons.Icons + @"\new", "IsPromoted", 1, RegistryValueKind.DWord),
            expected ? Times.Once() : Times.Never());
        registry.Verify(r => r.SetValue(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<RegistryValueKind>()),
            expected ? Times.Once() : Times.Never());
    }
}
