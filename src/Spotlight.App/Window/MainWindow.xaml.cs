using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Styles;
using Spotlight.App.Views;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Windowing;

/// <summary>Placement, height, show and hide of the one window.</summary>
public sealed partial class MainWindow : Window
{
    private const double BaseDpi = 96;

    private readonly SearchView _view;
    private double _scale = 1;
    private int _height;
    private bool _shown;
    private bool _quitting;
    private bool _held;

    public MainWindow(SearchView view)
    {
        InitializeComponent();
        _view = view;
        Root.Children.Add(view);
        Title = new ResourceLoader().GetString("WindowTitle");
        ConfigurePresenter();
        Activated += OnActivated;
        AppWindow.Closing += OnClosing;
        view.HideRequested += (_, _) => Dismiss();
        view.ViewModel.HideRequested += (_, _) => Dismiss();
        view.ViewModel.LayoutChanged += (_, _) => Resize();
    }

    internal HWND Handle => new(WinRT.Interop.WindowNative.GetWindowHandle(this));

    /// <summary>Called before the dispatcher stops, so closing is allowed.</summary>
    public void AllowClose() => _quitting = true;

    /// <summary>Keeps the window through the UAC prompt, which takes the focus.</summary>
    public void HoldOpen(bool hold)
    {
        _held = hold;
        if (!hold && _shown)
        {
            Activate();
            PInvoke.SetForegroundWindow(Handle);
            _view.FocusQuery();
        }
    }

    public void Toggle()
    {
        if (_shown && PInvoke.GetForegroundWindow() == Handle)
        {
            Dismiss();
        }
        else
        {
            Summon();
        }
    }

    public void Summon()
    {
        _shown = true;
        Place();
        Motion.Fade(Root, visible: true, "WindowFadeInDuration");
        AppWindow.Show();
        Activate();
        PInvoke.SetForegroundWindow(Handle);
        _view.FocusQuery();
    }

    public void Dismiss()
    {
        if (!_shown)
        {
            return;
        }

        _shown = false;
        Motion.Fade(Root, visible: false, "WindowFadeOutDuration", () =>
        {
            // A new summon during the fade wins.
            if (!_shown)
            {
                AppWindow.Hide();
                _view.Clear();
            }
        });
    }

    private static double Metric(string key) => (double)Application.Current.Resources[key];

    private void ConfigurePresenter()
    {
        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        RemoveFrame();
    }

    /// <summary>
    /// The borderless presenter keeps the dialog frame, which shows as a white line around the content.
    /// </summary>
    private unsafe void RemoveFrame()
    {
        var style = PInvoke.GetWindowLongPtr(Handle, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        _ = PInvoke.SetWindowLongPtr(
            Handle, WINDOW_LONG_PTR_INDEX.GWL_STYLE, style & ~(nint)(uint)WINDOW_STYLE.WS_DLGFRAME);
        PInvoke.SetWindowPos(
            Handle,
            HWND.Null,
            0,
            0,
            0,
            0,
            SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED | SET_WINDOW_POS_FLAGS.SWP_NOMOVE
                | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER
                | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

        // Cosmetic: a refusal leaves the system's look and nothing else changes.
        var color = PInvoke.DWMWA_COLOR_NONE;
        _ = PInvoke.DwmSetWindowAttribute(
            Handle, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, &color, sizeof(uint));
        var corners = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND;
        _ = PInvoke.DwmSetWindowAttribute(
            Handle,
            DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE,
            &corners,
            sizeof(DWM_WINDOW_CORNER_PREFERENCE));
    }

    /// <summary>The window size that gives the content this size.</summary>
    private SizeInt32 Framed(int width, int height) => new(
        width + AppWindow.Size.Width - AppWindow.ClientSize.Width,
        height + AppWindow.Size.Height - AppWindow.ClientSize.Height);

    private void Place()
    {
        PInvoke.GetCursorPos(out var cursor);
        var area = DisplayArea.GetFromPoint(
            new PointInt32(cursor.X, cursor.Y), DisplayAreaFallback.Nearest).WorkArea;

        // Move onto the target monitor first so the window reports that monitor's DPI.
        AppWindow.Move(new PointInt32(area.X, area.Y));
        _scale = PInvoke.GetDpiForWindow(Handle) / BaseDpi;

        _height = Pixels(Height());
        var size = Framed(Pixels(Metric("WindowWidth")), _height);
        AppWindow.MoveAndResize(new RectInt32(
            area.X + ((area.Width - size.Width) / 2),
            area.Y + (int)Math.Round(area.Height * Metric("TopOffsetRatio")),
            size.Width,
            size.Height));
    }

    private int Pixels(double dips) => (int)Math.Round(dips * _scale);

    private double Height() =>
        Metric("CollapsedHeight") + (_view.ViewModel.VisibleRows * (double)Application.Current.Resources["ResultRowHeight"]);

    /// <summary>Grows at once; shrinks only after removed rows have faded out.</summary>
    private async void Resize()
    {
        var height = Pixels(Height());
        if (height < _height && Motion.Enabled)
        {
            await Task.Delay(Motion.Duration("RowFadeOutDuration"));
            height = Pixels(Height());
        }

        if (height != _height)
        {
            _height = height;
            AppWindow.Resize(Framed(AppWindow.ClientSize.Width, height));
        }
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated)
        {
            _view.FocusQuery();
        }
        else if (!_held)
        {
            Dismiss();
        }
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_quitting)
        {
            args.Cancel = true;
            Dismiss();
        }
    }
}
