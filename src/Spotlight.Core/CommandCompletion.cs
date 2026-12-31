using Spotlight.Core.Options;

namespace Spotlight.Core;

/// <summary>Finishes the name of the program while a command is typed.</summary>
public static class CommandCompletion
{
    private static readonly char[] NotInAName = [' ', '\t', '"', '\\', '/'];

    /// <returns>What is typed to run the file, or null when it is not suggested.</returns>
    public static string? NameOf(string fileName, CommandOptions options)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(options);

        var extension = System.IO.Path.GetExtension(fileName);
        // A name with a space would need quotes around it.
        if (fileName.Contains(' ', StringComparison.Ordinal)
            || !options.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        return options.BareExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)
            ? System.IO.Path.GetFileNameWithoutExtension(fileName)
            : fileName;
    }

    /// <returns>
    /// The name that finishes what is typed. Null when nothing does, when what is typed is already a
    /// name, or once it holds more than a program's name.
    /// </returns>
    public static string? Find(string typed, IReadOnlyCollection<string> names, IReadOnlyList<string> preferred)
    {
        ArgumentNullException.ThrowIfNull(typed);

        if (typed.Length == 0 || typed.IndexOfAny(NotInAName) >= 0
            || names.Contains(typed, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        var matches = names.Where(name => name.StartsWith(typed, StringComparison.OrdinalIgnoreCase)).ToList();
        return preferred.FirstOrDefault(name => matches.Contains(name, StringComparer.OrdinalIgnoreCase))
            ?? matches
                .OrderBy(name => name.Length)
                .ThenBy(name => name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
    }
}
