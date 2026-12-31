namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8DrawTests
{
    private static (RecordingDX8Device Device, EnbDX8Wrapper Wrapper) Bound()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.SetVertexBuffer(new RecordingDX8Device.Buffer(64), 0, 32, 0x152, 40);
        wrapper.SetIndexBuffer(new RecordingDX8Device.Buffer(64), 0);
        return (device, wrapper);
    }

    [Fact]
    public void ApplyPrecedesTheDraw()
    {
        var (device, wrapper) = Bound();
        wrapper.DrawTriangleList(6, 2, 1, 4);
        Assert.Equal("DrawIndexedPrimitive 4 1 4 6 2", device.Calls[^1]);
        Assert.Contains("SetIndices 0", device.Calls);
        Assert.True(device.Calls.IndexOf("SetIndices 0") < device.Calls.Count - 1);
        wrapper.DrawTriangleStrip(0, 1, 0, 3);
        Assert.Equal("DrawIndexedPrimitive 5 0 3 0 1", device.Calls[^1]);
    }

    [Fact]
    public void StartIndexAddsTheDynamicIndexStart()
    {
        var (device, wrapper) = Bound();
        wrapper.SetDynamicIndexBuffer(new RecordingDX8Device.Buffer(64), 0, 90);
        wrapper.DrawTriangleList(6, 2, 0, 4);
        Assert.Equal("DrawIndexedPrimitive 4 0 4 96 2", device.Calls[^1]);
    }

    [Fact]
    public void TruncatesIndexStartTerms()
    {
        var (device, wrapper) = Bound();
        wrapper.SetDynamicIndexBuffer(new RecordingDX8Device.Buffer(64), 0, 0x1FFFF);
        wrapper.DrawTriangleList(0x10002, 1, 0, 3);
        Assert.Equal($"DrawIndexedPrimitive 4 0 3 {0x10001} 1", device.Calls[^1]);
    }

    [Fact]
    public void MixedModesDrawNothing()
    {
        var (device, wrapper) = Bound();
        wrapper.SetIndexBuffer(null, 0);
        wrapper.DrawTriangleList(0, 1, 0, 3);
        Assert.DoesNotContain(device.Calls, call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
        wrapper.SetIndexBuffer(new RecordingDX8Device.Buffer(8), 0, EnbDX8Wrapper.SortingMode);
        wrapper.DrawTriangleList(0, 1, 0, 3);
        Assert.DoesNotContain(device.Calls, call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
    }

    [Fact]
    public void VertexCountFallsBackToTheBoundBuffer()
    {
        var (device, wrapper) = Bound();
        wrapper.SetIndexBuffer(new RecordingDX8Device.Buffer(64), 5);
        wrapper.DrawTriangleList(0, 1, 9, 0);
        Assert.Equal("DrawIndexedPrimitive 4 0 35 0 1", device.Calls[^1]);
        wrapper.SetDynamicVertexBuffer(new RecordingDX8Device.Buffer(64), 24, 0x142, 10, 30);
        wrapper.SetIndexBuffer(new RecordingDX8Device.Buffer(64), 0);
        wrapper.DrawTriangleList(0, 1, 9, 2);
        Assert.Equal("DrawIndexedPrimitive 4 0 30 0 1", device.Calls[^1]);
    }

    [Fact]
    public void ValidationAndPresence()
    {
        var (device, wrapper) = Bound();
        wrapper.ValidateBeforeDraw = true;
        wrapper.DrawTriangleList(0, 1, 0, 3);
        Assert.Equal("ValidateDevice", device.Calls[^2]);
        device.Calls.Clear();
        wrapper.DevicePresent = false;
        wrapper.SetWorldIdentity();
        wrapper.DrawTriangleList(0, 1, 0, 3);
        Assert.Equal(["SetTransform 100"], device.Calls);
    }
}
