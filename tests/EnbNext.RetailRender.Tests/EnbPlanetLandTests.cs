using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>The land relight 0046D900 with 0046C730, 0046CAE0, 0046D410, 0046D6B0, and the surface path it uses:
/// SurfaceClass 0094D680 / 0094D5D0, 0094BB50, 0094DA30 and 00926110 (device vt+0x74 UpdateTexture).</summary>
public sealed class EnbPlanetLandTests
{
    private static readonly float HalfPi = BitConverter.Int32BitsToSingle(0x3FC90FDB);
    private static readonly float K = 65535f / HalfPi;

    private sealed class Rig
    {
        public readonly RecordingDX8Device Device = new();
        public readonly EnbDX8Wrapper Dx8;
        public readonly EnbLandClass Land = new();

        public Rig(uint size = 2, int format = 2)
        {
            Dx8 = new EnbDX8Wrapper(Device) { Caps = TestCaps.Make() };
            Dx8.Caps!.DeviceCaps = Dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
            Device.CapsSource = () => Dx8.Caps.DeviceCaps;
            int n = (int)(size * size);
            Land.HeightField = new EnbLandHeightField { Size = size, Count = n };
            Land.Textures118[0] = EnbTextureClass.CreateBlank(Dx8, (int)size, (int)size, format, 1, 0, false);
            Land.Textures118[1] = EnbTextureClass.CreateBlank(Dx8, (int)size, (int)size, format, 1, 0, false);
            Land.Texture120 = EnbTextureClass.CreateBlank(Dx8, (int)size, (int)size, format, 1, 2, false);
            Land.Field120C = new byte[n * 4];
            Land.Field1E4 = new byte[n];
            Land.Field1E8 = new byte[n * 2];
            Land.Field1EC = new byte[n * 2];
            Land.Field1F0 = Enumerable.Repeat((byte)0xFF, n).ToArray();
            Land.Field1F4 = Enumerable.Repeat((byte)0x80, n).ToArray();
            Land.Field1F8 = Enumerable.Repeat((byte)0x40, n).ToArray();
            Land.ColorMapRgb = Enumerable.Repeat((byte)0xFF, n * 3).ToArray();
            Land.Field1C8[2] = size;
            Land.Field1C8[3] = size;
        }

        public RecordingDX8Device.Texture D3D(EnbTextureClass t) => (RecordingDX8Device.Texture)t.Surface!;
    }

    private static uint Chop(float x) => (uint)(int)x;
    private static uint Pack(float r, float g, float b) => Chop(r * 255f) << 16 | Chop(g * 255f) << 8 | Chop(b * 255f);

    [Fact]
    public void UnlitOnlyPacksTheAmbient()
    {
        var land = new EnbLandClass { Field1B8 = 0.5f, Field1BC = 0.25f, Field1C0 = 1f, Field1C4 = false, FieldDFC = 7 };
        land.BuildSunColours();
        Assert.Equal(0x7F3FFFu, land.FieldE00);
        Assert.Equal(7, land.FieldDFC);
        Assert.All(land.FieldE0C, c => Assert.Equal(0u, c));
    }

    [Fact]
    public void LitBuildsTheWindowAndTheTable()
    {
        var land = new EnbLandClass
        {
            Field1A4 = 0.6f, Field1A8 = 0.3f, Field1AC = -0.2f, Field1B0 = 0.5f, Field1B4 = 0.25f,
            Field1B8 = 0.1f, Field1BC = 0.2f, Field1C0 = 0.3f, Field1C4 = true,
        };
        land.Field198[0] = 0.9f; land.Field198[1] = 0.7f; land.Field198[2] = 2f;
        land.Field1FC[0] = 1f; land.Field1FC[1] = 0.5f; land.Field1FC[2] = 0.25f;
        land.Field1FC[3] = -1f; land.Field1FC[4] = 0f; land.Field1FC[5] = 0f;
        land.BuildSunColours();
        Assert.Equal(Pack(0.1f, 0.2f, 0.3f), land.FieldE00);
        Assert.False(land.FieldE04);
        Assert.Equal((ushort)(long)(0.25f * K), land.FieldDFC);
        Assert.Equal((ushort)(long)(0.75f * K), land.FieldDFE);
        float spread = K * 0.25f;
        Assert.Equal((float)(1.0 / (Math.Ceiling(spread) * 2)), land.FieldE08);
        float d = 1f * 0.6f + 0.25f * -0.2f;
        d += 0.3f * 0.5f;
        // Each component chopped on its own; 2.0 * d * 255 runs past a byte into the next ones, as FISTP / OR does.
        uint expected = (uint)((int)(d * 0.9f * 255f) << 16 | (int)(d * 0.7f * 255f) << 8 | (int)(d * 2f * 255f));
        Assert.Equal(expected, land.FieldE0C[0]);
        Assert.Equal(0u, land.FieldE0C[1]);
        Assert.Equal(0u, land.FieldE0C[2]);
    }

    [Fact]
    public void TheAnglesClampToZeroAndHalfPi()
    {
        var land = new EnbLandClass { Field1A4 = float.NaN, Field1B0 = 1.5f, Field1B4 = 2f, Field1C4 = true };
        land.BuildSunColours();
        Assert.True(land.FieldE04);
        Assert.Equal(0, land.FieldDFC);
        Assert.Equal((ushort)(long)(HalfPi * K), land.FieldDFE);
    }

    [Fact]
    public void UnlitShadeModulatesTheAmbientWithoutAlpha()
    {
        var rig = new Rig();
        rig.Land.FieldE00 = 0x00C0A080;
        rig.Land.Field1C4 = false;
        rig.Land.ShadeRect();
        var p = rig.Land.Field120C!;
        Assert.Equal([0x80 * 0x40 >> 8, 0xA0 * 0x80 >> 8, 0xFF * 0xC0 >> 8, 0], p[..4]);
    }

    [Fact]
    public void LitShadeTakesTheThreeBranches()
    {
        var rig = new Rig();
        var land = rig.Land;
        land.Field1C4 = true;
        land.FieldE04 = false;
        land.FieldE00 = 0x00402010;
        land.FieldDFC = 100;
        land.FieldDFE = 200;
        land.FieldE08 = 0.01f;
        land.FieldE0C[3] = 0x00F0F0F0;
        land.Field1E4![0] = 3; land.Field1E4[1] = 3;
        BinaryPrimitives.WriteUInt16LittleEndian(land.Field1EC.AsSpan(0), 50);
        BinaryPrimitives.WriteUInt16LittleEndian(land.Field1EC.AsSpan(2), 150);
        BinaryPrimitives.WriteUInt16LittleEndian(land.Field1EC.AsSpan(4), 250);
        // +0x1E8 is the other table: it must not be read without +0xE04.
        BinaryPrimitives.WriteUInt16LittleEndian(land.Field1E8.AsSpan(0), 999);
        land.ShadeRect();
        var p = land.Field120C!;
        int sunR = 0xFF * 0x40 >> 8, sunG = 0x80 * 0x20 >> 8, sunB = 0x40 * 0x10 >> 8;
        Assert.Equal([(byte)Math.Min(0xFF, 0xF0 + sunB), (byte)Math.Min(0xFF, 0xF0 + sunG), (byte)Math.Min(0xFF, 0xF0 + sunR), 0xFF], p[..4]);
        float t = (float)(200 - 150) * 0.01f;
        byte Blend(int share, int baseByte) { uint v = (uint)(long)(share + baseByte * t); return (byte)(v > 0xFF ? 0xFF : v); }
        Assert.Equal([Blend(sunB, 0xF0), Blend(sunG, 0xF0), Blend(sunR, 0xF0), 0xFF], p[4..8]);
        Assert.Equal([(byte)(0x10 * 0x40 >> 8), (byte)(0x20 * 0x80 >> 8), (byte)(0xFF * 0x40 >> 8), 0xFF], p[8..12]);
    }

    [Fact]
    public void TheColourMapModulatesWithAndWithoutAlpha()
    {
        var rig = new Rig();
        var land = rig.Land;
        land.Field120C!.AsSpan().Fill(0x80);
        land.ColorMapRgb![0] = 0x40; land.ColorMapRgb[1] = 0xFF; land.ColorMapRgb[2] = 0x00;
        land.ModulateColorMap();
        Assert.Equal([0x80 * 0x40 >> 8, 0x80 * 0xFF >> 8, 0, 0x80], land.Field120C![..4]);
        land.Field120C!.AsSpan().Fill(0xF0);
        land.ColorMapAlpha = [0x40, 0, 0, 0];
        land.ModulateColorMap();
        Assert.Equal([(0xF0 + 0x40) * 0x40 >> 8, 0xFF, 0, 0xF0], land.Field120C[..4]);
    }

    [Fact]
    public void RelightUploadsThroughTheSystemTextureAndToggles()
    {
        var rig = new Rig();
        var land = rig.Land;
        var block = new EnbLandLightBlock { Ambient0 = 1f, Ambient1 = 0.5f, Ambient2 = 0.25f, Lit = false };
        Assert.True(land.Textures118[1]!.RecoveryRegistered);
        Assert.True(land.Field138);
        int calls = rig.Dx8.CallCount;
        land.Relight(block);
        Assert.Equal(1f, land.Field1B8);
        Assert.Equal(new uint[] { 0, 0, 2, 2 }, land.Field1C8[..4]);
        Assert.Equal(1u, land.Field8C);
        Assert.False(land.Textures118[1]!.RecoveryRegistered);
        Assert.True(land.Textures118[0]!.RecoveryRegistered);
        Assert.False(land.Field138);
        Assert.True(land.Field137);
        Assert.Equal(calls + 1, rig.Dx8.CallCount);
        Assert.Equal("UpdateTexture", rig.Device.Calls[^1]);
        // The system texture got the pixels (pitch 2 * 4) and the device copied them into +0x118[1].
        Assert.Equal(land.Field120C, rig.D3D(land.Texture120!).Levels[0]);
        Assert.Equal(land.Field120C, rig.D3D(land.Textures118[1]!).Levels[0]);
        Assert.All(rig.D3D(land.Textures118[0]!).Levels[0], b => Assert.Equal(0, b));
        // GetSurfaceLevel, the SurfaceClass's AddRef, 0094BB50's Release, the SurfaceClass's destructor.
        Assert.Equal(0, rig.D3D(land.Texture120!).SurfaceRefs);
        land.Relight(block);
        Assert.Equal(2u, land.Field8C);
        Assert.True(land.Field138);
        Assert.False(land.Textures118[0]!.RecoveryRegistered);
        Assert.Equal(land.Field120C, rig.D3D(land.Textures118[0]!).Levels[0]);
    }

    [Fact]
    public void RelightWaitsForTheLightmapThread()
    {
        var rig = new Rig();
        bool ran = false;
        var thread = new Thread(() => { Thread.Sleep(20); ran = true; });
        thread.Start();
        rig.Land.LightmapThread = thread;
        rig.Land.Relight(new EnbLandLightBlock());
        Assert.True(ran);
        Assert.Null(rig.Land.LightmapThread);
    }

    [Fact]
    public void SixteenBitDisplaysPackA4R4G4B4InPlace()
    {
        var rig = new Rig(2, 7);
        var land = rig.Land;
        land.SixteenBitDisplay = true;
        byte[] source = [0x12, 0x34, 0x56, 0x78, 0x9A, 0xBC, 0xDE, 0xF0, 1, 2, 3, 4, 0xFF, 0xEE, 0xDD, 0xCC];
        source.CopyTo(land.Field120C!, 0);
        land.UploadRect(0, 0, 2, 2);
        var p = land.Field120C!;
        Assert.Equal(0x7531, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(0)));
        Assert.Equal(0xFDB9, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(2)));
        Assert.Equal(0x0000, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(4)));
        Assert.Equal(0xCDEF, BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(6)));
    }

    [Fact]
    public void TheSurfacePath()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256 };
        var texture = EnbTextureClass.CreateBlank(dx8, 4, 2, 2, 1, 2, false);
        var d3d = (RecordingDX8Device.Texture)texture.Surface!;
        int live = EnbSurfaceClass.LiveOfThread;
        var surface = texture.GetSurfaceLevel(0);
        Assert.Equal(1, surface.RefCount);
        Assert.Equal(1, d3d.SurfaceRefs);
        Assert.Equal(2, surface.Format);
        byte[] data = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        surface.CopyRect(1, 0, 3, 2, data);
        // Rows of 2 pixels * 4 bytes from x = 1, the source stride the surface width 4.
        Assert.Equal(data[4..12], d3d.Levels[0][4..12]);
        Assert.Equal(data[20..28], d3d.Levels[0][20..28]);
        Assert.Equal(0, d3d.Levels[0][0]);
        surface.ReleaseRef();
        Assert.Equal(live, EnbSurfaceClass.LiveOfThread);
        Assert.Equal(0, d3d.SurfaceRefs);
        Assert.True(new EnbTextureClass(dx8, "none.tga", 1, 2, false).GetSurfaceLevel(0).IsNull);
        Assert.Equal([3, 4, 4, 2, 2, 2, 2, 1, 1, 2, 2, 2, 1, 1, 2, 1, 0], Enumerable.Range(1, 17).Select(EnbSurfaceClass.BytesPerPixel));
    }
}
