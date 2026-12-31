namespace EnbNext.Assets;

/// <summary>0099C510's packed 16-bit source to ARGB8 scratch conversion.
/// Channel expansion shifts the authored bits without replicating low bits.</summary>
public static class EnbCurrentRetailPackedSurfaceRuntime
{

    internal static uint ExpandWord(ushort source, uint sourceFormat)
    {
        uint word=source;
        return sourceFormat switch
        {
            4 => 0xff000000 | ((word>>8)&0xf8)<<16 | ((word>>3)&0xfc)<<8 | ((word<<3)&0xff),
            6 => ((word&0x8000)!=0?0xff000000u:0) | ((word>>7)&0xf8)<<16 | ((word>>2)&0xf8)<<8 | ((word<<3)&0xff),
            7 => ((word>>8)&0xf0)<<24 | ((word>>4)&0xf0)<<16 | (word&0xf0)<<8 | ((word<<4)&0xff),
            _ => throw new ArgumentOutOfRangeException(nameof(sourceFormat))
        };
    }
}
