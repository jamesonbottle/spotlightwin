namespace Spotlight.Core.Options;

/// <summary>Extensions that change how a file is treated.</summary>
public sealed class FileTypeOptions
{
    public IReadOnlyList<string> ExecutableExtensions { get; set; } = [".exe", ".msi", ".bat", ".cmd"];

    public IReadOnlyList<string> ShortcutExtensions { get; set; } = [".lnk"];

    public bool IsExecutable(ReadOnlySpan<char> name) => HasExtension(name, ExecutableExtensions);

    public bool IsShortcut(ReadOnlySpan<char> name) => HasExtension(name, ShortcutExtensions);

    private static bool HasExtension(ReadOnlySpan<char> name, IReadOnlyList<string> extensions)
    {
        var extension = System.IO.Path.GetExtension(name);
        foreach (var candidate in extensions)
        {
            if (extension.Equals(candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
