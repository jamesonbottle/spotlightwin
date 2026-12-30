using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Spotlight.App.Views;

/// <summary>
/// Keeps the list at rest on whole rows and draws its position beside it, where it takes no input.
/// </summary>
public sealed partial class SearchView
{
    private ScrollViewer? _scroller;
    private double _restingOffset;

    private void AttachScrolling()
    {
        if (_scroller is not null || FindScroller(ResultList) is not { } scroller)
        {
            return;
        }

        _scroller = scroller;
        scroller.ViewChanged += OnViewChanged;
        // Either size changes how far there is to scroll.
        scroller.SizeChanged += (_, _) => ShowPosition();
        if (scroller.Content is FrameworkElement content)
        {
            content.SizeChanged += (_, _) => ShowPosition();
        }

        ShowPosition();
    }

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

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        ShowPosition();
        if (!e.IsIntermediate)
        {
            SettleOnRow();
        }
    }

    // The wheel and touch can stop between rows, which leaves the last one cut off. Rounded onward
    // in the direction of travel, so that a small move is not undone.
    private void SettleOnRow()
    {
        var row = (double)Application.Current.Resources["ResultRowHeight"];
        var offset = _scroller!.VerticalOffset;
        var rows = offset / row;
        var nearest = Math.Round(rows);
        // Layout rounding leaves fractions of a pixel.
        var onRow = Math.Abs(offset - (nearest * row)) < 1;
        var target = onRow ? offset
            : Math.Min((offset > _restingOffset ? Math.Ceiling(rows) : Math.Floor(rows)) * row, _scroller.ScrollableHeight);
        _restingOffset = target;
        if (Math.Abs(target - offset) >= 1)
        {
            _scroller.ChangeView(null, target, null, disableAnimation: !Styles.Motion.Enabled);
        }
    }

    private void ShowPosition()
    {
        var scrollable = _scroller!.ScrollableHeight;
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
