using Windows.System;

namespace Spotlight.App.Views;

internal enum SearchCommand
{
    None,
    SelectPrevious,
    SelectNext,
    Open,
    RunAsAdmin,
    LeaveCommandMode,
    Complete,
    Hide,
    Quit,
}

/// <summary>The one table of keys inside the window.</summary>
internal static class KeyMap
{
    private static readonly Dictionary<(VirtualKey Key, bool Control, bool Shift), SearchCommand> Commands = new()
    {
        [(VirtualKey.Up, false, false)] = SearchCommand.SelectPrevious,
        [(VirtualKey.Down, false, false)] = SearchCommand.SelectNext,
        [(VirtualKey.Enter, false, false)] = SearchCommand.Open,
        [(VirtualKey.Enter, false, true)] = SearchCommand.RunAsAdmin,
        [(VirtualKey.Back, false, false)] = SearchCommand.LeaveCommandMode,
        [(VirtualKey.Tab, false, false)] = SearchCommand.Complete,
        [(VirtualKey.Escape, false, false)] = SearchCommand.Hide,
        [(VirtualKey.Q, true, false)] = SearchCommand.Quit,
    };

    public static SearchCommand Find(VirtualKey key, bool control, bool shift) =>
        Commands.GetValueOrDefault((key, control, shift), SearchCommand.None);
}
