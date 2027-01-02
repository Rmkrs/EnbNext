using System.Globalization;
using EnbNext.Assets;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a color as it is chosen on a wheel: where round it (Hue, 0 to 1), how far from its middle (Strength), and how bright. What comes of it has whole steps of 1/255, so that its code says all of it.</summary>
internal readonly record struct EnbOwnColour(float Hue, float Strength, float Light)
{
    public EnbRgb Rgb
    {
        get
        {
            float at = (Hue - MathF.Floor(Hue)) * 6;
            var (light, strength) = (Light, Strength);
            return new(Part(5), Part(3), Part(1));

            float Part(int n)
            {
                float k = (n + at) % 6;
                return MathF.Round(255 * (light - light * strength * Math.Clamp(Math.Min(k, 4 - k), 0, 1))) / 255;
            }
        }
    }

    /// <summary>That color. What it does not say (a grey has no hue, black no strength either) stays as it is here.</summary>
    public EnbOwnColour At(EnbRgb rgb)
    {
        float r = Math.Clamp(rgb.R, 0, 1), g = Math.Clamp(rgb.G, 0, 1), b = Math.Clamp(rgb.B, 0, 1), most = Math.Max(r, Math.Max(g, b)), range = most - Math.Min(r, Math.Min(g, b));
        if (most <= 0) return this with { Light = 0 };
        if (range <= 0) return this with { Strength = 0, Light = most };
        float hue = most == r ? (g - b) / range : most == g ? 2 + (b - r) / range : 4 + (r - g) / range;
        return new((hue < 0 ? hue + 6 : hue) / 6, range / most, most);
    }

    /// <summary>"#8FED8F".</summary>
    public static string Code(EnbRgb rgb) => string.Create(CultureInfo.InvariantCulture, $"#{Byte(rgb.R):X2}{Byte(rgb.G):X2}{Byte(rgb.B):X2}");
    private static int Byte(float part) => (int)MathF.Round(255 * Math.Clamp(part, 0, 1));

    /// <summary>The color of a code, with its # or without; of two one behind the other the last, for that one was put in behind what stood there.</summary>
    public static EnbRgb? Read(string code)
    {
        string digits = code.Replace("#", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal);
        if (digits.Length is not (6 or 12) || !uint.TryParse(digits.AsSpan(digits.Length - 6), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value)) return null;
        return new((value >> 16) / 255f, (value >> 8 & 0xFF) / 255f, (value & 0xFF) / 255f);
    }
}
