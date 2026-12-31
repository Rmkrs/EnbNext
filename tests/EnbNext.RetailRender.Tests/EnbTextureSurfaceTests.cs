namespace EnbNext.RetailRender.Tests;

public sealed class EnbTextureSurfaceTests
{
    [Fact]
    public void FormatsFromD3D()
    {
        Assert.Equal([0x14, 0x15, 0x16, 0x17, 0x18], new uint[] { 0x31545844, 0x32545844, 0x33545844, 0x34545844, 0x35545844 }.Select(EnbDX8Wrapper.FromD3DFormat));
        Assert.Equal(0, EnbDX8Wrapper.FromD3DFormat(0x40));
        Assert.Equal(5, EnbDX8Wrapper.FromD3DFormat(0));
        Assert.Equal(0, EnbDX8Wrapper.FromD3DFormat(33));
        for (int f = 1; f <= 24; f++) Assert.Equal(f, EnbDX8Wrapper.FromD3DFormat(EnbDX8Wrapper.ToD3DFormat(f)));
    }

    [Fact]
    public void SetD3DTextureTakesTheLevelZeroDescription()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var texture = new EnbTextureClass(dx8, "a.dds", 0, 0, false);
        var surface = new RecordingDX8Device.Texture(64, 32, 1, 0x31545844);
        texture.SetD3DTexture(surface, true, false);
        Assert.Same(surface, texture.Surface);
        Assert.True(texture.Loaded);
        Assert.Equal((0x14, 64, 32, 20000u), (texture.Format, texture.Width, texture.Height, texture.InactivityTime));
        texture.SetD3DTexture(surface, true, true);
        Assert.Equal(0u, texture.InactivityTime);
    }
}
