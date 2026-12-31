namespace EnbNext.RetailRender.Tests;

public sealed class EnbFVFInfoClassTests
{
    [Fact]
    public void PositionNormalOneTextureSet()
    {
        var info = new EnbFVFInfoClass(0x112);
        Assert.Equal(0x112u, info.Fvf);
        Assert.Equal(32, info.Stride);
        Assert.Equal(0, info.PositionOffset);
        Assert.Equal(12, info.AfterPositionOffset);
        Assert.Equal(12, info.NormalOffset);
        Assert.Equal(24, info.TexCoordOffsets[0]);
        // Absent colours: the offsets run on (009BA5D0).
        Assert.Equal(24, info.DiffuseOffset); Assert.Equal(24, info.SpecularOffset);
    }

    [Fact]
    public void TheSortingLayout()
    {
        var info = new EnbFVFInfoClass(0x252);
        Assert.Equal(12, info.NormalOffset);
        Assert.Equal(24, info.DiffuseOffset);
        Assert.Equal(28, info.SpecularOffset);
        Assert.Equal(28, info.TexCoordOffsets[0]);
        Assert.Equal(36, info.TexCoordOffsets[1]);
        Assert.Equal(44, info.Stride);
    }

    [Fact]
    public void PositionAndDiffuse()
    {
        var info = new EnbFVFInfoClass(0x42);
        Assert.Equal(12, info.NormalOffset);
        Assert.Equal(12, info.DiffuseOffset);
        Assert.Equal(16, info.SpecularOffset);
        Assert.Equal(16, info.Stride);
    }

    [Fact]
    public void TextureSetsStepByTheirSize()
    {
        // XYZ | TEX2, set 0 three floats (size 1), set 1 one float (size 3): 009BA5D0 steps by 4 only when both bits of
        // 3 << n (n = 15..21) are set, else 8, so the offsets do not follow the sizes (the stride does).
        uint fvf = 0x202 | (1u << 16) | (3u << 18);
        var info = new EnbFVFInfoClass(fvf);
        Assert.Equal(new[] { 12, 20, 28, 36, 40, 48, 56, 64 }, info.TexCoordOffsets);
        Assert.Equal(28, info.Stride);
        Assert.Equal(28, EnbFVFInfoClass.ComputeStride(fvf));
    }

    [Fact]
    public void StrideOfOtherPositionTypesAndTheUnportedLayouts()
    {
        Assert.Equal(16 + 4, EnbFVFInfoClass.ComputeStride(0x44));
        Assert.Equal(20 + 12, EnbFVFInfoClass.ComputeStride(0x18));
        // 009BA5D0 lays out every position type: XYZRHW (4) has no bit 2, so the normal / colours start at 0; PSIZE is
        // not counted; XYZB4 | LASTBETA_UBYTE4 (0xC | 0x1000) puts 0x10 before the normal; fvf 0 keeps the stride given.
        var rhw = new EnbFVFInfoClass(0x44);
        Assert.Equal(0, rhw.AfterPositionOffset);
        Assert.Equal(0, rhw.DiffuseOffset);
        Assert.Equal(4, rhw.SpecularOffset);
        Assert.Equal(20, rhw.Stride);
        var psize = new EnbFVFInfoClass(0x22);
        Assert.Equal(12, psize.TexCoordOffsets[0]);
        Assert.Equal(16, psize.Stride);
        var blend = new EnbFVFInfoClass(0x100C);
        Assert.Equal(0, blend.AfterPositionOffset);
        Assert.Equal(0x10, blend.NormalOffset);
        var b5 = new EnbFVFInfoClass(0x0E);
        Assert.Equal(12, b5.AfterPositionOffset);
        Assert.Equal(7, new EnbFVFInfoClass(0, 7).Stride);
    }
}
