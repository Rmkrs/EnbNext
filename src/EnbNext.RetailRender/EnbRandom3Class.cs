namespace EnbNext.RetailRender;

/// <summary>Random3Class: the state {+0 seed, +4 index}. Retail keeps one process-wide instance at 00C40B10, built by
/// the static initializer 00A159C0 (push 0, push 0, mov ecx 00C40B10, call 009D0230), which the Vector3 randomizers
/// draw from.</summary>
public sealed class EnbRandom3Class
{
    // 00BC7734: the four round keys xored into the index word.
    private static readonly int[] Keys1 = [unchecked((int)0xBAA96887), 0x1E17D32C, 0x03BCDC3C, 0x0F33D1B2];
    // 00BC7784: the four round keys xored into the mixed word (read as [ESI + 00BC7780] after ESI += 4, so round k
    // takes the dword at 00BC7784 + 4k).
    private static readonly int[] Keys2 = [0x4B0F3B58, unchecked((int)0xE874F0C3), 0x6955C5A6, 0x55A7CA46];

    /// <summary>The instance at 00C40B10 (seed 0, index 0 after 00A159C0).</summary>
    public static readonly EnbRandom3Class Global = new(0, 0);

    /// <summary>+0: the seed (read by every draw, never written by one).</summary>
    public int Seed;
    /// <summary>+4: the index (incremented by every draw).</summary>
    public int Index;

    /// <summary>009D0230(seed, index): +0 = seed, +4 = index.</summary>
    public EnbRandom3Class(int seed, int index)
    {
        Seed = seed;
        Index = index;
    }

    /// <summary>009D0250 (from the raw): EAX = index, index + 1 stored, EDI = seed; four rounds k of ECX = Keys1[k] ^ EAX,
    /// EBX = EAX, lo = ECX &amp; 0xFFFF, hi = ECX SAR 16; t = ~(hi * hi) + lo * lo; EBP = (t SAR 16) | (t SHL 16) (the
    /// arithmetic shift's sign bits stay in the OR); EBP = ((EBP ^ Keys2[k]) + hi * lo) ^ EDI; EAX = EBP, EDI = EBX. The
    /// result is the last EAX.</summary>
    public int Next()
    {
        int index = Index;
        Index = unchecked(index + 1);
        return Word(Seed, index);
    }

    /// <summary>The four rounds of 009D0250 on (seed, index) without touching a state: 009D0080 (Random2Class's
    /// constructor) runs the same rounds inline for each table word i with (seed, i).</summary>
    public static int Word(int seed, int index)
    {
        unchecked
        {
            int eax = index;
            int edi = seed;
            for (int k = 0; k < 4; k++)
            {
                int ecx = Keys1[k] ^ eax;
                int ebx = eax;
                int lo = ecx & 0xFFFF;
                int hi = ecx >> 16;
                int t = ~(hi * hi) + lo * lo;
                int mixed = (t >> 16) | (t << 16);
                mixed ^= Keys2[k];
                mixed += hi * lo;
                mixed ^= edi;
                eax = mixed;
                edi = ebx;
            }
            return eax;
        }
    }
}
