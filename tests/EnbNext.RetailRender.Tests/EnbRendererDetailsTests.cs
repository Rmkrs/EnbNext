using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>Details of the ported renderer as retail has them.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRendererDetailsTests : IDisposable
{
    public EnbRendererDetailsTests() => Dispose();

    public void Dispose()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        EnbLandClass.ProjectorVertices.Destruct();
    }

    /// <summary>009B5930: a minimum that cannot be compared is taken (TEST AH,0x1), a maximum is not (TEST AH,0x41).</summary>
    [Theory]
    [InlineData(float.NaN, 2f, 3f)]
    [InlineData(1f, float.NaN, 3f)]
    [InlineData(1f, 2f, float.NaN)]
    public unsafe void A_childs_minimum_that_is_no_number_is_taken_and_its_maximum_is_not(float x, float y, float z)
    {
        // The children have no polygons of their own, so their boxes stay as 009B5930 starts them; a grandchild's box is the test's.
        var builder = new EnbAABTreeBuilder { PolygonCount = 2, VertexCount = 4, Polygons = [0, 0, 0, 1, 1, 1], Vertices = [new(x, y, z), new(5, 6, 7), default, default] };
        int one = 1, none = 0;
        var front = new EnbAABTreeBuilderNode { PolygonCount = 1, Polygons = &one };
        var back = new EnbAABTreeBuilderNode { PolygonCount = 1, Polygons = &none };
        var root = new EnbAABTreeBuilderNode { Front = &front, Back = &back };
        builder.ComputeBounds(&root);
        var v = new Vector3(x, y, z);
        Assert.Equal(v, back.Min);
        Assert.Equal(v, root.Min);
        Assert.Equal(new Vector3(5, 6, 7), root.Max);
    }

    /// <summary>0094F800 / 009512C0: SOFTWAREPROCESSING (0x10) for a card without T and L (caps +0xDC).</summary>
    [Theory]
    [InlineData(false, 0u, 0x18u)]
    [InlineData(true, 0u, 0x8u)]
    [InlineData(false, 1u, 0x218u)]
    [InlineData(true, 1u, 0x208u)]
    [InlineData(true, 5u, 0x308u)]
    public void The_usage_of_a_device_buffer(bool hardware, uint mode, uint usage)
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.Caps.HardwareTnL = hardware;
        EnbVertexBufferClass.CreateStatic(dx8, 0x252, 3, mode);
        Assert.Equal(("VB", usage), (device.LastBufferCreate.Kind, device.LastBufferCreate.Usage));
        EnbIndexBufferClass.CreateDevice(dx8, 3, mode);
        Assert.Equal(("IB", usage), (device.LastBufferCreate.Kind, device.LastBufferCreate.Usage));
    }

    /// <summary>00476D25: the copy of the land's vertices comes from the retail heap and goes back to it.</summary>
    [Fact]
    public unsafe void The_projectors_copy_lies_on_the_retail_heap()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var land = new EnbLandClass
        {
            HeightField = new EnbLandHeightField { ScaleX = 2f, ScaleY = 3f, ScaleZ = 0.5f, Size = 8, Half = 4, Shift = 3, Mask = 7, Heights = new ushort[64] },
        };
        var projector = new EnbTexProjectClass();
        projector.WorldBox = new EnbOBBoxClass { M12 = -1f, M21 = 1f, M33 = 1f, Center = new(5f, 0f, 0f), Extent = new(1f, 1f, 9f) };
        land.Projectors.PushBack(projector);
        land.RenderProjectors(dx8); // the storage of 00BE3440 is there after it
        int count = EnbLandClass.ProjectorVertices.Count;
        Assert.InRange(count * sizeof(Vector3), 1, 0x7FB);
        // This collection runs alone: the frame's counters show the block that was asked for, and the blocks in use that it is back.
        var allocator = EnbRetailHeap.GetGlobalMemoryAllocator();
        int blocks = (int)allocator->GetUsedBlocks();
        uint total = (uint)(count * sizeof(Vector3)) + 4;
        (uint Blocks, uint Bytes) frame = (allocator->FrameBlocks, allocator->FrameBytes);
        land.RenderProjectors(dx8);
        // A small block counts twice in the bytes (009DAE78).
        Assert.Equal((frame.Blocks + 1, frame.Bytes + 2 * total), (allocator->FrameBlocks, allocator->FrameBytes));
        Assert.Equal(blocks, (int)allocator->GetUsedBlocks());
    }
}
