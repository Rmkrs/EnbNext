using System.Globalization;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>g_OptionsManager (00BE8B38) as the fonts use it. The options themselves (<see cref="EnbOptionsManager"/>).</summary>
public unsafe interface IEnbFontOptions
{
    /// <summary>007F95E0(name): the text of that option (+0x10 of its entry), null when there is none.</summary>
    EnbHeapString* FindOption(ReadOnlySpan<byte> name);
    /// <summary>ClientOptionsSaveToIni.</summary>
    void Save();
}

/// <summary>The fonts the player chooses (the rest of fontdatabase.cpp: 006C38F0..006C4A80, 006C57B0, 006C5C60: "raw" stands where it was read): each of the eight fonts of the display's <see
/// cref="EnbFontResolutionSet"/> has a file, a scale, a spacing and a leading, changed from the window of the options (005CC350) and kept in the option of the font's name. Only when the player changes one, and once at
/// the login (00766350).</summary>
public sealed unsafe partial class EnbTextStyleManager
{
    /// <summary>What <see cref="ChangeFont"/> takes for "as it was".</summary>
    public const int AsItWas = 0xFFFFFF;

    /// <summary>00B9235C: fontdatabase.cpp.</summary>
    private const uint DatabaseFile = 0x00B9235C;

    /// <summary>00BE8B38. None: as when it has no option of that name.</summary>
    public static IEnbFontOptions? Options;

    /// <summary>GetDisplayModeInfo and 006C2CB0(width, height) (decompile; inlined in the others, raw there): the last set, in their order, before the first that is too large; none is reported ("!info" 00B72A20).</summary>
    private EnbFontResolutionSet? SetOfDisplay(int line)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        EnbFontResolutionSet? found = null;
        foreach (var set in Resolutions.AsSpan())
        {
            if (dx8.DisplayWidth < set!.Width || dx8.DisplayHeight < set.Height) break;
            found = set;
        }
        if (found is null) EnbRetailReport.ReportFailIfTriggered(0x00B72A20, DatabaseFile, line);
        return found;
    }

    // Inlined in each: which of the eight has that name; none is reported ("chat_index >= MAXFONTS" 00B92684), -1.
    private static int IndexOf(EnbFontResolutionSet set, ReadOnlySpan<byte> id, int line)
    {
        for (int i = 0; i < 8; i++)
            if (StrCmp(set.FontIds[i].Bytes, id) == 0) return i;
        EnbRetailReport.ReportFailIfTriggered(0x00B92684, DatabaseFile, line);
        return -1;
    }

    // FCOMP, TEST AH,0x40: no number is no difference.
    private static bool Differs(float a, float b) => a < b || a > b;

    private static byte[] Latin(string text) => Encoding.Latin1.GetBytes(text + "\0");

    private static bool Same(in EnbStringClass text, string name) => text.Text.SequenceEqual(Latin(name).AsSpan(0, name.Length));

    /// <summary>006C38F0(id, file, scale, spacing, leading, always) (thunk 00411DE7, RET 0x18; raw): the font of that name with another file (a number of <see cref="FontNames"/>, one past them changes
    /// nothing), scale, spacing or leading; <see cref="AsItWas"/> for what stays. A new font when something changed or always; a leading alone goes to the font there is. The leading the font
    /// takes is kept. A name whose font was not made is reported ("!Font[chat_index].font32Ptr" 00B92660, line 0x3A0).</summary>
    public void ChangeFont(ReadOnlySpan<byte> id, uint file, float scale, int spacing, int leading, bool always)
    {
        if (SetOfDisplay(0x39B) is not { } set) return;
        int i = IndexOf(set, id, 0x39E);
        if (i < 0) return;
        var entry = Fonts[i];
        if (entry.Font is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92660, DatabaseFile, 0x3A0);
            return;
        }
        bool changed = always;
        if (file < (uint)FontNames.Count && !Same(in set.FontFiles[i], FontNames[(int)file]))
        {
            set.FontFiles[i].AssignCString(Latin(FontNames[(int)file]));
            changed = true;
        }
        if (Differs(scale, AsItWas) && Differs(set.Scales[i], scale))
        {
            changed = true;
            set.Scales[i] = scale;
            entry.Scale = scale;
        }
        if (spacing != AsItWas && set.Spacings[i] != spacing)
        {
            set.Spacings[i] = spacing;
            // Twice in retail, the second changes nothing.
            entry.Font.SetSpacing(spacing);
            changed = true;
        }
        if (leading != AsItWas) set.Field98[i] = leading;
        if (changed)
        {
            var made = CreateFont(in set.FontFiles[i], set.Spacings[i], set.Scales[i]);
            made.AddRef();
            entry.Font.Release();
            entry.Font = made;
            made.Release();
        }
        else entry.Font.SetSpacing(set.Spacings[i]);
        set.Field98[i] = entry.Font.SetLeading(set.Field98[i]);
    }

    /// <summary>006C3D40(id) (RET 4; raw from 006C3E14): that font as fontsys.ini has it.</summary>
    public void RestoreFont(ReadOnlySpan<byte> id)
    {
        if (SetOfDisplay(0x3DA) is not { } set) return;
        int i = IndexOf(set, id, 0x3DD);
        if (i < 0) return;
        if (Fonts[i].Font is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92660, DatabaseFile, 0x3DF);
            return;
        }
        set.FontFiles[i].Assign(in set.SavedFontFiles[i]);
        Fonts[i].Scale = set.SavedScales[i];
        set.Scales[i] = set.SavedScales[i];
        set.Spacings[i] = set.SavedSpacings[i];
        set.Field98[i] = set.Saved98[i];
        ChangeFont(id, AsItWas, AsItWas, AsItWas, AsItWas, true);
    }

    /// <summary>006C4070(id) (RET 4): which of <see cref="FontNames"/> that font's file is; -1 none.</summary>
    public int GetFontFile(ReadOnlySpan<byte> id)
    {
        if (SetOfDisplay(0x3FF) is not { } set) return -1;
        int i = IndexOf(set, id, 0x402);
        return i < 0 ? -1 : FileOf(in set.FontFiles[i]);
    }

    private int FileOf(in EnbStringClass file)
    {
        for (int k = 0; k < FontNames.Count; k++)
            if (Same(in file, FontNames[k])) return k;
        return -1;
    }

    /// <summary>006C4270(index) (RET 4; raw): its name; past them reported ("index >= AllFonts.size()" 00B926A0, line 0x40B), none.</summary>
    public string? GetFontName(uint index)
    {
        if (index < (uint)FontNames.Count) return FontNames[(int)index];
        EnbRetailReport.ReportFailIfTriggered(0x00B926A0, DatabaseFile, 0x40B);
        return null;
    }

    /// <summary>006C42E0(id) (RET 4; raw): its scale; -1 (00AE784C) without such a font.</summary>
    public float GetFontScale(ReadOnlySpan<byte> id) => SetOfDisplay(0x414) is { } set && IndexOf(set, id, 0x417) is >= 0 and var i ? set.Scales[i] : -1f;

    /// <summary>006C4450(id) (RET 4): its spacing; -1 without such a font.</summary>
    public int GetFontSpacing(ReadOnlySpan<byte> id) => SetOfDisplay(0x422) is { } set && IndexOf(set, id, 0x425) is >= 0 and var i ? set.Spacings[i] : -1;

    /// <summary>006C45B0(id) (RET 4): its leading; -1 without such a font.</summary>
    public int GetFontLeading(ReadOnlySpan<byte> id) => SetOfDisplay(0x42F) is { } set && IndexOf(set, id, 0x432) is >= 0 and var i ? set.Field98[i] : -1;

    /// <summary>006C47B0 (raw; at the login, 00766350, when the options are read): the fonts as the options say.</summary>
    public void ReadFontOptions()
    {
        if (SetOfDisplay(0x448) is not { } set) return;
        for (int i = 0; i < 8; i++)
        {
            if (!ReadOption(set, i)) continue;
            Fonts[i].Scale = set.Scales[i];
            ChangeFont(set.FontIds[i].Bytes, (uint)FileOf(in set.FontFiles[i]), set.Scales[i], set.Spacings[i], set.Field98[i], true);
        }
    }

    /// <summary>006C49C0: the fonts into the options, and these into their file.</summary>
    public void WriteFontOptions()
    {
        if (SetOfDisplay(0x461) is { } set) WriteOptions(set);
    }

    /// <summary>006C5C60(i, manager) (RET 8; raw): the option of that font has a line for each display, "WxH:file:scale,spacing,leading", with "\n" as two characters between them. No option and no line
    /// for this display: false. A line without a second ':' ("!data" 00B8A474, line 0x515), with a file that is not in <see cref="FontNames"/> (00B9270C, line 0x519) or without the three
    /// numbers ("fields != 3" 00B926F0, line 0x51C) is reported, false.</summary>
    private bool ReadOption(EnbFontResolutionSet set, int i)
    {
        var option = Options is { } options ? options.FindOption(set.FontIds[i].Bytes) : null;
        if (option == null) return false;
        var lines = new EnbTextWrap();
        try
        {
            lines.Wrap(option->CStr(), 1024f, 0);
            byte[] display = Encoding.Latin1.GetBytes(set.Name);
            for (int k = 0; k < lines.LineCount; k++)
            {
                var line = System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(lines.Line(k));
                if (!line.StartsWith(display)) continue;
                line = line[display.Length..];
                int colon = line.IndexOf((byte)':');
                if (colon < 0)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B8A474, DatabaseFile, 0x515);
                    return false;
                }
                string file = Encoding.Latin1.GetString(line[..colon]);
                bool known = false;
                for (int n = 0; n < FontNames.Count && !known; n++) known = FontNames[n] == file;
                if (!known)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B9270C, DatabaseFile, 0x519);
                    return false;
                }
                if (!ScanNumbers(line[(colon + 1)..], out float scale, out int spacing, out int leading))
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B926F0, DatabaseFile, 0x51C);
                    return false;
                }
                set.FontFiles[i].AssignCString(Latin(file));
                set.Scales[i] = scale;
                set.Spacings[i] = spacing;
                set.Field98[i] = leading;
                return true;
            }
            return false;
        }
        finally
        {
            lines.Destruct();
        }
    }

    /// <summary>sscanf(text, "%f,%d,%d") (00A28059, the format 00B92700): all three, or false. What stands behind them does not matter.</summary>
    internal static bool ScanNumbers(ReadOnlySpan<byte> text, out float scale, out int spacing, out int leading)
    {
        spacing = leading = 0;
        return ScanFloat(ref text, out scale) && Comma(ref text) && ScanInt(ref text, out spacing) && Comma(ref text) && ScanInt(ref text, out leading);
    }

    private static bool Comma(ref ReadOnlySpan<byte> text)
    {
        if (text.IsEmpty || text[0] != (byte)',') return false;
        text = text[1..];
        return true;
    }

    private static void SkipSpace(ref ReadOnlySpan<byte> text)
    {
        while (!text.IsEmpty && text[0] is (byte)' ' or >= 9 and <= 13) text = text[1..];
    }

    private static int Digits(ReadOnlySpan<byte> text, int from)
    {
        int n = from;
        while (n < text.Length && text[n] is >= (byte)'0' and <= (byte)'9') n++;
        return n - from;
    }

    private static bool ScanFloat(ref ReadOnlySpan<byte> text, out float value)
    {
        SkipSpace(ref text);
        int n = !text.IsEmpty && text[0] is (byte)'-' or (byte)'+' ? 1 : 0, whole = Digits(text, n), part = 0;
        n += whole;
        if (n < text.Length && text[n] == (byte)'.')
        {
            part = Digits(text, n + 1);
            n += 1 + part;
        }
        value = 0f;
        if (whole + part == 0) return false;
        if (n < text.Length && text[n] is (byte)'e' or (byte)'E')
        {
            int sign = n + 1 < text.Length && text[n + 1] is (byte)'-' or (byte)'+' ? 1 : 0, power = Digits(text, n + 1 + sign);
            if (power != 0) n += 1 + sign + power;
        }
        value = float.Parse(text[..n], NumberStyles.Float, CultureInfo.InvariantCulture);
        text = text[n..];
        return true;
    }

    private static bool ScanInt(ref ReadOnlySpan<byte> text, out int value)
    {
        SkipSpace(ref text);
        int sign = !text.IsEmpty && text[0] is (byte)'-' or (byte)'+' ? 1 : 0, digits = Digits(text, sign);
        value = 0;
        if (digits == 0) return false;
        for (int k = sign; k < sign + digits; k++) value = unchecked(value * 10 + (text[k] - '0'));
        if (sign != 0 && text[0] == (byte)'-') value = unchecked(-value);
        text = text[(sign + digits)..];
        return true;
    }

    // "%1.1f" of the C runtime: a half goes up (.NET's F1 takes 1.25 down). The float goes in as the double it is: 0.95f is below 0.95, and written 0.9.
    internal static string OneDigit(float value) => MathF.Abs(value) < 1e15f
        ? Math.Round((decimal)(double)value, 1, MidpointRounding.AwayFromZero).ToString("F1", CultureInfo.InvariantCulture)
        : ((double)value).ToString("F1", CultureInfo.InvariantCulture);

    /// <summary>006C57B0(manager) (RET 4): each of the eight that has an option: the line of this display first ("%1.1f,%d,%d" 00B926D8), then what the option had for the others; then the options are
    /// saved.</summary>
    private void WriteOptions(EnbFontResolutionSet set)
    {
        byte[] display = Encoding.Latin1.GetBytes(set.Name);
        for (int i = 0; i < 8; i++)
        {
            var option = Options is { } options ? options.FindOption(set.FontIds[i].Bytes) : null;
            if (option == null) continue;
            var lines = new EnbTextWrap();
            EnbHeapString text = default;
            text.Construct();
            try
            {
                lines.Wrap(option->CStr(), 1024f, 0);
                text.AssignManaged(set.Name);
                text.Append(set.FontFiles[i].Ptr);
                text.Append(1, (byte)':');
                fixed (byte* numbers = Latin(string.Create(CultureInfo.InvariantCulture, $"{OneDigit(set.Scales[i])},{set.Spacings[i]},{set.Field98[i]}\\n"))) text.Append(numbers);
                for (int k = 0; k < lines.LineCount; k++)
                {
                    byte* line = lines.Line(k);
                    if (System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(line).StartsWith(display)) continue;
                    text.Append(line);
                    fixed (byte* end = "\\n\0"u8) text.Append(end);
                }
                option->Assign(text.CStr());
            }
            finally
            {
                text.Destruct();
                lines.Destruct();
            }
        }
        Options?.Save();
    }

    /// <summary>006BEBF0, the destructor (at the end of the client, 00526DE0; decompile): the sets, the colours and effects, the styles, the fonts and their names.</summary>
    public void Destroy()
    {
        foreach (var set in Resolutions.AsSpan()) set?.Destroy();
        ClearResolutions();
        ClearColoursAndEffects();
        ClearStyles();
        foreach (var entry in Fonts)
        {
            entry.Font?.Release();
            entry.Font = null;
        }
        for (int i = 7; i >= 0; i--) Fonts[i].Name.Free();
        FontNames.Erase(0, FontNames.Count);
    }
}
