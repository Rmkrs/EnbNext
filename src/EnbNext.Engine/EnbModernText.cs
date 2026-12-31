using EnbNext.Rendering;
using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Draws Modern UI text in a clear system font (opt-in UI; the retail screens keep the game's bitmap fonts).</summary>
internal interface IEnbModernTextRenderer
{
    /// <summary>Advance width in pixels of <paramref name="text"/> at <paramref name="pixelSize"/>.</summary>
    float Measure(string text, float pixelSize);
    /// <summary>Advance width of a span of text (a word run being wrapped), without making a string of it.</summary>
    float Measure(ReadOnlySpan<char> text, float pixelSize) => Measure(text.ToString(), pixelSize);
    float Padding(float pixelSize);
    /// <summary>Distance in pixels from the centre of the rendered image of <paramref name="text"/> down to the centre
    /// of its drawn glyphs (positive when the glyphs sit below the image centre), so bar text can be centred on its ink.</summary>
    float InkCenterOffset(string text, float pixelSize);
    /// <summary>A text element's text in its own texture: the slot keeps the text it shows and one glyph texture, which
    /// a new text is written into in place (the same texture object, a new <see cref="EnbTextureImage.Revision"/>); the
    /// same text again returns it untouched. <see cref="EnbModernTextSlot.Ink"/> is then the text's ink offset.</summary>
    EnbTextureImage? Render(EnbModernTextSlot slot, ReadOnlySpan<char> text, float pixelSize, EnbRgb color);
    /// <summary>The same for a text already held as a string: laid out into the element's own texture, which a new text
    /// is written into in place.</summary>
    EnbTextureImage? Render(EnbModernTextSlot slot, string text, float pixelSize, EnbRgb color) => Render(slot, text.AsSpan(), pixelSize, color);
}

/// <summary>A text shortened to fit, written into its element's own storage.</summary>
internal static class EnbModernTextFit
{
    /// <summary>The text as it fits <paramref name="room"/> pixels: itself, or shortened with
    /// <paramref name="ellipsis"/>, written into the element's storage.</summary>
    public static ReadOnlySpan<char> Fit(this EnbModernTextSlot slot, IEnbModernTextRenderer m, ReadOnlySpan<char> value, float px, double room, string ellipsis = "...")
    {
        if (m.Measure(value, px) <= room) return value;
        char[] fit = slot.FitBuffer(value.Length + ellipsis.Length);
        int length = value.Length;
        while (length > 1 && m.Measure(Shortened(fit, value, length, ellipsis), px) > room) length--;
        return Shortened(fit, value, length, ellipsis);
    }
    private static ReadOnlySpan<char> Shortened(char[] fit, ReadOnlySpan<char> value, int length, string ellipsis)
    {
        var kept = value[..length].TrimEnd();
        kept.CopyTo(fit); ellipsis.CopyTo(fit.AsSpan(kept.Length));
        return fit.AsSpan(0, kept.Length + ellipsis.Length);
    }
}

/// <summary>The host's Modern UI text renderer; without one, the Modern UI uses the game's fonts.</summary>
internal static class EnbModernText
{
    internal static IEnbModernTextRenderer? Renderer { get; set; }
}
