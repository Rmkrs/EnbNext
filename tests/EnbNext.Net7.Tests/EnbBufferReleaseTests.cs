using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The device buffers live as long as D3D8's: the buffer classes' destructors 0094F3E0 / 009513C0 release them, the
/// device keeps the one it has bound, and the last reference deletes the GL buffer. Unlock uploads as the lock's flags say.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBufferReleaseTests
{
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    [Fact]
    public void The_class_destructors_release_the_device_buffer()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var dx8 = new EnbDX8Wrapper(device) { Caps = EnbNext.RetailRender.Tests.TestCaps.Make() };
            var vb = EnbVertexBufferClass.CreateStatic(dx8, 0x112, 4, 0);
            var ib = EnbIndexBufferClass.CreateDevice(dx8, 6, 0);
            Calls.Clear();
            vb.ReleaseRef();
            ib.ReleaseRef();
            Assert.Equal(["DeleteBuffer 1", "DeleteBuffer 2"], Calls);
            Assert.Null(vb.DeviceBuffer);
            Assert.Null(ib.DeviceBuffer);
        });

    [Fact]
    public void A_bound_buffer_lives_until_the_device_lets_it_go()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var vertices = device.CreateVertexBuffer(64, 0, 0x152, 0);
            var indices = device.CreateIndexBuffer(12, 0, 101, 0);
            device.SetStreamSource(0, vertices, 32);
            device.SetStreamSource(0, vertices, 32);
            device.SetIndices(indices, 0);
            Calls.Clear();
            Assert.Equal(1u, vertices.Release());
            Assert.Equal(1u, indices.Release());
            Assert.Empty(Calls);
            device.SetStreamSource(0, null, 0);
            device.SetIndices(null, 0);
            Assert.Equal(["DeleteBuffer 1", "DeleteBuffer 2"], Calls);
        });

    [Fact]
    public void A_regrown_ring_deletes_the_old_one()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            EnbDynamicVBAccess.ReleaseGlobalBuffers();
            try
            {
                var dx8 = new EnbDX8Wrapper(device) { Caps = EnbNext.RetailRender.Tests.TestCaps.Make() };
                new EnbDynamicVBAccess(dx8, 2, 0x252, 10).Retire();
                Calls.Clear();
                new EnbDynamicVBAccess(dx8, 2, 0x252, 6000).Retire();
                Assert.Equal("DeleteBuffer 1", Calls[0]);
            }
            finally { EnbDynamicVBAccess.ReleaseGlobalBuffers(); }
        });

    [Fact]
    public void Discard_gives_new_storage_and_each_lock_writes_its_range()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var buffer = device.CreateVertexBuffer(64, 0x208, 0x252, 0);
            Calls.Clear();
            buffer.Lock(0, 16, 0x2800)[0] = 5;
            Assert.Equal(0, buffer.Unlock());
            Assert.Equal(["BufferData 8892 64 null 88E8", "BufferSubData 8892 0 16 5"], Calls); // it is bound since it was made
            Calls.Clear();
            buffer.Lock(16, 8, 0x1800)[0] = 6;
            Assert.Equal(0, buffer.Unlock());
            Assert.Equal(["BufferSubData 8892 16 8 6"], Calls);
            Calls.Clear();
            buffer.Lock(24, 8, 0)[0] = 7;
            Assert.Equal(0, buffer.Unlock());
            Assert.Equal(["BufferSubData 8892 24 8 7"], Calls);
        });
}
