using Microsoft.UI.Xaml;
using Spotlight.App.Apps;

namespace Spotlight.App;

public partial class App : Application
{
    private MainWindow? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Fails fast if the source-generated shell COM path does not work in this build.
        _ = AppsFolder.Count();

        _window = new MainWindow();
        _window.Activate();
    }
}
