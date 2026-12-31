using System.Text;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>EnvironmentMapLoadConfig 00760360, EnvironmentMapBuildReflectionTextures 0041390D and the SurfaceClass,
/// wrapper and D3DX steps they call.</summary>
public sealed unsafe class EnbEnvironmentMapTests : IDisposable
{
    private readonly int _blocks = EnbNext.RetailMath.EnbNativeBlock.LiveOfThread;

    /// <summary>Whatever the test did: the pixels that were read are given back.</summary>
    public void Dispose() => Assert.Equal(_blocks, EnbNext.RetailMath.EnbNativeBlock.LiveOfThread);

    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device) Wrapper(bool textures = true)
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), TexturesEnabled = textures };
        dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        device.CapsSource = () => dx8.Caps.DeviceCaps;
        return (dx8, device);
    }

    private static TestFileFactory Files(string name, string text)
    {
        var files = new TestFileFactory();
        files.Files[name] = new ByteFile(Encoding.ASCII.GetBytes(text));
        return files;
    }

    [Fact]
    public void ConstructorStateIsTheSclientConstructors()
    {
        var map = new EnbEnvironmentMap();
        Assert.Equal(2, map.Axis);
        Assert.Empty(map.Entries.Items());
        Assert.False(map.IniLoaded);
    }

    [Fact]
    public void LoadConfigWithoutANameReportsLine9()
    {
        var (dx8, _) = Wrapper();
        var map = new EnbEnvironmentMap();
        var fails = new List<(uint, int)>();
        map.ReportFailIfTriggered = (t, l) => fails.Add((t, l));
        map.LoadConfig(new TestFileFactory(), dx8, "");
        map.LoadConfig(new TestFileFactory(), dx8, null);
        Assert.Equal([(0x00B9B198u, 9), (0x00B9B198u, 9)], fails);
    }

    [Fact]
    public void LoadConfigReadsEachProctexSectionInOrderAndFallsBackToA32x32Surface()
    {
        var (dx8, device) = Wrapper(textures: false);
        var map = new EnbEnvironmentMap();
        var fails = new List<(uint, int)>();
        map.ReportFailIfTriggered = (t, l) => fails.Add((t, l));
        var files = Files("envmaps.ini", "[PROCTEX-00]\nBaseTexture=a.tga\n[PROCTEX-01]\nx=1\n[PROCTEX-03]\nBaseTexture=c.tga\n");
        map.LoadConfig(files, dx8, "envmaps.ini");
        Assert.True(map.IniLoaded);
        // PROCTEX-02 is missing: the walk stops there.
        Assert.Equal(["a.tga", "missing_texture.tga"], map.Entries.Items().Select(e => e.Name));
        // Textures off: each texture is loaded with no surface, so each entry takes a 32 x 32 surface (line 0x2A).
        Assert.Equal([(0x00B9B138u, 0x2A), (0x00B9B138u, 0x2A)], fails);
        uint format = EnbDX8Wrapper.ToD3DFormat(dx8.ChooseTextureFormat(1, true));
        Assert.Equal([(0x20, 0x20, format), (0x20, 0x20, format)], device.ImageSurfaceRequests);
        Assert.All(map.Entries.Items(), e => Assert.Equal(1, e.Surface!.RefCount));
        // A loaded document is not read again.
        map.LoadConfig(files, dx8, "envmaps.ini");
        Assert.Equal(2, map.Entries.Count);
        map.Destroy();
        Assert.Empty(map.Entries.Items());
    }

    [Fact]
    public void BuildWithNoTextureNameReportsLine0x38AndDoesNothingElse()
    {
        var (dx8, device) = Wrapper();
        var map = new EnbEnvironmentMap { Ini = EnbRetailIniDocument.Parse("[BACK-4]\nAxis=X\n") };
        var fails = new List<(uint, int)>();
        map.ReportFailIfTriggered = (t, l) => fails.Add((t, l));
        map.BuildReflectionTextures(dx8, new EnbW3DAssetManager { Dx8 = dx8 }, 4, 1);
        Assert.Equal([(0x00B9B404u, 0x38)], fails);
        Assert.Equal(2, map.Axis);
        Assert.Empty(device.ImageSurfaceRequests);
    }

    private static EnbTextureClass LoadedTexture(EnbW3DAssetManager assets, string name, bool compression, RecordingDX8Device.Texture d3d)
    {
        var texture = assets.GetTexture(name, 0, 0, compression)!;
        texture.SetD3DTexture(d3d, true, false);
        texture.ReleaseRef();
        return texture;
    }

    [Fact]
    public void BuildBlendsTheReflectionIntoEachGridTexture()
    {
        var (dx8, device) = Wrapper();
        var assets = new EnbW3DAssetManager { Dx8 = dx8 };
        var reflectionD3D = new RecordingDX8Device.Texture(4, 4, 1, 21);
        for (int i = 0; i < reflectionD3D.Levels[0].Length; i++) reflectionD3D.Levels[0][i] = (byte)(i * 7);
        var reflection = LoadedTexture(assets, "refl.tga", true, reflectionD3D);
        var grid = LoadedTexture(assets, "grid.tga", false, new RecordingDX8Device.Texture(8, 8, 1, 21));
        var gridSource = new RecordingDX8Device.ByteSurface(8, 8, 21);
        for (int i = 0; i < gridSource.Bytes.Length; i++) gridSource.Bytes[i] = (byte)(i * 3);
        var entry = new EnbEnvironmentMap.GridEntry { Name = "grid.tga", Surface = new EnbSurfaceClass(gridSource) };
        var map = new EnbEnvironmentMap { Ini = EnbRetailIniDocument.Parse("[BACK-DEFAULT]\nTexture=refl.tga\n[BACK-9]\nAxis=y\n") };
        map.Entries.PushBack(entry);
        var fails = new List<(uint, int)>();
        map.ReportFailIfTriggered = (t, l) => fails.Add((t, l));
        int reflectionRefs = reflection.RefCount, gridRefs = grid.RefCount;

        map.BuildReflectionTextures(dx8, assets, 9, 1);

        Assert.Empty(fails);
        Assert.Equal(1, map.Axis);
        Assert.Equal([(4, 4, 20u), (2, 2, 20u), (8, 8, 20u)], device.ImageSurfaceRequests);
        Assert.Equal(reflectionRefs, reflection.RefCount);
        Assert.Equal(gridRefs, grid.RefCount);
        Assert.Equal(1, entry.Surface!.RefCount);
        Assert.True(grid.Loaded);
        Assert.True(grid.Byte0F);
        Assert.Equal(0u, grid.InactivityTime);
        Assert.Equal(1, grid.Format);

        // The expected pixels: the same surface steps, then the blend with factor 2.
        var (check, _) = Wrapper();
        var reflectionSurface = new EnbSurfaceClass(reflectionD3D.GetSurfaceLevel(0));
        var full = EnbSurfaceClass.Create(check, 4, 4, 1);
        full.Copy(check, 0, 0, 0, 0, 4, 4, reflectionSurface);
        var half = EnbSurfaceClass.Create(check, 2, 2, 1);
        half.LoadStretched(0, 0, 2, 2, 0, 0, 4, 4, reflectionSurface);
        var gridCopy = EnbSurfaceClass.Create(check, 8, 8, 1);
        gridCopy.Copy(check, 0, 0, 0, 0, 8, 8, new EnbSurfaceClass(gridSource));
        var expected = Pixels(gridCopy, false);
        EnbEnvironmentMap.BlendReflection(expected, 8, 8, Pixels(full, false), Pixels(half, false), 2);

        var made = (RecordingDX8Device.Texture)grid.Surface!;
        Assert.Equal((8, 8, 4, 0u, 20u, 1), device.TextureRequests[^1]);
        var level0 = made.Levels[0];
        var actual = new byte[8 * 8 * 3];
        for (int y = 0; y < 8; y++) Array.Copy(level0, y * made.Pitch(0), actual, y * 24, 24);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void BuildReportsAGridSurfaceOfTheWrongSize()
    {
        var (dx8, _) = Wrapper();
        var assets = new EnbW3DAssetManager { Dx8 = dx8 };
        LoadedTexture(assets, "refl.tga", true, new RecordingDX8Device.Texture(4, 4, 1, 21));
        var grid = LoadedTexture(assets, "grid.tga", false, new RecordingDX8Device.Texture(4, 4, 1, 21));
        var map = new EnbEnvironmentMap { Ini = EnbRetailIniDocument.Parse("[BACK-1]\nTexture=refl.tga\n") };
        map.Entries.PushBack(new EnbEnvironmentMap.GridEntry { Name = "grid.tga", Surface = new EnbSurfaceClass(new RecordingDX8Device.ByteSurface(4, 4, 21)) });
        map.Entries.PushBack(new EnbEnvironmentMap.GridEntry { Name = "none.tga", Surface = new EnbSurfaceClass(new RecordingDX8Device.ByteSurface(8, 8, 21)) });
        var fails = new List<(uint, int)>();
        map.ReportFailIfTriggered = (t, l) => fails.Add((t, l));
        int gridRefs = grid.RefCount;
        map.BuildReflectionTextures(dx8, assets, 1, 0);
        // The second name makes a texture of its own (not loaded); its surface is then the right size, so only the
        // first entry fails.
        Assert.Equal((0x00B9B27Cu, 0x81), fails[0]);
        Assert.Equal(gridRefs, grid.RefCount);
        Assert.False(grid.Byte0F);
    }

    [Fact]
    public void BlendAddsTheFullReflectionToTheLowerRightQuadrantAndTilesTheHalfElsewhere()
    {
        const int gw = 8, gh = 8, row = gw * 3;
        var pixels = Enumerable.Repeat((byte)10, gw * gh * 3).ToArray();
        var full = Enumerable.Range(0, 4 * 4 * 3).Select(i => (byte)(i + 1)).ToArray();
        var half = Enumerable.Range(0, 2 * 2 * 3).Select(i => (byte)(100 + i)).ToArray();
        EnbEnvironmentMap.BlendReflection(pixels, gw, gh, full, half, 2);
        for (int y = 0; y < gh; y++)
        {
            for (int b = 0; b < row; b++)
            {
                int expected;
                if (y >= 4 && b >= 12) expected = 10 + 2 * full[(y - 4) * 12 + (b - 12)];
                else expected = Math.Min(255, 10 + 2 * half[(y % 2) * 6 + (b % 6)]);
                Assert.Equal((byte)expected, pixels[y * row + b]);
            }
        }
    }

    [Fact]
    public void BlendClampsAt0xFF()
    {
        var pixels = Enumerable.Repeat((byte)200, 4 * 4 * 3).ToArray();
        EnbEnvironmentMap.BlendReflection(pixels, 4, 4, Enumerable.Repeat((byte)60, 2 * 2 * 3).ToArray(), Enumerable.Repeat((byte)60, 3).ToArray(), 1);
        Assert.All(pixels, p => Assert.Equal(0xFF, p));
    }

    private static byte[] Pixels(EnbSurfaceClass surface, bool flip)
    {
        var block = surface.ReadPixels(out _, out _, out _, flip)!;
        byte[] bytes = block.GetSpan().ToArray();
        block.Free();
        return bytes;
    }

    [Fact]
    public void ReadPixelsCopiesRowsByThePitchAndFlips()
    {
        var memory = new RecordingDX8Device.ByteSurface(2, 2, 20, pitchPad: 2);
        byte[] rows = [1, 2, 3, 4, 5, 6, 0, 0, 7, 8, 9, 10, 11, 12, 0, 0];
        rows.CopyTo(memory.Bytes, 0);
        var surface = new EnbSurfaceClass(memory);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, Pixels(surface, false));
        surface.ReadPixels(out int w, out int h, out int n, false)!.Free();
        Assert.Equal((2, 2, 3), (w, h, n));
        Assert.Equal(new byte[] { 7, 8, 9, 10, 11, 12, 1, 2, 3, 4, 5, 6 }, Pixels(surface, true));
        Assert.Equal([0x10u, 0x10u, 0x10u], memory.LockFlags);
        surface.WritePixels(new byte[] { 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32 });
        Assert.Equal(new byte[] { 21, 22, 23, 24, 25, 26, 0, 0, 27, 28, 29, 30, 31, 32, 0, 0 }, memory.Bytes);
        Assert.Equal(0u, memory.LockFlags[^1]);
        Assert.Equal(4, memory.Unlocks);
    }

    [Fact]
    public void CopyOfTheSameFormatAndSizeGoesThroughCopyRectsAndIsCounted()
    {
        var (dx8, device) = Wrapper();
        var source = new RecordingDX8Device.ByteSurface(4, 2, 20);
        for (int i = 0; i < source.Bytes.Length; i++) source.Bytes[i] = (byte)(i + 1);
        var destination = EnbSurfaceClass.Create(dx8, 4, 2, 1);
        int calls = dx8.CallCount;
        destination.Copy(dx8, 0, 0, 1, 0, 9, 9, new EnbSurfaceClass(source));
        Assert.Contains("CopyRects 1 0 4 2 0 0", device.Calls);
        Assert.Equal(calls + 1, dx8.CallCount);
        Assert.Equal(new byte[] { 4, 5, 6, 7, 8, 9, 10, 11, 12 }, Pixels(destination, false)[..9]);
        Assert.Equal((1, 4, 2), destination.GetDescription());
    }

    [Fact]
    public void CreateImageSurfaceAsksTheDeviceForTheD3DFormatAndIsCounted()
    {
        var (dx8, device) = Wrapper();
        int calls = dx8.CallCount;
        var surface = EnbSurfaceClass.Create(dx8, 6, 5, 1);
        Assert.Equal([(6, 5, EnbDX8Wrapper.ToD3DFormat(1))], device.ImageSurfaceRequests);
        Assert.Equal(calls + 1, dx8.CallCount);
        Assert.Equal(1, surface.Format);
        Assert.Equal(1, surface.RefCount);
    }

    [Fact]
    public void R8G8B8CodecReadsBgrBytesWithAlphaOne()
    {
        var bits = new byte[] { 0x10, 0x20, 0x30, 0xFF, 0x00, 0x80 };
        var block = new EnbD3DXPixelBlock { Format = 0x14, Bits = bits, Pitch = 6, Left = 0, Top = 0, Right = 2, Bottom = 1, Front = 0, Back = 1 };
        var codec = TestCodec.Make(block);
        Assert.True(codec!.Is(typeof(EnbD3DXR8G8B8Codec)));
        var row = new float[8];
        codec.ReadRow(0, 0, row, 0);
        float s = BitConverter.Int32BitsToSingle(0x3B808081);
        Assert.Equal(new[] { 0x30 * s, 0x20 * s, 0x10 * s, 1f, 0x80 * s, 0x00 * s, 0xFF * s, 1f }, row);
    }
}
