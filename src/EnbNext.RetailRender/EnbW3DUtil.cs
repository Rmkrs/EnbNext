namespace EnbNext.RetailRender;

/// <summary>W3D file helpers (W3dUtilClass).</summary>
public static class EnbW3DUtil
{
    /// <summary>009957E0(W3dShaderStruct raw[16], &amp;word): the raw fields written into the packed shader word in retail's
    /// order, each over its own bits (raw[0] and raw[1] unmasked; raw[1] | 2 at bit 3, so bit 4 is always set). raw[2],
    /// raw[4], raw[11], raw[13] and raw[14] are not read. Bits outside the written fields keep the word's value.</summary>
    public static uint ConvertShader(ReadOnlySpan<byte> raw, uint word)
    {
        uint w = word;
        w = (w & ~0x7u) | raw[0];
        w = (w & ~0x8u) | ((uint)(raw[1] | 2) << 3);
        w = (w & ~0x3E0u) | ((raw[3] & ~0x18u) << 5);
        w = (w & ~0x1C00u) | ((uint)raw[5] << 10);
        w = (w & ~0x2000u) | ((uint)raw[6] << 13);
        w = (w & ~0xC000u) | ((uint)raw[7] << 14);
        w = (w & ~0x10000u) | ((uint)raw[8] << 16);
        w = (w & ~0x40000u) | ((uint)raw[12] << 18);
        w = (w & ~0xF00000u) | ((uint)raw[9] << 20);
        w = (w & ~0x7000000u) | ((uint)raw[10] << 24);
        return w;
    }
}
