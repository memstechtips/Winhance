using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace Winhance.UI.Features.Common.Helpers;

public sealed record InlineLinkText(string Before, string Link, string After, Action? OnClick = null)
{
    public string PlainText => string.Concat(Before, Link, After);

    // Splits a localized "{0} ... {1}" template around the link placeholder without string.Format,
    // so a translator's stray brace cannot throw.
    public static InlineLinkText FromTemplate(string template, string linkText, string? secondArg = null, Action? onClick = null)
    {
        var state = secondArg ?? string.Empty;
        var marker = template.IndexOf("{0}", StringComparison.Ordinal);
        if (marker < 0)
            return new InlineLinkText(string.Empty, linkText, " " + template.Replace("{1}", state), onClick);

        var before = template[..marker].Replace("{1}", state);
        var after = template[(marker + 3)..].Replace("{1}", state);
        return new InlineLinkText(before, linkText, after, onClick);
    }
}

// A link inside running text. A HyperlinkButton is its own box and breaks the line it sits in.
public static class InlineLink
{
    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.RegisterAttached(
            "Content",
            typeof(InlineLinkText),
            typeof(InlineLink),
            new PropertyMetadata(null, OnContentChanged));

    public static InlineLinkText? GetContent(DependencyObject obj) =>
        (InlineLinkText?)obj.GetValue(ContentProperty);

    public static void SetContent(DependencyObject obj, InlineLinkText? value) =>
        obj.SetValue(ContentProperty, value);

    public static Hyperlink Create(string text, Action? onClick = null, string? toolTip = null)
    {
        var link = new Hyperlink { UnderlineStyle = UnderlineStyle.None };
        link.Inlines.Add(new Run { Text = text });
        if (onClick is not null)
            link.Click += (_, _) => onClick();
        if (toolTip is not null)
        {
            ToolTipService.SetToolTip(link, toolTip);
            AutomationProperties.SetHelpText(link, toolTip);
        }
        return link;
    }

    private static void OnContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock block)
            return;

        block.Inlines.Clear();
        if (e.NewValue is not InlineLinkText spec)
            return;

        if (!string.IsNullOrEmpty(spec.Before))
            block.Inlines.Add(new Run { Text = spec.Before });
        if (!string.IsNullOrEmpty(spec.Link))
            block.Inlines.Add(Create(spec.Link, spec.OnClick));
        if (!string.IsNullOrEmpty(spec.After))
            block.Inlines.Add(new Run { Text = spec.After });
    }
}
