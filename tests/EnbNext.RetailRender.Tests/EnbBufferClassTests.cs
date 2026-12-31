namespace EnbNext.RetailRender.Tests;

public sealed class EnbBufferClassTests
{
    [Fact]
    public void StaticVertexBufferIsOneDeviceBufferOfCountTimesStride()
    {
        var device = new RecordingDX8Device();
        var vb = EnbVertexBufferClass.CreateStatic(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, 0x112, 100, 0);
        Assert.Equal(["CreateVertexBuffer"], device.Calls);
        Assert.Equal(0, vb.Mode); Assert.Equal(100, vb.VertexCount); Assert.Equal(32, vb.Layout.Stride);
        Assert.Equal(3200, vb.DeviceBuffer!.Lock(0, 0, 0).Length);
        var written = vb.LockWrite(10, 2);
        Assert.Equal(64, written.Length);
        written[0] = 0xAB;
        vb.UnlockWrite();
        Assert.Equal(0xAB, vb.DeviceBuffer.Lock(0, 0, 0)[10 * 32]);
    }

    [Fact]
    public void SortingBuffersMakeNoDeviceCall()
    {
        var vb = EnbVertexBufferClass.CreateSorting(4);
        Assert.Equal(1, vb.Mode); Assert.Equal(0x252u, vb.Layout.Fvf); Assert.Equal(4 * 0x2C, vb.SystemVertices!.Length);
        Assert.Equal(0x2C, vb.LockWrite(1, 1).Length);
        var ib = EnbIndexBufferClass.CreateSorting(6);
        Assert.Equal(1, ib.Mode); Assert.Equal(6, ib.SystemIndices!.Length);
        ib.Lock(2, 3)[0] = 7; ib.Unlock();
        Assert.Equal(7, ib.SystemIndices[2]);
    }

    [Fact]
    public void DeviceIndexBufferIsSixteenBit()
    {
        var device = new RecordingDX8Device();
        var ib = EnbIndexBufferClass.CreateDevice(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, 30, 0);
        Assert.Equal(["CreateIndexBuffer"], device.Calls);
        Assert.Equal(60, ib.DeviceBuffer!.Lock(0, 0, 0).Length);
        var indices = ib.Lock(4, 3);
        Assert.Equal(3, indices.Length);
        indices[0] = 0x1234; ib.Unlock();
        Assert.Equal(0x34, ib.DeviceBuffer.Lock(0, 0, 0)[8]);
    }
}
