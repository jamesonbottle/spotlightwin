namespace Spotlight.Core;

public static class PathText
{
    private const char Ellipsis = '\u2026';

    /// <summary>Shortens a path in the middle, keeping the drive side and the nearest folders.</summary>
    public static string TrimMiddle(string path, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (path.Length <= maxLength || maxLength < 2)
        {
            return path;
        }

        var head = (maxLength - 1) / 2;
        var tail = maxLength - 1 - head;

        // Never split a surrogate pair.
        if (head > 0 && char.IsHighSurrogate(path[head - 1]))
        {
            head--;
        }

        if (char.IsLowSurrogate(path[^tail]))
        {
            tail--;
        }

        return string.Concat(path.AsSpan(0, head), [Ellipsis], path.AsSpan(path.Length - tail));
    }
}
