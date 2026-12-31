using System.Globalization;
using System.Text;
using Spotlight.Core.Models;

namespace Spotlight.Core;

/// <summary>The apps shown before anything is typed: by name, grouped by first letter without headings.</summary>
public static class AppList
{
    /// <summary>Stands for names that start with no letter from A to Z; they come first.</summary>
    public const char Other = '#';

    /// <summary>
    /// Every app with a title: the installed ones, then the shortcuts and the shell links that none
    /// before them stands for, by name or by the file it starts.
    /// </summary>
    public static IReadOnlyList<SearchItem> All(
        IReadOnlyList<SearchItem> installed,
        IReadOnlyList<SearchItem> shortcuts,
        IReadOnlyList<SearchItem> links)
    {
        SearchItem[] apps = [.. installed.Where(app => ProgramShortcuts.IsTitle(app.Name))];
        SearchItem[] kept = [.. apps, .. ShellLinks.NotAmong(shortcuts, apps)];
        return [.. kept, .. ShellLinks.NotAmong(links, kept)];
    }

    public static IReadOnlyList<SearchItem> Sort(IEnumerable<SearchItem> apps)
    {
        var names = CultureInfo.InvariantCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase);
        return apps
            .OrderBy(app => LetterOf(app.Name))
            .ThenBy(app => app.Name, names)
            .ThenBy(app => app.Id, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>The letter a name is sorted under; an accented letter counts as its base letter.</summary>
    public static char LetterOf(string name)
    {
        if (name.Length == 0 || char.IsSurrogate(name[0]))
        {
            return Other;
        }

        var letter = char.ToUpperInvariant(name[..1].Normalize(NormalizationForm.FormD)[0]);
        return char.IsAsciiLetterUpper(letter) ? letter : Other;
    }
}
