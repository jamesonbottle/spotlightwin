namespace Spotlight.Core;

/// <summary>Everything kept for a user: the app writes it and the uninstaller removes it.</summary>
public static class UserData
{
    /// <summary>The folder below local app data, and below program data.</summary>
    public const string FolderName = "Spotlight";

    public const string HistoryFile = "launches.tsv";

    /// <summary>Holds the new history until it replaces the old one.</summary>
    public const string HistoryTemporaryFile = HistoryFile + ".tmp";

    public const string SavedFile = "saved.dat";

    /// <summary>Holds the new saved items until they replace the old ones.</summary>
    public const string SavedTemporaryFile = SavedFile + ".tmp";

    public const string SettingsFile = "settings.json";

    /// <summary>Holds the new settings until they replace the old ones.</summary>
    public const string SettingsTemporaryFile = SettingsFile + ".tmp";

    /// <summary>Icons of the listed apps, so they need not be read again at the next start.</summary>
    public const string IconsFile = "icons.dat";

    /// <summary>Holds the new icons until they replace the old ones.</summary>
    public const string IconsTemporaryFile = IconsFile + ".tmp";

    // Markers that earlier versions wrote; they are only removed now.
    public const string RetiredAppsOnlyFile = "apps-only";

    public const string RetiredFileSearchFile = "file-search";

    /// <summary>The key, below a user's hive, of the programs started at sign-in.</summary>
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public const string RunValue = "Spotlight";

    public static IReadOnlyList<string> Files { get; } =
    [
        HistoryFile, HistoryTemporaryFile, SettingsFile, SettingsTemporaryFile,
        SavedFile, SavedTemporaryFile, RetiredAppsOnlyFile, RetiredFileSearchFile, IconsFile, IconsTemporaryFile,
    ];

    /// <summary>True when the sign-in command starts exactly this program.</summary>
    public static bool Starts(string command, string program)
    {
        ArgumentNullException.ThrowIfNull(command);

        return command.StartsWith($"\"{program}\"", StringComparison.OrdinalIgnoreCase);
    }
}
