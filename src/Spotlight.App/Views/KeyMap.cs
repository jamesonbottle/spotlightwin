using Windows.System;

namespace Spotlight.App.Views;

internal enum SearchCommand
{
    None,
    SelectPrevious,
    SelectNext,
    Open,
    Hide,
    Quit,
}

/// <summary>The one table of keys inside the window.</summary>
internal static class KeyMap
{
    private static readonly Dictionary<(VirtualKey Key, bool Control), SearchCommand> Commands = new()
    {
        [(VirtualKey.Up, false)] = SearchCommand.SelectPrevious,
        [(VirtualKey.Down, false)] = SearchCommand.SelectNext,
        [(VirtualKey.Enter, false)] = SearchCommand.Open,
        [(VirtualKey.Escape, false)] = SearchCommand.Hide,
        [(VirtualKey.Q, true)] = SearchCommand.Quit,
    };

    public static SearchCommand Find(VirtualKey key, bool control) =>
        Commands.GetValueOrDefault((key, control), SearchCommand.None);
}
