using EnbNext.Engine;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The levels of a texture and the contents of a buffer lie outside the GC heap, one block for each, freed by the last release.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbNativeBlockTests
{
    private const int OutOfVideoMemory = unchecked((int)0x8876017C);

    private static EnbOpenGlDX8Device Device() => new(new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve), 10, 11, 12);

    [Fact]
    public void A_block_is_as_large_as_asked_for_and_gone_when_it_is_freed()
    {
        int live = EnbNativeBlock.LiveOfThread, made = EnbNativeBlock.MadeByThread;
        var block = EnbNativeBlock.TryMake(1000)!;
        Assert.Equal((1000, live + 1, made + 1), (block.Length, EnbNativeBlock.LiveOfThread, EnbNativeBlock.MadeByThread));
        Assert.Equal(-1, block.GetSpan().IndexOfAnyExcept((byte)0));
        var kept = block.Memory;
        kept.Span[999] = 7;
        Assert.Equal(7, block.Pointer[999]);
        block.Free();
        block.Free();
        Assert.Equal((0, live, true), (block.Length, EnbNativeBlock.LiveOfThread, block.GetSpan().IsEmpty));
        Assert.True(block.Memory.IsEmpty);
        Assert.Throws<ArgumentOutOfRangeException>(() => kept.Span.Length); // not the memory of somebody else
        Assert.Null(EnbNativeBlock.TryMake(0));
        Assert.Null(EnbNativeBlock.TryMake(-1));
        Assert.Null(EnbNativeBlock.TryMake(1L + int.MaxValue));
        Assert.Equal((live, made + 1), (EnbNativeBlock.LiveOfThread, EnbNativeBlock.MadeByThread));
    }

    [Theory]
    [InlineData(EnbOpenGlDX8Texture.X8R8G8B8, 64, 16, 5)]
    [InlineData(EnbOpenGlDX8Texture.L8, 7, 5, 3)]
    [InlineData(EnbOpenGlDX8Texture.A8L8, 7, 5, 3)]
    [InlineData(EnbOpenGlDX8Texture.Dxt1, 32, 32, 0)]
    [InlineData(EnbOpenGlDX8Texture.Dxt5, 16, 64, 4)]
    public void Each_level_has_its_own_bytes(uint format, int width, int height, int levels)
    {
        var device = Device();
        Assert.Equal(0, device.CreateTexture(width, height, levels, 0, format, 1, out var texture));
        int count = texture!.GetLevelCount();
        Assert.Equal(levels == 0 ? 6 : levels, count);
        for (int level = 0; level < count; level++)
        {
            var bits = texture.LockRect(level, out int pitch).Span;
            Assert.Equal(EnbOpenGlDX8Texture.Pitch(format, Math.Max(1, width >> level)), pitch);
            Assert.Equal(pitch * EnbOpenGlDX8Texture.Rows(format, Math.Max(1, height >> level)), bits.Length);
            Assert.Equal(-1, bits.IndexOfAnyExcept((byte)0)); // nobody wrote it yet: not a level before it either
            bits.Fill((byte)(level + 1));
        }
        for (int level = 0; level < count; level++) Assert.Equal(-1, texture.LockRect(level, out _).Span.IndexOfAnyExcept((byte)(level + 1)));
        texture.Release();

        Assert.Equal(0, device.CreateCubeTexture(16, 0, 0, format, 2, out var cube));
        for (int i = 0; i < 2; i++)
            for (uint face = 0; face < 6; face++)
                for (uint level = 0; level < 5; level++)
                {
                    cube!.GetCubeMapSurface(face, level, out var surface);
                    var bits = surface!.LockRect(null, 0, out int pitch).Span;
                    Assert.Equal(pitch * EnbOpenGlDX8Texture.Rows(format, 16 >> (int)level), bits.Length);
                    byte own = (byte)(1 + face * 5 + level);
                    Assert.Equal(-1, bits.IndexOfAnyExcept(i == 0 ? (byte)0 : own));
                    bits.Fill(own);
                    surface.Release();
                }
        cube!.Release();
    }

    /// <summary>A locked rectangle begins at its first pixel, or its first block of 4 x 4, and has the pitch of the whole level.</summary>
    [Fact]
    public void A_rectangle_begins_at_its_first_pixel()
    {
        var device = Device();
        foreach (var (format, at) in new[] { (EnbOpenGlDX8Texture.X8R8G8B8, 8 * 32 * 4 + 4 * 4), (EnbOpenGlDX8Texture.R5G6B5, 8 * 32 * 2 + 4 * 2), (EnbOpenGlDX8Texture.Dxt1, 2 * 64 + 8), (EnbOpenGlDX8Texture.Dxt5, 2 * 128 + 16) })
        {
            var rect = new EnbD3DXRect(4, 8, 12, 16);
            device.CreateTexture(64, 64, 2, 0, format, 1, out var texture);
            var level = texture!.GetSurfaceLevel(1);
            level.LockRect(null, 0, out int whole).Span[at] = 77;
            Assert.Equal((77, whole), (level.LockRect(rect, 0, out int pitch).Span[0], pitch));
            level.Release();
            texture.Release();
            device.CreateCubeTexture(64, 2, 0, format, 1, out var cube);
            cube!.GetCubeMapSurface(5, 1, out var face);
            face!.LockRect(null, 0, out whole).Span[at] = 78;
            Assert.Equal((78, whole), (face.LockRect(rect, 0, out pitch).Span[0], pitch));
            face.Release();
            cube.Release();
        }
    }

    [Fact]
    public void A_texture_costs_the_heap_its_few_objects_and_leaves_no_block()
    {
        var device = Device();
        int live = EnbNativeBlock.LiveOfThread;
        long Bytes(Action make)
        {
            make();
            long before = GC.GetAllocatedBytesForCurrentThread();
            make();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        IEnbDX8Texture? texture = null;
        IEnbDX8CubeTexture? cube = null;
        IEnbDX8VertexBuffer? vertices = null;
        IEnbDX8IndexBuffer? indices = null;
        // The one that made 348,624 bytes in a frame, and one eight times as large.
        long small = Bytes(() => { texture?.Release(); device.CreateTexture(256, 256, 4, 0, EnbOpenGlDX8Texture.X8R8G8B8, 1, out texture); });
        texture!.Release();
        texture = null;
        long large = Bytes(() => { texture?.Release(); device.CreateTexture(1024, 512, 4, 0, EnbOpenGlDX8Texture.X8R8G8B8, 1, out texture); });
        Assert.Equal(small, large);
        Assert.InRange(small, 1, 400);
        Assert.InRange(Bytes(() => { cube?.Release(); device.CreateCubeTexture(256, 1, 0, EnbOpenGlDX8Texture.X8R8G8B8, 1, out cube); }), 1, 600);
        Assert.InRange(Bytes(() => { vertices?.Release(); device.CreateVertexBuffer(100000, 0, 0, 1, out vertices); }), 1, 160);
        Assert.InRange(Bytes(() => { indices?.Release(); device.CreateIndexBuffer(100000, 0, 0x65, 1, out indices); }), 1, 160);
        Assert.Equal(live + 4, EnbNativeBlock.LiveOfThread);

        // A level that is held keeps the texture and its bytes; the last release frees them.
        var level = texture!.GetSurfaceLevel(1);
        texture.Release();
        level.LockRect(null, 0, out _).Span[5] = 9;
        Assert.Equal(9, level.LockRect(null, 0, out _).Span[5]);
        level.UnlockRect();
        Assert.Equal(live + 4, EnbNativeBlock.LiveOfThread);
        level.Release();
        Assert.Equal(live + 3, EnbNativeBlock.LiveOfThread);
        Assert.True(level.LockRect(new EnbD3DXRect(1, 1, 2, 2), 0, out _).IsEmpty);
        cube!.Release();
        vertices!.Release();
        indices!.Release();
        Assert.Equal(live, EnbNativeBlock.LiveOfThread);
        Assert.Equal(EnbD3DX.InvalidCall, vertices.Lock(0, 4, out _, 0));

        // Direct3D gives no bits of what only the card writes: no block for them.
        device.CreateTexture(64, 64, 1, EnbOpenGlDX8Texture.UsageRenderTarget, EnbOpenGlDX8Texture.A8R8G8B8, 0, out var target);
        Assert.Equal((live, true), (EnbNativeBlock.LiveOfThread, target!.LockRect(0, out _).IsEmpty));
        target.Release();
    }

    /// <summary>1555 is turned word by word on its way to GL: with no bytes it read through null.</summary>
    [Theory]
    [InlineData(EnbOpenGlDX8Texture.A1R5G5B5)]
    [InlineData(EnbOpenGlDX8Texture.X8R8G8B8)]
    [InlineData(EnbOpenGlDX8Texture.Dxt1)]
    public void A_released_texture_is_not_unlocked(uint format)
    {
        var device = Device();
        device.CreateTexture(16, 16, 1, 0, format, 1, out var texture);
        var level = texture!.GetSurfaceLevel(0);
        device.CreateCubeTexture(16, 1, 0, format, 1, out var cube);
        cube!.GetCubeMapSurface(2, 0, out var face);
        var saved = EnbRetailReport.DiagnosticManager;
        int told = 0;
        EnbRetailReport.DiagnosticManager = (_, _, _, _, _, _) => told++;
        try
        {
            level.UnlockRect();
            face!.UnlockRect();
            Assert.Equal(0, told);
            level.Release();
            face.Release();
            Assert.Equal((0u, 0u), (texture.Release(), cube.Release()));
            texture.UnlockRect(0);
            level.UnlockRect();
            face.UnlockRect();
            Assert.Equal(3, told);
        }
        finally { EnbRetailReport.DiagnosticManager = saved; }
    }

    [Fact]
    public void What_has_no_memory_is_refused_as_Direct3D_refuses_it()
    {
        var device = Device();
        int made = EnbNativeBlock.MadeByThread;
        Assert.Equal(OutOfVideoMemory, device.CreateTexture(32768, 32768, 1, 0, EnbOpenGlDX8Texture.X8R8G8B8, 1, out var texture)); // 4 GB
        Assert.Null(texture);
        Assert.Equal(OutOfVideoMemory, device.CreateVertexBuffer(0, 0, 0, 1, out var vertices));
        Assert.Equal(OutOfVideoMemory, device.CreateIndexBuffer(0, 0, 0x65, 1, out var indices));
        Assert.Equal((null, null, made), (vertices, indices, EnbNativeBlock.MadeByThread));
    }

    [Fact]
    public void What_nobody_released_is_freed_when_it_is_collected()
    {
        var device = Device();
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        EnbNativeBlock[] Make()
        {
            device.CreateTexture(8, 8, 1, 0, EnbOpenGlDX8Texture.X8R8G8B8, 1, out var texture);
            device.CreateCubeTexture(8, 1, 0, EnbOpenGlDX8Texture.X8R8G8B8, 1, out var cube);
            device.CreateVertexBuffer(64, 0, 0, 1, out var vertices);
            cube!.GetCubeMapSurface(0, 0, out var face);
            return [Block(texture!), Block(cube), Block(vertices!)]; // the blocks, not who owns them
        }
        static EnbNativeBlock Block(object owner) => (EnbNativeBlock)owner.GetType().GetField("_bytes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(owner)!;
        var blocks = Make();
        for (int i = 0; i < 20 && blocks.Any(b => b.Length > 0); i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.All(blocks, b => Assert.Equal(0, b.Length));
    }
}
