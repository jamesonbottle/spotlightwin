namespace Spotlight.Core.Options;

/// <summary>Extensions that change how a file is treated.</summary>
public sealed class FileTypeOptions
{
    public IReadOnlyList<string> ExecutableExtensions { get; set; } = [".exe", ".msi", ".bat", ".cmd"];

    public IReadOnlyList<string> ShortcutExtensions { get; set; } = [".lnk", ".url", ".appref-ms"];

    /// <summary>Files Windows can run as administrator.</summary>
    public IReadOnlyList<string> ElevatableExtensions { get; set; } = [".exe", ".bat", ".cmd", ".lnk", ".msc"];

    /// <summary>Glyph resource key to the extensions shown with it.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> GlyphsByExtension { get; set; } =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["GlyphImage"] = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp"],
            ["GlyphAudio"] = [".mp3", ".wav", ".flac", ".m4a", ".ogg"],
            ["GlyphVideo"] = [".mp4", ".mkv", ".avi", ".mov", ".webm"],
            ["GlyphArchive"] = [".zip", ".7z", ".rar", ".tar", ".gz"],
            ["GlyphCode"] = [".cs", ".cpp", ".c", ".h", ".js", ".ts", ".py", ".json", ".xml"],
        };

    public bool IsExecutable(ReadOnlySpan<char> name) => HasExtension(name, ExecutableExtensions);

    public bool IsShortcut(ReadOnlySpan<char> name) => HasExtension(name, ShortcutExtensions);

    public bool IsElevatable(ReadOnlySpan<char> name) => HasExtension(name, ElevatableExtensions);

    private static bool HasExtension(ReadOnlySpan<char> name, IReadOnlyList<string> extensions)
    {
        var extension = System.IO.Path.GetExtension(name);
        // Indexed: enumerating the interface would allocate, once for every entry searched.
        for (var index = 0; index < extensions.Count; index++)
        {
            var candidate = extensions[index];
            if (extension.Equals(candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
