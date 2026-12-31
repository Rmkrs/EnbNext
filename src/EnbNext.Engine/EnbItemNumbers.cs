namespace EnbNext.Engine;

/// <summary>Numbers in the texts of items and jobs.</summary>
internal static class EnbItemNumbers
{
    internal static string Roman(int n) => n is >=1 and <=20 ? RomanLevels[n-1] : ""; // 0068FA30 table 00B90138: I..XX
    private static readonly string[] RomanLevels = ["I","II","III","IV","V","VI","VII","VIII","IX","X","XI","XII","XIII","XIV","XV","XVI","XVII","XVIII","XIX","XX"];

    internal static long RewardNumber(string text)
    {
        // The leading digits, commas skipped; none, or more than a long holds, reads as 0.
        long value=0;
        bool any=false;
        foreach(char c in text.AsSpan().TrimStart())
        {
            if(c==',')continue;
            if(!char.IsAsciiDigit(c))break;
            any=true;
            if(value>(long.MaxValue-(c-'0'))/10)return 0;
            value=value*10+(c-'0');
        }
        return any?value:0;
    }
}
