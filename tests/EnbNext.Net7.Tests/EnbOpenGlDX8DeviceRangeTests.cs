namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlDX8DeviceRangeTests
{
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    [Fact]
    public void The_colours_are_four_bytes_as_they_lie()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var vertices = device.CreateVertexBuffer(24 * 4, 0, 0xC2, 0);
            var indices = device.CreateIndexBuffer(12, 0, 101, 0);
            device.SetStreamSource(0, vertices, 24);
            device.SetVertexShader(0x002 | 0x040 | 0x080);
            device.SetIndices(indices, 0);
            Calls.Clear();
            device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
            Assert.Contains("VertexAttribPointer 2 4 1401 1 24 12", Calls);
            Assert.Contains("VertexAttribPointer 3 4 1401 1 24 16", Calls);
        });

    [Fact]
    public void UnlockUploadsOnlyTheLockedRange()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var buffer = device.CreateIndexBuffer(64, 0x200, 101, 0);
            Calls.Clear();
            var range = buffer.Lock(16, 8, 0);
            range[0] = 9;
            buffer.Unlock();
            Assert.Equal(["BufferSubData 8893 16 8 9"], Calls);
            Calls.Clear();
            buffer.Unlock();
            Assert.Empty(Calls);
        });
}
