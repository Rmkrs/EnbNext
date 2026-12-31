namespace EnbNext;

/// <summary>Bit scans built only from instructions every x64 CPU has. The
/// System.Numerics.BitOperations versions branch on LZCNT/BMI1 support; the
/// ahead-of-time image is built for the x64 baseline, so each method that
/// inlines them is marked as needing those instructions absent. On a CPU that
/// has them the runtime throws that code away and compiles the method again
/// during play. Results match BitOperations for every input, zero included.</summary>
public static class EnbPortableBits
{
    // A uint converts to double exactly, so the exponent field is floor(log2).
    public static int Log2(uint value)
        => value==0?0:(int)(BitConverter.DoubleToUInt64Bits(value)>>52)-1023;
    public static int Log2(ulong value)
    {
        uint high=(uint)(value>>32);
        return high!=0?32+Log2(high):Log2((uint)value);
    }
    public static int LeadingZeroCount(uint value)=>value==0?32:31-Log2(value);
    public static int LeadingZeroCount(ulong value)=>value==0?64:63-Log2(value);
    public static int TrailingZeroCount(uint value)=>value==0?32:Log2(value&(0u-value));
    public static int TrailingZeroCount(int value)=>TrailingZeroCount((uint)value);
    public static int TrailingZeroCount(ulong value)=>value==0?64:Log2(value&(0ul-value));
    public static uint RoundUpToPowerOf2(uint value)
    {
        value--;
        value|=value>>1;value|=value>>2;value|=value>>4;value|=value>>8;value|=value>>16;
        return value+1;
    }
    public static int PopCount(uint value)
    {
        value-=(value>>1)&0x55555555u;
        value=(value&0x33333333u)+((value>>2)&0x33333333u);
        value=(value+(value>>4))&0x0f0f0f0fu;
        return (int)((value*0x01010101u)>>24);
    }
}
