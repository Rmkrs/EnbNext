using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The pool of the poly tasks (raw of 009776F0 and the end of 0097A230). The pool is one for the process; these tests run
/// alone.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbPolyTaskPoolTests
{
    private static int Slabs()
    {
        int n = 0;
        for (var slab = EnbPolyTaskPool.SlabHead; slab is not null; slab = slab.Next) n++;
        return n;
    }

    [Fact]
    public void AnEmptyPoolTakesASlabInFrontOfTheOthersAndGivesItsTasksInOrder()
    {
        var taken = new List<EnbPolyTask>();
        // Whatever is free first.
        while (EnbPolyTaskPool.FreeCount > 0) taken.Add(EnbPolyTaskPool.Take());
        if (EnbPolyTaskPool.SlabHead is null)
            for (int i = 0; i < 0x100; i++) taken.Add(EnbPolyTaskPool.Take());
        var before = EnbPolyTaskPool.SlabHead;
        int capacity = EnbPolyTaskPool.Capacity, slabs = Slabs();
        Assert.Equal(capacity, slabs * 0x100);
        for (int i = 0; i < 0x100; i++)
        {
            taken.Add(EnbPolyTaskPool.Take());
            Assert.Same(EnbPolyTaskPool.SlabHead!.Tasks[i], taken[^1]);
            Assert.Equal(0, taken[^1].Next);
            Assert.Same(taken[^1], EnbPolyTaskPool.At(taken[^1].Number));
            Assert.Equal(0xFF - i, EnbPolyTaskPool.FreeCount);
        }
        Assert.NotNull(before);
        Assert.Same(before, EnbPolyTaskPool.SlabHead!.Next);
        Assert.Equal((capacity + 0x100, slabs + 1), (EnbPolyTaskPool.Capacity, Slabs()));
        foreach (var task in taken) EnbPolyTaskPool.Return(task);
        // The last one given back is the next one taken; no slab goes.
        Assert.Equal((taken.Count, slabs + 1), (EnbPolyTaskPool.FreeCount, Slabs()));
        var next = EnbPolyTaskPool.Take();
        Assert.Same(taken[^1], next);
        EnbPolyTaskPool.Return(next);
    }
}
