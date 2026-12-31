using System.Globalization;

namespace EnbNext.Client;

/// <summary>Local cockpit click-lock state, separate from held keyboard and RMB input.</summary>
public sealed class EnbCockpitThrustState
{

    /// <summary>The readout as printf %03d writes it (the sign counts in the minimum width) into <paramref name="into"/>
    /// (at least 12 characters); returns its length.</summary>
    public static int WriteSpeed(int value, Span<char> into)
    {
        int length;
        if (value < 0)
        {
            into[0] = '-';
            (-(long)value).TryFormat(into[1..], out length, "D2", CultureInfo.InvariantCulture);
            return length + 1;
        }
        value.TryFormat(into, out length, "D3", CultureInfo.InvariantCulture);
        return length;
    }
}
