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
