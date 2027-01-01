using Spotlight.Core.Imaging;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class IconStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void SavedIconsAreReadBack()
    {
        var store = new IconStore(_folder);
        var key = IconStore.KeyOf("Paint", 48);

        store.Save([KeyValuePair.Create(key, new IconData(1, 2, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }))]);
        var icon = new IconStore(_folder).Load()[key];

        Assert.Equal((1, 2), (icon.Width, icon.Height));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], icon.Pixels.ToArray());
    }

    [Fact]
    public void ACutOffFileKeepsWhatIsComplete()
    {
        var store = new IconStore(_folder);
        store.Save(
        [
            KeyValuePair.Create("a", new IconData(1, 1, new byte[] { 1, 2, 3, 4 })),
            KeyValuePair.Create("b", new IconData(1, 1, new byte[] { 5, 6, 7, 8 })),
        ]);
        var path = Path.Combine(_folder, UserData.IconsFile);
        File.WriteAllBytes(path, File.ReadAllBytes(path)[..^1]);

        Assert.Equal(["a"], store.Load().Keys);
    }

    [Fact]
    public void AMissingOrForeignFileGivesNoIcons()
    {
        var store = new IconStore(_folder);
        Assert.Empty(store.Load());

        File.WriteAllText(Path.Combine(_folder, UserData.IconsFile), "not icons");
        Assert.Empty(store.Load());
    }

    [Fact]
    public void KeysIgnoreCaseAndHoldNoName()
    {
        Assert.Equal(IconStore.KeyOf("Paint", 48), IconStore.KeyOf("PAINT", 48));
        Assert.NotEqual(IconStore.KeyOf("Paint", 48), IconStore.KeyOf("Paint", 60));
        Assert.DoesNotContain("Paint", IconStore.KeyOf("Paint", 48), StringComparison.OrdinalIgnoreCase);
    }
}
