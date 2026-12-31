using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

// The load reaches the files through the static EnbW3DAssetManager.Instance, which these tests set.
[Collection("RetailRenderStatics")]
public sealed class EnbTextureLoadTests
{
    internal static byte[] Tga(short w, short h, byte bpp, byte descriptor = 0, byte[]? pixels = null)
    {
        var header = new byte[0x12];
        header[2] = 2;
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(12), w);
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(14), h);
        header[16] = bpp; header[17] = descriptor;
        byte[] file = [.. header, .. pixels ?? new byte[w * h * (bpp / 8)]];
        return file.Length >= 0x1A ? file : [.. file, .. new byte[0x1A - file.Length]];
    }

    internal static T WithFiles<T>(Func<EnbDX8Wrapper, RecordingDX8Device, TestFileFactory, T> body)
    {
        var saved = EnbW3DAssetManager.Instance;
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048), BitDepth = 32, InGame = true };
        dx8.Caps!.TextureFormats[2] = true;
        // The device reports the wrapper's caps (as the product fills them from it), with MIPMAP as the GL device has it.
        dx8.Caps.DeviceCaps = dx8.Caps.DeviceCaps with { TextureCaps = 0x4000 };
        device.CapsSource = () => dx8.Caps.DeviceCaps;
        var factory = new TestFileFactory();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8, FileFactory = factory };
        try { return body(dx8, device, factory); }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    // Pixel (x, y) of a test image, y counted from the top, as an A8R8G8B8 dword (BGRA bytes).
    private static uint P(int x, int y) => 0x80000000u | (uint)(y * 0x10 + x) << 16 | (uint)(0x40 + y * 4 + x) << 8 | (uint)(x * 0x11 + y);

    // A 4x4 32-bit TGA; bottom-up files store the bottom row first.
    private static byte[] Image(bool topDown)
    {
        var pixels = new byte[4 * 4 * 4];
        for (int row = 0; row < 4; row++)
            for (int x = 0; x < 4; x++)
                BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan((row * 4 + x) * 4), P(x, topDown ? row : 3 - row));
        return Tga(4, 4, 32, (byte)(topDown ? 0x20 : 0), pixels);
    }

    private static uint Q(uint a, uint b, uint c, uint d)
        => (b >> 2 & 0x3F3F3F3F) + (d >> 2 & 0x3F3F3F3F) + (a >> 2 & 0x3F3F3F3F) + (c >> 2 & 0x3F3F3F3F);

    private static uint At(RecordingDX8Device.Texture texture, int level, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(texture.Levels[level].AsSpan((y * Math.Max(1, 4 >> level) + x) * 4));

    [Fact]
    public void AForegroundLoadCopiesTheImageAndItsBoxFilteredMips()
        => WithFiles((dx8, device, factory) =>
        {
            factory.Files["t.tga"] = new ByteFile(Image(false));
            var texture = new EnbTextureClass(dx8, "t.tga", 3, 0, false);
            texture.LoadForeground();
            var request = Assert.Single(device.TextureRequests);
            Assert.Equal((4, 4, 3, EnbDX8Wrapper.ToD3DFormat(2), 1),
                (request.Width, request.Height, request.Levels, request.Format, request.Placement));
            var surface = Assert.IsType<RecordingDX8Device.Texture>(texture.Surface);
            Assert.True(texture.Loaded);
            Assert.Equal((2, 4, 4), (texture.Format, texture.Width, texture.Height));
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    Assert.Equal(P(x, y), At(surface, 0, x, y));
            var level1 = new uint[2, 2];
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                {
                    level1[x, y] = Q(P(2 * x, 2 * y), P(2 * x + 1, 2 * y), P(2 * x, 2 * y + 1), P(2 * x + 1, 2 * y + 1));
                    Assert.Equal(level1[x, y], At(surface, 1, x, y));
                }
            Assert.Equal(Q(level1[0, 0], level1[1, 0], level1[0, 1], level1[1, 1]), At(surface, 2, 0, 0));
            return 0;
        });

    [Fact]
    public void ATopDownImageIsCopiedWithoutAFlip()
        => WithFiles((dx8, _, factory) =>
        {
            factory.Files["t.tga"] = new ByteFile(Image(true));
            var texture = new EnbTextureClass(dx8, "t.tga", 1, 0, false);
            texture.LoadForeground();
            var surface = Assert.IsType<RecordingDX8Device.Texture>(texture.Surface);
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    Assert.Equal(P(x, y), At(surface, 0, x, y));
            return 0;
        });

    [Fact]
    public void ATwentyFourBitImageLoadsThroughTheOtherFormatPath()
        => WithFiles((dx8, _, factory) =>
        {
            // Bottom-up file rows: file row r pixel x = (B, G, R) = (x + 1, r + 1, 0x40).
            var pixels = new byte[2 * 2 * 3];
            for (int r = 0; r < 2; r++)
                for (int x = 0; x < 2; x++)
                    (pixels[(r * 2 + x) * 3], pixels[(r * 2 + x) * 3 + 1], pixels[(r * 2 + x) * 3 + 2]) = ((byte)(x + 1), (byte)(r + 1), 0x40);
            factory.Files["t.tga"] = new ByteFile(Tga(2, 2, 24, 0, pixels));
            var texture = new EnbTextureClass(dx8, "t.tga", 1, 0, false);
            texture.LoadForeground();
            var surface = Assert.IsType<RecordingDX8Device.Texture>(texture.Surface);
            Assert.Equal(2, texture.Format);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    Assert.Equal(0xFF000000u | 0x40u << 16 | (uint)(2 - y) << 8 | (uint)(x + 1),
                        BinaryPrimitives.ReadUInt32LittleEndian(surface.Levels[0].AsSpan((y * 2 + x) * 4)));
            return 0;
        });

    [Fact]
    public void PointSamplingAndTheHsvFlag()
    {
        static byte[] Dwords(params uint[] v)
        {
            var b = new byte[v.Length * 4];
            for (int i = 0; i < v.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(i * 4), v[i]);
            return b;
        }
        static uint D(byte[] b, int i) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i * 4));
        var src = Dwords(1, 2, 3, 4);
        var up = new byte[4 * 4 * 4];
        EnbTextureLoadTask.ConvertSurfacePixels(up, 4, 4, 16, 2, src, 2, 2, 8, 2, null, 0, false, new float[3]);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                Assert.Equal((uint)(y / 2 * 2 + x / 2 + 1), D(up, y * 4 + x));
        var big = Dwords([.. Enumerable.Range(0, 16).Select(i => (uint)i)]);
        var down = new byte[2 * 2 * 4];
        EnbTextureLoadTask.ConvertSurfacePixels(down, 2, 2, 8, 3, big, 4, 4, 16, 3, null, 0, true, new float[3]);
        Assert.Equal([0u, 2u, 8u, 10u], [D(down, 0), D(down, 1), D(down, 2), D(down, 3)]);
        // A grey pixel keeps its value under an hsv shift (s is 0, so only v = max + adj[2] is used).
        var grey = Dwords(0x80808080, 0x80808080, 0x80808080, 0x80808080);
        var shifted = new byte[16];
        EnbTextureLoadTask.ConvertSurfacePixels(shifted, 2, 2, 8, 2, grey, 2, 2, 8, 2, null, 0, false, [0f, 0.5f, 0f]);
        Assert.Equal(grey, shifted);
    }

    [Fact]
    public void AMissingFileTakesTheMissingTexture()
        => WithFiles((dx8, _, _) =>
        {
            var missing = new RecordingDX8Device.Texture(8, 8, 1, 21);
            dx8.MissingTexture = missing;
            var texture = new EnbTextureClass(dx8, "gone.tga", 0, 0, false);
            texture.LoadForeground();
            Assert.Same(missing, texture.Surface);
            Assert.True(texture.Loaded);
            dx8.MissingTexture = null;
            var other = new EnbTextureClass(dx8, "gone2.tga", 0, 0, false);
            Assert.Throws<NullReferenceException>(other.LoadForeground); // 009AF0F0 calls vt+4 through the null DAT_00C0CB7C
            return 0;
        });

    [Fact]
    public void LoadedTextureReturnsAtOnce()
        => WithFiles((dx8, device, _) =>
        {
            var texture = new EnbTextureClass(dx8, "none.tga", 0, 0, false) { Loaded = true };
            texture.LoadForeground();
            Assert.Empty(device.TextureRequests);
            Assert.Null(texture.Surface);
            return 0;
        });

    [Fact]
    public void EachLevelIsLockedOnce()
        => WithFiles((dx8, _, factory) =>
        {
            factory.Files["t.tga"] = new ByteFile(Tga(4, 4, 32));
            var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false);
            var task = new EnbTextureLoadTask();
            task.Setup(texture, 2, true);
            Assert.True(task.OpenAndCreate());
            var surface = Assert.IsType<RecordingDX8Device.Texture>(task.D3DTexture);
            Assert.Equal((3, 3, 0), (task.Levels, surface.Locks, surface.Unlocks));
            Assert.Equal([16, 8, 4], task.Pitches[..3]);
            task.Finish();
            Assert.Equal((3, 3), (surface.Locks, surface.Unlocks));
            Assert.Same(surface, texture.Surface);
            Assert.Equal(3, task.State);
            return 0;
        });

    private const uint Dxt1 = 0x31545844;

    [Fact]
    public void ACompressibleTextureLoadsTheDds()
        => WithFiles((dx8, device, factory) =>
        {
            dx8.Caps!.Dxt = true;
            dx8.Caps!.TextureFormats[0x14] = true;
            var file = EnbDdsImageTests.Dds(Dxt1, 64, 64, 7, 8);
            factory.Files["a.dds"] = new ByteFile(file);
            var texture = new EnbTextureClass(dx8, "a.tga", 0, 0, false) { AllowCompression = true };
            texture.LoadForeground();
            var request = Assert.Single(device.TextureRequests);
            Assert.Equal((64, 64, 5, Dxt1), (request.Width, request.Height, request.Levels, request.Format));
            var surface = Assert.IsType<RecordingDX8Device.Texture>(texture.Surface);
            Assert.Equal(file.AsSpan(4 + 0x7C, 2048).ToArray(), surface.Levels[0].AsSpan(0, 2048).ToArray());
            Assert.Equal((0x14, 64, 64, true), (texture.Format, texture.Width, texture.Height, texture.Loaded));
            return 0;
        });

    [Fact]
    public void WithoutADdsACompressibleTextureLoadsTheImage()
        => WithFiles((dx8, device, factory) =>
        {
            dx8.Caps!.Dxt = true;
            dx8.Caps!.TextureFormats[0x14] = true;
            factory.Files["t.tga"] = new ByteFile(Image(false));
            var texture = new EnbTextureClass(dx8, "t.tga", 1, 0, false) { AllowCompression = true };
            texture.LoadForeground();
            Assert.Equal(EnbDX8Wrapper.ToD3DFormat(2), Assert.Single(device.TextureRequests).Format);
            Assert.Equal(P(0, 0), At(Assert.IsType<RecordingDX8Device.Texture>(texture.Surface), 0, 0, 0));
            return 0;
        });

    [Fact]
    public void WithoutDxtCapsADxt1FileNeedsAConversion()
        => WithFiles((dx8, device, factory) =>
        {
            dx8.Caps!.TextureFormats[3] = true;
            factory.Files["a.dds"] = new ByteFile(EnbDdsImageTests.Dds(Dxt1, 64, 64, 7, 8));
            var texture = new EnbTextureClass(dx8, "a.tga", 0, 0, false) { AllowCompression = true };
            texture.LoadForeground(); // DXT1 -> X8R8G8B8 through 009A2050 (EnbDdsConvertTests)
            Assert.Equal(EnbDX8Wrapper.ToD3DFormat(3), Assert.Single(device.TextureRequests).Format);
            return 0;
        });

    [Fact]
    public void ALargeDdsTakesTheFirstLevelThatFits()
        => WithFiles((dx8, device, factory) =>
        {
            dx8.Caps!.Dxt = true;
            dx8.Caps!.TextureFormats[0x14] = true;
            dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 1024, MaxTextureHeight = 1024 };
            factory.Files["a.dds"] = new ByteFile(EnbDdsImageTests.Dds(Dxt1, 2048, 2048, 7, 8));
            var texture = new EnbTextureClass(dx8, "a.tga", 0, 0, false) { AllowCompression = true };
            var task = new EnbTextureLoadTask();
            task.Setup(texture, 2, true);
            Assert.True(task.OpenAndCreate());
            Assert.Equal((1024, 1024, 1, 5), (task.Width, task.Height, task.Reduction, task.Levels));
            var request = Assert.Single(device.TextureRequests);
            Assert.Equal((1024, 1024, 5), (request.Width, request.Height, request.Levels));
            return 0;
        });

    [Fact]
    public void RaisedReductionCopiesReaderLevels()
        => WithFiles((dx8, device, factory) =>
        {
            dx8.Caps!.Dxt = true;
            dx8.Caps!.TextureFormats[0x14] = true;
            dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 1024, MaxTextureHeight = 1024 };
            // A full chain (2048 down to 1x1, 12 mips): the reader at the raised reduction has every created level.
            factory.Files["a.dds"] = new ByteFile(EnbDdsImageTests.Dds(Dxt1, 2048, 2048, 12, 8));
            var full = new EnbTextureLoadTask();
            full.Setup(new EnbTextureClass(dx8, "a.tga", 0, 0, false) { AllowCompression = true }, 2, true);
            Assert.True(full.OpenAndCreate());
            Assert.True(full.CopyFromDds());
            var reader = new EnbDdsImage(factory, "a.tga", full.Reduction);
            Assert.True(reader.LoadData());
            Assert.Equal((1, 9, 9), (full.Reduction, full.Levels, reader.Levels));
            var surface = Assert.IsType<RecordingDX8Device.Texture>(full.D3DTexture);
            for (int level = 0; level < full.Levels; level++)
                Assert.Equal(reader.Data.Slice(reader.LevelOffsets![level], reader.LevelSizes![level]).ToArray(),
                    surface.Levels[level].AsSpan(0, reader.LevelSizes[level]).ToArray());

            // A short chain (5 mips): three levels are created, the reader at the raised reduction has two.
            factory.Files["b.dds"] = new ByteFile(EnbDdsImageTests.Dds(Dxt1, 2048, 2048, 5, 8));
            var shortChain = new EnbTextureLoadTask();
            shortChain.Setup(new EnbTextureClass(dx8, "b.tga", 0, 0, false) { AllowCompression = true }, 2, true);
            Assert.True(shortChain.OpenAndCreate());
            Assert.True(shortChain.CopyFromDds());
            var shortReader = new EnbDdsImage(factory, "b.tga", shortChain.Reduction);
            Assert.True(shortReader.LoadData());
            Assert.Equal((1, 3, 2), (shortChain.Reduction, shortChain.Levels, shortReader.Levels));
            var shortSurface = Assert.IsType<RecordingDX8Device.Texture>(shortChain.D3DTexture);
            for (int level = 0; level < 2; level++)
                Assert.Equal(shortReader.Data.Slice(shortReader.LevelOffsets![level], shortReader.LevelSizes![level]).ToArray(),
                    shortSurface.Levels[level].AsSpan(0, shortReader.LevelSizes[level]).ToArray());
            Assert.All(shortSurface.Levels[2], b => Assert.Equal(0, b));
            return 0;
        });

    [Fact]
    public void AThumbnailAnswersTheImageInfoWithoutTheFile()
        => WithFiles((dx8, device, factory) =>
        {
            var savedMixfiles = EnbThumbnailManager.MixfileFiles;
            var mixfiles = new TestFileFactory();
            mixfiles.Files["global.th6"] = new ByteFile(EnbThumbnailManagerTests.Th6(0, new byte[8],
                new EnbThumbnailManagerTests.Th6Entry(0, 0, 2, 2, 64, 32, 5, 0x16, "thumb.dds"),
                new EnbThumbnailManagerTests.Th6Entry(0, 0, 2, 2, 64, 32, 5, 0x31545844, "packed.dds")));
            EnbThumbnailManager.MixfileFiles = mixfiles;
            try
            {
                EnbThumbnailManager.CreateGlobal();
                Assert.True(EnbTextureLoadTask.ReadImageInfo(dx8, factory, "thumb.tga", 1, false, out int tw, out int th, out int tf, out int tm));
                Assert.Equal((32, 16, 0x16, 5), (tw, th, tf, tm));
                Assert.True(EnbTextureLoadTask.ReadImageInfo(dx8, factory, "thumb.dds", 0, true, out tw, out _, out _, out _));
                Assert.Equal(64, tw);
                // A DDS request for a thumbnail whose format is not 0x14..0x18 fails.
                Assert.False(EnbTextureLoadTask.ReadImageInfo(dx8, factory, "packed.dds", 0, true, out _, out _, out _, out _));
                Assert.True(EnbTextureLoadTask.ReadImageInfo(dx8, factory, "packed.dds", 0, false, out _, out _, out tf, out _));
                Assert.Equal(0x31545844, tf);
                Assert.Empty(factory.Asked);
            }
            finally
            {
                EnbThumbnailManager.FreeAll();
                EnbThumbnailManager.MixfileFiles = savedMixfiles;
            }
            factory.Files["t.tga"] = new ByteFile(Tga(4, 4, 32));
            Assert.True(EnbTextureLoadTask.ReadImageInfo(dx8, factory, "t.tga", 1, false, out int w, out int h, out int f, out _));
            Assert.Equal((2, 2, 2), (w, h, f));
            Assert.Equal(factory.Asked.Count, factory.Returned);
            return 0;
        });

    [Fact]
    public void InitAndApplyAsTraced()
        => WithFiles((dx8, device, factory) =>
        {
            factory.Files["t.tga"] = new ByteFile(Tga(4, 4, 32));
            var missing = new RecordingDX8Device.Texture(8, 8, 1, 21);
            dx8.MissingTexture = missing;
            dx8.InGame = true;
            static void Drain()
            {
                Assert.True(SpinWait.SpinUntil(() => !EnbTextureLoader.ToDevice.IsEmpty, 5000), "the loader thread did not hand the task back");
                EnbTextureLoader.Update(null);
            }
            try
            {
                // 0094B920 in game with mips: the aging check, the locked surface (no thumbnail: the missing texture, not
                // loaded, +0x54 kept), then the background request on the device thread.
                var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false) { InactivityTime = 100, AgedAt = 50, Format = 9 };
                dx8.TextureClock = 120;
                texture.Init();
                Assert.Equal((300u, 0u, 120u), (texture.AgeExtension, texture.AgedAt, texture.LastUsed));
                Assert.Same(missing, texture.Surface);
                Assert.False(texture.Loaded);
                Assert.Equal(9, texture.Format);
                var task = Assert.IsType<EnbTextureLoadTask>(texture.BackgroundTask);
                Assert.Same(EnbTextureLoader.ToLoader, task.List);
                Assert.Single(device.TextureRequests);
                EnbTextureLoader.Start();
                Drain();
                Assert.True(texture.Loaded);

                // 0094BC80 in game past two foreground inits: only the locked surface, no background request.
                var other = new EnbTextureClass(dx8, "t.tga", 0, 0, false);
                dx8.ForegroundInitCount = 2;
                dx8.TextureClock = 130;
                int calls = dx8.CallCount, sets = dx8.C0068C, stageSets = dx8.C00694;
                other.Apply(0);
                Assert.Same(missing, other.Surface);
                Assert.False(other.Loaded);
                Assert.Null(other.BackgroundTask);
                Assert.Equal((2, 130u), (dx8.ForegroundInitCount, other.LastUsed));
                // The SetTexture and each stage state the cache sends (009217E0's counters) count one call each.
                Assert.Equal((sets + 1, calls + 1 + (dx8.C00694 - stageSets)), (dx8.C0068C, dx8.CallCount));
                // Below two foreground inits the apply counts one and inits; with a surface already there, Init only asks
                // for the background load.
                dx8.ForegroundInitCount = 1;
                other.Apply(1);
                Assert.Equal(2, dx8.ForegroundInitCount);
                Assert.IsType<EnbTextureLoadTask>(other.BackgroundTask);
                Assert.Equal(2, device.TextureRequests.Count);
                Drain();
                Assert.True(other.Loaded);
            }
            finally
            {
                EnbTextureLoader.Stop();
                dx8.MissingTexture = null;
            }
            return 0;
        });

    // LAND1493's DETAIL_MAP through the asset manager's Get_Texture (as 004691D0 asks for it) on a device without
    // DXT1: the DXT1 (20) file loads as A8R8G8B8 (2) through 009A2050. The expected texel is the file's first block
    // decoded here by DXT1's rules (endpoint expansion, the palette).
    [InstalledRetailFact]
    public void TheInstalledLand1493DetailMapConvertsFromDxt1()
        => WithFiles((dx8, device, factory) =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
            var retail = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
            string ini = System.Text.Encoding.Latin1.GetString(ReadAll(retail.GetFile("LAND1493.INI")!));
            string name = System.Text.RegularExpressions.Regex.Match(ini, @"(?im)^\s*DETAIL_MAP\s*=\s*([^\r\n;]+)").Groups[1].Value.Trim();
            // The ini names a .tga; the load opens the .dds of the same stem first (009A0870 puts "dds" over the last three characters).
            string ddsName = Path.ChangeExtension(name, ".dds");
            byte[] dds = ReadAll(retail.GetFile(ddsName)!);
            Assert.Equal("DXT1", System.Text.Encoding.ASCII.GetString(dds, 0x54, 4));
            factory.Files[ddsName] = new ByteFile(dds);
            Assert.False(dx8.Caps!.TextureFormats[0x14]);
            var texture = EnbW3DAssetManager.Instance!.GetTexture(name, 0, 0, true)!;
            texture.LoadForeground();
            Assert.True(texture.Loaded);
            Assert.Equal(2, texture.Format);
            var surface = Assert.IsType<RecordingDX8Device.Texture>(texture.Surface);
            static uint Expand(int c) => (uint)((((c & 0xF800) << 3 | c & 0x7E0) << 2 | c & 0x1F) << 3);
            uint c0 = Expand(BinaryPrimitives.ReadUInt16LittleEndian(dds.AsSpan(128))), c1 = Expand(BinaryPrimitives.ReadUInt16LittleEndian(dds.AsSpan(130)));
            int index = dds[132] & 3;
            uint expected = index switch
            {
                0 => c0 | 0xFF000000,
                1 => c1 | 0xFF000000,
                _ when c0 <= c1 && index == 3 => 0,
                _ => (uint)Enumerable.Range(0, 3).Sum(ch =>
                {
                    uint a = c0 >> (8 * ch) & 0xFF, b = c1 >> (8 * ch) & 0xFF;
                    if (index == 3) (a, b) = (b, a);
                    return (long)((c0 > c1 ? (2 * a + b) * 85 >> 8 : (127 * a + 128 * b) >> 8) << (8 * ch));
                }) | 0xFF000000,
            };
            Assert.Equal(expected, BinaryPrimitives.ReadUInt32LittleEndian(surface.Levels[0]));
            return 0;
        });

    private static byte[] ReadAll(IEnbFileClass file)
    {
        file.Open(1);
        var bytes = new byte[file.Size()];
        int read = file.Read(bytes);
        file.Close();
        return bytes[..read];
    }

    [Fact]
    public void AReductionHalvesTheImage()
        => WithFiles((dx8, device, factory) =>
        {
            factory.Files["big.tga"] = new ByteFile(Tga(512, 512, 32));
            var texture = new EnbTextureClass(dx8, "big.tga", 0, 0, false) { Width = 512, Height = 512 };
            dx8.TextureReduction = 1;
            var task = new EnbTextureLoadTask();
            task.Setup(texture, 2, true);
            Assert.Equal(1, task.Reduction);
            Assert.True(task.OpenAndCreate());
            Assert.Equal((256, 256), (task.Width, task.Height));
            Assert.Equal(1, task.State);
            Assert.Equal(task.Levels, Enumerable.Range(0, 12).Count(l => !task.LockedBits[l].IsEmpty));
            return 0;
        });
}
