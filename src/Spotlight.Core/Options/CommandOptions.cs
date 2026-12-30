namespace Spotlight.Core.Options;

/// <summary>Which programs are suggested while a command is typed.</summary>
public sealed class CommandOptions
{
    public IReadOnlyList<string> Extensions { get; set; } = [".exe", ".com", ".bat", ".cmd", ".msc", ".cpl"];

    /// <summary>Extensions that need not be typed, so they are not suggested.</summary>
    public IReadOnlyList<string> BareExtensions { get; set; } = [".exe", ".com", ".bat", ".cmd"];

    /// <summary>Suggested ahead of others that start the same way, first first.</summary>
    public IReadOnlyList<string> Preferred { get; set; } =
    [
        "cmd", "control", "calc", "code", "notepad", "explorer", "powershell", "pwsh", "regedit", "taskmgr",
        "mspaint", "msconfig", "services.msc", "devmgmt.msc", "diskmgmt.msc", "ipconfig", "ping", "winver", "wt",
    ];
}
