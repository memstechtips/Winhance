using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Winhance.UI.Features.Common.Helpers;

// WinUI 3's AutoSuggestBox/TextBox template renders the placeholder in a ContentPresenter named
// "PlaceholderTextContentPresenter" with no TextTrimming knob. When it doesn't fit (system text scale above
// 100% outgrows the fixed 220dp search box; the German "Tippen Sie hier, um zu suchen..." is wider than
// English) we walk to the placeholder TextBlock on Loaded and set TextTrimming + NoWrap so it single-lines
// with "...". Use: <AutoSuggestBox helpers:AutoSuggestBoxExtensions.PlaceholderEllipsis="True" />
public static class AutoSuggestBoxExtensions
{
    public static readonly DependencyProperty PlaceholderEllipsisProperty =
        DependencyProperty.RegisterAttached(
            "PlaceholderEllipsis",
            typeof(bool),
            typeof(AutoSuggestBoxExtensions),
            new PropertyMetadata(false, OnPlaceholderEllipsisChanged));

    public static bool GetPlaceholderEllipsis(DependencyObject obj) =>
        (bool)obj.GetValue(PlaceholderEllipsisProperty);

    public static void SetPlaceholderEllipsis(DependencyObject obj, bool value) =>
        obj.SetValue(PlaceholderEllipsisProperty, value);

    private static void OnPlaceholderEllipsisChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not AutoSuggestBox box) return;
        if (e.NewValue is true)
        {
            box.Loaded += OnLoaded;
        }
        else
        {
            box.Loaded -= OnLoaded;
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is AutoSuggestBox box) ApplyTrimming(box);
    }

    private static void ApplyTrimming(DependencyObject root)
    {
        var presenter = FindDescendant<FrameworkElement>(root, fe => fe.Name == "PlaceholderTextContentPresenter");
        if (presenter is null) return;

        // ContentPresenter renders string content via a TextBlock child once it
        // measures. If that child already exists, set it now; otherwise hook
        // the presenter's Loaded to retry after layout fills it in.
        if (TryTrimPlaceholder(presenter))
            return;

        presenter.Loaded += (_, _) => TryTrimPlaceholder(presenter);
    }

    private static bool TryTrimPlaceholder(DependencyObject presenter)
    {
        if (FindDescendant<TextBlock>(presenter) is not { } tb)
            return false;

        tb.TextTrimming = TextTrimming.CharacterEllipsis;
        tb.TextWrapping = TextWrapping.NoWrap;
        return true;
    }

    private static T? FindDescendant<T>(DependencyObject root, Func<T, bool>? predicate = null) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match && (predicate is null || predicate(match))) return match;
            if (FindDescendant(child, predicate) is { } hit) return hit;
        }
        return null;
    }
}
