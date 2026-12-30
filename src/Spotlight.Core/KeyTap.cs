namespace Spotlight.Core;

/// <summary>Tells a key tapped on its own from the same key used in a combination.</summary>
public sealed class KeyTap
{
    private int? _key;

    /// <summary>The watched key went down; repeats of a held key are not reported.</summary>
    /// <param name="otherHeld">Another key that makes this a combination is already down.</param>
    public void Press(int key, bool otherHeld) => _key = otherHeld ? null : key;

    /// <summary>Another key or button was used, so what is held is no longer a tap.</summary>
    public void Cancel() => _key = null;

    /// <summary>True when the watched key comes up with nothing used since it went down.</summary>
    public bool Release(int key)
    {
        var tapped = _key == key;
        _key = null;
        return tapped;
    }
}
