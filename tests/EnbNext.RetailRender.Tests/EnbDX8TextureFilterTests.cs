namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8TextureFilterTests
{
    private static uint[] Stage(uint[] table, int stage) => table[(stage * 4)..(stage * 4 + 4)];

    [Fact]
    public void NoCapsModeZero()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        wrapper.ApplyTextureFilterMode(0);
        Assert.Equal(new uint[] { 1, 2, 1, 1 }, Stage(wrapper.MinFilterTable, 0));
        Assert.Equal(new uint[] { 1, 2, 1, 1 }, Stage(wrapper.MagFilterTable, 0));
        Assert.Equal(new uint[] { 0, 1, 1, 1 }, Stage(wrapper.MipFilterTable, 0));
    }

    [Fact]
    public void ModeTwoWithEveryCap()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(textureFilterCaps: 0x200 | 0x400 | 0x2000000 | 0x4000000 | 0x20000) };
        wrapper.ApplyTextureFilterMode(2);
        Assert.Equal(new uint[] { 1, 2, 3, 3 }, Stage(wrapper.MinFilterTable, 0));
        Assert.Equal(new uint[] { 1, 2, 3, 3 }, Stage(wrapper.MagFilterTable, 0));
        Assert.Equal(new uint[] { 0, 1, 2, 2 }, Stage(wrapper.MipFilterTable, 0));
        for (int s = 1; s < 8; s++)
        {
            Assert.Equal(new uint[] { 1, 2, 2, 2 }, Stage(wrapper.MinFilterTable, s));
            Assert.Equal(new uint[] { 1, 2, 2, 2 }, Stage(wrapper.MagFilterTable, s));
            Assert.Equal(new uint[] { 0, 1, 2, 2 }, Stage(wrapper.MipFilterTable, s));
        }
    }

    [Fact]
    public void ModeOneRaisesOnlyTheMip()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(textureFilterCaps: 0x20000 | 0x400 | 0x4000000) };
        wrapper.ApplyTextureFilterMode(1);
        Assert.Equal(2u, wrapper.MipFilterTable[2]);
        Assert.DoesNotContain(3u, wrapper.MinFilterTable);
        Assert.DoesNotContain(3u, wrapper.MagFilterTable);
    }

    [Fact]
    public void MaxAnisotropyIsCached()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.ApplyTextureFilterMode(0);
        Assert.Equal(Enumerable.Range(0, 8).Select(s => $"SetTextureStageState {s} 15 2"), device.Calls);
        device.Calls.Clear();
        wrapper.ApplyTextureFilterMode(0);
        Assert.Empty(device.Calls);
    }
}
