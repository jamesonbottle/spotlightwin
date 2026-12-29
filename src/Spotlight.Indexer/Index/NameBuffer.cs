namespace Spotlight.Indexer.Index;

/// <summary>
/// All names in one UTF-16 buffer. Append only: text already written never changes,
/// so a reader holding an older array stays correct. One writer.
/// </summary>
public sealed class NameBuffer
{
    private const int InitialCapacity = 64 * 1024;

    private char[] _chars = new char[InitialCapacity];
    private int _length;

    public char[] Chars => Volatile.Read(ref _chars);

    /// <returns>Offset of the appended text.</returns>
    public int Append(ReadOnlySpan<char> name)
    {
        var offset = _length;
        var needed = checked(offset + name.Length);
        var chars = _chars;
        if (needed > chars.Length)
        {
            var grown = new char[Math.Max(needed, checked(chars.Length + (chars.Length / 2)))];
            chars.AsSpan(0, offset).CopyTo(grown);
            chars = grown;
        }

        name.CopyTo(chars.AsSpan(offset));
        Volatile.Write(ref _chars, chars);
        _length = needed;
        return offset;
    }
}
