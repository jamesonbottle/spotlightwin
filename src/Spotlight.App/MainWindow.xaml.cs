using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Windows.ApplicationModel.Resources;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Spotlight.App;

public sealed partial class MainWindow : Window
{
    private const double BaseDpi = 96;

    public MainWindow()
    {
        InitializeComponent();
        Title = new ResourceLoader().GetString("WindowTitle");
        ConfigurePresenter();
        Place();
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
    }

    private void Place()
    {
        PInvoke.GetCursorPos(out var cursor);
        var area = DisplayArea.GetFromPoint(
            new PointInt32(cursor.X, cursor.Y), DisplayAreaFallback.Nearest).WorkArea;

        // Move onto the target monitor first so the window reports that monitor's DPI.
        AppWindow.Move(new PointInt32(area.X, area.Y));
        var window = new HWND(WinRT.Interop.WindowNative.GetWindowHandle(this));
        var scale = PInvoke.GetDpiForWindow(window) / BaseDpi;

        var width = (int)Math.Round(Metric("WindowWidth") * scale);
        var height = (int)Math.Round(Metric("CollapsedHeight") * scale);
        AppWindow.MoveAndResize(new RectInt32(
            area.X + ((area.Width - width) / 2),
            area.Y + (int)Math.Round(area.Height * Metric("TopOffsetRatio")),
            width,
            height));
    }
}
