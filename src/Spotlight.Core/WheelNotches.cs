namespace Spotlight.Core;

/// <summary>Counts whole wheel notches; a fine wheel reports one in several parts.</summary>
public sealed class WheelNotches
{
    /// <summary>What Windows reports for one notch.</summary>
    public const int Delta = 120;

    private int _pending;

    /// <returns>The notches completed by this turn: positive away from the user.</returns>
    public int Add(int delta)
    {
        // What was left of a turn the other way is not owed to this one.
        if (Math.Sign(delta) != Math.Sign(_pending))
        {
            _pending = 0;
        }

        _pending += delta;
        var notches = _pending / Delta;
        _pending -= notches * Delta;
        return notches;
    }
}
