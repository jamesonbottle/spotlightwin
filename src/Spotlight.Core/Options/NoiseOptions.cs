namespace Spotlight.Core.Options;

/// <summary>What ranks below everything normal in the same category.</summary>
public sealed class NoiseOptions
{
    /// <summary>Runs of whole folder names, separated by <c>\</c>.</summary>
    public IReadOnlyList<string> PathSegments { get; set; } =
        [@"Windows\WinSxS", "Temp", "$Recycle.Bin", "node_modules"];

    /// <summary>Name starts that mark uninstallers among apps, executables and shortcuts.</summary>
    public IReadOnlyList<string> UninstallerPrefixes { get; set; } = ["uninstall", "unins0"];
}
