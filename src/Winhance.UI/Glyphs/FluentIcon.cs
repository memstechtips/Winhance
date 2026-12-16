using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Winhance.UI.Glyphs.Controls;

// XAML styles and bindings set these in either order. FontIcon retains native theme and text scaling.
public sealed partial class FluentIcon : FontIcon
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(Icon), typeof(FluentIcon), new PropertyMetadata(Icon.Settings, Refresh));

    public static readonly DependencyProperty IconVariantProperty = DependencyProperty.Register(
        nameof(IconVariant), typeof(IconVariant), typeof(FluentIcon), new PropertyMetadata(IconVariant.Regular, Refresh));

    public Icon Icon
    {
        get => (Icon)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public IconVariant IconVariant
    {
        get => (IconVariant)GetValue(IconVariantProperty);
        set => SetValue(IconVariantProperty, value);
    }

    public FluentIcon()
    {
        FontFamily = new FontFamily(Family);
        RegisterPropertyChangedCallback(FlowDirectionProperty, static (sender, _) => ((FluentIcon)sender).UpdateGlyph());
        UpdateGlyph();
    }

    private static void Refresh(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((FluentIcon)sender).UpdateGlyph();

    private void UpdateGlyph() => Glyph = GlyphFor(Icon, IconVariant, FlowDirection == FlowDirection.RightToLeft);

    private const string Family = "ms-appx:///Assets/WinhanceIcons.otf#Winhance Icons";

    private static string GlyphFor(Icon icon, IconVariant variant, bool rtl) =>
        char.ConvertFromUtf32((rtl ? 0x100000 : 0xF0000) + (int)icon * 4 + (int)variant);

    public static FontIconSource Source(Icon icon, IconVariant variant) => new()
    {
        FontFamily = new FontFamily(Family),
        Glyph = GlyphFor(icon, variant, false),
    };
}
