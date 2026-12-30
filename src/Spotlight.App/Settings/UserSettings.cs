namespace Spotlight.App.Settings;

/// <summary>What the user chose in the menu, kept in local app data.</summary>
internal sealed class UserSettings
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Spotlight");

    // Present while files are searched too: without it, only apps are.
    private static readonly string SearchFilesPath = Path.Combine(Folder, "search-files");

    public UserSettings() => AppsOnly = !File.Exists(SearchFilesPath);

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
            File.WriteAllBytes(SearchFilesPath, []);
        }
        else if (File.Exists(SearchFilesPath))
        {
            File.Delete(SearchFilesPath);
        }
    }

    /// <summary>Deletes the whole folder, launch history included.</summary>
    public static void RemoveFolder()
    {
        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, recursive: true);
        }
    }
}
