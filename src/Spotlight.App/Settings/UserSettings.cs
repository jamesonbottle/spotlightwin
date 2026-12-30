namespace Spotlight.App.Settings;

/// <summary>What the user chose in the menu, kept in local app data.</summary>
internal sealed class UserSettings
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Spotlight");

    // Present while only apps are searched.
    private static readonly string AppsOnlyPath = Path.Combine(Folder, "apps-only");

    public UserSettings() => AppsOnly = File.Exists(AppsOnlyPath);

    public event EventHandler? AppsOnlyChanged;

    public bool AppsOnly { get; private set; }

    /// <summary>Takes effect at once, even when it cannot be saved.</summary>
    public void SetAppsOnly(bool appsOnly)
    {
        AppsOnly = appsOnly;
        AppsOnlyChanged?.Invoke(this, EventArgs.Empty);
        if (appsOnly)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(AppsOnlyPath, []);
        }
        else
        {
            Forget();
        }
    }

    /// <summary>Removes what is saved, so that the next start has the default.</summary>
    public static void Forget()
    {
        if (File.Exists(AppsOnlyPath))
        {
            File.Delete(AppsOnlyPath);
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
