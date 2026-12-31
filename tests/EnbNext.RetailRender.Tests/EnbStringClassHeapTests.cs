using EnbNext.RetailMath;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>StringClass on the retail heap (raw of 009CF040, 009CF3D0, 009CF2D0, 009CF4B0, 0048C500, 0048CA70). The rest of its
/// behaviour is in EnbInterfaceTextPartsTests.</summary>
[Collection(LoadSensitiveCollection.Name)]
public unsafe class EnbStringClassHeapTests
{
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    [Fact]
    public void TheHeaderLiesInFrontOfTheBytesInABlockOfCapacityPlusEight()
    {
        uint before = Used;
        var s = new EnbStringClass();
        Assert.True(s.Ptr == EnbStringClass.Empty);
        s.AssignCString("abc\0"u8);
        Assert.Equal(4, ((int*)s.Ptr)[-2]);
        Assert.Equal(3, ((int*)s.Ptr)[-1]);
        Assert.Equal(0, s.Ptr[3]);
        // The heap's own header: the block with its 4 bytes.
        Assert.Equal(4u + 8 + 4, *(uint*)(s.Ptr - 8 - 4));
        s.Free();
        Assert.True(s.Ptr == EnbStringClass.Empty);
        Assert.Equal(before, Used);
    }

    [Fact]
    public void TheNewBufferIsTakenBeforeTheOldOneIsFreed()
    {
        var s = new EnbStringClass();
        s.AssignCString("0123456\0"u8);
        byte* old = s.Ptr;
        // The same size class: a block freed first would come back.
        s.EnsureCapacity(12);
        Assert.True(s.Ptr != old);
        void* next = EnbRetailHeap.AllocateMemory(8 + 8);
        Assert.True(next == old - 8);
        EnbRetailHeap.FreeMemory(next);
        s.Free();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANewBlockWithoutATextReadsAsEmpty(bool constructor)
    {
        byte* used = (byte*)EnbRetailHeap.AllocateMemory(12 + 8);
        new Span<byte>(used, 20).Fill((byte)'A');
        EnbRetailHeap.FreeMemory(used);
        var s = new EnbStringClass();
        if (constructor) s.SetBufferCapacity(12, false);
        else s.EnsureCapacity(12);
        Assert.True(s.Ptr == used + 8);
        Assert.Equal(0, s.GetLength());
        // Only the first byte: the rest is what the last user left.
        Assert.Equal((byte)'A', s.Ptr[11]);
        s.Free();
    }

    [Fact]
    public void ATemporaryBufferOfExactlyItsSizeIsASlotAndOneByteMoreIsNot()
    {
        var fits = new EnbStringClass(0xF8, true);
        var over = new EnbStringClass(0xF9, true);
        Assert.Equal((0, 0xF8), (fits.TemporarySlot, fits.Capacity));
        Assert.Equal((-1, 0xF9), (over.TemporarySlot, over.Capacity));
        over.Free();
        fits.Free();
        Assert.Equal(0u, EnbStringClass.TemporaryMask);
    }

    [Fact]
    public void GrowingToTheCapacityItHasChangesNothing()
    {
        var s = new EnbStringClass();
        s.AssignCString("hello\0"u8);
        byte* before = s.Ptr;
        s.Grow(6);
        Assert.True(s.Ptr == before);
        // 009CF2D0 leaves the cached length alone then; 009CF3D0 clears it.
        Assert.Equal(5, s.CachedLength);
        s.EnsureCapacity(6);
        Assert.True(s.Ptr == before);
        Assert.Equal(0, s.CachedLength);
        s.Grow(7);
        Assert.True(s.Ptr != before);
        Assert.Equal("hello"u8.ToArray(), s.Text.ToArray());
        s.Free();
    }

    [Fact]
    public void TheTextureReportFreesTheStringsOfEachLine()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureStatisticsMode = 2 };
        for (int i = 0; i < 3; i++)
        {
            var texture = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
            texture.Surface = null;
            texture.Loaded = false;
            texture.Name = "t" + i;
            dx8.RecordTextureStatistics(texture);
        }
        // The first report leaves the report's own string at its size.
        dx8.FinishRendererStatistics();
        uint used = Used;
        for (int i = 0; i < 5; i++) dx8.FinishRendererStatistics();
        Assert.Equal(used, Used);
        dx8.TextureReport.Free();
    }

    private static void Round()
    {
        var a = new EnbStringClass();
        a.AssignCString("name\0"u8);
        EnbStringClass b = default;
        b.ConstructCopy(in a);
        b.AppendCString(" and a longer text\0"u8);
        b.Append(in a);
        a.Assign(in b);
        a.Grow(100);
        a.Append(in b);
        EnbStringClass c = default;
        c.ConstructCString("\0"u8);
        c.Assign(in a);
        var t = new EnbStringClass(0xFF, true);
        var u = new EnbStringClass(0x20, true);
        u.Append(in a);
        t.SetFormatted("line\0"u8);
        if (t.TemporarySlot >= 0 || u.TemporarySlot < 0) throw new InvalidOperationException();
        // A text too long for the slot moves to the heap and gives the slot back.
        for (int i = 0; i < 6; i++) u.Append(in a);
        if (u.TemporarySlot >= 0) throw new InvalidOperationException();
        u.Free();
        t.Free();
        c.Free();
        b.Free();
        a.Free();
    }

    [Fact]
    public void ARoundLeavesTheHeapAsItWasAndTakesNoManagedMemory()
    {
        uint mask = EnbStringClass.TemporaryMask;
        for (int i = 0; i < 100; i++) Round();
        uint used = Used;
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => Round());
        Assert.Equal(used, Used);
        Assert.Equal(mask, EnbStringClass.TemporaryMask);
    }

    [Fact]
    public void AFreedTemporaryBufferIsEmptyAndItsNextUserFindsTheRest()
    {
        Assert.Equal(0u, EnbStringClass.TemporaryMask);
        var s = new EnbStringClass(10, true);
        Assert.Equal(0, s.TemporarySlot);
        s.AssignCString("xyz\0"u8);
        s.Free();
        s = new EnbStringClass(10, true);
        Assert.Equal((byte)0, s.Ptr[0]);
        Assert.Equal((byte)'y', s.Ptr[1]);
        s.Free();
    }

    [Fact]
    public void NoTwoThreadsGetOneTemporarySlot()
    {
        int clashes = 0;
        var threads = new Thread[8];
        for (int k = 0; k < threads.Length; k++)
        {
            byte id = (byte)(k + 1);
            threads[k] = new Thread(() =>
            {
                for (int i = 0; i < 20000; i++)
                {
                    var s = new EnbStringClass(8, true);
                    s.Ptr[0] = id;
                    s.Ptr[1] = id;
                    if ((i & 15) == 0) Thread.Yield();
                    if (s.Ptr[0] != id || s.Ptr[1] != id) Interlocked.Increment(ref clashes);
                    s.Free();
                }
            });
        }
        foreach (var t in threads) t.Start();
        foreach (var t in threads) t.Join();
        Assert.Equal(0, clashes);
        Assert.Equal(0u, EnbStringClass.TemporaryMask);
    }
}
