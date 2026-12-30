namespace Spotlight.Core;

/// <summary>Everything kept for a user: the app writes it and the uninstaller removes it.</summary>
public static class UserData
{
    /// <summary>The folder below local app data, and below program data.</summary>
    public const string FolderName = "Spotlight";

    public const string HistoryFile = "launches.tsv";

    /// <summary>Holds the new history until it replaces the old one.</summary>
    public const string HistoryTemporaryFile = HistoryFile + ".tmp";

    /// <summary>Present while files are searched as well as apps.</summary>
    public const string FileSearchFile = "file-search";

    /// <summary>Written by versions that searched files by default; only removed now.</summary>
    public const string RetiredAppsOnlyFile = "apps-only";

    /// <summary>The key, below a user's hive, of the programs started at sign-in.</summary>
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public const string RunValue = "Spotlight";

    public static IReadOnlyList<string> Files { get; } = [HistoryFile, HistoryTemporaryFile, FileSearchFile, RetiredAppsOnlyFile];

    /// <summary>True when the sign-in command starts exactly this program.</summary>
    public static bool Starts(string command, string program) =>
        command.StartsWith($"\"{program}\"", StringComparison.OrdinalIgnoreCase);
}
