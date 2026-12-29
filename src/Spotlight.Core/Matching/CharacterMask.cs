namespace Spotlight.Core.Matching;

/// <summary>
/// Which characters a text holds, ignoring case, folded into 32 bits. A text can
/// match a query in any way only if its mask covers the query's.
/// </summary>
public static class CharacterMask
{
    public static uint Of(ReadOnlySpan<char> text)
    {
        var mask = 0u;
        foreach (var character in text)
        {
            // Surrogates fold case in pairs, so they are left out on both sides.
            if (!char.IsSurrogate(character))
            {
                mask |= 1u << (char.ToUpperInvariant(character) & 31);
            }
        }

        return mask;
    }

    public static bool Covers(uint text, uint query) => (text & query) == query;
}
