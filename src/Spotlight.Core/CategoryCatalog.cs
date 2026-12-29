using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core;

/// <summary>The one place that describes categories.</summary>
public sealed class CategoryCatalog(FileTypeOptions fileTypes)
{
    private readonly CategoryInfo[] _infos =
    [
        new(Category.App, "GlyphApp", "CategoryApp", AllowsSubsequence: true),
        new(Category.LooseExecutable, "GlyphExecutable", "CategoryExecutable", AllowsSubsequence: false),
        new(Category.Folder, "GlyphFolder", "CategoryFolder", AllowsSubsequence: false),
        new(Category.File, "GlyphFile", "CategoryFile", AllowsSubsequence: false),
    ];

    public IReadOnlyList<CategoryInfo> All => _infos;

    public CategoryInfo this[Category category] => _infos[(int)category];

    /// <summary>Glyph by category, refined by file type for plain files.</summary>
    public string GlyphKeyFor(SearchItem item)
    {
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

        return fileTypes.IsExecutable(name) ? Category.LooseExecutable : Category.File;
    }
}
