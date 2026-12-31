namespace EnbNext.RetailRender.Tests;

/// <summary>What the callers of the buffer calls do with D3D8's HRESULT (0094F800, 009512C0, 00950BB0, 00950C70, 009516F0,
/// 00951790, 00951210, 00951280): a failed create runs the age-out and the mesh invalidate and is made once more; a failed
/// lock or unlock only formats its text, so nothing is thrown and there are no bits.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbBufferLockResultTests
{
    private const int OutOfVideoMemory = unchecked((int)0x8876017C), InvalidCall = unchecked((int)0x8876086C);
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbBufferLockResultTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        _dx8.Caps.HardwareTnL = true; // no SOFTWAREPROCESSING in the usage
    }

    private void WithMeshRenderer(Action body)
    {
        var before = EnbWW3D.MeshRenderer;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(_dx8);
        try { body(); }
        finally { EnbWW3D.MeshRenderer = before; }
    }

    [Fact]
    public void A_failed_create_is_made_once_more_with_the_same_arguments() => WithMeshRenderer(() =>
    {
        _device.BufferResults.Enqueue(OutOfVideoMemory);
        var vb = EnbVertexBufferClass.CreateStatic(_dx8, 0x112, 10, 0);
        Assert.Equal(2, _device.BufferCreates);
        Assert.Equal(("VB", 320, 8u, 0x112u, 1), _device.LastBufferCreate);
        Assert.Same(_device.Buffers[0], vb.DeviceBuffer);

        _device.BufferResults.Enqueue(InvalidCall);
        var ib = EnbIndexBufferClass.CreateDevice(_dx8, 10, 0);
        Assert.Equal(4, _device.BufferCreates);
        Assert.Equal(("IB", 20, 8u, 0x65u, 1), _device.LastBufferCreate);
        Assert.Same(_device.Buffers[1], ib.DeviceBuffer);
    });

    /// <summary>009179E0 between the two tries: the mesh renderer lets all its containers go.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_failed_create_invalidates_the_mesh_renderer(bool indices) => WithMeshRenderer(() =>
    {
        var renderer = EnbWW3D.MeshRenderer!;
        renderer.RegisterModel(new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = EnbShareBuffer<System.Numerics.Vector3>.MakeZeroed(3), Normals = EnbShareBuffer<System.Numerics.Vector3>.MakeZeroed(3),
            VertexInfluences = [0, 0, 0], Bits = EnbMeshModelBits.Skin,
        });
        Assert.Single(renderer.SkinContainers.Items());
        _device.BufferResults.Clear();
        _device.BufferResults.Enqueue(OutOfVideoMemory);
        if (indices) EnbIndexBufferClass.CreateDevice(_dx8, 10, 0);
        else EnbVertexBufferClass.CreateStatic(_dx8, 0x112, 10, 0);
        Assert.Empty(renderer.SkinContainers.Items());
    });

    [Fact]
    public void A_second_failure_leaves_the_class_without_a_buffer() => WithMeshRenderer(() =>
    {
        for (int i = 0; i < 4; i++) _device.BufferResults.Enqueue(OutOfVideoMemory);
        Assert.Null(EnbVertexBufferClass.CreateStatic(_dx8, 0x112, 10, 0).DeviceBuffer);
        Assert.Null(EnbIndexBufferClass.CreateDevice(_dx8, 10, 0).DeviceBuffer);
        Assert.Equal(4, _device.BufferCreates);
    });

    [Fact]
    public void A_result_above_zero_is_no_failure_to_a_create()
    {
        // 0094F800 and 009512C0 test the first result with "below 0" (JGE).
        _device.BufferResults.Enqueue(1);
        EnbVertexBufferClass.CreateStatic(_dx8, 0x112, 10, 0);
        Assert.Equal(1, _device.BufferCreates);
    }

    [Fact]
    public void A_failed_lock_gives_no_bits()
    {
        var vb = EnbVertexBufferClass.CreateStatic(_dx8, 0x112, 10, 0);
        var ib = EnbIndexBufferClass.CreateDevice(_dx8, 10, 0);
        foreach (var buffer in _device.Buffers) (buffer.LockResult, buffer.UnlockResult) = (InvalidCall, InvalidCall);
        Assert.Equal(0, vb.LockWrite(0, 2).Length);
        Assert.Equal(0, vb.LockWriteAll().Length);
        vb.UnlockWrite();
        Assert.Equal(0, ib.Lock(0, 2).Length);
        ib.Unlock();
        Assert.Equal([1, 1], _device.Buffers.Select(b => b.Unlocks));
    }

    [Fact]
    public void A_failed_dynamic_lock_gives_no_bits_and_the_range_is_still_taken()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        try
        {
            var vb = new EnbDynamicVBAccess(_dx8, 2, 0x252, 4);
            var ib = new EnbDynamicIBAccess(_dx8, 2, 6);
            foreach (var buffer in _device.Buffers) (buffer.LockResult, buffer.UnlockResult) = (InvalidCall, InvalidCall);
            Assert.Equal(0, vb.Lock().Length);
            vb.Unlock();
            Assert.Equal(0, ib.Lock().Length);
            Assert.Equal(3, EnbDynamicIBAccess.GpuBuffer!.RefCount);
            ib.Unlock();
            Assert.Equal(2, EnbDynamicIBAccess.GpuBuffer.RefCount);
            vb.Retire();
            ib.Retire();
            Assert.Equal((4, 6), (EnbDynamicVBAccess.GpuCursor, EnbDynamicIBAccess.GpuCursor));
        }
        finally
        {
            EnbDynamicVBAccess.ReleaseGlobalBuffers();
            EnbDynamicIBAccess.ReleaseGlobalBuffers();
        }
    }
}
