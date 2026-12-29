using System.Diagnostics.CodeAnalysis;

namespace Spotlight.Core.Ranking;

/// <summary>Keeps the best items without sorting everything offered.</summary>
public sealed class TopN<T>(int capacity, IComparer<T> comparer)
{
    // Reversed order keeps the worst kept item at the head, ready to be dropped.
    private readonly PriorityQueue<T, T> _heap = new(Comparer<T>.Create((x, y) => comparer.Compare(y, x)));

    public void Add(T item)
    {
        if (_heap.Count < capacity)
        {
            _heap.Enqueue(item, item);
        }
        else if (capacity > 0)
        {
            _heap.EnqueueDequeue(item, item);
        }
    }

    /// <summary>The item the next better one would replace; none until full.</summary>
    public bool TryPeekWorst([MaybeNullWhen(false)] out T worst)
    {
        worst = default;
        return capacity > 0 && _heap.Count >= capacity && _heap.TryPeek(out worst, out _);
    }

    /// <summary>The kept items, best first.</summary>
    public IReadOnlyList<T> ToSortedList()
    {
        var items = new List<T>(_heap.Count);
        foreach (var (item, _) in _heap.UnorderedItems)
        {
            items.Add(item);
        }

        items.Sort(comparer);
        return items;
    }
}
