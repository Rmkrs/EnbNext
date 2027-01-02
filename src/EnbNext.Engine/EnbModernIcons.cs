using System.Numerics;
using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>
/// Small Modern UI symbols drawn in code at their exact pixel size (no font glyphs, no scaling), so they stay
/// crisp at any resolution: an anti-aliased stroke with a one-pixel soft dark edge for contrast.
/// </summary>
internal static class EnbModernIcons
{
    // A drawn symbol: what it is, its pixel size, its colour and its state (hovered, on, ...). Each kind has its own
    // number, so two symbols never share a texture.
    private readonly record struct Icon(int Kind, int Width, int Height, EnbRgb Color, int Flags = 0)
    {
        public Icon(int kind, int size, EnbRgb color, int flags = 0) : this(kind, size, size, color, flags) { }
        public bool Has(int flag) => (Flags & flag) != 0;
    }
    // Writes a symbol's texels (straight alpha) into its texture's storage, which starts clear.
    private delegate void Painter(Span<EnbColor32> pixels, in Icon icon);

    // One cache for every drawn symbol.
    // Two generations: a symbol not drawn since the older one was retired is let go (sizes follow windows and lists).
    private static Dictionary<Icon, EnbTextureImage> cache = [], older = [];
    private static readonly object gate = new();
    private const int GenerationLimit = 512;
    private const int Hovered = 1, On = 2, Round = 4, AtLeft = 8, AtTop = 16;

    // The symbol's texture: kept from an earlier draw, or painted once into a new one.
    private static EnbTextureImage Drawn(in Icon icon, Painter paint)
    {
        lock (gate)
        {
            if (cache.TryGetValue(icon, out var texture)) return texture;
            if (older.Remove(icon, out texture)) return cache[icon] = texture;
            var pixels = new EnbColor32[icon.Width * icon.Height];
            paint(pixels, icon);
            if (cache.Count >= GenerationLimit) { (cache, older) = (older, cache); cache.Clear(); }
            return cache[icon] = EnbTextureImage.CreateRuntimeArgb8(icon.Width, icon.Height, pixels);
        }
    }
    private static int State(bool value, int flag) => value ? flag : 0;

    /// <summary>A close cross filling a <paramref name="size"/> pixel square.</summary>
    public static EnbTextureImage Cross(int size, EnbRgb color) => Drawn(new(0, Math.Clamp(size, 6, 128), color), PaintCross);
    private static void PaintCross(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; var color = icon.Color;
        float margin = size * .31f, half = Math.Max(.75f, size * .07f), end = size - margin;
        byte r = (byte)(Math.Clamp(color.R, 0, 1) * 255), g = (byte)(Math.Clamp(color.G, 0, 1) * 255), b = (byte)(Math.Clamp(color.B, 0, 1) * 255);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + .5f, py = y + .5f;
                float d = Math.Min(Segment(px, py, margin, margin, end, end), Segment(px, py, end, margin, margin, end));
                float fill = Math.Clamp(half + .5f - d, 0, 1), edge = Math.Clamp(half + 1.5f - d, 0, 1) * .55f;
                float alpha = fill + edge * (1 - fill);
                if (alpha <= 0) continue;
                float k = fill / alpha;
                pixels[y * size + x] = new((byte)(r * k), (byte)(g * k), (byte)(b * k), (byte)(alpha * 255));
            }
    }


    /// <summary>
    /// The Modern UI close button, complete: a rounded square in the Modern UI frame colours (a dark edge, a
    /// lighter rim, a top-to-bottom shade; the highlight colour on hover) with the cross on top. The game's
    /// stretchable dialog frames are made for panels; squeezed to a button this small their pieces show through.
    /// </summary>
    public static EnbTextureImage CloseButton(int size, bool hovered) => Drawn(new(1, Math.Clamp(size, 10, 128), default, State(hovered, Hovered)), PaintCloseButton);
    private static void PaintCloseButton(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; bool hovered = icon.Has(Hovered);
        var cross = Cross(size, hovered ? new(1, 1, .3f) : new(.88f, .92f, 1));
        float radius = Math.Max(2, size * .2f), c = size / 2f;
        (float R, float G, float B) top = hovered ? (64, 60, 128) : (36, 49, 92), bottom = hovered ? (42, 38, 90) : (20, 28, 58),
            rim = hovered ? (110, 104, 190) : (58, 72, 120), edge = (2, 3, 6);
        var crossPixels = cross.Pixels.Span;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Signed distance to the rounded square (negative inside).
                float qx = Math.Abs(x + .5f - c) - (c - radius), qy = Math.Abs(y + .5f - c) - (c - radius);
                float outside = MathF.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - radius;
                float coverage = Math.Clamp(.5f - outside, 0, 1);
                if (coverage <= 0) continue;
                float t = (y + .5f) / size;
                float r = top.R + (bottom.R - top.R) * t, g = top.G + (bottom.G - top.G) * t, bl = top.B + (bottom.B - top.B) * t;
                float depth = -outside;
                // One-pixel dark edge, then a one-pixel rim, brighter towards the top.
                float edgeMix = Math.Clamp(1.5f - depth, 0, 1), rimMix = Math.Clamp(2.5f - depth, 0, 1) * (1 - edgeMix) * (1.1f - t * .8f);
                r += (rim.R - r) * rimMix; g += (rim.G - g) * rimMix; bl += (rim.B - bl) * rimMix;
                r += (edge.Item1 - r) * edgeMix; g += (edge.Item2 - g) * edgeMix; bl += (edge.Item3 - bl) * edgeMix;
                // The cross over it (its texels are straight alpha).
                var over = crossPixels[y * size + x];
                float a = over.A / 255f;
                r += (over.R - r) * a; g += (over.G - g) * a; bl += (over.B - bl) * a;
                pixels[y * size + x] = new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(bl, 0, 255), (byte)(coverage * 255));
            }
    }


    /// <summary>
    /// A Modern UI push button's face at its exact pixel size: the close button's rounded panel (dark edge, lighter
    /// rim, top-to-bottom shade; the highlight colours on hover), widened to fit a label. Drawn rather than built
    /// from the game's stretchable dialog frames, whose pieces show through at button sizes.
    /// </summary>
    public static EnbTextureImage Button(int width, int height, bool hovered) => Drawn(new(6, Math.Clamp(width, 10, 1024), Math.Clamp(height, 10, 256), default, State(hovered, Hovered)), PaintButton);
    private static void PaintButton(Span<EnbColor32> pixels, in Icon icon)
    {
        int width = icon.Width, height = icon.Height; bool hovered = icon.Has(Hovered);
        float radius = Math.Max(2, height * .2f), cx = width / 2f, cy = height / 2f;
        (float R, float G, float B) top = hovered ? (64, 60, 128) : (36, 49, 92), bottom = hovered ? (42, 38, 90) : (20, 28, 58),
            rim = hovered ? (110, 104, 190) : (58, 72, 120), edge = (2, 3, 6);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float qx = Math.Abs(x + .5f - cx) - (cx - radius), qy = Math.Abs(y + .5f - cy) - (cy - radius);
                float outside = MathF.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - radius;
                float coverage = Math.Clamp(.5f - outside, 0, 1);
                if (coverage <= 0) continue;
                float t = (y + .5f) / height;
                float r = top.R + (bottom.R - top.R) * t, g = top.G + (bottom.G - top.G) * t, b = top.B + (bottom.B - top.B) * t;
                float depth = -outside;
                float edgeMix = Math.Clamp(1.5f - depth, 0, 1), rimMix = Math.Clamp(2.5f - depth, 0, 1) * (1 - edgeMix) * (1.1f - t * .8f);
                r += (rim.R - r) * rimMix; g += (rim.G - g) * rimMix; b += (rim.B - b) * rimMix;
                r += (edge.Item1 - r) * edgeMix; g += (edge.Item2 - g) * edgeMix; b += (edge.Item3 - b) * edgeMix;
                pixels[y * width + x] = new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255), (byte)(coverage * 255));
            }
    }

    /// <summary>A hovered slot: a soft light-blue rounded border with a faint inner glow, drawn over the slot.</summary>
    public static EnbTextureImage SlotHighlight(int width, int height) => Drawn(new(2, Math.Clamp(width, 8, 256), Math.Clamp(height, 8, 256), default), PaintSlotHighlight);
    private static void PaintSlotHighlight(Span<EnbColor32> pixels, in Icon icon)
    {
        int width = icon.Width, height = icon.Height;
        float radius = Math.Max(2, Math.Min(width, height) * .1f), cx = width / 2f, cy = height / 2f;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float qx = Math.Abs(x + .5f - cx) - (cx - radius), qy = Math.Abs(y + .5f - cy) - (cy - radius);
                float outside = MathF.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - radius;
                float depth = -outside;
                if (depth < -.5f) continue;
                float border = Math.Clamp(1 - Math.Abs(depth - 1.25f) / 1.25f, 0, 1), glow = Math.Clamp(1 - depth / (Math.Min(width, height) * .28f), 0, 1) * .22f;
                float alpha = Math.Max(border * .95f, glow);
                if (alpha <= 0) continue;
                pixels[y * width + x] = new(150, 205, 255, (byte)(alpha * 255));
            }
    }

    /// <summary>A slim pill (fully rounded ends) in a flat colour with soft edges: a scroll bar's track or thumb.</summary>
    public static EnbTextureImage Pill(int width, int height, EnbRgb color, byte alpha) => Drawn(new(12, Math.Clamp(width, 2, 64), Math.Clamp(height, 2, 4096), color, alpha), PaintPill);
    private static void PaintPill(Span<EnbColor32> pixels, in Icon icon)
    {
        int width = icon.Width, height = icon.Height, alpha = icon.Flags; var color = icon.Color;
        float radius = Math.Min(width, height) / 2f, cx = width / 2f, cy = height / 2f;
        byte r = (byte)(Math.Clamp(color.R, 0, 1) * 255), g = (byte)(Math.Clamp(color.G, 0, 1) * 255), b = (byte)(Math.Clamp(color.B, 0, 1) * 255);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float qx = Math.Abs(x + .5f - cx) - (cx - radius), qy = Math.Abs(y + .5f - cy) - (cy - radius);
                float outside = MathF.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - radius;
                float coverage = Math.Clamp(.5f - outside, 0, 1);
                if (coverage > 0) pixels[y * width + x] = new(r, g, b, (byte)(alpha * coverage));
            }
    }

    /// <summary>A flat colour with the given opacity, stretched over a rectangle (row shading).</summary>
    public static EnbTextureImage Fill(EnbRgb color, byte alpha) => Drawn(new(5, 1, color, alpha), PaintFill);
    private static void PaintFill(Span<EnbColor32> pixels, in Icon icon)
    {
        var color = icon.Color;
        pixels[0] = new((byte)(Math.Clamp(color.R, 0, 1) * 255), (byte)(Math.Clamp(color.G, 0, 1) * 255), (byte)(Math.Clamp(color.B, 0, 1) * 255), (byte)icon.Flags);
    }

    /// <summary>A skill rank pip: a gold disc for a trained rank, an empty dark ring for one still to train.</summary>
    public static EnbTextureImage Pip(int size, bool filled) => Drawn(new(3, Math.Clamp(size, 4, 64), default, State(filled, On)), PaintPip);
    private static void PaintPip(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; bool filled = icon.Has(On);
        float c = size / 2f, radius = c - .25f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - c, dy = y + .5f - c, d = MathF.Sqrt(dx * dx + dy * dy), depth = radius - d;
                float coverage = Math.Clamp(depth + .5f, 0, 1);
                if (coverage <= 0) continue;
                float r, g, b;
                if (filled)
                {
                    // Lit from the top left: a pale gold highlight into a deeper gold.
                    float light = Math.Clamp(1 - MathF.Sqrt((dx + c * .35f) * (dx + c * .35f) + (dy + c * .35f) * (dy + c * .35f)) / (size * .85f), 0, 1);
                    r = 168 + 87 * light; g = 132 + 104 * light; b = 46 + 104 * light * light;
                }
                else { r = 12; g = 16; b = 30; }
                // A one-pixel rim (lighter on an empty pip) inside a soft dark edge.
                float rimMix = Math.Clamp(1.6f - depth, 0, 1), edgeMix = Math.Clamp(.8f - depth, 0, 1);
                (float R, float G, float B) rim = filled ? (120, 92, 30) : (104, 116, 150);
                r += (rim.R - r) * rimMix; g += (rim.G - g) * rimMix; b += (rim.B - b) * rimMix;
                r += (4 - r) * edgeMix * .6f; g += (5 - g) * edgeMix * .6f; b += (8 - b) * edgeMix * .6f;
                pixels[y * size + x] = new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255), (byte)(coverage * 255));
            }
    }

    /// <summary>A map marker: a disc in the given colour with a dark rim (the player's own one carries a white ring).</summary>
    public static EnbTextureImage Dot(int size, EnbRgb color, bool ringed = false) => Drawn(new(7, Math.Clamp(size, 4, 64), color, State(ringed, Round)), PaintDot);
    private static void PaintDot(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; var color = icon.Color; bool ringed = icon.Has(Round);
        float c = size / 2f, radius = c - .25f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - c, dy = y + .5f - c, depth = radius - MathF.Sqrt(dx * dx + dy * dy);
                float coverage = Math.Clamp(depth + .5f, 0, 1);
                if (coverage <= 0) continue;
                float r = color.R * 255, g = color.G * 255, b = color.B * 255;
                float rim = ringed ? Math.Clamp(2.6f - depth, 0, 1) : 0, edge = Math.Clamp(1.2f - depth, 0, 1);
                r += (255 - r) * rim; g += (255 - g) * rim; b += (255 - b) * rim;
                r *= 1 - edge * .7f; g *= 1 - edge * .7f; b *= 1 - edge * .7f;
                pixels[y * size + x] = new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255), (byte)(coverage * 255));
            }
    }

    /// <summary>In how many directions <see cref="Heading"/> can point.</summary>
    internal const int Headings = 64;

    /// <summary>The player on a map, an arrowhead that points where he looks: 0 to the right, a quarter of <see cref="Headings"/> up. In the given colour, with a white rim and a dark edge.</summary>
    public static EnbTextureImage Heading(int size, EnbRgb color, int way) => Drawn(new(20, Math.Clamp(size, 8, 64), color, way & Headings - 1), PaintHeading);
    private static void PaintHeading(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width;
        var color = icon.Color;
        var (sin, cos) = MathF.SinCos(icon.Flags * MathF.Tau / Headings);
        float c = size / 2f;
        Vector2 tip = new(c - .5f, 0), back = new(-.72f * c, .68f * c), notch = new(-.36f * c, 0);
        float outer = Vector2.Distance(back, tip), rear = Vector2.Distance(back, notch);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - c, dy = c - y - .5f;
                // Along the way and beside it; both halves are the same.
                var p = new Vector2(dx * cos + dy * sin, MathF.Abs(dy * cos - dx * sin));
                float depth = Math.Min(((back.X - tip.X) * (p.Y - tip.Y) - (back.Y - tip.Y) * (p.X - tip.X)) / outer, ((back.Y - notch.Y) * (p.X - notch.X) - (back.X - notch.X) * (p.Y - notch.Y)) / rear);
                float coverage = Math.Clamp(depth + 1f, 0, 1);
                if (coverage <= 0) continue;
                float rim = Math.Clamp(2f - depth, 0, 1) * .75f, edge = Math.Clamp(.8f - depth, 0, 1) * .8f;
                float r = color.R * 255, g = color.G * 255, b = color.B * 255;
                r += (255 - r) * rim; g += (255 - g) * rim; b += (255 - b) * rim;
                pixels[y * size + x] = new((byte)Math.Clamp(r * (1 - edge), 0, 255), (byte)Math.Clamp(g * (1 - edge), 0, 255), (byte)Math.Clamp(b * (1 - edge), 0, 255), (byte)(coverage * 255));
            }
    }

    /// <summary>The skill-up marker: a green upward triangle with a dark edge, brighter when hovered.</summary>
    public static EnbTextureImage UpArrow(int size, bool hovered) => Drawn(new(4, Math.Clamp(size, 6, 64), default, State(hovered, Hovered)), PaintUpArrow);
    private static void PaintUpArrow(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; bool hovered = icon.Has(Hovered);
        // Triangle corners, inset so the anti-aliased edge stays inside the square.
        float m = size * .14f, ax = size / 2f, ay = m, bx = size - m, by = size - m * 1.3f, cx = m, cy = by;
        (float R, float G, float B) fill = hovered ? (150, 255, 140) : (60, 205, 75), top = hovered ? (210, 255, 200) : (120, 240, 120);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + .5f, py = y + .5f;
                // Signed distance: positive inside, the smallest distance to the three edges.
                float e1 = Edge(px, py, ax, ay, bx, by), e2 = Edge(px, py, bx, by, cx, cy), e3 = Edge(px, py, cx, cy, ax, ay);
                float depth = Math.Min(e1, Math.Min(e2, e3));
                float coverage = Math.Clamp(depth + 1.5f, 0, 1);
                if (coverage <= 0) continue;
                float t = Math.Clamp((py - ay) / (by - ay), 0, 1);
                float r = top.R + (fill.R - top.R) * t, g = top.G + (fill.G - top.G) * t, b = top.B + (fill.B - top.B) * t;
                float edgeMix = Math.Clamp(1 - depth, 0, 1);
                r += (6 - r) * edgeMix; g += (20 - g) * edgeMix; b += (8 - b) * edgeMix;
                pixels[y * size + x] = new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255), (byte)(coverage * 255));
            }
    }
    /// <summary>
    /// A Modern UI check box (or, <paramref name="round"/>, an option button): the button's dark rounded panel with a
    /// light rim (the highlight rim on hover), a green tick (a green dot) when on.
    /// </summary>
    public static EnbTextureImage Check(int size, bool on, bool hovered, bool round = false) => Drawn(new(8, Math.Clamp(size, 8, 64), default, State(on, On) | State(hovered, Hovered) | State(round, Round)), PaintCheck);
    private static void PaintCheck(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; bool on = icon.Has(On), hovered = icon.Has(Hovered), round = icon.Has(Round);
        float c = size / 2f, radius = round ? c - .25f : Math.Max(2, size * .22f);
        (float R, float G, float B) top = (30, 40, 78), bottom = (14, 20, 44), rim = hovered ? (150, 170, 255) : (88, 104, 160), mark = (90, 235, 110);
        float m = size * .26f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + .5f, py = y + .5f, outside;
                if (round) outside = MathF.Sqrt((px - c) * (px - c) + (py - c) * (py - c)) - radius;
                else
                {
                    float qx = Math.Abs(px - c) - (c - radius), qy = Math.Abs(py - c) - (c - radius);
                    outside = MathF.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - radius;
                }
                float coverage = Math.Clamp(.5f - outside, 0, 1);
                if (coverage <= 0) continue;
                float t = py / size, depth = -outside;
                float r = top.R + (bottom.R - top.R) * t, g = top.G + (bottom.G - top.G) * t, b = top.B + (bottom.B - top.B) * t;
                float rimMix = Math.Clamp(2f - depth, 0, 1);
                r += (rim.R - r) * rimMix; g += (rim.G - g) * rimMix; b += (rim.B - b) * rimMix;
                if (on)
                {
                    // The tick: two strokes; the option button: a dot.
                    float d = round ? MathF.Sqrt((px - c) * (px - c) + (py - c) * (py - c)) - size * .2f
                        : Math.Min(Segment(px, py, m, c, c * .85f, size - m * 1.05f), Segment(px, py, c * .85f, size - m * 1.05f, size - m * .9f, m)) - Math.Max(.9f, size * .08f);
                    float a = Math.Clamp(.5f - d, 0, 1);
                    r += (mark.R - r) * a; g += (mark.G - g) * a; b += (mark.B - b) * a;
                }
                pixels[y * size + x] = new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255), (byte)(coverage * 255));
            }
    }
    /// <summary>A thin cyan ring (the map's find pulse), <paramref name="thickness"/> pixels wide (to a quarter pixel).</summary>
    public static EnbTextureImage Ring(int size, float thickness) => Drawn(new(10, Math.Clamp(size, 8, 256), default, (int)Math.Round(thickness * 4)), PaintRing);
    private static void PaintRing(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; float thickness = icon.Flags / 4f;
        float c = size / 2f, radius = c - thickness / 2 - 1, half = thickness / 2;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - c, dy = y + .5f - c, d = Math.Abs(MathF.Sqrt(dx * dx + dy * dy) - radius);
                float alpha = Math.Clamp(half + .5f - d, 0, 1);
                if (alpha > 0) pixels[y * size + x] = new(110, 235, 255, (byte)(alpha * 255));
            }
    }

    /// <summary>A window's resize grip: three short diagonal strokes in the corner, the lower right one unless it is said otherwise, brighter when hovered.</summary>
    public static EnbTextureImage Grip(int size, bool hovered, bool left = false, bool up = false) => Drawn(new(9, Math.Clamp(size, 8, 64), default, State(hovered, Hovered) | State(left, AtLeft) | State(up, AtTop)), PaintGrip);
    private static void PaintGrip(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; bool hovered = icon.Has(Hovered);
        byte r = (byte)(hovered ? 255 : 150), g = (byte)(hovered ? 255 : 170), b = (byte)(hovered ? 120 : 220);
        float half = Math.Max(.6f, size * .05f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = (icon.Has(AtLeft) ? size - 1 - x : x) + .5f, py = (icon.Has(AtTop) ? size - 1 - y : y) + .5f, d = float.MaxValue;
                for (int n = 1; n <= 3; n++)
                {
                    float k = size * (.28f * n);
                    d = Math.Min(d, Segment(px, py, size - 1.5f, size - k, size - k, size - 1.5f));
                }
                float alpha = Math.Clamp(half + .5f - d, 0, 1);
                if (alpha > 0) pixels[y * size + x] = new(r, g, b, (byte)(alpha * 255));
            }
    }

    /// <summary>
    /// A Modern UI tooltip's panel at its exact pixel size: a dark blue rounded panel, lighter at the top, with a thin
    /// light rim. Tooltips come in every size, so only the last few sizes are kept (hovering back and forth between
    /// items reuses them).
    /// </summary>
    public static EnbTextureImage TooltipPanel(int width, int height) => Recent(new(13, Math.Clamp(width, 8, 4096), Math.Clamp(height, 8, 4096), default), PaintTooltipPanel);
    private static readonly (Icon Icon, EnbTextureImage Texture)?[] recentPanels = new (Icon, EnbTextureImage)?[4];
    private static int recentPanelNext;
    private static EnbTextureImage Recent(in Icon icon, Painter paint)
    {
        lock (recentPanels)
        {
            foreach (var kept in recentPanels) if (kept is { } panel && panel.Icon == icon) return panel.Texture;
            // Into its own storage: the card of an item with what is worn beside it has a million pixels.
            var made = EnbTextureImage.CreateSurface(icon.Width, icon.Height);
            paint(made.Resize(icon.Width, icon.Height), icon);
            made.Written();
            recentPanels[recentPanelNext] = (icon, made); recentPanelNext = (recentPanelNext + 1) % recentPanels.Length;
            return made;
        }
    }
    private static void PaintTooltipPanel(Span<EnbColor32> texels, in Icon icon)
    {
        int width = icon.Width, height = icon.Height;
        float radius = Math.Clamp(height * .12f, 3, 7), cx = width / 2f, cy = height / 2f;
        (float R, float G, float B) top = (30, 40, 78), bottom = (14, 19, 42), rim = (96, 118, 186), edge = (4, 6, 12);
        // Farther from both sides than the round corners and the rim reach, a row has one colour.
        int side = (int)MathF.Ceiling(radius) + 3;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (x == side + 1 && x < width - side)
                {
                    texels.Slice(y * width + x, width - side - x).Fill(texels[y * width + side]);
                    x = width - side;
                }

                float qx = Math.Abs(x + .5f - cx) - (cx - radius), qy = Math.Abs(y + .5f - cy) - (cy - radius);
                float outside = MathF.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - radius;
                float coverage = Math.Clamp(.5f - outside, 0, 1);
                if (coverage <= 0) continue;
                float t = Math.Clamp((y + .5f) / Math.Min(height, 48f), 0, 1);
                float r = top.R + (bottom.R - top.R) * t, g = top.G + (bottom.G - top.G) * t, b = top.B + (bottom.B - top.B) * t;
                float depth = -outside, edgeMix = Math.Clamp(1.2f - depth, 0, 1), rimMix = Math.Clamp(2.2f - depth, 0, 1) * (1 - edgeMix);
                r += (rim.R - r) * rimMix; g += (rim.G - g) * rimMix; b += (rim.B - b) * rimMix;
                r += (edge.Item1 - r) * edgeMix; g += (edge.Item2 - g) * edgeMix; b += (edge.Item3 - b) * edgeMix;
                texels[y * width + x] = new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255), (byte)(coverage * 240));
            }
    }

    /// <summary>A map marker: a small diamond with a dark rim, unlike every authored nav, gate or station glyph.</summary>
    public static EnbTextureImage MapNote(EnbRgb fill) => Drawn(new(14, 16, fill), PaintMapNote);
    private static void PaintMapNote(Span<EnbColor32> pixels, in Icon icon)
    {
        const int size=16, samples=4; var fill=Bytes(icon.Color);
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float inner=0,outer=0;
            for(int sy=0;sy<samples;sy++)for(int sx=0;sx<samples;sx++)
            {
                float px=(x+(sx+.5f)/samples)-size/2f, py=(y+(sy+.5f)/samples)-size/2f;
                float d=MathF.Abs(px)+MathF.Abs(py);
                if(d<=5.6f)inner++; else if(d<=7.6f)outer++;
            }
            inner/=samples*samples; outer/=samples*samples;
            float a=inner+outer; if(a<=0)continue;
            float k=inner/a, centre=MathF.Max(0,1-(MathF.Abs(x+.5f-size/2f)+MathF.Abs(y+.5f-size/2f))/2.2f)*k;
            byte C(byte c)=>(byte)Math.Clamp(c*k+(255-c)*centre*.6f,0,255);
            pixels[y*size+x]=new(C(fill.R),C(fill.G),C(fill.B),(byte)(255*a));
        }
    }

    /// <summary>A nav the player avoids: a red ring with a bar through it, with a dark rim.</summary>
    public static EnbTextureImage NoEntry() => Drawn(new(24, 32, new(1, .2f, .17f)), PaintNoEntry);
    private static void PaintNoEntry(Span<EnbColor32> pixels, in Icon icon)
    {
        const int size = 32, samples = 4;
        var fill = Bytes(icon.Color);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float sign = 0, rim = 0;
                for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float px = x + (sx + .5f) / samples - size / 2f, py = y + (sy + .5f) / samples - size / 2f, r = MathF.Sqrt(px * px + py * py), bar = MathF.Abs(px - py) * .7071f;
                        if (r is >= 11.4f and <= 14.4f || r < 11.4f && bar <= 1.5f) sign++;
                        else if (r is >= 10.4f and <= 15.4f || r < 10.4f && bar <= 2.5f) rim++;
                    }

                float all = (sign + rim * .7f) / (samples * samples);
                if (all <= 0) continue;
                float k = sign / (sign + rim);
                pixels[y * size + x] = new((byte)(fill.R * k), (byte)(fill.G * k), (byte)(fill.B * k), (byte)(Math.Min(1, all) * 255));
            }
    }

    /// <summary>A ring round a map marker, with a dark rim on both sides: the mouse is on it, or the arrow points to it.</summary>
    public static EnbTextureImage MapRing(EnbRgb color) => Drawn(new(23, 32, color), PaintMapRing);
    private static void PaintMapRing(Span<EnbColor32> pixels, in Icon icon)
    {
        const int size = 32, samples = 4;
        var fill = Bytes(icon.Color);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float ring = 0, rim = 0;
                for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float px = x + (sx + .5f) / samples - size / 2f, py = y + (sy + .5f) / samples - size / 2f, r = MathF.Sqrt(px * px + py * py);
                        if (r is >= 12.2f and <= 14.4f) ring++;
                        else if (r is >= 11.2f and <= 15.4f) rim++;
                    }

                float all = (ring + rim * .7f) / (samples * samples);
                if (all <= 0) continue;
                float k = ring / (ring + rim);
                pixels[y * size + x] = new((byte)(fill.R * k), (byte)(fill.G * k), (byte)(fill.B * k), (byte)(Math.Min(1, all) * 255));
            }
    }

    /// <summary>The temporary /way pin: a ring with a centre dot, unlike the marker diamonds.</summary>
    public static EnbTextureImage MapPin(EnbRgb fill) => Drawn(new(15, 16, fill), PaintMapPin);
    private static void PaintMapPin(Span<EnbColor32> pixels, in Icon icon)
    {
        const int size=16, samples=4; var fill=Bytes(icon.Color);
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float inner=0,outer=0;
            for(int sy=0;sy<samples;sy++)for(int sx=0;sx<samples;sx++)
            {
                float px=(x+(sx+.5f)/samples)-size/2f, py=(y+(sy+.5f)/samples)-size/2f;
                float r=MathF.Sqrt(px*px+py*py);
                if(r<=2.2f || r>=4.6f && r<=6.4f)inner++; else if(r<=7.6f || r>2.2f && r<3.4f)outer++;
            }
            inner/=samples*samples; outer/=samples*samples;
            float a=inner+outer*.55f; if(a<=0)continue;
            float k=inner/(inner+outer);
            pixels[y*size+x]=new((byte)(fill.R*k),(byte)(fill.G*k),(byte)(fill.B*k),(byte)(Math.Min(1,a)*255));
        }
    }
    private static EnbColor32 Bytes(EnbRgb color) => new((byte)MathF.Round(color.R * 255), (byte)MathF.Round(color.G * 255), (byte)MathF.Round(color.B * 255), 255);

    /// <summary>The waypoint arrow's level mark: a green bar for level; an amber chevron pointing the way to climb (+1)
    /// or descend (-1).</summary>
    public static EnbTextureImage LevelMark(int level) => Drawn(new(16, 24, 16, default, level), PaintLevelMark);
    private static void PaintLevelMark(Span<EnbColor32> pixels, in Icon icon)
    {
        const int w = 24, h = 16, samples = 4; int level = icon.Flags;
        Vector3 colour = level == 0 ? new(.3f, 1, .3f) : new(1, .78f, .2f);
        static float Along(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0, 1); return Vector2.Distance(p, a + ab * t);
        }
        float Shape(Vector2 p) => level == 0 ? Along(p, new(4, 8), new(20, 8))
            : level > 0 ? Math.Min(Along(p, new(4, 12), new(12, 4)), Along(p, new(12, 4), new(20, 12)))
            : Math.Min(Along(p, new(4, 4), new(12, 12)), Along(p, new(12, 12), new(20, 4)));
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float fill = 0, rim = 0;
            for (int sy = 0; sy < samples; sy++)
            for (int sx = 0; sx < samples; sx++)
            {
                float d = Shape(new(x + (sx + .5f) / samples, y + (sy + .5f) / samples));
                if (d <= 1.9f) fill++; else if (d <= 3.2f) rim++;
            }
            fill /= samples * samples; rim /= samples * samples;
            float a = fill + rim * .45f; if (a <= 0) continue;
            var c = colour * (fill / a);
            pixels[y * w + x] = new((byte)(c.X * 255), (byte)(c.Y * 255), (byte)(c.Z * 255), (byte)(Math.Min(1, a) * 255));
        }
    }

    /// <summary>A dark band, strongest toward one edge (<paramref name="strongLeft"/>) and fading toward the other.</summary>
    public static EnbTextureImage Fade(bool strongLeft) => Drawn(new(17, 64, 1, default, State(strongLeft, On)), PaintFade);
    private static void PaintFade(Span<EnbColor32> pixels, in Icon icon)
    {
        const int w = 64; bool strongLeft = icon.Has(On);
        for (int i = 0; i < w; i++)
        {
            float t = i / (float)(w - 1); if (strongLeft) t = 1 - t;
            pixels[i] = new(0, 0, 0, (byte)(Math.Clamp(.08f + .55f * MathF.Pow(t, .8f), 0, 1) * 255));
        }
    }

    /// <summary>A dropdown's arrow: a light chevron pointing down (up while its list is open), the highlight colour on hover.</summary>
    public static EnbTextureImage Chevron(int size, bool hovered, bool up) => Drawn(new(11, Math.Clamp(size, 6, 64), default, State(hovered, Hovered) | State(up, On)), PaintChevron);
    private static void PaintChevron(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width; bool hovered = icon.Has(Hovered), up = icon.Has(On);
        byte r = (byte)(hovered ? 255 : 170), g = (byte)(hovered ? 255 : 195), b = (byte)(hovered ? 120 : 240);
        float half = Math.Max(.75f, size * .09f), side = size * .2f, top = size * .34f, bottom = size * .66f, middle = size / 2f;
        if (up) (top, bottom) = (bottom, top);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + .5f, py = y + .5f;
                float d = Math.Min(Segment(px, py, side, top, middle, bottom), Segment(px, py, middle, bottom, size - side, top));
                float alpha = Math.Clamp(half + .5f - d, 0, 1);
                if (alpha > 0) pixels[y * size + x] = new(r, g, b, (byte)(alpha * 255));
            }
    }

    /// <summary>All hues round a disc, white in its middle.</summary>
    public static EnbTextureImage Wheel(int size) => Drawn(new(21, Math.Clamp(size, 32, 1024), default), PaintWheel);
    private static void PaintWheel(Span<EnbColor32> pixels, in Icon icon)
    {
        int size = icon.Width;
        float middle = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - middle, dy = y + .5f - middle, far = MathF.Sqrt(dx * dx + dy * dy), cover = Math.Clamp(middle - far, 0, 1);
                if (cover > 0) pixels[y * size + x] = Bytes(new EnbOwnColour(MathF.Atan2(dy, dx) / MathF.Tau, Math.Min(1, far / (middle - 1)), 1).Rgb) with { A = (byte)(cover * 255) };
            }
    }

    /// <summary>Black at the left, nothing of it at the right: over a flat color all it can be from dark to bright.</summary>
    public static EnbTextureImage Darkness() => Drawn(new(22, 256, 1, default), PaintDarkness);
    private static void PaintDarkness(Span<EnbColor32> pixels, in Icon icon)
    {
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new(0, 0, 0, (byte)(255 - i));
    }

    // Distance from a point to the line through a and b, positive on the triangle's inside (clockwise corners in screen space).
    private static float Edge(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay, length = MathF.Sqrt(dx * dx + dy * dy);
        return ((px - ax) * dy - (py - ay) * dx) / length * -1;
    }

    private static float Segment(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay, t = Math.Clamp(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy), 0, 1);
        float cx = ax + t * dx - px, cy = ay + t * dy - py;
        return MathF.Sqrt(cx * cx + cy * cy);
    }
}
