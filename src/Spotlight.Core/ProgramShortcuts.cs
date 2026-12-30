using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core;

public static class ProgramShortcuts
{
    private const string InternetShortcut = ".url";
    private const string AddressKey = "URL=";

    /// <summary>A shortcut or program listed as an app, under its name without the extension.</summary>
    /// <remarks>As its own target it hides the same file found by the file search.</remarks>
    public static SearchItem AsApp(string path) =>
        new(path, System.IO.Path.GetFileNameWithoutExtension(path), Category.App, path, TargetPath: path);

    /// <returns>True when the file is in one of the folders directly under the root, at any depth.</returns>
    public static bool IsInFolder(string path, string root, IReadOnlyList<string> folders)
    {
        var parts = System.IO.Path.GetRelativePath(root, path)
            .Split(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
        return parts.Length > 1 && folders.Contains(parts[0], StringComparer.OrdinalIgnoreCase);
    }

    /// <param name="lines">The file's lines; read only for an internet shortcut.</param>
    public static bool IsListed(string name, Func<IEnumerable<string>> lines, ShortcutOptions options)
    {
        var extension = System.IO.Path.GetExtension(name);
        if (!extension.Equals(InternetShortcut, StringComparison.OrdinalIgnoreCase))
        {
            return options.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        var address = lines().FirstOrDefault(line => line.StartsWith(AddressKey, StringComparison.OrdinalIgnoreCase));
        return address is not null
            && options.LauncherSchemes.Any(scheme =>
                address.AsSpan(AddressKey.Length).StartsWith(scheme, StringComparison.OrdinalIgnoreCase));
    }
}
