namespace EnbNext.RetailRender;

/// <summary>FVFInfoClass (0x3C, 15 dwords; a vertex buffer holds it at +0x14 and 00978B70 copies all 15): the FVF, the
/// vertex stride and each element's byte offset, as 009BA5D0 computes them.</summary>
public sealed class EnbFVFInfoClass
{
    /// <summary>[0].</summary>
    public uint Fvf;
    /// <summary>[1]: 008E8A3F(fvf).</summary>
    public int Stride;
    /// <summary>[2]: always 0.</summary>
    public int PositionOffset;
    /// <summary>[3]: the normal's offset (where the normal is, or would be).</summary>
    public int NormalOffset;
    /// <summary>[4]: the end of the position (12 when fvf &amp; 2, else 0).</summary>
    public int AfterPositionOffset;
    /// <summary>[5]..[12]: the texture coordinate offsets 009BA5D0 computes, all eight whatever the set count.</summary>
    public int[] TexCoordOffsets = new int[8];
    /// <summary>[13]: the diffuse colour's offset (where it is, or would be).</summary>
    public int DiffuseOffset;
    /// <summary>[14]: the specular colour's offset (where it is, or would be).</summary>
    public int SpecularOffset;

    /// <summary>009BA5D0(fvf, stride): [1] = 008E8A3F(fvf) when fvf is not 0, else the stride given; the offsets run on
    /// whether or not an element is there: [4] = 12 when fvf &amp; 2 (any position type with that bit); [3] = [4] (+0x10
    /// when (fvf &amp; 0xC) == 0xC and fvf &amp; 0x1000); [13] = [3] + 12 with NORMAL; [14] = [13] + 4 with DIFFUSE; [5] =
    /// [14] + 4 with SPECULAR (PSIZE is not counted); then [6]..[12] each the previous plus 4 when both bits of 3 &lt;&lt;
    /// n are set in the FVF, else 8, for n = 15..21 (one bit per step, as the asm shifts).</summary>
    public EnbFVFInfoClass(uint fvf, int stride = 0)
    {
        Fvf = fvf;
        if (fvf != 0) stride = ComputeStride(fvf);
        Stride = stride;
        PositionOffset = 0;
        AfterPositionOffset = 0;
        if ((fvf & 2) == 2) AfterPositionOffset = 0xC;
        NormalOffset = AfterPositionOffset;
        if ((fvf & 0xC) == 0xC && (fvf & 0x1000) == 0x1000) NormalOffset = AfterPositionOffset + 0x10;
        DiffuseOffset = NormalOffset;
        if ((fvf & 0x10) == 0x10) DiffuseOffset = NormalOffset + 0xC;
        SpecularOffset = DiffuseOffset;
        if ((fvf & 0x40) == 0x40) SpecularOffset = DiffuseOffset + 4;
        TexCoordOffsets[0] = SpecularOffset;
        if ((fvf & 0x80) == 0x80) TexCoordOffsets[0] = SpecularOffset + 4;
        int shift = 0xF;
        for (int i = 1; i < 8; i++, shift++)
        {
            uint mask = 3u << shift;
            TexCoordOffsets[i] = TexCoordOffsets[i - 1] + ((mask & fvf) == mask ? 4 : 8);
        }
    }

    /// <summary>008E8A3F: the vertex size of an FVF: the position (XYZ 12, XYZRHW 16, XYZB1..B5 16..32), NORMAL 12, PSIZE 4,
    /// DIFFUSE 4, SPECULAR 4, then each texture set by its D3DFVF_TEXCOORDSIZE bits (fvf &gt;&gt; (16 + 2i): 0 = 8, 1 = 12,
    /// 2 = 16, 3 = 4 bytes).</summary>
    public static int ComputeStride(uint fvf)
    {
        int size = (fvf & 0xE) switch { 0x2 => 12, 0x4 => 16, 0x6 => 16, 0x8 => 20, 0xA => 24, 0xC => 28, 0xE => 32, _ => 0 };
        if ((fvf & 0x10) != 0) size += 12;
        if ((fvf & 0x20) != 0) size += 4;
        if ((fvf & 0x40) != 0) size += 4;
        if ((fvf & 0x80) != 0) size += 4;
        int sets = (int)((fvf >> 8) & 0xF);
        for (int i = 0; i < sets; i++) size += TexCoordSize(fvf, i);
        return size;
    }

    private static int TexCoordSize(uint fvf, int set) => ((fvf >> (16 + 2 * set)) & 3) switch { 0 => 8, 1 => 12, 2 => 16, _ => 4 };
}
