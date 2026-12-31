using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbSortingInsertTests
{
    /// <summary>The nodes of a list from its head through +0 next.</summary>
    internal static IEnumerable<EnbSortingNode> Walk(EnbSortingNodeList list)
    {
        for (var node = list.Head; node is not null; node = node.Next) yield return node;
    }

    private static EnbSphereClass At(float x, float y, float z) => new() { Center = new Vector3(x, y, z), Radius = 1 };

    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device, EnbVertexMaterialClass Material) Bound()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var vm = new EnbVertexMaterialClass();
        var node = new EnbSortingNode();
        var state = node.State;
        state.Material = vm;
        state.StreamBuffers[0] = new RecordingDX8Device.Buffer(0x100);
        state.StreamStrides[0] = 0x20;
        state.StreamFvfs[0] = 0x152;
        state.VertexCount = 8;
        state.IndexBuffer = new RecordingDX8Device.Buffer(0x40);
        state.StreamModes[0] = EnbDX8Wrapper.StaticMode;
        state.StreamModes[1] = EnbDX8Wrapper.NoBufferMode;
        state.IndexMode = EnbDX8Wrapper.StaticMode;
        state.World = Matrix4x4.Identity;
        state.View = Matrix4x4.Identity;
        EnbSortingRenderer.ApplyNodeState(dx8, node);
        return (dx8, device, vm);
    }

    [Fact]
    public void SortingOffDrawsAtOnce()
    {
        var (dx8, device, _) = Bound();
        var renderer = new EnbSortingRenderer();
        renderer.InsertTriangles(dx8, false, At(0, 0, 5), 6, 2, 1, 4);
        Assert.Contains("DrawIndexedPrimitive 4 1 4 6 2", device.Calls);
        Assert.Null(renderer.List.Head);
    }

    [Fact]
    public void DeeperNodesGoFirstAndEqualDepthsKeepTheirOrder()
    {
        var (dx8, device, vm) = Bound();
        var renderer = new EnbSortingRenderer();
        renderer.InsertTriangles(dx8, true, At(0, 0, 5), 0, 1, 0, 3);
        renderer.InsertTriangles(dx8, true, At(0, 0, 9), 3, 1, 0, 3);
        renderer.InsertTriangles(dx8, true, At(0, 0, 5), 6, 1, 0, 3);
        var order = Walk(renderer.List).ToArray();
        Assert.Equal([9f, 5f, 5f], order.Select(n => n.ViewCenter.Z));
        Assert.Equal([(ushort)3, (ushort)0, (ushort)6], order.Select(n => n.StartIndex));
        Assert.Same(order[2], renderer.List.Tail);
        Assert.All(order, n => Assert.Same(renderer.List, n.Owner));
        Assert.Null(order[0].Prev);
        Assert.Same(order[0], order[1].Prev);
        Assert.DoesNotContain(device.Calls, c => c.StartsWith("DrawIndexedPrimitive"));
        // Each node's snapshot holds a reference to the live material.
        Assert.Equal(5, vm.RefCount);
        Assert.All(order, n => Assert.Same(vm, n.State.Material));
    }

    [Fact]
    public void TheNodeKeepsTheCallWordsAndTheViewSpaceCentre()
    {
        var (dx8, _, _) = Bound();
        dx8.SetWorldTransform(Matrix4x4.CreateTranslation(1, 2, 3));
        dx8.SetViewTransform(Matrix4x4.CreateTranslation(0, 0, 10));
        var renderer = new EnbSortingRenderer();
        var sphere = At(0, 0, 5);
        renderer.InsertTriangles(dx8, true, sphere, 12, 4, 2, 7);
        var node = renderer.List.Head!;
        Assert.Equal(new Vector3(1, 2, 18), node.ViewCenter);
        Assert.Equal(sphere, node.Sphere);
        Assert.Equal(((ushort)12, (ushort)4, (ushort)2, (ushort)7), (node.StartIndex, node.PolygonCount, node.MinIndex, node.VertexCount));
        Assert.Equal(Matrix4x4.CreateTranslation(1, 2, 3), node.State.World);
        Assert.Equal(0x20, node.State.StreamStrides[0]);
        Assert.Same(dx8.IndexBuffer, node.State.IndexBuffer);
    }

    [Fact]
    public void TheFreeListHeadIsReused()
    {
        var (dx8, _, _) = Bound();
        var renderer = new EnbSortingRenderer();
        var a = new EnbSortingNode();
        var b = new EnbSortingNode();
        renderer.FreeList.PushHead(a);
        renderer.FreeList.PushHead(b);
        renderer.InsertTriangles(dx8, true, At(0, 0, 1), 0, 1, 0, 3);
        Assert.Same(b, renderer.List.Head);
        Assert.Equal([a], Walk(renderer.FreeList));
        Assert.Null(a.Prev);
        Assert.Same(renderer.List, b.Owner);
    }

    [Fact]
    public void TheD3DXMultiplySumsInRetailsOrder()
    {
        var a = Matrix4x4.CreateRotationY(0.3f) * Matrix4x4.CreateTranslation(1, 2, 3);
        var b = Matrix4x4.CreateRotationX(0.7f) * Matrix4x4.CreateScale(2);
        var r = EnbD3DXMath.MatrixMultiply(a, b);
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
            {
                float p0 = a[i, 0] * b[0, j], p1 = a[i, 1] * b[1, j], p2 = a[i, 2] * b[2, j], p3 = a[i, 3] * b[3, j];
                float s02 = p0 + p2, s13 = p1 + p3;
                Assert.Equal(s02 + s13, r[i, j]);
            }
        var v = EnbD3DXMath.Vec3Transform(new Vector3(1, 2, 3), Matrix4x4.CreateTranslation(4, 5, 6));
        Assert.Equal(new Vector4(5, 7, 9, 1), v);
    }
}
