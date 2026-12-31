using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>Beside EnbPivotBytesTests: what an effect leaves on the retail heap when something of it is not finished. (What an effect makes from its beginning to its end is measured over the installed files.)</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbEffectLifeAllocationTests
{
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static EnbHTreeClass Tree(int count)
    {
        var all = new EnbTestPivot[count];
        for (int i = 0; i < count; i++) all[i] = new() { Name = "BONE" + i, Index = i, Parent = i == 0 ? null : all[(i - 1) / 2] };
        return new EnbHTreeClass().SetPivots(all);
    }

    [Fact]
    public void ABoneThatIsNotThereIsNotRead()
    {
        var tree = Tree(3);
        Assert.Throws<IndexOutOfRangeException>(() => tree.Pivots[3].Visible = 0);
        Assert.Throws<IndexOutOfRangeException>(() => tree.CaptureBone(-1));
        tree.Destroy();
        Assert.Throws<IndexOutOfRangeException>(() => tree.IsBoneCaptured(0));
    }

    /// <summary>A tree on its way through the loader: one that is kept, one whose name is there already, one that is cut off, one without a bone.</summary>
    [Fact]
    public void ATreeThatIsNotKeptLeavesNoBlock()
    {
        byte[] Bone(string name, int parent) => EnbHTreeLoadTests.Pivot(name, parent, 0, 0, 0, 0, 0, 0, 1);
        var assets = new EnbW3DAssetManager();
        assets.Load3DAssetsFromFile(new ByteFile(EnbHTreeLoadTests.TreeChunk(0x30000, "T", Bone("A", -1))));
        uint before = Used;
        for (int i = 0; i < 3; i++)
        {
            assets.Load3DAssetsFromFile(new ByteFile(EnbHTreeLoadTests.TreeChunk(0x30000, "t", Bone("A", -1), Bone("B", 0))));
            assets.Load3DAssetsFromFile(new ByteFile(ByteFile.Container(0x100, [.. ByteFile.Chunk(0x101, EnbHTreeLoadTests.Header(0x30000, "CUT", 2)), .. ByteFile.Chunk(0x102, Bone("A", -1))])));
            assets.Load3DAssetsFromFile(new ByteFile(EnbHTreeLoadTests.TreeChunk(0x30000, "NONE")));
        }
        Assert.Equal((1, before), (assets.HTrees.Count, Used));
        assets.HTrees.FreeAll();
        Assert.Equal(before - 1, Used);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static long Copied(int bones)
    {
        EnbRenderObjClass part = new EnbNullRenderObjClass("a");
        var hlod = new EnbHLodClass("h", [part], 1);
        var tree = Tree(bones);
        hlod.SetHTree(tree);
        tree.Destroy();
        for (int i = 0; i < 50; i++) hlod.Clone().ReleaseRef();
        uint blocks = Used;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++) hlod.Clone().ReleaseRef();
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(blocks, Used);
        hlod.ReleaseRef();
        part.ReleaseRef();
        return made;
    }

    [Fact]
    public void AModelWithManyBonesMakesNoMoreGarbageThanOneWithOne()
    {
        uint before = Used;
        Assert.Equal(Copied(1), Copied(60));
        Assert.Equal(before, Used);
    }

    /// <summary>What the block of a group of lines begins with.</summary>
    [Fact]
    public void AGroupOfLinesBeginsWithItsShader()
    {
        // The blocks that come next hold 0xCD.
        void** blocks = stackalloc void*[4];
        for (int size = 12; size < 0x200; size += 16)
        {
            for (int i = 0; i < 4; i++) blocks[i] = EnbRetailHeap.AllocateMemory((uint)size);
            for (int i = 0; i < 4; i++)
            {
                new Span<byte>(blocks[i], size).Fill(0xCD);
                EnbRetailHeap.FreeMemory(blocks[i]);
            }
        }
        var lines = new EnbLineGroupClass();
        Assert.Equal((EnbPointGroupClass.PresetShaderC010F8, 0, 0f, 0), (lines.Shader, lines.Flags, lines.DefaultU, lines.Mode));
        lines.ScalarDeletingDestructor(1);
    }

    /// <summary>Not in retail: rooms that cannot be finished go again. The model has no mesh for the border of its room, through which retail reads.</summary>
    [Fact]
    public void RoomsThatFailLeaveNoBlock()
    {
        EnbRenderObjClass part = new EnbNullRenderObjClass("a");
        var hlod = new EnbHLodClass("h", [part], 1);
        var tree = Tree(3);
        hlod.SetHTree(tree);
        tree.Destroy();
        void Build() => Assert.Throws<NullReferenceException>(() => EnbInfluenceRoom.BuildRooms(hlod, new EnbAABTreeCullSystem(), (_, _, _) => { }, out _));
        Build();
        uint before = Used;
        for (int i = 0; i < 5; i++) Build();
        Assert.Equal(before, Used);
        hlod.ReleaseRef();
        part.ReleaseRef();
    }
}
