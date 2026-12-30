namespace Spotlight.Core.Models;

/// <summary>How a query matched. A lower value is a better match.</summary>
public enum MatchKind
{
    Exact = 0,
    Prefix = 1,

    /// <summary>Start of a later word, or initials of consecutive words.</summary>
    WordStart = 2,

    /// <summary>Every word of the query begins a word, apart or in another order.</summary>
    Words = 3,
    Substring = 4,

    /// <summary>Every word of the query is somewhere in the text.</summary>
    Terms = 5,
    Subsequence = 6,
    None = 7,
}
