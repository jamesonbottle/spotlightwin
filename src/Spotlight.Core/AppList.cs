using System.Globalization;
using System.Text;
using Spotlight.Core.Models;

namespace Spotlight.Core;

/// <summary>The apps shown before anything is typed: by name, under their first letter.</summary>
public static class AppList
{
    /// <summary>Heads the names that start with no letter from A to Z; it sorts above them.</summary>
    public const char Other = '#';

    public static IReadOnlyList<(char Letter, IReadOnlyList<SearchItem> Items)> Group(IEnumerable<SearchItem> apps)
    {
        var names = CultureInfo.InvariantCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase);
        return apps
            .OrderBy(app => app.Name, names)
            .ThenBy(app => app.Id, StringComparer.Ordinal)
            .GroupBy(app => LetterOf(app.Name))
            .OrderBy(group => group.Key)
            .Select(group => (group.Key, (IReadOnlyList<SearchItem>)group.ToArray()))
            .ToArray();
    }

    /// <summary>The letter a name is listed under; an accented letter counts as its base letter.</summary>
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
