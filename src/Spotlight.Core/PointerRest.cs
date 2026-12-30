namespace Spotlight.Core;

/// <summary>Whether the pointer is still where it was when the window appeared.</summary>
public sealed class PointerRest
{
    private (int X, int Y)? _origin;

    /// <summary>The pointer rests here from now on.</summary>
    public void Start(int x, int y) => _origin = (x, y);

    /// <summary>The mouse was used; returning to the same place does not undo it.</summary>
    public void End() => _origin = null;

    /// <param name="slackX">How far a click may nudge the mouse and still not count as moving it.</param>
    public bool IsResting(int x, int y, int slackX, int slackY)
    {
        if (_origin is { } origin && (Math.Abs(x - origin.X) > slackX || Math.Abs(y - origin.Y) > slackY))
        {
            End();
        }

        return _origin is not null;
    }
}
