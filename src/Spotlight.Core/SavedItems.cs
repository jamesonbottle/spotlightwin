using System.Text.Json;
using System.Text.Json.Serialization;
using Spotlight.Core.Models;

namespace Spotlight.Core;

/// <summary>What the user saved to come back to, in the order it was saved.</summary>
public sealed class SavedItems
{
    private readonly List<SearchItem> _items = [];

    public IReadOnlyList<SearchItem> Items => _items;

    public bool Contains(SearchItem item) => IndexOf(item) >= 0;

    /// <summary>Saves the item, or removes it when it is already saved.</summary>
    public void Toggle(SearchItem item)
    {
        var index = IndexOf(item);
        if (index >= 0)
        {
            _items.RemoveAt(index);
        }
        else
        {
            _items.Add(item);
        }
    }

    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(_items, SavedJson.Default.ListSearchItem);

    /// <summary>Replaces the list with the stored one; data that cannot be read leaves it empty.</summary>
    public void Load(ReadOnlySpan<byte> data)
    {
        _items.Clear();
        try
        {
            var stored = JsonSerializer.Deserialize(data, SavedJson.Default.ListSearchItem) ?? [];
            _items.AddRange(stored.Where(item => item is { Id: not null, Name: not null, Path: not null, Arguments: not null, ShellName: not null }));
        }
        catch (JsonException)
        {
            // A damaged list is not worth failing over; the next save replaces it.
        }
    }

    private int IndexOf(SearchItem item) =>
        _items.FindIndex(saved => saved.Id.Equals(item.Id, StringComparison.OrdinalIgnoreCase));
}

[JsonSerializable(typeof(List<SearchItem>))]
internal sealed partial class SavedJson : JsonSerializerContext;
