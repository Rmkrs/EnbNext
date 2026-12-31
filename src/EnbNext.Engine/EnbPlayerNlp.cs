using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EnbNext.RetailRender;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>The C runtime helpers the NLP code calls, in the C locale the client runs in.</summary>
internal static class EnbNlpCrt
{
    /// <summary>tolower 00A2704D in the C locale on a sign-extended char: only 'A'..'Z' change (a high byte stays
    /// negative).</summary>
    public static int ToLower(int c) => c is >= 'A' and <= 'Z' ? c + 0x20 : c;

    public static int StrLen(ReadOnlySpan<byte> s)
    {
        int n = s.IndexOf((byte)0);
        return n < 0 ? s.Length : n;
    }

    /// <summary>_stricmp 00A2A9A0 (CompareStringsCaseInsensitive) in the C locale: bytes compared unsigned with 'A'..'Z'
    /// folded, until a difference or the end of the first; the difference of the folded bytes.</summary>
    public static int Stricmp(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        int i = 0, f, l;
        do
        {
            f = a[i]; l = b[i]; i++;
            if (f is >= 'A' and <= 'Z') f += 0x20;
            if (l is >= 'A' and <= 'Z') l += 0x20;
        } while (f != 0 && f == l);
        return f - l;
    }

    /// <summary>strcpy: the bytes up to and with the terminator.</summary>
    public static void StrCpy(Span<byte> dst, ReadOnlySpan<byte> src)
    {
        int n = StrLen(src);
        src[..n].CopyTo(dst);
        dst[n] = 0;
    }

    /// <summary>DuplicateCString 009D05B0: a new block of the text up to and with its terminator.</summary>
    public static byte[] Duplicate(ReadOnlySpan<byte> text)
    {
        int n = StrLen(text);
        var copy = new byte[n + 1];
        text[..n].CopyTo(copy);
        return copy;
    }

    /// <summary>_strlwr 00A27F25 in the C locale: 'A'..'Z' to 'a'..'z' up to the terminator.</summary>
    public static void StrLwr(Span<byte> s)
    {
        for (int i = 0; i < s.Length && s[i] != 0; i++)
            if (s[i] is >= (byte)'A' and <= (byte)'Z') s[i] += 0x20;
    }

    /// <summary>The file-name part _splitpath 00A28CFD writes (drive, directory and extension not asked for): after a
    /// "X:" drive, the text after the last '\' or '/' up to the last '.' at or after it (to the end without one),
    /// copied with its terminator.</summary>
    public static void SplitPathFileName(ReadOnlySpan<byte> path, Span<byte> fname)
    {
        int n = StrLen(path);
        int p = n >= 2 && path[1] == (byte)':' ? 2 : 0;
        int lastSlash = -1, dot = -1;
        for (int i = p; i < n; i++)
        {
            if (path[i] == (byte)'/' || path[i] == (byte)'\\') lastSlash = i + 1;
            else if (path[i] == (byte)'.') dot = i;
        }
        int start = lastSlash >= 0 ? lastSlash : p;
        int end = dot >= 0 && dot >= start ? dot : n;
        int len = Math.Min(end - start, 0xFF);
        path.Slice(start, len).CopyTo(fname);
        fname[len] = 0;
    }

    /// <summary>_makepath 00A28C6C(out, drive, dir, fname, ext) with no drive and no extension: the directory (a '\'
    /// added when its last character is neither '\' nor '/'), then the file name.</summary>
    public static string MakePath(string? dir, string? fname)
    {
        string result = "";
        if (!string.IsNullOrEmpty(dir))
        {
            result = dir;
            char last = dir[^1];
            if (last != '/' && last != '\\') result += "\\";
        }
        if (fname is not null) result += fname;
        return result;
    }

    /// <summary>The CRT sprintf %02d of a signed value (MSVC: the sign counts in the width).</summary>
    public static string D2(int value)
    {
        string digits = (value < 0 ? -(long)value : value).ToString(System.Globalization.CultureInfo.InvariantCulture);
        int pad = 2 - (value < 0 ? 1 : 0) - digits.Length;
        return (value < 0 ? "-" : "") + (pad > 0 ? new string('0', pad) : "") + digits;
    }

    /// <summary>0078E2F0(format, ...) (cdecl): vsprintf 00A29336 into a 0x800-byte stack buffer nothing reads: the NLP
    /// trace has no effect.</summary>
    public static void Trace(string text) { }

    /// <summary>strncpy 00A26770: up to count bytes of src, stopping at its 0; the rest of the count zero-filled (no
    /// terminator added past count).</summary>
    public static void StrNCpy(Span<byte> dst, ReadOnlySpan<byte> src, int count)
    {
        int i = 0;
        for (; i < count && i < src.Length && src[i] != 0; i++) dst[i] = src[i];
        for (; i < count; i++) dst[i] = 0;
    }

    /// <summary>_strnicmp 00A3EE70 in the C locale, as an equality: up to count bytes, stopping at a 0 in either,
    /// 'A'..'Z' folded; true when equal.</summary>
    public static bool Strnicmp(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
            if (x is >= 'A' and <= 'Z') x += 0x20;
            if (y is >= 'A' and <= 'Z') y += 0x20;
            if (x != y) return false;
            if (x == 0) return true;
        }
        return true;
    }
}

/// <summary>One lexicon phrase (0x120): +0 the phrase (0x80), +0x80 ContextBegin, +0xA0 ContextMiddle, +0xC0 ContextEnd,
/// +0xE0 ContextAlone, +0x100 ContextAlways (0x20 each). The entries lie end to end, so a long string runs on into the
/// next field or entry as retail's strcpy writes it.</summary>
[InlineArray(0x120)]
public struct EnbNlpLexiconEntry
{
    private byte _first;
}

/// <summary>The NLP lexicon 0078E330 (0x80C): +0 loaded, +4 the entries (0x120 each), +8 their count, +0xC..+0x80B the
/// first-letter index (256 pairs: the first entry, the count).</summary>
public sealed class EnbNlpLexicon
{
    /// <summary>+0</summary>
    public byte Loaded;
    /// <summary>+4 (null: none).</summary>
    public EnbNativeBlock? Entries;
    /// <summary>+8</summary>
    public int Count;
    /// <summary>+0xC: 0x200 dwords, pair c at 2c.</summary>
    public readonly int[] Index = new int[0x200];

    public static readonly int[] ContextOffsets = [0x80, 0xA0, 0xC0, 0xE0, 0x100];
    private static ReadOnlySpan<byte> ContextKey(int k) => k switch { 0 => "ContextBegin"u8, 1 => "ContextMiddle"u8, 2 => "ContextEnd"u8, 3 => "ContextAlone"u8, _ => "ContextAlways"u8 };

    // The "%d" of a key's name into a buffer of the caller.
    private static ReadOnlySpan<byte> Numbered(Span<byte> into, ReadOnlySpan<byte> name, int number)
    {
        name.CopyTo(into);
        number.TryFormat(into[name.Length..], out int digits, default, System.Globalization.CultureInfo.InvariantCulture);
        return into[..(name.Length + digits)];
    }

    /// <summary>0078E330(name) (thiscall): +0 = 0, +4 = 0, +8 = 0; the path 0078E190("nlp\\" 00B9D740, name, null);
    /// IniDocumentCtorFromFile; the "LEXICON-%d" (00B9D730) sections from 0 while one exists (FindIniSectionByName), in
    /// each the "Phrase%d" (00B9D724) keys from 0 while one exists (009C8FD0), each adding one to +8; AllocateMemory(+8 *
    /// 0x120), each entry cleared; the sections again: per phrase IniGetString(the phrase, "", 0xFF) strcpy'd to the
    /// entry's +0, then the section's ContextBegin / ContextMiddle / ContextEnd / ContextAlone / ContextAlways
    /// (00B9D714..00B9D6D4, "", 0xFF) to +0x80 / +0xA0 / +0xC0 / +0xE0 / +0x100; the entries sorted
    /// (SortArrayWithComparator, 0x120, 0078E870 = _stricmp of the phrases); the index cleared, then per entry c =
    /// tolower(its first char, sign-extended): pair c's count 0 -> its first = the entry; its count + 1; +0 = 1; the two
    /// trace lines (0078E2F0); the document destroyed.</summary>
    public EnbNlpLexicon(IEnbFileFactory files, string name)
    {
        Loaded = 0;
        Entries = null;
        Count = 0;
        string path = LexiconPath("nlp\\", name);
        using var ini = new EnbIniClass();
        ini.LoadFile(files, path);
        int sections = 0;
        Span<byte> sectionName = stackalloc byte[24], keyName = stackalloc byte[24];
        while (true)
        {
            var section = Numbered(sectionName, "LEXICON-"u8, sections);
            if (ini.FindSection(section) is null) break;
            int phrase = 0;
            while (ini.FindEntry(section, Numbered(keyName, "Phrase"u8, phrase)) is not null)
            {
                phrase++;
                Count++;
            }
            sections++;
        }
        Entries = EnbNativeBlock.TryMake((long)Count * 0x120);
        Span<byte> all = Entries is null ? default : Entries.GetSpan();
        var entries = MemoryMarshal.Cast<byte, EnbNlpLexiconEntry>(all);
        Span<byte> value = stackalloc byte[0xFF];
        int at = 0;
        for (int s = 0; s < sections; s++)
        {
            var section = Numbered(sectionName, "LEXICON-"u8, s);
            for (int p = 0; ; p++)
            {
                var key = Numbered(keyName, "Phrase"u8, p);
                if (ini.FindEntry(section, key) is null) break;
                ini.GetString(section, key, ""u8, value);
                EnbNlpCrt.StrCpy(all[(at * 0x120)..], value);
                for (int k = 0; k < 5; k++)
                {
                    ini.GetString(section, ContextKey(k), ""u8, value);
                    EnbNlpCrt.StrCpy(all[(at * 0x120 + ContextOffsets[k])..], value);
                }
                at++;
            }
        }
        EnbCrtQsort.Sort<EnbNlpLexiconEntry>(entries, 0x120, static (a, b) => EnbNlpCrt.Stricmp(a, b));
        Array.Clear(Index);
        for (int i = 0; i < Count; i++)
        {
            // A high first byte gives a negative pair, which retail writes before the index (over +4 / +8 or the heap
            // in front of the block); the installed lexicons are ASCII.
            int c = EnbNlpCrt.ToLower((sbyte)entries[i][0]);
            if (Index[c * 2 + 1] == 0) Index[c * 2] = i;
            Index[c * 2 + 1]++;
        }
        Loaded = 1;
        EnbNlpCrt.Trace("------------------------------------------------------\n");
        EnbNlpCrt.Trace("INITNLP: lexicon loaded:\n");
    }

    /// <summary>0078E190(out, dir, file, ext) (cdecl) with no extension: a directory not ending in '\' gets one (00B6E914)
    /// in a stack copy used only for the search; a file that contains it (strstr 00A26870) -> _makepath(out, 0, 0, file,
    /// ext), else _makepath(out, 0, dir, file, ext).</summary>
    public static string LexiconPath(string dir, string? file)
    {
        string search = dir.Length > 0 && dir[^1] == '\\' ? dir : dir + "\\";
        if (file is not null && file.Contains(search, StringComparison.Ordinal))
            return EnbNlpCrt.MakePath(null, file);
        return EnbNlpCrt.MakePath(dir, file);
    }

    /// <summary>0078E980(phrase) (thiscall RET 4, thunk 00404F9D): +0 not set -> trace "NLPLexicon not initialized"
    /// (00B9D7D8) and none; no phrase or an empty one -> trace (00B9D748), none; no +4 or +8 0 -> trace (00B9D768), none. c
    /// = (char)tolower((char)*phrase) (00A2704D); 0..0xFF with pair c's count not 0: from entry first + count - 1 down,
    /// count entries: l = strlen(its phrase); _strnicmp(phrase, it, l) == 0 -> the byte after (tolower of it, unused)
    /// outside 'a'..'z' (signed) -> trace and the entry (the port: its index), else trace "ignore half word". Else none
    /// (retail 0, the port -1).</summary>
    public int Find(byte[] text, int at)
    {
        if (Loaded == 0)
        {
            EnbNlpCrt.Trace("NLPLexicon not initialized!\n");
            return -1;
        }
        if (text is null || text[at] == 0)
        {
            EnbNlpCrt.Trace("NLP error: null phrase!\n");
            return -1;
        }
        if (Entries is null || Count == 0)
        {
            EnbNlpCrt.Trace("Null or empty lexicon!\n");
            return -1;
        }
        int c = (sbyte)EnbNlpCrt.ToLower((sbyte)text[at]);
        if (c > -1 && c < 0x100)
        {
            int count = Index[c * 2 + 1];
            if (count != 0)
            {
                ReadOnlySpan<byte> all = Entries.GetSpan();
                int entry = Index[c * 2] + count - 1;
                if (count > 0)
                {
                    int k = 0;
                    while (true)
                    {
                        var phrase = all[(entry * 0x120)..];
                        int l = EnbNlpCrt.StrLen(phrase);
                        if (EnbNlpCrt.Strnicmp(text.AsSpan(at), phrase, l))
                        {
                            sbyte next = (sbyte)text[at + l];
                            EnbNlpCrt.ToLower(next);
                            if (next < 'a' || next > 'z')
                            {
                                EnbNlpCrt.Trace("NLP: phrase found: phrase %s\n");
                                return entry;
                            }
                            EnbNlpCrt.Trace("NLP: ignore half word comparison\n");
                        }
                        k++;
                        entry--;
                        if (Index[c * 2 + 1] <= k) return -1;
                    }
                }
            }
        }
        return -1;
    }

    /// <summary>The C string of the entry field at the offset.</summary>
    public string Text(int entry, int offset)
    {
        ReadOnlySpan<byte> all = Entries!.GetSpan();
        var s = all[(entry * 0x120 + offset)..];
        return System.Text.Encoding.Latin1.GetString(s[..EnbNlpCrt.StrLen(s)]);
    }

    // Only a lexicon whose owner never released it.
    ~EnbNlpLexicon() => Entries?.Free();

    internal static byte[] Bytes(string text) => System.Text.Encoding.Latin1.GetBytes(text);
}

/// <summary>A (name, number) pair of the personality's arrays (8 bytes: +0 the DuplicateCString name, +4 the number).</summary>
public struct EnbNlpNamedValue
{
    public byte[]? Name;
    public int Value;
}

/// <summary>The personality (0x1030, vtable 00B04A40): vt+0 0078F9F0, vt+4 Load 0078FCB0, vt+8 0078F730 (+0x1010), vt+0xC
/// 0078F750 (+0x1004), vt+0x10 0078F770 (+0x1008), vt+0x14 0078F790 (+0x100C), vt+0x18 0078F7B0, vt+0x1C 0078F7D0, vt+0x20
/// 0078F7F0 (+0x1014), vt+0x24 0078F810 (4), vt+0x28 0078FBB0 (the mood lookup), vt+0x2C 0078F830 (+0x1024), vt+0x30
/// 0078FC20 (the tag lookup). +0x804..+0x1003 the first-letter index of the BANIM tags (pair c at
/// +0x804 + c * 8); +0x1004 the file name, +0x1008 Label, +0x100C Desc, +0x1010 Gender, +0x1014 FidgetDelay, +0x1018
/// SpeechDelay, +0x101C BlinkDelay, +0x1024 the BANIM count, +0x1028 the four moods, +0x102C the BANIM tags.</summary>
public sealed class EnbNlpPersonality
{
    /// <summary>+4..+0x1003 as dwords: dword i is +4 + i * 4 (the index pair c at 0x200 + 2c; a high first byte gives a
    /// negative c, which lands in the first half as in retail).</summary>
    public readonly int[] Words = new int[0x400];
    /// <summary>+0x1004</summary>
    public byte[]? FileName;
    /// <summary>+0x1008</summary>
    public byte[]? Label;
    /// <summary>+0x100C</summary>
    public byte[]? Desc;
    /// <summary>+0x1010</summary>
    public int Gender;
    /// <summary>+0x1014</summary>
    public int FidgetDelay;
    /// <summary>+0x1018</summary>
    public int SpeechDelay;
    /// <summary>+0x101C</summary>
    public int BlinkDelay;
    /// <summary>+0x1024</summary>
    public int BanimCount;
    /// <summary>+0x1028 (the vector-new block of 4).</summary>
    public EnbNlpNamedValue[]? Moods;
    /// <summary>+0x102C (the vector-new block of +0x1024).</summary>
    public EnbNlpNamedValue[]? Banims;

    /// <summary>vt+8 0078F730.</summary>
    public int GetGender() => Gender;
    /// <summary>vt+0xC 0078F750: +0x1004.</summary>
    public byte[]? GetFileName() => FileName;
    /// <summary>vt+0x10 0078F770: +0x1008.</summary>
    public byte[]? GetLabel() => Label;
    /// <summary>vt+0x14 0078F790: +0x100C.</summary>
    public byte[]? GetDesc() => Desc;
    /// <summary>vt+0x24 0078F810: 4 (the mood count).</summary>
    public int GetMoodCount() => 4;

    /// <summary>vt+0x28 0078FBB0(name) (thiscall RET 4): for i 0..3 _stricmp (CompareStringsCaseInsensitive) of the name and
    /// +0x1028's entry i's name equal -> its +4 (MoodNumber); else -1. No moods faults as in retail.</summary>
    public int FindMood(ReadOnlySpan<byte> name)
    {
        int i = 0;
        do
        {
            if (EnbNlpCrt.Stricmp(name, Moods![i].Name) == 0)
                return Moods[i].Value;
            i++;
        } while (i < 4);
        return -1;
    }

    /// <summary>vt+0x18 0078F7B0 (thunk 00413B06): +0x1018.</summary>
    public int GetSpeechDelay() => SpeechDelay;
    /// <summary>vt+0x1C 0078F7D0 (thunk 004106AE): +0x101C.</summary>
    public int GetBlinkDelay() => BlinkDelay;
    /// <summary>vt+0x20 0078F7F0.</summary>
    public int GetFidgetDelay() => FidgetDelay;
    /// <summary>vt+0x2C 0078F830.</summary>
    public int GetBanimCount() => BanimCount;

    /// <summary>vt+0x30 0078FC20(tag) (thiscall): c = (char)tolower((char)tag[0]) (00A2704D); the pair at +0x804 + c * 8
    /// (first, count); from entry first + count - 1 of +0x102C down, count entries compared with
    /// CompareStringsCaseInsensitive; the first equal one's index (retail: its address), else -1 (retail: 0).</summary>
    /// <remarks>The tag is 0-terminated, as retail's C string.</remarks>
    public int FindBanim(ReadOnlySpan<byte> tag)
    {
        int c = (sbyte)EnbNlpCrt.ToLower((sbyte)(tag.Length == 0 ? (byte)0 : tag[0]));
        int first = Words[0x200 + c * 2];
        int count = Words[0x200 + c * 2 + 1];
        int at = first + count - 1;
        for (int i = 0; i < count; i++, at--)
            if (EnbNlpCrt.Stricmp(tag, Banims![at].Name) == 0)
                return at;
        return -1;
    }

    /// <summary>vt+0 0078F9F0 (fastcall): +0x1004 freed and 0; +0x1028 and +0x102C each with its elements destroyed
    /// (0078F970 / 0078F990: the name freed) and freed, then 0.</summary>
    public void Clear()
    {
        FileName = null;
        Moods = null;
        Banims = null;
    }

    /// <summary>vt+4 0078FCB0(path) (thiscall): IniDocumentCtorFromFile(path); [HEADER] (00B9DA58): +0x1008 =
    /// DuplicateCString(Label, "", 0x3F), +0x100C = DuplicateCString(Desc 00B7E544, "", 0xFF), +0x1010 = Gender (009CB860,
    /// false), +0x1014 = FidgetDelay (ConfigGetInteger, 0x2D), +0x1018 = SpeechDelay (3), +0x101C = BlinkDelay (0x3C); +0x1028
    /// = four moods: "MOOD-%d" MoodName ("", 0x3F, duplicated) / MoodNumber (0); +0x1024 = the "BANIM-%d" sections from 0
    /// while one exists; +0x102C = that many: Tag (00B9D9E8, "", 0x3F, duplicated), AnimNumber (0) below 0xFF read again, else
    /// 0xFF; sorted (vt+0x2C elements of 8, 00790190 = _stricmp of the names); the index +0x804 cleared (0x200 dwords), then
    /// per tag (while below vt+0x2C) c = tolower(its first char, sign-extended): pair c's count 0 -> its first = the tag;
    /// count + 1; +0x1004 = a copy of the path's file name (_splitpath); the document destroyed; returns 1.</summary>
    public bool Load(IEnbFileFactory files, string path)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, path);
        byte[] header = EnbNlpLexicon.Bytes("HEADER");
        Span<byte> small = stackalloc byte[0x3F];
        Span<byte> large = stackalloc byte[0xFF];
        ini.GetString(header, "Label"u8, ""u8, small);
        Label = EnbNlpCrt.Duplicate(small);
        ini.GetString(header, "Desc"u8, ""u8, large);
        Desc = EnbNlpCrt.Duplicate(large);
        Gender = ini.GetBool(header, "Gender"u8, false) ? 1 : 0;
        FidgetDelay = ini.GetInt(header, "FidgetDelay"u8, 0x2D);
        SpeechDelay = ini.GetInt(header, "SpeechDelay"u8, 3);
        BlinkDelay = ini.GetInt(header, "BlinkDelay"u8, 0x3C);
        Moods = new EnbNlpNamedValue[4];
        for (int i = 0; i < 4; i++)
        {
            byte[] section = EnbNlpLexicon.Bytes("MOOD-" + i);
            ini.GetString(section, "MoodName"u8, ""u8, small);
            Moods[i].Name = EnbNlpCrt.Duplicate(small);
            Moods[i].Value = ini.GetInt(section, "MoodNumber"u8, 0);
        }
        int count = 0;
        while (ini.FindSection(EnbNlpLexicon.Bytes("BANIM-" + count)) is not null) count++;
        BanimCount = count;
        Banims = new EnbNlpNamedValue[BanimCount];
        for (int i = 0; i < BanimCount; i++)
        {
            byte[] section = EnbNlpLexicon.Bytes("BANIM-" + i);
            ini.GetString(section, "Tag"u8, ""u8, small);
            Banims[i].Name = EnbNlpCrt.Duplicate(small);
            int anim = ini.GetInt(section, "AnimNumber"u8, 0) < 0xFF ? ini.GetInt(section, "AnimNumber"u8, 0) : 0xFF;
            Banims[i].Value = anim;
        }
        EnbCrtQsort.Sort<EnbNlpNamedValue>(Banims.AsSpan(0, GetBanimCount()), 8, static (a, b) => EnbNlpCrt.Stricmp(a.Name, b.Name));
        Array.Clear(Words, 0x200, 0x200);
        for (int i = 0; i < GetBanimCount(); i++)
        {
            int c = EnbNlpCrt.ToLower((sbyte)Banims[i].Name![0]);
            int w = 0x200 + c * 2;
            int n = Words[w + 1];
            if (n == 0) Words[w] = i;
            Words[w + 1] = n + 1;
        }
        Span<byte> fname = stackalloc byte[0x100];
        EnbNlpCrt.SplitPathFileName(EnbNlpLexicon.Bytes(path + "\0"), fname);
        FileName = EnbNlpCrt.Duplicate(fname);
        return true;
    }
}

/// <summary>One personality file of the manager (0x188, 00790260): +0 the lowered path (0x100), +0x100 its lowered file
/// name, +0x184 the personality made on first use.</summary>
public sealed class EnbPersonalityEntry
{
    /// <summary>+0..+0x183</summary>
    public readonly byte[] Bytes = new byte[0x184];
    /// <summary>+0x184</summary>
    public EnbNlpPersonality? Personality;

    /// <summary>00790260(path) (thiscall): the path strcpy'd to +0 and lowered (_strlwr 00A27F25); its file name
    /// (_splitpath 00A28CFD) to +0x100 and lowered; the file name again into a stack buffer and strchr '_' of it (the
    /// result unused); +0x184 = 0.</summary>
    public EnbPersonalityEntry(string path)
    {
        EnbNlpCrt.StrCpy(Bytes, EnbNlpLexicon.Bytes(path + "\0"));
        EnbNlpCrt.StrLwr(Bytes);
        EnbNlpCrt.SplitPathFileName(Bytes, Bytes.AsSpan(0x100));
        EnbNlpCrt.StrLwr(Bytes.AsSpan(0x100));
        Personality = null;
    }

    /// <summary>The path at +0.</summary>
    public string Path => System.Text.Encoding.Latin1.GetString(Bytes, 0, EnbNlpCrt.StrLen(Bytes));

    /// <summary>00790360 (fastcall): no +0x184 -> a 0x1030 personality (vtable 00B04A40, +0x1028 = 0, +0x1004 = 0,
    /// +0x102C = 0) at +0x184; its vt+4 of this entry (the path at +0) fails and its vt+4 of
    /// "personalities\Personality00.ini" (00B9DA60) fails -> it is destroyed inline (+0x1004, +0x1028 / +0x102C with
    /// their elements, +0x1008, +0x100C freed, then the block), +0x184 = 0 and 0. Returns +0x184.</summary>
    public EnbNlpPersonality? GetPersonality(IEnbFileFactory files)
    {
        if (Personality is null)
        {
            Personality = new EnbNlpPersonality();
            if (!Personality.Load(files, Path) && !Personality.Load(files, "personalities\\Personality00.ini"))
            {
                Personality.Clear();
                Personality.Label = null;
                Personality.Desc = null;
                Personality = null;
                return null;
            }
        }
        return Personality;
    }
}

/// <summary>00791400(text, out, max) (thiscall on [00BE856C] + 0x10, which no callee reads; RET 0xC, callees) and its
/// callees: the text's mouth-shape codes.</summary>
public static class EnbNlpTextSounds
{
    /// <summary>00791400: a 0x400-byte stack buffer zeroed (REP STOSD 0x100); the length (REPNE SCASB) capped at 0x3FF;
    /// strncpy (00A26770) into the buffer; _strlwr 00A27F25 (C locale); prev = 0, last = -1, n = 0. While the byte at p
    /// is not 0: codes c0 / c1 and the step from 007917B0 (the letter groups); none -> c0 = 0xB, c1 = -1, step 1 and by
    /// the letter (jump table 0079167C, MOVSX - 'a', above 0x19 none): a 00791880, b / m / p 9, c / g / k / q 0xC, d
    /// 0xB, e 00791970, f / v 7, i 00791B00, j 8, l 0xA, n 0xD, o 00791BF0, r 6, s 00791E50, t ("tch" 8 step 3, "th"
    /// 0xA step 2), u 00791F80, w 4, x 0xC and 0xE, z 0xE (each callee given p and prev). Then c0, c1 in turn: not
    /// negative and not last -> last = it, out[n++] = it, n at max -> n. prev = p[step - 1], p += step. n.</summary>
    public static int Parse(ReadOnlySpan<byte> text, Span<int> output, int max)
    {
        Span<byte> buffer = stackalloc byte[0x400];
        buffer.Clear();
        int length = EnbNlpCrt.StrLen(text);
        if (length >= 0x3FF) length = 0x3FF;
        text[..length].CopyTo(buffer);
        EnbNlpCrt.StrLwr(buffer);
        byte prev = 0;
        int last = -1, n = 0, p = 0;
        Span<int> codes = stackalloc int[2];
        codes.Clear();
        while (buffer[0] != 0 && At(buffer, p, last) != 0)
        {
            int step = Group(buffer, p, codes);
            if (step == 0)
            {
                codes[1] = -1;
                codes[0] = 0xB;
                step = 1;
                switch ((sbyte)buffer[p] - 0x61 is var letter && (uint)letter <= 0x19 ? (char)(letter + 'a') : '\0')
                {
                    case 'a': step = LetterA(buffer, p, prev, last, codes); break;
                    case 'b': case 'm': case 'p': codes[0] = 9; break;
                    case 'c': case 'g': case 'k': case 'q': codes[0] = 0xC; break;
                    case 'd': codes[0] = 0xB; break;
                    case 'e': step = LetterE(buffer, p, prev, last, codes); break;
                    case 'f': case 'v': codes[0] = 7; break;
                    case 'i': step = LetterI(buffer, p, prev, last, codes); break;
                    case 'j': codes[0] = 8; break;
                    case 'l': codes[0] = 0xA; break;
                    case 'n': codes[0] = 0xD; break;
                    case 'o': step = LetterO(buffer, p, last, codes); break;
                    case 'r': codes[0] = 6; break;
                    case 's': step = LetterS(buffer, p, last, codes); break;
                    case 't':
                        codes[0] = 0xB;
                        step = 1;
                        if (At(buffer, p + 1, last) == 'c')
                        {
                            if (At(buffer, p + 2, last) == 'h') { codes[0] = 8; step = 3; }
                        }
                        else if (At(buffer, p + 1, last) == 'h') { codes[0] = 0xA; step = 2; }
                        break;
                    case 'u': step = LetterU(buffer, p, last, codes); break;
                    case 'w': codes[0] = 4; break;
                    case 'x': codes[0] = 0xC; codes[1] = 0xE; break;
                    case 'z': codes[0] = 0xE; break;
                }
            }
            for (int i = 0; i < 2; i++)
            {
                int code = codes[i];
                if (code >= 0 && code != last)
                {
                    last = code;
                    output[n] = code;
                    n++;
                    if (n >= max) return n;
                }
            }
            prev = At(buffer, p + step - 1, last);
            p += step;
        }
        return n;
    }

    /// <summary>A byte of the stack buffer at p. Below it (p[-2], p[-1] at the buffer's start) lie the high bytes of
    /// retail's last-code dword ([ESP+0x20]); past its 0x400 bytes the saved registers, read as 0 (only a
    /// 0x3FF-letter text reaches them). 00791400's this is not used by the parse.</summary>
    private static byte At(ReadOnlySpan<byte> buffer, int p, int last)
        => p >= 0 ? (p < buffer.Length ? buffer[p] : (byte)0) : (byte)(last >> (p == -1 ? 24 : 16));

    private static bool Vowel(byte c) => c is (byte)'a' or (byte)'e' or (byte)'i' or (byte)'o' or (byte)'u';

    /// <summary>_strnicmp 00A3EE70 in the C locale: up to count bytes, stopping at a 0 in either, 'A'..'Z' folded; 0 when
    /// equal.</summary>
    private static bool Strnicmp(ReadOnlySpan<byte> buffer, int p, int last, ReadOnlySpan<byte> text, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int a = At(buffer, p + i, last), b = i < text.Length ? text[i] : 0;
            if (a == 0 || b == 0) return a == b;
            if (a is >= 'A' and <= 'Z') a += 0x20;
            if (b is >= 'A' and <= 'Z') b += 0x20;
            if (a != b) return false;
        }
        return true;
    }

    /// <summary>007917B0(p, text, codes): c = (sbyte)tolower((sbyte)*p) - 'a'; 0..25: the index pair c (00BE8570:
    /// first, count); from entry first + count - 1 of 00B9DAB8 down, count entries: its text's length l and
    /// _strnicmp(p, text, l) == 0 -> c0 / c1 = its code's bytes 0 / 1 (MOVSX), l. Else 0.</summary>
    private static int Group(ReadOnlySpan<byte> buffer, int p, Span<int> codes)
    {
        int c = (sbyte)EnbNlpCrt.ToLower((sbyte)buffer[p]) - 0x61;
        if (c < 0 || c >= 0x1A) return 0;
        int count = EnbNlpLetterGroups.Index[c * 2 + 1];
        int at = EnbNlpLetterGroups.Index[c * 2] + count - 1;
        for (int i = 0; i < count; i++, at--)
        {
            var (groupText, code) = EnbNlpLetterGroups.Table[at];
            int l = EnbNlpCrt.StrLen(groupText);
            if (Strnicmp(buffer, p, 0, groupText, l))
            {
                codes[0] = (sbyte)code;
                codes[1] = (sbyte)(code >> 8);
                return l;
            }
        }
        return 0;
    }

    /// <summary>00791880(p, prev, codes): (0xB, -1), step 1. p[1] not a vowel: p[2] a vowel -> c1 = 1; else c0 = 0.
    /// Else step 2: 'i' -> c1 = 1, p[2] 's' -> c0 = 0; 'o' -> c1 = 1; 'u' -> prev 'g' c1 = 1, prev 'l' c0 = 0, else c0 =
    /// 0 and prev 's' c1 = 4; 'a' / 'e' as they are.</summary>
    private static int LetterA(ReadOnlySpan<byte> b, int p, byte prev, int last, Span<int> codes)
    {
        codes[0] = 0xB;
        codes[1] = -1;
        byte c1 = At(b, p + 1, last);
        if (c1 == 0 || !Vowel(c1))
        {
            byte c2 = At(b, p + 2, last);
            if (c2 != 0 && Vowel(c2)) { codes[1] = 1; return 1; }
            codes[0] = 0;
            return 1;
        }
        if (c1 == 'i')
        {
            codes[1] = 1;
            if (At(b, p + 2, last) != 's') return 2;
            codes[0] = 0;
            return 2;
        }
        if (c1 == 'o') { codes[1] = 1; return 2; }
        if (c1 != 'u') return 2;
        if (prev == 'g') { codes[1] = 1; return 2; }
        if (prev == 'l') { codes[0] = 0; return 2; }
        codes[0] = 0;
        if (prev != 's') return 2;
        codes[1] = 4;
        return 2;
    }

    /// <summary>00791970(p, prev, codes): (1, -1), step 1. p[1] not a vowel: prev not 'b' and p[1] not 0 -> c0 = 4, else
    /// c0 = 1. Else step 2: 'a' with p[2] 'u' -> (1, 4) step 3; 'i': prev 'h' -> (0, 1), p[2] 'g' -> (0xB, 1), else c0 =
    /// p[2] != 'z' ? 2 : 1; 'o' -> c0 = prev != 'p' ? 11 : 1; 'u' -> c0 = 4.</summary>
    private static int LetterE(ReadOnlySpan<byte> b, int p, byte prev, int last, Span<int> codes)
    {
        codes[1] = -1;
        codes[0] = 1;
        byte c1 = At(b, p + 1, last);
        if (c1 == 0 || !Vowel(c1))
        {
            if (prev != 'b' && c1 != 0) { codes[0] = 4; return 1; }
            codes[0] = 1;
            return 1;
        }
        switch (c1)
        {
            case (byte)'a':
                if (At(b, p + 2, last) == 'u') { codes[0] = 1; codes[1] = 4; return 3; }
                break;
            case (byte)'i':
                if (prev == 'h') { codes[0] = 0; codes[1] = 1; return 2; }
                if (At(b, p + 2, last) == 'g') { codes[0] = 0xB; codes[1] = 1; return 2; }
                codes[0] = At(b, p + 2, last) != 'z' ? 2 : 1;
                return 2;
            case (byte)'o':
                codes[0] = prev != 'p' ? 11 : 1;
                return 2;
            case (byte)'u':
                codes[0] = 4;
                return 2;
        }
        return 2;
    }

    /// <summary>00791B00(p, prev, codes): (2, -1), step 1. p[1] a vowel: (0xB, -1), step 2; 'e': p[2] 0 and prev 'l' ->
    /// (0, 1); p[2] not 'u' / 'w' -> c0 = 1; else c0 = 4, step 3. 'o' -> c0 = 1.</summary>
    private static int LetterI(ReadOnlySpan<byte> b, int p, byte prev, int last, Span<int> codes)
    {
        codes[0] = 2;
        codes[1] = -1;
        byte c1 = At(b, p + 1, last);
        if (c1 == 0 || !Vowel(c1))
        {
            codes[0] = 2;
            codes[1] = -1;
            return 1;
        }
        codes[0] = 0xB;
        codes[1] = -1;
        if (c1 == 'e')
        {
            byte c2 = At(b, p + 2, last);
            if (c2 == 0 && prev == 'l') { codes[0] = 0; codes[1] = 1; return 2; }
            if (c2 != 'u' && c2 != 'w') { codes[0] = 1; return 2; }
            codes[0] = 4;
            return 3;
        }
        if (c1 == 'o') codes[0] = 1;
        return 2;
    }

    /// <summary>00791BF0(p, prev, codes): (3, -1), step 1. p[1] a vowel: (5, -1), step 2; 'a': p[-2] 'b' and p[-1] 'r'
    /// -> c0 = 5, else (3, 4); 'e': c0 = 4, p[-1] 'd' and p[2] 's' -> 5, p[-2] 'p' and p[-1] 'h' -> 1; 'i' -> (5, 1);
    /// 'o' -> 4; 'u': c0 = 4, p[-2] 't': p[-1] 'r' -> 5, p[-1] 'h' -> strncmp(p + 2, "ght" 00B9DC80, 3) == 0 -> 5 step
    /// 5 (else step 2); p[2] 'r' -> 0xB step 3. p[1] another letter: p[2] a vowel -> (4, -1), else (3, -1).</summary>
    private static int LetterO(ReadOnlySpan<byte> b, int p, int last, Span<int> codes)
    {
        codes[0] = 3;
        codes[1] = -1;
        byte c1 = At(b, p + 1, last);
        if (c1 == 0) return 1;
        if (!Vowel(c1))
        {
            byte c2 = At(b, p + 2, last);
            if (c2 != 0 && Vowel(c2)) { codes[0] = 4; codes[1] = -1; return 1; }
            codes[0] = 3;
            codes[1] = -1;
            return 1;
        }
        codes[0] = 5;
        codes[1] = -1;
        switch (c1)
        {
            case (byte)'a':
                if (At(b, p - 2, last) == 'b' && At(b, p - 1, last) == 'r') { codes[0] = 5; return 2; }
                codes[0] = 3;
                codes[1] = 4;
                return 2;
            case (byte)'e':
                codes[0] = 4;
                if (At(b, p - 1, last) == 'd' && At(b, p + 2, last) == 's') { codes[0] = 5; return 2; }
                if (At(b, p - 2, last) == 'p' && At(b, p - 1, last) == 'h') { codes[0] = 1; return 2; }
                break;
            case (byte)'i':
                codes[0] = 5;
                codes[1] = 1;
                return 2;
            case (byte)'o':
                codes[0] = 4;
                return 2;
            case (byte)'u':
                codes[0] = 4;
                if (At(b, p - 2, last) == 't')
                {
                    if (At(b, p - 1, last) == 'r') { codes[0] = 5; return 2; }
                    if (At(b, p - 1, last) == 'h')
                    {
                        if (!StrNCmp(b, p + 2, last, "ght"u8)) return 2;
                        codes[0] = 5;
                        return 5;
                    }
                }
                if (At(b, p + 2, last) == 'r') { codes[0] = 0xB; return 3; }
                break;
        }
        return 2;
    }

    /// <summary>strncmp 3 against a 3-letter literal: equal up to 3 bytes or a shared 0.</summary>
    private static bool StrNCmp(ReadOnlySpan<byte> b, int p, int last, ReadOnlySpan<byte> text)
    {
        for (int i = 0; i < 3; i++)
        {
            byte a = At(b, p + i, last);
            if (a != text[i]) return false;
            if (a == 0) return true;
        }
        return true;
    }

    /// <summary>00791E50(p, prev, codes): (0xE, -1); p[1] 'h' / 'u' -> c0 = 8; 'c': p[2] 'h' -> (8, 0xB) step 3, else c0
    /// = 0xB step 2; strncmp(p + 1, "eou" 00B9DC84, 3) == 0 -> c0 = 8 step 4. Step 1.</summary>
    private static int LetterS(ReadOnlySpan<byte> b, int p, int last, Span<int> codes)
    {
        codes[0] = 0xE;
        codes[1] = -1;
        byte c1 = At(b, p + 1, last);
        if (c1 == 'h' || c1 == 'u')
            codes[0] = 8;
        else if (c1 == 'c')
        {
            if (At(b, p + 2, last) == 'h') { codes[0] = 8; codes[1] = 0xB; return 3; }
            codes[0] = 0xB;
            return 2;
        }
        else if (StrNCmp(b, p + 1, last, "eou"u8))
        {
            codes[0] = 8;
            return 4;
        }
        return 1;
    }

    /// <summary>00791F80(p, prev, codes): c0 = 5 (c1 as the caller left it), step 1. p[1] not a vowel: p[2] not 0 and
    /// not a vowel -> (5, -1). Else step 2; 'e' / 'i' -> (4, -1).</summary>
    private static int LetterU(ReadOnlySpan<byte> b, int p, int last, Span<int> codes)
    {
        codes[0] = 5;
        byte c1 = At(b, p + 1, last);
        if (c1 == 0 || !Vowel(c1))
        {
            byte c2 = At(b, p + 2, last);
            if (c2 != 0 && !Vowel(c2)) { codes[0] = 5; codes[1] = -1; }
            return 1;
        }
        if (c1 == 'e' || c1 == 'i') { codes[0] = 4; codes[1] = -1; }
        return 2;
    }
}

/// <summary>The letter-group table 00B9DAB8 (35 entries of 8: the group's text, its code) and its first-letter index
/// 00BE8570 (26 pairs for 'a'..'z': the first entry, the count), as 00791310 sorts and indexes them.</summary>
public static class EnbNlpLetterGroups
{
    public const uint TableVa = 0x00B9DAB8;
    private const int TableLength = 0x23 * 8;
    private const string TableSha256 = "bb46dbf29ac6c5ab43f6d64a7ee5232a6dc3158e77ae84c961b5c6389c00cbeb";

    /// <summary>The strings the entries point at: 00B757F8 (0x34 bytes: "eight" .. "one") and 00B9DC08 (0x78 bytes:
    /// "ne" .. "air"), each sha256 checked.</summary>
    private static readonly (uint Va, int Length, string Sha256)[] TextBlocks =
    [
        (0x00B757F8, 0x34, "e4a348c54079b0cc3e234badaa0ae0945c19968f49304f1053e1fb17f7e9b530"),
        (0x00B9DC08, 0x78, "0ac15bf2919a996a4956ef0d4fa5a8408f732786dafb824dc9426c43d97d73ae"),
    ];

    private static (byte[] Text, int Code)[]? s_table;

    /// <summary>00B9DAB8 in the process: read from the installed client.exe the first time (as the client holds it before
    /// the sort), then sorted in place by every <see cref="Build"/> as 00791310 sorts the client's own data.</summary>
    public static (byte[] Text, int Code)[] Table => LazyInitializer.EnsureInitialized(ref s_table, static () => Load(
        EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("00791310: no installed client.exe to read the letter-group table 00B9DAB8 from")));

    /// <summary>The 0x23 entries of 8 at 00B9DAB8 (the text pointer, the code) of the client executable, the texts
    /// read up to their 0 from the two string blocks. Entries 1 and 19 point at the same "ar" (00B9DC78) and share
    /// one array.</summary>
    public static (byte[] Text, int Code)[] Load(string clientExecutablePath)
    {
        byte[] table = EnbClientImage.Read(clientExecutablePath, TableVa, TableLength, TableSha256, "the letter-group table");
        var blocks = new byte[TextBlocks.Length][];
        for (int b = 0; b < TextBlocks.Length; b++)
            blocks[b] = EnbClientImage.Read(clientExecutablePath, TextBlocks[b].Va, TextBlocks[b].Length, TextBlocks[b].Sha256, "the letter-group strings");
        var result = new (byte[] Text, int Code)[0x23];
        var byPointer = new Dictionary<uint, byte[]>();
        for (int i = 0; i < 0x23; i++)
        {
            uint pointer = BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(i * 8));
            if (!byPointer.TryGetValue(pointer, out var text))
            {
                int b = 0;
                while (pointer < TextBlocks[b].Va || pointer >= TextBlocks[b].Va + (uint)TextBlocks[b].Length) b++;
                var span = blocks[b].AsSpan((int)(pointer - TextBlocks[b].Va));
                text = span[..span.IndexOf((byte)0)].ToArray();
                byPointer[pointer] = text;
            }
            result[i] = (text, BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(i * 8 + 4)));
        }
        return result;
    }

    /// <summary>00BE8570: 0x34 dwords.</summary>
    public static readonly int[] Index = new int[0x34];

    /// <summary>00791310 (fastcall, returns its argument): the table sorted (SortArrayWithComparator, 0x23, 8, 007913B0 =
    /// strcmp of the texts: unsigned bytes, -1 / 0 / 1); the index cleared; per entry c = tolower(its first char,
    /// sign-extended) - 'a', for 0..25: pair c's count 0 -> its first = the entry; count + 1.</summary>
    public static void Build()
    {
        EnbCrtQsort.Sort<(byte[] Text, int Code)>(Table.AsSpan(), 8, static (a, b) => StrCmp(a.Text, b.Text));
        Array.Clear(Index);
        for (int i = 0; i < 0x23; i++)
        {
            int c = EnbNlpCrt.ToLower((sbyte)Table[i].Text[0]) - 'a';
            if (c >= 0 && c < 0x1A)
            {
                if (Index[c * 2 + 1] == 0) Index[c * 2] = i;
                Index[c * 2 + 1]++;
            }
        }
    }

    /// <summary>007913B0: the texts compared byte by byte unsigned (two at a time); equal to the end -> 0, else -1 / 1.</summary>
    public static int StrCmp(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        for (int i = 0; ; i++)
        {
            byte x = i < a.Length ? a[i] : (byte)0, y = i < b.Length ? b[i] : (byte)0;
            if (x != y) return x < y ? -1 : 1;
            if (x == 0) return 0;
        }
    }
}

/// <summary>The personality manager (0x14, 00790560; DAT_00BE856C): +0 the allocator byte, +4..+0xC the vector of
/// entries, +0x10 the letter-group holder.</summary>
public sealed class EnbPersonalityManager
{
    /// <summary>DAT_00BE856C, set by 00790940 (RunClient 0052752D).</summary>
    public static EnbPersonalityManager? Current;

    /// <summary>00790940(manager) (cdecl): DAT_00BE856C = it.</summary>
    public static void SetCurrent(EnbPersonalityManager? manager) => Current = manager;

    /// <summary>The file factory the documents read through (PTR_00BC77DC).</summary>
    public readonly IEnbFileFactory Files;
    /// <summary>+0: retail copies an unset stack byte here; nothing in the call wrote it, so 0.</summary>
    public byte Allocator;
    /// <summary>+4..+0xC</summary>
    public readonly EnbStdVector<EnbPersonalityEntry?> Entries = new();

    /// <summary>00790560 (fastcall): +0 the unset byte, the empty vector; 00791310 on +0x10; then from 0:
    /// "%sPersonality%02d.ini" (00B9DA88) of "personalities\" (00B9DAA4) and the number (SnprintfToBuffer, 0x100) read
    /// (IniDocumentCtorFromFile); not loaded (009C7B10) -> stop; else a 0x188 entry 00790260 of the name pushed at the end
    /// (the vector grows to size + max(size, 1)); the document destroyed.</summary>
    public EnbPersonalityManager(IEnbFileFactory files)
    {
        Files = files;
        Allocator = 0;
        EnbNlpLetterGroups.Build();
        for (int i = 0; ; i++)
        {
            string name = "personalities\\Personality" + EnbNlpCrt.D2(i) + ".ini";
            using var ini = new EnbIniClass();
            ini.LoadFile(files, name);
            if (!ini.IsLoaded) break;
            Entries.PushBack(new EnbPersonalityEntry(name));
        }
    }

    /// <summary>00790D40(index) (thiscall RET 4): the size (0 without storage); index below it and not negative
    /// with a non-null entry -> its 00790360; else 0.</summary>
    public EnbNlpPersonality? GetPersonality(int index)
    {
        int size = Entries.Capacity == 0 ? 0 : Entries.Count;
        if (index < size && index > -1 && Entries[index] is { } entry)
            return entry.GetPersonality(Files);
        return null;
    }
}

/// <summary>The player NLP object (0x14, 0078EB50; vtable 00B04A2C: vt+0 Init 0078EC00, vt+4 ParseText 0078F690, vt+8
/// Release 0078ECC0, vt+0xC NextWord 0078ED30): +4 initialised, +8 = -1, +0xC the personality, +0x10 the lexicon.</summary>
public sealed unsafe class EnbPlayerNlp
{
    /// <summary>vt+4 0078F690(text, length, mood, stream) (thiscall RET 0x10): the trace "Parsing Text '%s'"
    /// (00B9D9C0) and the rule (00B9D690); ProcessTextForMoodAndGestures (thunk 00402C93) with the lexicon
    /// +0x10.</summary>
    public void ParseText(byte[]? text, int length, ref int mood, EnbChatEditStream stream)
    {
        EnbNlpCrt.Trace("Parsing Text '%s'\n");
        EnbNlpCrt.Trace("------------------------------------------------------\n");
        ProcessTextForMoodAndGestures(text, length, Lexicon, ref mood, stream);
    }

    /// <summary>ProcessTextForMoodAndGestures 0078F050(text, length, lexicon, mood, stream) (thiscall RET 0x14): no text
    /// -> trace (00B9D994). A length not below strlen(text) becomes it. Not initialised (+4) or no lexicon (+0x10) ->
    /// stream vt+0x20(1, 0, text, length) and the traces. Else from p = the text, the segment start s = p, n = 0, while p
    /// - text &lt; length: '.', '!', '?', ',' -> a block AllocateMemory(n + 2) of strncpy(s, n), a 0 and strncat(p, 1); n
    /// 0 -> vt+0x20(1, 0, block, 1), else vt+0x20(1, 0078EEF0(s, n), block, n + 1); the block freed; p + 1, s = p, n = 0.
    /// '/' -> L = strchr(p, ' ') - p + 1 (none: strlen(p)); a 0x40 stack word of strncpy(p + 1, min(L - 1, 0x3F)), a 0, a
    /// last ' ' cut; the personality's vt+0x30 of it: none -> its vt+0x28: below 0 -> p + L, n + L and on; else the
    /// segment (when it holds a byte not 0 / ' ') vt+0x20(1, 0078EEF0(s, n), s, n), *mood = it, the traces, vt+0x20(0,
    /// the mood, 0, 0). A tag -> the segment likewise, the traces, vt+0x20(2, its AnimNumber, 0, 0). Then p + L, n = 0, s
    /// = p. Any other byte -> lexicon 0078E980(p): none -> k = vt+0xC(p, end) - p (none: strlen(p)), k not 0 -> n + k, p
    /// + k. A phrase (length l): the context = vt+0xC(p + l, end) found ? (p at the text ? 0 Begin: 1 Middle): (p at the
    /// text ? 3 Alone: 2 End); its string at +0x80 + 0x20 * context; _stricmp with "none" (00B75DC8) 0 or the
    /// personality's vt+0x30 none -> trace (00B9D8D0), the vt+0xC step as above; else vt+0x30 again, p + l, n + l, n not
    /// 0 -> vt+0x20(1, the tag's AnimNumber, s, n); s = p, n = 0; the rule traced. After the loop n not 0 -> vt+0x20(1,
    /// 0078EEF0(s, n), s, n). The value bytes are pushed as dwords whose upper bytes vt+0x20 never reads.</summary>
    public void ProcessTextForMoodAndGestures(byte[]? text, int length, EnbNlpLexicon? lexicon, ref int mood, EnbChatEditStream stream)
    {
        if (text is null)
        {
            EnbNlpCrt.Trace("NLP error: null input!\n");
            return;
        }
        if (length >= EnbNlpCrt.StrLen(text))
            length = EnbNlpCrt.StrLen(text);
        fixed (byte* t = text)
        {
            if (Initialized == 0 || Lexicon is null)
            {
                stream.Add(1, 0, t, (short)length);
                if (Initialized == 0) EnbNlpCrt.Trace("NLP error: not initialized!\n");
                if (Lexicon is null) EnbNlpCrt.Trace("NLP error: null lexicon!\n");
                return;
            }
            int count = 0;
            int end = length;
            int segment = 0;
            int p = 0;
            // [ESP+0x30]: the 0x40-byte stack word of the '/' case; its bytes past the written ones are never read.
            Span<byte> word = stackalloc byte[0x40];
            if (length <= 0) return;
            do
            {
                byte c = text[p];
                if (c == '.' || c == '!' || c == '?' || c == ',')
                {
                    byte* block = (byte*)NativeMemory.Alloc((nuint)(count + 2));
                    var blockSpan = new Span<byte>(block, count + 2);
                    EnbNlpCrt.StrNCpy(blockSpan, text.AsSpan(segment), count);
                    block[count] = 0;
                    int at = EnbNlpCrt.StrLen(blockSpan);
                    if (text[p] != 0) { block[at] = text[p]; at++; }
                    block[at] = 0;
                    if (count != 0)
                    {
                        byte value = (byte)SegmentTalkAnim(text, segment, count);
                        count++;
                        stream.Add(1, value, block, (short)count);
                    }
                    else
                        stream.Add(1, 0, block, 1);
                    NativeMemory.Free(block);
                    p++;
                    segment = p;
                    count = 0;
                }
                else if (c == '/')
                {
                    int space = text.AsSpan(p, EnbNlpCrt.StrLen(text.AsSpan(p))).IndexOf((byte)' ');
                    int span = space >= 0 ? space + 1 : EnbNlpCrt.StrLen(text.AsSpan(p));
                    int n = span - 1;
                    if (n >= 0x3F) n = 0x3F;
                    EnbNlpCrt.StrNCpy(word, text.AsSpan(p + 1), n);
                    word[n] = 0;
                    // n 0 reads [ESP+0x2F], the high byte of the [ESP+0x2C] slot only ever written as a byte: 0.
                    if (n > 0 && word[n - 1] == ' ') word[n - 1] = 0;
                    var personality = Personality!;
                    int tag = personality.FindBanim(word);
                    if (tag < 0)
                    {
                        int found = personality.FindMood(word);
                        if (found < 0)
                        {
                            p += span;
                            count += span;
                            continue;
                        }
                        SegmentText(text, t, segment, count, stream);
                        mood = found;
                        EnbNlpCrt.Trace("NLP: Changing Mood to ( %d ) \n");
                        EnbNlpCrt.Trace("------------------------------------------------------\n");
                        stream.Add(0, (byte)mood, null, 0);
                    }
                    else
                    {
                        SegmentText(text, t, segment, count, stream);
                        EnbNlpCrt.Trace("NLP: Manual Gesture for action %s is ( %s ) \n");
                        EnbNlpCrt.Trace("------------------------------------------------------\n");
                        stream.Add(2, (byte)personality.Banims![tag].Value, null, 0);
                    }
                    p += span;
                    count = 0;
                    segment = p;
                }
                else
                {
                    int entry = lexicon!.Find(text, p);
                    if (entry < 0)
                    {
                        int step = WordStep(text, p, end);
                        if (step != 0)
                        {
                            count += step;
                            p += step;
                        }
                    }
                    else
                    {
                        ReadOnlySpan<byte> all = lexicon!.Entries!.GetSpan();
                        int phrase = EnbNlpCrt.StrLen(all[(entry * 0x120)..]);
                        int context;
                        if (p == 0)
                            context = NextWord(text, p + phrase, end) != -1 ? 0 : 3;
                        else
                            context = NextWord(text, p + phrase, end) != -1 ? 1 : 2;
                        var gesture = all[(entry * 0x120 + (context + 4) * 0x20)..];
                        int tag;
                        if (EnbNlpCrt.Stricmp(gesture, "none\0"u8) == 0 || Personality!.FindBanim(gesture) < 0)
                        {
                            EnbNlpCrt.Trace("NLP: No Gesture for phrase in the context or Personality's body anim is missing.\n");
                            int step = WordStep(text, p, end);
                            if (step != 0)
                            {
                                count += step;
                                p += step;
                            }
                        }
                        else
                        {
                            tag = Personality.FindBanim(gesture);
                            p += phrase;
                            count += phrase;
                            if (count != 0)
                                stream.Add(1, (byte)Personality.Banims![tag].Value, t + segment, (short)count);
                            segment = p;
                            count = 0;
                        }
                        EnbNlpCrt.Trace("------------------------------------------------------\n");
                    }
                }
            } while (p < length);
            if (count != 0)
            {
                byte value = (byte)SegmentTalkAnim(text, segment, count);
                stream.Add(1, value, t + segment, (short)count);
            }
        }
    }

    /// <summary>The segment before a '/' word: its first byte not 0 / ' ' -> vt+0x20(1, 0078EEF0(s, n), s, n).</summary>
    private void SegmentText(byte[] text, byte* t, int segment, int count, EnbChatEditStream stream)
    {
        for (int i = 0; i < count; i++)
        {
            if (text[segment + i] != 0 && text[segment + i] != ' ')
            {
                byte value = (byte)SegmentTalkAnim(text, segment, count);
                stream.Add(1, value, t + segment, (short)count);
                break;
            }
        }
    }

    /// <summary>vt+0xC(p, end) - p, or strlen(p) when it finds none.</summary>
    private int WordStep(byte[] text, int p, int end)
    {
        int q = NextWord(text, p, end);
        return q != -1 ? q - p : EnbNlpCrt.StrLen(text.AsSpan(p));
    }

    /// <summary>0078EEF0(text, length) (thiscall RET 8, thunk 0040289C): no personality (+0xC) -&gt; 0. A block
    /// AllocateMemory(length + 1) of strncpy and a 0; s = the personality's vt+0x18 (SpeechDelay); n = 00791400(block, a
    /// 0x100-int stack array, 0xFF) (ECX = DAT_00BE856C + 0x10, which the parse never reads); the block freed; pick = 5,
    /// for i 0..4 the first signed threshold of 00B9D668 above (n + 3) * s gives i + 1; 009D0000(00BDBB84, 0, 10) below 3
    /// -&gt; "talk%d" (00B9D874), else "idle_talk%d" (00B9D864), _snprintf into a 0x40 stack buffer; the personality's
    /// vt+0x30 of it; none -&gt; ReportAssertionFailure("body_anim", nlp.cpp, 0x1C6) and the read of its +4 faults as in
    /// retail; else its +4 (the AnimNumber).</summary>
    public int SegmentTalkAnim(byte[] text, int start, int length)
    {
        var personality = Personality;
        if (personality is null) return 0;
        byte* block = (byte*)NativeMemory.Alloc((nuint)(length + 1));
        var blockSpan = new Span<byte>(block, length + 1);
        EnbNlpCrt.StrNCpy(blockSpan, text.AsSpan(start), length);
        block[length] = 0;
        int speech = personality.GetSpeechDelay();
        Span<int> sounds = stackalloc int[0x100];
        int n = EnbNlpTextSounds.Parse(blockSpan, sounds, 0xFF);
        NativeMemory.Free(block);
        int frames = (n + 3) * speech;
        var thresholds = TalkThresholds;
        int pick = 5;
        for (int i = 0; i < 5; i++)
        {
            if (frames < (sbyte)thresholds[i])
            {
                pick = i + 1;
                break;
            }
        }
        ReadOnlySpan<byte> format = EnbGameRandom.Bdbb84.Pick(0, 10) < 3 ? "talk"u8 : "idle_talk"u8;
        Span<byte> tag = stackalloc byte[0x40];
        format.CopyTo(tag);
        System.Buffers.Text.Utf8Formatter.TryFormat(pick, tag[format.Length..], out int digits);
        tag[format.Length + digits] = 0;
        int found = personality.FindBanim(tag);
        if (found < 0)
            EnbRetailReport.ReportAssertionFailure(0x00B9D82C, 0x00B9D838, 0x1C6);
        return personality.Banims![found].Value;
    }
    /// <summary>+4</summary>
    public byte Initialized;
    /// <summary>+8</summary>
    public int F8 = -1;
    /// <summary>+0xC</summary>
    public EnbNlpPersonality? Personality;
    /// <summary>+0x10</summary>
    public EnbNlpLexicon? Lexicon;

    /// <summary>0078F640(tag) (thiscall RET 4): the personality's (+0xC) vt+0x30 (0078FC20) of the tag; none ->
    /// ReportFailIfTriggered("!body_anim" 00B9D9B0, nlp.cpp 00B9D838, 0x2C4) and 0; else the entry's +4 (its
    /// AnimNumber). No personality faults on the vt+0x30 call as in retail.</summary>
    public int GetBodyAnimNumber(ReadOnlySpan<byte> tag)
    {
        var personality = Personality!;
        int found = personality.FindBanim(tag);
        if (found < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D9B0, 0x00B9D838, 0x2C4);
            return 0;
        }
        return personality.Banims![found].Value;
    }

    /// <summary>0078EE00(frames, sitting) (thiscall RET 8): no personality (+0xC) -&gt; 0. n = 5; for i 0..4 the first
    /// threshold of 00B9D668 (signed bytes) above the frames gives n = i + 1. Sitting -&gt; "sit_talk%d" (00B9D87C); else
    /// 009D0000(00BDBB84, 0, 10) below 3 -&gt; "talk%d" (00B9D874), else "idle_talk%d" (00B9D864); FormatStringToBuffer of n
    /// into a 0x40 stack buffer; the personality's vt+0x30 (0078FC20) of it; none -&gt; ReportAssertionFailure("body_anim"
    /// 00B9D82C, nlp.cpp 00B9D838, 0x19D) and the read of its +4 faults as in retail; else the entry's +4 (its
    /// AnimNumber).</summary>
    public int TalkAnimNumber(int frames, bool sitting)
    {
        if (Personality is null) return 0;
        var thresholds = TalkThresholds;
        int n = 5;
        for (int i = 0; i < 5; i++)
        {
            if (frames < (sbyte)thresholds[i])
            {
                n = i + 1;
                break;
            }
        }
        ReadOnlySpan<byte> format;
        if (!sitting)
            format = EnbGameRandom.Bdbb84.Pick(0, 10) < 3 ? "talk"u8 : "idle_talk"u8;
        else
            format = "sit_talk"u8;
        Span<byte> tag = stackalloc byte[0x40];
        format.CopyTo(tag);
        System.Buffers.Text.Utf8Formatter.TryFormat(n, tag[format.Length..], out int digits);
        tag[format.Length + digits] = 0;
        int found = Personality.FindBanim(tag);
        if (found < 0)
            EnbRetailReport.ReportAssertionFailure(0x00B9D82C, 0x00B9D838, 0x19D);
        return Personality.Banims![found].Value;
    }

    /// <summary>00B9D668: the five signed-byte frame thresholds 0078EE00 reads (7, 15, 30, 45, 60 in the installed
    /// client), read from the installed client.exe the first time, sha256 checked.</summary>
    public static byte[] TalkThresholds => LazyInitializer.EnsureInitialized(ref s_talkThresholds, static () => EnbClientImage.Read(
        EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath,
        0x00B9D668, 5, "ca036320fcacd80ce2c7e40073cece79d62daf866afa2880033a152402505181", "the talk thresholds"));
    private static byte[]? s_talkThresholds;

    /// <summary>vt+0 0078EC00(personality, lexicon) (thiscall RET 8): vt+8; +0xC = 00790D40(DAT_00BE856C, personality);
    /// "lexicon%02d.ini" (00B9D7FC) of lexicon; a 0x80C lexicon 0078E330 of it at +0x10; +4 = 1.</summary>
    public void Init(int personality, int lexicon)
    {
        Release();
        var manager = EnbPersonalityManager.Current!;
        Personality = manager.GetPersonality(personality);
        string name = "lexicon" + EnbNlpCrt.D2(lexicon) + ".ini";
        Lexicon = new EnbNlpLexicon(manager.Files, name);
        Initialized = 1;
    }

    /// <summary>vt+8 0078ECC0 (fastcall): a lexicon at +0x10: when loaded its entries freed (+4 = 0), +8 = 0, the index
    /// cleared, +0 = 0; the block freed, +0x10 = 0. +4 = 0. The personality (+0xC) is the manager's and stays.</summary>
    public void Release()
    {
        var lexicon = Lexicon;
        if (lexicon is not null)
        {
            if (lexicon.Loaded != 0)
            {
                lexicon.Entries?.Free();
                lexicon.Entries = null;
                lexicon.Count = 0;
                Array.Clear(lexicon.Index);
                lexicon.Loaded = 0;
            }
            Lexicon = null;
        }
        Initialized = 0;
    }

    /// <summary>vt+0xC 0078ED30(text, end) (thiscall): not initialised -> trace "NLP not intialized!" (00B9D810) and
    /// none. A text not empty: q = it; while below end the run of characters (tolower) up to 0, ' ', '.', '!', '?', ','
    /// or end; then (q's byte set and below end) the spaces (tolower 0 or ' ') up to end; q moved and its byte set -> q.
    /// Else none (-1).</summary>
    public int NextWord(byte[] text, int start, int end)
    {
        if (Initialized == 0)
        {
            EnbNlpCrt.Trace("NLP not intialized!\n");
            return -1;
        }
        if (text[start] == 0) return -1;
        int q = start;
        if (start < end)
        {
            while (true)
            {
                int c = (sbyte)EnbNlpCrt.ToLower((sbyte)text[q]);
                if (c == 0 || c == ' ' || c == '.') break;
                if (c == '!' || c == '?' || c == ',') break;
                q++;
                if (end <= q) break;
            }
        }
        if (text[q] != 0 && q < end)
        {
            while (text[q] != 0)
            {
                int c = (sbyte)EnbNlpCrt.ToLower((sbyte)text[q]);
                if (c != 0 && c != ' ') break;
                q++;
                if (end <= q) break;
            }
        }
        if (q != start && text[q] != 0) return q;
        return -1;
    }
}
