namespace EnbNext.Presentation;

/// <summary>One page of glyph coverage, filled by the host's text renderer as glyphs are first used: each texel holds
/// the glyph's outline coverage (red) and fill coverage (green). Text is drawn as quads from these pages, as the game
/// draws its text from glyph textures; no picture is made per string. The pages are the font's surface: kept for the
/// session, as the game keeps a font's surface from its load.</summary>
public sealed class EnbUiGlyphAtlas
{
    public const int Size = 1024;
    private const int Gap = 1;
    private int _shelfX = Gap, _shelfY = Gap, _shelfHeight;

    /// <summary>RGBA texels, <see cref="Size"/> by <see cref="Size"/>: R outline coverage, G fill coverage.</summary>
    public byte[] Texels { get; } = EnbNext.Assets.EnbAssetStorage.Array<byte>(Size * Size * 4);
    /// <summary>Moves whenever texels are written, so a GPU copy knows to upload again.</summary>
    public int Version { get; private set; }
    /// <summary>The rows written since <see cref="TakeDirtyRows"/> last ran (empty when nothing changed).</summary>
    private int _dirtyTop = int.MaxValue, _dirtyBottom;

    public bool TryAllocate(int width, int height, out int x, out int y)
    {
        x = y = 0;
        if (width + 2 * Gap > Size || height + 2 * Gap > Size) return false;
        if (_shelfX + width + Gap > Size) { _shelfY += _shelfHeight + Gap; _shelfX = Gap; _shelfHeight = 0; }
        if (_shelfY + height + Gap > Size) return false;
        x = _shelfX; y = _shelfY;
        _shelfX += width + Gap;
        _shelfHeight = Math.Max(_shelfHeight, height);
        return true;
    }

    /// <summary>Writes one glyph's two coverage planes (row-major, <paramref name="width"/> by <paramref name="height"/>).</summary>
    public void Write(int x, int y, int width, int height, ReadOnlySpan<byte> outline, ReadOnlySpan<byte> fill)
    {
        for (int row = 0; row < height; row++)
        {
            int target = ((y + row) * Size + x) * 4;
            for (int column = 0; column < width; column++, target += 4)
            {
                Texels[target] = outline[row * width + column];
                Texels[target + 1] = fill[row * width + column];
                Texels[target + 2] = 0;
                Texels[target + 3] = 255;
            }
        }
        _dirtyTop = Math.Min(_dirtyTop, y);
        _dirtyBottom = Math.Max(_dirtyBottom, y + height);
        Version++;
    }
}

/// <summary>A glyph of a text: its cell in an atlas page and where the cell's top-left goes in the text's box.</summary>
public readonly record struct EnbUiGlyph(EnbUiGlyphAtlas Page, short X, short Y, short Width, short Height, short DestinationX, short DestinationY);

/// <summary>A text as glyph quads: drawn outlines first, then fills, as the text renderer stroked then filled it.
/// A text element's own run is rewritten in place when its text changes (<see cref="Rewrite"/>), as the game keeps a
/// text element's string and glyphs in the element: the first <see cref="Count"/> entries of <see cref="Glyphs"/> are
/// the text's glyphs.</summary>
public sealed class EnbUiGlyphRun(EnbUiGlyph[] glyphs, EnbNext.Assets.EnbRgb fill, byte outlineAlpha)
{
    public EnbUiGlyph[] Glyphs { get; private set; } = glyphs;
    public int Count { get; private set; } = glyphs.Length;
    public ReadOnlySpan<EnbUiGlyph> Span => Glyphs.AsSpan(0, Count);
    public EnbNext.Assets.EnbRgb Fill { get; private set; } = fill;
    public byte OutlineAlpha { get; } = outlineAlpha;

    /// <summary>Writes another text's glyphs and fill into this run, growing its storage only when the text is longer
    /// than any it held.</summary>
    public void Rewrite(ReadOnlySpan<EnbUiGlyph> glyphs, EnbNext.Assets.EnbRgb fill)
    {
        if (Glyphs.Length < glyphs.Length) Glyphs = new EnbUiGlyph[Math.Max(glyphs.Length, Glyphs.Length * 2)];
        glyphs.CopyTo(Glyphs);
        // Cells past the text hold no page reference.
        if (glyphs.Length < Count) Array.Clear(Glyphs, glyphs.Length, Count - glyphs.Length);
        Count = glyphs.Length;
        Fill = fill;
    }

    /// <summary>A fill channel as the text renderer's paint takes it.</summary>
    public static byte FillByte(float channel) => (byte)(channel * 255);

    // One scratch for every composition, grown only (retail composes each string in one shared scratch surface,
    // DAT_00BE67C8, before it is copied into the element's texture).
    [ThreadStatic] private static float[]? s_scratch;

    /// <summary>Composes the text into its element's own texture (006D8DC0 +0xC), made on the first text and written again
    /// in place: outlines first, then fills, each composited over what is below (straight alpha).</summary>
    public EnbNext.Assets.EnbTextureImage ComposeInto(EnbNext.Assets.EnbTextureImage? surface, int width, int height)
    {
        var texture = surface is { IsSurface: true } kept ? kept : EnbNext.Assets.EnbTextureImage.CreateSurface(width, height);
        var pixels = texture.Resize(width, height);
        int length = checked(width * height * 4);
        if (s_scratch is not { } rgba || rgba.Length < length) s_scratch = rgba = new float[Math.Max(length, (s_scratch?.Length ?? 0) * 2)];
        else Array.Clear(rgba, 0, length);
        float outlineAlpha = OutlineAlpha / 255f;
        for (int pass = 0; pass < 2; pass++)
        {
            float red = pass == 0 ? 0 : FillByte(Fill.R) / 255f, green = pass == 0 ? 0 : FillByte(Fill.G) / 255f, blue = pass == 0 ? 0 : FillByte(Fill.B) / 255f;
            foreach (var glyph in Span)
            {
                var texels = glyph.Page.Texels;
                for (int row = 0; row < glyph.Height; row++)
                {
                    int y = glyph.DestinationY + row;
                    if ((uint)y >= (uint)height) continue;
                    for (int column = 0; column < glyph.Width; column++)
                    {
                        int x = glyph.DestinationX + column;
                        if ((uint)x >= (uint)width) continue;
                        float coverage = texels[((glyph.Y + row) * EnbUiGlyphAtlas.Size + glyph.X + column) * 4 + pass] / 255f;
                        float a = pass == 0 ? coverage * outlineAlpha : coverage;
                        if (a <= 0) continue;
                        int i = (y * width + x) * 4;
                        float below = rgba[i + 3], outA = a + below * (1 - a);
                        if (outA <= 0) continue;
                        rgba[i] = (red * a + rgba[i] * below * (1 - a)) / outA;
                        rgba[i + 1] = (green * a + rgba[i + 1] * below * (1 - a)) / outA;
                        rgba[i + 2] = (blue * a + rgba[i + 2] * below * (1 - a)) / outA;
                        rgba[i + 3] = outA;
                    }
                }
            }
        }
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new((byte)MathF.Round(rgba[i * 4] * 255), (byte)MathF.Round(rgba[i * 4 + 1] * 255),
                (byte)MathF.Round(rgba[i * 4 + 2] * 255), (byte)MathF.Round(rgba[i * 4 + 3] * 255));
        texture.Written();
        return texture;
    }
}
