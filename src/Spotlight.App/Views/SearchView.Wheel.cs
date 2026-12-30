using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Spotlight.App.Styles;
using Spotlight.Core;

namespace Spotlight.App.Views;

/// <summary>One wheel notch moves the list by one row.</summary>
public sealed partial class SearchView
{
    private readonly WheelNotches _wheel = new();
    private Panel? _rows;
    private ScrollViewer? _scroller;
    // Where the list is on its way to: a notch during the movement counts from there.
    private double? _destination;

    // The panel is inside the scroller, so it sees the wheel first and keeps it from the scroller.
    private void AttachWheel()
    {
        if (_rows is null && ResultList.ItemsPanelRoot is { } rows)
        {
            _rows = rows;
            rows.PointerWheelChanged += OnWheel;
        }
    }

    private void OnWheel(object sender, PointerRoutedEventArgs args)
    {
        if (FindScroller() is not { } scroller)
        {
            return;
        }

        args.Handled = true;
        var notches = _wheel.Add(args.GetCurrentPoint(_rows).Properties.MouseWheelDelta);
        if (notches == 0)
        {
            return;
        }

        var height = (double)Application.Current.Resources["ResultRowHeight"];
        var row = Math.Round((_destination ?? scroller.VerticalOffset) / height) - notches;
        var destination = Math.Clamp(row * height, 0, scroller.ScrollableHeight);
        _destination = destination;
        scroller.ChangeView(null, destination, null, disableAnimation: !Motion.Enabled);
    }

    private ScrollViewer? FindScroller()
    {
        if (_scroller is not null)
        {
            return _scroller;
        }

        DependencyObject? element = _rows;
        while (element is not null and not ScrollViewer)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        _scroller = element as ScrollViewer;
        if (_scroller is not null)
        {
            _scroller.ViewChanged += (_, args) =>
            {
                if (!args.IsIntermediate)
                {
                    _destination = null;
                }
            };
        }

        return _scroller;
    }
}
