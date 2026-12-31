using System.Collections.ObjectModel;

namespace Spotlight.Core;

/// <summary>Updates a shown list in place, so unchanged rows keep their instance and do not flicker.</summary>
public static class ListSync
{
    public static void Apply<T>(ObservableCollection<T> shown, IReadOnlyList<T> wanted, Func<T, T, bool> same)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(same);

        for (var index = shown.Count - 1; index >= 0; index--)
        {
            if (IndexOf(wanted, 0, shown[index], same) < 0)
            {
                shown.RemoveAt(index);
            }
        }

        for (var index = 0; index < wanted.Count; index++)
        {
            var current = IndexOf(shown, index, wanted[index], same);
            if (current < 0)
            {
                shown.Insert(index, wanted[index]);
            }
            else if (current != index)
            {
                shown.Move(current, index);
            }
        }

        while (shown.Count > wanted.Count)
        {
            shown.RemoveAt(shown.Count - 1);
        }
    }

    private static int IndexOf<T>(IReadOnlyList<T> items, int from, T item, Func<T, T, bool> same)
    {
        for (var index = from; index < items.Count; index++)
        {
            if (same(items[index], item))
            {
                return index;
            }
        }

        return -1;
    }
}
