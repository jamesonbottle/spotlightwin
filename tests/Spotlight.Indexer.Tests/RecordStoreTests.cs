using Spotlight.Indexer.Index;
using Xunit;

namespace Spotlight.Indexer.Tests;

public sealed class RecordStoreTests
{
    private const ulong Root = 5;

    private static string PathOf(RecordStore store, ulong id)
    {
        Assert.True(store.TryGet(id, out var record, out var name));
        return PathResolver.Resolve(store, @"X:\", record.ParentId, name);
    }

    [Fact]
    public void PathFollowsParentChain()
    {
        var store = new RecordStore();
        store.Upsert(30, 20, "c.txt", isDirectory: false);
        store.Upsert(10, Root, "a", isDirectory: true);
        store.Upsert(20, 10, "b", isDirectory: true);

        Assert.Equal(@"X:\a\b\c.txt", PathOf(store, 30));
    }

    [Fact]
    public void RootEntryIsNotPartOfPaths()
    {
        var store = new RecordStore();
        store.Upsert(Root, Root, ".", isDirectory: true);
        store.Upsert(10, Root, "a", isDirectory: true);

        Assert.Equal(@"X:\a", PathOf(store, 10));
    }

    [Fact]
    public void RenamedParentChangesChildPaths()
    {
        var store = new RecordStore();
        store.Upsert(10, Root, "old", isDirectory: true);
        store.Upsert(20, 10, "file", isDirectory: false);
        store.Upsert(10, Root, "renamed", isDirectory: true);

        Assert.Equal(@"X:\renamed\file", PathOf(store, 20));
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public void RemovedEntryIsGone()
    {
        var store = new RecordStore();
        store.Upsert(10, Root, "a", isDirectory: false);
        store.Remove(10);

        Assert.False(store.TryGet(10, out _, out _));
        Assert.True(store.Read()[0].IsRemoved);
    }

    [Fact]
    public void UnchangedEntryAddsNothing()
    {
        var store = new RecordStore();
        store.Upsert(10, Root, "a", isDirectory: false);
        store.Upsert(10, Root, "a", isDirectory: false);

        Assert.Equal(1, store.Read().Count);
    }

    [Fact]
    public void GrowsPastItsFirstCapacity()
    {
        var store = new RecordStore();
        for (ulong id = 100; id < 40_100; id++)
        {
            store.Upsert(id, Root, $"file-{id}", isDirectory: false);
        }

        Assert.Equal(40_000, store.Count);
        Assert.Equal(@"X:\file-40099", PathOf(store, 40_099));
    }
}
