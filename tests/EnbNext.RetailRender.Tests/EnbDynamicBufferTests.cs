namespace EnbNext.RetailRender.Tests;

// The dynamic buffers and their cursors are process globals, as in retail.
[Collection("RetailRenderStatics")]
public sealed class EnbDynamicBufferTests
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

    [Fact]
    public void TheGpuRingDiscardsAtItsStartAndAppendsAfter()
    {
        var (dx8, device) = Fresh();
        var first = new EnbDynamicVBAccess(dx8, 2, 0x252, 100);
        // 00950820: a 5000-vertex FVF 0x252 device buffer, DYNAMIC | WRITEONLY | SOFTWAREPROCESSING (0x218, the caps are without T&L), pool DEFAULT (0).
        Assert.Equal((1, ("VB", 5000 * 0x2C, 0x218u, 0x252u, 0)), (device.BufferCreates, device.LastBufferCreate));
        var ring = EnbDynamicVBAccess.GpuBuffer!;
        Assert.Same(ring, first.Buffer);
        Assert.Equal((0, 2, true), (first.Offset, ring.RefCount, EnbDynamicVBAccess.GpuInUse));
        first.Lock();
        first.Unlock();
        var deviceBuffer = (RecordingDX8Device.Buffer)ring.DeviceBuffer!;
        Assert.Equal((0, 100 * 0x2C, 0x2800u), deviceBuffer.Locks[^1]);
        first.Retire();
        Assert.Equal((100, 1, false), (EnbDynamicVBAccess.GpuCursor, ring.RefCount, EnbDynamicVBAccess.GpuInUse));
        Assert.Null(first.Buffer);

        var second = new EnbDynamicVBAccess(dx8, 2, 0x252, 50);
        second.Lock();
        Assert.Equal((100 * 0x2C, 50 * 0x2C, 0x1800u), deviceBuffer.Locks[^1]);
        Assert.Equal(1, deviceBuffer.Unlocks);
        second.Retire();

        // A range past the capacity starts again at 0; a count above it makes a bigger ring.
        EnbDynamicVBAccess.GpuCursor = 4990;
        var wrapped = new EnbDynamicVBAccess(dx8, 2, 0x252, 20);
        Assert.Equal(0, wrapped.Offset);
        wrapped.Retire();
        var big = new EnbDynamicVBAccess(dx8, 2, 0x252, 6000);
        Assert.Equal((6000, 0), (EnbDynamicVBAccess.GpuCapacity, big.Offset));
        Assert.Equal(0, ring.RefCount);
        Assert.Equal(6000 * 0x2C, device.LastBufferCreate.Length);
        big.Retire();
    }

    [Fact]
    public void TheStagingBufferGrowsToTheCursorPlusTheCount()
    {
        var (dx8, device) = Fresh();
        var first = new EnbDynamicVBAccess(dx8, 3, 0x252, 10);
        var staging = EnbDynamicVBAccess.StagingBuffer!;
        Assert.Equal((5000, EnbDX8Wrapper.SortingMode, 0), (EnbDynamicVBAccess.StagingCapacity, staging.Mode, first.Offset));
        Assert.Equal(0, device.BufferCreates);
        first.Lock()[0] = 7;
        Assert.Equal(7, staging.SystemVertices![0]);
        first.Retire();
        var second = new EnbDynamicVBAccess(dx8, 3, 0x252, 10);
        Assert.Equal(10, second.Offset);
        second.Lock()[0] = 9;
        Assert.Equal(9, staging.SystemVertices![10 * 0x2C]);
        second.Retire();
        var grown = new EnbDynamicVBAccess(dx8, 3, 0x252, 4990);
        Assert.Equal((5010, 0), (EnbDynamicVBAccess.StagingCapacity, grown.Offset));
        grown.Retire();
        // 00950CA0(0) resets the staging cursor only; (1) both.
        EnbDynamicVBAccess.GpuCursor = 30;
        EnbDynamicVBAccess.ResetCursors(false);
        Assert.Equal((0, 30), (EnbDynamicVBAccess.StagingCursor, EnbDynamicVBAccess.GpuCursor));
        EnbDynamicVBAccess.ResetCursors(true);
        Assert.Equal(0, EnbDynamicVBAccess.GpuCursor);
    }

    [Fact]
    public void TheIndexAccessesLockWithTheirFlagsAndHoldAReferenceWhileLocked()
    {
        var (dx8, device) = Fresh();
        var first = new EnbDynamicIBAccess(dx8, 2, 30);
        var ring = EnbDynamicIBAccess.GpuBuffer!;
        Assert.Equal((1, ("IB", 5000 * 2, 0x218u, 0x65u, 0)), (device.BufferCreates, device.LastBufferCreate));
        first.Lock();
        Assert.Equal(3, ring.RefCount);
        first.Unlock();
        Assert.Equal(2, ring.RefCount);
        var deviceBuffer = (RecordingDX8Device.Buffer)ring.DeviceBuffer!;
        Assert.Equal((0, 60, 0x2000u), deviceBuffer.Locks[^1]);
        first.Retire();
        var second = new EnbDynamicIBAccess(dx8, 2, 6);
        second.Lock();
        second.Unlock();
        Assert.Equal((60, 12, 0x1000u), deviceBuffer.Locks[^1]);
        second.Retire();
        Assert.Equal(36, EnbDynamicIBAccess.GpuCursor);

        var staged = new EnbDynamicIBAccess(dx8, 3, 6);
        staged.Lock()[0] = 42;
        staged.Unlock();
        Assert.Equal(42, EnbDynamicIBAccess.StagingBuffer!.SystemIndices![0]);
        staged.Retire();
        Assert.Equal(6, EnbDynamicIBAccess.StagingCursor);
    }

    [Fact]
    public void TheBindsHoldEngineReferencesAndClearStreamOne()
    {
        var (dx8, _) = Fresh();
        var other = EnbVertexBufferClass.CreateSorting(4);
        dx8.SetVertexBuffer(other, 1);
        Assert.Equal((1, 2), (other.EngineRefs, other.RefCount));
        var access = new EnbDynamicVBAccess(dx8, 2, 0x252, 12);
        EnbDynamicVBAccess.GpuCursor = 0;
        dx8.SetDynamicVertexBuffer(access);
        var ring = access.Buffer!;
        Assert.Null(dx8.StreamClass(1));
        Assert.Equal((0, 1), (other.EngineRefs, other.RefCount));
        Assert.Same(ring, dx8.StreamClass(0));
        Assert.Equal((2, 0, 12, 1), (dx8.StreamMode(0), (int)dx8.DynamicBaseVertex, (int)dx8.DynamicLength, ring.EngineRefs));
        Assert.Equal(EnbDX8Wrapper.NoBufferMode, dx8.StreamMode(1));
        Assert.Same(ring.DeviceBuffer, dx8.StreamBuffer(0));
        Assert.Equal(0x2C, dx8.StreamStride(0));

        var indices = new EnbDynamicIBAccess(dx8, 3, 6);
        dx8.SetDynamicIndexBuffer(indices, 7);
        var staging = indices.Buffer!;
        Assert.Equal((3, 0, 7, 1, 3), (dx8.IndexMode, dx8.IndexStart, (int)dx8.IndexBaseVertex, staging.EngineRefs, staging.RefCount));

        // 00924EC0(0, 0) / 00924E20(0, 0): the engine references and the references go.
        dx8.SetIndexBuffer((EnbIndexBufferClass?)null, 0);
        dx8.SetVertexBuffer((EnbVertexBufferClass?)null, 0);
        Assert.Equal((0, 2), (staging.EngineRefs, staging.RefCount));
        Assert.Equal(0, ring.EngineRefs);
        Assert.Equal((EnbDX8Wrapper.NoBufferMode, EnbDX8Wrapper.NoBufferMode), (dx8.IndexMode, dx8.StreamMode(0)));
        access.Retire();
        indices.Retire();
    }
}
