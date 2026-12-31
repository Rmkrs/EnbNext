using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>ProfileScopeNodeCtor 009E9FB0's name-to-id registry (DAT_00C40478 / 00C4047C / 00C40480 / 00C40484, the id
/// counter DAT_00C40418 into +0x1C), its grow 009ECE50, and the root's exit handler 009EA8E0 with the tree release
/// 009EA260.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbProfilerRegistryTests : IDisposable
{
    private readonly int[]? _buckets = EnbProfileManager.NameBuckets;
    private readonly EnbProfileManager.NameEntry[]? _entries = EnbProfileManager.NameEntries;
    private readonly int _free = EnbProfileManager.NameFreeHead;
    private readonly int _count = EnbProfileManager.NameBucketCount;
    private readonly int _next = EnbProfileManager.NextId;
    private readonly byte _flags = EnbProfileManager.ExitFlags;
    private readonly EnbProfileNode? _child = EnbProfileManager.Root.Child;
    private readonly EnbProfileNode? _sibling = EnbProfileManager.Root.Sibling;

    public void Dispose()
    {
        EnbProfileManager.NameBuckets = _buckets;
        EnbProfileManager.NameEntries = _entries;
        EnbProfileManager.NameFreeHead = _free;
        EnbProfileManager.NameBucketCount = _count;
        EnbProfileManager.NextId = _next;
        EnbProfileManager.ExitFlags = _flags;
        EnbProfileManager.Root.Child = _child;
        EnbProfileManager.Root.Sibling = _sibling;
    }

    private static void EmptyRegistry()
    {
        // As the static initialiser 009E9EF0 leaves it.
        EnbProfileManager.NameBuckets = null;
        EnbProfileManager.NameEntries = null;
        EnbProfileManager.NameFreeHead = -1;
        EnbProfileManager.NameBucketCount = 0;
        EnbProfileManager.NextId = 0;
    }

    [Fact]
    public void TheRootTakesIdZeroAndItsNameIsRegistered()
    {
        Assert.Equal(0, EnbProfileManager.Root.Id);
        int next = EnbProfileManager.NextId;
        var again = new EnbProfileNode("Root"u8.ToArray(), null);
        Assert.Equal(0, again.Id);
        Assert.Equal(next, EnbProfileManager.NextId);
    }

    [Fact]
    public void NewNamesTakeTheCounterAndKnownNamesTheirOldId()
    {
        EmptyRegistry();
        var parent = new EnbProfileNode("Render"u8.ToArray(), null);
        var a = new EnbProfileNode("Sim"u8.ToArray(), parent);
        var b = new EnbProfileNode("Render"u8.ToArray(), a);
        var c = new EnbProfileNode(null, a);
        Assert.Equal(0, parent.Id);
        Assert.Equal(1, a.Id);
        Assert.Equal(0, b.Id);
        Assert.Equal(2, c.Id);
        Assert.Equal(3, EnbProfileManager.NextId);
        Assert.Same(a, b.Parent);
        Assert.Null(parent.Parent);
        Assert.Equal(0, b.TotalCalls);
        Assert.Equal(0f, b.TotalTime);
        Assert.Equal(0L, b.StartTime);
        Assert.Equal(0, b.RecursionCounter);
        Assert.Null(b.Child);
        Assert.Null(b.Sibling);
        // An empty name ("" for no name) is a key like any other.
        Assert.Equal(2, new EnbProfileNode(""u8.ToArray(), null).Id);
    }

    [Fact]
    public void TheKeyStopsAtTheNul()
    {
        EmptyRegistry();
        var a = new EnbProfileNode("ab"u8.ToArray(), null);
        var b = new EnbProfileNode("ab\0cd"u8.ToArray(), null);
        Assert.Equal(a.Id, b.Id);
        Assert.Equal("ab", EnbProfileManager.NameKey("ab\0cd"u8.ToArray()));
    }

    [Fact]
    public void TheFirstNameGrowsToFourBucketsAndTheFifthToEight()
    {
        EmptyRegistry();
        _ = new EnbProfileNode("n0"u8.ToArray(), null);
        Assert.Equal(4, EnbProfileManager.NameBucketCount);
        Assert.Equal(1, EnbProfileManager.NameFreeHead);
        var entries = EnbProfileManager.NameEntries!;
        Assert.Equal("n0", entries[0].Name);
        Assert.Equal(0, entries[0].Id);
        Assert.Equal(new[] { -1, 2, 3, -1 }, new[] { entries[0].Next, entries[1].Next, entries[2].Next, entries[3].Next });
        uint h0 = EnbW3DAssetManager.TextureNameHash("n0") & 3u;
        Assert.Equal(0, EnbProfileManager.NameBuckets![h0]);

        for (int i = 1; i < 5; i++) _ = new EnbProfileNode(System.Text.Encoding.ASCII.GetBytes("n" + i), null);
        Assert.Equal(8, EnbProfileManager.NameBucketCount);
        Assert.Equal(5, EnbProfileManager.NameFreeHead);
        entries = EnbProfileManager.NameEntries!;
        Assert.Equal(6, entries[5].Next);
        Assert.Equal(-1, entries[7].Next);
        // Every name still finds its id, and a known name takes no new id.
        for (int i = 0; i < 5; i++)
            Assert.Equal(i, new EnbProfileNode(System.Text.Encoding.ASCII.GetBytes("n" + i), null).Id);
        Assert.Equal(5, EnbProfileManager.NextId);
        // The four moved names fill entries 0..3 bucket by bucket (old buckets in order, each chain from its head).
        var moved = new List<string>();
        for (int i = 0; i < 4; i++) moved.Add(entries[i].Name);
        moved.Sort(StringComparer.Ordinal);
        Assert.Equal(new[] { "n0", "n1", "n2", "n3" }, moved);
        Assert.Equal("n4", entries[4].Name);
    }

    [Fact]
    public void ExitReleasesTheRootsTreesOnceAndLeavesTheFields()
    {
        EmptyRegistry();
        var grand = new EnbProfileNode("g"u8.ToArray(), null);
        var child = new EnbProfileNode("c"u8.ToArray(), null) { Child = grand };
        var sibling = new EnbProfileNode("s"u8.ToArray(), null);
        EnbProfileManager.Root.Child = child;
        EnbProfileManager.Root.Sibling = sibling;
        EnbProfileManager.ExitFlags = 0;
        EnbProfileManager.Exit();
        Assert.Equal(1, EnbProfileManager.ExitFlags & 1);
        Assert.Same(child, EnbProfileManager.Root.Child);
        Assert.Same(grand, child.Child);
        Assert.Same(sibling, EnbProfileManager.Root.Sibling);
        EnbProfileManager.Exit();
        Assert.Equal(1, EnbProfileManager.ExitFlags);
    }
}
