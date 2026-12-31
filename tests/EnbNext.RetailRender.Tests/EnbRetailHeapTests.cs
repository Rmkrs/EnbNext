using EnbNext.RetailMath;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The allocator behind AllocateMemory 0041066D / FreeMemory 00412B7A (009DAC40, 009DAE10, 009DAF60, raw) and the form a
/// retail class has on it. Most tests use an allocator of their own, because the process one is shared with every other
/// test.</summary>
public unsafe class EnbRetailHeapTests
{
    private static nint Take(EnbMemoryAllocator* heap, uint bytes) => (nint)heap->Allocate(bytes);

    [Fact]
    public void TheClassIsTotalOverSixteenAndItsBlocksAreOneSixteenLarger()
    {
        // total = n + 4; 11 -> 15 -> class 0 (16 bytes); 12 -> 16 -> class 1 (32 bytes); 28 -> 32 -> class 2 (48).
        foreach (var (bytes, block) in new (uint, int)[] { (0, 16), (11, 16), (12, 32), (27, 32), (28, 48), (0x7FB, 0x800) })
        {
            var heap = EnbMemoryAllocator.Create();
            nint a = Take(heap, bytes), b = Take(heap, bytes);
            Assert.Equal(block, b - a);
            Assert.Equal((uint)block * 2, heap->GetUsedBytes());
        }
    }

    [Theory]
    [InlineData(11u, 511)]     // 0x1FF0 / 16
    [InlineData(12u, 255)]     // 0x1FF0 / 32
    [InlineData(100u, 73)]     // 0x1FF0 / 112
    [InlineData(0x7FBu, 3)]    // 0x1FF0 / 2048
    public void APageGivesItsBlocksInAddressOrderAndTheNextOneIsTakenAfterThem(uint bytes, int blocks)
    {
        var heap = EnbMemoryAllocator.Create();
        nint before = Take(heap, bytes);
        long step = 0;
        for (int i = 1; i < blocks; i++)
        {
            nint at = Take(heap, bytes);
            if (i == 1) step = at - before;
            Assert.Equal(step, at - before);
            before = at;
        }
        Assert.Equal(0x1FF4u, heap->GetHeapSize());
        Take(heap, bytes);
        Assert.Equal(2 * 0x1FF4u, heap->GetHeapSize());
        Assert.Equal((uint)blocks + 1, heap->GetUsedBlocks());
    }

    [Fact]
    public void EveryBlockLiesOnSixteen()
    {
        var heap = EnbMemoryAllocator.Create();
        foreach (uint bytes in new uint[] { 0, 1, 11, 12, 40, 0x7FB, 0x7FC, 0x7FD, 5000, 100001 })
            for (int i = 0; i < 4; i++) Assert.Equal(0, Take(heap, bytes) & 15);
    }

    [Fact]
    public void ATotalOf0x800GoesToTheCRuntimeAndBack()
    {
        var heap = EnbMemoryAllocator.Create();
        void* small = heap->Allocate(0x7FB);
        Assert.Equal(0x1FF4u, heap->GetHeapSize());
        void* large = heap->Allocate(0x7FC);
        Assert.Equal(0x1FF4u + 0x800u, heap->GetHeapSize());
        Assert.Equal(0x800u + 0x800u, heap->GetUsedBytes());
        Assert.Equal(0x800u, ((uint*)large)[-1]);
        new Span<byte>(large, 0x7FC).Fill(0xAB);
        heap->Free(large);
        Assert.Equal(0x1FF4u, heap->GetHeapSize());
        heap->Free(small);
        Assert.Equal(0x1FF4u, heap->GetHeapSize());
        Assert.Equal(0u, heap->GetUsedBlocks());
        Assert.Equal(0u, heap->UsedTotal);
    }

    [Fact]
    public void TheLastFreedBlockOfAClassIsTheNextOneGiven()
    {
        var heap = EnbMemoryAllocator.Create();
        nint a = Take(heap, 20), b = Take(heap, 20), c = Take(heap, 20);
        heap->Free((void*)a);
        heap->Free((void*)c);
        Assert.Equal(c, Take(heap, 27));    // the same class, another size
        Assert.NotEqual(a, Take(heap, 28)); // the next class
        Assert.Equal(a, Take(heap, 12));
        Assert.Equal(c + 32, Take(heap, 20));
        Assert.Equal(b + 32, c);
    }

    [Fact]
    public void ABlockIsNotZeroedAndKeepsWhatItsLastUserLeft()
    {
        var heap = EnbMemoryAllocator.Create();
        byte* a = (byte*)heap->Allocate(27);
        new Span<byte>(a, 27).Fill(0xCD);
        heap->Free(a);
        byte* b = (byte*)heap->Allocate(27);
        Assert.Equal((nint)a, (nint)b);
        // The first 4 bytes held the upper half of the free list's 64-bit link.
        for (int i = 4; i < 27; i++) Assert.Equal(0xCD, b[i]);
    }

    [Fact]
    public void WritingAWholeBlockLeavesItsNeighboursAlone()
    {
        var heap = EnbMemoryAllocator.Create();
        byte* a = (byte*)heap->Allocate(27), b = (byte*)heap->Allocate(27), c = (byte*)heap->Allocate(27);
        new Span<byte>(a, 27).Fill(1);
        new Span<byte>(c, 27).Fill(3);
        new Span<byte>(b, 27).Fill(0xFF);
        Assert.Equal(31u, ((uint*)c)[-1]);
        heap->Free(b);
        Assert.Equal(new Span<byte>(a, 27).ToArray(), Enumerable.Repeat((byte)1, 27));
        Assert.Equal(new Span<byte>(c, 27).ToArray(), Enumerable.Repeat((byte)3, 27));
    }

    [Fact]
    public void TheCountersAreRetailsWithASmallBlockTwiceInTheFrameBytes()
    {
        var heap = EnbMemoryAllocator.Create();
        void* small = heap->Allocate(20);
        Assert.Equal((24u, 48u, 1u), (heap->UsedTotal, heap->FrameBytes, heap->FrameBlocks));
        void* large = heap->Allocate(0x1000);
        Assert.Equal((24u + 0x1004u, 48u + 0x1004u, 2u), (heap->UsedTotal, heap->FrameBytes, heap->FrameBlocks));
        heap->ResetFrameCounters();
        Assert.Equal((48u + 0x1004u, 2u, 0u, 0u), (heap->LastFrameBytes, heap->LastFrameBlocks, heap->FrameBytes, heap->FrameBlocks));
        heap->Free(small);
        heap->Free(large);
        Assert.Equal((0u, 0u), (heap->UsedTotal, heap->FrameBytes));
    }

    [Fact]
    public void FreeOfNullDoesNothing()
    {
        var heap = EnbMemoryAllocator.Create();
        heap->Free(null);
        Assert.Equal((0u, 0u), (heap->UsedTotal, heap->GetUsedBlocks()));
        EnbRetailHeap.FreeMemory(null);
        EnbHeapRefCountClass.DeleteThis(null);
    }

    [Fact]
    public void TheTotalWrapsAsRetailsDoes()
    {
        // n + 4 is not tested: 0xFFFFFFFC asks for a total of 0 and gets a block of class 0.
        var heap = EnbMemoryAllocator.Create();
        void* p = heap->Allocate(0xFFFFFFFC);
        Assert.True(p != null);
        Assert.Equal(0u, ((uint*)p)[-1]);
        Assert.Equal(16u, heap->GetUsedBytes());
    }

    [Fact]
    public void ThreadsNeverGetTheSameBlock()
    {
        // All threads start together and use one size class. Each marks its blocks and looks again before it frees them.
        // Many rounds, because a thread that finds a lock taken sleeps 1 ms and the others run alone meanwhile.
        const int Threads = 4, Rounds = 400000, Held = 4;
        var heap = (nint)EnbMemoryAllocator.Create();
        using var start = new Barrier(Threads);
        int wrong = 0;
        var threads = new Thread[Threads];
        for (int t = 0; t < Threads; t++)
        {
            int mark = (t + 1) << 24;
            threads[t] = new Thread(() =>
            {
                var h = (EnbMemoryAllocator*)heap;
                nint* mine = stackalloc nint[Held];
                start.SignalAndWait();
                try
                {
                    for (int round = 0; round < Rounds && Volatile.Read(ref wrong) == 0; round++)
                    {
                        for (int i = 0; i < Held; i++)
                        {
                            mine[i] = (nint)h->Allocate(24);
                            Volatile.Write(ref ((int*)mine[i])[5], mark + round * Held + i);
                        }
                        for (int i = 0; i < Held; i++)
                        {
                            if (Volatile.Read(ref ((int*)mine[i])[5]) != mark + round * Held + i) Interlocked.Increment(ref wrong);
                            h->Free((void*)mine[i]);
                        }
                    }
                }
                catch (NullReferenceException) { Interlocked.Increment(ref wrong); }   // a list another thread cut
            });
        }
        foreach (var t in threads) t.Start();
        foreach (var t in threads) t.Join();
        Assert.Equal(0, wrong);
        Assert.Equal(0u, ((EnbMemoryAllocator*)heap)->GetUsedBlocks());
        Assert.Equal(0u, ((EnbMemoryAllocator*)heap)->GetUsedBytes());
        Assert.Equal(0u, ((EnbMemoryAllocator*)heap)->UsedTotal);
    }

    // ---- The object model: a class with its own table and RefCountClass as a second base. ----

    private struct SampleVt
    {
        public delegate*<Sample*, byte, void*> ScalarDeletingDestructor;
        public delegate*<Sample*, int, int> Add;
    }

    private struct Sample
    {
        public SampleVt* Vt;
        public int Total;
        public EnbHeapRefCountClass Counted;

        public static readonly SampleVt* Table = MakeTable(&AddBase);
        public static readonly EnbHeapRefCountClassVt* CountedTable = MakeCountedTable();

        public static SampleVt* MakeTable(delegate*<Sample*, int, int> add)
        {
            var t = EnbRetailHeap.StaticTable<SampleVt>(typeof(Sample));
            t->ScalarDeletingDestructor = &Delete;
            t->Add = add;
            return t;
        }

        private static EnbHeapRefCountClassVt* MakeCountedTable()
        {
            var t = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(Sample));
            t->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
            t->ScalarDeletingDestructor = &DeleteFromCounted;
            return t;
        }

        public static Sample* Construct(Sample* self)
        {
            self->Counted.RefCount = 1;
            self->Counted.Vt = CountedTable;
            self->Vt = Table;
            self->Total = 0;
            return self;
        }

        private static int AddBase(Sample* self, int n) => self->Total += n;

        [ThreadStatic] public static int Destructed;

        private static void* Delete(Sample* self, byte flags)
        {
            Destructed++;
            if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
            return self;
        }

        // Where the second base starts. (&((Sample*)null)->Counted throws in .NET, so a real one is measured.)
        private static readonly nint s_countedOffset = CountedOffset();
        private static nint CountedOffset()
        {
            Sample s = default;
            return (nint)((byte*)&s.Counted - (byte*)&s);
        }

        // The compiler's adjustor thunk: the object starts before its second base.
        private static void* DeleteFromCounted(EnbHeapRefCountClass* counted, byte flags)
        {
            Sample* self = (Sample*)((byte*)counted - s_countedOffset);
            return self->Vt->ScalarDeletingDestructor(self, flags);
        }
    }

    private static class Doubled
    {
        public static readonly SampleVt* Table = Sample.MakeTable(&Add);
        private static int Add(Sample* self, int n) => self->Total += 2 * n;
    }

    [Fact]
    public void ACallGoesThroughTheObjectsOwnTable()
    {
        Sample* a = Sample.Construct(EnbRetailHeap.AllocateMemory<Sample>());
        Sample* b = Sample.Construct(EnbRetailHeap.AllocateMemory<Sample>());
        b->Vt = Doubled.Table;    // as a derived constructor writes its own table last
        Assert.Equal((3, 6), (a->Vt->Add(a, 3), b->Vt->Add(b, 3)));
        Assert.True(Sample.Table == a->Vt && a->Vt != b->Vt);
        EnbHeapRefCountClass.ReleaseRef(&a->Counted);
        EnbHeapRefCountClass.ReleaseRef(&b->Counted);
    }

    [Fact]
    public void TheLastReleaseDestructsOnceThroughTheSecondBase()
    {
        int before = Sample.Destructed;
        Sample* a = Sample.Construct(EnbRetailHeap.AllocateMemory<Sample>());
        EnbHeapRefCountClass.AddRef(&a->Counted);
        EnbHeapRefCountClass.ReleaseRef(&a->Counted);
        Assert.Equal((before, 1), (Sample.Destructed, a->Counted.RefCount));
        EnbHeapRefCountClass.ReleaseRef(&a->Counted);
        Assert.Equal(before + 1, Sample.Destructed);
    }

    private static int Round(int n)
    {
        int sum = 0;
        for (int i = 0; i < n; i++)
        {
            Sample* a = Sample.Construct(EnbRetailHeap.AllocateMemory<Sample>());
            void* large = EnbRetailHeap.AllocateMemory(5000);
            EnbHeapRefCountClass.AddRef(&a->Counted);
            sum += a->Vt->Add(a, i);
            EnbHeapRefCountClass.ReleaseRef(&a->Counted);
            EnbHeapRefCountClass.ReleaseRef(&a->Counted);
            EnbRetailHeap.FreeMemory(large);
        }
        return sum;
    }

    [Fact]
    public void MakeCallAndFreeAllocateNothingOnTheGcHeap()
    {
        Round(3);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int sum = Round(1000);
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0, after - before);
        Assert.Equal(499500, sum);
    }
}
