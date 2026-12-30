using Spotlight.Core;

namespace Spotlight.App.Settings;

/// <summary>What the user chose in the menu, kept in local app data.</summary>
internal sealed class UserSettings
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), UserData.FolderName);

    // Absent by default: only apps are searched.
    private readonly string _fileSearchPath = Path.Combine(Folder, UserData.FileSearchFile);

    public UserSettings() => AppsOnly = !File.Exists(_fileSearchPath);

    public event EventHandler? AppsOnlyChanged;

    public bool AppsOnly { get; private set; }

    /// <summary>Takes effect at once, even when it cannot be saved.</summary>
    public void SetAppsOnly(bool appsOnly)
    {
        AppsOnly = appsOnly;
        AppsOnlyChanged?.Invoke(this, EventArgs.Empty);
        if (!appsOnly)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(_fileSearchPath, []);
        }
        else if (File.Exists(_fileSearchPath))
        {
            File.Delete(_fileSearchPath);
        }
    }
}
