using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Spotlight.App.Apps;
using Spotlight.App.Hotkeys;
using Spotlight.App.Launching;
using Spotlight.App.Options;
using Spotlight.App.Search;
using Spotlight.App.Settings;
using Spotlight.App.ViewModels;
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
        var index = services.GetRequiredService<IndexerConnection>();
        index.ElevationChanged += (_, _) => window.HoldOpen(index.IsElevating);
        var connected = false;

        // Once: a declined prompt is retried from its row, not by every show.
        async Task ConnectOnceAsync()
        {
            if (!connected)
            {
                connected = true;
                await index.ConnectAsync();
            }
        }

        async void Show(Action show)
        {
            apps.RefreshIfStale();
            show();
            await ConnectOnceAsync();
        }

        _hotkey = new GlobalHotkey(
            window.Handle,
            services.GetRequiredService<HotkeyOptions>(),
            services.GetRequiredService<UserSettings>().LoadHotkey());
        _hotkey.Pressed += (_, _) => Show(window.Toggle);
        services.GetRequiredService<SettingsViewModel>().Attach(_hotkey);
        services.GetRequiredService<SearchView>().QuitRequested += (_, _) => Quit(window);

        _tray = new TrayIcon(window.Handle);
        _tray.OpenRequested += (_, _) => Show(window.Summon);
        _tray.QuitRequested += (_, _) => Quit(window);

        // Started at sign-in: stay out of the way, and ask for admin only once the user opens it.
        if (!StartedAtSignIn())
        {
            window.Summon();
            await ConnectOnceAsync();
        }
    }

    private static bool StartedAtSignIn() =>
        Environment.GetCommandLineArgs().Contains(AutoStart.BackgroundArgument)
        || AppInstance.GetCurrent().GetActivatedEventArgs().Kind == ExtendedActivationKind.StartupTask;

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
