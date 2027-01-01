using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Spotlight.App.Apps;
using Spotlight.App.Hotkeys;
using Spotlight.App.Icons;
using Spotlight.App.Launching;
using Spotlight.App.Options;
using Spotlight.App.Search;
using Spotlight.App.Settings;
using Spotlight.App.ViewModels;
using Spotlight.App.Tray;
using Spotlight.App.Views;
using Spotlight.App.Windowing;

namespace Spotlight.App;

public sealed partial class App : Application, IDisposable
{
    private IHost? _host;
    private GlobalHotkey? _hotkey;
    private WinKeyHook? _winKey;
    private TrayIcon? _tray;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _host = Composition.Build();
        var services = _host.Services;
        services.GetRequiredService<FrecencyStore>().Load();
        services.GetRequiredService<SavedStore>().Load();
        var apps = services.GetRequiredService<AppSearchSource>();
        apps.RefreshIfStale();
        var icons = services.GetRequiredService<ShellIcons>();

        // Icons are read ahead of their rows; a list that cannot be read is tried again at the next show.
        async void Warm()
        {
            try
            {
                await icons.WarmAsync(await apps.EverythingAsync());
            }
            catch (Exception exception) when (exception is COMException or IOException or UnauthorizedAccessException)
            {
                // Rows then read their own icons.
            }
        }

        var window = services.GetRequiredService<MainWindow>();
        var index = services.GetRequiredService<IndexerConnection>();
        index.ElevationChanged += (_, _) => window.HoldOpen(index.IsElevating);

        var settings = services.GetRequiredService<UserSettings>();
        var search = services.GetRequiredService<SearchViewModel>();
        settings.AppsOnlyChanged += (_, _) =>
        {
            apps.RefreshIfStale();
            index.Stop();
            search.Reload();
            Warm();
        };

        settings.ToolsChanged += (_, _) => search.Refresh();
        settings.MostUsedFirstChanged += (_, _) => search.Refresh();
        settings.UserAppsOnlyChanged += (_, _) =>
        {
            apps.RefreshIfStale();
            search.Refresh();
            Warm();
        };

        // The indexer is not started here: the first file search does that.
        void Show(Action show)
        {
            apps.RefreshIfStale();
            show();
            Warm();
        }

        _hotkey = new GlobalHotkey(window.Handle, services.GetRequiredService<HotkeyOptions>());
        _hotkey.Pressed += (_, _) => Show(window.Toggle);
        _winKey = new WinKeyHook(services.GetRequiredService<ILogger<WinKeyHook>>());
        var dispatcher = window.DispatcherQueue;
        _winKey.Tapped += (_, _) => dispatcher.TryEnqueue(() => Show(window.Toggle));
        // One way to open at a time; the hotkey stays if the hook could not be installed.
        void ApplyOpenKey() => _hotkey.Enable(!_winKey.Enable(settings.OpensWithWinKey));
        settings.OpensWithWinKeyChanged += (_, _) => ApplyOpenKey();
        ApplyOpenKey();
        services.GetRequiredService<SearchView>().QuitRequested += (_, _) => Quit(window);

        _tray = new TrayIcon(window.Handle);
        _tray.QuitRequested += (_, _) => Quit(window);

        // Started at sign-in: stay out of the way.
        if (!StartedAtSignIn())
        {
            window.Summon();
        }

        Warm();
    }

    private static bool StartedAtSignIn() =>
        Environment.GetCommandLineArgs().Contains(AutoStart.BackgroundArgument);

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
        _winKey?.Dispose();
        _host?.Dispose();
        GC.SuppressFinalize(this);
    }
}
