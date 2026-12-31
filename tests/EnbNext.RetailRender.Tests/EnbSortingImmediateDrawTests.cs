using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The flush resets the dynamic buffers' cursors, process globals the dynamic buffer tests read.
[Collection("RetailRenderStatics")]
public sealed class EnbSortingImmediateDrawTests
{
    private static EnbSortingNode DrawableNode(EnbVertexMaterialClass? material = null)
    {
        var node = new EnbSortingNode { StartIndex = 6, PolygonCount = 2, MinIndex = 1, VertexCount = 4 };
        var state = node.State;
        state.Material = material;
        state.StreamBuffers[0] = new RecordingDX8Device.Buffer(0x100);
        state.StreamStrides[0] = 0x20;
        state.StreamFvfs[0] = 0x152;
        state.VertexCount = 8;
        state.IndexBuffer = new RecordingDX8Device.Buffer(0x40);
        state.StreamModes[0] = EnbDX8Wrapper.StaticMode;
        state.StreamModes[1] = EnbDX8Wrapper.NoBufferMode;
        state.IndexMode = EnbDX8Wrapper.StaticMode;
        state.World = Matrix4x4.CreateTranslation(1, 2, 3);
        state.View = Matrix4x4.CreateTranslation(4, 5, 6);
        return node;
    }

    [Fact]
    public void ApplyNodeStateAssignsTheBlockAndDirtiesEverything()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var old = new EnbVertexMaterialClass();
        dx8.SetCachedMaterial(old);
        var keptLight = new EnbDX8Light { Type = 3 };
        dx8.SetLight(2, keptLight);
        var vm = new EnbVertexMaterialClass();
        var node = DrawableNode(vm);
        node.State.Shader = 0x1234;
        node.State.Lights[0] = new EnbDX8Light { Type = 1 };
        node.State.Lights[2] = new EnbDX8Light { Type = 2 };
        node.State.LightEnabled[0] = true;
        node.State.LightEnabled[2] = true;
        node.State.IndexStart = 9;
        node.State.IndexBaseVertex = 5;
        EnbSortingRenderer.ApplyNodeState(dx8, node);
        Assert.Equal((EnbDX8DirtyMask)0xFFFFFFFF, dx8.Dirty);
        Assert.Equal(0x1234u, dx8.Shader);
        Assert.Same(vm, dx8.CachedMaterial);
        Assert.Equal((2, 1), (vm.RefCount, old.RefCount));
        Assert.Same(node.State.StreamBuffers[0], dx8.StreamBuffer(0));
        Assert.Same(node.State.IndexBuffer, dx8.IndexBuffer);
        Assert.Equal((0x20, 0x152u, 8), (dx8.StreamStride(0), dx8.VertexFvf, dx8.VertexCount));
        Assert.Equal((9, (ushort)5), (dx8.IndexStart, dx8.IndexBaseVertex));
        Assert.Equal(node.State.World, dx8.World);
        Assert.Equal(node.State.View, dx8.View);
        // Enables 1, 0, 1, 0: block 0 is copied; the run stops at enable 1, so block 2 keeps its old value.
        Assert.Equal((true, false, true, false), (dx8.LightEnabled(0), dx8.LightEnabled(1), dx8.LightEnabled(2), dx8.LightEnabled(3)));
        Assert.Equal(1u, dx8.Light(0).Type);
        Assert.Equal(3u, dx8.Light(2).Type);
    }

    [Fact]
    public void AnImmediateNodeDrawsReleasesAndGoesToTheFreeListHead()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var renderer = new EnbSortingRenderer();
        var vm = new EnbVertexMaterialClass();
        var a = DrawableNode(vm);
        var b = DrawableNode();
        renderer.List.AddTail(a);
        renderer.List.AddTail(b);
        renderer.Flush(dx8);
        Assert.Equal(2, device.Calls.Count(c => c == "DrawIndexedPrimitive 4 1 4 6 2"));
        Assert.Equal([b, a], EnbSortingInsertTests.Walk(renderer.FreeList));
        Assert.Same(a, renderer.FreeList.Tail);
        Assert.Empty(EnbSortingInsertTests.Walk(renderer.List));
        Assert.Equal(0, vm.RefCount);
        Assert.Null(a.State.Material);
        Assert.Null(a.State.StreamBuffers[0]);
        Assert.Null(a.State.IndexBuffer);
        Assert.Null(dx8.CachedMaterial);
        Assert.Null(dx8.StreamBuffer(0));
        Assert.Null(dx8.IndexBuffer);
    }

    [Fact]
    public void ABatchedNodePastTheBatchIsOnlyReleased()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        // A full batch of empty nodes (each with a CPU VB and IB, as 00983410 reads them); with no triangles 00983410
        // still reads the first record, here a stale one naming node 0.
        var renderer = new EnbSortingRenderer { BatchCount = 0x1000 };
        renderer.TriangleRecords.Resize(1);
        renderer.TriangleRecords[0] = 0;
        var vb = EnbVertexBufferClass.CreateSorting(3);
        var ib = EnbIndexBufferClass.CreateSorting(3);
        for (int i = 0; i < 0x1000; i++)
        {
            var filler = new EnbSortingNode();
            filler.State.StreamClasses[0] = vb;
            filler.State.IndexClass = ib;
            renderer.Batch[i] = filler;
        }
        var vm = new EnbVertexMaterialClass();
        var node = DrawableNode(vm);
        node.StateWord258 = 1;
        node.StateWord260 = 3;
        renderer.List.AddTail(node);
        renderer.Flush(dx8);
        Assert.Equal(0, vm.RefCount);
        Assert.Null(node.State.Material);
        Assert.Null(node.Owner);
        Assert.DoesNotContain(node, EnbSortingInsertTests.Walk(renderer.FreeList));
        Assert.Equal(0x1000, EnbSortingInsertTests.Walk(renderer.FreeList).Count());
        Assert.Equal(0, renderer.BatchCount);
    }

    [Fact]
    public void ReleasesStopAtTheStageCount()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(stages: 1) };
        var t0 = new EnbTextureClass(dx8, "a", 1, 0, false);
        var t1 = new EnbTextureClass(dx8, "b", 1, 0, false);
        var node = new EnbSortingNode();
        node.State.Textures[0] = t0;
        node.State.Textures[1] = t1;
        EnbSortingRenderer.ReleaseNodeReferences(dx8, node);
        Assert.Null(node.State.Textures[0]);
        Assert.Same(t1, node.State.Textures[1]);
        Assert.Equal((0, 1), (t0.RefCount, t1.RefCount));
        dx8.CachedTextures[0] = t1;
        dx8.CachedTextures[1] = t1;
        EnbSortingRenderer.ReleaseLiveState(dx8);
        Assert.Null(dx8.CachedTextures[0]);
        Assert.Same(t1, dx8.CachedTextures[1]);
        Assert.Equal(0, t1.RefCount);
    }
}
