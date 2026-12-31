using EnbNext.Rendering;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Presentation;
using SkiaSharp;

namespace EnbNext.Host.Sdl;

/// <summary>Modern UI text: Bahnschrift (Windows' DIN-style UI face; Segoe UI if absent) with a dark outline for contrast over space.</summary>
internal sealed class SdlModernTextRenderer : IEnbModernTextRenderer
{
    private readonly SKTypeface face = SKFontManager.Default.MatchFamily("Bahnschrift", SKFontStyle.Normal)
        ?? SKFontManager.Default.MatchFamily("Segoe UI", SKFontStyle.Normal) ?? SKTypeface.Default;

    // One font per pixel size, kept for the renderer's lifetime (the sizes in use are few).
    private readonly Dictionary<float, SKFont> fonts = [];
    // Glyph pages, as the game keeps its fonts as glyph textures: each glyph is drawn once per size and quarter-pixel
    // position into a page, and a text is the list of its glyphs' cells. Skia draws the stroked outline as a path at
    // the exact position and the fill from its glyph cache (quarter-pixel across, whole pixel down); a cell keeps both.
    private readonly List<EnbUiGlyphAtlas> pages = [];
    // The pages are the font's surface (006BC3A0 loads it, 006BC120 fills the per-code tables once): a glyph's cell is
    // made once per size and sub-pixel step and kept for the session; the colour is given when the text is drawn.
    private readonly Dictionary<(float Size, ushort Glyph, byte Phase, byte Rise), EnbUiGlyph> cells = [];
    private ushort[] glyphIds = [];
    private EnbUiGlyph[] layoutScratch = [];
    // One coverage bitmap and canvas, kept and grown to the largest cell drawn; a cell is drawn at its origin and its
    // rows read back (Alpha8, one byte per texel).
    private SKBitmap? cellBitmap;
    private SKCanvas? cellCanvas;
    private SKPoint[] glyphPositions = [];
    private byte[] outlinePlane = [], fillPlane = [];
    private SKPaint? outlinePaint, fillPaint;
    private SKFont Font(float pixelSize)
    {
        if (!fonts.TryGetValue(pixelSize, out var font))
            fonts.Add(pixelSize, font = new(face, pixelSize) { Edging = SKFontEdging.Antialias, Subpixel = true, Hinting = SKFontHinting.Slight });
        return font;
    }
    public float Padding(float pixelSize) => MathF.Ceiling(Math.Max(1.5f, pixelSize / 9f)) + 1;

    public float InkCenterOffset(string text, float pixelSize) => InkOffset(Font(pixelSize), text, pixelSize);

    private float InkOffset(SKFont font, ReadOnlySpan<char> text, float pixelSize)
    {
        var metrics = font.Metrics;
        font.MeasureText(text, out SKRect ink);
        if (ink.IsEmpty) return 0;
        // The image height is rounded up to whole pixels (Render), so measure from that image's centre.
        float pad = Padding(pixelSize), height = MathF.Ceiling(-metrics.Ascent + metrics.Descent + 2 * pad), baseline = pad - metrics.Ascent;
        return baseline + ink.MidY - height / 2;
    }

    // The text's glyph cells into the kept layout scratch; returns how many leave a quad.
    private int LayoutCells(SKFont font, ReadOnlySpan<char> text, float pixelSize, float pad, float stroke, float baseline, EnbRgb color)
    {
        int count = font.CountGlyphs(text);
        if (glyphIds.Length < count) { glyphIds = new ushort[Math.Max(count, glyphIds.Length * 2)]; glyphPositions = new SKPoint[glyphIds.Length]; }
        var ids = glyphIds.AsSpan(0, count);
        var positions = glyphPositions.AsSpan(0, count);
        font.GetGlyphs(text, ids);
        font.GetGlyphPositions(ids, positions, new SKPoint(pad, baseline));
        // Cells first into kept scratch, then the run's array at its final length (blank glyphs leave no quad).
        if (layoutScratch.Length < count) layoutScratch = new EnbUiGlyph[Math.Max(count, layoutScratch.Length * 2)];
        var scratch = layoutScratch;
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            float x = positions[i].X, y = positions[i].Y;
            int whole = (int)MathF.Floor(x), phase = (int)MathF.Floor((x - whole) * 4 + .5f);
            if (phase == 4) { whole++; phase = 0; }
            int row = (int)MathF.Floor(y), rise = (int)MathF.Floor((y - row) * 4 + .5f);
            if (rise == 4) { row++; rise = 0; }
            var cell = Cell(font, pixelSize, stroke, ids[i], phase, rise);
            if (cell.Width == 0) continue;
            scratch[kept++] = cell with { DestinationX = (short)(whole + cell.DestinationX), DestinationY = (short)(row + cell.DestinationY) };
        }
        return kept;
    }

    // One glyph at one quarter-pixel step: its outline (the stroke) and fill coverage, drawn once into a page.
    private EnbUiGlyph Cell(SKFont font, float pixelSize, float stroke, ushort glyph, int phase, int rise)
    {
        if (cells.TryGetValue((pixelSize, glyph, (byte)phase, (byte)rise), out var known)) return known;
        Span<ushort> one = [glyph];
        Span<float> advance = stackalloc float[1];
        Span<SKRect> bounds = stackalloc SKRect[1];
        font.GetGlyphWidths(one, advance, bounds, null);
        var ink = bounds[0];
        EnbUiGlyph cell = default;
        if (!ink.IsEmpty)
        {
            int left = (int)MathF.Floor(ink.Left - stroke) - 1, top = (int)MathF.Floor(ink.Top - stroke) - 1;
            int right = (int)MathF.Ceiling(ink.Right + stroke + 1) + 1, bottom = (int)MathF.Ceiling(ink.Bottom + stroke + 1) + 1;
            int width = right - left, height = bottom - top;
            if (outlinePlane.Length < width * height) { outlinePlane = new byte[width * height * 2]; fillPlane = new byte[outlinePlane.Length]; }
            outlinePaint ??= new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round, Color = SKColors.Black };
            fillPaint ??= new SKPaint { IsAntialias = true };
            outlinePaint.StrokeWidth = stroke * 2;
            fillPaint.Color = SKColors.White;
            using var builder = new SKTextBlobBuilder();
            var run = builder.AllocatePositionedRun(font, 1);
            run.Glyphs[0] = glyph;
            run.Positions[0] = new SKPoint(0, 0);
            using var blob = builder.Build()!;
            float originX = -left + phase / 4f;
            if (cellBitmap is null || cellBitmap.Width < width || cellBitmap.Height < height)
            {
                int keptWidth = Math.Max(width, cellBitmap?.Width ?? 0), keptHeight = Math.Max(height, cellBitmap?.Height ?? 0);
                cellCanvas?.Dispose(); cellBitmap?.Dispose();
                cellBitmap = new SKBitmap(new SKImageInfo(keptWidth, keptHeight, SKColorType.Alpha8, SKAlphaType.Premul));
                cellCanvas = new SKCanvas(cellBitmap);
            }
            Draw(outlinePaint, outlinePlane, -top + rise / 4f);
            Draw(fillPaint, fillPlane, -top + (rise >= 2 ? 1 : 0));
            void Draw(SKPaint paint, byte[] plane, float originY)
            {
                cellCanvas!.Clear(SKColors.Transparent);
                cellCanvas.DrawText(blob, originX, originY, paint);
                cellCanvas.Flush();
                var pixels = cellBitmap!.GetPixelSpan();
                int stride = cellBitmap.RowBytes;
                for (int row = 0; row < height; row++)
                    pixels.Slice(row * stride, width).CopyTo(plane.AsSpan(row * width, width));
            }
            if (pages.Count == 0 || !pages[^1].TryAllocate(width, height, out int x, out int y))
            {
                pages.Add(new EnbUiGlyphAtlas());
                if (!pages[^1].TryAllocate(width, height, out x, out y)) throw new InvalidOperationException("A glyph is larger than a glyph page.");
            }
            pages[^1].Write(x, y, width, height, outlinePlane.AsSpan(0, width * height), fillPlane.AsSpan(0, width * height));
            cell = new EnbUiGlyph(pages[^1], (short)x, (short)y, (short)width, (short)height, (short)left, (short)top);
        }
        cells.Add((pixelSize, glyph, (byte)phase, (byte)rise), cell);
        return cell;
    }

    public float Measure(string text, float pixelSize)
    {
        return Font(pixelSize).MeasureText(text);
    }

    public float Measure(ReadOnlySpan<char> text, float pixelSize) => Font(pixelSize).MeasureText(text);


    public EnbTextureImage? Render(EnbModernTextSlot slot, ReadOnlySpan<char> text, float pixelSize, EnbRgb color)
    {
        if (text.Length == 0) return null;
        if (slot.Texture is { } shown && slot.Shows(text, pixelSize, color)) return shown;
        var font = Font(pixelSize);
        float pad = Padding(pixelSize), stroke = pad - 1;
        var metrics = font.Metrics;
        int width = (int)MathF.Ceiling(font.MeasureText(text) + 2 * pad), height = (int)MathF.Ceiling(-metrics.Ascent + metrics.Descent + 2 * pad);
        if (width <= 0 || height <= 0) return null;
        int kept = LayoutCells(font, text, pixelSize, pad, stroke, pad - metrics.Ascent, color);
        var cells = layoutScratch.AsSpan(0, kept);
        if (slot.Glyphs is { } run) run.Rewrite(cells, color);
        else slot.Glyphs = run = new EnbUiGlyphRun(cells.ToArray(), color, 200);
        cells.Clear();
        // 006D8DC0: the text is composed into the element's own texture, made once and written again in place.
        slot.Texture = run.ComposeInto(slot.Texture, width, height);
        slot.Ink = InkOffset(font, text, pixelSize);
        slot.Keep(text, pixelSize, color);
        return slot.Texture;
    }

}
