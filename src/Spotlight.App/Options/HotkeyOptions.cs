using Windows.System;

namespace Spotlight.App.Options;

public sealed class HotkeyBinding
{
    public bool Control { get; set; }

    public bool Alt { get; set; }

    public bool Shift { get; set; }

    public bool Win { get; set; }

    public VirtualKey Key { get; set; } = VirtualKey.Space;
}

public sealed class HotkeyOptions
{
    public HotkeyBinding Primary { get; set; } = new() { Alt = true };

    /// <summary>Used when another program owns the primary.</summary>
    public HotkeyBinding Fallback { get; set; } = new() { Control = true, Alt = true };
}
