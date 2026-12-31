using System.Buffers;
using System.Text;
using Spotlight.Core.Models;

namespace Spotlight.Core.Matching;

/// <summary>
/// Case-insensitive ordinal matching over spans; allocates nothing, so it can
/// run over every entry of a volume.
/// </summary>
public static class Matcher
{
    private const char PathSeparator = '\\';
    private const char TermSeparator = ' ';
    private const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

    // What a space in the query stands for between two words of a name.
    private static readonly SearchValues<char> NameSeparators = SearchValues.Create(" ._-+,()[]");

    /// <summary>The query as searched: no outer spaces, single ones between words.</summary>
    public static string Normalize(string query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return string.Join(TermSeparator, query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>What a name must hold to match; a space asks for no character of its own.</summary>
    public static uint MaskOf(ReadOnlySpan<char> query)
    {
        var mask = 0u;
        foreach (var range in query.Split(TermSeparator))
        {
            mask |= CharacterMask.Of(query[range]);
        }

        return mask;
    }

    /// <summary>Exact or Prefix when the text begins with the query, else None.</summary>
    public static MatchKind MatchStart(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
    {
        var length = LengthAt(text, query);
        return length < 0 ? MatchKind.None
            : length == text.Length && length == query.Length ? MatchKind.Exact
            : MatchKind.Prefix;
    }

    /// <summary>Matches the full path when the query contains <c>\</c>, else the name.</summary>
    public static MatchKind Match(
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> path,
        ReadOnlySpan<char> query,
        bool allowSubsequence) =>
        Match(query.Contains(PathSeparator) ? path : name, query, allowSubsequence);

    public static MatchKind Match(ReadOnlySpan<char> text, ReadOnlySpan<char> query, bool allowSubsequence) =>
        // Spaces in a path are part of it; only names are searched word by word.
        query.Contains(TermSeparator) && !query.Contains(PathSeparator)
            ? MatchTerms(text, query)
            : MatchWord(text, query, allowSubsequence);

    private static MatchKind MatchWord(ReadOnlySpan<char> text, ReadOnlySpan<char> query, bool allowSubsequence)
    {
        if (query.IsEmpty)
        {
            return MatchKind.None;
        }

        var first = text.IndexOf(query, Comparison);
        if (first == 0)
        {
            return text.Length == query.Length ? MatchKind.Exact : MatchKind.Prefix;
        }

        // Initials are a subsequence too, and that test rejects most names far sooner.
        var scattered = first < 0 && IsSubsequence(text, query);
        if (first < 0 && !scattered)
        {
            return MatchKind.None;
        }

        if ((first > 0 && OccursAtWordStart(text, query, first)) || MatchesInitials(text, query))
        {
            return MatchKind.WordStart;
        }

        if (first > 0)
        {
            return MatchKind.Substring;
        }

        return allowSubsequence && scattered ? MatchKind.Subsequence : MatchKind.None;
    }

    /// <summary>The words in order with only separators between them, else each anywhere.</summary>
    private static MatchKind MatchTerms(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
    {
        var start = MatchStart(text, query);
        if (start != MatchKind.None)
        {
            return start;
        }

        var phrase = MatchKind.None;
        for (var index = 1; index < text.Length; index++)
        {
            if (LengthAt(text[index..], query) < 0)
            {
                continue;
            }

            if (IsWordStart(text, index))
            {
                return MatchKind.WordStart;
            }

            phrase = MatchKind.Substring;
        }

        var everyWordStarts = true;
        foreach (var range in query.Split(TermSeparator))
        {
            var term = query[range];
            var first = text.IndexOf(term, Comparison);
            if (first < 0)
            {
                return phrase;
            }

            everyWordStarts &= OccursAtWordStart(text, term, first);
        }

        var scattered = everyWordStarts ? MatchKind.Words : MatchKind.Terms;
        return scattered < phrase ? scattered : phrase;
    }

    /// <returns>
    /// How much of the text's start spells the query, where each space stands for one or more
    /// separators; -1 when it does not.
    /// </returns>
    private static int LengthAt(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
    {
        var at = 0;
        var first = true;
        foreach (var range in query.Split(TermSeparator))
        {
            var term = query[range];
            if (!first)
            {
                var separated = false;
                while (at < text.Length
                    && NameSeparators.Contains(text[at])
                    && !(separated && text[at..].StartsWith(term, Comparison)))
                {
                    separated = true;
                    at++;
                }

                if (!separated)
                {
                    return -1;
                }
            }

            if (!text[at..].StartsWith(term, Comparison))
            {
                return -1;
            }

            at += term.Length;
            first = false;
        }

        return at;
    }

    private static bool IsWordStart(ReadOnlySpan<char> text, int index)
    {
        if (index == 0)
        {
            return true;
        }

        var previous = text[index - 1];
        var current = text[index];

        // A separator before, or a camel case hump.
        return char.IsLetterOrDigit(current)
            ? !char.IsLetterOrDigit(previous) || (char.IsLower(previous) && char.IsUpper(current))
            : char.IsWhiteSpace(previous);
    }

    private static bool OccursAtWordStart(ReadOnlySpan<char> text, ReadOnlySpan<char> query, int from)
    {
        for (var index = from; index >= 0;)
        {
            if (IsWordStart(text, index))
            {
                return true;
            }

            var next = text[(index + 1)..].IndexOf(query, Comparison);
            index = next < 0 ? -1 : index + 1 + next;
        }

        return false;
    }

    /// <summary>Whether the query spells the initials of consecutive words.</summary>
    private static bool MatchesInitials(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
    {
        // A single character is already covered by the word start search.
        if (query.Length < 2)
        {
            return false;
        }

        for (var start = 0; start < text.Length; start++)
        {
            // Only a word starting with the first character can begin the initials.
            if (!text.Slice(start, 1).Equals(query[..1], Comparison) || !IsWordStart(text, start))
            {
                continue;
            }

            var matched = 0;
            for (var index = start; index < text.Length && matched < query.Length; index++)
            {
                if (!char.IsLetterOrDigit(text[index]) || !IsWordStart(text, index))
                {
                    continue;
                }

                if (!text.Slice(index, 1).Equals(query.Slice(matched, 1), Comparison))
                {
                    break;
                }

                matched++;
            }

            if (matched == query.Length)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSubsequence(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
    {
        Span<char> buffer = stackalloc char[2];
        foreach (Rune rune in query.EnumerateRunes())
        {
            var length = rune.EncodeToUtf16(buffer);
            var index = text.IndexOf(buffer[..length], Comparison);
            if (index < 0)
            {
                return false;
            }

            text = text[(index + length)..];
        }

        return true;
    }
}
