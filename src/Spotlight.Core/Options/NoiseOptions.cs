namespace Spotlight.Core.Options;

/// <summary>What ranks below everything normal in the same category.</summary>
public sealed class NoiseOptions
{
    /// <summary>Runs of whole folder names, separated by <c>\</c>.</summary>
    public IReadOnlyList<string> PathSegments { get; set; } =
        [@"Windows\WinSxS", @"Windows\Recent", "Temp", "$Recycle.Bin", "node_modules"];

    /// <summary>
    /// Folders whose shortcuts point at documents, so they rank as files rather than as programs.
    /// </summary>
    public IReadOnlyList<string> DocumentShortcutPaths { get; set; } = [@"Windows\Recent"];

    /// <summary>Name starts that mark uninstallers among apps and programs.</summary>
    public IReadOnlyList<string> UninstallerPrefixes { get; set; } = ["uninstall", "unins0"];
}
