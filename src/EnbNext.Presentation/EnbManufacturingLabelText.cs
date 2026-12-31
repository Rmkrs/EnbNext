using System.Globalization;

namespace EnbNext.Presentation;

// Retail manufacturing terminal texts (client.exe
// 249f852496f341c00361be95b66e7c0becc2c39e7cba026f9227e38b602651c4).
// 005B4B10 (open) and 005B5320 (per update) write Quality_Range_tsm01a and
// Expected_Quality_tsm01a with different formats; 005B6060 supplies the
// "Unable to create" reason.
public static class EnbManufacturingLabelText
{

    // Analysis Chance_tsm02a / Critical_tsm02a, "%1.0f%%" (00B79AB0). The open
    // writer 00544D80 stores value * 100 in a float first; the per-update
    // writer 00545190 passes the x87 product, exact in a double.
    public static string Probability(float probability, bool opening)
        => Percent(opening ? (double)(probability * 100.0f) : (double)probability * 100.0);

    public static string Percent(double value)
        => Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + "%";
}
