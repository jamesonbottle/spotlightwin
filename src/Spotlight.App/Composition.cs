using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Spotlight.App.Apps;
using Spotlight.App.Icons;
using Spotlight.App.Launching;
using Spotlight.App.Options;
using Spotlight.App.Search;
using Spotlight.App.Settings;
using Spotlight.App.ViewModels;
using Spotlight.App.Views;
using Spotlight.App.Windowing;
using Spotlight.Core;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;

namespace Spotlight.App;

/// <summary>Every registration, explicit: no scanning, one line per source or action.</summary>
internal static partial class Composition
{
    public static IHost Build()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.AddDebug();

        var invalid = new List<string>();
        try
        {
            builder.Configuration.AddJsonFile("appsettings.json", optional: true);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            invalid.Add("appsettings.json");
        }

        var search = new SearchOptions();
        var ranking = new RankingOptions();
        var noise = new NoiseOptions();
        var fileTypes = new FileTypeOptions();
        var ui = new UiOptions();
        var hotkeys = new HotkeyOptions();
        var indexer = new IndexerOptions();
        var shortcuts = new ShortcutOptions();
        var commands = new CommandOptions();
        var shellLinks = new ShellLinkOptions();
        Bind(builder.Configuration, "Search", section => section.Bind(search), invalid);
        Bind(builder.Configuration, "Ranking", section => section.Bind(ranking), invalid);
        Bind(builder.Configuration, "Noise", section => section.Bind(noise), invalid);
        Bind(builder.Configuration, "FileTypes", section => section.Bind(fileTypes), invalid);
        Bind(builder.Configuration, "Ui", section => section.Bind(ui), invalid);
        Bind(builder.Configuration, "Hotkeys", section => section.Bind(hotkeys), invalid);
        Bind(builder.Configuration, "Shortcuts", section => section.Bind(shortcuts), invalid);
        Bind(builder.Configuration, "Commands", section => section.Bind(commands), invalid);
        Bind(builder.Configuration, "ShellLinks", section => section.Bind(shellLinks), invalid);
        Bind(builder.Configuration, "Indexer", section => section.Bind(indexer), invalid);

        var services = builder.Services;
        services.AddSingleton(search);
        services.AddSingleton(ranking);
        services.AddSingleton(noise);
        services.AddSingleton(fileTypes);
        services.AddSingleton(ui);
        services.AddSingleton(hotkeys);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(_ => new CategoryCatalog(fileTypes));
        services.AddSingleton(_ => new NoiseFilter(noise));
        services.AddSingleton(_ => new Frecency(ranking));
        services.AddSingleton(provider => new Ranker(
            provider.GetRequiredService<CategoryCatalog>(),
            provider.GetRequiredService<NoiseFilter>(),
            provider.GetRequiredService<Frecency>(),
            SortKey.CreateDefault()));
        services.AddSingleton(provider => new FrecencyStore(provider.GetRequiredService<Frecency>()));
        services.AddSingleton(provider => new AppSearchSource(
            provider.GetRequiredService<Ranker>(),
            provider.GetRequiredService<UserSettings>(),
            shortcuts,
            shellLinks,
            ui,
            TimeProvider.System));
        services.AddSingleton(provider => new ShortcutSearchSource(
            provider.GetRequiredService<Ranker>(),
            provider.GetRequiredService<UserSettings>(),
            shortcuts,
            ui,
            TimeProvider.System));
        services.AddSingleton(provider => new LibraryFolderSource(
            provider.GetRequiredService<Ranker>(),
            provider.GetRequiredService<UserSettings>(),
            ui,
            TimeProvider.System));
        services.AddSingleton(_ => new CommandNames(commands, ui.AppRefreshAge, TimeProvider.System));
        services.AddSingleton(_ => new IndexerConnection(indexer));
        services.AddSingleton(provider => new FileSearchSource(
            provider.GetRequiredService<IndexerConnection>(),
            provider.GetRequiredService<UserSettings>(),
            provider.GetRequiredService<Frecency>(),
            search,
            TimeProvider.System));
        services.AddSingleton<IResultAction>(provider =>
            new RetryElevationAction(provider.GetRequiredService<IndexerConnection>()));
        services.AddSingleton<IResultAction>(_ => new ShellOpenAction(ActionKind.Open, fileTypes));
        services.AddSingleton<IResultAction>(_ => new ShellOpenAction(ActionKind.RunAsAdmin, fileTypes));
        services.AddSingleton<IResultAction>(_ => new OpenLocationAction());
        services.AddSingleton(provider => new ResultRowFactory(provider.GetRequiredService<CategoryCatalog>(), ui));

        services.AddSingleton(_ => new ShellIcons(ui));
        services.AddSingleton(provider => new UserSettings(
            provider.GetRequiredService<ILogger<UserSettings>>()));
        services.AddSingleton(provider => new SettingsViewModel(provider.GetRequiredService<UserSettings>()));

        // Source order is render order.
        services.AddSingleton(provider => new SearchViewModel(
            new ISearchSource[]
            {
                provider.GetRequiredService<AppSearchSource>(),
                provider.GetRequiredService<ShortcutSearchSource>(),
                provider.GetRequiredService<LibraryFolderSource>(),
                provider.GetRequiredService<FileSearchSource>(),
            },
            provider.GetRequiredService<AppSearchSource>(),
            provider.GetServices<IResultAction>().ToArray(),
            provider.GetRequiredService<ResultRowFactory>(),
            provider.GetRequiredService<ShellIcons>(),
            provider.GetRequiredService<FrecencyStore>(),
            provider.GetRequiredService<Frecency>(),
            search,
            fileTypes,
            ui,
            TimeProvider.System,
            provider.GetRequiredService<IndexerConnection>(),
            provider.GetRequiredService<CommandNames>()));
        services.AddSingleton(provider => new SearchView(
            provider.GetRequiredService<SearchViewModel>(), provider.GetRequiredService<SettingsViewModel>()));
        services.AddSingleton(provider => new MainWindow(
            provider.GetRequiredService<SearchView>(), provider.GetRequiredService<ShellIcons>()));

        var host = builder.Build();
        if (invalid.Count > 0)
        {
            InvalidConfiguration(
                host.Services.GetRequiredService<ILogger<App>>(), string.Join(", ", invalid));
        }

        return host;
    }

    private static void Bind(
        ConfigurationManager configuration, string name, Action<IConfiguration> bind, List<string> invalid)
    {
        try
        {
            bind(configuration.GetSection(name));
        }
        catch (InvalidOperationException)
        {
            invalid.Add(name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid configuration, defaults used: {Sections}")]
    private static partial void InvalidConfiguration(ILogger logger, string sections);
}
