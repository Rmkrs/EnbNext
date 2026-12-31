using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The arrays a draw works in are retail's static vectors on the retail heap. They grow when a draw needs more than any before,
/// and nothing is made for the next one. The tests run alone, so the heap's counts are theirs.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbDrawArrayAllocationTests
{
    private static (uint Used, uint Blocks) Held()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->UsedTotal, heap->GetUsedBlocks());
    }

    private static uint Asked => EnbRetailHeap.GetGlobalMemoryAllocator()->FrameBlocks;

    /// <summary>0047E770 and the uninitialised grow.</summary>
    [Fact]
    public void A_scratch_grows_with_or_without_what_it_holds_and_never_shrinks_by_itself()
    {
        var before = Held();
        var kept = new EnbHeapSimpleVec<int>();
        kept.Resize(3);
        for (int i = 0; i < 3; i++) kept[i] = i + 1;
        kept.Resize(5);
        Assert.Equal((5, 1, 2, 3), (kept.Size, kept[0], kept[1], kept[2]));
        kept.Resize(2);
        Assert.Equal([1, 2], kept.Span.ToArray());
        int* block = kept.Data;
        kept.Resize(2);
        kept.UninitialisedGrow(2);
        kept.UninitialisedGrow(-1);
        Assert.True(block == kept.Data);
        kept.UninitialisedGrow(40);
        Assert.Equal(40, kept.Size);
        Assert.Throws<IndexOutOfRangeException>(() => { _ = kept[40]; });
        kept.Resize(0);
        Assert.Equal((0, true), (kept.Size, kept.Data == null));
        kept.Resize(1);
        kept.Free();
        kept.Free();
        Assert.Equal(before, Held());
    }

    private static EnbSphereClass At(float z) => new() { Center = new Vector3(0, 0, z), Radius = 1 };

    private static (EnbDX8Wrapper Dx8, EnbVertexBufferClass Vertices, EnbIndexBufferClass Indices) Triangles(int triangles)
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var vb = EnbVertexBufferClass.CreateSorting((ushort)(triangles * 3));
        var ib = EnbIndexBufferClass.CreateSorting((ushort)(triangles * 3));
        for (int v = 0; v < triangles * 3; v++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(vb.SystemVertices!.AsSpan(v * 0x2C + 8), v * 7 % 5);
            ib.SystemIndices![v] = (ushort)v;
        }
        return (dx8, vb, ib);
    }

    /// <summary>00983410 with its five arrays, and 00984820, which the end of the device calls.</summary>
    [Fact]
    public void The_sorted_batch_keeps_its_arrays_and_the_end_of_the_device_frees_them()
    {
        var (dx8, vb, ib) = Triangles(60);
        var material = new EnbVertexMaterialClass();
        var renderer = new EnbSortingRenderer();
        // The flush lets go of what the wrapper has set, so each round sets it.
        void Insert(int triangles)
        {
            dx8.SetVertexBuffer(vb, 0);
            dx8.SetIndexBuffer(ib, 0);
            dx8.SetCachedMaterial(material);
            for (int i = 0; i < triangles; i += 2) renderer.InsertTriangles(dx8, true, At(i), (ushort)(i * 3), 2, (ushort)(i * 3), 6);
        }
        void Draw(int triangles)
        {
            Insert(triangles);
            renderer.Flush(dx8);
        }
        Draw(20); // the dynamic buffers and the nodes are there after it
        renderer.TriangleNodes.Free();
        renderer.TriangleDepths.Free();
        renderer.TriangleIndices.Free();
        renderer.VertexDepths.Free();
        renderer.TriangleRecords.Free();
        var before = Held();
        Draw(20);
        Assert.Equal((20, 20, 60, 6, 20), (renderer.TriangleNodes.Size, renderer.TriangleDepths.Size, renderer.TriangleIndices.Size, renderer.VertexDepths.Size, renderer.TriangleRecords.Size));
        Assert.Equal(before.Blocks + 5, Held().Blocks);
        var (nodes, records) = ((nint)renderer.TriangleNodes.Data, (nint)renderer.TriangleRecords.Data);
        uint asked = Asked;
        for (int i = 0; i < 100; i++) Draw(i % 10 * 2 + 2);
        Assert.Equal((nodes, records, asked), ((nint)renderer.TriangleNodes.Data, (nint)renderer.TriangleRecords.Data, Asked));
        Draw(40);
        Assert.Equal((40, before.Blocks + 5), (renderer.TriangleRecords.Size, Held().Blocks));

        // Nodes of both lists, one of them with a reference to everything a state holds.
        dx8.SetCachedMaterial(material);
        int refs = material.RefCount;
        Insert(2);
        var node = renderer.List.Head!;
        var texture = TestTextures.Make();
        texture.AddRef();
        node.State.Textures[7] = texture; // past the stages of the card: 00983300 would leave it
        Assert.Equal(refs + 1, material.RefCount);
        var (vertices, indices) = (vb.RefCount, ib.RefCount);
        Assert.NotNull(renderer.FreeList.Head);
        renderer.Shutdown();
        Assert.Equal((null, null, null, null), (renderer.List.Head, renderer.List.Tail, renderer.FreeList.Head, renderer.FreeList.Tail));
        Assert.Equal((refs, 1, vertices - 1, indices - 1), (material.RefCount, texture.RefCount, vb.RefCount, ib.RefCount));
        Assert.Equal(before, Held());
        // The next device begins with nothing.
        Draw(2);
        Assert.Equal(2, renderer.TriangleNodes.Size);
        renderer.Shutdown();
        Assert.Equal(before, Held());
    }

    /// <summary>The growth 00954960 has for what it gathers through a table: to twice the need, with the old entries.</summary>
    [Fact]
    public void A_static_array_grows_to_twice_the_need()
    {
        var before = Held();
        var array = new EnbPointGroupClass.StaticArray<float>();
        array.Grow(3, 2);
        Assert.Equal((6, 12), (array.Capacity, array.Data.Length));
        array.Data[11] = 4f;
        uint asked = Asked;
        array.Grow(6, 2);
        Assert.Equal(asked, Asked);
        array.Grow(7, 2);
        Assert.Equal((14, 28, 4f), (array.Capacity, array.Data.Length, array.Data[11]));
        array.Free();
        Assert.Equal((0, before), (array.Capacity, Held()));
    }

    /// <summary>00955FE0's vertex arrays: twice what is needed, kept.</summary>
    [Fact]
    public void A_point_group_makes_nothing_for_a_draw()
    {
        var saved = EnbW3DAssetManager.Instance;
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8 };
        EnbVertexMaterialPresets.Init();
        EnbPointGroupClass.StaticInit(dx8);
        try
        {
            var arrays = (EnbPointGroupClass.StaticArray<float>[])[EnbPointGroupClass.VertexPositions, EnbPointGroupClass.VertexUVs, EnbPointGroupClass.VertexColours];
            foreach (var array in arrays) array.Free();
            var before = Held();
            var g = new EnbPointGroupClass { PointMode = 1 };
            g.SetFrameLog2Width(1);
            float[] points = [1f, 2f, 3f, -1f, 0f, 5f], sizes = [2f, 0.5f];
            byte[] orientations = [0, 64], frames = [3, 6];
            void Draw() => g.Expand(points, null, sizes, orientations, frames, 2, 2, out _, out _);
            Draw();
            Assert.Equal((16, 48), (EnbPointGroupClass.VertexPositions.Capacity, EnbPointGroupClass.VertexPositions.Data.Length));
            Assert.True(Held().Blocks > before.Blocks);
            uint asked = Asked;
            EnbAllocations.None(1000, Draw);
            Assert.Equal(asked, Asked);
            foreach (var array in arrays) array.Free();
            g.ScalarDeletingDestructor(1);
            Assert.Equal(before, Held());
        }
        finally
        {
            EnbPointGroupClass.StaticShutdown();
            EnbVertexMaterialPresets.Release();
            EnbW3DAssetManager.Instance = saved;
        }
    }

    /// <summary>00973940's wide copy of the string: a block for the call.</summary>
    [Theory]
    [InlineData(5)]
    [InlineData(3000)]
    public void The_text_that_is_drawn_leaves_no_copy(int length)
    {
        var text = new byte[length + 1];
        text.AsSpan(0, length).Fill((byte)'A');
        var renderer = new EnbRender2DTextRenderer(EnbRender2DTextTests.MakeFont());
        renderer.DrawText(text, 0xFFFFFFFF);
        renderer.Reset();
        var before = Held();
        uint asked = Asked;
        renderer.DrawText(text, 0xFFFFFFFF);
        Assert.Equal(asked + 1, Asked);
        Assert.Equal(before, Held());
        renderer.Reset();
        EnbAllocations.None(100, () => { renderer.DrawText(text, 0xFFFFFFFF); renderer.Reset(); });
    }

    /// <summary>009411A0: the list of the faces a decal or a pass hits.</summary>
    [Fact]
    public void The_face_list_lies_on_the_retail_heap()
    {
        var before = Held();
        var list = new EnbProjectedFaceList();
        for (int i = 0; i < 100; i++) list.Add(i);
        Assert.Equal((100, 99), (list.Count, list.Data[99]));
        Assert.Equal(before.Blocks + 1, Held().Blocks);
        list.Count = 0;
        uint asked = Asked;
        EnbAllocations.None(100, () => { for (int i = 0; i < 100; i++) list.Add(i); list.Count = 0; });
        Assert.Equal(asked, Asked);
        list.Free();
        Assert.Equal(before, Held());
    }
}
