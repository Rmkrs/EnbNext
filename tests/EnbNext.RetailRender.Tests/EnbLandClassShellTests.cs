using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbLandClassShellTests
{
    private static TestFileFactory MemoryFiles(Dictionary<string, byte[]> files)
    {
        var factory = new TestFileFactory();
        foreach (var (name, bytes) in files) factory.Files[name] = new ByteFile(bytes);
        return factory;
    }

    private static byte[] Text(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    [Fact]
    public void TheConstructorSetsRetailDefaults()
    {
        var land = new EnbLandClass();
        Assert.Equal(0x23, land.GetClassId());
        Assert.Null(land.Clone());
        Assert.Equal(0x8441Bu, land.Shader);
        Assert.Equal(new uint[] { 0x8441B, 0x8441B }, land.Shaders150);
        Assert.Equal(0x9441Bu, land.Shader17C);
        Assert.Equal(0x9441Bu, land.Shader184);
        Assert.Equal(-999999, land.Field10C);
        Assert.Equal(unchecked((int)0xFFF0BDC1), land.Field110);
        Assert.Equal(0x3D4CCCCD, BitConverter.SingleToInt32Bits(land.Field1B4));
        Assert.Equal(0x3DCCCCCD, BitConverter.SingleToInt32Bits(land.Field1B8));
        Assert.True(land.Field136);
        Assert.True(land.Field138);
        Assert.True(land.Field192);
        Assert.True(land.FieldE04);
        Assert.False(land.IsForceVisible());
        Assert.Null(land.HeightField);
    }

    [Fact]
    public void SetupReadsTheIniAndSizesThePatchGrid()
    {
        var files = MemoryFiles(new()
        {
            ["land.ini"] = Text("[GENERAL]\nHASSEA=1\n[LAND]\nCOLOR_MAP=c.tga\nDETAIL_MAP=d.tga\nXDETAIL_SCALE=4\nFLIP_TGA=TRUE\nPatch_Grid_Width=4\n[HEIGHTMAP]\nHEIGHT_MAP=h.pgm\n"),
            ["h.pgm"] = Text("P2 16 16 255 " + string.Join(' ', Enumerable.Repeat("1", 256))),
        });
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048), BitDepth = 16 };
        dx8.Caps!.TextureFormats[7] = true;
        var land = new EnbLandClass();
        // No c.tga: the colour map's Open fails after the blank textures, so Setup gives false.
        Assert.False(land.Setup(dx8, files, "land.ini", false));
        Assert.Equal(7, land.Texture120!.Format);
        Assert.True(land.IsForceVisible());
        Assert.True(land.HasSea);
        Assert.Equal("c.tga", land.ColorMapName);
        Assert.Equal("d.tga", land.DetailMapName);
        Assert.Equal(4f, land.XDetailScale);
        Assert.Equal(1f, land.YDetailScale);
        Assert.True(land.FlipTga);
        Assert.Equal(4u, land.PatchGridWidth);
        Assert.Equal(8, land.LightmapChunk);
        Assert.Equal(3u, land.PatchGridMask);
        Assert.Equal(2, land.PatchGridShift);
        Assert.Equal(2u, land.PatchGridHalf);
        Assert.Equal(16u, land.PatchCount);
        // Field shift 008C8F60(16) = 4, minus 2: patches span 4 samples, 5 vertices a side.
        Assert.Equal(2, land.PatchShift);
        Assert.Equal(4, land.PatchSpan);
        Assert.Equal(5, land.PatchVertsPerSide);
        Assert.Equal(16 * 2 - 1, land.FieldE4!.Length);
        Assert.Equal(256, land.Field1E4!.Length);
        Assert.Equal(512, land.Field1E8!.Length);
        Assert.Equal(1024, land.Field120C!.Length);
        Assert.Equal(16, land.PatchSlots!.Length);
        Assert.All(land.Patches!, Assert.Null);
        Assert.True(land.SixteenBitDisplay);
    }

    [Fact]
    public void SetupWithoutAHeightFieldFails()
    {
        var files = MemoryFiles(new() { ["land.ini"] = Text("[GENERAL]\nHASSEA=1\n") });
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), BitDepth = 32 };
        var land = new EnbLandClass();
        Assert.False(land.Setup(dx8, files, "land.ini", true));
        Assert.True(land.IsForceVisible());
        Assert.False(land.HasSea);
        Assert.False(land.Setup(dx8, files, "missing.ini", true));
    }

    [Fact]
    public void TheSetupShaderBitsKeepOnlyTheLastWrite()
    {
        var land = new EnbLandClass();
        land.ApplySetupShaderBits(false);
        // 0x8441B & 0xFF0FC1FF = 0x8401B; | 0x10000 | 2 << 20 | 0x80100.
        Assert.Equal(0x29411Bu, land.Shader);
        land = new EnbLandClass();
        land.ApplySetupShaderBits(true);
        Assert.Equal(0xB9411Bu, land.Shader);
    }
}
