using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Icons;
using Spotlight.App.Tray;
using Spotlight.App.Views;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Spotlight.App.Windowing;

/// <summary>Placement, height, show and hide of the one window.</summary>
public sealed partial class MainWindow : Window
{
    private const double BaseDpi = 96;

    private readonly SearchView _view;
    private readonly ShellIcons _icons;
    private readonly WindowFade _fade;
    private double _scale = 1;
    private int _height;
    private bool _shown;
    private bool _quitting;
    private bool _held;

    internal MainWindow(SearchView view, ShellIcons icons)
    {
        InitializeComponent();
        _view = view;
        _icons = icons;
        Root.Children.Add(view);
        Title = new ResourceLoader().GetString("WindowTitle");
        AppWindow.SetIcon(AppIcon.FilePath);
        ConfigurePresenter();
        _fade = new WindowFade(Handle);
        Activated += OnActivated;
        AppWindow.Closing += OnClosing;
        view.HideRequested += (_, _) => Dismiss();
        view.MenuChanged += (_, open) => HoldForMenu(open);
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

    /// <summary>Keeps the window while its menu is open.</summary>
    public void HoldForMenu(bool open)
    {
        _held = open;
        if (!open)
        {
            // A click elsewhere closed the menu: the window goes with it.
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_shown && PInvoke.GetForegroundWindow() != Handle)
                {
                    Dismiss();
                }
            });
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
        _fade.Start(visible: true, "WindowFadeInDuration");
        AppWindow.Show();
        Activate();
        PInvoke.SetForegroundWindow(Handle);
        _view.FocusQuery();
        _view.Reveal();
    }

    public void Dismiss()
    {
        if (!_shown)
        {
            return;
        }

        _shown = false;
        _fade.Start(visible: false, "WindowFadeOutDuration", () =>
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
        WindowFrame.Remove(Handle);
    }

    private void Place()
    {
        PInvoke.GetCursorPos(out var cursor);
        var area = DisplayArea.GetFromPoint(
            new PointInt32(cursor.X, cursor.Y), DisplayAreaFallback.Nearest).WorkArea;

        // Move onto the target monitor first so the window reports that monitor's DPI.
        AppWindow.Move(new PointInt32(area.X, area.Y));
        _scale = PInvoke.GetDpiForWindow(Handle) / BaseDpi;
        _icons.Scale = _scale;

        _height = Pixels(Height());
        var width = Pixels(Metric("WindowWidth"));
        AppWindow.MoveAndResize(new RectInt32(
            area.X + ((area.Width - width) / 2),
            area.Y + (int)Math.Round(area.Height * Metric("TopOffsetRatio")),
            width,
            _height));
    }

    private int Pixels(double dips) => (int)Math.Round(dips * _scale);

    private double Height()
    {
        var model = _view.ViewModel;
        var row = Metric("ResultRowHeight");
        var header = Metric("HeaderRowHeight");
        // A longer list scrolls. The extra header height keeps the last app shown under A–Z letters whole.
        var list = Math.Min(model.Rows.Sum(entry => entry.IsHeader ? header : row), (model.MaxVisibleRows * row) + header);
        var content = list + (model.Message.Length > 0 ? row : 0);
        return Metric("CollapsedHeight") + (content > 0 ? Metric("ContentGap") + content : 0);
    }

    private void Resize()
    {
        var height = Pixels(Height());
        if (height != _height)
        {
            _height = height;
            AppWindow.Resize(new SizeInt32(AppWindow.Size.Width, height));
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
