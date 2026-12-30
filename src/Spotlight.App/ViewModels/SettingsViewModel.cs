using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Hotkeys;
using Spotlight.App.Settings;
using Spotlight.Core.Input;

namespace Spotlight.App.ViewModels;

/// <summary>The right-click menu: start at sign-in, apps only and the hotkey.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private const int EscapeKey = 0x1B;

    private readonly UserSettings _settings;
    private readonly ResourceLoader _text = new();
    private GlobalHotkey? _hotkey;

    internal SettingsViewModel(UserSettings settings) => _settings = settings;

    [ObservableProperty]
    public partial bool StartsAtSignIn { get; set; }

    [ObservableProperty]
    public partial bool AppsOnly { get; set; }

    [ObservableProperty]
    public partial string HotkeyText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Note { get; set; } = string.Empty;

    // True from a Win press until another key joins it.
    private bool _winAlone;

    public bool IsRecording { get; private set; }

    internal void Attach(GlobalHotkey hotkey) => _hotkey = hotkey;

    public async Task RefreshAsync()
    {
        Note = string.Empty;
        ShowCurrent();
        AppsOnly = _settings.AppsOnly;
        StartsAtSignIn = await AutoStart.IsEnabledAsync();
    }

    public async Task SetStartsAtSignInAsync(bool enabled)
    {
        if (enabled == StartsAtSignIn)
        {
            return;
        }

        StartsAtSignIn = enabled;
        var actual = await AutoStart.SetAsync(enabled);
        if (actual != enabled)
        {
            StartsAtSignIn = actual;
            Note = _text.GetString("StartupBlocked");
        }
    }

    public void SetAppsOnly(bool appsOnly)
    {
        if (appsOnly == AppsOnly)
        {
            return;
        }

        AppsOnly = appsOnly;
        try
        {
            _settings.SetAppsOnly(appsOnly);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Note = _text.GetString("SettingsNotSaved");
        }
    }

    public void BeginRecording()
    {
        IsRecording = true;
        _hotkey?.Suspend();
        Note = string.Empty;
        HotkeyText = _text.GetString("PressKeys");
    }

    public void Press(KeyModifiers modifiers, int key)
    {
        if (!IsRecording)
        {
            return;
        }

        _winAlone = key == HotkeyChord.WinAlone.Key && (modifiers & ~KeyModifiers.Win) == KeyModifiers.None;
        if (HotkeyChord.IsModifierKey(key))
        {
            return;
        }

        if (key == EscapeKey && modifiers == KeyModifiers.None)
        {
            CancelRecording();
            return;
        }

        Apply(new HotkeyChord(modifiers, key));
    }

    /// <summary>A Win key let go with nothing else pressed is a hotkey of its own.</summary>
    public void Release(int key)
    {
        if (IsRecording && _winAlone && key == HotkeyChord.WinAlone.Key)
        {
            Apply(HotkeyChord.WinAlone);
        }
    }

    private void Apply(HotkeyChord chord)
    {
        if (!chord.IsAllowed)
        {
            Note = _text.GetString("HotkeyNeedsModifier");
            return;
        }

        IsRecording = false;
        if (_hotkey?.TryChange(chord) is true)
        {
            Save(chord);
        }
        else
        {
            Note = _text.GetString("HotkeyTaken");
        }

        ShowCurrent();
    }

    public void CancelRecording()
    {
        if (IsRecording)
        {
            IsRecording = false;
            _hotkey?.Resume();
            ShowCurrent();
        }
    }

    private void Save(HotkeyChord chord)
    {
        try
        {
            _settings.SaveHotkey(chord);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Note = _text.GetString("SettingsNotSaved");
        }
    }

    private void ShowCurrent() => HotkeyText = _hotkey?.Current?.ToString() ?? _text.GetString("NoHotkey");
}
