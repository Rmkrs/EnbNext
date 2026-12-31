using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A 0xC-byte entry of the text style (+0x68 / +0x74 / +0x80): a StringClass name and two floats (reset to
/// 1.0f and -1.0f by 006BE0E0); copied by 006D0F70.</summary>
public struct EnbTextStyleNamedPair
{
    /// <summary>+0: the name.</summary>
    public EnbStringClass Name;
    /// <summary>+4 / +8: the two dwords (floats).</summary>
    public float A, B;

    /// <summary>The name's constructor.</summary>
    public EnbTextStyleNamedPair() => Name = new EnbStringClass();

    /// <summary>006D0F70(source) (thiscall): the name assigned as 0048C500 does (inline), then +4 and +8 copied.</summary>
    public void Assign(ref readonly EnbTextStyleNamedPair source)
    {
        Name.Assign(in source.Name);
        A = source.A;
        B = source.B;
    }
}

/// <summary>The interface text style (0xEC bytes; the text element keeps one at +0xF4, the style manager DAT_00BE67B8
/// hands them out by name). Constructor 006BDA40, reset 006BE0E0, destructor 0067F490 (raw 006BE0E0). The StringClass
/// members are retail's own strings (<see cref="EnbStringClass"/>), written in place.</summary>
public sealed unsafe class EnbTextStyle
{
    /// <summary>What it holds, on the retail heap: made with the style, freed in <see cref="Destroy"/>, as retail's 0xEC bytes are with the element or the manager's entry.</summary>
    private struct Block
    {
        public EnbStringClass Name, String04, String08, String0C, String10;
        public int Dword14, Dword18;
        public EnbInline2<EnbStringClass> FontNames, ColourNames;
        public int Dword2C, Dword30;
        public float F34, F38, F3C, F40, F44, F48, F4C, F50, F54, F58, F5C, F60;
        public byte Byte64, Byte65;
        public EnbTextStyleNamedPair Pair68, Pair74, Pair80;
        public EnbInline4<EnbStringClass> Names8C, Names9C, NamesAC, NamesBC, NamesCC, NamesDC;
    }

    private Block* _block = (Block*)EnbRetailHeap.AllocateMemory((uint)sizeof(Block));

    /// <summary>It is destroyed; nothing of it may be read any more.</summary>
    public bool Destroyed => _block == null;

    private static readonly byte[] NewStringInfo = "NewStringInfo\0"u8.ToArray();
    private static readonly byte[] EmptyText = "\0"u8.ToArray();
    private static readonly byte[] Space6 = "space6\0"u8.ToArray();
    private static readonly byte[] White = "WHITE\0"u8.ToArray();
    private static readonly byte[] Black = "BLACK\0"u8.ToArray();

    /// <summary>+0x00: the style's name.</summary>
    public ref EnbStringClass Name => ref _block->Name;
    /// <summary>+0x04 / +0x08 / +0x0C / +0x10: four strings (the text element's +0xF8 / +0xFC (its text) / +0x100 /
    /// +0x104).</summary>
    public ref EnbStringClass String04 => ref _block->String04;
    public ref EnbStringClass String08 => ref _block->String08;
    public ref EnbStringClass String0C => ref _block->String0C;
    public ref EnbStringClass String10 => ref _block->String10;
    /// <summary>+0x14 / +0x18.</summary>
    public ref int Dword14 => ref _block->Dword14;
    public ref int Dword18 => ref _block->Dword18;
    /// <summary>+0x1C[2]: the font names ("space6"; 006C2BF0 looks one up by the element's +0x40C index).</summary>
    public ref EnbInline2<EnbStringClass> FontNames => ref _block->FontNames;
    /// <summary>+0x24[2]: the colour names ("WHITE", "BLACK"; 006C2D00 looks them up).</summary>
    public ref EnbInline2<EnbStringClass> ColourNames => ref _block->ColourNames;
    /// <summary>+0x2C / +0x30 (1 and 3 after the reset).</summary>
    public ref int Dword2C => ref _block->Dword2C;
    public ref int Dword30 => ref _block->Dword30;
    /// <summary>+0x34..+0x60: twelve dwords (floats; +0x34 / +0x38 scaled by 006D5170, +0x50 scaled and __ftol'd into
    /// the element's +0x26C).</summary>
    public ref float F34 => ref _block->F34;
    public ref float F38 => ref _block->F38;
    public ref float F3C => ref _block->F3C;
    public ref float F40 => ref _block->F40;
    public ref float F44 => ref _block->F44;
    public ref float F48 => ref _block->F48;
    public ref float F4C => ref _block->F4C;
    public ref float F50 => ref _block->F50;
    public ref float F54 => ref _block->F54;
    public ref float F58 => ref _block->F58;
    public ref float F5C => ref _block->F5C;
    public ref float F60 => ref _block->F60;
    /// <summary>+0x64 / +0x65.</summary>
    public ref byte Byte64 => ref _block->Byte64;
    public ref byte Byte65 => ref _block->Byte65;
    /// <summary>+0x68 / +0x74 / +0x80.</summary>
    public ref EnbTextStyleNamedPair Pair68 => ref _block->Pair68;
    public ref EnbTextStyleNamedPair Pair74 => ref _block->Pair74;
    public ref EnbTextStyleNamedPair Pair80 => ref _block->Pair80;
    /// <summary>+0x8C / +0x9C / +0xAC / +0xBC / +0xCC / +0xDC: six arrays of four names (006D5170 looks each up with
    /// 006C2E10).</summary>
    public ref EnbInline4<EnbStringClass> Names8C => ref _block->Names8C;
    public ref EnbInline4<EnbStringClass> Names9C => ref _block->Names9C;
    public ref EnbInline4<EnbStringClass> NamesAC => ref _block->NamesAC;
    public ref EnbInline4<EnbStringClass> NamesBC => ref _block->NamesBC;
    public ref EnbInline4<EnbStringClass> NamesCC => ref _block->NamesCC;
    public ref EnbInline4<EnbStringClass> NamesDC => ref _block->NamesDC;

    /// <summary>006BDA40 (fastcall): the five strings +0..+0x10, the arrays +0x1C / +0x24 (ConstructFixedStrideArray
    /// with 004111BC), the three pair names, the six arrays of four (each the StringClass default constructor), then
    /// the reset 006BE0E0.</summary>
    public EnbTextStyle()
    {
        Name = new EnbStringClass();
        String04 = new EnbStringClass();
        String08 = new EnbStringClass();
        String0C = new EnbStringClass();
        String10 = new EnbStringClass();
        Fill(FontNames.AsSpan());
        Fill(ColourNames.AsSpan());
        Pair68 = new EnbTextStyleNamedPair();
        Pair74 = new EnbTextStyleNamedPair();
        Pair80 = new EnbTextStyleNamedPair();
        Fill(Names8C.AsSpan());
        Fill(Names9C.AsSpan());
        Fill(NamesAC.AsSpan());
        Fill(NamesBC.AsSpan());
        Fill(NamesCC.AsSpan());
        Fill(NamesDC.AsSpan());
        Reset();
    }

    private static void Fill(Span<EnbStringClass> a)
    {
        for (int i = 0; i < a.Length; i++) a[i] = new EnbStringClass();
    }

    /// <summary>006BE0E0 (fastcall), in its write order: +0 "NewStringInfo", +4..+0x10 "" (00BDA908), +0x1C / +0x20
    /// "space6" (each the inline copy: EnsureCapacity(n), 0048E910(n - 1), n bytes); +0x14 = +0x18 = 0; +0x24 "WHITE",
    /// +0x28 "BLACK"; +0x2C = 1, +0x30 = 3, +0x34..+0x50 = 0, +0x5C = 1.0f, +0x60 = 0, +0x54 = 0, +0x58 = 1.0f, bytes
    /// +0x64 / +0x65 = 0; each pair's name "" (0048CA70) with +4 = 1.0f, +8 = -1.0f; then four rounds of the six arrays'
    /// entry i = "" (0048CA70).</summary>
    public void Reset()
    {
        Name.AssignCString(NewStringInfo);
        String04.AssignCString(EmptyText);
        String08.AssignCString(EmptyText);
        String0C.AssignCString(EmptyText);
        String10.AssignCString(EmptyText);
        FontNames[0].AssignCString(Space6);
        FontNames[1].AssignCString(Space6);
        Dword14 = 0;
        Dword18 = 0;
        ColourNames[0].AssignCString(White);
        ColourNames[1].AssignCString(Black);
        Dword2C = 1;
        Dword30 = 3;
        F34 = 0f;
        F38 = 0f;
        F3C = 0f;
        F40 = 0f;
        F44 = 0f;
        F48 = 0f;
        F4C = 0f;
        F50 = 0f;
        F5C = 1f;
        F60 = 0f;
        F54 = 0f;
        F58 = 1f;
        Byte64 = 0;
        Byte65 = 0;
        ResetPair(ref Pair68);
        ResetPair(ref Pair74);
        ResetPair(ref Pair80);
        for (int i = 0; i < 4; i++)
        {
            Names8C[i].AssignCString(EmptyText);
            Names9C[i].AssignCString(EmptyText);
            NamesAC[i].AssignCString(EmptyText);
            NamesBC[i].AssignCString(EmptyText);
            NamesCC[i].AssignCString(EmptyText);
            NamesDC[i].AssignCString(EmptyText);
        }
    }

    /// <summary>The inline style copy of the text element's constructors 006D47C0 (from the style 006C2F20 found) and
    /// 006D4C70 (from the by-value style), in 006D47C0's order: +0..+0x10 assigned (0048C500), +0x14 / +0x18 copied,
    /// +0x1C[2] and +0x24[2] assigned, +0x2C / +0x30 and the twelve dwords +0x34..+0x60 copied, the bytes +0x64 / +0x65,
    /// the pairs +0x68 / +0x74 / +0x80 (006D0F70), then the six arrays of four +0x8C..+0xDC assigned (0048C500).</summary>
    public void CopyFrom(EnbTextStyle source)
    {
        Name.Assign(source.Name);
        String04.Assign(source.String04);
        String08.Assign(source.String08);
        String0C.Assign(source.String0C);
        String10.Assign(source.String10);
        Dword14 = source.Dword14;
        Dword18 = source.Dword18;
        for (int i = 0; i < 2; i++) FontNames[i].Assign(source.FontNames[i]);
        for (int i = 0; i < 2; i++) ColourNames[i].Assign(source.ColourNames[i]);
        Dword2C = source.Dword2C;
        Dword30 = source.Dword30;
        F34 = source.F34;
        F38 = source.F38;
        F3C = source.F3C;
        F40 = source.F40;
        F44 = source.F44;
        F48 = source.F48;
        F4C = source.F4C;
        F50 = source.F50;
        F54 = source.F54;
        F58 = source.F58;
        F5C = source.F5C;
        F60 = source.F60;
        Byte64 = source.Byte64;
        Byte65 = source.Byte65;
        Pair68.Assign(in source.Pair68);
        Pair74.Assign(in source.Pair74);
        Pair80.Assign(in source.Pair80);
        for (int i = 0; i < 4; i++) Names8C[i].Assign(source.Names8C[i]);
        for (int i = 0; i < 4; i++) Names9C[i].Assign(source.Names9C[i]);
        for (int i = 0; i < 4; i++) NamesAC[i].Assign(source.NamesAC[i]);
        for (int i = 0; i < 4; i++) NamesBC[i].Assign(source.NamesBC[i]);
        for (int i = 0; i < 4; i++) NamesCC[i].Assign(source.NamesCC[i]);
        for (int i = 0; i < 4; i++) NamesDC[i].Assign(source.NamesDC[i]);
    }

    private static void ResetPair(ref EnbTextStyleNamedPair p)
    {
        p.Name.AssignCString(EmptyText);
        p.A = 1f;
        p.B = -1f;
    }

    /// <summary>0067F490 (fastcall): the destructor, in its order: the six arrays from +0xDC down to +0x8C (each
    /// 00A26564 with 009CF4B0, the last entry first), the pair names +0x80 / +0x74 / +0x68, the arrays +0x24 and +0x1C,
    /// then +0x10, +0x0C, +0x08, +0x04, +0x00 (009CF4B0 each).</summary>
    public void Destroy()
    {
        if (_block == null) return;
        FreeArray(NamesDC.AsSpan());
        FreeArray(NamesCC.AsSpan());
        FreeArray(NamesBC.AsSpan());
        FreeArray(NamesAC.AsSpan());
        FreeArray(Names9C.AsSpan());
        FreeArray(Names8C.AsSpan());
        Pair80.Name.Free();
        Pair74.Name.Free();
        Pair68.Name.Free();
        FreeArray(ColourNames.AsSpan());
        FreeArray(FontNames.AsSpan());
        String10.Free();
        String0C.Free();
        String08.Free();
        String04.Free();
        Name.Free();
        EnbRetailHeap.FreeMemory(_block);
        _block = null;
    }

    private static void FreeArray(Span<EnbStringClass> a)
    {
        for (int i = a.Length - 1; i >= 0; i--) a[i].Free();
    }
}

/// <summary>The text element's font text texture holder (0x10 bytes at the element's +0x2D0 and +0x2E0; fonttexture.cpp):
/// +0 the texture side, +4 the text it holds (DuplicateCString), +8 the font object (reference counted), +0xC the
/// texture. Constructor 006D8B90; its build 006D8DC0.</summary>
public sealed unsafe class EnbFontTextTexture
{
    /// <summary>DAT_00BE67CC: the holders made.</summary>
    public static int HoldersMade;
    /// <summary>DAT_00BE67D8: the holder textures made.</summary>
    public static int TexturesMade;
    /// <summary>DAT_00BE67C8: the shared surface every holder draws its text into (none at first).</summary>
    public static EnbSurfaceClass SharedSurface;
    /// <summary>DAT_00BE67D0: the shared surfaces made again because a text did not fit.</summary>
    public static int SharedSurfacesRemade;
    /// <summary>DAT_00BE67D4: the holder textures made again at a new side.</summary>
    public static int TexturesRemade;

    private static readonly byte[] EmptyText = [0];
    private static readonly byte[] SpaceText = [0x20, 0];

    /// <summary>DuplicateCString 009D05B0: a new block of the text's bytes up to and with its terminator.</summary>
    private static byte* DuplicateCString(ReadOnlySpan<byte> text)
    {
        int n = EnbStringClass.StrLen(text) + 1;
        byte* copy = (byte*)EnbRetailHeap.AllocateMemory((uint)n);
        text[..n].CopyTo(new Span<byte>(copy, n));
        return copy;
    }

    /// <summary>006D8DC0(font, text, lines) (thiscall, RET 0xC; the font passed through a pointer to the caller's font
    /// pointer, read as its value): a null text reports (ReportFailIfTriggered 00B92254, fonttexture.cpp 00B92870, 0x5C)
    /// and becomes "" (00BDA908). With a texture, a text held and a text: the same text (strcmp, bytes unsigned), the
    /// same font and lines 0 -&gt; false. Else the held text freed; the new font referenced, the old one released; +8 =
    /// the font, +4 = DuplicateCString(text). fw = the font's vt+8 (the text width) of the text; not above 0 -&gt; vt+8
    /// of " " (00B6E948); still not above 0 -&gt; ReportFailIfTriggered("fw &lt;= 0" 00B92864, 0x72) and 8. fh = vt+0x10
    /// (the height); not above 0 -&gt; ReportFailIfTriggered("fh &lt;= 0" 00B92858, 0x74) and 8. The shared surface
    /// DAT_00BE67C8: none -&gt; a new fw x fh format-7 SurfaceClass (0094D590); one whose description (0094D720) is
    /// narrower than fw or lower than fh (signed) -&gt; released, a new fw x fh one, DAT_00BE67D0 + 1. The shared surface
    /// cleared (0094D800) and the text drawn into it (006BC950). The texture's level 0 (0094BB50) and its description.
    /// Lines given: +0 = 008C8F30(fh * lines); a level width other than +0 -&gt; the level and the texture released, a
    /// new +0 x +0 texture (0094B240: format 7, 1 level, pool 1, not a render target), DAT_00BE67D4 + 1, its level 0;
    /// the strips = lines. No lines: +0 = 008C8F30(__ftol(ceil(FSQRT(FILD(fh * fw))))) (at the 24-bit precision, stored
    /// as a double for ceil 00A27827); (+0 / fh) * +0 below fw (signed) -&gt; +0 doubled; +0 doubled while below fh; a
    /// level width below +0 -&gt; the texture made again as above, else +0 = the level width; the strips = fw / +0, plus
    /// one when fw &amp; (+0 - 1) is not 0. Strip i (while x = +0 * i is below fw): the level's copy 0094DD30(0, i * fh,
    /// x, 0, the smaller of fw - x and +0, fh, the shared surface). The level released; true.</summary>
    public bool Build(EnbInterfaceFont? font, ReadOnlySpan<byte> text, int lines)
    {
        if (text.IsEmpty)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92254, 0x00B92870, 0x5C);
            text = EmptyText;
        }
        if (Texture is not null && Text != null
            && EnbTextStyleManager.StrCmp(HeldText, text) == 0 && Font == font && lines == 0)
            return false;
        FreeText();
        font?.AddRef();
        Font?.Release();
        Font = font;
        Text = DuplicateCString(text);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        int fw = font!.TextWidth(text);
        if (fw <= 0)
        {
            fw = font.TextWidth(SpaceText);
            if (fw <= 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B92864, 0x00B92870, 0x72);
                fw = 8;
            }
        }
        int fh = font.Height();
        if (fh <= 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92858, 0x00B92870, 0x74);
            fh = 8;
        }
        if (!SharedSurface.IsNull)
        {
            var (_, width, height) = SharedSurface.GetDescription();
            if (width < fw || height < fh)
            {
                SharedSurface.ReleaseRef();
                SharedSurface = default;
                SharedSurface = EnbSurfaceClass.Create(dx8, fw, fh, 7);
                SharedSurfacesRemade++;
            }
        }
        else
        {
            SharedSurface = EnbSurfaceClass.Create(dx8, fw, fh, 7);
        }
        SharedSurface.Clear();
        font.DrawText(text, SharedSurface);
        var level = Texture!.GetSurfaceLevel(0);
        var (_, levelWidth, _) = level.GetDescription();
        int strips;
        if (lines != 0)
        {
            Size = (int)EnbParticleBufferClass.NextPowerOfTwo((uint)(fh * lines));
            if (levelWidth != Size)
                level = MakeTextureAgain(dx8, level);
            strips = lines;
        }
        else
        {
            float root = EnbX87.SqrtI32(fh * fw);
            int side = (int)EnbParticleBufferClass.NextPowerOfTwo((uint)(int)EnbX87.Ftol(EnbX87.CrtCeil(root)));
            Size = side;
            if (side / fh * side < fw) Size = side * 2;
            while (Size < fh) Size <<= 1;
            if (levelWidth < Size)
                level = MakeTextureAgain(dx8, level);
            else
                Size = levelWidth;
            strips = (fw & (Size - 1)) == 0 ? fw / Size : fw / Size + 1;
        }
        for (int i = 0, y = 0; i < strips; i++, y += fh)
        {
            int x = Size * i;
            if (fw <= x) break;
            int w = fw - x < Size ? fw - x : Size;
            level.Copy(dx8, 0, y, x, 0, w, fh, SharedSurface);
        }
        if (!level.IsNull) level.ReleaseRef();
        return true;
    }

    /// <summary>The texture made again inside 006D8DC0: the level released, the texture released and +0xC = 0;
    /// AllocateMemory(0x6C) and 0094B240(+0, +0, format 7, 1 level, pool 1, not a render target) into +0xC; DAT_00BE67D4
    /// + 1; its level 0 (0094BB50).</summary>
    private EnbSurfaceClass MakeTextureAgain(EnbDX8Wrapper dx8, EnbSurfaceClass level)
    {
        if (!level.IsNull) level.ReleaseRef();
        Texture?.ReleaseRef();
        Texture = null;
        Texture = EnbTextureClass.CreateBlank(dx8, Size, Size, 7, 1, 1, false);
        TexturesRemade++;
        return Texture.GetSurfaceLevel(0);
    }

    /// <summary>+0: the texture's side in pixels.</summary>
    public int Size;
    /// <summary>+4: the text (a DuplicateCString block), none at first.</summary>
    public byte* Text;

    // Retail leaves the old pointer in +4; cleared here, so that nothing in between can have it freed twice.
    private void FreeText()
    {
        EnbRetailHeap.FreeMemory(Text);
        Text = null;
    }

    internal ReadOnlySpan<byte> HeldText => new(Text, EnbStringClass.StrLen(new(Text, int.MaxValue)) + 1);

    /// <summary>+8: the font object (a reference held), none at first.</summary>
    public EnbInterfaceFont? Font;
    /// <summary>+0xC: the texture.</summary>
    public EnbTextureClass? Texture;

    /// <summary>006D8C50 (fastcall): the texture +0xC released (+4 down, slot 0 at 0) and +0xC = 0; DAT_00BE67CC
    /// counted down, at 0 the shared surface DAT_00BE67C8 released and 0; the text +4 freed (FreeMemory); the font +8
    /// released (+8 down, slot 0 at 0) and 0.</summary>
    public void Destroy()
    {
        Texture?.ReleaseRef();
        Texture = null;
        if (--HoldersMade == 0)
        {
            if (!SharedSurface.IsNull) SharedSurface.ReleaseRef();
            SharedSurface = default;
        }
        FreeText();
        if (Font != null)
        {
            Font.Release();
            Font = null;
        }
    }

    /// <summary>006D8B90 (fastcall): +0 = 0x20, +4 = +8 = +0xC = 0; AllocateMemory(0x6C) and 0094B240(+0, +0, format 7,
    /// 1 level, pool 1, not a render target) into +0xC; DAT_00BE67CC and DAT_00BE67D8 counted up.</summary>
    public EnbFontTextTexture()
    {
        Size = 0x20;
        Text = null;
        Font = null;
        Texture = null;
        Texture = EnbTextureClass.CreateBlank(EnbW3DAssetManager.Instance!.Dx8!, Size, Size, 7, 1, 1, false);
        HoldersMade++;
        TexturesMade++;
    }
}
