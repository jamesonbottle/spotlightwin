namespace Spotlight.Core;

/// <summary>
/// A scroll position pulled to its target by a critically damped spring: it starts from rest,
/// gathers speed and settles without bouncing. Moving the target keeps the speed, so repeated
/// steps build momentum.
/// </summary>
public sealed class ScrollSpring(double stiffness)
{
    // Closer and slower than this counts as arrived, in DIP and DIP per second.
    private const double RestDistance = 0.5;
    private const double RestSpeed = 8;

    private double _velocity;

    public double Position { get; private set; }

    public double Target { get; set; }

    public bool IsAtRest => Position == Target && _velocity == 0;

    /// <summary>Puts the spring at rest at a position.</summary>
    public void Reset(double position)
    {
        Position = Target = position;
        _velocity = 0;
    }

    /// <summary>Moves on by the given time; the result does not depend on how it is divided.</summary>
    public void Advance(TimeSpan elapsed)
    {
        var time = elapsed.TotalSeconds;
        var offset = Position - Target;
        var pull = _velocity + (stiffness * offset);
        var decay = Math.Exp(-stiffness * time);
        var next = (offset + (pull * time)) * decay;
        _velocity = (pull - (stiffness * (offset + (pull * time)))) * decay;
        Position = Target + next;
        if (Math.Abs(next) < RestDistance && Math.Abs(_velocity) < RestSpeed)
        {
            Reset(Target);
        }
    }
}
