using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8WrapperSetterTests
{
    [Fact]
    public void EachSetterSetsExactlyItsBitsAndSlot()
    {
        var device = new RecordingDX8Device();
        var buffer = new RecordingDX8Device.Buffer(64);
        EnbDX8Wrapper Fresh() => new(device);

        var w = Fresh(); w.SetVertexBuffer(buffer, 0, 32, 0x152, 10);
        Assert.Equal(EnbDX8DirtyMask.VertexBuffer, w.Dirty);
        Assert.Same(buffer, w.StreamBuffer(0)); Assert.Equal(32, w.StreamStride(0)); Assert.Equal(0x152u, w.VertexFvf); Assert.Equal(10, w.VertexCount);

        w = Fresh(); w.SetVertexBuffer(buffer, 1, 8, 0x152); w.SetDynamicVertexBuffer(buffer, 24, 0x142, 100, 30);
        Assert.Equal(EnbDX8DirtyMask.VertexBuffer | EnbDX8DirtyMask.IndexBuffer, w.Dirty);
        Assert.Equal(EnbDX8Wrapper.DynamicMode, w.StreamMode(0)); Assert.Null(w.StreamBuffer(1));
        Assert.Equal((ushort)100, w.DynamicBaseVertex); Assert.Equal((ushort)30, w.DynamicLength);

        w = Fresh(); w.SetIndexBuffer(buffer, 7);
        Assert.Equal(EnbDX8DirtyMask.IndexBuffer, w.Dirty); Assert.Same(buffer, w.IndexBuffer); Assert.Equal((ushort)7, w.IndexBaseVertex); Assert.Equal(0, w.IndexStart);
        w = Fresh(); w.SetIndexBuffer(null, 0);
        Assert.Equal(EnbDX8Wrapper.NoIndexBufferMode, w.IndexMode);

        w = Fresh(); w.SetDynamicIndexBuffer(buffer, 3, 90);
        Assert.Equal(EnbDX8DirtyMask.IndexBuffer, w.Dirty); Assert.Equal(90, w.IndexStart); Assert.Equal(EnbDX8Wrapper.DynamicMode, w.IndexMode);

        w = Fresh(); w.SetBaseVertex(12);
        Assert.Equal(EnbDX8DirtyMask.IndexBuffer, w.Dirty); Assert.Equal((ushort)12, w.IndexBaseVertex);

        var moved = Matrix4x4.CreateTranslation(1, 2, 3);
        w = Fresh(); w.SetWorldIdentity(); w.SetWorldTransform(moved);
        Assert.Equal(EnbDX8DirtyMask.World, w.Dirty); Assert.Equal(moved, w.World);
        w.SetWorldIdentity();
        Assert.Equal(EnbDX8DirtyMask.World | EnbDX8DirtyMask.WorldIdentity, w.Dirty); Assert.Equal(Matrix4x4.Identity, w.World);

        w = Fresh(); w.Dirty = EnbDX8DirtyMask.ViewIdentity; w.SetViewTransform(moved);
        Assert.Equal(EnbDX8DirtyMask.View, w.Dirty); Assert.Equal(moved, w.View);

        var light = new EnbDX8Light { Type = 3, Direction = Vector3.UnitZ };
        w = Fresh(); w.SetLight(2, light);
        Assert.Equal(EnbDX8DirtyMask.Light2, w.Dirty); Assert.True(w.LightEnabled(2)); Assert.Equal(3u, w.Light(2).Type);
        w.SetLight(2, null);
        Assert.False(w.LightEnabled(2));

        Assert.Empty(device.Calls);
    }
}
