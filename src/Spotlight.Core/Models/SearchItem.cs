namespace Spotlight.Core.Models;

/// <summary>Something that can be listed and opened.</summary>
/// <param name="Id">Stable identity, used to update the result list in place.</param>
/// <param name="Name">Display name; for files and folders, including the extension.</param>
/// <param name="Category">Ranking category.</param>
/// <param name="Path">Full file system path; empty for installed apps.</param>
/// <param name="TargetPath">Executable an installed app starts, when known.</param>
public sealed record SearchItem(
    string Id,
    string Name,
    Category Category,
    string Path = "",
    string? TargetPath = null)
{
    /// <summary>What <see cref="Path"/> is started with; empty for nearly everything.</summary>
    public string Arguments { get; init; } = string.Empty;

    /// <summary>The shell's parsing name of an item that is neither a file nor an installed app; else empty.</summary>
    public string ShellName { get; init; } = string.Empty;

    /// <summary>A row that says something and may offer an action, rather than a match.</summary>
    public bool IsNotice { get; init; }

    /// <summary>A heading between parts of the list; <see cref="Name"/> is its text. Never selected or opened.</summary>
    public bool IsHeader { get; init; }

    /// <summary>A command typed by the user; <see cref="Name"/> is its text.</summary>
    public bool IsCommand { get; init; }
}
