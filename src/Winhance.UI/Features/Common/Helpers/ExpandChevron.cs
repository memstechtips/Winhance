using Winhance.UI.Glyphs;

namespace Winhance.UI.Features.Common.Helpers;

internal static class ExpandChevron
{
    public static Icon For(bool isExpanded) => isExpanded ? Icon.ChevronUp : Icon.ChevronDown;
}
