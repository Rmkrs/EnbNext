namespace EnbNext.RetailRender.Tests;

/// <summary>The relight spread over frames 0046DA70 and the block copy 004744C0.</summary>
public sealed class EnbLandRelightThreadTests
{
    private static EnbLandClass Land(RecordingDX8Device device, uint size, int chunk)
    {
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        device.CapsSource = () => dx8.Caps.DeviceCaps;
        int n = (int)(size * size);
        var land = new EnbLandClass
        {
            HeightField = new EnbLandHeightField { Size = size, Count = n },
            LightmapChunk = chunk,
            Field120C = new byte[n * 4],
            Field1E4 = new byte[n], Field1E8 = new byte[n * 2], Field1EC = new byte[n * 2],
            Field1F0 = new byte[n], Field1F4 = new byte[n], Field1F8 = new byte[n],
            ColorMapRgb = new byte[n * 3],
        };
        land.Textures118[0] = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 0, false);
        land.Textures118[1] = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 0, false);
        land.Texture120 = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 2, false);
        return land;
    }

    private static int Uploads(RecordingDX8Device device) => device.Calls.Count(c => c == "UpdateTexture");

    [Fact]
    public void ABusyTextureTakesTheWholeFieldAtOnce()
    {
        var device = new RecordingDX8Device();
        var land = Land(device, 4, 2);
        // +0x118[+0x137] still has +0x48 set (CreateBlank's pool 0 registration).
        Assert.True(land.Textures118[0]!.RecoveryRegistered);
        land.UpdateLightmapManual(new EnbLandLightBlock { Ambient0 = 1f, Lit = false });
        Assert.Equal(1f, land.Field1B8);
        Assert.Equal(new uint[] { 0, 0, 4, 4 }, land.Field1C8[..4]);
        Assert.Equal(1u, land.Field8C);
        Assert.Equal(1, Uploads(device));
        Assert.False(land.Field138);
        Assert.True(land.Field137);
        Assert.False(land.Textures118[1]!.RecoveryRegistered);
    }

    [Fact]
    public void ADoneTextureAdvancesOneChunkACallThenClosesThePass()
    {
        var device = new RecordingDX8Device();
        var land = Land(device, 4, 2);
        land.Textures118[0]!.RecoveryRegistered = false;
        var first = new EnbLandLightBlock { Ambient0 = 0.5f };
        var block = new EnbLandLightBlock { Ambient0 = 0.25f };
        land.CopyLightBlock(first);
        var rects = new List<uint[]>();
        for (int i = 0; i < 4; i++)
        {
            land.UpdateLightmapManual(block);
            rects.Add(land.Field1C8[..4]);
        }
        Assert.Equal([[0, 0, 2, 2], [2, 0, 4, 2], [0, 2, 2, 4], [2, 2, 4, 4]], rects);
        Assert.Equal(4, Uploads(device));
        // The block is not taken while the pass runs.
        Assert.Equal(0.5f, land.Field1B8);
        Assert.Equal(new uint[] { 0, 4 }, land.Field1C8[4..6]);
        Assert.Equal(0u, land.Field8C);
        // The next call closes the pass and takes the new block, without an upload.
        land.UpdateLightmapManual(block);
        Assert.Equal(0.25f, land.Field1B8);
        Assert.Equal(new uint[] { 0, 0 }, land.Field1C8[4..6]);
        Assert.Equal(1u, land.Field8C);
        Assert.Equal(4, Uploads(device));
        Assert.False(land.Field138);
        Assert.True(land.Field137);
    }

    [Fact]
    public void TheLightmapThreadIsWaitedOn()
    {
        var device = new RecordingDX8Device();
        var land = Land(device, 2, 2);
        land.Textures118[0]!.RecoveryRegistered = false;
        bool ran = false;
        var thread = new Thread(() => { Thread.Sleep(20); ran = true; });
        thread.Start();
        land.LightmapThread = thread;
        land.UpdateLightmapManual(default);
        Assert.True(ran);
        Assert.Null(land.LightmapThread);
    }

    [Fact]
    public void TheBlockCopyTakesEveryField()
    {
        var land = new EnbLandClass();
        land.CopyLightBlock(new EnbLandLightBlock
        {
            Color0 = 1, Color1 = 2, Color2 = 3, Direction0 = 4, Direction1 = 5, Direction2 = 6, Angle = 7, Spread = 8,
            Ambient0 = 9, Ambient1 = 10, Ambient2 = 11, Lit = true,
        });
        Assert.Equal([1f, 2f, 3f], land.Field198);
        Assert.Equal([4f, 5f, 6f, 7f, 8f, 9f, 10f, 11f],
            [land.Field1A4, land.Field1A8, land.Field1AC, land.Field1B0, land.Field1B4, land.Field1B8, land.Field1BC, land.Field1C0]);
        Assert.True(land.Field1C4);
    }
}
