using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Settings;

namespace Spotlight.App.ViewModels;

/// <summary>The right-click menu: start at sign-in and apps only.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly UserSettings _settings;
    private readonly ResourceLoader _text = new();

    internal SettingsViewModel(UserSettings settings) => _settings = settings;

    [ObservableProperty]
    public partial bool StartsAtSignIn { get; set; }

    [ObservableProperty]
    public partial bool AppsOnly { get; set; }

    public bool HasNote => Note.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string Note { get; set; } = string.Empty;

    public void Refresh()
    {
        AppsOnly = _settings.AppsOnly;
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

    public async Task SetAppsOnlyAsync(bool appsOnly)
    {
        if (appsOnly == AppsOnly)
        {
            return;
        }

        AppsOnly = appsOnly;
        Note = string.Empty;
        try
        {
            await _settings.SetAppsOnlyAsync(appsOnly, CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Note = _text.GetString("SettingsNotSaved");
        }
    }
}
