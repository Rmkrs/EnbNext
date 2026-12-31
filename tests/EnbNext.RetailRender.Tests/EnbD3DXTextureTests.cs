namespace EnbNext.RetailRender.Tests;

/// <summary>D3DXFilterTexture 008E4435 over D3DXLoadSurfaceFromSurface 008E41E3, D3DXLoadSurfaceFromMemory 008E3B36, the
/// blit 008EC251 and the L8 codec 008F1E74 / 008F3B04 / 008F2BEE (dither tables read from the installed client.exe).
/// Expected bytes are worked out from the asm: the 8-bit box fast path 008EA5F4 is (p00 + p01 + p10 + p11 + 2) &gt;&gt; 2;
/// the float path of 008EB0B4 averages b * (1/255) as (((p01 + p00) + p10) + p11) * 0.25 and 008F2BEE writes chop(((v *
/// 0.2125 + v * 0.0721) + v * 0.7154) * 255 + table[(y &amp; 3) * 8 + (x &amp; 3)]), all in float.</summary>
public sealed class EnbD3DXTextureTests
{
    private const uint L8 = 0x32;

    /// <summary>An 8-bit texture with one byte array per level and a padded pitch (width + 3).</summary>
    private sealed class ByteTexture : IEnbDX8Texture
    {
        public Memory<byte> LockRect(int level, out int pitch) => throw new NotSupportedException();
        public readonly byte[][] Levels;
        public readonly int[] Widths, Heights;
        public readonly uint Format;
        public readonly List<string> Calls = [];
        public int Gets, Releases;

        public ByteTexture(int width, int height, int levels, uint format = L8)
        {
            Format = format;
            Levels = new byte[levels][];
            Widths = new int[levels];
            Heights = new int[levels];
            for (int l = 0; l < levels; l++)
            {
                Widths[l] = Math.Max(1, width >> l);
                Heights[l] = Math.Max(1, height >> l);
                Levels[l] = new byte[Pitch(l) * Heights[l]];
            }
        }

        public int Pitch(int level) => Widths[level] + 3;
        public byte[] Pixels(int level)
        {
            var o = new byte[Widths[level] * Heights[level]];
            for (int y = 0; y < Heights[level]; y++)
                for (int x = 0; x < Widths[level]; x++) o[y * Widths[level] + x] = Levels[level][y * Pitch(level) + x];
            return o;
        }
        public void Fill(int level, params byte[] pixels)
        {
            for (int y = 0; y < Heights[level]; y++)
                for (int x = 0; x < Widths[level]; x++) Levels[level][y * Pitch(level) + x] = pixels[y * Widths[level] + x];
        }

        public int Refs = 1;
        public uint AddRef() => (uint)++Refs;
        public uint Release() => (uint)--Refs;
        public Span<byte> LockRect(int level) => Levels[level];
        public void UnlockRect(int level) { }
        public int GetLevelCount() => Levels.Length;
        public EnbDX8SurfaceDesc GetLevelDesc(int level) => new() { Format = Format, Width = Widths[level], Height = Heights[level] };
        public IEnbDX8Surface GetSurfaceLevel(int level) { Gets++; return new Level(this, level); }

        private sealed class Level(ByteTexture owner, int level) : IEnbDX8Surface
        {
            public void AddRef() { }
            public EnbDX8SurfaceDesc GetDesc() => owner.GetLevelDesc(level);
            public void Release() => owner.Releases++;
            public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch)
            {
                pitch = owner.Pitch(level);
                owner.Calls.Add(rect is { } r ? $"lock {level} {r.Left},{r.Top},{r.Right},{r.Bottom} {flags:X}" : $"lock {level} whole {flags:X}");
                int at = rect is { } q ? q.Top * pitch + q.Left : 0;
                return owner.Levels[level].AsMemory(at);
            }
            public void UnlockRect() => owner.Calls.Add($"unlock {level}");
        }
    }

    private static ByteTexture Sample()
    {
        var t = new ByteTexture(4, 4, 3);
        t.Fill(0, 10, 11, 20, 21, 10, 11, 20, 21, 1, 2, 3, 4, 5, 6, 7, 8);
        return t;
    }

    [Fact]
    public void Box_filter_takes_the_byte_fast_path_level_by_level()
    {
        var t = Sample();
        Assert.Equal(0, EnbD3DXSurface.FilterTexture(t, null, 0, 5));
        Assert.Equal(new byte[] { 11, 21, 4, 6 }, t.Pixels(1));
        Assert.Equal(new byte[] { 11 }, t.Pixels(2));
        // each level loads from the previous one: the source locked read-only, the destination with flags 0
        Assert.Equal(new[]
        {
            "lock 0 0,0,4,4 10", "lock 1 0,0,2,2 0", "unlock 1", "unlock 0",
            "lock 1 0,0,2,2 10", "lock 2 0,0,1,1 0", "unlock 2", "unlock 1",
        }, t.Calls);
        Assert.Equal(3, t.Gets);
        Assert.Equal(3, t.Releases);
    }

    /// <summary>A level whose bits are too few throws: both surfaces of the step are given back.</summary>
    [Theory]
    [InlineData(1, 5u, 2)]
    [InlineData(2, 5u, 3)]
    [InlineData(2, 1u, 3)]
    public void A_level_that_throws_gives_its_surfaces_back(int level, uint filter, int gets)
    {
        var t = Sample();
        t.Levels[level] = [];
        var fault = Assert.ThrowsAny<Exception>(() => EnbD3DXSurface.FilterTexture(t, null, 0, filter));
        Assert.True((gets, gets) == (t.Gets, t.Releases), $"{t.Gets} {t.Releases} {fault}"); // it may be another fault than the one that is meant
    }

    [Fact]
    public void Default_filter_of_L8_is_box()
    {
        var t = Sample();
        Assert.Equal(0, EnbD3DXSurface.FilterTexture(t, null, uint.MaxValue, uint.MaxValue));
        Assert.Equal(new byte[] { 11, 21, 4, 6 }, t.Pixels(1));
        Assert.Equal(new byte[] { 11 }, t.Pixels(2));
    }

    [Fact]
    public void Dithered_box_takes_the_float_path_and_the_dither_table()
    {
        var t = Sample();
        Assert.Equal(0, EnbD3DXSurface.FilterTexture(t, null, 0, 0x80005));
        // 10.5 + 0.96875, 20.5 + 0.46875, 3.5 + 0.21875, 5.5 + 0.71875; then 10 + 0.96875
        Assert.Equal(new byte[] { 11, 20, 3, 6 }, t.Pixels(1));
        Assert.Equal(new byte[] { 10 }, t.Pixels(2));
    }

    [Fact]
    public void One_wide_box_takes_the_float_path_with_the_half_table()
    {
        var t = new ByteTexture(1, 4, 3);
        t.Fill(0, 7, 200, 13, 254);
        Assert.Equal(0, EnbD3DXSurface.FilterTexture(t, null, 0, 5));
        Assert.Equal(new byte[] { 104, 134 }, t.Pixels(1));
        Assert.Equal(new byte[] { 119 }, t.Pixels(2));
    }

    [Fact]
    public void Point_filter_samples_the_top_left_of_each_step()
    {
        var t = Sample();
        Assert.Equal(0, EnbD3DXSurface.FilterTexture(t, null, 0, 2));
        Assert.Equal(new byte[] { 10, 20, 1, 3 }, t.Pixels(1));
        Assert.Equal(new byte[] { 10 }, t.Pixels(2));
    }

    [Fact]
    public void No_filter_crops_every_level_from_the_source_level()
    {
        var t = Sample();
        Assert.Equal(0, EnbD3DXSurface.FilterTexture(t, null, 0, 1));
        Assert.Equal(new byte[] { 10, 11, 10, 11 }, t.Pixels(1));
        Assert.Equal(new byte[] { 10 }, t.Pixels(2));
        Assert.Equal(new[]
        {
            "lock 0 0,0,4,4 10", "lock 1 0,0,2,2 0", "unlock 1", "unlock 0",
            "lock 0 0,0,4,4 10", "lock 2 0,0,1,1 0", "unlock 2", "unlock 0",
        }, t.Calls);
        Assert.Equal(t.Gets, t.Releases);
    }

    [Fact]
    public void Same_size_load_with_a_colour_key_zeroes_the_key()
    {
        var src = new ByteTexture(2, 2, 1);
        src.Fill(0, 10, 0x80, 0x80, 200);
        var dst = new ByteTexture(2, 2, 1);
        int hr = EnbD3DXSurface.LoadSurfaceFromSurface(dst.GetSurfaceLevel(0), null, null, src.GetSurfaceLevel(0), null, null, 1, 0xFF808080);
        Assert.Equal(0, hr);
        Assert.Equal(new byte[] { 10, 0, 0, 200 }, dst.Pixels(0));
    }

    [Fact]
    public void Same_format_same_size_copies_the_rows()
    {
        var src = new ByteTexture(4, 4, 1);
        src.Fill(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);
        var dst = new ByteTexture(4, 4, 1);
        int hr = EnbD3DXSurface.LoadSurfaceFromSurface(dst.GetSurfaceLevel(0), null, new EnbD3DXRect(1, 1, 3, 3),
            src.GetSurfaceLevel(0), null, new EnbD3DXRect(2, 2, 4, 4), 5, 0);
        Assert.Equal(0, hr);
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 11, 12, 0, 0, 15, 16, 0, 0, 0, 0, 0 }, dst.Pixels(0));
    }

    [Fact]
    public void Bad_calls_give_invalid_call()
    {
        var t = Sample();
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DXSurface.FilterTexture(null, null, 0, 5));
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DXSurface.FilterTexture(t, null, 3, 5));
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DXSurface.FilterTexture(t, null, 0, 6));
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DXSurface.FilterTexture(t, null, 0, 0x100005));
        Assert.Equal(t.Gets, t.Releases);
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DXSurface.LoadSurfaceFromSurface(t.GetSurfaceLevel(1), null, null, t.GetSurfaceLevel(0), null,
            new EnbD3DXRect(0, 0, 5, 4), 5, 0));
        Assert.Equal(EnbD3DX.InvalidCall, EnbD3DXSurface.LoadSurfaceFromSurface(t.GetSurfaceLevel(1), null, new EnbD3DXRect(1, 0, 0, 1),
            t.GetSurfaceLevel(0), null, null, 5, 0));
    }

    [Fact]
    public void R3G3B2_filters_through_its_codec_and_box_fast_path()
    {
        // 008F5164 makes the R3G3B2 codec and 008EB0B4 takes 008EA4B5.
        var t = new ByteTexture(4, 4, 3, 0x1B);
        t.Levels[0].AsSpan().Fill(0xE3);
        Assert.Equal(0, EnbD3DXSurface.FilterTexture(t, null, 0, 5));
        Assert.Equal(0xE3, t.Levels[1][0]);
    }

    [Fact]
    public void A_box_load_that_is_not_two_to_one_reaches_the_general_filter()
    {
        var src = new ByteTexture(4, 4, 1);
        var dst = new ByteTexture(3, 3, 1);
        // 008E9299 resamples it (EnbD3DXResampleTests has the values).
        Assert.Equal(0, EnbD3DXSurface.LoadSurfaceFromSurface(dst.GetSurfaceLevel(0), null, null, src.GetSurfaceLevel(0), null, null, 5, 0));
    }
}
