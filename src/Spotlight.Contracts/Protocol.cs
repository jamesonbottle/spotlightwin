namespace Spotlight.Contracts;

/// <summary>Values both processes must agree on.</summary>
public static class Protocol
{
    public const int Version = 1;

    public const string AppFileName = "Spotlight.App.exe";

    public const string IndexerFileName = "Spotlight.Indexer.exe";

    public const string PipeNamePrefix = "Spotlight.Indexer";

    /// <summary>Derived from the user, as the scheduled task takes no arguments from its caller.</summary>
    public static string PipeName(string userSid) => $"{PipeNamePrefix}.{userSid}";

    public const string TaskNamePrefix = "Spotlight Indexer ";

    public static string TaskName(string userSid) => TaskNamePrefix + userSid;

    /// <summary>Makes the indexer serve the app.</summary>
    public const string ServeArgument = "--serve";

    /// <summary>Makes the elevated indexer register its scheduled task and leave.</summary>
    public const string RegisterArgument = "--register";

    /// <summary>Makes the indexer remove the tasks of every user, as the uninstaller asks.</summary>
    public const string UnregisterArgument = "--unregister";

    /// <summary>Makes the indexer remove stored data, as the uninstaller asks, but not an upgrade.</summary>
    public const string PurgeArgument = "--purge";
}
