using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

/// <summary>
/// Tells which files are already listed as an app: the executable an app starts,
/// or a shortcut named after an app.
/// </summary>
public sealed class AppRepresentation
{
    private readonly HashSet<string> _targets = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly FileTypeOptions _fileTypes;

    /// <param name="apps">The apps in the current results, so nothing is hidden without a stand-in.</param>
    public AppRepresentation(IEnumerable<SearchItem> apps, FileTypeOptions fileTypes)
    {
        ArgumentNullException.ThrowIfNull(apps);

        _fileTypes = fileTypes;
        foreach (var app in apps)
        {
            _names.Add(app.Name);
            if (app.TargetPath is { } target)
            {
                _targets.Add(target);
            }
        }
    }

    public bool Covers(SearchItem file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return (file.Arguments.Length == 0 && _targets.Contains(file.Path))
            || (_fileTypes.IsShortcut(file.Name) && _names.Contains(System.IO.Path.GetFileNameWithoutExtension(file.Name)));
    }
}
