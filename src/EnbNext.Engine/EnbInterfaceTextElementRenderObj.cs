using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The interface text element (constructors 006D47C0 by style name and 006D4C70 with a style passed by value;
/// object at least 0x4E8 bytes; vtables 00AFECB4 / 00AFEC9C at +8 / 00AFEC98 at +0x10) on the walled UI element 00976320(2,
/// 4): a text drawn with a style of the style manager DAT_00BE67B8 into the element's own font text texture (+0x2D0) as
/// glyph quads. Its state reset 006D5170, the text build 006D6390 and the placement 006D5D40. Slots that differ from the
/// element's 00B12A44 (vtdiff): vt+4 006D4C40 (the destructor 0067F230), Class_ID 0067EF00 (0x1000D), Get_Name 0067EF20
/// ("FontSys" 00B8DB5C), Set_Container 006D5920, Set_Transform 006D87F0, Set_Position 006D88C0, the object sphere 006D5B90
/// and box 006D5C10, Set_Hidden 0067EF40, Is_Complete (vt+0x1A8) 0067EEE0, and Render 006D8270. Clone is the element's
/// (00976880). The glyph build 006D64C0.</summary>
public unsafe class EnbInterfaceTextElementRenderObj : EnbInterfaceElementRenderObj
{
    /// <summary>Its larger fields, on the retail heap: made with it, cleared by the reset 006D5170 that every constructor runs, and freed with it.</summary>
    private struct Block
    {
        public fixed int Fields254[6];
        public fixed int Fields270[17];
        public fixed byte Bytes303[0xFF];
    }

    private Block* _block;
    private EnbTextEffect?[]? _effects;

    private static readonly byte[] SpaceText = [0x20, 0];
    private static readonly byte[] CursorText = [0x5F, 0];

    /// <summary>00AEF780: 640.0f.</summary>
    private const float Width640 = 640f;
    /// <summary>00AEF778: 480.0f.</summary>
    private const float Height480 = 480f;
    /// <summary>00AE73B4: 1000.0f.</summary>
    private const float Thousand = 1000f;
    /// <summary>00AFEB6C: retail's 1/255 (0x3B80806E, not the nearest float of 1/255).</summary>
    private static readonly float ColourScale = BitConverter.Int32BitsToSingle(0x3B80806E);

    /// <summary>+0xF4..+0x1DF: the element's own style (006BDA40), a copy of the one it was made with; +0xFC (its
    /// String08) the text.</summary>
    public readonly EnbTextStyle Style = new();
    /// <summary>+0x1E0 / +0x1E4: the style's two colours (006C2D00 of its colour names; the second falls back to the
    /// first).</summary>
    public EnbTextColour? Colour1E0, Colour1E4;
    /// <summary>+0x1E8..+0x247: the effects of the style's six name arrays (+0x8C, +0x9C, +0xAC, +0xBC, +0xCC, +0xDC; four
    /// each, 006C2E10): array k entry i at index k * 4 + i.</summary>
    public EnbTextEffect?[] Effects => _effects ??= new EnbTextEffect?[24];

    /// <summary>One of them; most styles name none, and then there is no array.</summary>
    private EnbTextEffect? Effect(int at) => _effects?[at];

    /// <summary>For the tests: its style named an effect.</summary>
    internal bool HasEffects => _effects is not null;
    /// <summary>+0x248: the owner the element is attached to (006D5170's argument).</summary>
    public EnbRenderObjClass? Owner;
    /// <summary>+0x24C: the font (a reference held; 006C2BF0 of the style's font name +0x40C).</summary>
    public EnbInterfaceFont? Font;
    /// <summary>+0x250 (2 after the reset).</summary>
    public int Field250;
    /// <summary>+0x254..+0x268.</summary>
    public Span<int> Fields254 => new(_block->Fields254, 6);
    /// <summary>+0x26C: __ftol(the style's +0x50 * 1000.0f), set at the end of the constructors.</summary>
    public int Field26C;
    /// <summary>+0x270..+0x2B0.</summary>
    public Span<int> Fields270 => new(_block->Fields270, 17);
    /// <summary>+0x2B4 / +0x2B8 / +0x2BC / +0x2C0: GetDisplayModeInfo 009178F0's width, height, bit depth and windowed
    /// byte.</summary>
    public int DisplayWidth, DisplayHeight, DisplayBitDepth;
    /// <summary>+0x2C0.</summary>
    public byte DisplayWindowed;
    /// <summary>+0x2C4 / +0x2C8.</summary>
    public int Field2C4, Field2C8;
    /// <summary>+0x2CC: the font's scale (006C2BF0's out value).</summary>
    public float FontScale;
    /// <summary>+0x2D0: the text's font texture (006D8B90).</summary>
    public readonly EnbFontTextTexture TextTexture;
    /// <summary>+0x2E0: the cursor's font texture (006D8B90; \"_\" built into it when the style's +0x65 is set).</summary>
    public readonly EnbFontTextTexture CursorTexture;
    /// <summary>+0x2F0: a string (constructed empty).</summary>
    public EnbStringClass String2F0;
    /// <summary>+0x2F4 / +0x2F8 / +0x2FC (1.0f, -1.0f, 1.0f after the reset).</summary>
    public float Field2F4, Field2F8, Field2FC;
    /// <summary>+0x300 / +0x301 / +0x302.</summary>
    public byte Byte300, Byte301, Byte302;
    /// <summary>+0x303..+0x401: 0xFF bytes cleared by the reset (REP STOSD 0x3F, STOSW, STOSB).</summary>
    public Span<byte> Bytes303 => new(_block->Bytes303, 0xFF);
    /// <summary>+0x402 / +0x404 / +0x405 / +0x406 / +0x408.</summary>
    public byte Byte402, Byte404, Byte405, Byte406, Byte408;
    /// <summary>+0x407: the style's +0x65 (the cursor shown).</summary>
    public byte Byte407;
    /// <summary>+0x40C: the index of the style's font name (+0x1C[i]).</summary>
    public int FontIndex;
    /// <summary>+0x410 / +0x414 / +0x418 / +0x41C / +0x420 / +0x424 / +0x428 / +0x42C.</summary>
    public int Field410, Field414, Field418, Field41C, Field420, Field424, Field428, Field42C;
    /// <summary>+0x430..+0x43C: the clamp box (-320, 320, 240, -240 after the reset).</summary>
    public int Field430, Field434, Field438, Field43C;
    /// <summary>+0x440: 1 when the first three effects of the +0x8C array are all missing.</summary>
    public int Field440;
    /// <summary>+0x444 / +0x448 / +0x44C / +0x450.</summary>
    public int Field444, Field448, Field44C, Field450;
    /// <summary>+0x454 / +0x458: floats (006CA0C0's moves: the +0x480 limit and the +0x47C run).</summary>
    public float Field454, Field458;
    /// <summary>+0x45C / +0x460.</summary>
    public int Field45C, Field460;
    /// <summary>+0x464..+0x46C: the placement 006CD180 / 006D64C0 use instead of the transform's translation when +0x302
    /// is set (floats; no constructor or reset writes them).</summary>
    public float Field464, Field468, Field46C;
    /// <summary>+0x470..+0x478: a copy of +0x47C..+0x484.</summary>
    public Vector3 Position470;
    /// <summary>+0x47C..+0x484: the style's +0x34 * 640.0f, +0x38 * 480.0f and 0.</summary>
    public Vector3 Position47C;
    /// <summary>+0x488 / +0x48C / +0x490: floats (006CA0C0 case 0xE writes +0x488 / +0x48C; 006D64C0 adds them to the
    /// translation).</summary>
    public float Field488, Field48C, Field490;
    /// <summary>+0x494..+0x4A0: colour 1 (each channel * 1/255, alpha 1.0f; 10.0f per channel without a colour).</summary>
    public Vector4 Colour494;
    /// <summary>+0x4A4..+0x4B0: a copy of colour 1.</summary>
    public Vector4 Colour4A4;
    /// <summary>+0x4B4..+0x4C0: colour 2 (0 per channel without a colour, alpha 1.0f).</summary>
    public Vector4 Colour4B4;
    /// <summary>+0x4C4 / +0x4C5.</summary>
    public byte Byte4C4, Byte4C5;
    /// <summary>+0x4C8 / +0x4CC (-1 after the reset).</summary>
    public int Field4C8, Field4CC;
    /// <summary>+0x4D0 / +0x4D4 / +0x4D8: the translation Set_Transform last saw (0 after the reset).</summary>
    public float Field4D0, Field4D4, Field4D8;
    /// <summary>+0x4DC / +0x4E0 (1.0f after the reset).</summary>
    public float Field4DC, Field4E0;
    /// <summary>+0x4E4 / +0x4E5 / +0x4E6.</summary>
    public byte Byte4E4, Byte4E5, Byte4E6;
    /// <summary>The bytes of the 0x4E8-byte object that no named member covers (+0x403, +0x409..+0x40B, +0x4C6 /
    /// +0x4C7, +0x4E7): retail memory all the same, which case 5's index past +0x303's 0xFF bytes reads and writes.</summary>
    private byte Gap403, Gap409, Gap40A, Gap40B, Gap4C6, Gap4C7, Gap4E7;
    /// <summary>The target of a byte index at or past the object's end 0x4E8 (read 0, a store dropped): zeroed on
    /// every use.</summary>
    private static int PastEnd;

    /// <summary>Byte i of +0x303.. as retail indexes it (006CA0C0 case 5): i below 0xFF the 0xFF bytes; past them the
    /// object's following members at +0x303 + i in retail's layout (+0x402 Byte402, +0x403, +0x404 Byte404, ..., the
    /// dword members byte by byte, little-endian), read and written as retail reads and writes that memory; at or past
    /// 0x4E8 a read gives 0 and a store is dropped.</summary>
    internal ref byte Byte303(int i)
    {
        if ((uint)i < 0xFF) return ref Bytes303[i];
        return ref ByteAt(0x303 + i);
    }

    private ref byte ByteAt(int offset)
    {
        switch (offset)
        {
            case 0x402: return ref Byte402;
            case 0x403: return ref Gap403;
            case 0x404: return ref Byte404;
            case 0x405: return ref Byte405;
            case 0x406: return ref Byte406;
            case 0x407: return ref Byte407;
            case 0x408: return ref Byte408;
            case 0x409: return ref Gap409;
            case 0x40A: return ref Gap40A;
            case 0x40B: return ref Gap40B;
            case 0x4C4: return ref Byte4C4;
            case 0x4C5: return ref Byte4C5;
            case 0x4C6: return ref Gap4C6;
            case 0x4C7: return ref Gap4C7;
            case 0x4E4: return ref Byte4E4;
            case 0x4E5: return ref Byte4E5;
            case 0x4E6: return ref Byte4E6;
            case 0x4E7: return ref Gap4E7;
        }
        return ref Unsafe.Add(ref Unsafe.As<int, byte>(ref DwordAt(offset & ~3)), offset & 3);
    }

    private ref int DwordAt(int offset)
    {
        switch (offset)
        {
            case 0x40C: return ref FontIndex;
            case 0x410: return ref Field410;
            case 0x414: return ref Field414;
            case 0x418: return ref Field418;
            case 0x41C: return ref Field41C;
            case 0x420: return ref Field420;
            case 0x424: return ref Field424;
            case 0x428: return ref Field428;
            case 0x42C: return ref Field42C;
            case 0x430: return ref Field430;
            case 0x434: return ref Field434;
            case 0x438: return ref Field438;
            case 0x43C: return ref Field43C;
            case 0x440: return ref Field440;
            case 0x444: return ref Field444;
            case 0x448: return ref Field448;
            case 0x44C: return ref Field44C;
            case 0x450: return ref Field450;
            case 0x454: return ref Unsafe.As<float, int>(ref Field454);
            case 0x458: return ref Unsafe.As<float, int>(ref Field458);
            case 0x45C: return ref Field45C;
            case 0x460: return ref Field460;
            case 0x464: return ref Unsafe.As<float, int>(ref Field464);
            case 0x468: return ref Unsafe.As<float, int>(ref Field468);
            case 0x46C: return ref Unsafe.As<float, int>(ref Field46C);
            case 0x470: return ref Unsafe.As<float, int>(ref Position470.X);
            case 0x474: return ref Unsafe.As<float, int>(ref Position470.Y);
            case 0x478: return ref Unsafe.As<float, int>(ref Position470.Z);
            case 0x47C: return ref Unsafe.As<float, int>(ref Position47C.X);
            case 0x480: return ref Unsafe.As<float, int>(ref Position47C.Y);
            case 0x484: return ref Unsafe.As<float, int>(ref Position47C.Z);
            case 0x488: return ref Unsafe.As<float, int>(ref Field488);
            case 0x48C: return ref Unsafe.As<float, int>(ref Field48C);
            case 0x490: return ref Unsafe.As<float, int>(ref Field490);
            case 0x494: return ref Unsafe.As<float, int>(ref Colour494.X);
            case 0x498: return ref Unsafe.As<float, int>(ref Colour494.Y);
            case 0x49C: return ref Unsafe.As<float, int>(ref Colour494.Z);
            case 0x4A0: return ref Unsafe.As<float, int>(ref Colour494.W);
            case 0x4A4: return ref Unsafe.As<float, int>(ref Colour4A4.X);
            case 0x4A8: return ref Unsafe.As<float, int>(ref Colour4A4.Y);
            case 0x4AC: return ref Unsafe.As<float, int>(ref Colour4A4.Z);
            case 0x4B0: return ref Unsafe.As<float, int>(ref Colour4A4.W);
            case 0x4B4: return ref Unsafe.As<float, int>(ref Colour4B4.X);
            case 0x4B8: return ref Unsafe.As<float, int>(ref Colour4B4.Y);
            case 0x4BC: return ref Unsafe.As<float, int>(ref Colour4B4.Z);
            case 0x4C0: return ref Unsafe.As<float, int>(ref Colour4B4.W);
            case 0x4C8: return ref Field4C8;
            case 0x4CC: return ref Field4CC;
            case 0x4D0: return ref Unsafe.As<float, int>(ref Field4D0);
            case 0x4D4: return ref Unsafe.As<float, int>(ref Field4D4);
            case 0x4D8: return ref Unsafe.As<float, int>(ref Field4D8);
            case 0x4DC: return ref Unsafe.As<float, int>(ref Field4DC);
            case 0x4E0: return ref Unsafe.As<float, int>(ref Field4E0);
        }
        // At or past 0x4E8 (every offset below it is named above).
        PastEnd = 0;
        return ref PastEnd;
    }

    /// <summary>The members both constructors build before their own work, in their order: the element 00976320(2,
    /// 4); the style 006BDA40; +0x24C = 0; the font texture holders +0x2D0 and +0x2E0 (006D8B90); the string +0x2F0
    /// (009CF040(0, 0), byte 0 from DAT_00C1DD7C); the vtables.</summary>
    private EnbInterfaceTextElementRenderObj() : base(2, 4)
    {
        _block = (Block*)EnbRetailHeap.AllocateMemory((uint)sizeof(Block));
        Font = null;
        TextTexture = new EnbFontTextTexture();
        CursorTexture = new EnbFontTextTexture();
        if ((_living = EnbTextStyleManager.Instance) is { } living)
        {
            LivingNext = living.Texts;
            if (LivingNext is { } next) next._livingPrevious = this;
            living.Texts = this;
        }
        String2F0 = new EnbStringClass();
    }

    /// <summary>006D47C0(styleName, text) (thiscall, RET 0xC): the members; the style 006C2F20(styleName) of
    /// DAT_00BE67B8 copied into +0xF4 when found (the inline copy, <see cref="EnbTextStyle.CopyFrom"/>); a text given
    /// is copied into +0xFC (strlen + 1: EnsureCapacity (009CF3D0), the length (0048E910), the bytes); a text still
    /// starting with DAT_00C1DD7C becomes \" \" (0048CA70, 00B6E948). Then the reset 006D5170, the text build
    /// 006D6390, the placement 006D5D40 and +0x26C = __ftol(+0x144 * 1000.0f) (FMUL 00AE73B4).</summary>
    public EnbInterfaceTextElementRenderObj(ReadOnlySpan<byte> styleName, EnbRenderObjClass? owner, ReadOnlySpan<byte> text) : this()
    {
        var found = EnbTextStyleManager.Instance!.FindStyle(styleName);
        if (found != null) Style.CopyFrom(found);
        Finish(owner, text);
    }

    /// <summary>006D4C70(style, text) (thiscall; the 0xEC style passed by value at +4..+0xEC on the stack): the
    /// members; the style copied into +0xF4 as 006D47C0 copies it; the text, the reset, the text build, the placement
    /// and +0x26C as 006D47C0; last the by-value style destroyed (0067F490), as the callee destroys a by-value
    /// argument. <paramref name="style"/> is the caller's copy, which this constructor owns and destroys.</summary>
    public EnbInterfaceTextElementRenderObj(EnbTextStyle style, EnbRenderObjClass? owner, ReadOnlySpan<byte> text) : this()
    {
        Style.CopyFrom(style);
        Finish(owner, text);
        style.Destroy();
    }

    // Not in the original client: all that live (EnbFontsAgain.cs).
    private readonly EnbTextStyleManager? _living;
    internal EnbInterfaceTextElementRenderObj? LivingNext;
    private EnbInterfaceTextElementRenderObj? _livingPrevious;
    /// <summary>Who has to hear that the letters are others now, and that he has not yet.</summary>
    internal IEnbFontUser? FontUser;
    internal bool FontUserWaits;

    /// <summary>The window has another size: the font of the same name for it, and the text built with that.</summary>
    internal void TakeDisplay()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        DisplayWidth = dx8.DisplayWidth;
        DisplayHeight = dx8.DisplayHeight;
        ChangeFont(FontIndex);
        if (Style.Byte65 != 0) CursorTexture.Build(Font, CursorText, 0);
        Bits &= ~EnbRenderObjBits.BoundsValid;
        FontUserWaits = FontUser is not null;
    }

    private void Unlink()
    {
        if (_living is not { } living) return;
        if (_livingPrevious is { } previous) previous.LivingNext = LivingNext;
        else if (ReferenceEquals(living.Texts, this)) living.Texts = LivingNext;
        if (LivingNext is { } next) next._livingPrevious = _livingPrevious;
        LivingNext = _livingPrevious = null;
    }

    /// <summary>The common tail of 006D47C0 / 006D4C70 after the style copy.</summary>
    private void Finish(EnbRenderObjClass? owner, ReadOnlySpan<byte> text)
    {
        if (!text.IsEmpty) Style.String08.AssignCString(text);
        if (Style.String08.Bytes[0] == EnbStringClass.NullCharacter) Style.String08.AssignCString(SpaceText);
        ResetState(owner);
        BuildText();
        PlaceText();
        Field26C = (int)EnbX87.Ftol(Style.F50 * Thousand);
    }

    /// <summary>The owner's bone / sub-object name: the style's +0x10 string (+0x104) as the name argument.</summary>
    private string BoneName()
    {
        // The name as a string for the search: made once, for the text looks for its place in each frame in which its owner moves.
        var name = Style.String10.Text;
        if (_boneName is null || !System.Text.Ascii.Equals(name, _boneName)) _boneName = System.Text.Encoding.Latin1.GetString(name);
        return _boneName;
    }

    private string? _boneName;

    /// <summary>006D6390 (fastcall): +0x408 = (the text +0xFC equals " " (00B6E948), the inline strcmp); +0x4C4 = the
    /// text texture 006D8DC0(&amp;+0x24C, the text, 0); +0x2C4 = +0x424 = the font's vt+8 (the text's width); +0x2C8 =
    /// +0x42C = its vt+0x10 (the height); the glyph build 006D64C0(this, 0); then with an owner (+0x248) and a +0x104
    /// string that is not the shared empty one and whose length (cached, else counted and cached) is above 0: the
    /// owner's vt+0x80 Add_Sub_Object_To_Bone(this, +0x104).</summary>
    public void BuildText()
    {
        var text = Style.String08.Bytes;
        Byte408 = EnbTextStyleManager.StrCmp(text, SpaceText) == 0 ? (byte)1 : (byte)0;
        Byte4C4 = TextTexture.Build(Font, text, 0) ? (byte)1 : (byte)0;
        int width = Font!.TextWidth(text);
        Field2C4 = width;
        Field424 = width;
        int height = Font!.Height();
        Field2C8 = height;
        Field42C = height;
        BuildGlyphs(0);
        if (Owner != null && Style.String10.HasBuffer && Style.String10.GetLength() > 0)
            Owner.AddSubObjectToBone(this, BoneName());
    }

    /// <summary>006D8650(out place) (thunk 0040F43E, RET 4): where the text starts: +0x464 with +0x302 set, else the translation (00941E60); then
    /// +0x47C and +0x488 added.</summary>
    public void GetTextPlace(out Vector3 place)
    {
        float x, y, z;
        if (Byte302 != 0)
        {
            x = Field464 + Position47C.X;
            y = Field468 + Position47C.Y;
            z = Field46C + Position47C.Z;
        }
        else
        {
            ValidateTransform();
            x = Transform.M14 + Position47C.X;
            y = Position47C.Y + Transform.M24;
            z = Position47C.Z + Transform.M34;
        }
        place = new Vector3(x + Field488, y + Field48C, z + Field490);
    }

    /// <summary>InterfaceElementSetScreenBounds 006D88F0(left, top, right, bottom) (thunk 00414E7F, RET 0x10): the clamp box +0x430, +0x438,
    /// +0x434, +0x43C; +0x4C5 = 0.</summary>
    public void SetScreenBounds(int left, int top, int right, int bottom)
    {
        Field430 = left;
        Field438 = top;
        Field434 = right;
        Field43C = bottom;
        Byte4C5 = 0;
    }

    /// <summary>006CE910(on) (thunk 00404F48, RET 4): +0x44C, the colour of the active text; a change clears +0x4C5. +0x258 becomes 1 when it is
    /// 0.</summary>
    public void SetActiveColour(bool on)
    {
        int before = Field44C;
        Field44C = on ? 1 : 0;
        if (Field44C != before) Byte4C5 = 0;
        if (Fields254[1] == 0) Fields254[1] = 1;
    }

    /// <summary>SetTextWidgetText 006CDBC0(text, mode) (thiscall, RET 8, followed off the raw: the decompile shows the
    /// two paths of the mode test at 006CDC0A swapped). The profiler scope (DAT_00C40488) is not ported, as everywhere
    /// else. Mode 0 (006CDC10..006CDE11): Bits &amp;= ~0x2000 (no +0x404 write); a null text -&gt; +0x2F0 = " "
    /// (00B6E948; EnsureCapacity(2), the length 1 through 0040813E, the bytes) and the build; a text equal to +0x2F0
    /// (the inline strcmp) skips the build, any other one is copied into +0x2F0 (strlen + 1: EnsureCapacity, the length
    /// dword, the bytes) and becomes " " when its first byte is DAT_00C1DD7C; the build: the font's +0xD28 = +0xD2C,
    /// +0x4C4 = 006D8DC0(&amp;+0x2D0, &amp;+0x24C, +0x2F0, 0) (thunk 0040A76D), +0x4C5 = 0. Then the style's text +0xFC
    /// = +0x2F0 (the length 0041646E, EnsureCapacity(length + 1), the length dword, the bytes); +0x2C4 = +0x424 = the
    /// font's vt+8(+0x2F0); +0x2C8 = +0x42C = its vt+0x10; +0x47C = +0x470 (the dword); +0x458 = 0. Any other mode
    /// (006CDE16..006CE1FB): Bits &amp;= ~0x2000, +0x404 = 0; +0x2F0 = the text (" " when null; no compare), " " when
    /// its first byte is DAT_00C1DD7C; with any of the effects +0x208 / +0x20C / +0x210 and a mode other than 1: +0x405
    /// = 1, +0x440 = 2 and the timer clear below. Mode 1 resets first (006CDF3C): +0x444 = 0, +0x2F4 = 1.0f, +0x2F8 =
    /// -1.0f, +0x488..+0x490 = 0; with a colour +0x1E0: +0x4A0 = 1.0f, +0x494 / +0x498 / +0x49C = FILD its +4 / +8 /
    /// +0xC * 1/255 (00AFEB6C), +0x4C0 = 1.0f, +0x4B4..+0x4BC the same of +0x1E4 (read without a test, as retail),
    /// +0x4A4..+0x4B0 = +0x494..+0x4A0; +0x303.. cleared (0xFF bytes), +0x26C..+0x2B0 = 0, +0x254..+0x268 = 0. Then
    /// (006CE0B7) +0x440 = 0; +0xFC differing from +0x2F0 -&gt; +0xFC = +0x2F0 and the build as above; +0x2C4 = +0x424
    /// = vt+8(+0x2F0), +0x2C8 = +0x42C = vt+0x10; 006CDAB0 (thunk 004108B6) for each of the effects +0x1E8..+0x1F4
    /// (<see cref="StartEffect"/>). Both of those end with +0x278, +0x27C, +0x270, +0x274 = 0. Last for every mode
    /// (006CE1FC): +0x408 = (+0x2F0 equals " ").</summary>
    public void SetTextWidgetText(ReadOnlySpan<byte> text, int mode)
    {
        bool none = System.Runtime.CompilerServices.Unsafe.IsNullRef(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(text));
        if (mode == 0)
        {
            Bits &= ~EnbRenderObjBits.BoundsValid;
            if (none)
            {
                String2F0.AssignCString(SpaceText);
                RebuildText2F0();
            }
            else if (EnbTextStyleManager.StrCmp(String2F0.Bytes, text) != 0)
            {
                String2F0.AssignCString(text);
                if (String2F0.Bytes[0] == EnbStringClass.NullCharacter) String2F0.AssignCString(SpaceText);
                RebuildText2F0();
            }
            Style.String08.Assign(String2F0);
            int width = Font!.TextWidth(String2F0.Bytes);
            Field2C4 = width;
            Field424 = width;
            int height = Font!.Height();
            Field2C8 = height;
            Field42C = height;
            Position47C.X = Position470.X;
            Field458 = 0f;
        }
        else
        {
            Bits &= ~EnbRenderObjBits.BoundsValid;
            Byte404 = 0;
            String2F0.AssignCString(none ? SpaceText : text);
            if (String2F0.Bytes[0] == EnbStringClass.NullCharacter) String2F0.AssignCString(SpaceText);
            bool any = Effect(8) != null || Effect(9) != null || Effect(10) != null;
            if (mode != 1 && any)
            {
                Byte405 = 1;
                Field440 = 2;
            }
            else
            {
                if (mode == 1) ResetForNewText();
                Field440 = 0;
                if (EnbTextStyleManager.StrCmp(Style.String08.Bytes, String2F0.Bytes) != 0)
                {
                    Style.String08.Assign(String2F0);
                    RebuildText2F0();
                }
                int width = Font!.TextWidth(String2F0.Bytes);
                Field2C4 = width;
                Field424 = width;
                int height = Font!.Height();
                Field2C8 = height;
                Field42C = height;
                for (int i = 0; i < 4; i++) StartEffect(Effect(i));
            }
            Fields270[2] = 0;
            Fields270[3] = 0;
            Fields270[0] = 0;
            Fields270[1] = 0;
        }
        Byte408 = EnbTextStyleManager.StrCmp(String2F0.Bytes, SpaceText) == 0 ? (byte)1 : (byte)0;
    }

    /// <summary>006CDBC0's build of +0x2F0: the font's +0xD28 = +0xD2C; +0x4C4 = 006D8DC0(&amp;+0x2D0, &amp;+0x24C,
    /// +0x2F0, 0); +0x4C5 = 0.</summary>
    private void RebuildText2F0()
    {
        Font!.Spacing = Font.BaseSpacing;
        Byte4C4 = TextTexture.Build(Font, String2F0.Bytes, 0) ? (byte)1 : (byte)0;
        Byte4C5 = 0;
        TellBuiltAnew();
    }

    /// <summary>006CDBC0's mode 1 reset (006CDF3C..006CE0B1), in the asm order; the colour products FILD * 1/255
    /// (00AFEB6C), each rounded once to a float.</summary>
    private void ResetForNewText()
    {
        Field444 = 0;
        Field2F4 = 1f;
        Field2F8 = -1f;
        Field488 = 0f;
        Field48C = 0f;
        Field490 = 0f;
        if (Colour1E0 is { } c1)
        {
            Colour494.W = 1f;
            Colour494.X = (float)c1.Red * ColourScale;
            Colour494.Y = (float)c1.Green * ColourScale;
            Colour494.Z = (float)c1.Blue * ColourScale;
            var c2 = Colour1E4!;
            Colour4B4.W = 1f;
            Colour4B4.X = (float)c2.Red * ColourScale;
            Colour4B4.Y = (float)c2.Green * ColourScale;
            Colour4B4.Z = (float)c2.Blue * ColourScale;
            Colour4A4 = Colour494;
        }
        Bytes303.Clear();
        Field26C = 0;
        Fields270.Clear();
        Fields254.Clear();
    }

    /// <summary>Not in the original client: another colour for a text that stays the same. Retail takes the colour of the style (+0x1E0) into what is drawn (+0x494) only with a new text.</summary>
    internal void Paint(EnbTextColour? colour)
    {
        Colour1E0 = colour;
        if (colour is not null) Colour494 = Colour4A4 = new Vector4(colour.Red * ColourScale, colour.Green * ColourScale, colour.Blue * ColourScale, Colour494.W);
        Byte4C5 = 0;
    }

    /// <summary>006CDAB0(effect) (thiscall, RET 4; thunk 004108B6, the jump table 006CDB58 read from client.exe): null
    /// -&gt; nothing. By the effect's type +4: 3 -&gt; +0x2F8 = -1.0f; 4 -&gt; +0x284 = 0, +0x4A0 = the effect's +8 (the
    /// dword); 5 -&gt; +0x270 = 0, +0x414 = 0, +0x303.. cleared (STOSD 0x3F, STOSW, STOSB); 7 -&gt; +0x47C = style +0x34 *
    /// 640.0f (00AEF780), +0x480 = style +0x38 * 480.0f (00AEF778), each FLD, FMUL, FSTP; 9 -&gt; +0x288 = 0, +0x2F4 = the
    /// effect's +8; any other type (6, 8, below 3, above 9) nothing.</summary>
    internal void StartEffect(EnbTextEffect? effect)
    {
        if (effect == null) return;
        switch (effect.Type)
        {
            case 3:
                Field2F8 = -1f;
                break;
            case 4:
                Fields270[5] = 0;
                Colour494.W = effect.Initial;
                break;
            case 5:
                Fields270[0] = 0;
                Field414 = 0;
                Bytes303.Clear();
                break;
            case 7:
                Position47C.X = Style.F34 * Width640;
                Position47C.Y = Style.F38 * Height480;
                break;
            case 9:
                Fields270[6] = 0;
                Field2F4 = effect.Initial;
                break;
        }
    }

    /// <summary>006CE7D0(state) (thiscall, RET 4; thunk 00410875): +0x440 = the argument; +0x26C..+0x2B0 = 0; the
    /// placement 006D5D40 (<see cref="PlaceText"/>); +0x42C = +0x2C8, +0x420 = 0, +0x424 = +0x2C4, +0x428 = 0; +0x404 = 0;
    /// +0x414 = 0; +0x303.. cleared (STOSD 0x3F, STOSW, STOSB); +0x254..+0x268 = 0.</summary>
    public void RestartText(int state)
    {
        Field440 = state;
        Field26C = 0;
        Fields270.Clear();
        PlaceText();
        Field42C = Field2C8;
        Field420 = 0;
        Field424 = Field2C4;
        Field428 = 0;
        Byte404 = 0;
        Field414 = 0;
        Bytes303.Clear();
        Fields254.Clear();
    }

    /// <summary>006D8940(scale) (thiscall, RET 4): +0x4C5 = 0; +0x2F4 = the scale (the dword).</summary>
    public void SetTextScale(float scale)
    {
        Byte4C5 = 0;
        Field2F4 = scale;
    }

    /// <summary>006D87D0: +0xFC, the text it was made with or was given last.</summary>
    public ref readonly EnbStringClass Text => ref Style.String08;

    /// <summary>006D8780(across, down) (thunk 004099EE, RET 8): how many times as large as the 640 x 480 screen what it stands on is; below 1 (or no number) leaves it.</summary>
    public void SetReferenceResolution(float across, float down)
    {
        if (across >= 1f) Field4DC = across;
        if (down >= 1f) Field4E0 = down;
    }

    /// <summary>006D8970(on) (thunk 0041105E, RET 4): a line of "_" under it, as with the style's +0x65.</summary>
    public void SetUnderlined(bool on)
    {
        Byte407 = on ? (byte)1 : (byte)0;
        if (on) CursorTexture.Build(Font, CursorText, 0);
        Byte4C5 = 0;
    }

    /// <summary>006D8A80(on) (thunk 00413FB6, RET 4): it comes and goes, twice a second; off: it is there.</summary>
    public void SetBlinking(bool on)
    {
        Byte4E6 = on ? (byte)1 : (byte)0;
        if (!on) Colour494.W = 1f;
    }

    /// <summary>006D5A80(width, height) (thunk 00402004, RET 8): the size of its text on the 640 x 480 screen.</summary>
    public Vector2 GetCharacterSize()
    {
        float width = (float)(Field424 - Field420) * (float)(Width640 / (float)DisplayWidth), height = (float)(Field42C - Field428) * (float)(Height480 / (float)DisplayHeight);
        return new Vector2(width * FontScale, height * FontScale);
    }

    /// <summary>006D64C0(this, rebuild) (thiscall, RET 4), the glyph build. The profiler scope "FontSys::Update Text"
    /// (00B927B4, ProfilerEnterScope 009EA930 / 009EAA50 behind DAT_00C40488) is not ported, as everywhere else. The
    /// two stack floats +0xCC / +0xD0 start at 0; with 1 the update block (<see cref="UpdateGlyphState(out float, out
    /// float)"/>; true -&gt; the epilogue) writes its x / y into them. Then the quad build <see
    /// cref="BuildGlyphQuads"/>.</summary>
    internal void BuildGlyphs(int rebuild)
    {
        float ox = 0f, oy = 0f;
        if (rebuild == 1 && UpdateGlyphState(out ox, out oy)) return;
        BuildGlyphQuads(ox, oy);
    }

    /// <summary>DAT_00C010EC as its static initializer 0093B280 sets it.</summary>
    private const uint PresetShaderC010EC = 0x90453;
    /// <summary>00AEA67C: 0x3ACCCCCD (1 / 640).</summary>
    private static readonly float PerWidth640 = BitConverter.Int32BitsToSingle(0x3ACCCCCD);
    /// <summary>00AEA678: 0x3B088889 (1 / 480).</summary>
    private static readonly float PerHeight480 = BitConverter.Int32BitsToSingle(0x3B088889);
    /// <summary>00AE74F8 (NeutralReactionThreshold): 0x3DCCCCCD (0.1f), the least quad width / height.</summary>
    private static readonly float LeastQuadSize = BitConverter.Int32BitsToSingle(0x3DCCCCCD);
    /// <summary>00AEEA94: 0x3E4CCCCD (0.2f).</summary>
    private static readonly float CursorU0Scale = BitConverter.Int32BitsToSingle(0x3E4CCCCD);
    /// <summary>00AF8418: 0x3F4CCCCD (0.8f).</summary>
    private static readonly float CursorU1Scale = BitConverter.Int32BitsToSingle(0x3F4CCCCD);
    /// <summary>00AFEF00: 0x3DAAAAAB (1 / 12).</summary>
    private static readonly float CursorDrop = BitConverter.Int32BitsToSingle(0x3DAAAAAB);

    /// <summary>006D5F40(&amp;shader) (thiscall): by the style's +0x14 / +0x18 dword of the font index +0x40C (this +0x108
    /// + 4 * +0x40C; the index is only ever 0 or 1): 0 and any value above 6 (00C01190 &amp; ~8) | 7; 1 (00C01190 &amp;
    /// 0xFFFFFF77) | 0x67; 2 (00C01190 &amp; 0xFFFFFF37) | 0x27; 3 (00C01190 &amp; 0xFFFFFF97) | 0x87; 4 (00C010EC &amp;
    /// 0xFFFFFF57) | 0x47; 5 (00C01140 &amp; ~8) | 7; 6 (00C01140 &amp; ~8) | 0x40007 (the last of each case's
    /// stores).</summary>
    internal uint SelectShader()
    {
        int mode = FontIndex == 0 ? Style.Dword14 : Style.Dword18;
        uint c01190 = EnbSphereRenderObjClass.PresetShaderC01190;
        uint c01140 = EnbLandClass.PresetShaderC01140;
        switch (mode)
        {
            case 1: return (c01190 & 0xFFFFFF77u) | 0x67u;
            case 2: return (c01190 & 0xFFFFFF37u) | 0x27u;
            case 3: return (c01190 & 0xFFFFFF97u) | 0x87u;
            case 4: return (PresetShaderC010EC & 0xFFFFFF57u) | 0x47u;
            case 5: return (c01140 & 0xFFFFFFF7u) | 7u;
            case 6: return (c01140 & 0xFFFFFFF7u) | 0x40007u;
            default: return (c01190 & 0xFFFFFFF7u) | 7u;
        }
    }

    /// <summary>006D64C0's quad build (006D69C9..006D7AC9; the float sequences read off the raw, the x87 stack traced by
    /// hand where __ftol pops it). +0x494..+0x4A0 not all equal to +0x4A4..+0x4B0 (FCOMP, TEST AH,0x40: unordered counts
    /// as equal) -&gt; +0x4C5 = 0. T = the text texture's side (+0x2D0), W = +0x2C4, H = +0x2C8, the texture +0x2DC; inv
    /// = 1.0f / FILD T (FDIVR); strips = __ftol(FILD W * inv, + 1.0f when W &amp; (T - 1)); the horizontal anchor a = 0
    /// with the style's +0x30 at 3, FILD W at 4, else FILD(W / 2) (toward 0); the vertical b = 0 with +0x2C at 1, FILD H
    /// at 2, else FILD(H / 2). k = 2 with +0x444, else 1; doubled with +0x407 set and +0x408 clear; n = k * strips * 2.
    /// +0x4C5 set with +0x4C8 equal to n -&gt; the epilogue. +0x4CC below n -&gt; the rebuild 00976760(n, 2n) and +0x4CC
    /// = n. +0x4C5 = 1, +0x4C8 = n; the model's +0x74 / +0x78 0, its Bits &amp;= ~0x10; +0xDC / +0xE0 0; the pass 0
    /// shader <see cref="SelectShader"/> (006D5F40 over the local InitializeLineRenderableMaterial 00414795 set; copied
    /// by 00497330 into 0051A650). +0x494 / +0x498 / +0x49C each stepped toward +0x4A4 / +0x4A8 / +0x4AC by 1.0f (<see
    /// cref="StepToward"/>). Then for p = +0x444 down to 0: the alpha = +0x4A0 when it is below +0x2FC (or unordered),
    /// else +0x2FC; p 0 the colour +0x494.. else +0x4B4.. with +0xD8 clear the block 0 colour fill (0048FE60, 006D80A0,
    /// the words, +0xD8 = 1); the colour and alpha into block 0 (+0xB8..+0xC4) as dwords. Per strip i (<see
    /// cref="BuildGlyphStrip"/>), then x += the strip's width.</summary>
    private void BuildGlyphQuads(float ox, float oy)
    {
        if (EqualOrUnordered(Colour494.X, Colour4A4.X) && EqualOrUnordered(Colour494.Y, Colour4A4.Y)
            && EqualOrUnordered(Colour494.Z, Colour4A4.Z) && EqualOrUnordered(Colour494.W, Colour4A4.W))
        {
        }
        else
        {
            Byte4C5 = 0;
        }
        int side = TextTexture.Size;
        int width = Field2C4;
        var texture = TextTexture.Texture;
        int height = Field2C8;
        float inv = One / (float)side;
        float c = (float)width * inv;
        if ((width & (side - 1)) != 0) c = c + One;
        int strips = (int)EnbX87.Ftol(c);
        float anchorX;
        if (Style.Dword30 == 3) anchorX = 0f;
        else if (Style.Dword30 == 4) anchorX = (float)width;
        else anchorX = (float)(width / 2);
        float anchorY;
        if (Style.Dword2C == 1) anchorY = 0f;
        else if (Style.Dword2C == 2) anchorY = (float)height;
        else anchorY = (float)(height / 2);
        int k = Field444 != 0 ? 2 : 1;
        if (Byte407 != 0 && Byte408 == 0) k += k;
        int n = k * strips * 2;
        if (Byte4C5 != 0 && Field4C8 == n) return;
        if (Field4CC < n)
        {
            Rebuild(n, n + n);
            Field4CC = n;
        }
        Byte4C5 = 1;
        Field4C8 = n;
        Model!.DynamicPolygonCount = 0;
        Model!.DynamicVertexCount = 0;
        Model!.Bits &= ~(EnbMeshModelBits)0x10;
        NumPolys = 0;
        FieldE0 = 0;
        EnbInterfaceElementGameHelpers.SetModelShader(Model!, SelectShader(), 0);
        Colour494.X = StepToward(Colour494.X, Colour4A4.X, One);
        Colour494.Y = StepToward(Colour494.Y, Colour4A4.Y, One);
        Colour494.Z = StepToward(Colour494.Z, Colour4A4.Z, One);
        for (int pass = Field444; pass >= 0; pass--)
        {
            float alpha = Colour494.W < Field2FC || float.IsNaN(Colour494.W) || float.IsNaN(Field2FC)
                ? Fld(Colour494.W) : Fld(Field2FC);
            Vector4 colour = pass == 0 ? Colour494 : Colour4B4;
            if (ColourFlags[0] == 0) EnbInterfaceElementGameHelpers.FillBlockColour(this, 0);
            Colours[0].X = colour.X;
            Colours[0].Y = colour.Y;
            Colours[0].Z = colour.Z;
            Colours[0].W = alpha;
            if (strips <= 0) continue;
            float fh = (float)height;
            float vScale = fh * inv;
            int x = 0;
            for (int i = 0; i < strips; i++)
            {
                int stripWidth = width - i * side;
                if (stripWidth >= side) stripWidth = side;
                BuildGlyphStrip(pass, i, side, stripWidth, x, height, fh, inv, vScale, anchorX, anchorY, ox, oy, texture);
                x += stripWidth;
            }
        }
    }

    /// <summary>One strip of 006D64C0's quad build (006D6ED6..006D7A9C), in the asm order. iT = i * T; the strip's width
    /// w0 (W - iT, at most T); fw = FILD w0, du = fw * inv; v0 = FILD(i * H) * inv. x0 = FILD iT - (a - FILD +0x418) and
    /// y0 = b - FILD +0x41C on a pass above 0, else FILD iT - a and b. sw = FILD +0x2B4, sh = FILD +0x2B8, kx = sw * 1/640
    /// (00AEA67C), ky = sh * 1/480 (00AEA678); s = +0x2CC. Each __ftol'd: left = ox * kx + x0 * s; top = ky * oy + y0 * s;
    /// the box +0x430 / +0x434 times kx, +0x438 / +0x43C times ky; +0x420..+0x42C times s; FILD x times s, d = that -
    /// left; c0 = __ftol(FILD max(+0x420 s, d + +0x430 kx) / s), c1 = __ftol(FILD min(+0x424 s, d + +0x434 kx) / s), r0 =
    /// __ftol(FILD max(+0x428 s, top - +0x438 ky) / s), r1 = __ftol(FILD min(+0x42C s, top - +0x43C ky) / s); c1 not above
    /// c0 + 1 -&gt; c0 + 1. x above c1, or x + w0 below c0 -&gt; nothing. Else L = __ftol(x0), w = w0, u0 = 0, u1 = du; c0
    /// above x -&gt; e = c0 - x, L += e, w -= e, u0 = (FILD e / fw) * du; w + x above c1 -&gt; w = c1 - x, u1 = FILD w *
    /// inv. ty = __ftol(y0 - FILD r0); v = FILD r0 / fh, 1.0f when 1.0f is below it (or unordered); V = v * (fh * inv) +
    /// v0; h = r1 - r0, 0 when negative; dv = (FILD h / fh) * (fh * inv). The scales: sx = ((640.0f / sw) * s) * +0x2F4,
    /// sy = ((480.0f / sh) * s) * +0x2F4, divided by +0x4DC / +0x4E0 when above 1.0f (TEST AH,0x41). px = FILD L * sx; py
    /// = FILD ty * sy; qw = sx FIMUL w, 0.1f (00AE74F8) / +0x4DC when that is above it; qh = FILD h * sy, 0.1f / +0x4E0
    /// when that is above it; vb = dv + V; e = ((+0x2F8 + 1.0f) * qh) * 0.5f; ya = py - e, yb = (py - qh) + e; yb above ya
    /// -&gt; the two swapped with the v's (ya = yb, yb = ya, the top v = vb, the bottom v = V). The texture slot
    /// 00976D40(texture, 0, 0); +0xE4 / +0xEC 0; four vertices, each vt+0x1D4(x, y, 0), its UV set 0 entry (0051A4F0
    /// inline, made when missing) and the append 00976010: (px, yb) uv (u0, vb), (qw + px, yb) uv (u1, vb), (px, ya) uv
    /// (u0, V), (qw + px, ya) uv (u1, V); +0xE4 0. With +0x407 set and +0x408 clear the cursor (<see
    /// cref="BuildCursorQuad"/>).</summary>
    private void BuildGlyphStrip(int pass, int i, int side, int stripWidth, int x, int height, float fh, float inv,
        float vScale, float anchorX, float anchorY, float ox, float oy, EnbTextureClass? texture)
    {
        int iT = i * side;
        float fw = (float)stripWidth;
        float du = fw * inv;
        float v0 = (float)(i * height) * inv;
        float x0, y0;
        if (pass != 0)
        {
            x0 = (float)iT - (anchorX - (float)Field418);
            y0 = anchorY - (float)Field41C;
        }
        else
        {
            x0 = (float)iT - anchorX;
            y0 = anchorY;
        }
        float sw = (float)DisplayWidth;
        float kx = sw * PerWidth640;
        float sh = (float)DisplayHeight;
        float ky = sh * PerHeight480;
        float s = FontScale;
        int left = (int)EnbX87.Ftol(ox * kx + x0 * s);
        int top = (int)EnbX87.Ftol(ky * oy + y0 * s);
        int box430 = (int)EnbX87.Ftol((float)Field430 * kx);
        int box434 = (int)EnbX87.Ftol((float)Field434 * kx);
        int box438 = (int)EnbX87.Ftol((float)Field438 * ky);
        int box43C = (int)EnbX87.Ftol((float)Field43C * ky);
        int cut420 = (int)EnbX87.Ftol((float)Field420 * s);
        int cut424 = (int)EnbX87.Ftol((float)Field424 * s);
        int cut428 = (int)EnbX87.Ftol((float)Field428 * s);
        int cut42C = (int)EnbX87.Ftol((float)Field42C * s);
        int d = (int)EnbX87.Ftol((float)x * s) - left;
        int t = d + box430;
        int c0 = (int)EnbX87.Ftol((float)(cut420 > t ? cut420 : t) / s);
        t = d + box434;
        int c1 = (int)EnbX87.Ftol((float)(cut424 < t ? cut424 : t) / s);
        t = top - box438;
        int r0 = (int)EnbX87.Ftol((float)(cut428 > t ? cut428 : t) / s);
        t = top - box43C;
        int r1 = (int)EnbX87.Ftol((float)(cut42C < t ? cut42C : t) / s);
        if (!(c1 > c0 + 1)) c1 = c0 + 1;
        if (x > c1 || stripWidth + x < c0) return;
        int w = stripWidth;
        int l = (int)EnbX87.Ftol(x0);
        float u1 = du;
        float u0 = 0f;
        if (c0 > x)
        {
            int e = c0 - x;
            l += e;
            w = stripWidth - e;
            u0 = ((float)e / fw) * du;
        }
        if (w + x > c1)
        {
            w = c1 - x;
            u1 = (float)w * inv;
        }
        int ty = (int)EnbX87.Ftol(y0 - (float)r0);
        float v = (float)r0 / fh;
        if (One < v || float.IsNaN(v)) v = One;
        float vt = v * vScale + v0;
        int h = r1 - r0;
        if (h < 0) h = 0;
        float dv = ((float)h / fh) * vScale;
        float sx = ((Width640 / sw) * s) * Field2F4;
        float sy = ((Height480 / sh) * s) * Field2F4;
        if (Field4DC > One) sx = sx / Field4DC;
        if (Field4E0 > One) sy = sy / Field4E0;
        float px = (float)l * sx;
        float py = (float)ty * sy;
        float qw = sx * (float)w;
        float least = LeastQuadSize / Field4DC;
        if (least > qw) qw = least;
        float qh = (float)h * sy;
        least = LeastQuadSize / Field4E0;
        if (least > qh) qh = least;
        float vb = dv + vt;
        float vTop = vt;
        float half = ((Field2F8 + One) * qh) * Half;
        float ya = py - half;
        float yb = (py - qh) + half;
        if (yb > ya)
        {
            float swap = yb;
            yb = ya;
            ya = swap;
            vTop = vb;
            vb = vt;
        }
        SetTextureSlot(texture, false, 0);
        FieldE4 = 0;
        FieldEC = 0;
        float x2 = qw + px;
        AppendGlyphVertex(px, yb, u0, vb);
        AppendGlyphVertex(x2, yb, u1, vb);
        AppendGlyphVertex(px, ya, u0, vTop);
        AppendGlyphVertex(x2, ya, u1, vTop);
        FieldE4 = 0;
        if (Byte407 != 0 && Byte408 == 0) BuildCursorQuad(fh, px, x2, ya, yb);
    }

    /// <summary>The cursor quad of 006D64C0 (006D7639..006D7A6E): cs = FILD the cursor texture's side (+0x2E0); not above
    /// 0.0f (or unordered) -&gt; nothing. cw = FILD the font's vt+8 of "_" (00B88EB8) / cs; ch = FILD its vt+0x10 / cs;
    /// u0 = cw * 0.2f (00AEEA94), u1 = cw * 0.8f (00AF8418); the texture slot 00976D40(+0x2EC, 0, 0); drop = FILD H *
    /// 1/12 (00AFEF00); +0xE4 / +0xEC 0; four vertices as the glyph's: (px, yb - drop) uv (u0, ch), (x2, yb - drop) uv
    /// (u1, ch), (px, ya - drop) uv (u0, 0), (x2, ya - drop) uv (u1, 0); +0xE4 0.</summary>
    private void BuildCursorQuad(float fh, float px, float x2, float ya, float yb)
    {
        float cs = (float)CursorTexture.Size;
        if (!(cs > 0f)) return;
        float cw = (float)Font!.TextWidth(CursorText) / cs;
        float ch = (float)Font!.Height() / cs;
        float cu0 = cw * CursorU0Scale;
        float cu1 = cw * CursorU1Scale;
        SetTextureSlot(CursorTexture.Texture, false, 0);
        float drop = fh * CursorDrop;
        FieldE4 = 0;
        FieldEC = 0;
        float yA = yb - drop;
        AppendGlyphVertex(px, yA, cu0, ch);
        AppendGlyphVertex(x2, yA, cu1, ch);
        float yC = ya - drop;
        AppendGlyphVertex(px, yC, cu0, 0f);
        AppendGlyphVertex(x2, yC, cu1, 0f);
        FieldE4 = 0;
    }

    /// <summary>vt+0x1D4(x, y, 0), the UV set 0 entry of the next vertex (0051A4F0 inline, made when missing), the append
    /// 00976010.</summary>
    private void AppendGlyphVertex(float x, float y, float u, float v)
    {
        SetNextVertexPosition(x, y, 0f);
        var uv = EnbInterfaceElementGameHelpers.GetUVArray(Model!.Material!, 0, true)!;
        uv[FieldE0].X = u;
        uv[FieldE0].Y = v;
        AppendVertex();
    }

    /// <summary>006D64C0's update block (006D6527..006D69C9; the float sequences read off the raw): +0x444 = 0; <see
    /// cref="UpdateTimer"/> (006D60C0) true -&gt; true (the epilogue). +0x4E5 set -&gt; 0 and <see cref="PlaceText"/>
    /// (006D5D40). +0x460 above 0 -&gt; +0x4C5 = 0. The position: +0x302 clear -&gt; the translation t (00941E60:
    /// Validate_Transform, +0x28 / +0x38 / +0x48), set -&gt; +0x464 / +0x468 / +0x46C; z = (t.z + +0x484) + +0x490, y =
    /// (t.y + +0x480) + +0x48C, x = (t.x + +0x47C) + +0x488 (each sum stored as a float); the transform's +0x28 / +0x38
    /// / +0x48 = x / y / z. n = __ftol(((+0x2CC * 480.0f (00AEF778)) FIMUL +0x2C8) FIDIV +0x2B8). +0x460 above 0 and
    /// FILD +0x43C not at or above y (FCOMP, TEST AH,0x1: unordered too): s = FILD(+0x43C + n); y not at or above s
    /// (unordered too) with +0x460 not +0x45C and +0x406 clear -&gt; +0x406 = 1; else y above s (TEST AH,0x41) with
    /// +0x460 not +0x45C and +0x406 set -&gt; +0x406 = 0; either -&gt; <see cref="RebuildClippedText"/>. Then four
    /// times, k = 0..3: 006CD180 (<see cref="MouseOverTest"/>) and +0x2FC not below 0.5f (00AE7930; unordered fails)
    /// -&gt; 006CA0C0(effect 12 + k); 006CD6F0 (<see cref="ActivateTest"/>) -&gt; effect 16 + k; +0x2A4 + k * 4 above 0
    /// -&gt; effect 20 + k; +0x440 0 / 1 / 2 -&gt; effect k / 4 + k / 8 + k. +0x4E6 set: p = FILD qword(the frame's
    /// milliseconds, DAT_00BFAE3C - DAT_00BFAE40, unsigned) * 0.001f (00AEDC40); +0x4A0 = (p + p) + +0x4A0, less 1.0f
    /// when above 1.0f (TEST AH,0x41). dt = +0x270 - +0x274; +0x294 above 0 -&gt; +0x294 - dt, at least 0 with +0x404
    /// set (SETS, DEC, AND), else at least 1; +0x2A4..+0x2B0 each - dt, at least 0. Then 006BD420(DAT_00BE67B4) (<see
    /// cref="EnbTextSoundList.Update"/>) and 006CCE60 (<see cref="StepCountdowns"/>); false.</summary>
    internal bool UpdateGlyphState() => UpdateGlyphState(out _, out _);

    /// <summary><see cref="UpdateGlyphState()"/> with the x / y it writes into 006D64C0's stack floats +0xCC / +0xD0
    /// (0 when it returns true, as they start).</summary>
    internal bool UpdateGlyphState(out float ox, out float oy)
    {
        ox = 0f;
        oy = 0f;
        Field444 = 0;
        if (UpdateTimer()) return true;
        if (Byte4E5 != 0)
        {
            Byte4E5 = 0;
            PlaceText();
        }
        if (Field460 > 0) Byte4C5 = 0;
        float bx, by, bz;
        if (Byte302 == 0)
        {
            ValidateTransform();
            bx = Fld(Transform.M14);
            by = Fld(Transform.M24);
            bz = Fld(Transform.M34);
        }
        else
        {
            bx = Field464;
            by = Field468;
            bz = Field46C;
        }
        float z1 = bz + Position47C.Z;
        float y1 = by + Position47C.Y;
        float x1 = bx + Position47C.X;
        float z = z1 + Field490;
        float y = y1 + Field48C;
        float x = x1 + Field488;
        Transform.M14 = x;
        Transform.M24 = y;
        Transform.M34 = z;
        ox = x;
        oy = y;
        int n = (int)EnbX87.Ftol(FontScale * Height480 * (float)Field2C8 / (float)DisplayHeight);
        if (Field460 > 0 && !((double)Field43C >= y))
        {
            double s = Field43C + n;
            bool rebuild = false;
            if (!(y >= s) && Field460 != Field45C && Byte406 == 0)
            {
                Byte406 = 1;
                rebuild = true;
            }
            else if (y > s && Field460 != Field45C && Byte406 != 0)
            {
                Byte406 = 0;
                rebuild = true;
            }
            if (rebuild) RebuildClippedText();
        }
        for (int k = 0; k < 4; k++)
        {
            if (MouseOverTest() && Field2FC >= Half) StepEffect(Effect(12 + k));
            if (ActivateTest()) StepEffect(Effect(16 + k));
            if (Fields270[13 + k] > 0) StepEffect(Effect(20 + k));
            if (Field440 == 0) StepEffect(Effect(k));
            else if (Field440 == 1) StepEffect(Effect(4 + k));
            else if (Field440 == 2) StepEffect(Effect(8 + k));
        }
        if (Byte4E6 != 0)
        {
            float p = (float)(uint)FrameMilliseconds() * RestoreScale;
            float v = (p + p) + Colour494.W;
            Colour494.W = v;
            if (v > One) Colour494.W = v - One;
        }
        int dt = Fields270[0] - Fields270[1];
        int c = Fields270[9];
        if (c > 0)
        {
            int v = c - dt;
            if (Byte404 != 0)
            {
                if (v < 0) v = 0;
            }
            else if (v < 1)
            {
                v = 1;
            }
            Fields270[9] = v;
        }
        for (int k = 13; k < 17; k++)
        {
            int v = Fields270[k] - dt;
            Fields270[k] = v < 0 ? 0 : v;
        }
        EnbTextSoundList.Instance!.Update();
        StepCountdowns();
        return false;
    }

    /// <summary>006D64C0's text cut (006D66FF..006D6868): a local = the empty string, a copy of +0xFC
    /// (its copy constructor); "..." appended with +0x406 (00510CC0, 009CF2D0(length + 4), 0048E910(length + 3),
    /// the four bytes); EnsureCapacity (009CF3D0) of its length; the font's +0xD28 = +0xD2C; +0x4C4 =
    /// 006D8DC0(&amp;+0x2D0, &amp;+0x24C, local, 0); +0x2C4 = vt+8(local), +0x2C8 = vt+0x10(); +0x4C5 = 0; +0x424 =
    /// +0x2C4, +0x42C = +0x2C8; the local freed.</summary>
    private void RebuildClippedText()
    {
        EnbStringClass local = default;
        local.ConstructCopy(in Style.String08);
        if (Byte406 != 0)
        {
            int length = local.GetLength();
            int total = length + 3;
            local.Grow(total + 1);
            local.SetLength(total);
            Ellipsis.CopyTo(local.Bytes.Slice(length));
        }
        local.EnsureCapacity(local.GetLength());
        Font!.Spacing = Font.BaseSpacing;
        Byte4C4 = TextTexture.Build(Font, local.Bytes, 0) ? (byte)1 : (byte)0;
        Field2C4 = Font!.TextWidth(local.Bytes);
        Field2C8 = Font!.Height();
        Byte4C5 = 0;
        Field424 = Field2C4;
        Field42C = Field2C8;
        local.Free();
    }

    /// <summary>006D5D40 (fastcall): with an owner (+0x248): its vt+0x70 Get_Sub_Object_By_Name(+0x104); none -&gt;
    /// +0x250 = 2. Found: its translation (00941E60: Validate_Transform; the translation is not read), its box vt+0xF4
    /// (c, e); in the asm order, each __ftol'd and clamped (signed): +0x430 = (c.x - e.x) + style +0x44 in -320..320,
    /// +0x434 = (e.x + c.x) - style +0x44 in -320..320, +0x438 = (e.y + c.y) - style +0x48 in -240..240, +0x43C = (c.y
    /// - e.y) + style +0x48 in -240..240; the object released (+4 down, slot 0 at 0); +0x250 = 1. No owner:
    /// nothing.</summary>
    public void PlaceText()
    {
        if (Owner == null) return;
        var sub = Owner.GetSubObjectByName(BoneName());
        if (sub == null)
        {
            Field250 = 2;
            return;
        }
        sub.ValidateTransform();
        ref readonly var box = ref sub.GetBoundingBox();
        float cx = box.Center.X, ex = box.Extent.X, cy = box.Center.Y, ey = box.Extent.Y;
        Field430 = Clamp((int)EnbX87.Ftol((cx - ex) + Style.F44), 0x140);
        Field434 = Clamp((int)EnbX87.Ftol((ex + cx) - Style.F44), 0x140);
        Field438 = Clamp((int)EnbX87.Ftol((ey + cy) - Style.F48), 0xF0);
        Field43C = Clamp((int)EnbX87.Ftol((cy - ey) + Style.F48), 0xF0);
        sub.ReleaseRef();
        Field250 = 1;
    }

    private static int Clamp(int v, int limit) => v < -limit ? -limit : v > limit ? limit : v;

    /// <summary>One x87 FLD / FSTP pair: a signalling NaN comes out quiet.</summary>
    private static float Fld(float v) => BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(v)));

    /// <summary>00AEA67C: 1/640 (0x3ACCCCCD).</summary>
    private static readonly float InvWidth640 = BitConverter.Int32BitsToSingle(0x3ACCCCCD);
    /// <summary>00AEA678: 1/480 (0x3B088889).</summary>
    private static readonly float InvHeight480 = BitConverter.Int32BitsToSingle(0x3B088889);
    /// <summary>00B750A8: "...".</summary>
    private static readonly byte[] Ellipsis = [0x2E, 0x2E, 0x2E, 0];

    /// <summary>The stack argument of 006BD270 in 006D60C0 / 006CD180 / 006CD6F0, and 006CCE60's local string.</summary>

    /// <summary>The by-value pair argument the callers of 006BD270 build on their stack: the name the shared empty
    /// string, a source length (00510CC0: cached, else counted and cached) above 0 -&gt; 009CF040(length + 1, 0), the
    /// name copied (0048C500, or the same steps inline: EnsureCapacity(length + 1), 0048E910(length), the bytes), +4 and
    /// +8 copied; then 006BD270(DAT_00BE67B4, argument), which frees the name.</summary>
    private static void PlayPairSound(ref readonly EnbTextStyleNamedPair pair)
    {
        EnbTextSoundArgument argument = default;
        argument.Name.ConstructCopy(in pair.Name);
        argument.A = pair.A;
        argument.B = pair.B;
        EnbTextSoundList.Instance!.Play(ref argument);
    }

    /// <summary>DAT_00BFAE3C - DAT_00BFAE40: the WW3D frame's elapsed milliseconds (32-bit).</summary>
    private static int FrameMilliseconds()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        return (int)(dx8.TextureClock - dx8.PreviousTextureClock);
    }

    /// <summary>006D60C0 (fastcall), the delay / duration timer: +0x28C 0 -&gt; +0x28C = 1, false. dt = DAT_00BFAE3C -
    /// DAT_00BFAE40. Elapsed +0x270 below the delay +0x26C: +0x274 = elapsed, elapsed += dt, Bits loses 0x200, still below
    /// -&gt; true. Then a delay above 0: Bits |= 0x200 when +0x300 is set; +0x270 = elapsed - delay, +0x274 -= delay,
    /// +0x26C = 0, +0x278 = 0; +0x440 0 and +0x300 set -&gt; the +0x68 pair's sound; false. A delay not above 0: +0x440 0,
    /// elapsed 0 and +0x300 set -&gt; the +0x68 pair's sound; with +0x28C set: +0x274 = +0x270, +0x270 += dt, +0x280 += dt,
    /// +0x278 + 1; false.</summary>
    public bool UpdateTimer()
    {
        if (Fields270[7] == 0)
        {
            Fields270[7] = 1;
            return false;
        }
        int dt = FrameMilliseconds();
        int elapsed = Fields270[0];
        int delay = Field26C;
        if (elapsed < delay)
        {
            Fields270[1] = elapsed;
            elapsed += dt;
            Bits &= ~EnbRenderObjBits.NotHidden;
            Fields270[0] = elapsed;
            if (elapsed < delay) return true;
        }
        if (delay > 0)
        {
            byte shown = Byte300;
            if (shown != 0) Bits |= EnbRenderObjBits.NotHidden;
            Fields270[0] = elapsed - delay;
            Fields270[1] -= delay;
            Field26C = 0;
            Fields270[2] = 0;
            if (Field440 == 0 && shown != 0) PlayPairSound(in Style.Pair68);
            return false;
        }
        if (Field440 == 0 && elapsed == 0 && Byte300 != 0) PlayPairSound(in Style.Pair68);
        if (Fields270[7] != 0)
        {
            Fields270[1] = Fields270[0];
            Fields270[0] += dt;
            Fields270[4] += dt;
            Fields270[2]++;
        }
        return false;
    }

    /// <summary>FCOMP then TEST AH,1 / JZ out: a stays when below b or unordered.</summary>
    private static bool Below(float a, float b) => !(a >= b);

    /// <summary>006CD180 (fastcall), the mouse-over test: only with +0x440 1, +0x250 not 0
    /// and +0x4E4 set (else false, +0x290 kept). sx = FILD +0x2B4 * 1/640 (00AEA67C), sy = FILD +0x2B8 * 1/480
    /// (00AEA678); the cursor 0042ECF0(&amp;mx, &amp;my); mx = FILD w * mx - FILD (w / 2), my = FILD (h / 2) - FILD h * my
    /// (w / h the display +0x2B4 / +0x2B8). +0x250 1 (placed in the owner's box): inside when +0x43C * sy below my, +0x438
    /// * sy above my, +0x430 * sx below mx and +0x434 * sx above mx. Otherwise around the text: a = __ftol(FILD(+0x2C4 / 2)
    /// + style +0x44), b = __ftol(FILD(+0x2C8 / 2) + style +0x48), the half sizes (b, a) swapped to (a, b) when style +0x64
    /// is set; the position (+0x464 + +0x47C, +0x468 + +0x480) with +0x302, else the translation (00941E60) plus +0x47C /
    /// +0x480; X = x * sx, Y = y * sy; style +0x2C 1 -&gt; my = hy + my, 2 -&gt; my - hy; style +0x30 3 -&gt; mx - hx, 4 -&gt; hx
    /// + mx; inside when Y - hy below my, my below hy + Y, X - hx below mx and hx + X above mx (below: unordered counts;
    /// above: ordered only). Inside: +0x290 + 1; only on the first frame inside (1) the +0x74 pair's sound when +0x300 is
    /// set and +0x278 = 0; true. Outside: +0x290 = 0, false.</summary>
    public bool MouseOverTest()
    {
        if (Field440 != 1 || Field250 == 0 || Byte4E4 == 0) return false;
        float sx = (float)DisplayWidth * InvWidth640;
        float sy = (float)DisplayHeight * InvHeight480;
        EnbInputHandlers.GetMousePosition(out float mx, out float my);
        int w = DisplayWidth;
        mx = (float)w * mx - (float)(w / 2);
        int h = DisplayHeight;
        my = (float)(h / 2) - (float)h * my;
        if (Field250 == 1)
        {
            if (Below((float)Field43C * sy, my) && (float)Field438 * sy > my
                && Below((float)Field430 * sx, mx) && (float)Field434 * sx > mx)
                return MouseInside();
        }
        else
        {
            int a = (int)EnbX87.Ftol((float)(Field2C4 / 2) + Style.F44);
            int b = (int)EnbX87.Ftol((float)(Field2C8 / 2) + Style.F48);
            int hx = a, hy = b;
            if (Style.Byte64 != 0)
            {
                hy = a;
                hx = b;
            }
            float x, y;
            if (Byte302 != 0)
            {
                x = Field464 + Position47C.X;
                y = Field468 + Position47C.Y;
            }
            else
            {
                ValidateTransform();
                float tx = Fld(Transform.M14), ty = Fld(Transform.M24);
                x = tx + Position47C.X;
                y = Position47C.Y + ty;
            }
            float sxX = x * sx;
            float syY = y * sy;
            if (Style.Dword2C == 1) my = (float)hy + my;
            else if (Style.Dword2C == 2) my = my - (float)hy;
            if (Style.Dword30 == 3) mx = mx - (float)hx;
            else if (Style.Dword30 == 4) mx = (float)hx + mx;
            if (Below(syY - (float)hy, my) && Below(my, (float)hy + syY)
                && Below(sxX - (float)hx, mx) && (float)hx + sxX > mx)
                return MouseInside();
        }
        Fields270[8] = 0;
        return false;
    }

    private bool MouseInside()
    {
        if (++Fields270[8] != 1) return true;
        if (Byte300 != 0) PlayPairSound(in Style.Pair74);
        Fields270[2] = 0;
        return true;
    }

    /// <summary>006CD6F0 (fastcall), the activation: only with +0x440 1 and +0x250 not 0. +0x250 2 with +0x294 above 0
    /// -&gt; true. +0x250 1: +0x294 above 0 -&gt; true with +0x301 set, else +0x294 = 0 and false; +0x294 not above 0
    /// with +0x301 set -&gt; activate. +0x250 2: 0042EC60(1, 0) true and +0x290 above 0 -&gt; activate. Else false.
    /// Activate: +0x294 = __ftol(style +0x58 * 1000.0f); +0x270 / +0x274 / +0x298 / +0x29C / +0x278 / +0x414 = 0, +0x404
    /// = 0, +0x303..+0x401 cleared (STOSD x 0x3F, STOSW, STOSB); the +0x80 pair's sound when +0x300 is set;
    /// true.</summary>
    public bool ActivateTest()
    {
        if (Field440 != 1) return false;
        int state = Field250;
        if (state == 0) return false;
        if (state == 2 && Fields270[9] > 0) return true;
        if (state == 1)
        {
            if (Fields270[9] > 0)
            {
                if (Byte301 != 0) return true;
                Fields270[9] = 0;
                return false;
            }
            if (Byte301 != 0) return Activate();
        }
        if (state != 2) return false;
        if (!EnbInputHandlers.KeyboardQuery(1, 0)) return false;
        if (Fields270[8] <= 0) return false;
        return Activate();
    }

    private bool Activate()
    {
        Fields270[9] = (int)EnbX87.Ftol(Style.F58 * Thousand);
        Fields270[0] = 0;
        Fields270[1] = 0;
        Fields270[10] = 0;
        Fields270[11] = 0;
        Fields270[2] = 0;
        Field414 = 0;
        Byte404 = 0;
        Bytes303.Clear();
        if (Byte300 != 0) PlayPairSound(in Style.Pair80);
        return true;
    }

    /// <summary>The three dwords +4 / +8 / +0xC of the entry +0x1E0 + i * 4: the colours +0x1E0 / +0x1E4, then the
    /// effects +0x1E8.. (their +4 type and the bits of the +8 / +0xC floats). The index +0x44C is only ever 0 or 1 in
    /// retail: its writers (dispscan 44c w) are the reset 006D5170 (0) and 006CE910 (thiscall, RET 4, its one caller
    /// the thunk 00404F48), which stores (argument byte != 0) and on a change clears +0x4C5 and sets +0x258 to 1 when
    /// it is 0. So the effect entries (index 2 and up) are unreachable; they are kept as retail's memory layout reads
    /// them.</summary>
    private void ColourDwords(int i, out int r, out int g, out int b)
    {
        if (i == 0 || i == 1)
        {
            var c = i == 0 ? Colour1E0 : Colour1E4;
            r = c!.Red;
            g = c.Green;
            b = c.Blue;
            return;
        }
        var e = Effect(i - 2);
        r = e!.Type;
        g = BitConverter.SingleToInt32Bits(e.Initial);
        b = BitConverter.SingleToInt32Bits(e.Intensity);
    }

    /// <summary>006CCE60 (fastcall), the countdowns, each only when above 0 and reaching 0 on its step: +0x254 -&gt; +0x488
    /// / +0x48C / +0x490 = 0; +0x25C -&gt; +0x27C = 0; +0x258 -&gt; +0x4A4 / +0x4A8 / +0x4AC = FILD of the +4 / +8 / +0xC of
    /// entry +0x44C of +0x1E0.. times retail's 1/255 (00AFEB6C); +0x260 -&gt; +0x284 = 0; +0x264 -&gt; +0x288 = 0; +0x268
    /// -&gt; +0x29C = 0 and the text built again from a local copy of +0xFC (the empty string, 009CF040 (length + 1, 0) for
    /// a length above 0, 0048C500), "..." (00B750A8) appended when +0x406 is set (009CF2D0(length + 4), 0048E910(length +
    /// 3), the four bytes), EnsureCapacity(its length) (009CF3D0), the font's +0xD28 = +0xD2C, +0x4C4 =
    /// 006D8DC0(&amp;+0x2D0, &amp;+0x24C, local, 0), +0x2C4 = +0x424 = the font's vt+8(local), +0x2C8 = +0x42C = its
    /// vt+0x10; the local freed (009CF4B0).</summary>
    public void StepCountdowns()
    {
        if (Fields254[0] > 0 && --Fields254[0] == 0)
        {
            Field488 = 0;
            Field48C = 0;
            Field490 = 0;
        }
        if (Fields254[2] > 0 && --Fields254[2] == 0) Fields270[3] = 0;
        if (Fields254[1] > 0 && --Fields254[1] == 0)
        {
            ColourDwords(Field44C, out int r, out int g, out int b);
            Colour4A4.X = (float)r * ColourScale;
            Colour4A4.Y = (float)g * ColourScale;
            Colour4A4.Z = (float)b * ColourScale;
        }
        if (Fields254[3] > 0 && --Fields254[3] == 0) Fields270[5] = 0;
        if (Fields254[4] > 0 && --Fields254[4] == 0) Fields270[6] = 0;
        if (Fields254[5] > 0 && --Fields254[5] == 0)
        {
            Fields270[11] = 0;
            EnbStringClass local = default;
            local.ConstructCopy(in Style.String08);
            if (Byte406 != 0)
            {
                int length = local.GetLength();
                int total = length + 3;
                local.Grow(total + 1);
                local.SetLength(total);
                Ellipsis.CopyTo(local.Bytes.Slice(length));
            }
            local.EnsureCapacity(local.GetLength());
            Font!.Spacing = Font.BaseSpacing;
            Byte4C4 = TextTexture.Build(Font, local.Bytes, 0) ? (byte)1 : (byte)0;
            int width = Font!.TextWidth(local.Bytes);
            Field2C4 = width;
            Field424 = width;
            int height = Font!.Height();
            Field2C8 = height;
            Field42C = height;
            local.Free();
        }
    }

    /// <summary>00AFEB84: 0x3BCDE277 (2 pi / 1000).</summary>
    private static readonly float TwoPiPerMs = BitConverter.Int32BitsToSingle(0x3BCDE277);
    /// <summary>00AFEB80: 0x3FC90FDA (pi / 2).</summary>
    private static readonly float HalfPi = BitConverter.Int32BitsToSingle(0x3FC90FDA);
    /// <summary>00AFEB7C: 0x3A03126F (5e-4).</summary>
    private static readonly float RampScale = BitConverter.Int32BitsToSingle(0x3A03126F);
    /// <summary>00AE7848: 500.0f.</summary>
    private const float HalfSecond = 500f;

    /// <summary>FCOMP then TEST AH,0x40: C3, set when equal or unordered.</summary>
    private static bool EqualOrUnordered(float a, float b) => !(a < b) && !(a > b);

    /// <summary>006CA0C0(this, effect) (thiscall, RET 4), the effect step: no effect -&gt; nothing. dt = +0x270 - +0x274;
    /// the switch on the effect's +4 type (jump table 006CC4BC; above 0x14 nothing): 1 (006CA114): +0x290 1 -&gt; +0x280 =
    /// 0; +0x2F4 = FSIN(FILD +0x280 * speed +0x10 * 2 pi / 1000 (00AFEB84)) * intensity +0xC + 1.0f; +0x264 = 2, +0x404 = 1,
    /// +0x4C5 = 0. 2 (006CA160): +0x290 1 -&gt; +0x280 = 0; n = __ftol(500.0f (00AE7848) / speed), r = +0x280 % n (IDIV),
    /// half = FILD n * 0.5f (00AE7930); +0x4A0 = r / half when r is not above half (FCOM, unordered counting), else (FILD n
    /// stored as a float - r) / half; +0x260 = 2, +0x404 = 1, +0x4C5 = 0. 3 (006CA1E4): +0x290 1 -&gt; +0x2F8 = -1.0f,
    /// +0x27C = 0; a = FILD +0x27C * speed * 2 pi / 1000; initial +8 equal to intensity (or unordered) -&gt; +0x2F8 =
    /// -FCOS(a), +0x404 = 1; else a above pi / 2 (00AFEB80) -&gt; pi / 2 and +0x404 = 1, +0x2F8 = -FSIN(a) when initial is
    /// below intensity (or unordered), else -FCOS(a); +0x25C = 2, +0x27C += dt, +0x4C5 = 0. 4 (006CA287): r = speed * 5e-4
    /// (00AFEB7C); initial below 0.0 (double 00AF5D88, or unordered): step = FILD dt * r, +0x4A0 moved toward intensity by
    /// step without passing it (above: minus, kept when the target is not above the result; below: plus, kept when the
    /// target is not below it; else left); initial not below 0: x = r * +0x284 (FIMUL), +0x4A0 = initial - x clamped up to
    /// intensity when initial is not below intensity, else x + initial clamped down to it, and +0x284 += dt; then +0x404 = 1
    /// when +0x4A0 equals intensity (or unordered); +0x260 = 2, +0x4C5 = 0. 5 (006CA38D): <see cref="StepRevealEffect"/>. 6
    /// / 10 (006CB250): <see cref="StepWipeEffect"/>. 7: <see cref="StepMoveEffect"/>. 8: <see cref="StepHomeEffect"/>. 9:
    /// <see cref="StepScaleRampEffect"/>. 0xB (006CB6EE): +0x4C5 = 0; +0x4A4 / +0x4A8 / +0x4AC = FILD of the larger of the
    /// +0x1E4 colour's channel and the +4 / +8 / +0xC of entry +0x44C of +0x1E0.. (the colour's when above, signed) times
    /// retail's 1/255 (00AFEB6C); +0x258 = 2. 0xC (006CB788): +0x444 = 1, +0x418 = __ftol(the effect's +0x1C), +0x41C =
    /// __ftol(+0x20), +0x404 = 1. 0xD: <see cref="StepCycleEffect"/>. 0xE: <see cref="StepJitterEffect"/>. 0xF: <see
    /// cref="StepColourBackEffect"/>. 0x10 / 0x11: <see cref="StepRestoreEffect"/>. 0x12: <see
    /// cref="StepColourWaveEffect"/>. 0x13 (006CBE11): +0x298 0, or +0x290 1 with +0x294 0 -&gt; +0x40C = 1 - +0x40C and
    /// <see cref="ChangeFont"/>(it); +0x404 = 1, +0x4C5 = 0, +0x298 += 1. 0x14: <see cref="StepSpacingEffect"/>.</summary>
    public void StepEffect(EnbTextEffect? effect)
    {
        if (effect == null) return;
        int dt = Fields270[0] - Fields270[1];
        switch (effect.Type)
        {
            case 1:
            {
                if (Fields270[8] == 1) Fields270[4] = 0;
                float a = (float)Fields270[4] * effect.Speed;
                a = a * TwoPiPerMs;
                Field2F4 = (float)(Math.Sin(a) * effect.Intensity) + 1f;
                Fields254[4] = 2;
                Byte404 = 1;
                Byte4C5 = 0;
                break;
            }
            case 2:
            {
                if (Fields270[8] == 1) Fields270[4] = 0;
                int n = (int)EnbX87.Ftol(HalfSecond / effect.Speed);
                int r = Fields270[4] % n;
                float whole = (float)n;
                float half = (float)n * 0.5f;
                float fr = (float)r;
                if (!(fr > half)) Colour494.W = fr / half;
                else Colour494.W = (whole - fr) / half;
                Fields254[3] = 2;
                Byte404 = 1;
                Byte4C5 = 0;
                break;
            }
            case 3:
            {
                if (Fields270[8] == 1)
                {
                    Field2F8 = -1f;
                    Fields270[3] = 0;
                }
                float a = (float)Fields270[3] * effect.Speed;
                a = a * TwoPiPerMs;
                if (EqualOrUnordered(effect.Initial, effect.Intensity))
                {
                    Field2F8 = -(float)Math.Cos(a);
                    Byte404 = 1;
                }
                else
                {
                    if (a > HalfPi)
                    {
                        a = HalfPi;
                        Byte404 = 1;
                    }
                    Field2F8 = !(effect.Initial >= effect.Intensity) ? -(float)Math.Sin(a) : -(float)Math.Cos(a);
                }
                Fields254[2] = 2;
                Fields270[3] += dt;
                Byte4C5 = 0;
                break;
            }
            case 4:
            {
                float rate = effect.Speed * RampScale;
                if (!(effect.Initial >= 0f))
                {
                    float step = (float)dt * rate;
                    float target = effect.Intensity;
                    float current = Colour494.W;
                    if (current > target)
                    {
                        float v = current - step;
                        Colour494.W = target > v ? Fld(target) : v;
                    }
                    else if (!(current >= target))
                    {
                        float v = current + step;
                        Colour494.W = !(target >= v) ? Fld(target) : v;
                    }
                    else
                    {
                        Colour494.W = Fld(current);
                    }
                }
                else
                {
                    float x = rate * (float)Fields270[5];
                    float target = effect.Intensity;
                    if (effect.Initial >= effect.Intensity)
                    {
                        float v = effect.Initial - x;
                        Colour494.W = target > v ? Fld(target) : v;
                    }
                    else
                    {
                        float v = x + effect.Initial;
                        Colour494.W = !(target >= v) ? Fld(target) : v;
                    }
                    Fields270[5] += dt;
                }
                if (EqualOrUnordered(Colour494.W, effect.Intensity)) Byte404 = 1;
                Fields254[3] = 2;
                Byte4C5 = 0;
                break;
            }
            case 5:
                StepRevealEffect(effect);
                break;
            case 6:
            case 10:
                StepWipeEffect(effect);
                break;
            case 7:
                StepMoveEffect(effect, dt);
                break;
            case 8:
                StepHomeEffect(effect, dt);
                break;
            case 9:
                StepScaleRampEffect(effect, dt);
                break;
            case 0xB:
            {
                Byte4C5 = 0;
                ColourDwords(Field44C, out int r, out int g, out int b);
                var e = Colour1E4!;
                int v = e.Red;
                if (!(v > r)) v = r;
                Colour4A4.X = (float)v * ColourScale;
                v = e.Green;
                if (!(v > g)) v = g;
                Colour4A4.Y = (float)v * ColourScale;
                v = e.Blue;
                if (!(v > b)) v = b;
                Colour4A4.Z = (float)v * ColourScale;
                Fields254[1] = 2;
                break;
            }
            case 0xC:
                Field444 = 1;
                Field418 = (int)EnbX87.Ftol(effect.OffsetX);
                Field41C = (int)EnbX87.Ftol(effect.OffsetY);
                Byte404 = 1;
                break;
            case 0xD:
                StepCycleEffect(effect, dt);
                break;
            case 0xE:
                StepJitterEffect(effect);
                break;
            case 0xF:
                StepColourBackEffect(effect, dt);
                break;
            case 0x10:
                StepRestoreEffect(effect, dt, true);
                break;
            case 0x11:
                StepRestoreEffect(effect, dt, false);
                break;
            case 0x12:
                StepColourWaveEffect(effect);
                break;
            case 0x13:
                if (Fields270[10] == 0 || (Fields270[8] == 1 && Fields270[9] == 0))
                {
                    int index = 1 - FontIndex;
                    FontIndex = index;
                    ChangeFont(index);
                }
                Byte404 = 1;
                Byte4C5 = 0;
                Fields270[10]++;
                break;
            case 0x14:
                StepSpacingEffect(effect, dt);
                break;
        }
    }

    /// <summary>00AFEB68: 0x38000000 (1/32768).</summary>
    private static readonly float RandScale = BitConverter.Int32BitsToSingle(0x38000000);
    /// <summary>00AE7930: 0.5f.</summary>
    private const float Half = 0.5f;
    /// <summary>00AE72F8: 0x3C23D70A (0.01f).</summary>
    private static readonly float ColourBackScale = BitConverter.Int32BitsToSingle(0x3C23D70A);
    /// <summary>00AEDC40: 0x3A83126F (0.001f).</summary>
    private static readonly float RestoreScale = BitConverter.Int32BitsToSingle(0x3A83126F);
    /// <summary>00AE784C: -1.0f (MinimumNormalizedReaction).</summary>
    private const float MinusOne = -1f;

    /// <summary>006CA0C0 case 0xE (006CB9F6): +0x4C5 = 0; a = (FILD rand (00A28A31)
    /// * the effect's +0xC) * 1/32768 (00AFEB68), stored as a float; b the same of a second rand(); +0x488 = +0xC * 0.5f
    /// (00AE7930) - a; +0x254 = 2; +0x404 = 1; +0x48C = +0xC * 0.5f - b.</summary>
    private void StepJitterEffect(EnbTextEffect effect)
    {
        Byte4C5 = 0;
        float a = (float)EnbCrtRand.Shared.Next() * effect.Intensity * RandScale;
        float b = (float)EnbCrtRand.Shared.Next() * effect.Intensity * RandScale;
        Field488 = effect.Intensity * Half - a;
        Fields254[0] = 2;
        Byte404 = 1;
        Field48C = effect.Intensity * Half - b;
    }

    /// <summary>006CA0C0 case 0xF (006CB8B7): +0x4C5 = 0; step = (FILD dt * the effect's +0x10) * 0.01f (00AE72F8),
    /// stored as a float; +0x4A4 / +0x4A8 / +0x4AC each step toward FILD +0x1E4's +4 / +8 / +0xC * 1/255 (00AFEB6C;
    /// stored as a float) by the x87 step-toward (<see cref="StepToward"/>); +0x258 = 2; +0x404 = 1.</summary>
    private void StepColourBackEffect(EnbTextEffect effect, int dt)
    {
        Byte4C5 = 0;
        var c = Colour1E4!;
        float step = (float)dt * effect.Speed * ColourBackScale;
        Colour4A4.X = StepToward(Colour4A4.X, (float)c.Red * ColourScale, step);
        Colour4A4.Y = StepToward(Colour4A4.Y, (float)c.Green * ColourScale, step);
        Colour4A4.Z = StepToward(Colour4A4.Z, (float)c.Blue * ColourScale, step);
        Fields254[1] = 2;
        Byte404 = 1;
    }

    /// <summary>006CA0C0 cases 0x10 (006CBA69) and 0x11 (006CBC6E): step = (FILD dt * the effect's +0x10) * 0.001f
    /// (00AEDC40), stored as a float. +0x264 0 and +0x2F4's bits not 0x3F800000 -&gt; +0x2F4 steps toward 1.0f
    /// (00AE7240), +0x4C5 = 0; +0x260 0 and +0x4A0's bits not 0x3F800000 -&gt; +0x4A0 the same; +0x25C 0 and +0x2F8's
    /// bits not 0xBF800000 -&gt; +0x2F8 toward -1.0f (00AE784C). Then +0x460 above 0 with +0x290 0 and +0x480 not equal
    /// to +0x474 (FCOMP, TEST AH,0x40; unordered counts as equal) -&gt; +0x480 = +0x474 (the bits), +0x4C5 = 0; case 0x10
    /// only, with +0x290 0 (+0x460 above 0 and +0x290 set skips it): +0x47C not equal to +0x470 -&gt; +0x47C = +0x470,
    /// +0x458 = 0, +0x4C5 = 0. Last (006CBC36) +0x40C 1 and +0x290 0 -&gt; +0x40C = 0, <see cref="ChangeFont"/>(0)
    /// (006CE4E0 through 00404791), +0x4C5 = 0.</summary>
    private void StepRestoreEffect(EnbTextEffect effect, int dt, bool position)
    {
        float step = (float)dt * effect.Speed * RestoreScale;
        if (Fields254[4] == 0 && BitConverter.SingleToInt32Bits(Field2F4) != 0x3F800000)
        {
            Field2F4 = StepToward(Field2F4, One, step);
            Byte4C5 = 0;
        }
        if (Fields254[3] == 0 && BitConverter.SingleToInt32Bits(Colour494.W) != 0x3F800000)
        {
            Colour494.W = StepToward(Colour494.W, One, step);
            Byte4C5 = 0;
        }
        if (Fields254[2] == 0 && BitConverter.SingleToInt32Bits(Field2F8) != unchecked((int)0xBF800000))
        {
            Field2F8 = StepToward(Field2F8, MinusOne, step);
            Byte4C5 = 0;
        }
        bool tail = false;
        if (Field460 > 0)
        {
            if (Fields270[8] != 0) tail = true;
            else if (Position47C.Y < Position470.Y || Position47C.Y > Position470.Y)
            {
                Position47C.Y = Position470.Y;
                Byte4C5 = 0;
            }
        }
        if (!tail && position && Fields270[8] == 0 && (Position47C.X < Position470.X || Position47C.X > Position470.X))
        {
            Position47C.X = Position470.X;
            Field458 = 0f;
            Byte4C5 = 0;
        }
        if (FontIndex == 1 && Fields270[8] == 0)
        {
            FontIndex = 0;
            ChangeFont(0);
            Byte4C5 = 0;
        }
    }

    /// <summary>00AFEB64: 0x3D4CCCCD (0.05f).</summary>
    private static readonly float SpacingScale = BitConverter.Int32BitsToSingle(0x3D4CCCCD);

    /// <summary>006CA0C0 case 0x12 (006CB7BA): +0x4C5 = 0; +0x290 1 -&gt; +0x280 = 0; s = FSIN(FILD +0x280 * the effect's +0x10 * 2 pi / 1000 (00AFEB84)) (left on
    /// the x87 stack, never stored: the 24-bit precision control rounds only FADD / FSUB / FMUL / FDIV / FSQRT results, so the sine stays extended and each FMUL by
    /// it rounds once to a float, which the double product cast to a float gives; Math.Sin, as case 1); per channel of +0x1E4 (c) and entry +0x44C of +0x1E0.. (e),
    /// d = (c - e) / 2 and m = (c + e) / 2 (CDQ, SUB, SAR: toward 0); +0x4A4 / +0x4A8 / +0x4AC = ((FILD d * s) FIADD m) * 1/255 (00AFEB6C); +0x258 = 2.</summary>
    private void StepColourWaveEffect(EnbTextEffect effect)
    {
        Byte4C5 = 0;
        if (Fields270[8] == 1) Fields270[4] = 0;
        var c = Colour1E4!;
        ColourDwords(Field44C, out int er, out int eg, out int eb);
        float a = (float)Fields270[4] * effect.Speed;
        a = a * TwoPiPerMs;
        double s = Math.Sin(a);
        int dr = (c.Red - er) / 2, dg = (c.Green - eg) / 2, db = (c.Blue - eb) / 2;
        int mr = (c.Red + er) / 2, mg = (eg + c.Green) / 2, mb = (eb + c.Blue) / 2;
        Colour4A4.X = ((float)(dr * s) + (float)mr) * ColourScale;
        Colour4A4.Y = ((float)(dg * s) + (float)mg) * ColourScale;
        Colour4A4.Z = ((float)(db * s) + (float)mb) * ColourScale;
        Fields254[1] = 2;
    }

    /// <summary>006CA0C0 case 0x14 (006CBE66..006CC0AB; the decompile loses the __ftol argument): x = (the effect's +0x10 * 0.05f
    /// (00AFEB64)) FIMUL +0x29C; initial +8 not below intensity +0xC (FCOMP, TEST AH,0x1) -&gt; v = +8 - x, the intensity when it
    /// is above v (TEST AH,0x41); else (unordered too) v = x + +8, the intensity when it is below v or unordered (TEST AH,0x1);
    /// +0x448 = __ftol(v); the font's vt+0x18 SetSpacing(+0x448); a local (frame slot) = the empty string, a copy of +0xFC (its
    /// copy constructor), "..." appended with +0x406 (inline 006CE730), EnsureCapacity (009CF3D0) of its length; +0x4C4 =
    /// 006D8DC0(&amp;+0x2D0, &amp;+0x24C, local, 0) (no +0xD28 reset here); +0x2C4 = +0x424 = vt+8(local); +0x2C8 = +0x42C =
    /// vt+0x10; +0x29C += dt; FILD +0x448 equal to the intensity (FCOMP, TEST AH,0x40: unordered too) -&gt; +0x404 = 1; +0x268 =
    /// 2; +0x4C5 = 0; the local freed.</summary>
    private void StepSpacingEffect(EnbTextEffect effect, int dt)
    {
        float r = effect.Speed * SpacingScale;
        float x = r * (float)Fields270[11];
        float t = effect.Intensity;
        float v;
        if (effect.Initial >= t)
        {
            v = effect.Initial - x;
            if (t > v) v = t;
        }
        else
        {
            v = x + effect.Initial;
            if (!(t >= v)) v = t;
        }
        Field448 = (int)EnbX87.Ftol(v);
        Font!.SetSpacing(Field448);
        EnbStringClass local = default;
        local.ConstructCopy(in Style.String08);
        if (Byte406 != 0)
        {
            int length = local.GetLength();
            int total = length + 3;
            local.Grow(total + 1);
            local.SetLength(total);
            Ellipsis.CopyTo(local.Bytes.Slice(length));
        }
        local.EnsureCapacity(local.GetLength());
        Byte4C4 = TextTexture.Build(Font, local.Bytes, 0) ? (byte)1 : (byte)0;
        int width = Font!.TextWidth(local.Bytes);
        Field2C4 = width;
        Field424 = width;
        int height = Font!.Height();
        Field2C8 = height;
        Field42C = height;
        Fields270[11] += dt;
        double spacing = Field448;
        if (!(spacing < effect.Intensity) && !(spacing > effect.Intensity)) Byte404 = 1;
        Fields254[5] = 2;
        Byte4C5 = 0;
        local.Free();
    }

    /// <summary>006CE4E0(index) (thiscall): +0x40C = index, 0 when below 0, 1 when above 1; a local (the argument's slot)
    /// = the empty string, a copy of the text +0xFC (its copy constructor); "..." (00B750A8) appended by 006CE730 (the
    /// length, 009CF2D0(length + 4), the length + 3, the four bytes) when +0x406 is set; EnsureCapacity (009CF3D0) of the
    /// local with the length of +0x2F0 (retail's, kept); the font found again, 006C2BF0(DAT_00BE67B8, the style's font
    /// name +0x110 + +0x40C * 4, &amp;+0x2CC), the new one held (+8 up), the old one released (+8 down, vt+0 at 0),
    /// +0x24C = it; its +0xD28 = +0xD2C; +0x4C4 = 006D8DC0(&amp;+0x2D0, &amp;+0x24C, local, 0); +0x2C4 = +0x424 = the
    /// font's vt+8(local); +0x2C8 = +0x42C = its vt+0x10; +0x4C5 = 0; the local freed (009CF4B0).</summary>
    internal void ChangeFont(int index)
    {
        FontIndex = index;
        if (index < 0) FontIndex = 0;
        if (1 < FontIndex) FontIndex = 1;
        EnbStringClass local = default;
        local.ConstructCopy(in Style.String08);
        if (Byte406 != 0)
        {
            int length = local.GetLength();
            int total = length + 3;
            local.Grow(total + 1);
            local.SetLength(total);
            Ellipsis.CopyTo(local.Bytes.Slice(length));
        }
        local.EnsureCapacity(String2F0.GetLength());
        var entry = EnbTextStyleManager.Instance!.FindFont(Style.FontNames[FontIndex], out FontScale);
        entry.Font?.AddRef();
        Font?.Release();
        Font = entry.Font;
        Font!.Spacing = Font.BaseSpacing;
        Byte4C4 = TextTexture.Build(Font, local.Bytes, 0) ? (byte)1 : (byte)0;
        int width = Font!.TextWidth(local.Bytes);
        Field2C4 = width;
        Field424 = width;
        int height = Font!.Height();
        Field2C8 = height;
        Field42C = height;
        Byte4C5 = 0;
        local.Free();
    }

    /// <summary>00AE7240: 1.0f (MaximumNormalizedReaction).</summary>
    private const float One = 1f;

    /// <summary>006CA0C0 case 5 (006CA38D..006CAD56), the text reveal: len = the length of the text +0xFC (cached, else
    /// counted and cached); n = __ftol(FILD +0x270 * speed +0x10) / 200; shown = n, or len when n is above it. A local
    /// StringClass (the empty string, 009CF040(0, 0), byte 0 from DAT_00C1DD7C) is filled by <see
    /// cref="BuildRevealText"/>; then EnsureCapacity of its length (009CF3D0), the font's +0xD28 = +0xD2C, +0x4C4 =
    /// 006D8DC0(&amp;+0x2D0, &amp;+0x24C, local, 0), +0x4C5 = 0, +0x420 = 0, +0x2C4 = +0x424 = the font's vt+8(local);
    /// +0x404 = 1 when len is below n, else 0; +0x4C5 = 0; the local freed (009CF4B0). The copy reuses the argument's
    /// slot in retail.</summary>
    private void StepRevealEffect(EnbTextEffect effect)
    {
        ref var text = ref Style.String08;
        int len = text.GetLength();
        int n = (int)EnbX87.Ftol((float)Fields270[0] * effect.Speed) / 200;
        int shown = len;
        if (n <= len) shown = n;
        var local = new EnbStringClass();
        EnbStringClass copy = default;
        BuildRevealText(effect, ref local, ref copy, len, shown);
        local.EnsureCapacity(local.GetLength());
        Font!.Spacing = Font.BaseSpacing;
        Byte4C4 = TextTexture.Build(Font, local.Bytes, 0) ? (byte)1 : (byte)0;
        Byte4C5 = 0;
        Field420 = 0;
        int width = Font!.TextWidth(local.Bytes);
        Field2C4 = width;
        Field424 = width;
        Byte404 = len < n ? (byte)1 : (byte)0;
        Byte4C5 = 0;
        local.Free();
    }

    /// <summary>The text of case 5 into the local, by the effect's +0x18. 4: the copy (its copy constructor)
    /// with k = len - shown bytes taken out at shown (memmove; fewer when the copy ends sooner) and its length set, the
    /// local = the copy (EnsureCapacity(length + 1), the length, length + 1 bytes), then k random characters appended;
    /// the copy freed. 3: the copy; k random characters appended to the local; a copy that is not the empty string and
    /// has a length above 0 loses its first k bytes (at most its length; memmove, the length set), then one with a
    /// length above 0 is appended to the local (009CF2D0(both + 1), the length, length + 1 bytes); the copy freed.
    /// Else: while shown differs from +0x414: d = 0x8000 / (len - +0x414) (IDIV), r = rand() / d (IDIV), the r-th
    /// clear byte of +0x303.. (counting only clear ones, below len) set to 1, +0x414 += 1; then per i below len, with
    /// the effect's intensity +0xC not below 1.0 (00AE7240; FCOMP, TEST AH,0x1, unordered counts as below): byte i of
    /// +0x303 set -&gt; the text's char i (EnsureCapacity(len) on the text first, 009CF3D0), clear -&gt; a random char
    /// when the effect's +8 is above 0.0 (00AE7244; TEST AH,0x41, unordered counts as not above), else " " (00B6E948);
    /// intensity below 1.0: the same with set and clear swapped. Each char appended by the inline operator+=; " " by
    /// 009CF2D0(length + 2), the length + 1, its two bytes. Last "..." (00B750A8) appended when +0x406 is set (009CF2D0
    /// (length + 4), the length + 3, the four bytes). Byte i of +0x303 goes through <see cref="Byte303"/>: for i of
    /// 0xFF and up retail reads and writes the members that follow (+0x402.., +0x414 among them).</summary>
    internal void BuildRevealText(EnbTextEffect effect, ref EnbStringClass local, ref EnbStringClass copy, int len, int shown)
    {
        ref var text = ref Style.String08;
        if (effect.Direction == 4)
        {
            copy.ConstructCopy(in text);
            int k = len - shown;
            int cut = k;
            int c = copy.GetLength();
            if (shown < c)
            {
                if (c < k + shown) cut = c - shown;
                c -= cut;
                var b = copy.Bytes;
                b.Slice(shown + cut, c - shown + 1).CopyTo(b.Slice(shown));
                copy.SetLength(c);
            }
            int m = copy.GetLength();
            local.EnsureCapacity(m + 1);
            local.SetLength(m);
            copy.Bytes.Slice(0, m + 1).CopyTo(local.Bytes);
            for (int i = k; i > 0; i--) EnbTextStyleManager.AppendChar(ref local, RandomRevealChar());
            copy.Free();
        }
        else if (effect.Direction == 3)
        {
            copy.ConstructCopy(in text);
            int k = len - shown;
            for (int i = k; i > 0; i--) EnbTextStyleManager.AppendChar(ref local, RandomRevealChar());
            if (copy.HasBuffer)
            {
                int f = copy.GetLength();
                if (f > 0)
                {
                    if (f < k) k = f;
                    var b = copy.Bytes;
                    b.Slice(k, f - k + 1).CopyTo(b);
                    copy.SetLength(f - k);
                }
                int g = copy.GetLength();
                if (g > 0)
                {
                    int h = local.GetLength();
                    local.Grow(g + h + 1);
                    local.SetLength(g + h);
                    copy.Bytes.Slice(0, g + 1).CopyTo(local.Bytes.Slice(h));
                }
            }
            copy.Free();
        }
        else
        {
            while (shown != Field414)
            {
                int d = 0x8000 / (len - Field414);
                int r = EnbCrtRand.Shared.Next() / d;
                int j = 0;
                for (int i = 0; i < len; i++)
                {
                    if (Byte303(i) != 0) continue;
                    if (j == r)
                    {
                        Byte303(i) = 1;
                        break;
                    }
                    j++;
                }
                Field414++;
            }
            for (int i = 0; i < len; i++)
            {
                bool set = Byte303(i) != 0;
                bool textChar = effect.Intensity >= One ? set : !set;
                if (textChar)
                {
                    text.EnsureCapacity(len);
                    EnbTextStyleManager.AppendChar(ref local, text.Bytes[i]);
                }
                else if (effect.Initial > 0f)
                {
                    EnbTextStyleManager.AppendChar(ref local, RandomRevealChar());
                }
                else
                {
                    int l = local.GetLength();
                    local.Grow(l + 2);
                    local.SetLength(l + 1);
                    SpaceText.CopyTo(local.Bytes.Slice(l));
                }
            }
        }
        if (Byte406 != 0)
        {
            int length = local.GetLength();
            int total = length + 3;
            local.Grow(total + 1);
            local.SetLength(total);
            Ellipsis.CopyTo(local.Bytes.Slice(length));
        }
    }

    /// <summary>The random char of case 5: r = rand() (00A28A31) / 0x1BA; r + '0', moved past ':'..'@' (r + 0x37) and
    /// '['..'`' (r + 0x36).</summary>
    private static byte RandomRevealChar()
    {
        int r = EnbCrtRand.Shared.Next() / 0x1BA;
        int c = r + 0x30;
        if (c < 0x3A || c > 0x40)
        {
            if (c > 0x5A && c < 0x61) c = r + 0x36;
        }
        else
        {
            c = r + 0x37;
        }
        return (byte)c;
    }

    /// <summary>00AE72F8: 0x3C23D70A (0.01f).</summary>
    private static readonly float Hundredth = BitConverter.Int32BitsToSingle(0x3C23D70A);

    /// <summary>006CA0C0 cases 6 and 10 (006CB250..006CB61A), the clip wipe: +0x404 = 0; n = type 10: __ftol(FILD +0x270
    /// * speed * 0.01f (00AE72F8)), at least 1; type 6: <see cref="WipeTextWidth"/>. Then by the effect's intensity +0xC
    /// (FCOMP 0.0 00AE7244, TEST AH,0x41) and its +0x18 (1..4, any other: nothing), old = the field compared at the end
    /// (+0x4C5 = 0 when it changed): not above 0 (or unordered): 1: old +0x42C, +0x428 = 0, +0x42C = +0x2C8 - n (below
    /// 2: 1), +0x404 = 1 at 1; 2: old +0x428, +0x428 = n (at most +0x2C8), +0x42C = +0x2C8, +0x404 = 1 at +0x2C8; 3: old
    /// +0x424, +0x420 = 0, +0x424 = +0x2C4 - n (below 2: 1), +0x404 = 1 at 1; 4: old +0x420, +0x420 = n (at most
    /// +0x2C4), +0x424 = +0x2C4, +0x404 = 1 at +0x2C4. Above 0: 1: old +0x428, +0x428 = +0x2C8 - n (below 1: 0), +0x42C
    /// = +0x2C8, +0x404 = 1 at 0; 2: old +0x42C, +0x428 = 0, +0x42C = n (at most +0x2C8), +0x404 = 1 at +0x2C8; 3: old
    /// +0x420, +0x420 = +0x2C4 - n (below 2: 1), +0x424 = +0x2C4, +0x404 = 1 at 1; 4: old +0x424, +0x420 = 0, +0x424 = n
    /// (at most +0x2C4), +0x404 = 1 at +0x2C4.</summary>
    private void StepWipeEffect(EnbTextEffect effect)
    {
        Byte404 = 0;
        int n;
        if (effect.Type == 10)
        {
            float a = (float)Fields270[0] * effect.Speed;
            n = (int)EnbX87.Ftol(a * Hundredth);
            if (n < 1) n = 1;
        }
        else
        {
            n = WipeTextWidth(effect);
        }
        int old, v;
        if (!(effect.Intensity > 0f))
        {
            switch (effect.Direction)
            {
                case 1:
                    old = Field42C;
                    Field428 = 0;
                    v = Field2C8 - n;
                    if (v < 2) v = 1;
                    Field42C = v;
                    if (v == 1) Byte404 = 1;
                    if (old != v) Byte4C5 = 0;
                    return;
                case 2:
                    old = Field428;
                    if (Field2C8 <= n) n = Field2C8;
                    Field428 = n;
                    Field42C = Field2C8;
                    if (n == Field2C8) Byte404 = 1;
                    if (old != Field428) Byte4C5 = 0;
                    return;
                case 3:
                    old = Field424;
                    Field420 = 0;
                    v = Field2C4 - n;
                    if (v < 2) v = 1;
                    Field424 = v;
                    if (v == 1) Byte404 = 1;
                    if (old != Field424) Byte4C5 = 0;
                    return;
                case 4:
                    old = Field420;
                    v = Field2C4;
                    if (n < Field2C4) v = n;
                    Field420 = v;
                    Field424 = Field2C4;
                    if (Field420 == Field2C4) Byte404 = 1;
                    if (old != Field420) Byte4C5 = 0;
                    return;
                default:
                    return;
            }
        }
        switch (effect.Direction)
        {
            case 1:
                old = Field428;
                v = Field2C8 - n;
                if (v < 1) v = 0;
                Field428 = v;
                Field42C = Field2C8;
                if (v == 0) Byte404 = 1;
                if (old != Field428) Byte4C5 = 0;
                break;
            case 2:
                old = Field42C;
                Field428 = 0;
                v = Field2C8;
                if (n < v) v = n;
                Field42C = v;
                if (v == Field2C8) Byte404 = 1;
                if (old != v) Byte4C5 = 0;
                break;
            case 3:
                old = Field420;
                v = Field2C4 - n;
                if (v < 2) v = 1;
                Field420 = v;
                Field424 = Field2C4;
                if (Field420 == 1) Byte404 = 1;
                if (old != Field420) Byte4C5 = 0;
                break;
            case 4:
                old = Field424;
                Field420 = 0;
                v = Field2C4;
                if (n < Field2C4) v = n;
                Field424 = v;
                if (v == Field2C4) Byte404 = 1;
                if (old != Field424) Byte4C5 = 0;
                break;
        }
    }

    /// <summary>The width of case 6: len = the text +0xFC's length (cached, else counted and cached); m = __ftol(FILD
    /// +0x270 * speed) / 200; shown = m, or len when m is above it; EnsureCapacity(len) on the text (009CF3D0); a local
    /// StringClass (the slot set to the empty string, no constructor) = the text's bytes (strlen above 0 -&gt;
    /// 009CF040(strlen + 1, 0); the inline C string copy); k = len - shown; +0x18 4: with shown below the local's length
    /// c, k bytes (fewer when it ends sooner) taken out at shown (memmove) and the length set; else a local that is not
    /// the empty string with a length above 0 loses its first k bytes (at most its length; memmove, the length set).
    /// EnsureCapacity of its length, w = the font's vt+8 (the width), the local freed (009CF4B0); returns w, at least 1.
    ///</summary>
    private int WipeTextWidth(EnbTextEffect effect)
    {
        ref var text = ref Style.String08;
        int len = text.GetLength();
        int m = (int)EnbX87.Ftol((float)Fields270[0] * effect.Speed) / 200;
        int shown = len;
        if (m <= len) shown = m;
        text.EnsureCapacity(len);
        EnbStringClass local = default;
        local.ConstructCString(text.Bytes);
        int k = len - shown;
        if (effect.Direction == 4)
        {
            int c = local.GetLength();
            if (shown < c)
            {
                if (c < shown + k) k = c - shown;
                var b = local.Bytes;
                b.Slice(shown + k, c - shown - k + 1).CopyTo(b.Slice(shown));
                local.SetLength(c - k);
            }
        }
        else if (local.HasBuffer)
        {
            int f = local.GetLength();
            if (f > 0)
            {
                if (f < k) k = f;
                f -= k;
                var b = local.Bytes;
                b.Slice(k, f + 1).CopyTo(b);
                local.SetLength(f);
            }
        }
        local.EnsureCapacity(local.GetLength());
        int w = Font!.TextWidth(local.Bytes);
        int n = 1;
        if (w >= 1) n = w;
        local.Free();
        return n;
    }

    /// <summary>00AFEB78: 0x3CA3D70A (0.02f).</summary>
    private static readonly float MoveScale = BitConverter.Int32BitsToSingle(0x3CA3D70A);
    /// <summary>00AFEB70: 0x3B03126F (0.002f).</summary>
    private static readonly float ScaleRampScale = BitConverter.Int32BitsToSingle(0x3B03126F);
    /// <summary>00AFEB74: 0x3FF33333 (1.9f).</summary>
    private static readonly float BoneRunScale = BitConverter.Int32BitsToSingle(0x3FF33333);

    /// <summary>The x87 step toward a target of 006CA0C0 cases 4 / 8 / 9 (FCOM, TEST AH,0x41 / 0x1): above the target
    /// -&gt; minus the step, the target when it is above the result; below (or unordered) -&gt; plus the step, the target
    /// when it is not at or above the result (unordered too); equal -&gt; the value as loaded.</summary>
    private static float StepToward(float current, float target, float step)
    {
        if (current > target)
        {
            float v = current - step;
            return target > v ? Fld(target) : v;
        }
        if (!(current >= target))
        {
            float v = current + step;
            return !(target >= v) ? Fld(target) : v;
        }
        return Fld(current);
    }

    /// <summary>006CA0C0 case 7 (006CAD5B): x = (FILD dt * speed) * 0.02f (00AFEB78), stored as a float; by
    /// the effect's +0x18 (jump table 006CC50C; others nothing): 1: +0x460 above 0 -&gt; v = x + +0x480, +0x480 = v, or
    /// +0x454 when +0x454 is below v (FCOMP, TEST AH,0x1; unordered too); else +0x480 = x / +0x4E0 + +0x480; +0x4C5 = 0.
    /// 2: +0x480 = +0x480 - x / +0x4E0, +0x4C5 = 0. 3: with an owner +0x248: its vt+0x70 Get_Sub_Object_By_Name(+0x104)
    /// (held, 00412797); found and the style's +0x60 (+0x154) equal to 0.0 (or unordered): i = __ftol(its box vt+0xF4
    /// extent x * 1.9f (00AFEB74)), (w, h) = <see cref="ClipSize"/>; w above FILD i -&gt; d = x / +0x4DC, +0x47C = +0x47C
    /// - d, +0x4C5 = 0, +0x458 = d + +0x458, and when that is above w: +0x47C = (w + FILD i) + +0x47C, +0x458 = FILD -i.
    /// Else d the same, +0x47C -= d, +0x4C5 = 0, and with +0x60 above 0: +0x458 = d + +0x458, s = +0x60 * 640.0f
    /// (00AEF780); +0x458 above s -&gt; +0x47C = s + +0x47C, +0x458 = +0x458 - s. The object released (+4 down, slot 0 at
    /// 0). 4: +0x47C = x / +0x4DC + +0x47C, +0x4C5 = 0.</summary>
    private void StepMoveEffect(EnbTextEffect effect, int dt)
    {
        float x = (float)dt * effect.Speed;
        x = x * MoveScale;
        switch (effect.Direction)
        {
            case 1:
                if (Field460 > 0)
                {
                    float v = x + Position47C.Y;
                    float limit = Field454;
                    Position47C.Y = limit >= v ? v : Fld(limit);
                }
                else
                {
                    Position47C.Y = x / Field4E0 + Position47C.Y;
                }
                Byte4C5 = 0;
                break;
            case 2:
                Position47C.Y = Position47C.Y - x / Field4E0;
                Byte4C5 = 0;
                break;
            case 3:
            {
                if (Owner == null) break;
                var sub = Owner.GetSubObjectByName(BoneName());
                if (sub != null && EqualOrUnordered(Style.F60, 0f))
                {
                    ref readonly var box = ref sub.GetBoundingBox();
                    int i = (int)EnbX87.Ftol(box.Extent.X * BoneRunScale);
                    ClipSize(out float w, out _);
                    float fi = (float)i;
                    if (w > fi)
                    {
                        float d = x / Field4DC;
                        Position47C.X = Position47C.X - d;
                        Byte4C5 = 0;
                        Field458 = d + Field458;
                        if (Field458 > w)
                        {
                            Position47C.X = (w + fi) + Position47C.X;
                            Field458 = (float)(-i);
                        }
                    }
                }
                else
                {
                    float d = x / Field4DC;
                    Position47C.X = Position47C.X - d;
                    Byte4C5 = 0;
                    if (Style.F60 > 0f)
                    {
                        Field458 = d + Field458;
                        float s = Style.F60 * Width640;
                        if (Field458 > s)
                        {
                            Position47C.X = s + Position47C.X;
                            Field458 = Field458 - s;
                        }
                    }
                }
                sub?.ReleaseRef();
                break;
            }
            case 4:
                Position47C.X = x / Field4DC + Position47C.X;
                Byte4C5 = 0;
                break;
        }
    }

    /// <summary>006D5B10(out w, out h) (thiscall, RET 8): w = FILD(+0x424 - +0x420) * (640.0f (00AEF780) / FILD
    /// +0x2B4); h = FILD(+0x42C - +0x428) * (480.0f (00AEF778) / FILD +0x2B8): the clip box in 640x480
    /// units.</summary>
    internal void ClipSize(out float w, out float h)
    {
        float a = Width640 / (float)DisplayWidth;
        w = (float)(Field424 - Field420) * a;
        float b = Height480 / (float)DisplayHeight;
        h = (float)(Field42C - Field428) * b;
    }

    /// <summary>006CA0C0 case 8 (006CAFCB): +0x4C5 = 0; x = (FILD dt * speed) * 0.02f; the translation: +0x302 clear -&gt;
    /// 00941E60 (Validate_Transform, +0x28 / +0x38), set -&gt; +0x464 / +0x468; the goal gx = the style's +0x3C * 640.0f -
    /// tx, gy = its +0x40 * 480.0f - ty. +0x47C equal to gx and +0x480 equal to gy (C3, unordered too) -&gt; +0x404 = 1
    /// and done. Else +0x47C steps toward gx by x / +0x4DC and +0x480 toward gy by x / +0x4E0 (<see cref="StepToward"/>),
    /// +0x404 = 0.</summary>
    private void StepHomeEffect(EnbTextEffect effect, int dt)
    {
        Byte4C5 = 0;
        float x = (float)dt * effect.Speed;
        x = x * MoveScale;
        float tx, ty;
        if (Byte302 == 0)
        {
            ValidateTransform();
            tx = Fld(Transform.M14);
            ty = Fld(Transform.M24);
        }
        else
        {
            tx = Field464;
            ty = Field468;
        }
        float gx = Style.F3C * Width640 - tx;
        float gy = Style.F40 * Height480 - ty;
        if (EqualOrUnordered(Position47C.X, gx) && EqualOrUnordered(Position47C.Y, gy))
        {
            Byte404 = 1;
            return;
        }
        Position47C.X = StepToward(Position47C.X, gx, x / Field4DC);
        Position47C.Y = StepToward(Position47C.Y, gy, x / Field4E0);
        Byte404 = 0;
    }

    /// <summary>006CA0C0 case 9 (006CB12A): r = speed * 0.002f (00AFEB70); the effect's +8 below 0.0 (or unordered):
    /// +0x2F4 steps toward the intensity +0xC by FILD dt * r (<see cref="StepToward"/>); else: +8 below the intensity
    /// (or unordered) -&gt; v = r * FILD +0x288 + +8, +0x2F4 = v, or the intensity when it is not at or above v; +8
    /// above it -&gt; v = +8 - r * FILD +0x288, +0x2F4 = v, or the intensity when it is above v; equal: left; then
    /// +0x288 += dt. +0x404 = 1 when +0x2F4 equals the intensity (C3, unordered too); +0x264 = 2; +0x4C5 = 0.</summary>
    private void StepScaleRampEffect(EnbTextEffect effect, int dt)
    {
        float r = effect.Speed * ScaleRampScale;
        if (!(effect.Initial >= 0f))
        {
            float step = (float)dt * r;
            Field2F4 = StepToward(Field2F4, effect.Intensity, step);
        }
        else
        {
            if (!(effect.Initial >= effect.Intensity))
            {
                float v = r * (float)Fields270[6] + effect.Initial;
                float t = effect.Intensity;
                Field2F4 = !(t >= v) ? Fld(t) : v;
            }
            else if (effect.Initial > effect.Intensity)
            {
                float v = effect.Initial - r * (float)Fields270[6];
                float t = effect.Intensity;
                Field2F4 = t > v ? Fld(t) : v;
            }
            Fields270[6] += dt;
        }
        if (EqualOrUnordered(Field2F4, effect.Intensity)) Byte404 = 1;
        Fields254[4] = 2;
        Byte4C5 = 0;
    }

    /// <summary>006CA0C0 case 0xD (006CC0B0..006CC4A0), the cycle end: n = __ftol(the effect's +0x14 * 1000.0f (00AE73B4));
    /// due = +0x270 not below n and n not below 0; wrap = n below 0 and +0x404 set; neither -&gt; nothing. sum = +0x2A0 +
    /// dt; FILD(+0x45C - +0x460) * (the style's +0x54 * 1000.0f) (FMULP) not above FILD sum (FCOMPP, TEST AH,0x41:
    /// unordered counts) or the style's +0x5C not below 0.0 (TEST AH,0x1) -&gt; the reset; else +0x2A0 = sum. The reset:
    /// 006D5D40 (<see cref="PlaceText"/>); +0x278 / +0x27C / +0x280 / +0x284 / +0x298 / +0x29C / +0x2A0 = 0. wrap: +0x270 =
    /// +0x274 = 0; +0x440 2 -&gt; by +0x450: 0 -&gt; +0x440 = 0, 1 -&gt; vt+0x184 Set_Hidden(1), 2 -&gt; vt+0x38 (the
    /// remove 00942160), else nothing; +0x440 not 2 -&gt; (+0x440 + 1) % 3 (IDIV); then with +0x405: the text +0xFC =
    /// +0x2F0 (EnsureCapacity(length + 1), the length, length + 1 bytes), a local copy of it (the slot set to the empty
    /// string, 009CF040(length + 1, 0) for a length above 0, then the same copy), "..." (00B750A8) appended with +0x406,
    /// EnsureCapacity of its length, the font's +0xD28 = +0xD2C, +0x4C4 = 006D8DC0 (&amp;+0x2D0, &amp;+0x24C, local, 0),
    /// +0x2C4 = +0x424 = the font's vt+8, +0x2C8 = +0x42C = its vt+0x10, the local freed. Not wrap: +0x2F8 = -1.0f, +0x270
    /// -= n, +0x274 -= n, +0x440 += 1. Then +0x420 = 0, +0x424 = +0x2C4, +0x428 = 0, +0x404 = 0, +0x42C = +0x2C8, +0x414 =
    /// 0, +0x303.. cleared (0xFF bytes), +0x254..+0x268 = 0. The local is a frame slot.</summary>
    private void StepCycleEffect(EnbTextEffect effect, int dt)
    {
        int t = Fields270[0];
        int n = (int)EnbX87.Ftol(effect.Time * Thousand);
        bool due = !(t < n) && !(n < 0);
        bool wrap = n < 0 && Byte404 != 0;
        if (!due && !wrap) return;
        int sum = Fields270[12] + dt;
        float limit = Style.F54 * Thousand;
        limit = (float)(Field45C - Field460) * limit;
        if ((double)limit > sum && !(Style.F5C >= 0f))
        {
            Fields270[12] = sum;
            return;
        }
        PlaceText();
        Fields270[3] = 0;
        Fields270[4] = 0;
        Fields270[2] = 0;
        Fields270[5] = 0;
        Fields270[10] = 0;
        Fields270[11] = 0;
        Fields270[12] = 0;
        if (wrap)
        {
            Fields270[0] = 0;
            Fields270[1] = 0;
            if (Field440 == 2)
            {
                switch (Field450)
                {
                    case 0:
                        Field440 = 0;
                        break;
                    case 1:
                        SetHidden(true);
                        break;
                    case 2:
                        RemoveFromScene();
                        break;
                }
            }
            else
            {
                Field440 = (Field440 + 1) % 3;
            }
            if (Byte405 != 0) RebuildCycleText();
        }
        else
        {
            Field2F8 = -1f;
            Fields270[0] -= n;
            Fields270[1] -= n;
            Field440++;
        }
        Field420 = 0;
        Field424 = Field2C4;
        Field428 = 0;
        Byte404 = 0;
        Field42C = Field2C8;
        Field414 = 0;
        Bytes303.Clear();
        Fields254.Clear();
    }

    /// <summary>Case 0xD's text rebuild with +0x405 (006CC1F0..006CC409).</summary>
    private void RebuildCycleText()
    {
        ref var text = ref Style.String08;
        text.Assign(String2F0);
        EnbStringClass local = default;
        local.ConstructCopy(in text);
        if (Byte406 != 0)
        {
            int length = local.GetLength();
            int total = length + 3;
            local.Grow(total + 1);
            local.SetLength(total);
            Ellipsis.CopyTo(local.Bytes.Slice(length));
        }
        local.EnsureCapacity(local.GetLength());
        Font!.Spacing = Font.BaseSpacing;
        Byte4C4 = TextTexture.Build(Font, local.Bytes, 0) ? (byte)1 : (byte)0;
        int width = Font!.TextWidth(local.Bytes);
        Field2C4 = width;
        Field424 = width;
        int height = Font!.Height();
        Field2C8 = height;
        Field42C = height;
        local.Free();
    }

    /// <summary>The destructor 0067F230 (through 006D4C40): the string +0x2F0 freed (009CF4B0); the holders +0x2E0
    /// then +0x2D0 destroyed (006D8C50); the font +0x24C released and 0; the style's members destroyed in 0067F490's
    /// order (inline); then the element's destructor 009767F0.</summary>
    protected override void Destruct()
    {
        Unlink();
        String2F0.Free();
        CursorTexture.Destroy();
        TextTexture.Destroy();
        if (Font != null)
        {
            Font.Release();
            Font = null;
        }
        Style.Destroy();
        EnbRetailHeap.FreeMemory(_block);
        _block = null;
        base.Destruct();
    }

    /// <summary>Class_ID 0067EF00: 0x1000D.</summary>
    public override int GetClassId() => 0x1000D;

    /// <summary>Get_Name 0067EF20: "FontSys" (00B8DB5C).</summary>
    public override string? GetName() => "FontSys";

    /// <summary>006D89C0: nothing moves in the state it is in (+0x440): that has none of its first three effects, or it is none of the three.</summary>
    public bool IsStill006D89C0() => Field440 is < 0 or > 2 || (Effect(Field440 * 4) ?? Effect(Field440 * 4 + 1) ?? Effect(Field440 * 4 + 2)) is null;

    /// <summary>vt+0x1A8 = Is_Complete 0067EEE0: +0x404.</summary>
    public override bool IsComplete() => Byte404 != 0;

    /// <summary>vt+0x184 = Set_Hidden 0067EF40(hidden): +0x300 = (hidden == 0); hidden clears Bits 0x200, not hidden sets
    /// it.</summary>
    public override void SetHidden(bool hidden)
    {
        Byte300 = hidden ? (byte)0 : (byte)1;
        base.SetHidden(hidden);
    }

    /// <summary>vt+0x44 = Set_Container 006D5920(container): none -&gt; vt+0x16C(0). Else the level = the container's
    /// vt+0x168; per sub-object i below its vt+0x60 (vt+0x64(i), a reference added): one whose Class_ID is not 0x1000D
    /// and whose vt+0x168 is not 0 and below the level (or the level 0) gives the level; each released (+4 down, slot 0
    /// at 0). A level of 1 -&gt; vt+0x16C(1), another non-zero one -&gt; vt+0x16C(level - 1); then the model's Bits
    /// &amp;= ~0x10. Level 0 (and no container): the model's Bits |= 0x10. Then 00941C00 (the container
    /// +0x80).</summary>
    public override void SetContainer(EnbRenderObjClass? container)
    {
        if (container != null)
        {
            int level = container.GetStaticSortLevel();
            int n = container.GetNumSubObjects();
            for (int i = 0; i < n; i++)
            {
                var sub = container.GetSubObject(i);
                if (sub == null) continue;
                int l;
                if (sub.GetClassId() != 0x1000D && (l = sub.GetStaticSortLevel()) != 0 && (l < level || level == 0))
                    level = l;
                sub.ReleaseRef();
            }
            if (level != 0)
            {
                SetStaticSortLevel(level == 1 ? 1 : level - 1);
                Model!.Bits &= ~(EnbMeshModelBits)0x10;
                base.SetContainer(container);
                return;
            }
        }
        else
        {
            SetStaticSortLevel(0);
        }
        Model!.Bits |= (EnbMeshModelBits)0x10;
        base.SetContainer(container);
    }

    /// <summary>vt+0x50 = Set_Transform 006D87F0(m): TransformSetMatrix3x4 00941C20; +0x4E5 = 1; the translation (m
    /// +0xC / +0x1C / +0x2C) compared with +0x4D0 / +0x4D4 / +0x4D8 (FCOMP, TEST AH,0x40: equal or unordered counts
    /// as the same); any one different -&gt; the three stored (each through FLD / FSTP) and +0x4C5 = 0.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(in m);
        Byte4E5 = 1;
        float x = Fld(m.M14), y = Fld(m.M24), z = Fld(m.M34);
        if (!Same(x, Field4D0) || !Same(Field4D4, y) || !Same(Field4D8, z))
        {
            Field4D4 = Fld(m.M24);
            Field4D0 = Fld(m.M14);
            Field4D8 = Fld(m.M34);
            Byte4C5 = 0;
        }
    }

    /// <summary>FCOMP then TEST AH,0x40: C3 set (equal, or unordered).</summary>
    private static bool Same(float a, float b) => a == b || float.IsNaN(a) || float.IsNaN(b);

    /// <summary>vt+0x54 = Set_Position 006D88C0(p): 00941CF0; +0x4E5 = 1; +0x4C5 = 0.</summary>
    public override void SetPosition(Vector3 p)
    {
        base.SetPosition(p);
        Byte4E5 = 1;
        Byte4C5 = 0;
    }

    /// <summary>vt+0xF8 = 006D5B90(out sphere): the object box (vt+0xFC) into a local; the centre x through FLD / FSTP,
    /// y and z as dwords; the radius = the box extent x when it is above the extent y (FCOMP, TEST AH,0x41), else
    /// (below, equal or unordered) the extent y.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        var box = default(EnbAABoxClass);
        GetObjectBox(ref box);
        sphere.Center.X = Fld(box.Center.X);
        sphere.Center.Y = box.Center.Y;
        sphere.Center.Z = box.Center.Z;
        sphere.Radius = box.Extent.X > box.Extent.Y ? box.Extent.X : box.Extent.Y;
    }

    /// <summary>vt+0xFC = 006D5C10(out box): w = (FILD(+0x424 - +0x420) * (640.0f / FILD(+0x2B4))) * 0.5f (00AEF780
    /// FDIVR, FMULP, 00AE7930); h = (FILD(+0x42C - +0x428) * (480.0f / FILD(+0x2B8))) * 0.5f, stored. The centre x =
    /// w with style +0x30 = 3, -w (FCHS) with 4, else 0; the centre y = -h with style +0x2C = 1, h with 2, else 0;
    /// the centre z 0; the extent (w, h, 0).</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        float w = (float)(Field424 - Field420) * (Width640 / (float)DisplayWidth) * 0.5f;
        float h = (float)(Field42C - Field428) * (Height480 / (float)DisplayHeight) * 0.5f;
        box.Center.X = Style.Dword30 == 3 ? w : Style.Dword30 == 4 ? -w : 0f;
        box.Center.Y = Style.Dword2C == 1 ? -h : Style.Dword2C == 2 ? h : 0f;
        box.Center.Z = 0f;
        box.Extent.X = w;
        box.Extent.Y = h;
        box.Extent.Z = 0f;
    }

    /// <summary>Render 006D8270(rinfo) (vt+0x24 of 00AFECB4; thiscall, RET 4), in the asm order: +0x4C4 = 0; nothing more with +0x440 above 2. The SortLevel assert
    /// (ReportAssertionFailure 0040AA51, "SortLevel == SORT_LEVEL_NONE || !Model->Get_Flag(MeshGeometryClass::SORT)" 00B927D0, "...fontsys.cpp" 00B92828, line 0x392)
    /// when the static sort level +0xF0 is set and the model's Bits hold 0x10 (it reports and goes on). With static-sort admission (00BFAE50) and a level (MOVSX):
    /// 00919000 and return. Else the translation (00941E60: Validate_Transform, +0x28 / +0x38 / +0x48 each through FLD / FSTP) kept; the glyph build 006D64C0(this,
    /// 1); with +0xDC set, Is_Not_Hidden_At_All (vt+0x174) and +0x26C not above +0x270: x = +0x28 and y = +0x38, each times +0x4DC / +0x4E0 when that is above 1.0f
    /// (00AE7240, FCOMP / TEST AH,0x41: below, equal and unordered skip); sx = 640.0f (00AEF780) / FILD +0x2B4, sy = 480.0f (00AEF778) / FILD +0x2B8; X =
    /// (float)(floor(x / sx) + 0.5) * sx, Y = (floor(y / sy) + 0.5) * sy (the CRT floor 00A26D75, FADD of the double 00AE8728; X's sum is stored as a float, Y's
    /// stays on the stack, both rounded to 24 bits by the precision control), each divided again by +0x4DC / +0x4E0 when above 1.0f; the world cache 00BFFE4C = the
    /// transform's rows into columns (each entry through one FLD / FSTP), column 4 (0, 0, 0), row 4 (X, Y, 0.001f (0x3A83126F), 1.0f), dirty = (dirty &amp; ~0x40000)
    /// | 1; the model's Render 00975480. Last the kept translation written back to +0x28 / +0x38 / +0x48 (MOVs).</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        Byte4C4 = 0;
        if (Field440 > 2) return;
        if (StaticSortLevel != 0 && (Model!.Bits & (EnbMeshModelBits)0x10) != 0)
            EnbRetailReport.ReportAssertionFailure(0x00B927D0, 0x00B92828, 0x392);
        if (EnbWW3D.StaticSortAdmissionEnabled && StaticSortLevel != 0)
        {
            EnbWW3D.StaticSortList!.Add(this, (uint)(int)StaticSortLevel);
            return;
        }
        ValidateTransform();
        float tx = Fld(Transform.M14), ty = Fld(Transform.M24), tz = Fld(Transform.M34);
        BuildGlyphs(1);
        if (NumPolys != 0 && IsNotHiddenAtAll() && Fields270[0] >= Field26C)
        {
            ref readonly var t = ref Transform;
            float x = t.M14;
            float y = t.M24;
            if (Field4DC > One) x *= Field4DC;
            if (Field4E0 > One) y *= Field4E0;
            float sx = Width640 / (float)DisplayWidth;
            float sy = Height480 / (float)DisplayHeight;
            float a = x / sx;
            float b = y / sy;
            float ra = (float)(EnbX87.CrtFloor(a) + 0.5);
            float rb = (float)(EnbX87.CrtFloor(b) + 0.5);
            float wx = ra * sx;
            float wy = rb * sy;
            if (Field4DC > One) wx /= Field4DC;
            if (Field4E0 > One) wy /= Field4E0;
            var world = new Matrix4x4(
                Fld(t.M11), Fld(t.M21), Fld(t.M31), 0f,
                Fld(t.M12), Fld(t.M22), Fld(t.M32), 0f,
                Fld(t.M13), Fld(t.M23), Fld(t.M33), 0f,
                wx, wy, WorldZ, 1f);
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            dx8.SetWorldTransform(world);
            Model!.Render(dx8);
        }
        Transform.M14 = tx;
        Transform.M24 = ty;
        Transform.M34 = tz;
    }

    /// <summary>006D8270's row 4 depth: 0x3A83126F (0.001f).</summary>
    private static readonly float WorldZ = BitConverter.Int32BitsToSingle(0x3A83126F);

    /// <summary>006D5170 (thiscall, RET 4), in its write order: +0x4DC = +0x4E0 = 1.0f; +0x248 = owner; the bytes +0x300 =
    /// 1, +0x301 / +0x402 / +0x302 / +0x404 / +0x405 / +0x406 / +0x408 = 0, +0x4E5 = 1; +0x440 / +0x40C / +0x450 = 0,
    /// +0x250 = 2, +0x410 / +0x444 = 0; +0x2F4 = 1.0f, +0x2F8 = -1.0f, +0x2FC = 1.0f; +0x448, +0x454..+0x460, +0x418 /
    /// +0x41C / +0x420 / +0x428 = 0, +0x424 = +0x42C = 1000; +0x490 / +0x48C / +0x488 = 0, +0x4C5 = 0, +0x4C8 = +0x4CC =
    /// -1, +0x4D0..+0x4D8 = 0, +0x484 = 0; +0x47C = style +0x34 * 640.0f (00AEF780), +0x480 = style +0x38 * 480.0f
    /// (00AEF778) (each FLD, FMUL, FSTP); +0x470..+0x478 = +0x47C..+0x484; +0x430 = -320, +0x438 = 240, +0x434 = 320,
    /// +0x43C = -240, +0x4C5 = 0; GetDisplayModeInfo 009178F0 into +0x2B4..+0x2C0; +0x2C4 = +0x2C8 = 0, +0x2CC = 1.0f;
    /// +0x26C..+0x2B0 and +0x254..+0x268 = 0. Per i 0..3, per array +0x8C, +0x9C, +0xAC, +0xBC, +0xCC, +0xDC: the name's
    /// length (cached, else counted and cached), EnsureCapacity(length) (009CF3D0: the length dword 0), the effect
    /// 006C2E10(the name) into +0x1E8 + array * 0x10 + i * 4. +0x1E8 / +0x1EC / +0x1F0 all 0 -&gt; +0x440 = 1. +0x44C = 0;
    /// +0x1E0 = 006C2D00(colour name 0), +0x1E4 = 006C2D00(colour name 1), or +0x1E0 when none. With +0x1E0:
    /// +0x494..+0x49C = FILD(its +4 / +8 / +0xC) * 1/255 (00AFEB6C), +0x4A0 = 1.0f, +0x4A4..+0x4B0 = +0x494..+0x4A0,
    /// +0x4B4..+0x4BC from +0x1E4 likewise, +0x4C0 = 1.0f; without: +0x494..+0x49C = 10.0f, +0x4A0 = 1.0f, the copy,
    /// +0x4B4..+0x4BC = 0, +0x4C0 = 1.0f. +0x303..+0x401 cleared; +0x414 = 0; the font entry 006C2BF0(the style's font
    /// name +0x40C, &amp;+0x2CC); its font referenced (+8 up) when set, the old +0x24C released (+8 down, slot 0 at 0),
    /// +0x24C = the entry's font. +0x407 = the style's +0x65; set -&gt; the cursor texture 006D8DC0(&amp;+0x24C, \"_\"
    /// (00B88EB8), 0). +0x4C5 = 0, +0x4E4 = 1, +0x4E6 = 0.</summary>
    public void ResetState(EnbRenderObjClass? owner)
    {
        Field4DC = 1f;
        Field4E0 = 1f;
        Owner = owner;
        Byte300 = 1;
        Byte301 = 0;
        Byte402 = 0;
        Byte302 = 0;
        Byte404 = 0;
        Byte405 = 0;
        Byte406 = 0;
        Byte408 = 0;
        Byte4E5 = 1;
        Field440 = 0;
        FontIndex = 0;
        Field450 = 0;
        Field250 = 2;
        Field410 = 0;
        Field444 = 0;
        Field2F4 = 1f;
        Field2F8 = -1f;
        Field2FC = 1f;
        Field448 = 0;
        Field454 = 0;
        Field458 = 0;
        Field45C = 0;
        Field460 = 0;
        Field418 = 0;
        Field41C = 0;
        Field420 = 0;
        Field428 = 0;
        Field424 = 1000;
        Field42C = 1000;
        Field490 = 0;
        Field48C = 0;
        Field488 = 0;
        Byte4C5 = 0;
        Field4C8 = -1;
        Field4CC = -1;
        Field4D0 = 0;
        Field4D4 = 0;
        Field4D8 = 0;
        Position47C.Z = 0f;
        Position47C.X = Style.F34 * Width640;
        Position47C.Y = Style.F38 * Height480;
        Position470 = Position47C;
        Field430 = -320;
        Field438 = 240;
        Field434 = 320;
        Field43C = -240;
        Byte4C5 = 0;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        DisplayWidth = dx8.DisplayWidth;
        DisplayHeight = dx8.DisplayHeight;
        DisplayBitDepth = dx8.DisplayBitDepth;
        DisplayWindowed = dx8.Windowed ? (byte)1 : (byte)0;
        Field2C4 = 0;
        Field2C8 = 0;
        FontScale = 1f;
        Field26C = 0;
        Fields270.Clear();
        Fields254.Clear();
        var manager = EnbTextStyleManager.Instance!;
        for (int i = 0; i < 4; i++)
        {
            for (int k = 0; k < 6; k++)
            {
                ref var names = ref Style.Names8C;
                switch (k)
                {
                    case 1: names = ref Style.Names9C; break;
                    case 2: names = ref Style.NamesAC; break;
                    case 3: names = ref Style.NamesBC; break;
                    case 4: names = ref Style.NamesCC; break;
                    case 5: names = ref Style.NamesDC; break;
                }
                ref var name = ref names[i];
                name.EnsureCapacity(name.GetLength());
                var effect = manager.FindEffect(name.Bytes);
                if (effect is not null || _effects is not null) Effects[k * 4 + i] = effect;
            }
        }
        if (Effect(0) == null && Effect(1) == null && Effect(2) == null) Field440 = 1;
        Field44C = 0;
        Colour1E0 = manager.FindColour(Style.ColourNames[0].Bytes);
        Colour1E4 = manager.FindColour(Style.ColourNames[1].Bytes);
        if (Colour1E4 == null) Colour1E4 = Colour1E0;
        if (Colour1E0 is { } c1)
        {
            Colour494.X = c1.Red * ColourScale;
            Colour494.Y = c1.Green * ColourScale;
            Colour494.W = 1f;
            Colour494.Z = c1.Blue * ColourScale;
            Colour4A4 = Colour494;
            var c2 = Colour1E4!;
            Colour4B4.X = c2.Red * ColourScale;
            Colour4B4.Y = c2.Green * ColourScale;
            Colour4B4.W = 1f;
            Colour4B4.Z = c2.Blue * ColourScale;
        }
        else
        {
            Colour494 = new Vector4(10f, 10f, 10f, 1f);
            Colour4A4 = Colour494;
            Colour4B4 = new Vector4(0f, 0f, 0f, 1f);
        }
        Bytes303.Clear();
        Field414 = 0;
        var entry = manager.FindFont(Style.FontNames[FontIndex], out FontScale);
        entry.Font?.AddRef();
        Font?.Release();
        Font = entry.Font;
        Byte407 = Style.Byte65;
        if (Style.Byte65 != 0) CursorTexture.Build(Font, CursorText, 0);
        Byte4C5 = 0;
        Byte4E4 = 1;
        Byte4E6 = 0;
    }
}
