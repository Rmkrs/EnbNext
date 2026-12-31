using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbDdsImageTests
{
    // The level sizes the quartering rule gives (quartered only while over 16).
    private static int[] Sizes(int w, int h, int perBlock, int count)
    {
        var sizes = new int[count];
        int size = h / 4 * (w / 4) * perBlock;
        for (int i = 0; i < count; i++)
        {
            sizes[i] = size;
            if (size > 16) size >>= 2;
        }
        return sizes;
    }

    internal static byte[] Dds(uint fourCC, int w, int h, int mips, int perBlock)
    {
        var header = new byte[0x7C];
        BinaryPrimitives.WriteInt32LittleEndian(header, 0x7C);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(8), h);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(0xC), w);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(0x18), mips);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(0x50), fourCC);
        int total = Sizes(w, h, perBlock, mips).Sum();
        byte[] data = [.. Enumerable.Range(0, total).Select(i => (byte)(i * 7 + 3))];
        return [.. "DDS "u8.ToArray(), .. header, .. data];
    }

    private const uint Dxt1 = 0x31545844, Dxt3 = 0x33545844, Dxt5 = 0x35545844;

    private static (EnbDdsImage Image, TestFileFactory Factory, byte[] File) Open(uint fourCC, int reduction, int mips = 7)
    {
        var factory = new TestFileFactory();
        var file = Dds(fourCC, 64, 64, mips, fourCC == Dxt1 ? 8 : 16);
        factory.Files["a.dds"] = new ByteFile(file);
        return (new EnbDdsImage(factory, "a.tga", reduction), factory, file);
    }

    [Fact]
    public void TheHeaderGivesTheKeptLevels()
    {
        var (image, factory, file) = Open(Dxt1, 0);
        Assert.Equal("a.dds", image.Path);
        Assert.Contains("a.dds", factory.Asked);
        Assert.Equal((0x14, 5, 64, 64, 64, 64, file.Length), (image.Format, image.Levels, image.Width, image.Height,
            image.FullWidth, image.FullHeight, image.FileSize));
        var sizes = Sizes(64, 64, 8, 5);
        Assert.Equal(sizes, image.LevelSizes!);
        Assert.Equal([0, sizes[0], sizes[0] + sizes[1], sizes[0] + sizes[1] + sizes[2], sizes[..4].Sum()], image.LevelOffsets!);
        Assert.Equal(factory.Asked.Count, factory.Returned);
        Assert.True(image.LoadData());
        Assert.Equal(file.AsSpan(4 + 0x7C).ToArray(), image.Data.ToArray());
        Assert.False(image.LoadData());
    }

    [Fact]
    public void AReductionDropsTheLargestLevels()
    {
        var (image, _, file) = Open(Dxt1, 1);
        Assert.Equal((4, 32, 32, 1), (image.Levels, image.Width, image.Height, image.Reduction));
        Assert.Equal(Sizes(64, 64, 8, 7)[1], image.LevelSizes![0]);
        Assert.True(image.LoadData());
        Assert.Equal(file[4 + 0x7C + Sizes(64, 64, 8, 1)[0]], image.Data.Span[0]);
        var (small, _, _) = Open(Dxt1, 9);
        Assert.Equal((1, 8), (small.Levels, small.Reduction));
    }

    [Fact]
    public void CopyLevelCopiesOrWidensDxt1()
    {
        var (image, _, _) = Open(Dxt1, 0);
        Assert.True(image.LoadData());
        Assert.Equal((64, 64, 4, 4), (image.LevelWidth(0), image.LevelHeight(0), image.LevelWidth(5), image.LevelHeight(9)));
        var same = new byte[2048];
        image.CopyLevel(0, 0x14, 64, 64, same, 128, Vector3.Zero);
        Assert.Equal(image.Data.Span[..2048].ToArray(), same);
        var wide = new byte[4096];
        image.CopyLevel(0, 0x15, 64, 64, wide, 256, Vector3.Zero);
        for (int block = 0; block < 256; block++)
        {
            Assert.Equal(Enumerable.Repeat((byte)0xFF, 8), wide.AsSpan(block * 16, 8).ToArray());
            Assert.Equal(image.Data.Slice(block * 8, 8).ToArray(), wide.AsSpan(block * 16 + 8, 8).ToArray());
        }
        var none = new byte[2048];
        image.CopyLevel(0, 0x14, 32, 64, none, 64, Vector3.Zero);
        Assert.All(none, b => Assert.Equal(0, b));
        // Another format converts block by block through 009A2050 (EnbDdsConvertTests).
        var rgb = new byte[64 * 64 * 3];
        image.CopyLevel(0, 1, 64, 64, rgb, 192, Vector3.Zero);
        Assert.Contains(rgb, b => b != 0);
        var shifted = new byte[2048];
        image.CopyLevel(0, 0x14, 64, 64, shifted, 128, new Vector3(30f, 0, 0));
        for (int block = 0; block < 256; block++)
        {
            uint colours = BinaryPrimitives.ReadUInt32LittleEndian(image.Data.Span[(block * 8)..]);
            Assert.Equal(AdjustedEndpoints(colours, [30f, 0, 0]), BinaryPrimitives.ReadUInt32LittleEndian(shifted.AsSpan(block * 8)));
            Assert.Equal(image.Data.Slice(block * 8 + 4, 4).ToArray(), shifted.AsSpan(block * 8 + 4, 4).ToArray());
        }
    }

    // 009A0D30's endpoint pair as traced: high half first, each 565 colour expanded, adjusted, packed back from the bytes.
    private static uint AdjustedEndpoints(uint colours, float[] adj)
    {
        static uint Expand(uint c) => (c & 0xF800) << 8 | (c & 0x7E0) << 5 | (c & 0x1F) << 3;
        uint c1 = EnbHslAdjust.AdjustArgb(Expand(colours >> 16), adj), c0 = EnbHslAdjust.AdjustArgb(Expand(colours & 0xFFFF), adj);
        uint hi = (((c1 >> 16 & 0xF8) << 5 | (c1 >> 8 & 0xFC)) << 6 | (c1 & 0xF8)) << 13;
        uint lo = ((c0 >> 16 & 0xF8) << 5 | (c0 >> 8 & 0xFC)) << 3 | (c0 & 0xFF) >> 3;
        return hi | lo;
    }

    [Fact]
    public void ShiftedDxt3WritesNothingAndShiftedDxt5AdjustsItsColours()
    {
        var (dxt3, _, _) = Open(Dxt3, 0);
        Assert.True(dxt3.LoadData());
        var dst = new byte[4096];
        dxt3.CopyLevel(0, 0x16, 64, 64, dst, 256, new Vector3(0.1f, 0, 0));
        Assert.All(dst, b => Assert.Equal(0, b));
        var (dxt5, _, _) = Open(Dxt5, 0);
        Assert.True(dxt5.LoadData());
        var shifted = new byte[4096];
        dxt5.CopyLevel(0, 0x18, 64, 64, shifted, 256, new Vector3(0, 0.2f, 0));
        for (int block = 0; block < 256; block++)
        {
            Assert.Equal(dxt5.Data.Slice(block * 16, 8).ToArray(), shifted.AsSpan(block * 16, 8).ToArray());
            uint colours = BinaryPrimitives.ReadUInt32LittleEndian(dxt5.Data.Span[(block * 16 + 8)..]);
            Assert.Equal(AdjustedEndpoints(colours, [0, 0.2f, 0]), BinaryPrimitives.ReadUInt32LittleEndian(shifted.AsSpan(block * 16 + 8)));
            Assert.Equal(dxt5.Data.Slice(block * 16 + 12, 4).ToArray(), shifted.AsSpan(block * 16 + 12, 4).ToArray());
        }
    }
}
