using EnbNext.Engine;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbInterfaceTextTestSetup;

namespace EnbNext.Net7.Tests;

/// <summary>SurfaceClass (0x10) lies on the retail heap, and the adapter gives the same surface for a texture's level each time.
/// The adapter here is the real one over GL functions that do nothing.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSurfaceHeapTests
{
    private static EnbDX8Wrapper Adapter()
    {
        var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
        return Over(new EnbOpenGlDX8Device(gl, 10, 11, 12));
    }

    internal static EnbDX8Wrapper Over(EnbOpenGlDX8Device device)
        => new(device) { Caps = TestCaps.Make(), ResolutionWidth = 800, ResolutionHeight = 600, BitDepth = 16 };

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    [Fact]
    public void The_constructor_takes_a_reference_of_its_own_and_the_last_release_gives_it_back()
    {
        var bytes = new RecordingDX8Device.ByteSurface(4, 2, 21);
        var (used, live, handles) = (Used, EnbSurfaceClass.LiveOfThread, EnbManagedHandles.Live);
        var surface = new EnbSurfaceClass(bytes);
        Assert.Equal((1, 2, 2), (surface.RefCount, surface.Format, bytes.Refs));
        Assert.Same(bytes, surface.D3DSurface);
        Assert.True(Used > used);
        surface.AddRef();
        var other = surface;
        surface.ReleaseRef();
        Assert.Equal((1, 2), (other.RefCount, bytes.Refs));
        other.ReleaseRef();
        Assert.Equal((used, live, handles, 1), (Used, EnbSurfaceClass.LiveOfThread, EnbManagedHandles.Live, bytes.Refs));
    }

    [Fact]
    public void A_made_surface_holds_the_only_reference_of_its_pixels()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var surface = EnbSurfaceClass.Create(dx8, 4, 2, 7);
        var pixels = (RecordingDX8Device.ByteSurface)surface.D3DSurface!;
        Assert.Equal((7, 1, 1), (surface.Format, surface.RefCount, pixels.Refs));
        surface.ReleaseRef();
        Assert.Equal(0, pixels.Refs);
    }

    // The formats 008F5164 knows, with their bytes a pixel (0: rows of 4 x 4 blocks or of pairs).
    public static TheoryData<uint, uint, int, int> Blits()
    {
        var data = new TheoryData<uint, uint, int, int>();
        foreach (uint format in (uint[])[0x14, 0x15, 0x17, 0x1A, 0x32, 0x31545844, 0x33545844, 0x35545844, 0x59565955])
            foreach (uint filter in (uint[])[1, 2, 3, 4, 5])
                foreach (int from in (int[])[8, 16])
                    data.Add(format, filter, from, 8);
        return data;
    }

    /// <summary>008EC251: the two codecs (0x1064 bytes and more), their cached rows, the float rows and the taps are made on the
    /// retail heap and freed by the end of the blit.</summary>
    [Theory]
    [MemberData(nameof(Blits))]
    public void A_blit_gives_back_its_codecs_and_rows(uint format, uint filter, int from, int to)
    {
        byte[] source = new byte[from * from * 4], target = new byte[to * to * 4];
        for (int i = 0; i < source.Length; i++) source[i] = (byte)(i * 37);
        int failed = 0;
        Blit();
        var (used, blocks) = (Used, Blocks);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Blit();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal((used, blocks, 0), (Used, Blocks, failed));
        // The accumulators of 008E9299 are managed (managed-exceptions.md): filter 4, and no box to halve.
        if (filter != 4 || from == to) Assert.Equal(0, bytes);

        void Blit() => failed |= EnbD3DXSurface.Blit(Block(0x15, target, to), Block(format, source, from), filter);
        static EnbD3DXPixelBlock Block(uint format, byte[] bits, int side) => new()
        {
            Bits = bits, Format = format, Pitch = side * 4, SurfaceRight = side, SurfaceBottom = side, SurfaceBack = 1, Right = side, Bottom = side, Back = 1,
        };
    }

    // A surface whose lock gives fewer bytes than its rows need.
    private sealed class Short(uint format, int side, int bytes) : IEnbDX8Surface
    {
        public int Locks, Unlocks;
        public EnbDX8SurfaceDesc GetDesc() => new() { Format = format, Width = side, Height = side };
        public void AddRef() { }
        public void Release() { }
        public void UnlockRect() => Unlocks++;
        public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch)
        {
            Locks++;
            pitch = side * 4;
            return new byte[bytes];
        }
    }

    /// <summary>Where retail reads or writes past the bits the port throws; the codecs, rows and taps go back to the heap and both surfaces are
    /// unlocked.</summary>
    [Theory]
    [MemberData(nameof(Blits))]
    public void A_blit_that_throws_leaves_nothing(uint format, uint filter, int from, int to)
    {
        foreach (bool shortSource in (bool[])[true, false])
        {
            var source = shortSource ? new Short(format, from, 5) : new Short(0x15, from, from * from * 4);
            var target = shortSource ? new Short(0x15, to, to * to * 4) : new Short(format, to, 5);
            var (used, blocks) = (Used, Blocks);
            Assert.ThrowsAny<Exception>(() => EnbD3DXSurface.LoadSurfaceFromSurface(target, null, null, source, null, null, filter, 0));
            Assert.Equal((used, blocks), (Used, Blocks));
            Assert.Equal((1, 1, 1, 1), (source.Locks, source.Unlocks, target.Locks, target.Unlocks));
        }
    }

    /// <summary>008EADA9 clears its two rows: what the source does not cover is 0, whatever the heap's blocks held.</summary>
    [Fact]
    public void What_a_blit_without_a_filter_does_not_cover_is_zero()
    {
        byte* a = (byte*)EnbRetailHeap.AllocateMemory(16 << 4), b = (byte*)EnbRetailHeap.AllocateMemory(16 << 4);
        new Span<float>(a, 64).Fill(1f);
        new Span<float>(b, 64).Fill(1f);
        EnbRetailHeap.FreeMemory(a);
        EnbRetailHeap.FreeMemory(b);
        byte[] source = new byte[8 * 8 * 4], target = new byte[16 * 16 * 4];
        source.AsSpan().Fill(0xFF);
        target.AsSpan().Fill(0x55);
        Assert.Equal(0, EnbD3DXSurface.Blit(Pixels(0x15, target, 16), Pixels(0x15, source, 8), 1));
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                Assert.Equal(x < 8 && y < 8 ? 0xFFFFFFFF : 0, BitConverter.ToUInt32(target, (y * 16 + x) * 4));
    }

    /// <summary>008F1E74 with kind 2 and no palette: every entry is 1.0 in all four channels.</summary>
    [Theory]
    [InlineData(0x29u)]
    [InlineData(0x28u)]
    public void A_palette_format_without_a_palette_is_white(uint format)
    {
        byte[] source = new byte[8 * 8 * 4], target = new byte[8 * 8 * 4];
        for (int i = 0; i < source.Length; i++) source[i] = (byte)(format == 0x28 && (i & 1) == 1 ? 0xFF : i * 37); // A8P8: the alpha byte whole
        Assert.Equal(0, EnbD3DXSurface.Blit(Pixels(0x15, target, 8), Pixels(format, source, 8), 1));
        Assert.All(target, b => Assert.Equal(0xFF, b));
    }

    private static EnbD3DXPixelBlock Pixels(uint format, byte[] bits, int side) => new()
    {
        Bits = bits, Format = format, Pitch = side * 4, SurfaceRight = side, SurfaceBottom = side, SurfaceBack = 1, Right = side, Bottom = side, Back = 1,
    };

    [Fact]
    public void A_texture_has_one_surface_object_for_each_level()
    {
        var dx8 = Adapter();
        Assert.Equal(0, dx8.Device.CreateTexture(8, 8, 0, 0, 21, 1, out var texture));
        var first = texture!.GetSurfaceLevel(0);
        Assert.Same(first, texture.GetSurfaceLevel(0));
        Assert.NotSame(first, texture.GetSurfaceLevel(1));
    }

    /// <summary>The whole way of a text that changes: the element's rebuild (006D6390, 006D64C0), the glyphs drawn into the shared
    /// surface, the texture's level, its lock, and the upload in the adapter.</summary>
    [Fact]
    public void A_text_that_changes_every_frame_leaves_nothing_on_either_heap() => ChangingText(Adapter());

    /// <summary>1000 changes of a text that does not grow.</summary>
    internal static void ChangingText(EnbDX8Wrapper dx8)
    {
        using var text = new EnbInterfaceTextTestSetup(dx8);
        byte[][] shown = [Z("001:59"), Z("001:58"), Z("001:57")];
        var element = text.Element("001:59");
        int i = 0;
        void Frame() => element.SetTextWidgetText(shown[i++ % 3], 0);
        while (i < 6) Frame();
        var (used, blocks, live, handles) = (Used, Blocks, EnbSurfaceClass.LiveOfThread, EnbManagedHandles.Live);
        var texture = element.TextTexture.Texture;
        EnbAllocations.None(1000, Frame);
        Assert.Equal((used, blocks, live, handles), (Used, Blocks, EnbSurfaceClass.LiveOfThread, EnbManagedHandles.Live));
        Assert.Same(texture, element.TextTexture.Texture);
        Assert.Equal(shown[(i - 1) % 3], element.TextTexture.HeldText.ToArray());
        element.ReleaseRef();
    }
}

/// <summary>The same on the graphics card, where the upload is the driver's.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbSurfaceRealDriverTests(EnbRealDriver driver)
{
    [RealDriverFact]
    public void A_text_that_changes_every_frame_leaves_nothing_on_either_heap() => driver.Run(s =>
    {
        EnbSurfaceHeapTests.ChangingText(EnbSurfaceHeapTests.Over(s.Device));
        s.CheckErrors("the uploads");
    });
}
