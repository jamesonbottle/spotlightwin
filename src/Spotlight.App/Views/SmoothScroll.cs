using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Spotlight.App.Styles;
using Spotlight.Core;

namespace Spotlight.App.Views;

/// <summary>
/// Scrolls a list by the mouse wheel and arrow keys with momentum. Touch, precision touchpads and
/// the scrollbar stay with the platform.
/// </summary>
internal sealed class SmoothScroll
{
    // What one notch of a mouse wheel reports.
    private const int Notch = 120;

    private readonly ScrollViewer _viewer;
    private readonly ScrollSpring _spring = new(Metric("ScrollStiffness"));
    private long _last;
    private bool _running;

    private SmoothScroll(ScrollViewer viewer) => _viewer = viewer;

    /// <returns>Null until the list's template is there.</returns>
    public static SmoothScroll? Attach(ListView list)
    {
        if (Find(list) is not { } viewer || VisualTreeHelper.GetChildrenCount(viewer) == 0
            || VisualTreeHelper.GetChild(viewer, 0) is not UIElement root)
        {
            return null;
        }

        var scroll = new SmoothScroll(viewer);
        // Below the viewer, so the wheel is taken before the viewer jumps by it.
        root.PointerWheelChanged += scroll.OnWheel;
        // A drag of the scrollbar or a touch takes over.
        viewer.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => scroll.Stop()), true);
        return scroll;
    }

    /// <summary>Scrolls as little as brings the span between the two offsets into view.</summary>
    public void Reveal(double top, double bottom)
    {
        var offset = _running ? _spring.Target : _viewer.VerticalOffset;
        if (top < offset)
        {
            ScrollTo(top);
        }
        else if (bottom > offset + _viewer.ViewportHeight)
        {
            ScrollTo(bottom - _viewer.ViewportHeight);
        }
    }

    public void Stop()
    {
        if (_running)
        {
            CompositionTarget.Rendering -= OnRendering;
            _running = false;
        }
    }

    private static double Metric(string key) => (double)Application.Current.Resources[key];

    private static ScrollViewer? Find(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if ((child as ScrollViewer ?? Find(child)) is { } viewer)
            {
                return viewer;
            }
        }

        return null;
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(_viewer).Properties.MouseWheelDelta;
        // Finer deltas come from touchpads, which bring their own momentum.
        if (delta == 0 || delta % Notch != 0)
        {
            Stop();
            return;
        }

        e.Handled = true;
        var row = Metric("ResultRowHeight");
        var offset = _running ? _spring.Target : _viewer.VerticalOffset;
        // Ends on a whole row, also after a drag left it between two.
        ScrollTo(Math.Round((offset - (delta / Notch * Metric("WheelStep"))) / row) * row);
    }

    private void ScrollTo(double offset)
    {
        var target = Math.Clamp(offset, 0, _viewer.ScrollableHeight);
        if (!Motion.Enabled)
        {
            Stop();
            _viewer.ChangeView(null, target, null, disableAnimation: true);
            return;
        }

        if (!_running)
        {
            _spring.Reset(_viewer.VerticalOffset);
            _last = Stopwatch.GetTimestamp();
            _running = true;
            CompositionTarget.Rendering += OnRendering;
        }

        _spring.Target = target;
    }

    private void OnRendering(object? sender, object e)
    {
        var now = Stopwatch.GetTimestamp();
        _spring.Advance(Stopwatch.GetElapsedTime(_last, now));
        _last = now;
        _viewer.ChangeView(null, _spring.Position, null, disableAnimation: true);
        if (_spring.IsAtRest)
        {
            Stop();
        }
    }
}
