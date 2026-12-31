using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The flush resets the dynamic buffers' cursors, process globals the dynamic buffer tests read.
[Collection("RetailRenderStatics")]
public sealed class EnbSortingFlushTests
{
    [Fact]
    public void AnEmptyListClearsTheBuffersAndKeepsTheTransforms()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var world = Matrix4x4.CreateTranslation(1, 2, 3);
        dx8.SetWorldTransform(world);
        dx8.Dirty = 0;
        var renderer = new EnbSortingRenderer { Word724 = 5 };
        renderer.Flush(dx8);
        Assert.Null(dx8.IndexBuffer);
        Assert.Equal(world, dx8.World);
        Assert.Equal(Matrix4x4.Identity, dx8.View);
        Assert.True((dx8.Dirty & EnbDX8DirtyMask.View) != 0);
        Assert.True((dx8.Dirty & EnbDX8DirtyMask.World) != 0);
        Assert.True((dx8.Dirty & EnbDX8DirtyMask.VertexBuffer) != 0);
        Assert.Equal((0, 0), (renderer.BatchCount, renderer.Word724));
    }

    [Fact]
    public void AnOpaqueNodeIsDrawnAtOnce()
    {
        var device = new RecordingDX8Device();
        var renderer = new EnbSortingRenderer();
        var node = new EnbSortingNode { StateWord258 = 0, StateWord260 = 1 };
        renderer.List.AddTail(node);
        renderer.Flush(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        Assert.Equal([node], EnbSortingInsertTests.Walk(renderer.FreeList));
        Assert.Same(renderer.FreeList, node.Owner);
        Assert.Equal(0, renderer.BatchCount);
        Assert.Empty(EnbSortingInsertTests.Walk(renderer.List));
    }

    [Fact]
    public void RestoresViewAndWorldThroughTheCache()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var view = Matrix4x4.CreateRotationY(0.5f);
        var world = Matrix4x4.CreateTranslation(4, 5, 6);
        dx8.SetViewTransform(view);
        dx8.SetWorldTransform(world);
        dx8.Dirty = 0;
        new EnbSortingRenderer().Flush(dx8);
        // 00984120 saves transposing copies and 00511E00 transposes them back: both caches end exactly as they were.
        Assert.Equal(view, dx8.View);
        Assert.Equal(world, dx8.World);
        Assert.DoesNotContain(device.Calls, c => c.StartsWith("SetTransform"));
        Assert.Equal(EnbDX8DirtyMask.View | EnbDX8DirtyMask.World, dx8.Dirty & (EnbDX8DirtyMask.View | EnbDX8DirtyMask.World | EnbDX8DirtyMask.ViewIdentity | EnbDX8DirtyMask.WorldIdentity));
    }

    [Fact]
    public void TheCachedSetTransformStates()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ProjectionDword5B0 = 1, ProjectionDword630 = 2 };
        var m = Matrix4x4.CreateTranslation(1, 2, 3);
        dx8.SetTransformCached(3, m);
        Assert.Equal((0u, 0u), (dx8.ProjectionDword5B0, dx8.ProjectionDword630));
        Assert.Equal((1, 0), (dx8.CallCount, dx8.C00678));
        dx8.SetTransformCached(0x10, m);
        Assert.Equal((2, 1), (dx8.CallCount, dx8.C00678));
        Assert.Equal(["SetTransform 3", "SetTransform 10"], device.Calls);
        Assert.Equal(Matrix4x4.Transpose(m), device.Transforms[0]);
    }
}
