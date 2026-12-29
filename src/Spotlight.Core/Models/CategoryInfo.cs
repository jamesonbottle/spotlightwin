namespace Spotlight.Core.Models;

/// <summary>Presentation and matching data for one category.</summary>
/// <param name="Category">The category described; its value is the sort order.</param>
/// <param name="GlyphKey">Resource key in the app's glyph dictionary.</param>
/// <param name="AllowsSubsequence">Whether scattered characters count as a match.</param>
public sealed record CategoryInfo(Category Category, string GlyphKey, bool AllowsSubsequence);
