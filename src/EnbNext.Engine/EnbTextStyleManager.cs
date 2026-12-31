using System.Globalization;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A colour of the style manager's +0x10 map (0x10 bytes; 006BFD00's COLOR-%d sections): +0 the name (ColorID),
/// +4 / +8 / +0xC the red, green and blue as integers 0..255 (006D5170 scales each by 1/255, 00AFEB6C).</summary>
public sealed class EnbTextColour
{
    /// <summary>+0: the name (constructed, then "" assigned inline).</summary>
    public EnbStringClass Name = NewEmpty();
    /// <summary>+4 / +8 / +0xC.</summary>
    public int Red, Green, Blue;

    internal static EnbStringClass NewEmpty()
    {
        var s = new EnbStringClass();
        s.AssignCString("\0"u8);
        return s;
    }
}

/// <summary>A text effect of the style manager's +0x28 map (0x24 bytes; 006BFD00's EFFECT-%d sections): +0 the name
/// (EffectID), +4 the type (006C25A0), +8 Initial, +0xC Intensity, +0x10 Speed, +0x14 Time, +0x18 the direction
/// (006C2460), +0x1C / +0x20 the offset. The text element keeps these at +0x1E8..+0x244.</summary>
public sealed class EnbTextEffect
{
    /// <summary>+0</summary>
    public EnbStringClass Name = EnbTextColour.NewEmpty();
    /// <summary>+4</summary>
    public int Type;
    /// <summary>+8</summary>
    public float Initial;
    /// <summary>+0xC (1.0f when made; the load reads it with the default 0.0)</summary>
    public float Intensity = 1f;
    /// <summary>+0x10 (1.0f when made; the load reads it with the default 0.0)</summary>
    public float Speed = 1f;
    /// <summary>+0x14</summary>
    public float Time;
    /// <summary>+0x18</summary>
    public int Direction;
    /// <summary>+0x1C / +0x20</summary>
    public float OffsetX, OffsetY;
}

/// <summary>One 0xC-byte font entry of the style manager (+0x68, eight of them; constructor 006BE7C0 through 004012D5):
/// +0 the font (none), +4 its name (a StringClass, ""), +8 its scale (1.0f).</summary>
public sealed class EnbTextFontEntry
{
    /// <summary>+0: the font.</summary>
    public EnbInterfaceFont? Font;
    /// <summary>+4: the name.</summary>
    public EnbStringClass Name = new();
    /// <summary>+8: the scale.</summary>
    public float Scale;

    private static readonly byte[] EmptyText = "\0"u8.ToArray();

    /// <summary>006BE7C0 (fastcall): +0 = 0; the name constructed (009CF040(0, 0), byte 0 from DAT_00C1DD7C); the font
    /// released if set (it is not) and +0 = 0 again; the name = "" (inline: EnsureCapacity(1), the length 0, one byte);
    /// +8 = 1.0f.</summary>
    public EnbTextFontEntry()
    {
        Font = null;
        Font?.Release();
        Font = null;
        Name.AssignCString(EmptyText);
        Scale = 1f;
    }
}

/// <summary>One resolution set of fontsys.ini (0x138 bytes; made inline by 006BF910 for each INIT-%d section and read
/// by 006BF330): +0 / +4 ResWidth / ResHeight, +8 the std::string "WxH:", then eight of each: +0x18 FontID%d,
/// +0x38 Font%d (the font file), +0x58 Scale%d, +0x78 Spacing%d, +0x98 a dword set to 0; +0xB8 / +0xD8 / +0xF8 /
/// +0x118 copies of +0x38 / +0x58 / +0x78 / +0x98 taken at the end of each 006BF330.</summary>
public sealed class EnbFontResolutionSet
{
    /// <summary>+0 / +4</summary>
    public int Width, Height;
    /// <summary>+8: the std::string (+0xC its text, +0x10 its length).</summary>
    public string Name;
    /// <summary>+0x18</summary>
    public readonly EnbStringClass[] FontIds = Strings();
    /// <summary>+0x38</summary>
    public readonly EnbStringClass[] FontFiles = Strings();
    /// <summary>+0x58</summary>
    public readonly float[] Scales = new float[8];
    /// <summary>+0x78</summary>
    public readonly int[] Spacings = new int[8];
    /// <summary>+0x98</summary>
    public readonly int[] Field98 = new int[8];
    /// <summary>+0xB8</summary>
    public readonly EnbStringClass[] SavedFontFiles = Strings();
    /// <summary>+0xD8</summary>
    public readonly float[] SavedScales = new float[8];
    /// <summary>+0xF8</summary>
    public readonly int[] SavedSpacings = new int[8];
    /// <summary>+0x118</summary>
    public readonly int[] Saved98 = new int[8];

    // ConstructFixedStrideArray(4, 8, 004111BC): eight default StringClass constructors.
    private static EnbStringClass[] Strings()
    {
        var a = new EnbStringClass[8];
        for (int i = 0; i < 8; i++) a[i] = new EnbStringClass();
        return a;
    }

    /// <summary>006BF910's inline constructor (after AllocateMemory(0x138)): the std::string reset (empty), the three
    /// StringClass arrays constructed, +0 / +4 = 0; then per i 0..7: +0x18[i] = "", +0x38[i] = "" (0048CA70),
    /// +0x58[i] = 1.0f, +0x78[i] = 0, +0x98[i] = 0, +0xB8[i] = "", +0xD8[i] = 1.0f, +0xF8[i] = 0, +0x118[i] = 0.</summary>
    public EnbFontResolutionSet()
    {
        Name = "";
        Width = 0;
        Height = 0;
        for (int i = 0; i < 8; i++)
        {
            FontIds[i].AssignCString("\0"u8);
            FontFiles[i].AssignCString("\0"u8);
            Scales[i] = 1f;
            Spacings[i] = 0;
            Field98[i] = 0;
            SavedFontFiles[i].AssignCString("\0"u8);
            SavedScales[i] = 1f;
            SavedSpacings[i] = 0;
            Saved98[i] = 0;
        }
    }

    /// <summary>006BEEF0 (fastcall): the arrays +0xB8, +0x38 and +0x18 destroyed (00A26564 with 009CF4B0, the last entry
    /// first), then the std::string released (+0xC / +0x10 / +0x14 = 0).</summary>
    public void Destroy()
    {
        for (int i = 7; i >= 0; i--) SavedFontFiles[i].Free();
        for (int i = 7; i >= 0; i--) FontFiles[i].Free();
        for (int i = 7; i >= 0; i--) FontIds[i].Free();
        Name = "";
    }
}

/// <summary>The interface text style manager DAT_00BE67B8 (0xC8 bytes; AllocateMemory(0xC8) and the constructor
/// 006BE5C0 (thunk 00417053) in RunClient 00526DE0). +0x00..+0x0C a vector of owned resolution sets; +0x10 the colours,
/// +0x28 the effects, +0x40 the styles: three SGI hash maps of std::string keys (+8..+0x10 the buckets, +0x14 the count;
/// built with 0x64 buckets asked: 006C7280 / 006C7610 / 006C79A0; a key hashes by HashSharedStringTimesFive, the node's
/// +0x14 the value); +0x58..+0x64 the vector of std::string font names (ALL_FONTS); +0x68 the eight font entries
/// (ConstructFixedStrideArray(0xC, 8, 004012D5)). The constructor then runs the loaders in its order.</summary>
public sealed unsafe partial class EnbTextStyleManager
{
    /// <summary>DAT_00BE67B8.</summary>
    public static EnbTextStyleManager? Instance;

    /// <summary>+0x00..+0x0C: the resolution sets (pointers; 006C6FE0 inserts).</summary>
    public readonly EnbStdVector<EnbFontResolutionSet?> Resolutions = new();
    /// <summary>+0x10: the colours by name (006C2D00 / 006C65A0).</summary>
    public readonly EnbLegoHashMap<EnbTextColour> Colours = new(0x64);
    /// <summary>+0x28: the effects by name (006C2E10 / 006C68B0).</summary>
    public readonly EnbLegoHashMap<EnbTextEffect> Effects = new(0x64);
    /// <summary>+0x40: the styles by name (006C2F20 / 006C6BC0).</summary>
    public readonly EnbLegoHashMap<EnbTextStyle> Styles = new(0x64);
    /// <summary>+0x58..+0x64: the font names of fontsys.ini's ALL_FONTS (00432D50 inserts).</summary>
    public readonly EnbStdVector<string> FontNames = new();
    /// <summary>+0x68: the eight font entries.</summary>
    public readonly EnbTextFontEntry[] Fonts = MakeFonts();

    /// <summary>006BE5C0 (fastcall): the containers above, then each set of the +0 vector (empty here) destroyed (006BEEF0)
    /// and freed; 006C6150; 006BEFD0; 006BF910; 006BFD00("fontcode.ini" 00B8BE74); 006BFD00("fontart.ini" 00B8BE64);
    /// 006BF1F0; 006C2080. The ini files come through IniDocumentLoadFile's file factory (<paramref name="files"/>);
    /// the display size is GetDisplayModeInfo 009178F0's (read by 006C2080).</summary>
    public EnbTextStyleManager(IEnbFileFactory files)
    {
        var sets = Resolutions.AsSpan();
        for (int i = 0; i < sets.Length; i++)
        {
            if (sets[i] is { } set) set.Destroy();
        }
        ClearResolutions();
        ClearColoursAndEffects();
        LoadFontSystem(files);
        LoadColoursAndEffects(files, "fontcode.ini");
        LoadColoursAndEffects(files, "fontart.ini");
        ClearStyles();
        SelectFonts();
    }

    private static EnbTextFontEntry[] MakeFonts()
    {
        var a = new EnbTextFontEntry[8];
        for (int i = 0; i < 8; i++) a[i] = new EnbTextFontEntry();
        return a;
    }

    private static byte[] C(string text) => Encoding.ASCII.GetBytes(text + "\0");

    /// <summary>"STR-%d" and the like, without the 0 (sprintf into a buffer on the stack in retail).</summary>
    private static ReadOnlySpan<byte> Numbered(Span<byte> room, ReadOnlySpan<byte> name, int number)
    {
        name.CopyTo(room);
        System.Buffers.Text.Utf8Formatter.TryFormat(number, room[name.Length..], out int digits);
        return room[..(name.Length + digits)];
    }

    /// <summary>006C6150 (fastcall): end = begin (the sets are not destroyed).</summary>
    public void ClearResolutions() => Resolutions.Erase(0, Resolutions.Count);

    /// <summary>006BEFD0 (fastcall): each colour (bucket order, each chain from its head) has its name freed (009CF4B0)
    /// and is freed, then the nodes freed (006C88D0, the keys 006C63A0); the same for the effects, the nodes freed
    /// inline (006C63F0); both counts 0.</summary>
    public void ClearColoursAndEffects()
    {
        Colours.Clear(c => c.Name.Free());
        Effects.Clear(e => e.Name.Free());
    }

    /// <summary>006BF1F0 (fastcall): each style destroyed (0067F490) and freed, then the nodes freed (006C6440); the
    /// count 0.</summary>
    public void ClearStyles() => Styles.Clear(s => s.Destroy());

    /// <summary>006BF910 (fastcall): a StringClass constructed (unused) and an ini document loaded from "fontsys.ini"
    /// (00B922F0). For i = 0, 1, ...: IniGetString("ALL_FONTS" 00B922E4, "%d" of i, "", 0x40 bytes); 0 -&gt; stop, else
    /// the text appended to +0x58 as a std::string (00432D50). Then for i = 0, 1, ... while fewer than ten sections in a
    /// row are missing: "INIT-%d" (00B922D8) found and linked -&gt; a new resolution set (0x138) read by 006BF330 and
    /// appended to the +0 vector (006C6FE0), the count of misses back to 10; else one more miss.</summary>
    public void LoadFontSystem(IEnbFileFactory files)
    {
        var unused = new EnbStringClass();
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "fontsys.ini");
        Span<byte> value = stackalloc byte[0x40], room = stackalloc byte[0x20];
        for (int i = 0; ; i++)
        {
            if (ini.GetString("ALL_FONTS\0"u8, Numbered(room, default, i), "\0"u8, value) == 0) break;
            FontNames.Insert(FontNames.Count, 1, Encoding.Latin1.GetString(value[..EnbIniClass.StrLen(value)]));
        }
        int misses = 10;
        for (int i = 0; misses > 0; i++)
        {
            var section = Numbered(room, "INIT-"u8, i);
            if (ini.FindSection(section) is null)
            {
                misses--;
                continue;
            }
            var set = new EnbFontResolutionSet();
            ReadResolutionSet(ini, section, set);
            Resolutions.Insert(Resolutions.Count, 1, set);
            misses = 10;
        }
        unused.Free();
    }

    /// <summary>006BF330(ini, section, set) (thiscall, RET 0xC): for i = 0, 1, ... while fewer than ten keys in a row are
    /// missing: "Template%d" (00B922C8) present -&gt; its text into a StringClass (009CB020, default ""), EnsureCapacity of
    /// its length, this read again for that section (recursion), the count of misses back to 10. Then ResWidth /
    /// ResHeight (ConfigGetInteger, 0) into +0 / +4 and the std::string = itoa(width) "x" itoa(height) ":". Per i 0..7,
    /// each only when its key is present: Font%d -&gt; +0x38[i], FontID%d -&gt; +0x18[i] (009CB020, ""), Scale%d -&gt;
    /// +0x58[i] (009CA770, 0.0), Spacing%d -&gt; +0x78[i] (ConfigGetInteger, 0); then +0x98[i] = 0, +0xB8[i] = +0x38[i]
    /// (the length counted and cached, EnsureCapacity(length + 1), the length set, length + 1 bytes), +0xD8[i] = +0x58[i],
    /// +0xF8[i] = +0x78[i], +0x118[i] = +0x98[i].</summary>
    public static void ReadResolutionSet(EnbIniClass ini, ReadOnlySpan<byte> section, EnbFontResolutionSet set)
    {
        Span<byte> room = stackalloc byte[0x20];
        int misses = 10;
        for (int i = 0; misses > 0; i++)
        {
            var key = Numbered(room, "Template"u8, i);
            if (ini.FindEntry(section, key) is null)
            {
                misses--;
                continue;
            }
            var template = new EnbStringClass();
            ini.GetStringClass(ref template, section, key, "\0"u8);
            template.EnsureCapacity(template.GetLength());
            ReadResolutionSet(ini, template.Bytes, set);
            misses = 10;
            template.Free();
        }
        set.Width = ini.GetInt(section, "ResWidth\0"u8, 0);
        set.Height = ini.GetInt(section, "ResHeight\0"u8, 0);
        set.Name = set.Width.ToString(CultureInfo.InvariantCulture) + "x" + set.Height.ToString(CultureInfo.InvariantCulture) + ":";
        for (int i = 0; i < 8; i++)
        {
            var key = Numbered(room, "Font"u8, i);
            if (ini.FindEntry(section, key) is not null) ini.GetStringClass(ref set.FontFiles[i], section, key, "\0"u8);
            key = Numbered(room, "FontID"u8, i);
            if (ini.FindEntry(section, key) is not null) ini.GetStringClass(ref set.FontIds[i], section, key, "\0"u8);
            key = Numbered(room, "Scale"u8, i);
            if (ini.FindEntry(section, key) is not null) set.Scales[i] = ini.GetFloat(section, key, 0f);
            key = Numbered(room, "Spacing"u8, i);
            if (ini.FindEntry(section, key) is not null) set.Spacings[i] = ini.GetInt(section, key, 0);
            set.Field98[i] = 0;
            set.SavedFontFiles[i].Assign(set.FontFiles[i]);
            set.SavedScales[i] = set.Scales[i];
            set.SavedSpacings[i] = set.Spacings[i];
            set.Saved98[i] = set.Field98[i];
        }
    }

    /// <summary>006BFD00(name) (thiscall): a StringClass constructed and an ini document loaded from the file. For i =
    /// 0, 1, ... while fewer than ten sections in a row are missing: "COLOR-%d" (00B923A0) found and linked -&gt; a new
    /// colour (name "", 0, 0, 0); ColorID (009CB020, "") into its name; RGB (009CBC00, default 0, 0, 0) into +4..+0xC;
    /// the name not found by 006C2D00 -&gt; put in the +0x10 map (006C87A0), else ReportAssertionFailure(fontdatabase.cpp
    /// 00B9235C, 0x38D) (the colour stays allocated); the misses back to 10. Then "EFFECT-%d" (00B92350) the same way: a
    /// new effect (name "", 0, 0, 1.0f, 1.0f, 0, 0, 0, 0); EffectID into its name; Intensity +0xC, Speed +0x10, Time
    /// +0x14, Initial +8 (009CA770, each 0.0); Offset (009CBF60, default 0, 0) into +0x1C / +0x20; EffectType and
    /// Direction into the function's StringClass (009CB020, "") and through 006C25A0 / 006C2460 into +4 / +0x18; the name
    /// not found by 006C2E10 -&gt; the +0x28 map (006C8950), else ReportAssertionFailure(.., 0x37F).</summary>
    public void LoadColoursAndEffects(IEnbFileFactory files, string name)
    {
        var text = new EnbStringClass();
        using var ini = new EnbIniClass();
        ini.LoadFile(files, name);
        Span<byte> room = stackalloc byte[0x20];
        int misses = 10;
        for (int i = 0; misses > 0; i++)
        {
            var section = Numbered(room, "COLOR-"u8, i);
            if (ini.FindSection(section) is null)
            {
                misses--;
                continue;
            }
            var colour = new EnbTextColour();
            ini.GetStringClass(ref colour.Name, section, "ColorID\0"u8, "\0"u8);
            var rgb = ini.GetInt3(section, "RGB\0"u8, 0, 0, 0);
            colour.Red = rgb.X;
            colour.Green = rgb.Y;
            colour.Blue = rgb.Z;
            if (FindColour(colour.Name.Bytes) is null)
                Colours.GetOrAdd(Key(colour.Name.Bytes), () => colour);
            else
                EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00B9235C, 0x38D);
            misses = 10;
        }
        misses = 10;
        for (int i = 0; misses > 0; i++)
        {
            var section = Numbered(room, "EFFECT-"u8, i);
            if (ini.FindSection(section) is null)
            {
                misses--;
                continue;
            }
            var effect = new EnbTextEffect();
            ini.GetStringClass(ref effect.Name, section, "EffectID\0"u8, "\0"u8);
            effect.Intensity = ini.GetFloat(section, "Intensity\0"u8, 0f);
            effect.Speed = ini.GetFloat(section, "Speed\0"u8, 0f);
            effect.Time = ini.GetFloat(section, "Time\0"u8, 0f);
            effect.Initial = ini.GetFloat(section, "Initial\0"u8, 0f);
            var offset = ini.GetVector2(section, "Offset\0"u8, new System.Numerics.Vector2(0f, 0f));
            effect.OffsetX = offset.X;
            effect.OffsetY = offset.Y;
            ini.GetStringClass(ref text, section, "EffectType\0"u8, "\0"u8);
            effect.Type = EffectType(ref text);
            ini.GetStringClass(ref text, section, "Direction\0"u8, "\0"u8);
            effect.Direction = EffectDirection(ref text);
            if (FindEffect(effect.Name.Bytes) is null)
                Effects.GetOrAdd(Key(effect.Name.Bytes), () => effect);
            else
                EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00B9235C, 0x37F);
            misses = 10;
        }
        text.Free();
    }

    private static readonly byte[][] EffectTypeNames =
    [
        C("PULSE"), C("BLINK"), C("ROTATE"), C("FADE"), C("LETTER"), C("RANDLETTER"), C("SCROLL"), C("MOVE"), C("SCALE"),
        C("WIPE"), C("GLOW"), C("DROP"), C("STAY"), C("SHAKE"), C("TOGGLE"), C("REVERT"), C("SCROLL_REVERT"), C("CYCLE"),
        C("SWITCH"), C("STRETCH"),
    ];
    private static readonly int[] EffectTypeValues = [1, 2, 3, 4, 6, 5, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20];

    /// <summary>006C25A0(text) (cdecl): its length (cached, else counted and cached), EnsureCapacity of it, then the text
    /// compared (CompareStringsCaseInsensitive) in this order: PULSE 1, BLINK 2, ROTATE 3, FADE 4, LETTER 6, RANDLETTER
    /// 5, SCROLL 7, MOVE 8, SCALE 9, WIPE 10, GLOW 11, DROP 12, STAY 13, SHAKE 14, TOGGLE 15, REVERT 16, SCROLL_REVERT
    /// 17, CYCLE 18, SWITCH 19, STRETCH 20; none 0.</summary>
    public static int EffectType(ref EnbStringClass text)
    {
        text.EnsureCapacity(text.GetLength());
        for (int i = 0; i < EffectTypeNames.Length; i++)
            if (EnbIniClass.Stricmp(text.Bytes, EffectTypeNames[i])) return EffectTypeValues[i];
        return 0;
    }

    private static readonly byte[][] DirectionNames = [C("UP"), C("DOWN"), C("LEFT"), C("RIGHT"), C("TOP"), C("BOTTOM"), C("RANDOM")];
    private static readonly int[] DirectionValues = [1, 2, 3, 4, 1, 2, 5];

    /// <summary>006C2460(text) (cdecl): as 006C25A0 with UP 1, DOWN 2, LEFT 3, RIGHT 4, TOP 1, BOTTOM 2, RANDOM 5; none
    /// 0.</summary>
    public static int EffectDirection(ref EnbStringClass text)
    {
        text.EnsureCapacity(text.GetLength());
        for (int i = 0; i < DirectionNames.Length; i++)
            if (EnbIniClass.Stricmp(text.Bytes, DirectionNames[i])) return DirectionValues[i];
        return 0;
    }

    /// <summary>006C2080 (fastcall): GetDisplayModeInfo; each of the eight font entries has its font released and +0 =
    /// 0. The set: walking the +0 vector from its start, each set whose +0 &lt;= the display width and +4 &lt;= the
    /// display height (signed) becomes the choice; the first that does not fit ends the walk (no set chosen: the reads
    /// below fault on the null pointer). Per i 0..7: entry i's name = the set's +0x18[i] (the length cached, as
    /// 0048C500), its scale = +0x58[i]. Per i 0..7: the set's +0x38[i] not the shared empty string and its length
    /// (cached, else counted and cached) above 0 -&gt; a new font 006BBAC0(the file, +0x78[i], +0x58[i]) taken by a smart
    /// pointer without a reference (006C60E0), a reference added for the entry, the entry's old font released, the
    /// entry's font set, the smart pointer released. GetDisplayModeInfo is the DX8 wrapper's display size, read as 00974CD0
    /// reads it.</summary>
    public void SelectFonts()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        int displayWidth = dx8.DisplayWidth, displayHeight = dx8.DisplayHeight;
        bool again = _chosenWidth != 0;
        (_chosenWidth, _chosenHeight) = (displayWidth, displayHeight);
        for (int i = 0; i < 8; i++)
        {
            Fonts[i].Font?.Release();
            Fonts[i].Font = null;
        }
        EnbFontResolutionSet? chosen = null;
        var sets = Resolutions.AsSpan();
        for (int i = 0; i < sets.Length; i++)
        {
            var set = sets[i]!;
            if (set.Width > displayWidth || set.Height > displayHeight) break;
            chosen = set;
        }
        // Not in the original client: its window can become smaller than the first one (focus mode). At the start it is as in retail.
        if (chosen is null && again && sets.Length != 0) chosen = sets[0];
        for (int i = 0; i < 8; i++)
        {
            Fonts[i].Name.Assign(chosen!.FontIds[i]);
            Fonts[i].Scale = chosen.Scales[i];
        }
        for (int i = 0; i < 8; i++)
        {
            ref var file = ref chosen!.FontFiles[i];
            if (!file.HasBuffer || file.GetLength() <= 0) continue;
            EnbInterfaceFont? held = CreateFont(in file, chosen.Spacings[i], chosen.Scales[i]);
            held?.AddRef();
            Fonts[i].Font?.Release();
            Fonts[i].Font = held;
            held?.Release();
        }
    }

    private static bool Has(EnbIniClass ini, ReadOnlySpan<byte> section, ReadOnlySpan<byte> key)
        => ini.FindEntry(section, key) is not null;

    /// <summary>006C1500(file) (thiscall on DAT_00BE67B8, RET 4; called by LoadInterfaceLayoutIni 006C52B0 through
    /// 00404138): an ini document loaded from the file (IniDocumentCtor 009C7C60, IniDocumentLoadFile 009C82E0). For i =
    /// 0, 1, ... while fewer than ten sections in a row are missing: "STR-%d" (00B80DD8) found and linked (009C8DD0) -&gt;
    /// a new style (AllocateMemory(0xEC), 006BDA40) read by 006C0430; its name (+0) as a std::string key; the +0x40 map's
    /// find (006C61A0): no node or a node without a value -&gt; the key inserted (006C8B80) and the node's value set to
    /// the style, else ReportAssertionFailure("0", fontdatabase.cpp 00B9235C, 0x371) (the style stays allocated); the
    /// misses back to 10. Then "WRAP-%d" (00B9254C) the same way. The document destroyed (009C7FC0).</summary>
    public void LoadStyles(IEnbFileFactory files, string file)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, file);
        LoadStyleSections(ini, "STR-"u8);
        LoadStyleSections(ini, "WRAP-"u8);
    }

    private void LoadStyleSections(EnbIniClass ini, ReadOnlySpan<byte> prefix)
    {
        Span<byte> room = stackalloc byte[0x20];
        int misses = 10;
        for (int i = 0; misses > 0; i++)
        {
            var section = Numbered(room, prefix, i);
            if (ini.FindSection(section) is null)
            {
                misses--;
                continue;
            }
            var style = new EnbTextStyle();
            ReadStyle(ini, section, style);
            string key = Key(style.Name.Bytes);
            if (Styles.Find(key) is null)
                Styles.Set(key, style);
            else
            {
                EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00B9235C, 0x371);
                style.Destroy(); // not as in retail, where it stays for good; cht04.ini has one name twice, so each password of a channel would leave 37 blocks
            }
            misses = 10;
        }
    }

    /// <summary>006C1AA0(file) (thiscall on DAT_00BE67B8, RET 4; called by 006C55B0 and the layout map's destructor
    /// 006C4F50 through 00410460): an ini document loaded from the file. For i = 0, 1, ... while fewer than ten sections
    /// in a row are missing: "STR-%d" found and linked -&gt; a StringClass (the empty string, 009CF040(0, 0), byte 0 from
    /// DAT_00C1DD7C) given StringID (00B80DCC, 009CB020, default ""); its text as a std::string key; the +0x40 map's find
    /// (006C6BC0); a node -&gt; its style destroyed and freed (006C1E90(1): 0067F490 then FreeMemory) when set, and the
    /// node erased (006C8CB0); the StringClass freed (009CF4B0), the misses back to 10. Then "WRAP-%d" the same way (the
    /// style destroyed inline: 0067F490 and FreeMemory).</summary>
    public void UnloadStyles(IEnbFileFactory files, string file)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, file);
        UnloadStyleSections(ini, "STR-"u8);
        UnloadStyleSections(ini, "WRAP-"u8);
    }

    private void UnloadStyleSections(EnbIniClass ini, ReadOnlySpan<byte> prefix)
    {
        Span<byte> room = stackalloc byte[0x20];
        int misses = 10;
        for (int i = 0; misses > 0; i++)
        {
            var section = Numbered(room, prefix, i);
            if (ini.FindSection(section) is null)
            {
                misses--;
                continue;
            }
            var id = new EnbStringClass();
            ini.GetStringClass(ref id, section, "StringID\0"u8, "\0"u8);
            string key = Key(id.Bytes);
            // A node always holds a style here: 006C1500 stores a non-null one into every node it makes.
            if (Styles.Find(key) is { } style)
            {
                style.Destroy();
                Styles.Remove(key);
            }
            id.Free();
            misses = 10;
        }
    }

    /// <summary>006C0430(ini, section, style) (cdecl): a StringClass (the empty string) for the values read below. For
    /// i = 0, 1, ... while fewer than ten keys in a row are missing: "Template%d" (00B922C8) present (009C8FD0 found and
    /// linked) -&gt; its text into a StringClass (009CB020, ""), EnsureCapacity of its length, this read again for that
    /// section (recursion), the misses back to 10. Then, each only when its key is present: FontType -&gt; +0x1C[0],
    /// AltFontType -&gt; +0x1C[1], Color -&gt; +0x24[0], AltColor -&gt; +0x24[1] (009CB020, ""); BlendType / AltBlendType
    /// -&gt; +0x14 / +0x18 through 006C2340; Justify -&gt; 006C2890 into +0x2C / +0x30; Wait +0x50, Width +0x4C, Spacing
    /// +0x5C, WrapWidth +0x60, TimeSpacing +0x54 (009CA770, 0.0), TriggerTime +0x58 (1.0); Offset +0x34, Target +0x3C,
    /// BoxOffset +0x44 (009CBF60, default 0, 0); Rotate90 byte +0x64, Underline byte +0x65 (009CB860, 0); SoundOnID +0x68,
    /// SoundOnVol +0x6C (1.0), SoundOnDur +0x70 (-1.0), the same for SoundOver at +0x74 and SoundClick at +0x80;
    /// EffectOn, EffectConst, EffectOff, MouseOver, MouseClick, EffectTriggered -&gt; 006C2A10 into the four names at
    /// +0x8C / +0x9C / +0xAC / +0xBC / +0xCC / +0xDC; StringID +0, RenderObj +0xC, Attach +0x10. Then "String%d"
    /// (00B923AC) for i = 0, 1, ... while fewer than ten in a row are empty: present -&gt; read (009CB020), missing -&gt; the
    /// value set to "" inline (EnsureCapacity(1), the length 0, one byte); an empty value is a miss; else i 0 assigns it
    /// to +8 (the length counted, EnsureCapacity(length + 1), the length set, length + 1 bytes), any later i appends ' '
    /// to +8 (inline operator+= of a char) and then the value (009CF2D0 to the joined length + 1, the length set, the
    /// value's length + 1 bytes copied at the old end); the misses back to 10. The StringClass freed.</summary>
    public static void ReadStyle(EnbIniClass ini, ReadOnlySpan<byte> section, EnbTextStyle style)
    {
        var text = new EnbStringClass();
        Span<byte> room = stackalloc byte[0x20];
        int misses = 10;
        for (int i = 0; misses > 0; i++)
        {
            var key = Numbered(room, "Template"u8, i);
            if (!Has(ini, section, key))
            {
                misses--;
                continue;
            }
            var template = new EnbStringClass();
            ini.GetStringClass(ref template, section, key, "\0"u8);
            template.EnsureCapacity(template.GetLength());
            ReadStyle(ini, template.Bytes, style);
            misses = 10;
            template.Free();
        }
        if (Has(ini, section, "FontType\0"u8)) ini.GetStringClass(ref style.FontNames[0], section, "FontType\0"u8, "\0"u8);
        if (Has(ini, section, "AltFontType\0"u8)) ini.GetStringClass(ref style.FontNames[1], section, "AltFontType\0"u8, "\0"u8);
        if (Has(ini, section, "Color\0"u8)) ini.GetStringClass(ref style.ColourNames[0], section, "Color\0"u8, "\0"u8);
        if (Has(ini, section, "AltColor\0"u8)) ini.GetStringClass(ref style.ColourNames[1], section, "AltColor\0"u8, "\0"u8);
        if (Has(ini, section, "BlendType\0"u8))
        {
            ini.GetStringClass(ref text, section, "BlendType\0"u8, "\0"u8);
            style.Dword14 = BlendType(ref text);
        }
        if (Has(ini, section, "AltBlendType\0"u8))
        {
            ini.GetStringClass(ref text, section, "AltBlendType\0"u8, "\0"u8);
            style.Dword18 = BlendType(ref text);
        }
        if (Has(ini, section, "Justify\0"u8))
        {
            ini.GetStringClass(ref text, section, "Justify\0"u8, "\0"u8);
            text.EnsureCapacity(text.GetLength());
            ReadJustify(text.Bytes, style);
        }
        if (Has(ini, section, "Wait\0"u8)) style.F50 = ini.GetFloat(section, "Wait\0"u8, 0f);
        if (Has(ini, section, "Width\0"u8)) style.F4C = ini.GetFloat(section, "Width\0"u8, 0f);
        if (Has(ini, section, "Spacing\0"u8)) style.F5C = ini.GetFloat(section, "Spacing\0"u8, 0f);
        if (Has(ini, section, "WrapWidth\0"u8)) style.F60 = ini.GetFloat(section, "WrapWidth\0"u8, 0f);
        if (Has(ini, section, "TimeSpacing\0"u8)) style.F54 = ini.GetFloat(section, "TimeSpacing\0"u8, 0f);
        if (Has(ini, section, "TriggerTime\0"u8)) style.F58 = ini.GetFloat(section, "TriggerTime\0"u8, 1f);
        var zero = new System.Numerics.Vector2(0f, 0f);
        if (Has(ini, section, "Offset\0"u8))
        {
            var v = ini.GetVector2(section, "Offset\0"u8, zero);
            style.F34 = v.X;
            style.F38 = v.Y;
        }
        if (Has(ini, section, "Target\0"u8))
        {
            var v = ini.GetVector2(section, "Target\0"u8, zero);
            style.F3C = v.X;
            style.F40 = v.Y;
        }
        if (Has(ini, section, "BoxOffset\0"u8))
        {
            var v = ini.GetVector2(section, "BoxOffset\0"u8, zero);
            style.F44 = v.X;
            style.F48 = v.Y;
        }
        if (Has(ini, section, "Rotate90\0"u8)) style.Byte64 = ini.GetBool(section, "Rotate90\0"u8, false) ? (byte)1 : (byte)0;
        if (Has(ini, section, "Underline\0"u8)) style.Byte65 = ini.GetBool(section, "Underline\0"u8, false) ? (byte)1 : (byte)0;
        ReadSound(ini, section, ref style.Pair68, "SoundOnID\0"u8, "SoundOnVol\0"u8, "SoundOnDur\0"u8);
        ReadSound(ini, section, ref style.Pair74, "SoundOverID\0"u8, "SoundOverVol\0"u8, "SoundOverDur\0"u8);
        ReadSound(ini, section, ref style.Pair80, "SoundClickID\0"u8, "SoundClickVol\0"u8, "SoundClickDur\0"u8);
        ReadNamesKey(ini, section, ref text, "EffectOn\0"u8, style.Names8C.AsSpan());
        ReadNamesKey(ini, section, ref text, "EffectConst\0"u8, style.Names9C.AsSpan());
        ReadNamesKey(ini, section, ref text, "EffectOff\0"u8, style.NamesAC.AsSpan());
        ReadNamesKey(ini, section, ref text, "MouseOver\0"u8, style.NamesBC.AsSpan());
        ReadNamesKey(ini, section, ref text, "MouseClick\0"u8, style.NamesCC.AsSpan());
        ReadNamesKey(ini, section, ref text, "EffectTriggered\0"u8, style.NamesDC.AsSpan());
        if (Has(ini, section, "StringID\0"u8)) ini.GetStringClass(ref style.Name, section, "StringID\0"u8, "\0"u8);
        if (Has(ini, section, "RenderObj\0"u8)) ini.GetStringClass(ref style.String0C, section, "RenderObj\0"u8, "\0"u8);
        if (Has(ini, section, "Attach\0"u8)) ini.GetStringClass(ref style.String10, section, "Attach\0"u8, "\0"u8);
        misses = 10;
        for (int i = 0; misses > 0; i++)
        {
            var key = Numbered(room, "String"u8, i);
            if (!Has(ini, section, key))
                text.AssignCString("\0"u8);
            else
                ini.GetStringClass(ref text, section, key, "\0"u8);
            if (!text.HasBuffer || text.GetLength() == 0)
            {
                misses--;
                continue;
            }
            ref var target = ref style.String08;
            if (i == 0)
            {
                target.Assign(text);
            }
            else
            {
                AppendChar(ref target, 0x20);
                int n = text.GetLength();
                int length = target.GetLength();
                target.Grow(n + length + 1);
                target.SetLength(n + length);
                text.Bytes.Slice(0, n + 1).CopyTo(target.Bytes.Slice(length));
            }
            misses = 10;
        }
        text.Free();
    }

    private static void ReadSound(EnbIniClass ini, ReadOnlySpan<byte> section, ref EnbTextStyleNamedPair pair, ReadOnlySpan<byte> id,
        ReadOnlySpan<byte> volume, ReadOnlySpan<byte> duration)
    {
        if (Has(ini, section, id)) ini.GetStringClass(ref pair.Name, section, id, "\0"u8);
        if (Has(ini, section, volume)) pair.A = ini.GetFloat(section, volume, 1f);
        if (Has(ini, section, duration)) pair.B = ini.GetFloat(section, duration, -1f);
    }

    private static void ReadNamesKey(EnbIniClass ini, ReadOnlySpan<byte> section, ref EnbStringClass text, ReadOnlySpan<byte> key,
        Span<EnbStringClass> names)
    {
        if (!Has(ini, section, key)) return;
        ini.GetStringClass(ref text, section, key, "\0"u8);
        text.EnsureCapacity(text.GetLength());
        ReadNames(text.Bytes, names);
    }

    /// <summary>The inline operator+= of a char (006C0430 / 006C2890 / 006C2A10): the length (cached, else counted and
    /// cached), 009CF2D0(length + 2), the char at the length and DAT_00C1DD7C after it, the length + 1 set only when the
    /// char is not DAT_00C1DD7C.</summary>
    internal static void AppendChar(ref EnbStringClass s, byte c)
    {
        int n = s.GetLength();
        s.Grow(n + 2);
        s.Bytes[n] = c;
        s.Bytes[n + 1] = EnbStringClass.NullCharacter;
        if (c != EnbStringClass.NullCharacter) s.SetLength(n + 1);
    }

    private static readonly byte[][] BlendTypeNames = [C("SCREEN"), C("ADDITIVE"), C("MULTIPLY"), C("INVERSE"), C("OPAQUE"), C("ALPHA_TEST")];

    /// <summary>006C2340(text) (cdecl): its length (cached, else counted and cached), EnsureCapacity of it, then the text
    /// compared (CompareStringsCaseInsensitive) in this order: SCREEN 1, ADDITIVE 2, MULTIPLY 3, INVERSE 4, OPAQUE 5,
    /// ALPHA_TEST 6; none 0.</summary>
    public static int BlendType(ref EnbStringClass text)
    {
        text.EnsureCapacity(text.GetLength());
        for (int i = 0; i < BlendTypeNames.Length; i++)
            if (EnbIniClass.Stricmp(text.Bytes, BlendTypeNames[i])) return i + 1;
        return 0;
    }

    /// <summary>006C2890(text, out) (cdecl): two StringClass (ConstructFixedStrideArray(4, 2, 004111BC)); the text walked
    /// byte by byte: ',' moves to the next one (no bound: a third part is past the two, where retail writes over its own
    /// stack frame; the port faults on the index), any other byte appended (the inline operator+=). Then out[0] / out[1]
    /// (+0x2C / +0x30) = 006C2460 of each; both freed (00A26564 with 009CF4B0, the last first).</summary>
    public static void ReadJustify(ReadOnlySpan<byte> text, EnbTextStyle style)
    {
        Span<EnbStringClass> parts = stackalloc EnbStringClass[2];
        for (int i = 0; i < 2; i++) parts[i] = new EnbStringClass();
        int slot = 0;
        for (int i = 0; text[i] != 0; i++)
        {
            if (text[i] == (byte)',') slot++;
            else AppendChar(ref parts[slot], text[i]);
        }
        style.Dword2C = EffectDirection(ref parts[0]);
        style.Dword30 = EffectDirection(ref parts[1]);
        for (int i = 1; i >= 0; i--) parts[i].Free();
    }

    /// <summary>006C2A10(text, out) (cdecl): four StringClass (ConstructFixedStrideArray(4, 4, 004111BC)), the text
    /// split at ',' as 006C2890 does (no bound past the fourth); then out[i] = part i for i 0..3 (the length counted and
    /// cached, EnsureCapacity(length + 1), the length set, length + 1 bytes); the four freed (the last first).</summary>
    public static void ReadNames(ReadOnlySpan<byte> text, Span<EnbStringClass> names)
    {
        Span<EnbStringClass> parts = stackalloc EnbStringClass[4];
        for (int i = 0; i < 4; i++) parts[i] = new EnbStringClass();
        int slot = 0;
        for (int i = 0; text[i] != 0; i++)
        {
            if (text[i] == (byte)',') slot++;
            else AppendChar(ref parts[slot], text[i]);
        }
        for (int i = 0; i < 4; i++) names[i].Assign(parts[i]);
        for (int i = 3; i >= 0; i--) parts[i].Free();
    }

    /// <summary>AllocateMemory(0xD30) and the font constructor 006BBAC0(the file's text, spacing, scale).</summary>
    private static EnbInterfaceFont CreateFont(in EnbStringClass file, int spacing, float scale)
        => new(Key(file.Bytes), spacing, scale);

    /// <summary>The temporary std::string key the lookups build (SharedStringReset, then SharedStringReserve of strlen
    /// and the bytes copied): the name's bytes up to its first 0, one char per byte.</summary>
    private static string Key(ReadOnlySpan<byte> name) => Encoding.Latin1.GetString(name[..EnbStringClass.StrLen(name)]);

    /// <summary>006C2F20(name) (thiscall): the temporary key, the +0x40 map's find (006C6BC0: bucket by 006C8080, the
    /// node whose key has the same bytes and length), the key released; the node's +0x14 (the style) or 0.</summary>
    public EnbTextStyle? FindStyle(ReadOnlySpan<byte> name) => Styles.Find(Key(name));

    /// <summary>006C2E10(name): as 006C2F20 over the effects +0x28 (006C68B0, hash 006C7F00).</summary>
    public EnbTextEffect? FindEffect(ReadOnlySpan<byte> name) => Effects.Find(Key(name));

    /// <summary>006C2D00(name): as 006C2F20 over the colours +0x10 (006C65A0, hash 006C7D80).</summary>
    public EnbTextColour? FindColour(ReadOnlySpan<byte> name) => Colours.Find(Key(name));

    /// <summary>006C2BF0(name, scaleOut) (thiscall, RET 8): for i 0..7 the name's text compared (strcmp, bytes unsigned)
    /// with entry i's name; equal and the entry's font set -&gt; scaleOut = its +8 and the entry; past the eighth
    /// -&gt; scaleOut = 1.0f and the first entry.</summary>
    public EnbTextFontEntry FindFont(in EnbStringClass name, out float scale)
    {
        for (int i = 0; i < 8; i++)
        {
            var e = Fonts[i];
            if (StrCmp(name.Bytes, e.Name.Bytes) == 0 && e.Font != null)
            {
                scale = e.Scale;
                return e;
            }
        }
        scale = 1f;
        return Fonts[0];
    }

    /// <summary>The inline strcmp of 006C2BF0 / 006D6390 / 006D8DC0: byte by byte (unsigned) up to the first difference
    /// or the shared terminator; -1, 0 or 1.</summary>
    public static int StrCmp(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        for (int i = 0; ; i++)
        {
            byte x = a[i], y = b[i];
            if (x != y) return x < y ? -1 : 1;
            if (x == 0) return 0;
        }
    }
}
