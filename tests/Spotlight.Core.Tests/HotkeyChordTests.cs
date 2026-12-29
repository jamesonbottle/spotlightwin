using Spotlight.Core.Input;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class HotkeyChordTests
{
    [Theory]
    [InlineData("Alt+Space", KeyModifiers.Alt, 0x20)]
    [InlineData("Win+Shift+K", KeyModifiers.Win | KeyModifiers.Shift, 'K')]
    [InlineData("Ctrl+Alt+F12", KeyModifiers.Control | KeyModifiers.Alt, 0x7B)]
    [InlineData("Win+Key192", KeyModifiers.Win, 192)]
    public void TextRoundTrips(string text, KeyModifiers modifiers, int key)
    {
        Assert.True(HotkeyChord.TryParse(text, out var chord));
        Assert.Equal(new HotkeyChord(modifiers, key), chord);
        Assert.Equal(text, chord.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("Hyper+A")]
    [InlineData("Alt+Nothing")]
    public void UnknownTextIsRefused(string text) => Assert.False(HotkeyChord.TryParse(text, out _));

    [Theory]
    [InlineData(KeyModifiers.None, 'A', false)]
    [InlineData(KeyModifiers.Shift, 0x20, false)]
    [InlineData(KeyModifiers.Win, 0x5B, false)]
    [InlineData(KeyModifiers.None, 0x78, true)]
    [InlineData(KeyModifiers.Win, 'K', true)]
    public void TypingKeysNeedAModifier(KeyModifiers modifiers, int key, bool allowed) =>
        Assert.Equal(allowed, new HotkeyChord(modifiers, key).IsAllowed);
}
