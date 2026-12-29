using Spotlight.Core.Input;

namespace Spotlight.App.Settings;

/// <summary>What the user chose in the menu, kept in local app data.</summary>
internal sealed class UserSettings
{
    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Spotlight", "hotkey.txt");

    public HotkeyChord? LoadHotkey()
    {
        try
        {
            return File.Exists(_path)
                && HotkeyChord.TryParse(File.ReadAllText(_path), out var chord)
                && chord.IsAllowed
                    ? chord
                    : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void SaveHotkey(HotkeyChord chord)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, chord.ToString());
    }
}
