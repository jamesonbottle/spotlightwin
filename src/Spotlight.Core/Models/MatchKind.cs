namespace Spotlight.Core.Models;

/// <summary>How a query matched. A lower value is a better match.</summary>
public enum MatchKind
{
    Exact = 0,
    Prefix = 1,

    /// <summary>Start of a later word, or initials of consecutive words.</summary>
    WordStart = 2,
    Substring = 3,
    Subsequence = 4,
    None = 5,
}
