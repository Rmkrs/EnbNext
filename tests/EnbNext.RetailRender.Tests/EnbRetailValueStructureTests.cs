using System.Runtime.InteropServices;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbRetailValueStructureTests
{
    [Fact]
    public void SizesAndOffsetsMatchRetail()
    {
        Assert.Equal(0x30, Marshal.SizeOf<EnbMatrix3D>());
        Assert.Equal(0x10, Marshal.SizeOf<EnbSphereClass>());
        Assert.Equal(0x18, Marshal.SizeOf<EnbAABoxClass>());
        Assert.Equal(0xC, (int)Marshal.OffsetOf<EnbMatrix3D>(nameof(EnbMatrix3D.M14)));
        Assert.Equal(0x1C, (int)Marshal.OffsetOf<EnbMatrix3D>(nameof(EnbMatrix3D.M24)));
        Assert.Equal(0x2C, (int)Marshal.OffsetOf<EnbMatrix3D>(nameof(EnbMatrix3D.M34)));
        Assert.Equal(0xC, (int)Marshal.OffsetOf<EnbSphereClass>(nameof(EnbSphereClass.Radius)));
        Assert.Equal(0xC, (int)Marshal.OffsetOf<EnbAABoxClass>(nameof(EnbAABoxClass.Extent)));
    }

    [Fact]
    public void IdentityIsComparedBitForBit()
    {
        Assert.True(EnbMatrix3D.Identity.IsIdentityBits());
        var negativeZero = EnbMatrix3D.Identity; negativeZero.M12 = -0.0f;
        Assert.False(negativeZero.IsIdentityBits());
        var nudged = EnbMatrix3D.Identity; nudged.M24 = 1e-7f;
        Assert.False(nudged.IsIdentityBits());
    }
}
