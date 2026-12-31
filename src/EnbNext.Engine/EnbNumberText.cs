namespace EnbNext.Engine;

/// <summary>A large number as the interface writes it.</summary>
public static class EnbNumberText
{
    /// <summary>Room for every number with its commas and the 0 behind it.</summary>
    public const int Size = 0x20;

    /// <summary>004F00C0(text, with commas) (thunk 0040E444, RET 8): the number in digits (008B44E0, 00A2AC7C: with a sign), a comma before each three from the right (004FAEE0, raw at the start); a number below 0 is left without, for its
    /// sign is no digit. A 0 behind it; the length without that. Retail makes two texts on the way.</summary>
    public static int Write(long number, bool commas, Span<byte> into)
    {
        number.TryFormat(into, out int length, default, System.Globalization.CultureInfo.InvariantCulture);
        if (commas && number >= 0)
        {
            for (int at = length - 3; at > 0; at -= 3)
            {
                into[at..length].CopyTo(into[(at + 1)..]);
                into[at] = (byte)',';
                length++;
            }
        }
        into[length] = 0;
        return length;
    }
}
