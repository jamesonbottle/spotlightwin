using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core;

public static class ProgramShortcuts
{
    private const string InternetShortcut = ".url";
    private const string Program = ".exe";
    private const string AddressKey = "URL=";

    /// <returns>False for a blank name or one that is only a program's file name.</returns>
    public static bool IsTitle(string? name) =>
        !string.IsNullOrWhiteSpace(name) && !name.TrimEnd().EndsWith(Program, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// What a shortcut or program is called: a shortcut by its file name, a program by its description.
    /// </summary>
    /// <param name="description">The program's own description; read only for a program.</param>
    /// <returns>Null when there is no title to show.</returns>
    public static string? TitleOf(string path, Func<string?> description)
    {
        ArgumentNullException.ThrowIfNull(description);

        var title = System.IO.Path.GetExtension(path).Equals(Program, StringComparison.OrdinalIgnoreCase)
            ? description()?.Trim()
            : System.IO.Path.GetFileNameWithoutExtension(path);
        return IsTitle(title) ? title : null;
    }

    /// <summary>A shortcut or program listed as an app, under its title.</summary>
    /// <remarks>As its own target it hides the same file found by the file search.</remarks>
    public static SearchItem AsApp(string path, string title) =>
        new(path, title, Category.App, path, TargetPath: path);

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
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(options);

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
