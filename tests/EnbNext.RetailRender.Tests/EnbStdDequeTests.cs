using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The MSVC 6 std::deque of the land's level spread 0046AA40.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed unsafe class EnbStdDequeTests
{
    [Fact]
    public void TheFirstElementLiesInTheMiddleOfItsBlock()
    {
        EnbHeapStdDeque<(int X, int Y)> d = default;
        Assert.Equal(512, EnbHeapStdDeque<(int X, int Y)>.BlockSize);
        d.PushBack((3, 4));
        Assert.Equal((256, 1, 2), ((int)(d.Begin.Next - d.Begin.First), (int)(d.End.Next - d.Begin.Next), d.MapSize));
        Assert.Equal((3, 4), d.Front);
        d.PopFront();
        Assert.Equal(0, d.Count);
        Assert.True(d.Begin.Map == null && d.End.Next == null);
        // It starts anew after that.
        d.PushBack((5, 6));
        Assert.Equal((5, 6), d.Front);
        d.Destruct();
    }

    [Fact]
    public void ElementsComeOutInOrderAcrossBlocksAndMaps()
    {
        EnbHeapStdDeque<(int X, int Y)> d = default;
        int pushed = 0, popped = 0;
        for (int round = 0; round < 60; round++)
        {
            for (int i = 0; i < 170; i++) { d.PushBack((pushed, -pushed)); pushed++; }
            for (int i = 0; i < 90; i++) { Assert.Equal((popped, -popped), d.Front); popped++; d.PopFront(); }
            Assert.Equal(pushed - popped, d.Count);
        }
        while (d.Count != 0) { Assert.Equal((popped, -popped), d.Front); popped++; d.PopFront(); }
        Assert.Equal(pushed, popped);
    }

    [Fact]
    public void TheMapDoublesTheSlotsInUse()
    {
        EnbHeapStdDeque<(int X, int Y)> d = default;
        var sizes = new List<int>();
        // The element that fills a block takes the next one: 256 for the first (it starts in the middle), then 512 each.
        for (int i = 0; i < 256 + 512 * 5; i++)
        {
            d.PushBack((i, 0));
            if (i == 0 || (i + 1 - 256) % 512 == 0 && i >= 255) sizes.Add(d.MapSize);
        }
        Assert.Equal([2, 2, 4, 6, 6, 10, 10], sizes);
        Assert.Equal(0, (int)(d.End.Next - d.End.First));
        Assert.Equal(2, (int)(d.Begin.Map - d.Map));
        d.PushBack((-1, 0));
        d.Destruct();
        Assert.Equal(0, d.Count);
    }

    [Theory]
    [InlineData(1, 0u)]
    [InlineData(255, 0u)]
    [InlineData(1500, 0u)]
    // The last element fills its block: the next block was taken already, and nothing frees it (its 0x1000 bytes and the heap's 4).
    [InlineData(256, 0x1004u)]
    public void AnEmptiedDequeGivesItsBlocksAndItsMapBack(int count, uint left)
    {
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        EnbHeapStdDeque<(int X, int Y)> d = default;
        for (int i = 0; i < count; i++) d.PushBack((i, 0));
        void* ahead = d.End.First;
        for (int i = 0; i < count; i++) d.PopFront();
        Assert.Equal(used + left, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        if (left != 0) EnbRetailHeap.FreeMemory(ahead);
    }

    [Fact]
    public void ARoundTakesNothingFromTheGcHeap()
    {
        static void Rounds()
        {
            for (int r = 0; r < 1000; r++)
            {
                EnbHeapStdDeque<(int X, int Y)> d = default;
                for (int i = 0; i < 300; i++) d.PushBack((i, r));
                d.Destruct();
            }
        }
        Rounds();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Rounds();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
