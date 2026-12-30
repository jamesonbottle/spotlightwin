using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Spotlight.App.Views;

/// <summary>Draws the list's position beside it, where it takes no input.</summary>
public sealed partial class SearchView
{
    private ScrollViewer? _scroller;

    private static ScrollViewer? FindScroller(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if ((child as ScrollViewer ?? FindScroller(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void ShowPosition()
    {
        if (_scroller is null)
        {
            if (FindScroller(ResultList) is not { } scroller)
            {
                return;
            }

            _scroller = scroller;
            // Scrolling moves the content without a new layout.
            scroller.ViewChanged += (_, _) => ShowPosition();
        }

        var scrollable = _scroller.ScrollableHeight;
        // Also hides it for a fraction of a pixel left over by rounding.
        if (scrollable < 1)
        {
            ScrollThumb.Visibility = Visibility.Collapsed;
            return;
        }

        var track = _scroller.ViewportHeight;
        var height = Math.Max(
            track * track / (track + scrollable), (double)Application.Current.Resources["ScrollThumbMinHeight"]);
        ScrollThumb.Height = height;
        ScrollThumbOffset.Y = (track - height) * Math.Clamp(_scroller.VerticalOffset / scrollable, 0, 1);
        ScrollThumb.Visibility = Visibility.Visible;
    }
}
