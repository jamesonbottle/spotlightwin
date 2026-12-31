using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core;

/// <summary>The one place that describes categories.</summary>
public sealed class CategoryCatalog(FileTypeOptions fileTypes)
{
    private readonly CategoryInfo[] _infos =
    [
        new(Category.App, "GlyphApp", AllowsSubsequence: true),
        new(Category.LooseExecutable, "GlyphExecutable", AllowsSubsequence: false),
        new(Category.Folder, "GlyphFolder", AllowsSubsequence: false),
        new(Category.File, "GlyphFile", AllowsSubsequence: false),
    ];

    public IReadOnlyList<CategoryInfo> All => _infos;

    public CategoryInfo this[Category category] => _infos[(int)category];

    /// <summary>Glyph by category, refined by file type for plain files.</summary>
    public string GlyphKeyFor(SearchItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.Category == Category.File)
        {
            var extension = System.IO.Path.GetExtension(item.Name);
            foreach (var (key, extensions) in fileTypes.GlyphsByExtension)
            {
                if (extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                {
                    return key;
                }
            }
        }

        return this[item.Category].GlyphKey;
    }

    /// <summary>Category of a file system entry. Installed apps come from their own source.</summary>
    public Category Classify(ReadOnlySpan<char> name, bool isDirectory)
    {
        if (isDirectory)
        {
            return Category.Folder;
        }

        // A shortcut to a program is how that program is started, so it ranks with it.
        return fileTypes.IsExecutable(name) || fileTypes.IsShortcut(name)
            ? Category.LooseExecutable
            : Category.File;
    }
}
