using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>WW3D Font3DDataClass (0xD18 bytes, vtable 00B12F38): +0x8 the upper-case name, +0xC the texture, +0x10 the U
/// offset table (256 floats), +0x410 the V offset table, +0x810 the U width table, +0xC10 the V height, +0xC14 the pixel
/// width of each character (bytes), +0xD14 the pixel height (byte). Made by the asset manager's Get_Font3DData 0091E8E0
/// through the constructor 00982340.</summary>
public sealed class EnbFont3DDataClass : EnbRefCountClass
{
    /// <summary>DAT_00C076E4: the surface Load_Font_Image 00982750 and Minimize_Font_Image 00982420 hand on (0 again once
    /// the texture is made).</summary>
    public static EnbSurfaceClass WorkingSurface;

    /// <summary>+0x8: strdup of the name, then _strupr 00A41C70 (the C locale: a..z raised).</summary>
    public string? Name;
    /// <summary>+0xC.</summary>
    public EnbTextureClass? Texture;
    /// <summary>+0x10.</summary>
    public readonly float[] UOffsetTable = new float[256];
    /// <summary>+0x410.</summary>
    public readonly float[] VOffsetTable = new float[256];
    /// <summary>+0x810.</summary>
    public readonly float[] UWidthTable = new float[256];
    /// <summary>+0xC10.</summary>
    public float VHeight;
    /// <summary>+0xC14.</summary>
    public readonly byte[] CharWidths = new byte[256];
    /// <summary>+0xD14.</summary>
    public byte CharHeight;

    /// <summary>The destructor body of vt+4 00982380: the name freed (00A26F5C) and 0 when set; the texture released
    /// (inline) and 0.</summary>
    protected override void Destruct()
    {
        if (Name != null) Name = null;
        Texture?.ReleaseRef();
        Texture = null;
    }

    /// <summary>An empty font data object (the tables 0) for Render2DTextClass's own tests.</summary>
    public EnbFont3DDataClass()
    {
    }

    /// <summary>The constructor 00982340(name) (RET 4): reference 1, the vtable 00B12F38, +0xC = 0; Load_Font_Image
    /// 00982750(name); +0x8 = strdup(name) (00A2BA1C), then +0x8 = _strupr 00A41C70 of it.</summary>
    public EnbFont3DDataClass(EnbDX8Wrapper dx8, IEnbFileFactory files, string name)
    {
        Texture = null;
        LoadFontImage(dx8, files, name);
        Name = StrUpr(name);
    }

    /// <summary>_strupr 00A41C70 with the C locale (DAT_00C411F0 0): each byte 'a'..'z' less 0x20.</summary>
    public static string StrUpr(string s) => string.Create(s.Length, s, static (span, src) =>
    {
        for (int i = 0; i < src.Length; i++)
        {
            char c = src[i];
            span[i] = c > '`' && c < '{' ? (char)(c - 0x20) : c;
        }
    });

    /// <summary>Load_Font_Image 00982750(name) (RET 4): a SurfaceClass from the file (0094D610; 0 when its 0x10 block is not
    /// given); its description (0094D720). Width above height * 8 (unsigned): a strip font: +0xC10 = 1.0, +0xD14 = the height's
    /// low byte; a column x from 0 kept over the codes; codes 0..0x7E: x moved over the empty columns (0094E2A0 true) and then
    /// over the filled ones while below the width; U = start / width, V = 0, the U width = (x - start) / width, the byte width
    /// x - start; codes 0x7F..0xFF: 0. DAT_00C076E4 = the surface, then Minimize_Font_Image 00982420(it). Else a 16 x 16 grid:
    /// cw = width * 0.0625 (00AEC888), ch = height * 0.0625 (stored float); per code i: U = (i % 16) * cw / width, V = (i / 16)
    /// * ch / height, the U width cw / width, the byte width ftol(cw); +0xC10 = ch / height, +0xD14 = ftol(ch); DAT_00C076E4 =
    /// the surface, then 00982610(it). Last, with DAT_00C076E4 set: +0xC = a TextureClass over it (0094B5B0(it, 1)), its
    /// reference released, 0. True.</summary>
    public bool LoadFontImage(EnbDX8Wrapper dx8, IEnbFileFactory files, string name)
    {
        var surface = EnbSurfaceClass.FromFile(dx8, files, name);
        var (_, width, height) = surface.GetDescription();
        if ((uint)width > (uint)height * 8u)
        {
            VHeight = 1f;
            CharHeight = (byte)height;
            int x = 0;
            for (int i = 0; i < 256; i++)
            {
                if (i >= 0x7F)
                {
                    UOffsetTable[i] = 0f;
                    VOffsetTable[i] = 0f;
                    UWidthTable[i] = 0f;
                    CharWidths[i] = 0;
                    continue;
                }
                while (x < width && surface.ColumnIsEmpty(x)) x++;
                int start = x;
                while (x < width && !surface.ColumnIsEmpty(x)) x++;
                float w = width;
                UOffsetTable[i] = (float)start / w;
                VOffsetTable[i] = 0f;
                UWidthTable[i] = (float)(x - start) / w;
                CharWidths[i] = (byte)(x - start);
            }
            WorkingSurface = surface;
            MinimizeFontImage(dx8, surface);
        }
        else
        {
            float wf = (uint)width;
            float h = (uint)height;
            float cw = wf * 0.0625f;
            float ch = h * 0.0625f;
            float uw = cw / wf;
            byte pixelWidth = (byte)(int)cw;
            for (int i = 0; i < 256; i++)
            {
                float u = (float)(i % 16) * cw;
                UOffsetTable[i] = u / wf;
                float v = (float)(i >> 4) * ch;
                VOffsetTable[i] = v / h;
                UWidthTable[i] = uw;
                CharWidths[i] = pixelWidth;
            }
            VHeight = ch / h;
            CharHeight = (byte)(int)ch;
            WorkingSurface = surface;
            MakeProportional(dx8, surface);
        }
        if (!WorkingSurface.IsNull)
        {
            Texture = EnbTextureClass.CreateFromSurface(dx8, WorkingSurface, 1);
            WorkingSurface.ReleaseRef();
            WorkingSurface = default;
        }
        return true;
    }

    /// <summary>00982610(surface) (RET 4), the grid font's measure: its description (0094D720) as floats w, h; per code
    /// i: x0 = ftol(w * U + 0.5), y0 = ftol(h * V + 0.5), x1 = ftol(w * U width + 0.5) + x0, y1 = ftol(h * +0xC10 + 0.5)
    /// + y0 (each product and sum rounded to float); the alpha bounds 0094DFC0((x0, y0), (x1, y1)); right = max x + 1, at
    /// least min x, and min x for codes above 0x80; U = min x / w, the U width = (right - min x) / w, the byte width
    /// right - min x (V kept). Then Minimize_Font_Image 00982420(DAT_00C076E4). 0.</summary>
    public int MakeProportional(EnbDX8Wrapper dx8, EnbSurfaceClass surface)
    {
        var (_, width, height) = surface.GetDescription();
        float w = (uint)width;
        float h = (uint)height;
        for (int i = 0; i < 256; i++)
        {
            float a = w * UOffsetTable[i];
            int minX = (int)(a + 0.5f);
            a = h * VOffsetTable[i];
            int minY = (int)(a + 0.5f);
            a = w * UWidthTable[i];
            int maxX = (int)(a + 0.5f) + minX;
            a = h * VHeight;
            int maxY = (int)(a + 0.5f) + minY;
            surface.AlphaBounds(ref minX, ref minY, ref maxX, ref maxY);
            int right = maxX + 1;
            if (right < minX) right = minX;
            if (i > 0x80) right = minX;
            UOffsetTable[i] = (float)minX / w;
            UWidthTable[i] = (float)(right - minX) / w;
            CharWidths[i] = (byte)(right - minX);
        }
        MinimizeFontImage(dx8, WorkingSurface);
        return 0;
    }

    /// <summary>Minimize_Font_Image 00982420(surface) (RET 4): its description (0094D720) as floats w, h; the side s =
    /// 0x80 when w is below 256.0 (00AFE98C), else 0x100; a new s x s format-7 SurfaceClass (0094D590; 0 when its block
    /// is not given) cleared (0094D800). x = y = 0; per code i: sx = ftol(w * U + 0.5), sy = ftol(h * V + 0.5), cw =
    /// ftol(w * U width + 0.5), chh = ftol(h * +0xC10 + 0.5); with cw not 0: x + cw above s -> y += chh, x = 0, and y +
    /// chh above s -> y -= chh; then the copy 0094DD30(x, y, sx, sy, cw, chh, surface). U = x / s, x += cw, V = y / s,
    /// the U width = (w / s) * the U width. After the codes +0xC10 = (h / s) * +0xC10; the surface's reference released;
    /// DAT_00C076E4 = the new surface.</summary>
    public void MinimizeFontImage(EnbDX8Wrapper dx8, EnbSurfaceClass surface)
    {
        var (_, width, height) = surface.GetDescription();
        float w = (uint)width;
        float h = (uint)height;
        int side = w < 256f ? 0x80 : 0x100;
        var target = EnbSurfaceClass.Create(dx8, side, side, 7);
        target.Clear();
        float s = side;
        float scale = w / s;
        int x = 0, y = 0;
        for (int i = 0; i < 256; i++)
        {
            float a = w * UOffsetTable[i];
            int sx = (int)(a + 0.5f);
            a = h * VOffsetTable[i];
            int sy = (int)(a + 0.5f);
            a = w * UWidthTable[i];
            int cw = (int)(a + 0.5f);
            a = h * VHeight;
            int chh = (int)(a + 0.5f);
            if (cw != 0)
            {
                if (cw + x > side)
                {
                    y += chh;
                    x = 0;
                    if (chh + y > side) y -= chh;
                }
                target.Copy(dx8, x, y, sx, sy, cw, chh, surface);
            }
            UOffsetTable[i] = (float)x / s;
            x += cw;
            VOffsetTable[i] = (float)y / s;
            UWidthTable[i] = scale * UWidthTable[i];
        }
        float hs = h / s;
        VHeight = hs * VHeight;
        surface.ReleaseRef();
        WorkingSurface = target;
    }
}

/// <summary>WW3D Font3DInstanceClass (0x820 bytes, vtable 00B12F40): +0x8 the font data, +0xC the scale, +0x10 the space
/// spacing, +0x14 the inter-character spacing, +0x18 the mono spacing, +0x1C the scaled width table (256 floats), +0x41C
/// the scaled spacing table (+0x49C the space's), +0x81C the scaled height. Made by 009829C0.</summary>
public sealed class EnbFont3DInstanceClass : EnbRefCountClass
{
    /// <summary>+0x8.</summary>
    public EnbFont3DDataClass? FontData;
    /// <summary>+0xC.</summary>
    public float Scale;
    /// <summary>+0x10.</summary>
    public float SpaceSpacing;
    /// <summary>+0x14.</summary>
    public float InterCharSpacing;
    /// <summary>+0x18.</summary>
    public float MonoSpacing;
    /// <summary>+0x1C.</summary>
    public readonly float[] ScaledWidthTable = new float[256];
    /// <summary>+0x41C.</summary>
    public readonly float[] ScaledSpacingTable = new float[256];
    /// <summary>+0x81C.</summary>
    public float ScaledHeight;

    /// <summary>An instance with no data (the tables 0) for Render2DTextClass's own tests.</summary>
    public EnbFont3DInstanceClass()
    {
    }

    /// <summary>The constructor 009829C0(name) (RET 4): reference 1, the vtable 00B12F40; +0x8 = the asset manager
    /// DAT_00BFAEE0's vt+0x68 Get_Font3DData(name); +0x18 = 0, +0xC = 1.0; +0x10 = (float)ftol(the data's pixel width
    /// of 'H' (+0xC5C) * 0.5 (00AE7930)), +0x14 = 1.0; Build_Cached_Tables 00982AD0.</summary>
    public EnbFont3DInstanceClass(string name)
    {
        FontData = EnbW3DAssetManager.Instance!.GetFont3DData(name);
        MonoSpacing = 0f;
        Scale = 1f;
        float half = (float)FontData.CharWidths['H'] * 0.5f;
        int spacing = (int)half;
        InterCharSpacing = 1f;
        SpaceSpacing = spacing;
        BuildCachedTables();
    }

    /// <summary>Build_Cached_Tables 00982AD0 (fastcall): per code i the data's pixel width (+0xC14) as f, the space
    /// (0x20) taking +0x10 instead; scaled width = f * scale; with the mono spacing +0x18 equal to 0.0 (00AE7244; TEST AH
    /// 0x40, so unordered too) the spacing is f + +0x14, else +0x18; scaled spacing = it * scale. Then the scaled height
    /// = the CRT floor 00A26D75 of (the data's pixel height +0xD14 * scale).</summary>
    public void BuildCachedTables()
    {
        for (int i = 0; i < 256; i++)
        {
            float f = FontData!.CharWidths[i];
            if (i == 0x20) f = SpaceSpacing;
            ScaledWidthTable[i] = f * Scale;
            float g = MonoSpacing == 0f || float.IsNaN(MonoSpacing) ? f + InterCharSpacing : MonoSpacing;
            ScaledSpacingTable[i] = g * Scale;
        }
        float h = (float)FontData!.CharHeight * Scale;
        ScaledHeight = MathF.Floor(h);
    }

    /// <summary>The destructor body of vt+4 00982A30: the font data released (inline) and 0.</summary>
    protected override void Destruct()
    {
        FontData?.ReleaseRef();
        FontData = null;
    }
}

/// <summary>WW3D Render2DTextClass (0x610 bytes, vtable 00B125F8: vt+0 the destructor 00973110, vt+4 Reset 00973360) over
/// <see cref="EnbRender2DRenderer"/>: +0x5B4 the font instance, +0x5B8 the location, +0x5C0 the cursor, +0x5C8 the wrap
/// width, +0x5CC the draw extents, +0x5DC the total extents, +0x5EC the block UV, +0x5FC the clip rectangle, +0x60C the
/// clip flag. The sclient's debug text object +0x13C4.</summary>
public sealed class EnbRender2DTextRenderer : EnbRender2DRenderer
{
    /// <summary>+0x5B4.</summary>
    public EnbFont3DInstanceClass? Font;
    /// <summary>+0x5B8.</summary>
    public Vector2 Location;
    /// <summary>+0x5C0.</summary>
    public Vector2 Cursor;
    /// <summary>+0x5C8.</summary>
    public float WrapWidth;
    /// <summary>+0x5CC.</summary>
    public EnbRectClass DrawExtents;
    /// <summary>+0x5DC.</summary>
    public EnbRectClass TotalExtents;
    /// <summary>+0x5EC.</summary>
    public EnbRectClass BlockUV;
    /// <summary>+0x5FC.</summary>
    public EnbRectClass ClipRect;
    /// <summary>+0x60C.</summary>
    public bool IsClippedEnabled;

    /// <summary>The constructor 00972FA0(font) (RET 4): 0096F7C0(this, none); the text fields 0; the vtable 00B125F8;
    /// the coordinate range of (0, 0, 640, 480) folded in: scale 0x3B4CCCCD / 0xBB888889, offset (0, 0) as the raw
    /// writes them, Update_Bias inline; Set_Font 00973450(font); the base Reset inline (the four counts 0, 0096FDF0);
    /// cursor = location, the wrap width, both extents and the clip rectangle 0, the clip flag 0.</summary>
    public EnbRender2DTextRenderer(EnbFont3DInstanceClass? font) : base(null)
    {
        ScaleX = BitConverter.Int32BitsToSingle(0x3B4CCCCD);
        ScaleY = BitConverter.Int32BitsToSingle(unchecked((int)0xBB888889));
        OffsetX = 0f;
        OffsetY = 0f;
        UpdateBias();
        SetFont(font);
        Reset();
    }

    /// <summary>Set_Font 00973450(font): the new font referenced, the old released, stored; with a font: its data's
    /// texture (+0xC) referenced, the old texture released, stored; the block UV = (U[0], V[0], UWidth[0] + U[0],
    /// VHeight + V[0]), then dx = (right - left) * -0.25 and dy = (bottom - top) * -0.25: left -= dx, top -= dy, right =
    /// dx + right, bottom = dy + bottom.</summary>
    public void SetFont(EnbFont3DInstanceClass? font)
    {
        if (font is not null) font.RefCount++;
        Font?.ReleaseRef();
        Font = font;
        if (font is null) return;
        var data = font.FontData!;
        var texture = data.Texture;
        if (texture is not null) texture.RefCount++;
        Texture?.ReleaseRef();
        Texture = texture;
        BlockUV.Top = data.VOffsetTable[0];
        BlockUV.Right = data.UWidthTable[0] + data.UOffsetTable[0];
        BlockUV.Left = data.UOffsetTable[0];
        BlockUV.Bottom = data.VHeight + data.VOffsetTable[0];
        float dx = (BlockUV.Right - BlockUV.Left) * -0.25f;
        float dy = (BlockUV.Bottom - BlockUV.Top) * -0.25f;
        BlockUV.Left = BlockUV.Left - dx;
        BlockUV.Top = BlockUV.Top - dy;
        BlockUV.Right = dx + BlockUV.Right;
        BlockUV.Bottom = dy + BlockUV.Bottom;
    }

    /// <summary>The destructor 00973110 (vt+0): the font released and none, then Render2DClass's 0096F920 inline.</summary>
    public override void Destruct()
    {
        Font?.ReleaseRef();
        Font = null;
        base.Destruct();
    }

    /// <summary>Reset 00973360 (vt+4; 0050D520 calls it every frame on the debug text object): Render2DClass's Reset
    /// inline, cursor = location, the wrap width, the draw and total extents and the clip rectangle 0, the clip flag
    /// 0.</summary>
    public override void Reset()
    {
        base.Reset();
        Cursor = Location;
        WrapWidth = 0f;
        DrawExtents = default;
        TotalExtents = default;
        ClipRect = default;
        IsClippedEnabled = false;
    }

    // The ANSI code page MultiByteToWideChar(CP_ACP = 1252) maps 0x80..0x9F to (the unmapped five map to themselves).
    private static readonly ushort[] Cp1252High =
    [
        0x20AC, 0x0081, 0x201A, 0x0192, 0x201E, 0x2026, 0x2020, 0x2021, 0x02C6, 0x2030, 0x0160, 0x2039, 0x0152, 0x008D,
        0x017D, 0x008F, 0x0090, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2013, 0x2014, 0x02DC, 0x2122, 0x0161, 0x203A,
        0x0153, 0x009D, 0x017E, 0x0178,
    ];

    /// <summary>009738E0(text, colour) (RET 8): a WideStringClass made empty (00BCAF9C, 009E5820(0, 1), the empty
    /// terminator), 009E5CD0 (MultiByteToWideChar(CP_ACP) of the zero-terminated text into a block of its length),
    /// 00973940(this, wide, colour), the string freed (009E5A10).</summary>
    public unsafe void DrawText(ReadOnlySpan<byte> text, uint colour)
    {
        int n = text.IndexOf((byte)0);
        if (n < 0) n = text.Length;
        char* block = (char*)EnbRetailHeap.AllocateMemory(checked((uint)(n + 1) * sizeof(char)));
        var wide = new Span<char>(block, n + 1);
        for (int i = 0; i < n; i++)
        {
            byte b = text[i];
            wide[i] = (char)(b is >= 0x80 and < 0xA0 ? Cp1252High[b - 0x80] : b);
        }
        wide[n] = '\0';
        DrawWide(wide, colour);
        EnbRetailHeap.FreeMemory(block);
    }

    /// <summary>00973940(wide, colour) (RET 8): the draw extents = (location, location); total extents with right - left
    /// equal to 0.0 (TEST AH,0x40) = (location, location) too. Per character c (to the terminator): a space with a wrap
    /// width above 0.0 (TEST AH,0x41) measures the next word: the space's spacing (font +0x49C) plus each following
    /// character's spacing (+0x41C + (c &amp; 0xFF) * 4) while it is above 0x20, plus the cursor x; when the wrap width
    /// + location x is not above it (TEST AH,0x41, unordered too) the line wraps; a newline (0x0A) wraps; any other
    /// character (and a space that fits, or with no wrap width) Draw_Char 00973570(c, colour). A wrap: cursor x =
    /// location x, cursor y = font height (+0x81C) + cursor y.</summary>
    public void DrawWide(ReadOnlySpan<char> text, uint colour)
    {
        DrawExtents = new EnbRectClass(Location.X, Location.Y, Location.X, Location.Y);
        if (TotalExtents.Right - TotalExtents.Left == 0f)
            TotalExtents = new EnbRectClass(Location.X, Location.Y, Location.X, Location.Y);
        int p = 0;
        ushort c = text[p];
        if (c == 0) return;
        do
        {
            p++;
            bool wrap;
            if (c == 0x20 && WrapWidth > 0f)
            {
                var font = Font!;
                float w = font.ScaledSpacingTable[0x20];
                for (int k = p; text[k] != 0 && text[k] > 0x20; k++) w += font.ScaledSpacingTable[text[k] & 0xFF];
                w += Cursor.X;
                float limit = WrapWidth + Location.X;
                wrap = !(limit > w);
            }
            else wrap = c == 0x0A;
            if (wrap)
            {
                Cursor.X = Location.X;
                Cursor.Y = Font!.ScaledHeight + Cursor.Y;
            }
            else DrawChar(c, colour);
            c = text[p];
        }
        while (c != 0);
    }

    /// <summary>Draw_Char 00973570(c, colour) (RET 8): i = c &amp; 0xFF; s = the font's spacing[i], h = its height. With
    /// the clip flag the character is clipped when cursor x &lt; clip left (or unordered), s + cursor x &gt; clip right,
    /// cursor y &lt; clip top (or unordered) or h + cursor y &gt; clip bottom. Not a space and not clipped: the box (x,
    /// y, width[i] + x, h + y) at the cursor; 00970650(vertex count, 0); the vertices Convert_Vert of (l, t), (l, b), (r,
    /// t), (r, b); the UVs (u, v), (u, v1), (u1, v), (u1, v1) from the font data (u = U[i], v = V[i], u1 = UWidth[i] +
    /// U[i], v1 = VHeight + V[i]); the colour four times; the draw extents grown (left kept when below or unordered, top
    /// taken when not above, right / bottom kept when the box's is below or unordered) and the total extents' union
    /// 00973870 with the box. Always: cursor x = s + cursor x.</summary>
    public void DrawChar(ushort c, uint colour)
    {
        int i = c & 0xFF;
        var font = Font!;
        float height = font.ScaledHeight;
        float s = font.ScaledSpacingTable[i];
        bool clipped = false;
        if (IsClippedEnabled)
        {
            if (!(Cursor.X >= ClipRect.Left)) clipped = true;
            else if (s + Cursor.X > ClipRect.Right) clipped = true;
            else if (!(Cursor.Y >= ClipRect.Top)) clipped = true;
            else if (height + Cursor.Y > ClipRect.Bottom) clipped = true;
        }
        if (c != 0x20 && !clipped)
        {
            float left = Cursor.X, top = Cursor.Y;
            float right = font.ScaledWidthTable[i] + Cursor.X;
            float bottom = height + Cursor.Y;
            AddQuadIndices(unchecked((ushort)Vertices.ActiveCount), false);
            AddVertex(left, top);
            AddVertex(left, bottom);
            AddVertex(right, top);
            AddVertex(right, bottom);
            var data = font.FontData!;
            float u = data.UOffsetTable[i], v = data.VOffsetTable[i];
            float u1 = data.UWidthTable[i] + data.UOffsetTable[i];
            float v1 = data.VHeight + data.VOffsetTable[i];
            AddUV(u, v);
            AddUV(u, v1);
            AddUV(u1, v);
            AddUV(u1, v1);
            for (int k = 0; k < 4; k++)
            {
                int slot = Colors.UninitializedAdd();
                Colors[slot] = colour;
            }
            DrawExtents.Left = DrawExtents.Left < left || float.IsNaN(DrawExtents.Left) || float.IsNaN(left) ? DrawExtents.Left : left;
            DrawExtents.Top = top <= DrawExtents.Top || float.IsNaN(top) || float.IsNaN(DrawExtents.Top) ? top : DrawExtents.Top;
            DrawExtents.Right = right < DrawExtents.Right || float.IsNaN(right) || float.IsNaN(DrawExtents.Right) ? DrawExtents.Right : right;
            DrawExtents.Bottom = bottom < DrawExtents.Bottom || float.IsNaN(bottom) || float.IsNaN(DrawExtents.Bottom) ? DrawExtents.Bottom : bottom;
            UnionTotalExtents(new EnbRectClass(left, top, right, bottom));
        }
        Cursor.X = s + Cursor.X;
    }

    /// <summary>00973870(rect) on the total extents (RET 4; FCOM / FNSTSW / TEST AH): left: FCOMP of the extents' left
    /// with the rect's, C0 (below or unordered) keeps the extents', else the rect's; top: FCOMPP of the rect's top with
    /// the extents', C0 | C3 (below, equal or unordered) takes the rect's; right and bottom: FCOMPP of the rect's with the
    /// extents', C0 (below or unordered) keeps the extents', else the rect's.</summary>
    public void UnionTotalExtents(in EnbRectClass r)
    {
        TotalExtents.Left = TotalExtents.Left < r.Left || float.IsNaN(TotalExtents.Left) || float.IsNaN(r.Left) ? TotalExtents.Left : r.Left;
        TotalExtents.Top = r.Top <= TotalExtents.Top || float.IsNaN(r.Top) || float.IsNaN(TotalExtents.Top) ? r.Top : TotalExtents.Top;
        TotalExtents.Right = r.Right < TotalExtents.Right || float.IsNaN(r.Right) || float.IsNaN(TotalExtents.Right) ? TotalExtents.Right : r.Right;
        TotalExtents.Bottom = r.Bottom < TotalExtents.Bottom || float.IsNaN(r.Bottom) || float.IsNaN(TotalExtents.Bottom) ? TotalExtents.Bottom : r.Bottom;
    }

    private void AddVertex(float x, float y)
    {
        int slot = Vertices.UninitializedAdd();
        Vertices[slot] = ConvertVert(x, y);
    }

    private void AddUV(float u, float v)
    {
        int slot = UVCoordinates.UninitializedAdd();
        UVCoordinates[slot] = new Vector2(u, v);
    }
}
