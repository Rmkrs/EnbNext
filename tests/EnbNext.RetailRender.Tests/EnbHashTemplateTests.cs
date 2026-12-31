using System.Text;
using EnbNext.RetailMath;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>Retail's string hash table (raw of 009A7B60, 0048E940, 0090A340, 009A6F10, 0048F720, 00909C00, 00909540).</summary>
[Collection(LoadSensitiveCollection.Name)]
public unsafe class EnbHashTemplateTests
{
    /// <summary>The table as a walk over its buckets sees it.</summary>
    internal static Dictionary<string, int> Names(in EnbHashTemplateClass<int> table)
    {
        var names = new Dictionary<string, int>();
        for (int b = 0; b < table.Capacity; b++)
            for (int i = table.Buckets[b]; i != -1; i = table.Entries[i].Next)
                names.Add(Encoding.Latin1.GetString(table.Entries[i].Key.Text), table.Entries[i].Value);
        return names;
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static EnbStringClass Key(string text)
    {
        var key = new EnbStringClass();
        key.AssignManaged(text);
        return key;
    }

    private static void Add(ref EnbHashTemplateClass<int> table, string text, int value)
    {
        var key = Key(text);
        table.Add(in key, value);
        key.Free();
    }

    private static int Find(in EnbHashTemplateClass<int> table, string text)
    {
        var key = Key(text);
        int entry = table.Find(in key);
        key.Free();
        return entry;
    }

    private static int[] Chain(in EnbHashTemplateClass<int> table, int bucket)
    {
        var chain = new List<int>();
        for (int i = table.Buckets[bucket]; i != -1; i = table.Entries[i].Next) chain.Add(i);
        return [.. chain];
    }

    [Theory]
    [InlineData("", 0u)]
    [InlineData("a", 0x61u)]
    [InlineData("ab", 0x61u * 38 + 0x62)]
    [InlineData("abc", (0x61u * 38 + 0x62) * 38 + 0x63)]
    public void AShortNameCountsEveryByte(string text, uint hash)
    {
        var key = Key(text);
        Assert.Equal(hash, key.Hash());
        key.Free();
    }

    [Fact]
    public void ALongNameCountsOnlyTheFourBytesEightBeforeItsEnd()
    {
        EnbStringClass a = Key("xxxxabcdefgh"), b = Key("yyyyabcd1234"), c = Key("xxxxabceefgh");
        uint v = 0x64636261;
        Assert.Equal(v + (v >> 5) + (v >> 10) + (v >> 20), a.Hash());
        Assert.Equal(a.Hash(), b.Hash());
        Assert.NotEqual(a.Hash(), c.Hash());
        a.Free();
        b.Free();
        c.Free();
    }

    [Fact]
    public void ANameOfExactlyEightBytesCountsItsFirstFour()
    {
        EnbStringClass a = Key("abcdefgh"), b = Key("abcd1234"), seven = Key("abcdefg");
        uint v = 0x64636261;
        Assert.Equal(v + (v >> 5) + (v >> 10) + (v >> 20), a.Hash());
        Assert.Equal(a.Hash(), b.Hash());
        uint h = 0;
        foreach (byte c in "abcdefg"u8) h = c + h * 38;
        Assert.Equal(h, seven.Hash());
        a.Free();
        b.Free();
        seven.Free();
    }

    [Fact]
    public void TheCaseFoldsTouchTheLettersFromFirstToLastAndNothingBeside()
    {
        var key = Key("@AZ[`az{");
        key.ToUpper();
        Assert.Equal("@AZ[`AZ{"u8, key.Text);
        key.ToLower();
        Assert.Equal("@az[`az{"u8, key.Text);
        key.Free();
    }

    [Fact]
    public void TheHeadOfAChainGoesAndTheRestOfItStays()
    {
        var table = new EnbHashTemplateClass<int>();
        foreach (string s in (string[])["a", "e", "i"]) Add(ref table, s, s[0]);
        var i = Key("i");
        Assert.Equal(2, table.Remove(in i));
        Assert.Equal(-1, table.Remove(in i));
        i.Free();
        Assert.Equal([1, 0], Chain(in table, 1));
        Assert.Equal((0, 1, 2), (Find(in table, "a"), Find(in table, "e"), table.FreeHead));
        table.Destruct();
    }

    [Fact]
    public void EachCountGoesToItsOwnTable()
    {
        var s = new EnbAssetStatistics { CountRequests = true };
        s.CountRequested("r");
        s.CountAnimationRequested("ar");
        s.CountHierarchyRequested("hr");
        s.CountMissing("m");
        s.CountAnimationMissing("am");
        s.CountHierarchyMissing("hm");
        Assert.Equal(["r"], Names(in s.RequestedNames).Keys);
        Assert.Equal(["ar"], Names(in s.AnimationRequestedNames).Keys);
        Assert.Equal(["hr"], Names(in s.HierarchyRequestedNames).Keys);
        Assert.Equal(["m"], Names(in s.MissingNames).Keys);
        Assert.Equal(["am"], Names(in s.AnimationMissingNames).Keys);
        Assert.Equal(["hm"], Names(in s.HierarchyMissingNames).Keys);
    }

    [Fact]
    public void EntriesAreTakenInOrderAndANewOneIsTheHeadOfItsBucket()
    {
        var table = new EnbHashTemplateClass<int>();
        Assert.Equal(-1, Find(in table, "a"));
        // 'a' and 'e' are 0x61 and 0x65: both bucket 1 of 4.
        Add(ref table, "a", 1);
        Add(ref table, "e", 2);
        Add(ref table, "b", 3);
        Assert.Equal((4, 3), (table.Capacity, table.FreeHead));
        Assert.Equal([1, 0], Chain(in table, 1));
        Assert.Equal([2], Chain(in table, 2));
        // The same key once more hides the first.
        Add(ref table, "a", 4);
        Assert.Equal(-1, table.FreeHead);
        Assert.Equal(4, table.Entries[Find(in table, "a")].Value);
        table.Destruct();
    }

    [Fact]
    public void GrowingRenumbersTheEntriesBucketByBucketFromEachChainsHead()
    {
        var table = new EnbHashTemplateClass<int>();
        // Buckets of 4: a, e, i -> 1 (chain i, e, a), b -> 2. Entry 0 is a, 1 e, 2 i, 3 b.
        foreach (string s in (string[])["a", "e", "i", "b"]) Add(ref table, s, s[0]);
        Add(ref table, "c", 'c');
        Assert.Equal((8, 5), (table.Capacity, table.FreeHead));
        Assert.Equal(['i', 'e', 'a', 'b', 'c'], Enumerable.Range(0, 5).Select(i => (char)table.Entries[i].Value));
        // Buckets of 8: i 0x69 and a 0x61 -> 1, a added later; e 0x65 -> 5.
        Assert.Equal([2, 0], Chain(in table, 1));
        Assert.Equal([1], Chain(in table, 5));
        Assert.Equal([6, 7, -1], [table.Entries[5].Next, table.Entries[6].Next, table.Entries[7].Next]);
        table.Destruct();
    }

    [Fact]
    public void ARemovedEntryIsTheNextOneTakenAndAClearedTableKeepsItsSize()
    {
        var table = new EnbHashTemplateClass<int>();
        foreach (string s in (string[])["a", "e", "i"]) Add(ref table, s, s[0]);
        var e = Key("e");
        table.Remove(in e);
        table.Remove(in e);
        e.Free();
        Assert.Equal([2, 0], Chain(in table, 1));
        Assert.Equal((1, 3), (table.FreeHead, table.Entries[1].Next));
        Add(ref table, "b", 9);
        Assert.Equal([1], Chain(in table, 2));
        table.Clear();
        // Bucket 1 (i, a) went first, then bucket 2 (b) in front of it.
        Assert.Equal((1, 2, 0, 3), (table.FreeHead, table.Entries[1].Next, table.Entries[2].Next, table.Entries[0].Next));
        Assert.Equal(-1, Find(in table, "b"));
        Assert.Equal(4, table.Capacity);
        table.Destruct();
    }

    [Fact]
    public void TheCountsOfAThousandNamesTakeNoManagedMemoryAndTheDestructorGivesAllBack()
    {
        var names = new string[1000];
        for (int i = 0; i < names.Length; i++) names[i] = "Name_" + i;
        uint used = Used;
        var statistics = new EnbAssetStatistics { CountRequests = true };
        statistics.CountMissing("warm");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int round = 0; round < 3; round++)
            foreach (string name in names) statistics.CountMissing(name);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(1024, statistics.MissingNames.Capacity);
        var counted = Names(in statistics.MissingNames);
        Assert.Equal(1001, counted.Count);
        Assert.Equal(3, counted["name_999"]);
        statistics.MissingNames.Destruct();
        Assert.Equal(used, Used);
    }

    [Fact]
    public void TheEventTableKeepsItsNamesInCapitals()
    {
        EnbAnimationEventTable.Shutdown();
        try
        {
            EnbAnimationEventTable.LoadText("[tree.Walk]\nx=1,a.wav\n[Other]\nx=1,b.wav\n");
            Assert.Equal("TREE.WALK", Encoding.Latin1.GetString(EnbAnimationEventTable.Lists.Entries[
                EnbAnimationEventTable.Lists.Buckets[Bucket("TREE.WALK")]].Key.Text));
            Assert.Same(EnbAnimationEventTable.AllLists[0], EnbAnimationEventTable.Find("Tree.walk"));
            Assert.Same(EnbAnimationEventTable.AllLists[1], EnbAnimationEventTable.Find("other"));
            uint temporary = EnbStringClass.TemporaryMask;
            EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => EnbAnimationEventTable.Find("Tree.walk"));
            Assert.Equal(temporary, EnbStringClass.TemporaryMask);
        }
        finally
        {
            EnbAnimationEventTable.Shutdown();
        }
        Assert.Null(EnbAnimationEventTable.Find("tree.walk"));
    }

    [Fact]
    public void AnEventValueMayStartWithAnEmptyPart()
    {
        EnbAnimationEventTable.Shutdown();
        try
        {
            EnbAnimationEventTable.LoadText("[a]\nx=,5,b.wav\ny=7,c.wav,2\nz=9\n");
            var events = EnbAnimationEventTable.Find("a")!.Events;
            Assert.Equal(2, events.Count);
            Assert.Equal((0, "5", false), (events[0].Frame, events[0].Name, events[0].LoadOnly));
            Assert.Equal((7, "c.wav", true), (events[1].Frame, events[1].Name, events[1].LoadOnly));
        }
        finally
        {
            EnbAnimationEventTable.Shutdown();
        }
    }

    private static int Bucket(string text)
    {
        var key = Key(text);
        int bucket = (int)(key.Hash() & (uint)(EnbAnimationEventTable.Lists.Capacity - 1));
        key.Free();
        return bucket;
    }
}
