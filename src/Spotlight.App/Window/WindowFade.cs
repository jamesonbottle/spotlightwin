using System.Diagnostics;
using Microsoft.UI.Xaml.Media;
using Spotlight.App.Styles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Windowing;

/// <summary>
/// Fades the whole window, backdrop included: a fade of the content alone leaves the backdrop to
/// appear and vanish at once. Instant when system animations are off.
/// </summary>
internal sealed class WindowFade
{
    private readonly HWND _window;
    private double _opacity;
    private double _from;
    private double _to;
    private TimeSpan _duration;
    private long? _startedAt;
    private Action? _completed;

    /// <summary>Leaves the window clear until the first fade in.</summary>
    public unsafe WindowFade(HWND window)
    {
        _window = window;
        var style = PInvoke.GetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        _ = PInvoke.SetWindowLongPtr(
            window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, style | (nint)WINDOW_EX_STYLE.WS_EX_LAYERED);
        // The system's own show and hide effects would run on top of this one.
        BOOL disabled = true;
        _ = PInvoke.DwmSetWindowAttribute(
            window, DWMWINDOWATTRIBUTE.DWMWA_TRANSITIONS_FORCEDISABLED, &disabled, (uint)sizeof(BOOL));
        Apply(0);
    }

    /// <summary>Goes on from the current opacity; a fade that is replaced never completes.</summary>
    public void Start(bool visible, string metric, Action? completed = null)
    {
        CompositionTarget.Rendering -= OnFrame;
        _to = visible ? 1 : 0;
        if (!Motion.Enabled)
        {
            Apply(_to);
            completed?.Invoke();
            return;
        }

        _from = _opacity;
        _duration = Motion.Duration(metric);
        _startedAt = null;
        _completed = completed;
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, object e)
    {
        // Timed from the first frame, so work done while showing does not eat into the fade.
        _startedAt ??= Stopwatch.GetTimestamp();
        var progress = Math.Min(Stopwatch.GetElapsedTime(_startedAt.Value) / _duration, 1);
        // Decelerate in, accelerate out.
        var eased = _to > _from ? 1 - Math.Pow(1 - progress, 3) : Math.Pow(progress, 3);
        Apply(_from + ((_to - _from) * eased));
        if (progress >= 1)
        {
            CompositionTarget.Rendering -= OnFrame;
            _completed?.Invoke();
        }
    }

    private void Apply(double opacity)
    {
        _opacity = opacity;
        _ = PInvoke.SetLayeredWindowAttributes(
            _window,
            default,
            (byte)Math.Round(opacity * byte.MaxValue),
            LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
    }
}
