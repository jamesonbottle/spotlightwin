namespace Spotlight.Core;

/// <summary>A query that starts with <c>&gt;</c> is a command to run, not something to search for.</summary>
public static class CommandLine
{
    public const char Prefix = '>';

    private const char Quote = '"';

    public static bool IsCommand(ReadOnlySpan<char> query) => query.TrimStart().StartsWith(Prefix);

    /// <returns>What follows the prefix, without outer spaces.</returns>
    public static string TextOf(string query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return IsCommand(query) ? query.TrimStart()[1..].Trim() : string.Empty;
    }

    /// <summary>
    /// Splits a command into the program, which quotes may surround, and its arguments, kept as typed.
    /// </summary>
    /// <returns>False when there is no program to run.</returns>
    public static bool TrySplit(string command, out string program, out string arguments)
    {
        var text = command.AsSpan().Trim();
        var quoted = text.StartsWith(Quote);
        if (quoted)
        {
            text = text[1..];
        }

        var end = text.IndexOf(quoted ? Quote : ' ');
        program = (end < 0 ? text : text[..end]).ToString();
        arguments = end < 0 ? string.Empty : text[(end + 1)..].Trim().ToString();
        return program.Length > 0;
    }
}
