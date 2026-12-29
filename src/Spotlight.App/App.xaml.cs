using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using Spotlight.App.Apps;
using Spotlight.App.Hotkeys;
using Spotlight.App.Launching;
using Spotlight.App.Options;
using Spotlight.App.Search;
using Spotlight.App.Tray;
using Spotlight.App.Views;
using Spotlight.App.Windowing;

namespace Spotlight.App;

public partial class App : Application, IDisposable
{
    private IHost? _host;
    private GlobalHotkey? _hotkey;
    private TrayIcon? _tray;

    public App() => InitializeComponent();

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        _host = Composition.Build();
        var services = _host.Services;
        services.GetRequiredService<FrecencyStore>().Load();
        var apps = services.GetRequiredService<AppSearchSource>();
        apps.RefreshIfStale();

        var window = services.GetRequiredService<MainWindow>();
        _hotkey = new GlobalHotkey(window.Handle, services.GetRequiredService<HotkeyOptions>());
        _hotkey.Pressed += (_, _) =>
        {
            apps.RefreshIfStale();
            window.Toggle();
        };
        services.GetRequiredService<SearchView>().QuitRequested += (_, _) => Quit(window);
        window.Summon();

        _tray = new TrayIcon(window.Handle);
        _tray.OpenRequested += (_, _) =>
        {
            apps.RefreshIfStale();
            window.Summon();
        };
        _tray.QuitRequested += (_, _) => Quit(window);

        var index = services.GetRequiredService<IndexerConnection>();
        index.ElevationChanged += (_, _) => window.HoldOpen(index.IsElevating);
        await index.ConnectAsync();
    }

    private async void Quit(MainWindow window)
    {
        window.AllowClose();
        await _host!.Services.GetRequiredService<IndexerConnection>().ShutdownAsync();
        Dispose();
        Exit();
    }

    public void Dispose()
    {
        _tray?.Dispose();
        _hotkey?.Dispose();
        _host?.Dispose();
        GC.SuppressFinalize(this);
    }
}
