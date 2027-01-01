using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Settings;
using Spotlight.Core.Settings;

namespace Spotlight.App.ViewModels;

/// <summary>The right-click menu: start at sign-in, the Windows key, apps only, the order of the list, the Windows tools listed and user apps only.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly UserSettings _settings;
    private readonly ResourceLoader _text = new();

    internal SettingsViewModel(UserSettings settings) => _settings = settings;

    [ObservableProperty]
    public partial bool StartsAtSignIn { get; set; }

    [ObservableProperty]
    public partial bool OpensWithWinKey { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OffersUserApps))]
    public partial bool AppsOnly { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OffersTools))]
    public partial bool UserAppsOnly { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ListsStandardTools), nameof(ListsAllTools), nameof(ListsMostUsedTools))]
    public partial ToolList Tools { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ListsByName))]
    public partial bool MostUsedFirst { get; set; }

    public bool ListsByName => !MostUsedFirst;

    // Each setting narrows the one above it, so it is offered only where it can take effect.
    public bool OffersUserApps => AppsOnly;

    public bool OffersTools => !UserAppsOnly;

    public bool ListsStandardTools => Tools == ToolList.Standard;

    public bool ListsAllTools => Tools == ToolList.All;

    public bool ListsMostUsedTools => Tools == ToolList.MostUsed;

    public bool HasNote => Note.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string Note { get; set; } = string.Empty;

    public void Refresh()
    {
        OpensWithWinKey = _settings.OpensWithWinKey;
        AppsOnly = _settings.AppsOnly;
        UserAppsOnly = _settings.UserAppsOnly;
        Tools = _settings.Tools;
        MostUsedFirst = _settings.MostUsedFirst;
        StartsAtSignIn = AutoStart.IsEnabled;
    }

    public void SetStartsAtSignIn(bool enabled)
    {
        if (enabled == StartsAtSignIn)
        {
            return;
        }

        StartsAtSignIn = enabled;
        AutoStart.Set(enabled);
    }

    public async Task SetOpensWithWinKeyAsync(bool opensWithWinKey)
    {
        if (opensWithWinKey == OpensWithWinKey)
        {
            return;
        }

        OpensWithWinKey = opensWithWinKey;
        await SaveAsync(_settings.SetOpensWithWinKeyAsync(opensWithWinKey, CancellationToken.None));
    }

    public async Task SetAppsOnlyAsync(bool appsOnly)
    {
        if (appsOnly == AppsOnly)
        {
            return;
        }

        AppsOnly = appsOnly;
        await SaveAsync(_settings.SetAppsOnlyAsync(appsOnly, CancellationToken.None));
    }

    public async Task SetUserAppsOnlyAsync(bool userAppsOnly)
    {
        if (userAppsOnly == UserAppsOnly)
        {
            return;
        }

        UserAppsOnly = userAppsOnly;
        await SaveAsync(_settings.SetUserAppsOnlyAsync(userAppsOnly, CancellationToken.None));
    }

    public async Task SetToolsAsync(ToolList tools)
    {
        if (tools == Tools)
        {
            return;
        }

        Tools = tools;
        await SaveAsync(_settings.SetToolsAsync(tools, CancellationToken.None));
    }

    public async Task SetMostUsedFirstAsync(bool mostUsedFirst)
    {
        if (mostUsedFirst == MostUsedFirst)
        {
            return;
        }

        MostUsedFirst = mostUsedFirst;
        await SaveAsync(_settings.SetMostUsedFirstAsync(mostUsedFirst, CancellationToken.None));
    }

    private async Task SaveAsync(Task saving)
    {
        Note = string.Empty;
        try
        {
            await saving;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Note = _text.GetString("SettingsNotSaved");
        }
    }
}
