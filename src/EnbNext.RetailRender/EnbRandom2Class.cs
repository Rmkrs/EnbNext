using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>Random2Class: the 0x3F0-byte state {+0 Index1, +4 Index2, +8 the 250-word table}, the XOR-lag generator of
/// WWLib. The game keeps one instance at 00BDADC8 (built by the static initializer 00444200 with seed 0; see the Engine's
/// EnbGameRandom), from which the ship damage effects (00810CF0) draw.</summary>
public sealed class EnbRandom2Class
{
    /// <summary>The table length 0xFA.</summary>
    public const int TableLength = 250;

    /// <summary>The 250 inline words at +8.</summary>
    [InlineArray(TableLength)]
    public struct Words
    {
        private int _first;
    }

    /// <summary>+0: the index of the word that is xored and returned.</summary>
    public int Index1;
    /// <summary>+4: the lagged index.</summary>
    public int Index2;
    /// <summary>+8: the table.</summary>
    public Words Table;

    /// <summary>009D0080(seed) (thiscall, ret 4): +0 = 0, +4 = 0x67; then for i 0..249 the word i is the four rounds
    /// of Random3Class (009D0250's rounds inline, keys 00BC7734 / 00BC7784) on (seed, i).</summary>
    public EnbRandom2Class(int seed)
    {
        Index1 = 0;
        Index2 = 0x67;
        for (int i = 0; i < TableLength; i++) Table[i] = EnbRandom3Class.Word(seed, i);
    }

    /// <summary>009D0180(first, second) (thiscall, ret 8), the inclusive pick: equal bounds return the first; else lower / upper
    /// (swapped when first is greater), width = upper - lower; the highest set bit of the width (31 when bit 31 is set, else
    /// scanning down from 30, stopping at 0) gives mask = ~(-1 SHL (bit + 1)) with the shift count taken mod 32 (0 means all
    /// ones). sample = width + 1; unless it is not above the width (unsigned: width 0xFFFFFFFF), loop: Table[Index1] ^=
    /// Table[Index2], the word read back, Index1 and Index2 each incremented and reset to 0 at 0xFA, sample = word AND mask,
    /// while sample is above the width (unsigned). Returns sample + lower.</summary>
    public int Pick(int first, int second)
    {
        if (first == second) return first;
        int lower = first, upper = second;
        if (first > second)
        {
            lower = second;
            upper = first;
        }
        unchecked
        {
            uint width = (uint)(upper - lower);
            int bit = 31;
            if ((width & 0x80000000u) == 0)
            {
                while (bit > 0)
                {
                    bit--;
                    if ((width & (1u << bit)) != 0) break;
                }
            }
            uint mask = ~(0xFFFFFFFFu << ((bit + 1) & 31));
            if (mask == 0) mask = 0xFFFFFFFFu;
            uint sample = width + 1;
            if (sample > width)
            {
                do
                {
                    int value = Table[Index1] ^ Table[Index2];
                    Table[Index1] = value;
                    int i1 = Index1 + 1, i2 = Index2 + 1;
                    Index1 = i1;
                    Index2 = i2;
                    if (i1 >= TableLength) Index1 = 0;
                    if (i2 >= TableLength) Index2 = 0;
                    sample = (uint)value & mask;
                }
                while (sample > width);
            }
            return (int)(sample + (uint)lower);
        }
    }
}
