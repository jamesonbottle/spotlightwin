using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Hotkeys;
using Spotlight.App.Settings;
using Spotlight.Core.Input;

namespace Spotlight.App.ViewModels;

/// <summary>The right-click menu: start at sign-in and the hotkey.</summary>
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
    public partial string HotkeyText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Note { get; set; } = string.Empty;

    /// <summary>Adds Win to what is pressed; Windows keeps many Win chords from reaching a program.</summary>
    [ObservableProperty]
    public partial bool UseWin { get; set; }

    public bool IsRecording { get; private set; }

    internal void Attach(GlobalHotkey hotkey) => _hotkey = hotkey;

    public async Task RefreshAsync()
    {
        Note = string.Empty;
        ShowCurrent();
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

    public void BeginRecording()
    {
        IsRecording = true;
        _hotkey?.Suspend();
        Note = string.Empty;
        HotkeyText = _text.GetString("PressKeys");
    }

    public void Record(KeyModifiers modifiers, int key)
    {
        if (!IsRecording || HotkeyChord.IsModifierKey(key))
        {
            return;
        }

        if (key == EscapeKey && modifiers == KeyModifiers.None)
        {
            CancelRecording();
            return;
        }

        var chord = new HotkeyChord(modifiers | (UseWin ? KeyModifiers.Win : default), key);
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
