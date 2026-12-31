namespace EnbNext.RetailRender.Tests;

/// <summary>The dynamic buffer accesses 00950710 / 009515E0 are locals in every retail caller, so taking a range,
/// filling it, binding it and giving it back allocates nothing once the shared buffers are made.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbDynamicAccessNoAllocationTests : IDisposable
{
    public EnbDynamicAccessNoAllocationTests() => Dispose();

    public void Dispose()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
    }

    private static EnbDX8Wrapper Fresh() => new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    private static void Draw(EnbDX8Wrapper dx8, int type)
    {
        var vb = new EnbDynamicVBAccess(dx8, type, 0x252, 4);
        vb.Lock()[0] = 1;
        vb.Unlock();
        var ib = new EnbDynamicIBAccess(dx8, type, 6);
        ib.Lock()[0] = 2;
        ib.Unlock();
        dx8.SetDynamicVertexBuffer(vb);
        dx8.SetDynamicIndexBuffer(ib, 0);
        ib.Retire();
        vb.Retire();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void A_range_taken_filled_bound_and_given_back(int type)
    {
        var dx8 = Fresh();
        Draw(dx8, type);
        if (type == 2)
        {
            // The recording device lists its locks; room for them is made before the count.
            ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Locks.EnsureCapacity(200);
            ((RecordingDX8Device.Buffer)EnbDynamicIBAccess.GpuBuffer!.DeviceBuffer!).Locks.EnsureCapacity(200);
        }
        EnbAllocations.None(100, () => Draw(dx8, type));
        Assert.Equal((404, 606), type == 2
            ? (EnbDynamicVBAccess.GpuCursor, EnbDynamicIBAccess.GpuCursor)
            : (EnbDynamicVBAccess.StagingCursor, EnbDynamicIBAccess.StagingCursor));
        Assert.False(EnbDynamicVBAccess.GpuInUse || EnbDynamicIBAccess.GpuInUse
            || EnbDynamicVBAccess.StagingInUse || EnbDynamicIBAccess.StagingInUse);
    }

    [Fact]
    public void The_binds_copy_the_access_and_keep_the_buffer_alive_after_it_is_given_back()
    {
        var dx8 = Fresh();
        Draw(dx8, 2);
        Draw(dx8, 2);
        var vertices = EnbDynamicVBAccess.GpuBuffer!;
        var indices = EnbDynamicIBAccess.GpuBuffer!;
        // 00924F60 / 00924FF0: the range of the second access is held by value; the buffer has the ring's reference and the bind's.
        Assert.Equal((4, 4, 6), ((int)dx8.DynamicBaseVertex, (int)dx8.DynamicLength, (int)dx8.IndexStart));
        Assert.Same(vertices, dx8.StreamClass(0));
        Assert.Same(indices, dx8.IndexClass);
        Assert.Equal((2, 2), (vertices.RefCount, indices.RefCount));
    }

    [Fact]
    public void An_exception_frame_gives_the_ranges_back_index_first()
    {
        var dx8 = Fresh();
        void Draws()
        {
            using var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, 4);
            using var ib = new EnbDynamicIBAccess(dx8, 2, 6);
            throw new InvalidOperationException();
        }
        Assert.Throws<InvalidOperationException>((Action)Draws);
        Assert.Equal((4, 6, 1, 1), ((int)EnbDynamicVBAccess.GpuCursor, (int)EnbDynamicIBAccess.GpuCursor,
            EnbDynamicVBAccess.GpuBuffer!.RefCount, EnbDynamicIBAccess.GpuBuffer!.RefCount));
        Assert.False(EnbDynamicVBAccess.GpuInUse || EnbDynamicIBAccess.GpuInUse);
    }
}
