using System.Globalization;
using System.Xml.Linq;
using Xunit;
using static Winhance.UI.Tests.Conventions.ConventionSource;

namespace Winhance.UI.Tests.Conventions;

public class AppRowConventionTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static XElement Rows() => XDocument.Parse(Text(Ui + "Features/SoftwareApps/Controls/AppTabView.xaml")).Root!;

    [Fact]
    public void CompactRow_Selection_HasOneToggleAndNoNestedCheckBox()
    {
        var row = Rows().Descendants().Single(e => (string?)e.Attribute(Xaml + "Name") == "CompactSelection").Parent!;
        var toggle = Assert.Single(row.Descendants(), e => e.Name.LocalName == "ToggleButton");
        Assert.Equal("{x:Bind IsSelected, Mode=TwoWay}", (string?)toggle.Attribute("IsChecked"));
        Assert.Equal("{x:Bind Name}", (string?)toggle.Attribute("AutomationProperties.Name"));
        Assert.DoesNotContain(row.Descendants(), e => e.Name.LocalName == "CheckBox");
    }

    [Fact]
    public void CheckedApps_AllViews_UseTheSameUntintedOutline()
    {
        var rows = Rows();
        var borders = rows.Descendants().Where(e => (string?)e.Attribute("Style") == "{StaticResource AppSelectionOutline}").ToList();
        Assert.Equal(3, borders.Count);
        Assert.All(borders, border =>
        {
            Assert.Equal("{x:Bind IsSelected, Mode=OneWay}", (string?)border.Attribute(Xaml + "Load"));
            Assert.Null(border.Attribute("Background"));
            Assert.Empty(border.Elements());
        });
        var style = rows.Descendants().Single(e => (string?)e.Attribute(Xaml + "Key") == "AppSelectionOutline");
        Assert.DoesNotContain(style.Elements(), e => (string?)e.Attribute("Property") == "Background");
    }

    [Fact]
    public void AppFallbackAndTitleIcons_FixedSlots_HaveRoomForTheirGlyphs()
    {
        var rows = Rows();
        var common = XDocument.Parse(Text(Ui + "Features/Common/Resources/IconSizes.xaml")).Root!;
        var sizes = rows.Elements().First().Elements().Concat(common.Elements())
            .Where(e => e.Name == Xaml + "Double")
            .ToDictionary(e => "{StaticResource " + e.Attribute(Xaml + "Key")!.Value + "}", e => (double)e);
        var fallbacks = rows.Descendants().Where(e => e.Name.LocalName == "FluentIcon"
            && (string?)e.Attribute("Icon") == "{x:Bind FallbackIcon}").ToList();
        Assert.Equal(3, fallbacks.Count);
        foreach (var icon in fallbacks)
            foreach (var axis in new[] { "Width", "Height" })
                Assert.True(sizes[icon.Attribute("FontSize")!.Value] <= sizes[(icon.Attribute(axis) ?? icon.Parent!.Attribute(axis))!.Value]);

        var title = XDocument.Parse(Text(Ui + "App.xaml")).Descendants()
            .Single(e => (string?)e.Attribute(Xaml + "Key") == "TitleBarButtonStyle");
        string Value(string key) => title.Elements().Single(e => (string?)e.Attribute("Property") == key).Attribute("Value")!.Value;
        var padding = Value("Padding").Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var font = sizes["{StaticResource TitleBarIconFontSize}"];
        Assert.True(font + 2 * padding[0] <= double.Parse(Value("Width"), CultureInfo.InvariantCulture));
        Assert.True(font + 2 * padding[1] <= double.Parse(Value("Height"), CultureInfo.InvariantCulture));
    }
}
