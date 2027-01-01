namespace Spotlight.Core;

/// <summary>Which places of a shown list change, and how far a fade into one has come.</summary>
public static class RowFades
{
    /// <summary>The places of <paramref name="rows"/> that <paramref name="other"/> does not fill with the same.</summary>
    public static IReadOnlyList<int> Changed<T>(
        IReadOnlyDictionary<int, T> rows, IReadOnlyDictionary<int, T> other, Func<T, T, bool> same)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(same);

        return [.. rows.Where(row => !other.TryGetValue(row.Key, out var there) || !same(row.Value, there))
            .Select(row => row.Key)
            .Order()];
    }

    /// <summary>
    /// The opacity of a decelerating fade in, a cubic Bezier through (0, 0) and (0, 1), after this
    /// share of its time. On that curve the time is the cube of the curve's own parameter.
    /// </summary>
    public static double OpacityAt(double share)
    {
        var t = Math.Cbrt(Math.Clamp(share, 0, 1));
        return t * t * (3 - (2 * t));
    }
}
