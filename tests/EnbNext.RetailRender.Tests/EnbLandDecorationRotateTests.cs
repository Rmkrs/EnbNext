using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The ".s" turn of 0047A2F0 (0047B2B7..0047B76E) and the CRT acos 00A26B20 it calls. Every expectation is the float
/// bits worked per x87 step in float32 from the asm: PC 24 bits, acos as (1 + x) * (1 - x), FSQRT, FPATAN, the half angle
/// FMUL 0.5 then FSTP float, FSIN / FCOS stored as floats.</summary>
public sealed class EnbLandDecorationRotateTests
{
    private static float F(uint bits) => BitConverter.UInt32BitsToSingle(bits);

    private static uint[] Bits(EnbMatrix3D m) =>
    [
        Bit(m.M11), Bit(m.M12), Bit(m.M13), Bit(m.M14), Bit(m.M21), Bit(m.M22), Bit(m.M23), Bit(m.M24),
        Bit(m.M31), Bit(m.M32), Bit(m.M33), Bit(m.M34),
    ];

    private static uint Bit(float v) => BitConverter.SingleToUInt32Bits(v);

    [Fact]
    public void TheCrtAcosRoundsItsSquareRootTo24Bits()
    {
        // acos(0.8f): the 24-bit sqrt((1 + x)(1 - x)) puts the half angle one ulp under Math.Acos's.
        Assert.Equal(0x3EA4BC7Cu, Bit((float)(EnbX87.CrtAcos(0.8f) * 0.5)));
        Assert.Equal(0x3EA4BC7Du, Bit((float)(Math.Acos(0.8f) * 0.5)));
        Assert.Equal(0.0, EnbX87.CrtAcos(1f));
        Assert.Equal(Math.PI, EnbX87.CrtAcos(-1f));
        Assert.True(double.IsNaN(EnbX87.CrtAcos(1.5f)));
        Assert.True(double.IsNaN(EnbX87.CrtAcos(float.NaN)));
    }

    [Fact]
    public void TheSlopeOf36Point87DegreesTurnsBitExact()
    {
        var m = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f };
        EnbLandDecorations.Rotate(ref m, new Vector3(0f, 0.6f, 0.8f));
        Assert.Equal(new uint[]
        {
            0x3F6F9DB3, 0x00000000, 0x00000000, 0x00000000, 0x00000000, 0x3F5D2F1B, 0x3EB851EB, 0x3FE66667,
            0x00000000, 0xBEB851EB, 0x3F5D2F1B, 0x4019999A,
        }, Bits(m));
    }

    [Fact]
    public void AFortyFiveDegreeSlopeUnderATurnedBaseTurnsBitExact()
    {
        var m = new EnbMatrix3D { M11 = 0.8f, M12 = -0.6f, M14 = 5f, M21 = 0.6f, M22 = 0.8f, M24 = 6f, M33 = 1f, M34 = 7f };
        float k = F(0x3F3504F3);
        EnbLandDecorations.Rotate(ref m, new Vector3(-k, 0f, k));
        Assert.Equal(new uint[]
        {
            0x3F1FCFC4, 0xBEEFB7A8, 0xBF000000, 0x40383C4A, 0x3F0E5A58, 0x3F3DCDCA, 0x00000000, 0x40C00000,
            0x3ECCCCCD, 0xBE99999A, 0x3F47C3B6, 0x4111F0EE,
        }, Bits(m));
    }

    [Fact]
    public void ASkewSlopeUnderATiltedBaseTurnsBitExact()
    {
        var m = new EnbMatrix3D { M11 = 0.8f, M13 = 0.6f, M14 = 1f, M22 = 1f, M24 = 2f, M31 = -0.6f, M33 = 0.8f, M34 = 3f };
        EnbLandDecorations.Rotate(ref m, new Vector3(0.48f, -0.6f, 0.64f));
        Assert.Equal(new uint[]
        {
            0x3F3FB15C, 0x3E5D2F19, 0x3F04B5DD, 0x401C28F6, 0x00000000, 0x3F5D2F1B, 0xBEB851EA, 0x3E4CCCC8,
            0xBF0FC505, 0x3E9374BB, 0x3F30F27C, 0x409D70A4,
        }, Bits(m));
    }
}
