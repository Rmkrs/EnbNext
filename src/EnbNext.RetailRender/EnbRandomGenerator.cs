namespace EnbNext.RetailRender;

/// <summary>The client's Mersenne Twister at DAT_00C00720 (0x9C4 bytes): 624 state words, the index at +0x9C0. Seeded by
/// 009D03B0 from the CRT initializer 00932140 with 0x1105; drawn by 009D0410 (u32) and 009D0580 (u32 * 2^-32).</summary>
public sealed class EnbRandomGenerator
{
    /// <summary>DAT_00C00720: the one process-wide generator, seeded once (00932140 runs at CRT init).</summary>
    public static readonly EnbRandomGenerator Shared = new(0x1105);

    /// <summary>DAT_00BC77D4: {0, 0x9908B0DF}, the twist's matrix row picked by the low bit.</summary>
    private static readonly uint[] TwistTable = [0u, 0x9908B0DFu];

    /// <summary>+0x000..+0x9BC.</summary>
    private readonly uint[] _words = new uint[0x270];

    /// <summary>+0x9C0.</summary>
    public int Index { get; private set; }

    /// <summary>009D03B0(seed): 0 becomes 0x1117; word[0] = seed, word[i] = word[i - 1] * 0x10DCD (the LEA chain at
    /// 009D03D9..009D03E7), the index left at 0x270 so the first draw twists.</summary>
    public EnbRandomGenerator(uint seed)
    {
        if (seed == 0) seed = 0x1117;
        _words[0] = seed;
        for (Index = 1; Index < 0x270; Index++)
            _words[Index] = unchecked(_words[Index - 1] * 0x10DCDu);
    }

    /// <summary>009D0410: with the index at 0x270 or more the state is twisted in three runs (words 0..0xE2 with word + 0x18D,
    /// 0xE3..0x26E with word - 0xE3, 0x26F with word 0 and word 0x18C) and the index reset; then the word at the index is
    /// tempered: y ^= y &gt;&gt; 11; y ^= (y &amp; 0xFF3A58AD) &lt;&lt; 7; y ^= (y &amp; 0xFFFFDF8C) &lt;&lt; 15; y ^= y &gt;&gt; 18.</summary>
    public uint NextUInt32()
    {
        uint[] w = _words;
        if (Index >= 0x270)
        {
            for (int i = 0; i < 0xE3; i++)
            {
                uint y = ((w[i + 1] ^ w[i]) & 0x7FFFFFFFu) ^ w[i];
                w[i] = TwistTable[y & 1] ^ (y >> 1) ^ w[i + 0x18D];
            }
            for (int i = 0xE3; i < 0x26F; i++)
            {
                uint y = ((w[i + 1] ^ w[i]) & 0x7FFFFFFFu) ^ w[i];
                w[i] = TwistTable[y & 1] ^ (y >> 1) ^ w[i - 0xE3];
            }
            uint last = ((w[0x26F] ^ w[0]) & 0x7FFFFFFFu) ^ w[0x26F];
            Index = 0;
            w[0x26F] = TwistTable[last & 1] ^ w[0x18C] ^ (last >> 1);
        }
        uint r = w[Index++];
        r ^= r >> 11;
        r ^= (r & 0xFF3A58ADu) << 7;
        r ^= (r & 0xFFFFDF8Cu) << 15;
        return r ^ (r >> 18);
    }

    /// <summary>009D0580: FILD of the draw as an unsigned qword times 2^-32 (float 00B14868), rounded to 24 bits by the
    /// FMUL under the client's precision control; 1.0 when the draw rounds up to 2^32.</summary>
    public float NextFloat() => (float)NextUInt32() * 2.3283064e-10f;
}
