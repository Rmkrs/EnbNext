using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>009A2050's DXT5 source, one block per call, with the endpoint shift through ConvertRgbToHsl 00490150 /
/// 0048F3A0 / ConvertHslToRgb 004902D0. Expected values are worked by hand from the asm (alpha values by the /7 and /5
/// sums, the thirds by * 85 &gt;&gt; 8 with the XOR merge, the shift in asm order with every x87 result rounded to
/// float).</summary>
public sealed class EnbDdsConvertDxt5Tests
{
    private static readonly float[] NoShift = [0f, 0f, 0f];

    private static uint[] Dwords(byte[] d, int pitch, int row) => [.. Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(row * pitch + i * 4)))];

    // A 4 x 4 DXT5 image: alpha endpoints a0 / a1, the 48 index bits, colour endpoints c0 / c1 and the colour index
    // bytes.
    private static EnbDdsImage Dxt5(byte a0, byte a1, ulong alphaBits, ushort c0, ushort c1, params byte[] rows)
    {
        var data = new byte[16];
        (data[0], data[1]) = (a0, a1);
        for (int i = 0; i < 6; i++) data[2 + i] = (byte)(alphaBits >> (8 * i));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(8), c0);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(10), c1);
        rows.CopyTo(data.AsSpan(12));
        var image = (EnbDdsImage)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbDdsImage));
        (image.Width, image.Height, image.Format, image.Data, image.LevelOffsets, image.LevelSizes) = (4, 4, 0x18, data, [0], [16]);
        return image;
    }

    private static ushort[] Words(byte[] d) => [.. Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(i * 2)))];

    [Fact]
    public void Dxt5EightAlphaBlockToA8R8G8B8AndTheSixteenBitWriters()
    {
        // a0 255 > a1 0: 255, 0, 1533 / 7 = 219, 1278 / 7 = 182, 1023 / 7 = 146, 768 / 7 = 109, 513 / 7 = 73, 258 / 7 = 36.
        // Indices 0..7 over rows 0 and 1 (0xFAC688), 0 after; colour row 0 = 0, 1, 2, 3, the others c0.
        var image = Dxt5(0xFF, 0x00, 0xFAC688, 0xF800, 0x001F, 0xE4, 0, 0, 0);
        var dst = new byte[16 * 4];
        Assert.True(image.ConvertBlock(dst, 16, 2, 0, 0, 0, NoShift));
        Assert.Equal(new uint[] { 0xFFF80000, 0x000000F8, 0xDBA40052, 0xB65200A4 }, Dwords(dst, 16, 0));
        Assert.Equal(new uint[] { 0x92F80000, 0x6DF80000, 0x49F80000, 0x24F80000 }, Dwords(dst, 16, 1));
        Assert.Equal(new uint[] { 0xFFF80000, 0xFFF80000, 0xFFF80000, 0xFFF80000 }, Dwords(dst, 16, 3));
        var w1555 = new byte[8 * 4];
        image.ConvertBlock(w1555, 8, 6, 0, 0, 0, NoShift);
        Assert.Equal(new ushort[] { 0xFC00, 0x001F, 0xD00A, 0xA814 }, Words(w1555));
        var w4444 = new byte[8 * 4];
        image.ConvertBlock(w4444, 8, 7, 0, 0, 0, NoShift);
        Assert.Equal(new ushort[] { 0xFF00, 0x000F, 0xDA05, 0xB50A }, Words(w4444));
        // Format 5 (slot 4 of 009A34BC) is 0099B190: nothing written; the alpha AND still decides the result.
        var none = new byte[16 * 4];
        Assert.True(image.ConvertBlock(none, 16, 5, 0, 0, 0, NoShift));
        Assert.All(none, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Dxt5SixAlphaBlockHasZeroAndOpaqueAndAnOpaqueBlockGivesFalse()
    {
        // a0 10 <= a1 200: 10, 200, 242 / 5 = 48, 432 / 5 = 86, 622 / 5 = 124, 812 / 5 = 162, 0, 0xFF; indices
        // 2, 3, 4, 5 | 6, 7, 0, 0 (0x3EB1A); black endpoints.
        var image = Dxt5(10, 200, 0x3EB1A, 0, 0, 0, 0, 0, 0);
        var dst = new byte[16 * 4];
        Assert.True(image.ConvertBlock(dst, 16, 2, 0, 0, 0, NoShift));
        Assert.Equal(new uint[] { 0x30000000, 0x56000000, 0x7C000000, 0xA2000000 }, Dwords(dst, 16, 0));
        Assert.Equal(new uint[] { 0x00000000, 0xFF000000, 0x0A000000, 0x0A000000 }, Dwords(dst, 16, 1));
        var opaque = Dxt5(0xFF, 0xFF, 0, 0xF800, 0x001F, 0xE4, 0, 0, 0);
        Assert.False(opaque.ConvertBlock(dst, 16, 2, 0, 0, 0, NoShift));
        Assert.Equal(new uint[] { 0xFFF80000, 0xFF0000F8, 0xFFA40052, 0xFF5200A4 }, Dwords(dst, 16, 0));
    }

    [Fact]
    public void Dxt5ShiftedEndpointsGoThroughRgbToHslAndBack()
    {
        // Worked in asm order (every x87 result rounded to float): red 0xF8 is h 0, s 1, l 0.972549; + (120, -0.25,
        // 0.1) gives h 120, s 0.75, l 1 (0048F3A0), so rgb (0.25, 1, 0.25) and the chop repack 0x003FFF3F; green 0xFC
        // the same to h 240: 0x003F3FFF. Thirds by * 85 >> 8: 0x003EBE7E and 0x003E7EBE.
        var image = Dxt5(0xFF, 0xFF, 0, 0xF800, 0x07E0, 0xE4, 0, 0, 0);
        var dst = new byte[16 * 4];
        Assert.False(image.ConvertBlock(dst, 16, 2, 0, 0, 0, [120f, -0.25f, 0.1f]));
        Assert.Equal(new uint[] { 0xFF3FFF3F, 0xFF3F3FFF, 0xFF3EBE7E, 0xFF3E7EBE }, Dwords(dst, 16, 0));
        // Blue 0xF8 (h 240 - 90 = 150, s 1.5 -> 1, l 0.772549): 0x0000C562; grey 0x80 has s 0, so h -1 keeps its hue
        // and saturation (only l = -0.2 + l), h -1 + 360 = 359, and s 0 gives r = g = b = l: 0x004D4D4D.
        var other = Dxt5(0xFF, 0xFF, 0, 0x001F, 0x8410, 0xE4, 0, 0, 0);
        other.ConvertBlock(dst, 16, 2, 0, 0, 0, [-90f, 0.5f, -0.2f]);
        Assert.Equal(new uint[] { 0xFF00C562, 0xFF4D4D4D, 0xFF199C5A, 0xFF337453 }, Dwords(dst, 16, 0));
    }

    [Fact]
    public void TheHslHelpersFollowTheirAsm()
    {
        Span<float> hsl = [7f, 7f, 7f];
        EnbHslAdjust.ConvertRgbToHsl(hsl, [0.5f, 0.5f, 0.5f]);
        Assert.Equal(new[] { -1f, 0f, 0.5f }, hsl.ToArray());
        EnbHslAdjust.ConvertRgbToHsl(hsl, [1f, 0f, 0.5f]);
        // (g - b) / delta = -0.5, * 60 = -30, + 360.
        Assert.Equal(new[] { 330f, 1f, 1f }, hsl.ToArray());
        Span<float> rgb = [9f, 9f, 9f];
        EnbHslAdjust.ConvertHslToRgb(rgb, [360f, 1f, 1f]);
        Assert.Equal(new[] { 1f, 0f, 0f }, rgb.ToArray());
        EnbHslAdjust.ConvertHslToRgb(rgb, [400f, 1f, 1f]);
        // 400 / 60 floors to 6: rgb is left as it was.
        Assert.Equal(new[] { 1f, 0f, 0f }, rgb.ToArray());
        Assert.Equal(0f, EnbHslAdjust.Clamp(float.NaN, 0f, 1f));
        Assert.Equal(1f, EnbHslAdjust.Clamp(1.5f, 0f, 1f));
        Assert.Equal(0.25f, EnbHslAdjust.Clamp(0.25f, 0f, 1f));
    }
}
