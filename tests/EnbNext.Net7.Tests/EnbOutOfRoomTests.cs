using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The system has no memory while something gets a new block for an old one. The exception comes through, nothing points at the old block any more, and the heap goes on working.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed class EnbOutOfRoomTests : IDisposable
{
    private const int Many = 5000;      // more than a page has: such a block is the system's own
    private readonly List<nint> _taken = [];

    private sealed class Gadget() : EnbGadget(0);

    public unsafe void Dispose()
    {
        EnbMemoryAllocator.s_outOfRoom = false;
        foreach (nint block in _taken) EnbRetailHeap.FreeMemory((void*)block);
    }

    private static void Without(Action what)
    {
        EnbMemoryAllocator.s_outOfRoom = true;
        try { Assert.Throws<OutOfMemoryException>(what); }
        finally { EnbMemoryAllocator.s_outOfRoom = false; }
    }

    private static unsafe (uint, uint, uint) Used()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->UsedTotal, heap->GetUsedBytes(), heap->GetUsedBlocks());
    }

    private static unsafe nint Block(uint size) => (nint)EnbRetailHeap.AllocateMemory(size);

    // All free blocks of that size, until the system would have to give a page.
    private void TakeAll(uint size) => Without(() => { while (true) _taken.Add(Block(size)); });

    private static unsafe void Text(ref EnbHeapString to, string text)
    {
        fixed (byte* p = Encoding.ASCII.GetBytes(text + "\0")) to.Construct(p);
    }

    // On another thread, which does not hold the process when it waits for good.
    private static bool EndsInTime(Action what)
    {
        var other = new Thread(() => what()) { IsBackground = true };
        other.Start();
        return other.Join(10000);
    }

    // The pool finds no memory for a block of nodes: the next one who asks, on another thread, gets one all the same. The lock is let go by hand if it was kept, so that this ends red and the others go on.
    private static unsafe void TheNextGetsOne(Type pool)
    {
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var allocate = pool.GetMethod("Allocate", Any)!;
        var free = pool.GetMethod("Free", Any)!;
        var held = pool.GetField("s_lock", Any)!;
        object?[] arguments = [.. allocate.GetParameters().Select(p => Activator.CreateInstance(p.ParameterType))];
        List<object> taken = [];
        bool room = true;
        try
        {
            EnbMemoryAllocator.s_outOfRoom = true;
            try { while (taken.Count < 100000) taken.Add(allocate.Invoke(null, arguments)!); }
            catch (System.Reflection.TargetInvocationException e) when (e.InnerException is OutOfMemoryException) { room = false; }
            finally { EnbMemoryAllocator.s_outOfRoom = false; }
            Assert.False(room);
            Assert.True(EndsInTime(() => taken.Add(allocate.Invoke(null, arguments)!)));
            Assert.Equal(taken.Count, taken.Select(x => (nint)System.Reflection.Pointer.Unbox(x)).Distinct().Count());
        }
        finally
        {
            held.SetValue(null, Convert.ChangeType(0, held.FieldType));
            foreach (object node in taken) free.Invoke(null, [node]);
        }
    }

    [Fact]
    public void TheNodesOfTheLists() => TheNextGetsOne(typeof(EnbHeapMultiListNodePool));

    [Fact]
    public void ThePointsOfARoute() => TheNextGetsOne(typeof(EnbNavigationRoute).GetNestedType("NodePool", System.Reflection.BindingFlags.NonPublic)!);

    // The client's end of a line: 0 what comes in, 1 what goes out, 2 and 3 the reading of each, which makes its list smaller and goes well without memory.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public unsafe void ALine(int way)
    {
        const int Piece = 0x400;
        var line = EnbNext.Net7.Retail.EnbClientLine.Create(0);
        byte* piece = stackalloc byte[Piece];
        new Span<byte>(piece, Piece).Clear();
        nint at = (nint)piece;
        void Go(int kind)
        {
            byte* bytes = (byte*)at;
            if (kind == 0) line->Append(bytes, Piece);
            else if (kind == 1) line->Write(bytes, Piece);
            else if (kind == 2) line->Read(bytes, Piece);
            else line->TakeWritten(bytes, Piece);
        }

        if (way > 1)
        {
            for (int i = 0; i < 60; i++) Go(way - 2);
            for (uint size = 8 * 10; size <= 8 * 100; size += 8) TakeAll(size);
        }

        if (way < 2) Without(() => { for (int i = 0; i < 100000; i++) Go(way); });
        else
        {
            EnbMemoryAllocator.s_outOfRoom = true;
            try { for (int i = 0; i < 60; i++) Go(way); }
            finally { EnbMemoryAllocator.s_outOfRoom = false; }
        }

        Assert.True(EndsInTime(() => Go(way)));      // else it is left as it is: somebody waits for its lock
        EnbNext.Net7.Retail.EnbClientLine.Release(line);
        EnbNext.Net7.Retail.EnbClientLine.Release(line);
    }

    /// <summary>The queue of bytes of a line (EnbByteChunkQueue) without memory half way through a frame: the frame is not in it, and the ones before come out as they went in.</summary>
    [Fact]
    public unsafe void AFrameIsInTheQueueOrNot()
    {
        const int Piece = 0x400, Frame = 3 * Piece + 100;
        byte[] frame = new byte[Frame], back = new byte[Frame];
        void Write(int number) { for (int i = 0; i < Frame; i++) frame[i] = (byte)(i * 7 + number + 1); }
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbNext.Net7.Retail.EnbByteChunkQueue queue = default;
        queue.Construct();
        int written = 0, read = 0, refused = 0;
        bool Append()
        {
            Write(written);
            int before = queue.ByteCount;
            EnbMemoryAllocator.s_outOfRoom = true;
            try { fixed (byte* p = frame) queue.Append(p, Frame); }
            catch (OutOfMemoryException)
            {
                refused++;
                Assert.Equal(before, queue.ByteCount);
                return false;
            }
            finally { EnbMemoryAllocator.s_outOfRoom = false; }
            Assert.Equal(before + Frame, queue.ByteCount);
            written++;
            return true;
        }

        void Read()
        {
            EnbMemoryAllocator.s_outOfRoom = true;
            try { fixed (byte* p = back) Assert.Equal(Frame, queue.Consume(p, Frame)); }
            finally { EnbMemoryAllocator.s_outOfRoom = false; }
            Write(read++);
            Assert.Equal(frame, back);
        }

        while (Append()) Assert.True(written < 100000);
        // A few chunks are at hand again, but not enough for a whole frame each time: it ends at another place in it.
        for (int round = 0; round < 40; round++)
        {
            Read();
            while (Append()) { }
        }

        Assert.InRange(refused, 41, 1000);
        while (read < written) Read();
        Assert.Equal(0, queue.ByteCount);
        queue.Destruct();
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    // There is a chunk, but no memory for the list it goes into.
    [Fact]
    public unsafe void AChunkWithoutAList()
    {
        void** free = stackalloc void*[8];
        foreach (uint size in new uint[] { 0x10, 0x400 })
        {
            for (int i = 0; i < 8; i++) free[i] = EnbRetailHeap.AllocateMemory(size);
            for (int i = 0; i < 8; i++) EnbRetailHeap.FreeMemory(free[i]);
        }

        TakeAll(8 * 10);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbNext.Net7.Retail.EnbByteChunkQueue queue = default;
        queue.Construct();
        byte* bytes = stackalloc byte[4];
        for (int i = 0; i < 4; i++) bytes[i] = 7;
        EnbMemoryAllocator.s_outOfRoom = true;
        bool refused = false;
        try { queue.Append(bytes, 4); }
        catch (OutOfMemoryException) { refused = true; }
        finally { EnbMemoryAllocator.s_outOfRoom = false; }
        Assert.Equal((true, 0, blocks), (refused, queue.ByteCount, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));
        Assert.Equal(4, queue.Append(bytes, 4));
        queue.Destruct();
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    // The switch is off, on every thread, and in src there is nothing but the field and the question of each of the two heaps.
    [Fact]
    public async Task OnlyTheTestsSetTheSwitch()
    {
        Assert.False(EnbMemoryAllocator.s_outOfRoom);
        Assert.False(await Task.Run(() => EnbMemoryAllocator.s_outOfRoom));
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        string own = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
        string[] lines = [.. Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories).Where(p => !p.Contains(own, StringComparison.Ordinal))
            .SelectMany(File.ReadLines).Where(static l => l.Contains("s_outOfRoom", StringComparison.Ordinal)).Select(static l => l.Trim())];
        Assert.Equal(3, lines.Length);
        Assert.Contains("if (EnbMemoryAllocator.s_outOfRoom) throw new OutOfMemoryException();", lines); // the heap of the runtime (EnbRuntimeHeap)
        Assert.Contains("[ThreadStatic] internal static bool s_outOfRoom;", lines);
        Assert.Contains("if (s_outOfRoom) throw new OutOfMemoryException();", lines);
    }

    [Theory]
    [InlineData(100u)]
    [InlineData(Many)]
    public async Task TheHeapGoesOn(uint size)
    {
        if (size < Many) TakeAll(size);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        var used = Used();
        for (int i = 0; i < 3; i++) Without(() => Block(size));
        Assert.Equal(used, Used());
        // The lock of that class is free: in a thread of its own, so that a test that fails ends.
        _taken.Add(await Task.Run(() => Block(size)).WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public unsafe void AVectorThatIsAssigned()
    {
        EnbHeapVector<int> to = default, from = default;
        to.Append(7);
        for (int i = 0; i < Many; i++) from.Append(i);
        Without(() => { EnbHeapVector<int> t = to, f = from; try { t.Assign(&f); } finally { to = t; } });
        Assert.True(to.First == null && to.Last == null && to.End == null);
        var again = from;
        to.Assign(&again);
        Assert.Equal(Many, to.Count);
        to.Destruct();
        from.Destruct();
    }

    [Fact]
    public unsafe void TheSourcesOfABuff()
    {
        EnbBuffState to = default, from = default;
        to.Construct();
        from.Construct();
        EnbBuffSource source = default;
        Text(ref source.Name00, "somebody");
        Text(ref source.Amount10, "5");
        to.Add(in source);
        for (int i = 0; i < 100; i++) from.Add(in source);
        Without(() => { var t = to; try { t.Assign(in from); } finally { to = t; } });
        Assert.True(to.Sources20.First == null && to.Sources20.Last == null && to.Sources20.End == null);
        to.Assign(in from);
        Assert.Equal(100, to.Sources20.Count);
        to.Destruct();
        from.Destruct();
        EnbBuffSource.Free(&source);
    }

    [Fact]
    public unsafe void TheNameOfAGadget()
    {
        var gadget = new Gadget();
        gadget.SetName("a"u8);
        Assert.True(gadget.Name24 != null);
        TakeAll(0x22);          // "0123456789012345678901234567890_0"
        Without(() => gadget.SetName("0123456789012345678901234567890"u8));
        Assert.True(gadget.Name24 == null);
        gadget.SetName("b"u8);
        Assert.True(gadget.Name24 != null);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public unsafe void TheNameOfAnIni()
    {
        var ini = new EnbIniClass();
        var set = typeof(EnbIniClass).GetMethod("SetName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, [typeof(string)])!;
        set.Invoke(ini, ["before.ini"]);
        Assert.Equal("before.ini"u8, ini.Name);
        EnbMemoryAllocator.s_outOfRoom = true;
        try { Assert.IsType<OutOfMemoryException>(Assert.Throws<System.Reflection.TargetInvocationException>(() => set.Invoke(ini, [new string('n', Many)])).InnerException); }
        finally { EnbMemoryAllocator.s_outOfRoom = false; }
        Assert.True(ini.Name.IsEmpty);
        ini.Dispose();
    }

    [Fact]
    public unsafe void ATextOfAnItem()
    {
        var item = EnbItemInfo.Create();
        int field = Enumerable.Range(0, EnbItemInfo.FieldCount).First(i => EnbItemInfo.FieldTypes[i] == EnbItemInfo.Text);
        EnbItemInfo.ApplyDelta(item, Encoding.ASCII.GetBytes($"{field}:before"));
        Assert.True(EnbItemInfo.FindText(item, field) != null);
        byte[] longer = Encoding.ASCII.GetBytes($"{field}:{new string('n', Many)}");
        Without(() => EnbItemInfo.ApplyDelta(item, longer));
        Assert.True(EnbItemInfo.FindText(item, field) == null);
        EnbItemInfo.ApplyDelta(item, longer);
        Assert.True(EnbItemInfo.FindText(item, field) != null);
        EnbHeapRefCountClass.ReleaseRef(&item->Counted);
    }

    [Fact]
    public unsafe void TheFileOfTheSplines()
    {
        var splines = EnbSplineDatabase.New();
        splines->FileName = (byte*)EnbRetailHeap.AllocateMemory(8);
        Without(() => splines->LoadFile(null!, Encoding.ASCII.GetBytes(new string('n', Many))));
        Assert.True(splines->FileName == null);
        EnbSplineDatabase.Delete(splines);
    }

    private static unsafe EnbSpatialKey* NoKey(EnbSpatialKey* key) => throw new OutOfMemoryException();

    // A new key takes the block that was just freed, so the system is not asked: here the making itself fails. The step after it read the freed key, which ended the process.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public unsafe void TheKeysOfAPlaceInSpace(bool ahead)
    {
        var data = new EnbAdvancedPositionalData { Time = 1000, Orientation = System.Numerics.Quaternion.Identity };
        var state = EnbKeyframedSpatialState.New(&data);
        var self = (EnbKeyframedSpatialState*)state;
        void At(uint time)
        {
            System.Numerics.Vector3 position;
            state->Vt->Sample(state, time, &position, null, null, null, null, ahead);
        }
        At(1050);
        var key = ahead ? self->CurrentAhead : self->Current;
        Assert.True((ahead ? self->NextAhead : self->Next) != null);
        var whole = key->Vt;
        var broken = *whole;
        broken.Clone = &NoKey;
        key->Vt = &broken;
        for (int i = 0; i < 3; i++)     // the frames after it come to the same place
        {
            Assert.Throws<OutOfMemoryException>(() => At(1250));
            Assert.True((ahead ? self->NextAhead : self->Next) == null);
        }
        key->Vt = whole;
        At(1250);
        Assert.Equal(1300u, (ahead ? self->NextAhead : self->Next)->Time);
        if (ahead)
        {
            // Back in time: the key ahead is made anew of the current one.
            whole = self->Current->Vt;
            self->Current->Vt = &broken;
            for (int i = 0; i < 3; i++)
            {
                Assert.Throws<OutOfMemoryException>(() => At(1050));
                Assert.True(self->CurrentAhead == null);
            }
            self->Current->Vt = whole;
            At(1050);
            Assert.Equal(1000u, self->CurrentAhead->Time);
        }
        EnbSpatialState.Delete(state);
    }

    // Without an update to read the new state cannot be made; the old one is gone by then. Nothing points at it, and the next update gives a new one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public unsafe void ThePlaceOfAShip(bool own)
    {
        var data = new EnbAdvancedPositionalData { Time = 1000, Orientation = System.Numerics.Quaternion.Identity };
        var state = own ? EnbLocalPlayerPositionState.New(1000, &data) : EnbShipPositionState.New(1000, &data);
        var ship = (EnbShipPositionState*)state;
        ship->Vt->Replace(ship, 1000, &data, 0);
        Assert.True(ship->Owned.State != null && (!own || ((EnbLocalPlayerPositionState*)state)->Newest == ship->Owned.State));
        Assert.Throws<NullReferenceException>(() => ship->Vt->Replace(ship, 1000, null, 0));
        Assert.True(ship->Owned.State == null && (!own || ((EnbLocalPlayerPositionState*)state)->Newest == null));
        ship->Vt->Replace(ship, 1000, &data, 0);
        Assert.True(ship->Owned.State != null && (!own || ((EnbLocalPlayerPositionState*)state)->Newest == ship->Owned.State));
        EnbPositionState.Delete(state);
    }

    [Fact]
    public unsafe void ThePlaceOfAPlanet()
    {
        EnbPlanetPositionalData data = default;
        var state = EnbPlanetPositionState.New(&data, 0);
        var planet = (EnbPlanetPositionState*)state;
        Assert.True(planet->Owned.State != null);
        Assert.Throws<NullReferenceException>(() => EnbPlanetPositionState.Update(state, null));
        Assert.True(planet->Owned.State == null);
        EnbPlanetPositionState.Update(state, &data);
        Assert.True(planet->Owned.State != null);
        EnbPositionState.Delete(state);
    }

    [Fact]
    public unsafe void TheModelOfAnElement()
    {
        var element = new EnbInterfaceElementRenderObj(2, 4);
        var old = element.Model;
        Without(() => element.Rebuild(Many, Many));
        Assert.False(element.Model.IsNull);
        Assert.True(old.Equals(element.Model));
        element.SetStaticSortLevel(3);          // these two read the model
        Assert.Equal(0, element.GetNumPolys());
        element.Rebuild(Many, Many);
        Assert.False(old.Equals(element.Model));
        element.ReleaseRef();
    }

    [Fact]
    public unsafe void TheChannelOfAMorph()
    {
        var morph = new EnbHMorphAnimClass();
        morph.MakePivotChannel(4);
        Without(() => morph.MakePivotChannel(Many));
        Assert.True(morph.PivotChannel == null);
        Assert.Equal(4, morph.PivotCount);
        morph.MakePivotChannel(6);
        Assert.Equal(6, morph.PivotCount);
        morph.ReleaseRef();
    }
}
