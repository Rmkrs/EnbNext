namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8TextureFormatTests
{
    [Fact]
    public void TheFormatTable()
    {
        uint[] expected = [0, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 40, 41, 50, 51, 52, 60, 61, 62,
            0x31545844, 0x32545844, 0x33545844, 0x34545844, 0x35545844];
        Assert.Equal(expected, Enumerable.Range(0, 25).Select(EnbDX8Wrapper.ToD3DFormat));
        // 00995960 reads the table without a check.
        Assert.Throws<IndexOutOfRangeException>(() => EnbDX8Wrapper.ToD3DFormat(25));
    }

    [Fact]
    public void SizesClamp()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048) };
        int w = 100, h = 30;
        wrapper.ClampTextureSize(ref w, ref h);
        Assert.Equal((128, 32), (w, h));
        wrapper.Caps!.DeviceCaps = wrapper.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256 };
        w = 2048; h = 4;
        wrapper.ClampTextureSize(ref w, ref h);
        Assert.Equal((256, 32), (w, h));
    }

    private static EnbDX8Wrapper Wrapper(params int[] supported)
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), BitDepth = 32 };
        foreach (int f in supported) wrapper.Caps!.TextureFormats[f] = true;
        return wrapper;
    }

    [Fact]
    public void FormatChoice()
    {
        Assert.Equal(3, Wrapper(3).ChooseTextureFormat(20, true));
        var dxt = Wrapper(22);
        dxt.Caps!.Dxt = true;
        Assert.Equal(22, dxt.ChooseTextureFormat(22, true));
        var dxt1 = Wrapper(21);
        dxt1.Caps!.Dxt = true;
        Assert.Equal(21, dxt1.ChooseTextureFormat(20, true));
        var sixteen = Wrapper(2, 3);
        sixteen.SixteenBitTextures = true;
        Assert.Equal(7, sixteen.ChooseTextureFormat(2, false));
        Assert.Equal(4, sixteen.ChooseTextureFormat(3, false));
        Assert.Equal(7, Wrapper(7).ChooseTextureFormat(5, false));
        Assert.Equal(4, Wrapper().ChooseTextureFormat(5, false));
    }

    private static (EnbDX8Wrapper Wrapper, RecordingDX8Device Device) Creator()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048) };
        wrapper.Caps!.TextureFormats[2] = true;
        return (wrapper, device);
    }

    [Fact]
    public void NonSquareGoesStraightToTheDevice()
    {
        var (wrapper, device) = Creator();
        wrapper.CreateTexture(64, 32, 2, 0, 1);
        Assert.Equal((64, 32, 0, 0u, 21u, 1), Assert.Single(device.TextureRequests));
    }
}
