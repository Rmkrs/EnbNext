using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Rendering;

/// <summary>A text element's own text storage, as the game's text elements keep their string and texture (006D8DC0:
/// string at +0x2F0, texture at +0xC): the characters it shows (a fixed buffer, grown only by a longer text), their size
/// and colour, its glyphs, and the texture they are composed into. It belongs to its text element.</summary>
public sealed class EnbModernTextSlot
{
    private char[] _text = new char[16];
    private int _length = -1;
    private char[] _fit = [];
    public float Size;
    public EnbRgb Color;
    // The text's glyphs and the element's texture they are composed into, both written again in place by a new text.
    public EnbUiGlyphRun? Glyphs;
    public EnbTextureImage? Texture;
    /// <summary>The shown text's ink offset (the renderer's InkCenterOffset).</summary>
    public float Ink;
    public bool Shows(ReadOnlySpan<char> text, float size, EnbRgb color)
        => _length == text.Length && Size == size && Color == color && text.SequenceEqual(_text.AsSpan(0, _length));
    public void Keep(ReadOnlySpan<char> text, float size, EnbRgb color)
    {
        if (_text.Length < text.Length) _text = new char[Math.Max(text.Length, _text.Length * 2)];
        text.CopyTo(_text);
        _length = text.Length; Size = size; Color = color;
    }
    /// <summary>The element's room for its text shortened to fit (with an ellipsis), grown only.</summary>
    public char[] FitBuffer(int length)
    {
        if (_fit.Length < length) _fit = new char[Math.Max(length, 64)];
        return _fit;
    }
}
