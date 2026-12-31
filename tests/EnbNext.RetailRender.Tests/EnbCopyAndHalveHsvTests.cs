using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>0099B250 with an hsv shift: only the 2x2 averages written to the next level change, by 004904B0 between the
/// 1/255 unpack and the chop repack (EnbHslAdjust.AdjustArgb).</summary>
public sealed class EnbCopyAndHalveHsvTests
{
    private static readonly float[] Shift = [40f, -0.25f, 0.1f];

    private static uint Average(uint a, uint b, uint c, uint d)
        => (a >> 2 & 0x3F3F3F3F) + (b >> 2 & 0x3F3F3F3F) + (c >> 2 & 0x3F3F3F3F) + (d >> 2 & 0x3F3F3F3F);

    [Fact]
    public void TheFormat2PathShiftsTheAverageOnly()
    {
        uint[] pixels = [0x80FF4020, 0xC0103050, 0xFF8090A0, 0x40206080];
        var src = new byte[16];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteUInt32LittleEndian(src.AsSpan(i * 4), pixels[i]);
        var dst = new byte[16];
        var next = new byte[4];
        EnbTextureLoadTask.CopyAndHalve(2, 2, dst, 8, 2, src, 8, 2, next, 4, Shift);
        Assert.Equal(src, dst);
        uint average = Average(pixels[0], pixels[1], pixels[2], pixels[3]);
        uint expected = EnbHslAdjust.AdjustArgb(average, Shift);
        Assert.NotEqual(average, expected);
        Assert.Equal(expected, BinaryPrimitives.ReadUInt32LittleEndian(next));
    }

    [Fact]
    public void TheOtherFormatPathShiftsTheAverageBeforeThePack()
    {
        // A4R4G4B4 in and out.
        ushort[] pixels = [0xF312, 0xE645, 0xD978, 0xCCAB];
        var src = new byte[8];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteUInt16LittleEndian(src.AsSpan(i * 2), pixels[i]);
        var dst = new byte[8];
        var next = new byte[2];
        EnbTextureLoadTask.CopyAndHalve(2, 2, dst, 4, 7, src, 4, 7, next, 2, Shift);
        Assert.Equal(src, dst);
        static uint Unpack(int v) => (uint)((v >> 8 & 0xF0) << 24 | (v >> 4 & 0xF0) << 16 | (v & 0xF0) << 8 | (v << 4 & 0xF0));
        uint shifted = EnbHslAdjust.AdjustArgb(Average(Unpack(pixels[0]), Unpack(pixels[1]), Unpack(pixels[2]), Unpack(pixels[3])), Shift);
        int packed = (int)((shifted >> 24 & 0xF0) << 8 | (shifted >> 16 & 0xF0) << 4 | (shifted >> 8 & 0xF0) | (shifted & 0xFF) >> 4);
        Assert.Equal(packed, next[0] | next[1] << 8);
    }

    [Fact]
    public void AZeroShiftLeavesTheAverage()
    {
        uint[] pixels = [0x80FF4020, 0xC0103050, 0xFF8090A0, 0x40206080];
        var src = new byte[16];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteUInt32LittleEndian(src.AsSpan(i * 4), pixels[i]);
        var next = new byte[4];
        EnbTextureLoadTask.CopyAndHalve(2, 2, new byte[16], 8, 2, src, 8, 2, next, 4, [0f, 0f, 0f]);
        Assert.Equal(Average(pixels[0], pixels[1], pixels[2], pixels[3]), BinaryPrimitives.ReadUInt32LittleEndian(next));
    }
}
