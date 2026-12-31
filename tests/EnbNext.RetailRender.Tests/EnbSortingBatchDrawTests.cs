using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The batched draw takes the dynamic buffers, process globals as in retail.
[Collection("RetailRenderStatics")]
public sealed class EnbSortingBatchDrawTests
{
    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device) Fresh()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCapacity = 5000;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbDynamicIBAccess.StagingCapacity = 0;
        EnbDynamicIBAccess.StagingCursor = 0;
        var device = new RecordingDX8Device();
        return (new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, device);
    }

    private static EnbSphereClass At(float z) => new() { Center = new Vector3(0, 0, z), Radius = 1 };

    [Fact]
    public void TrianglesDrawNearestDepthFirstInRunsOfTheirNode()
    {
        var (dx8, device) = Fresh();
        var vb = EnbVertexBufferClass.CreateSorting(7);
        float[] z = [1, 2, 3, 10, 4, 4, 4];
        for (int v = 0; v < z.Length; v++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(vb.SystemVertices!.AsSpan(v * 0x2C + 8), z[v]);
            vb.SystemVertices![v * 0x2C + 0x2B] = (byte)(v + 1);
        }
        var ib = EnbIndexBufferClass.CreateSorting(9);
        ushort[] indices = [0, 1, 2, 1, 2, 3, 4, 5, 6];
        indices.CopyTo(ib.SystemIndices!, 0);
        dx8.SetVertexBuffer(vb, 0);
        dx8.SetIndexBuffer(ib, 0);
        var vm = new EnbVertexMaterialClass();
        dx8.SetCachedMaterial(vm);
        var renderer = new EnbSortingRenderer();
        renderer.InsertTriangles(dx8, true, At(0), 0, 2, 0, 4);
        renderer.InsertTriangles(dx8, true, At(1), 6, 1, 4, 3);
        var a = renderer.List.Tail!;
        var b = renderer.List.Head!;
        device.Calls.Clear();

        renderer.Flush(dx8);

        // Batch order is list order (b, then a); a's vertices follow b's in the dynamic VB, so a's +0x29C becomes 3.
        Assert.Equal([b, a], renderer.Batch.Take(2));
        Assert.Equal(((ushort)0, (ushort)3), (b.MinIndex, a.MinIndex));
        // Depths: b's triangle 4, a's 2 and 5; ascending: a, b, a.
        Assert.Equal(
            ["DrawIndexedPrimitive 4 3 4 0 1", "DrawIndexedPrimitive 4 0 3 3 1", "DrawIndexedPrimitive 4 3 4 6 1"],
            device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive")));
        var ibBytes = ((RecordingDX8Device.Buffer)EnbDynamicIBAccess.GpuBuffer!.DeviceBuffer!).Lock(0, 18, 0);
        var sorted = new ushort[9];
        for (int i = 0; i < 9; i++) sorted[i] = BinaryPrimitives.ReadUInt16LittleEndian(ibBytes[(i * 2)..]);
        Assert.Equal([3, 4, 5, 0, 1, 2, 4, 5, 6], sorted);
        var vbBytes = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Lock(0, 7 * 0x2C, 0).ToArray();
        // b's three vertices (source 4..6), then a's four (source 0..3).
        Assert.Equal([5, 6, 7, 1, 2, 3, 4], Enumerable.Range(0, 7).Select(v => (int)vbBytes[v * 0x2C + 0x2B]));
        Assert.Equal((0, 0, 0), (renderer.BatchCount, renderer.BatchPolygonTotal, renderer.BatchVertexTotal));
        Assert.Equal([a, b], EnbSortingInsertTests.Walk(renderer.FreeList));
        Assert.Null(a.State.Material);
        Assert.True(dx8.DevicePresent);
        Assert.False(EnbDynamicVBAccess.GpuInUse);
        Assert.False(EnbDynamicIBAccess.GpuInUse);
    }

    [Fact]
    public void TheDepthIsTheViewSpaceZOfWorldTimesView()
    {
        var (dx8, device) = Fresh();
        var vb = EnbVertexBufferClass.CreateSorting(6);
        for (int v = 0; v < 6; v++)
            BinaryPrimitives.WriteSingleLittleEndian(vb.SystemVertices!.AsSpan(v * 0x2C + 8), v < 3 ? 1 : 2);
        var ib = EnbIndexBufferClass.CreateSorting(6);
        ushort[] indices = [0, 1, 2, 3, 4, 5];
        indices.CopyTo(ib.SystemIndices!, 0);
        dx8.SetVertexBuffer(vb, 0);
        dx8.SetIndexBuffer(ib, 0);
        var renderer = new EnbSortingRenderer();
        // World moves the first triangle 5 further; the view moves both by -1.
        dx8.SetWorldTransform(Matrix4x4.CreateTranslation(0, 0, 5));
        dx8.SetViewTransform(Matrix4x4.CreateTranslation(0, 0, -1));
        renderer.InsertTriangles(dx8, true, At(0), 0, 1, 0, 3);
        dx8.SetWorldTransform(Matrix4x4.Identity);
        renderer.InsertTriangles(dx8, true, At(0), 3, 1, 3, 3);
        renderer.Flush(dx8);
        // Depths 5 and 1: the second node's triangle is drawn first.
        Assert.Equal(["DrawIndexedPrimitive 4 3 3 0 1", "DrawIndexedPrimitive 4 0 3 3 1"],
            device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive")));
        Assert.Equal([1f, 5f], renderer.TriangleDepths.Span[..2].ToArray());
    }

    [Fact]
    public void TheGroupStateSendsLightsAndTransformsStraightToTheDevice()
    {
        var (dx8, device) = Fresh();
        var block = new EnbDX8StateBlock { Shader = 0x55 };
        block.LightEnabled[0] = true;
        block.LightEnabled[1] = true;
        block.Lights[1] = new EnbDX8Light { Type = 2 };
        block.World = Matrix4x4.CreateTranslation(1, 0, 0);
        block.View = Matrix4x4.Identity;
        dx8.ForceShader = false;
        int calls = dx8.CallCount;
        dx8.ApplySortGroupState(block);
        Assert.Equal(["SetLight 0", "LightEnable 0 True", "SetLight 1", "LightEnable 1 True", "SetTransform 100", "SetTransform 2"], device.Calls);
        Assert.Equal((2, 6, 2), (dx8.C00688, dx8.CallCount - calls, dx8.C00678));
        Assert.Equal(0x55u, dx8.Shader);
        Assert.True((dx8.Dirty & EnbDX8DirtyMask.Shader) != 0);
        Assert.False(dx8.LightEnabled(0));

        // Light 1 now off: only it is turned off (00984090(1, 0)); the transforms are unchanged, so not sent.
        device.Calls.Clear();
        block.LightEnabled[1] = false;
        dx8.ApplySortGroupState(block);
        Assert.Equal(["SetLight 0", "LightEnable 0 True", "LightEnable 1 False"], device.Calls);

        // The first three on and light 3 off: light 3 is turned off only when the device has it on.
        device.Calls.Clear();
        block.LightEnabled[1] = true;
        block.LightEnabled[2] = true;
        dx8.ApplySortGroupState(block);
        Assert.Equal(["SetLight 0", "LightEnable 0 True", "SetLight 1", "LightEnable 1 True", "SetLight 2", "LightEnable 2 True"], device.Calls);
    }
}
