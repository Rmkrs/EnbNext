using System.Globalization;

namespace EnbNext.Engine;

/// <summary>The numbers of the damage meter as text.</summary>
internal static class EnbDamageNumbers
{
    // Whether Number would give the same text for both, formatted without a string.
    internal static bool SameNumber(double first,double firstMaximum,double second,double secondMaximum)
    {
        double unit=NumberUnit(firstMaximum);if(unit!=NumberUnit(secondMaximum))return false;
        string format=unit==1?"0":"0.0";
        Span<char> a=stackalloc char[32],b=stackalloc char[32];
        return (first/unit).TryFormat(a,out int written,format,CultureInfo.InvariantCulture)&&
            (second/unit).TryFormat(b,out int other,format,CultureInfo.InvariantCulture)&&a[..written].SequenceEqual(b[..other]);
    }
    private static double NumberUnit(double columnMaximum)=>columnMaximum>=1000000?1000000:columnMaximum>=1000?1000:1;
    internal static string Number(double value,double columnMaximum)
    {
        Span<char> buffer=stackalloc char[40];
        return new string(buffer[..NumberInto(buffer,value,columnMaximum)]);
    }
    // Number's text printed into a buffer of the caller's (a row prints its numbers into its own characters).
    internal static int NumberInto(Span<char> into,double value,double columnMaximum,ReadOnlySpan<char> suffix=default)
    {
        double unit=NumberUnit(columnMaximum);
        if(!(value/unit).TryFormat(into,out int written,unit==1?"0":"0.0",CultureInfo.InvariantCulture))return 0;
        if(unit!=1)into[written++]=unit==1000000?'M':'K';
        suffix.CopyTo(into[written..]);
        return written+suffix.Length;
    }
    // A share of a total as whole percent, with its sign.
    internal static int PercentInto(Span<char> into,double share)
    {
        if(!share.TryFormat(into,out int written,"0",CultureInfo.InvariantCulture))return 0;
        into[written++]='%';
        return written;
    }
}
