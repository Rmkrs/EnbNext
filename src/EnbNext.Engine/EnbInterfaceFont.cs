using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>An interface font object (0xD30 bytes): +0 the vtable 00AFE94C, its reference counted base at +4 (the vtable
/// 00AFE940 over 00AE7FB0, the count +8; a release to 0 calls the base's slot 0 with ECX = font + 4), +0xC the glyph
/// surface, +0x10 / +0x410 / +0x810 per character code the glyph's u, v and width in texture units, +0xC10 the glyph
/// height in texture units, +0xC14 the scale, +0xC18 / +0xC1C the display size, +0xC20 per code the glyph's width in
/// pixels, +0xD20 the glyph height in pixels, +0xD24, +0xD28 the spacing and +0xD2C the spacing it was made with.
/// 006C2080 makes one per non-empty font file of the chosen resolution set (AllocateMemory(0xD30), constructor 006BBAC0).
/// The vtable 00AFE94C (through its thunks): 0 006BBC90 the scalar deleting destructor, 4 006BCC40 CharWidth, 8 006BCBB0
/// TextWidth, 0xC 006BBC20 WidthOfH, 0x10 006BBC40 Height, 0x14 006BCC70 GetStaticPair, 0x18 006BCED0 SetSpacing, 0x1C
/// 006BCF00 SetLeading, 0x20 006BBC60 LineHeight, 0x24..0x30 006BCCE0 / 006BCD20 / 006BCD60 / 006BCDA0 the screen
/// scalers; the text drawing 006BC950 is DrawText.</summary>
public class EnbInterfaceFont
{
    /// <summary>+8: the reference count.</summary>
    public int RefCount = 1;
    /// <summary>+0xC: the glyph surface (a reference of its own).</summary>
    public EnbSurfaceClass Surface;
    /// <summary>+0x10: per character code the glyph's left in texture units.</summary>
    public readonly float[] U = new float[256];
    /// <summary>+0x410: per character code the glyph's top in texture units.</summary>
    public readonly float[] V = new float[256];
    /// <summary>+0x810: per character code the glyph's width in texture units.</summary>
    public readonly float[] Width = new float[256];
    /// <summary>+0xC10: the glyph height in texture units.</summary>
    public float HeightUV;
    /// <summary>+0xC14: the scale.</summary>
    public float Scale;
    /// <summary>+0xC18 / +0xC1C: the display width and height.</summary>
    public float DisplayWidth, DisplayHeight;
    /// <summary>+0xC20: per character code the glyph's width in pixels.</summary>
    public readonly byte[] PixelWidth = new byte[256];
    /// <summary>+0xD20: the glyph height in pixels.</summary>
    public byte PixelHeight;
    /// <summary>+0xD24.</summary>
    public int FieldD24;
    /// <summary>+0xD28: the spacing.</summary>
    public int Spacing;
    /// <summary>+0xD2C: the spacing the font was made with.</summary>
    public int BaseSpacing;

    /// <summary>A font without the retail constructor: the base for the style manager tests' stand-in fonts.</summary>
    protected EnbInterfaceFont()
    {
    }

    /// <summary>006BBAC0(file, spacing, scale) (thiscall): +8 = 1; +4 the base vtable 00AE7FB0; +0xC = 0; +0xD24 = 0; +0xD20
    /// = 1; +0xD28 = +0xD2C = spacing; +0xC10 = 1.0f; +0xC14 = scale; +0xC18 = 640.0f; +0xC1C = 480.0f; the vtables 00AFE94C
    /// / 00AFE940; the tables +0x10, +0x410, +0x810 zeroed (0x100 dwords each); the 0x40 dwords at +0xC20 = 0x01010101; the
    /// load 006BC3A0(file); +0xD28 = +0xD2C.</summary>
    public EnbInterfaceFont(string file, int spacing, float scale)
    {
        Surface = default;
        FieldD24 = 0;
        PixelHeight = 1;
        Spacing = spacing;
        BaseSpacing = spacing;
        HeightUV = 1f;
        Scale = scale;
        DisplayWidth = 640f;
        DisplayHeight = 480f;
        PixelWidth.AsSpan().Fill(1);
        Load(file);
        Spacing = BaseSpacing;
    }

    /// <summary>The inline add-reference (+8 counted up).</summary>
    public void AddRef() => RefCount++;

    /// <summary>The inline release: +8 counted down; at 0 the base's slot 0 (the scalar deleting destructor).</summary>
    public void Release()
    {
        if (--RefCount == 0) DeleteThis();
    }

    /// <summary>The base's slot 0 (with ECX = font + 4): 0045CC10 (Delete_This) calls the base vtable 00AFE940's slot 4,
    /// the font's scalar deleting destructor with flags 1.</summary>
    protected virtual void DeleteThis() => ScalarDeletingDestructor(1);

    /// <summary>FreeMemory of the scalar deleting destructor: the font is gone in retail; nothing may use it after.</summary>
    public bool Freed { get; private set; }

    /// <summary>Slot 0 006BBC90(flags) (thunk 00419213): the destructor 006BBCC0 (through 00413327), then FreeMemory
    /// when (flags &amp; 1).</summary>
    public virtual void ScalarDeletingDestructor(byte flags)
    {
        Destruct();
        if ((flags & 1) != 0) Freed = true;
    }

    /// <summary>006BBCC0 (fastcall): the surface +0xC released (its count down, vt+0 at 0) and +0xC = 0 when set; then
    /// the base vtable 00AE7FB0 at +4 and 00AFC19C at +0.</summary>
    protected void Destruct()
    {
        if (!Surface.IsNull)
        {
            Surface.ReleaseRef();
            Surface = default;
        }
    }

    /// <summary>Slot 4 006BCC40(c) (thunk 00401B31): the pixel width of code c &amp; 0xFF plus +0xD28.</summary>
    public virtual int CharWidth(int c) => PixelWidth[c & 0xFF] + Spacing;

    /// <summary>Slot 8 006BCBB0(text) (thunk 00414204): none -&gt; ReportFailIfTriggered(00B92254, font3d.cpp 00B92220,
    /// 0x1E8) and 0. Else the sum over the bytes up to the first 0 of the pixel width plus +0xD28 (read once); a
    /// negative +0xD28 is then taken off the sum once.</summary>
    public virtual int TextWidth(ReadOnlySpan<byte> text)
    {
        if (text.IsEmpty)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92254, 0x00B92220, 0x1E8);
            return 0;
        }
        int sum = 0;
        int spacing = Spacing;
        for (int i = 0; text[i] != 0; i++) sum += PixelWidth[text[i]] + spacing;
        if (Spacing < 0) sum -= Spacing;
        return sum;
    }

    /// <summary>Slot 0xC 006BBC20 (thunk 0040A3DF): the byte +0xC68, the pixel width of 'H' (0x48).</summary>
    public virtual byte WidthOfH() => PixelWidth[0x48];

    /// <summary>Slot 0x10 006BBC40 (thunk 0041429F): +0xD20 zero-extended.</summary>
    public virtual int Height() => PixelHeight;

    /// <summary>DAT_00BE67A8 / DAT_00BE67AC: the function-static pair of 006BCC70 (guard bit 1 of DAT_00BE67B0, exit
    /// handler 006BCCC0, which does nothing). Nothing in client.exe writes it (only 006BCC70's two reads), so it stays
    /// the zero-initialised image's 0, 0.</summary>
    public static (int First, int Second) StaticPair;

    /// <summary>DAT_00BE67B0 bit 1: the static's first use registered its exit handler (RegisterProcessExitHandler).</summary>
    public static bool StaticPairRegistered;

    /// <summary>Slot 0x14 006BCC70(out) (thunk 004086A7): the guard's first use registers the exit handler
    /// 006BCCC0; the static pair copied out.</summary>
    public virtual (int First, int Second) GetStaticPair()
    {
        if (!StaticPairRegistered) StaticPairRegistered = true;
        return StaticPair;
    }

    /// <summary>Slot 0x18 006BCED0(spacing) (thunk 0041193C): below +0xD2C -&gt; +0xD28 unchanged and returned; else
    /// +0xD28 = spacing, returned.</summary>
    public virtual int SetSpacing(int spacing)
    {
        if (spacing < BaseSpacing) return Spacing;
        Spacing = spacing;
        return spacing;
    }

    /// <summary>Slot 0x1C 006BCF00(leading) (thunk 00404881): m = -(vt+0x10 / 2) (signed); leading &lt; m -&gt; +0xD24
    /// = m, returned; else +0xD24 = leading, returned.</summary>
    public virtual int SetLeading(int leading)
    {
        int m = -(Height() / 2);
        if (leading < m)
        {
            FieldD24 = m;
            return m;
        }
        FieldD24 = leading;
        return leading;
    }

    /// <summary>Slot 0x20 006BBC60 (thunk 0040A1D2): +0xD20 zero-extended plus +0xD24.</summary>
    public virtual int LineHeight() => PixelHeight + FieldD24;

    /// <summary>Slot 0x24 006BCCE0(text, p) (thunk 004123A0): FILD vt+8(text), FMUL +0xC14; FLD p, FDIV +0xC18;
    /// FMULP.</summary>
    public virtual float ScreenTextWidth(ReadOnlySpan<byte> text, float p)
    {
        float scaled = (float)TextWidth(text) * Scale;
        float part = p / DisplayWidth;
        return scaled * part;
    }

    /// <summary>Slot 0x28 006BCD20(c, p) (thunk 0040D26A): FILD vt+4(c), FMUL +0xC14; FLD p, FDIV +0xC18;
    /// FMULP.</summary>
    public virtual float ScreenCharWidth(int c, float p)
    {
        float scaled = (float)CharWidth(c) * Scale;
        float part = p / DisplayWidth;
        return scaled * part;
    }

    /// <summary>Slot 0x2C 006BCD60(p) (thunk 00415D7F): FILD vt+0x10, FMUL +0xC14; FLD p, FDIV +0xC1C;
    /// FMULP.</summary>
    public virtual float ScreenHeight(float p)
    {
        float scaled = (float)Height() * Scale;
        float part = p / DisplayHeight;
        return scaled * part;
    }

    /// <summary>Slot 0x30 006BCDA0(p) (thunk 0040FC4F): FILD vt+0x20, FMUL +0xC14; FLD p, FDIV +0xC1C;
    /// FMULP.</summary>
    public virtual float ScreenLineHeight(float p)
    {
        float scaled = (float)LineHeight() * Scale;
        float part = p / DisplayHeight;
        return scaled * part;
    }

    /// <summary>006BC950(text, destination) (thiscall, RET 8): none -&gt; ReportFailIfTriggered(00B92254, 00B92220, 0x1B7).
    /// The surface +0xC's description (0094D720); W / H (FILD); the space glyph's sx = __ftol(W * u[' '] + 0.5f) and sy =
    /// __ftol(H * v[' '] + 0.5f) (00AE7930); h = +0xD20. An empty text stops there. Per byte c at i, from x = 0: gx =
    /// __ftol(Wf * u[c] + 0.5f), gy = __ftol(Hf * v[c] + 0.5f), gw = __ftol(Wf * width[c] + 0.5f); a space after the first
    /// byte with a negative +0xD28: the copy 0094DD30(x - spacing, 0, gx, gy, gw + spacing, h, +0xC), else 0094DD30(x, 0,
    /// gx, gy, gw, h, +0xC); x += gw; a positive +0xD28 is filled with the space glyph in strips of at most 4 columns
    /// (0094DD30(x + k, 0, sx, sy, n, h, +0xC)); x += +0xD28.</summary>
    public void DrawText(ReadOnlySpan<byte> text, EnbSurfaceClass destination)
    {
        if (text.IsEmpty)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92254, 0x00B92220, 0x1B7);
            return;
        }
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        var glyphs = Surface;
        var (_, width, height) = glyphs.GetDescription();
        float wf = width;
        float hf = height;
        int spaceX = (int)(wf * U[0x20] + 0.5f);
        int spaceY = (int)(hf * V[0x20] + 0.5f);
        int h = PixelHeight;
        if (text[0] == 0) return;
        int x = 0;
        for (int i = 0; ; )
        {
            byte c = text[i];
            int gx = (int)(wf * U[c] + 0.5f);
            int gy = (int)(hf * V[c] + 0.5f);
            int gw = (int)(wf * Width[c] + 0.5f);
            if (c == 0x20 && i > 0 && Spacing < 0)
                destination.Copy(dx8, x - Spacing, 0, gx, gy, Spacing + gw, h, glyphs);
            else
                destination.Copy(dx8, x, 0, gx, gy, gw, h, glyphs);
            x += gw;
            int rest = Spacing;
            if (rest > 0)
            {
                int k = 0;
                do
                {
                    int n = rest > 4 ? 4 : rest;
                    destination.Copy(dx8, k + x, 0, spaceX, spaceY, n, h, glyphs);
                    rest -= n;
                    k += n;
                }
                while (rest > 0);
            }
            x += Spacing;
            i++;
            if (text[i] == 0) break;
        }
    }

    /// <summary>006BC3A0(file) (thiscall, RET 4): GetDisplayModeInfo 009178F0 (the DX8 wrapper's display size, as 00974CD0
    /// reads it); a width of 0 reports (00B92218, font3d.cpp 00B92220, 0x233), a height of 0 (00B92210, 0x234); +0xC18 /
    /// +0xC1C = the width / height (FILD), or 1.0f (00AE7240) when 0. The surface AllocateMemory(0x10) and 0094D610(file)
    /// taken by a smart pointer without a reference (004027CA); none reports ("surface" 00B92204, 0x14F). Its description
    /// (0094D720); a format other than 7: a width x height format-7 surface (0094D590) copied from it (0094DD30(0, 0, 0, 0,
    /// width, height)), referenced, the old one released, the new one kept and its creating reference released. Width &gt;
    /// height * 8 (unsigned): a strip font: +0xC10 = 1.0f, +0xD20 = the height; codes 0..0x20 get u, v, width 0 and pixel
    /// width 0; each later code skips the empty columns (0094E2A0 true) and counts the filled ones from there (both while x
    /// &lt; width), u = start / width, v = 0, width = (x - start) / width (FILD / FDIV), pixel width = x - start. Otherwise
    /// a 16 x 16 grid (x87, raw 006BC6BB..006BC7CD): W = width, H = height, cw = W * 0.0625f (00AEC888), ch = H * 0.0625f,
    /// every code: u = (i % 16) * cw / W, v = (i / 16) * ch / H, width = cw / W, pixel width = __ftol(cw); +0xC10 = ch / H;
    /// +0xD20 = __ftol(ch); then 006BC120(this, the surface). In both the surface goes to +0xC (referenced, the old one
    /// released, the local's reference released); true.</summary>
    public bool Load(string file)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        int displayWidth = dx8.DisplayWidth, displayHeight = dx8.DisplayHeight;
        if (displayWidth == 0) EnbRetailReport.ReportAssertionFailure(0x00B92218, 0x00B92220, 0x233);
        if (displayHeight == 0) EnbRetailReport.ReportAssertionFailure(0x00B92210, 0x00B92220, 0x234);
        DisplayWidth = displayWidth != 0 ? displayWidth : 1f;
        DisplayHeight = displayHeight != 0 ? displayHeight : 1f;
        EnbSurfaceClass surface = EnbSurfaceClass.FromFile(dx8, EnbW3DAssetManager.Instance!.FileFactory!, file);
        if (surface.IsNull) EnbRetailReport.ReportAssertionFailure(0x00B92204, 0x00B92220, 0x14F);
        var (format, width, height) = surface.GetDescription();
        if (format != 7)
        {
            var converted = EnbSurfaceClass.Create(dx8, width, height, 7);
            converted.Copy(dx8, 0, 0, 0, 0, width, height, surface);
            converted.AddRef();
            surface.ReleaseRef();
            surface = converted;
            converted.ReleaseRef();
        }
        if ((uint)width > unchecked((uint)(height * 8)))
        {
            HeightUV = 1f;
            PixelHeight = (byte)height;
            int x = 0;
            for (int code = 0; code < 0x100; code++)
            {
                if (code < 0x21)
                {
                    U[code] = 0f;
                    V[code] = 0f;
                    Width[code] = 0f;
                    PixelWidth[code] = 0;
                    continue;
                }
                while (x < width && surface.ColumnIsEmpty(x)) x++;
                int start = x;
                while (x < width && !surface.ColumnIsEmpty(x)) x++;
                int run = x - start;
                U[code] = (float)start / width;
                V[code] = 0f;
                Width[code] = (float)run / width;
                PixelWidth[code] = (byte)(x - start);
            }
            SetSurface(surface);
            return true;
        }
        float w = (uint)width;
        float h = (uint)height;
        float cw = w * 0.0625f;
        float ch = h * 0.0625f;
        float widthUV = cw / w;
        byte advance = (byte)(int)cw;
        for (int i = 0; i < 0x100; i++)
        {
            U[i] = (float)(i % 16) * cw / w;
            V[i] = (float)(i / 16) * ch / h;
            Width[i] = widthUV;
            PixelWidth[i] = advance;
        }
        HeightUV = ch / h;
        PixelHeight = (byte)(int)ch;
        SetSurface(surface);
        MeasureGlyphs(Surface);
        return true;
    }

    // The smart pointer's assignment to +0xC: the new one referenced, the old one released, then the local's release.
    private void SetSurface(EnbSurfaceClass surface)
    {
        surface.AddRef();
        if (!Surface.IsNull) Surface.ReleaseRef();
        Surface = surface;
        surface.ReleaseRef();
    }

    /// <summary>006BC120(surface) (thiscall, RET 4): the description (0094D720); Wf = width, Hf = height (FILD qword,
    /// stored as floats); top = __ftol(height), bottom 0, the advance 0. Per code i: x0 = __ftol(Wf * u + 0.5), y0 =
    /// __ftol(Hf * v + 0.5), x1 = __ftol(Wf * width + 0.5) + x0, y1 = __ftol(Hf * +0xC10 + 0.5) + y0 (00AE8728, each sum
    /// rounded to the 24-bit precision); the alpha bounds 0094DFC0 of (x0, y0)..(x1, y1); right = bounds max.x + 1, left =
    /// bounds min.x. No advance yet and right &gt; left: the advance = right - left, or 1 - +0xD2C when +0xD2C plus it is
    /// not above 0. right &lt;= left (an empty glyph): left = x0, right = x0 + the advance, or without one x0 + 1 (less
    /// +0xD2C when it is negative). top = min(top, bounds min.y - y0), bottom = max(bottom, bounds max.y - y0); u = left /
    /// Wf, width = (right - left) / Wf, pixel width = right - left. After the 256: top not 0 -&gt; every v += top / Hf
    /// (FLD, FADD); +0xD20 = (byte)(bottom - top + 1); +0xC10 = that byte / Hf.</summary>
    public void MeasureGlyphs(EnbSurfaceClass surface)
    {
        var (_, width, height) = surface.GetDescription();
        float wf = (uint)width;
        float hf = (uint)height;
        int top = (int)hf;
        int bottom = 0;
        int advance = 0;
        for (int i = 0; i < 0x100; i++)
        {
            int x0 = (int)(wf * U[i] + 0.5f);
            int y0 = (int)(hf * V[i] + 0.5f);
            int x1 = (int)(wf * Width[i] + 0.5f) + x0;
            int y1 = (int)(hf * HeightUV + 0.5f) + y0;
            int minX = x0, minY = y0, maxX = x1, maxY = y1;
            surface.AlphaBounds(ref minX, ref minY, ref maxX, ref maxY);
            int right = maxX + 1;
            int left = minX;
            bool tight = false;
            if (advance == 0)
            {
                if (right > minX)
                {
                    advance = right - minX;
                    if (BaseSpacing + advance <= 0) advance = 1 - BaseSpacing;
                    tight = true;
                }
            }
            else if (right > minX) tight = true;
            if (!tight)
            {
                left = x0;
                if (advance != 0) right = x0 + advance;
                else
                {
                    right = x0 + 1;
                    if (BaseSpacing < 0) right -= BaseSpacing;
                }
            }
            if (minY - y0 < top) top = minY - y0;
            if (maxY - y0 > bottom) bottom = maxY - y0;
            U[i] = (float)left / wf;
            Width[i] = (float)(right - left) / wf;
            PixelWidth[i] = (byte)(right - left);
        }
        if (top != 0)
        {
            float shift = (float)top / hf;
            for (int i = 0; i < 0x100; i++) V[i] = shift + V[i];
        }
        byte pixelHeight = (byte)(bottom - top + 1);
        PixelHeight = pixelHeight;
        HeightUV = (float)pixelHeight / hf;
    }
}
