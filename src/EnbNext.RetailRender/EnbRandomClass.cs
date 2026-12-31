namespace EnbNext.RetailRender;

/// <summary>RandomClass of WWLib: one word, 15 bits a draw. 009CFFD0 sets the seed.</summary>
public struct EnbRandomClass(uint seed)
{
    /// <summary>+0</summary>
    public uint Seed = seed;

    /// <summary>009D0000(first, second) (thiscall, RET 8): a number from one to the other, both included, in either order. Draws are masked to the
    /// highest bit of the width (bit 14 at most) and repeated until one fits. Two equal ones draw nothing.</summary>
    public int Pick(int first, int second)
    {
        if (first == second) return first;
        int lower = Math.Min(first, second);
        uint width = unchecked((uint)(Math.Max(first, second) - lower));
        int bit = 14;
        while (bit > 0 && (width & (1u << bit)) == 0) bit--;
        uint mask = (1u << (bit + 1)) - 1;
        uint sample;
        do
        {
            Seed = unchecked(Seed * 0x41C64E6D + 0x3039);
            sample = (Seed >> 10) & mask & 0x7FFF;
        }
        while (sample > width);
        return unchecked((int)sample + lower);
    }
}
