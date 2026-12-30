using Spotlight.Core.Options;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ProgramShortcutsTests
{
    [Theory]
    [InlineData("Editor.lnk", true)]
    [InlineData("Tool.EXE", true)]
    [InlineData("Online.appref-ms", true)]
    [InlineData("Notes.txt", false)]
    [InlineData("Setup.msi", false)]
    public void ExtensionDecides(string name, bool expected) =>
        Assert.Equal(expected, ProgramShortcuts.IsListed(name, () => [], new ShortcutOptions()));

    [Theory]
    [InlineData("URL=steam://rungameid/1", true)]
    [InlineData("url=com.epicgames.launcher://apps/a", true)]
    [InlineData("URL=https://example.com/", false)]
    [InlineData("IconIndex=0", false)]
    public void AnInternetShortcutMustStartALauncher(string line, bool expected) =>
        Assert.Equal(
            expected,
            ProgramShortcuts.IsListed("Game.url", () => ["[InternetShortcut]", line], new ShortcutOptions()));
}
