using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Settings;

namespace Spotlight.App.ViewModels;

/// <summary>The right-click menu: start at sign-in, the Windows key, apps only and user apps only.</summary>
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
    public partial bool AppsOnly { get; set; }

    [ObservableProperty]
    public partial bool UserAppsOnly { get; set; }

    public bool HasNote => Note.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string Note { get; set; } = string.Empty;

    public void Refresh()
    {
        OpensWithWinKey = _settings.OpensWithWinKey;
        AppsOnly = _settings.AppsOnly;
        UserAppsOnly = _settings.UserAppsOnly;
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
