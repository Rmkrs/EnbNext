using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>An AvatarData (0x10C): +0 / +4 its two vtables (00AEB9D0 / 00AEB9CC), +8..+0xFB the data, +0xFC the name, a
/// shared string (+0x100 the buffer, +0x104 the length). <see cref="Bytes"/> holds +0..+0xFB (the vtable dwords stay 0:
/// the port has no vtables there); <see cref="Text"/> the string's buffer (null: the empty string).</summary>
public sealed partial class EnbClientAvatarData
{
    public readonly byte[] Bytes = new byte[0xFC];
    public byte[]? Text;

    /// <summary>AvatarData_CopyCtor 004BED80 (thunk 004186D8) into a new 0x10C allocation: the vtables set, the name reset,
    /// then in its order +0xD4..+0xE7 and +0xE8..+0xFB (five dwords each), +8 (dword), +0xC / +0xD, +0x10..+0x1C (dwords),
    /// +0x20..+0x2D (bytes), +0x30..+0xA8 (dwords), the name, +0xAC..+0xBF and +0xC0..+0xD3. Not written: +0xE / +0xF and
    /// +0x2E / +0x2F (fresh allocation bytes; 0 here). The name: its length capped at npos (DAT_00AE70A8); a non-empty
    /// source whose buffer's count byte is below 0xFE is shared (its count + 1), which is the port's only case (its buffers
    /// carry no 0xFE / 0xFF mark), so the copy holds the same buffer; empty: reset.</summary>
    public static EnbClientAvatarData Copy(EnbClientAvatarData source)
    {
        var copy = new EnbClientAvatarData();
        CopyInto(source, copy);
        return copy;
    }

    /// <summary>AvatarData_CopyCtor 004BED80 into a given AvatarData (a stack copy, as 0053B7A0 makes one): the writes of
    /// <see cref="Copy"/>; the bytes it does not write keep what the target held.</summary>
    public static void CopyInto(EnbClientAvatarData source, EnbClientAvatarData copy)
    {
        var s = source.Bytes;
        var d = copy.Bytes;
        Array.Copy(s, 0xD4, d, 0xD4, 0x14);
        Array.Copy(s, 0xE8, d, 0xE8, 0x14);
        Array.Copy(s, 0x08, d, 0x08, 4);
        d[0x0C] = s[0x0C];
        d[0x0D] = s[0x0D];
        Array.Copy(s, 0x10, d, 0x10, 0x10);
        Array.Copy(s, 0x20, d, 0x20, 0x0E);
        Array.Copy(s, 0x30, d, 0x30, 0x7C);
        copy.Text = source.Text is { Length: not 0 } text ? text : null;
        Array.Copy(s, 0xAC, d, 0xAC, 0x14);
        Array.Copy(s, 0xC0, d, 0xC0, 0x14);
    }

    /// <summary>SharedStringReset(+0xFC, 1) 0042A820 (thunk 00402B76), as 007511A0 runs it before FreeMemory: the name's
    /// reference released.</summary>
    public void Release() => Text = null;

    /// <summary>A dword of the data (little-endian).</summary>
    public int ReadInt32(int offset) => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(Bytes.AsSpan(offset));

    /// <summary>The ini document DAT_00BE55D8 004C05D0 loads from "avatardef.ini" (00B74218, IniDocumentLoadFile 009C82E0
    /// through the file factory) while it is not loaded (IsIniDocumentLoaded 009C7B10).</summary>
    public static EnbRetailIniDocument? AvatarDefIni;

    /// <summary>The five morph keys 004C1930 reads (its stack table): normal 00B7426C, short_narrow 00B742A0, short_wide
    /// 00B74290, long_wide 00B74284, long_narrow 00B74274.</summary>
    private static readonly string[] MorphKeys = ["normal", "short_narrow", "short_wide", "long_wide", "long_narrow"];

    /// <summary>004C1930(out, index) (thiscall RET 8): avatardef.ini (DAT_00BE55D8) not loaded (IsIniDocumentLoaded
    /// 009C7B10, no load here), or the index outside 1..4 -> (1, 1, 1). Else the section "%s%smorph" (00B74228, 0x40) of
    /// 00B73CC8[+0x18 gender] and 00B73CD0[+0x10 race]; found (009C8DD0) and the key of the index present (009C8FD0): its
    /// vector (009CBDE0, default 1, 1, 1) gives (1.0, v.x, v.y); otherwise (1, 1, 1).</summary>
    public System.Numerics.Vector3 GetMorphScale(int index)
    {
        if (AvatarDefIni is not { } ini || index < 1 || index > 4) return new System.Numerics.Vector3(1f, 1f, 1f);
        string section = EnbAvatarData.SectionParts[ReadInt32(0x18)] + EnbAvatarData.SectionParts[2 + ReadInt32(0x10)] + "morph";
        float y = 1f, z = 1f;
        if (ini.TryGetSection(section, out var values) && values.ContainsKey(MorphKeys[index]))
        {
            var v = EnbRetailIni.GetVector3(ini, section, MorphKeys[index], new System.Numerics.Vector3(1f, 1f, 1f));
            y = v.X;
            z = v.Y;
        }
        return new System.Numerics.Vector3(1f, y, z);
    }

    /// <summary>The five body morph keys 004C1780 reads (its stack table): normal 00B7426C, short_skinny 00B7425C, short_fat
    /// 00B74250, tall_fat 00B74244, tall_skinny 00B74234.</summary>
    private static readonly string[] BodyMorphKeys = ["normal", "short_skinny", "short_fat", "tall_fat", "tall_skinny"];

    /// <summary>004C1780(out, index) (thiscall RET 8): as <see cref="GetMorphScale"/> over the body keys, a found vector
    /// (009CBDE0, default 1, 1, 1) whole: (v.x, v.y, v.z); otherwise (1, 1, 1).</summary>
    public System.Numerics.Vector3 GetBodyMorphScale(int index)
    {
        if (AvatarDefIni is not { } ini || index < 1 || index > 4) return new System.Numerics.Vector3(1f, 1f, 1f);
        string section = EnbAvatarData.SectionParts[ReadInt32(0x18)] + EnbAvatarData.SectionParts[2 + ReadInt32(0x10)] + "morph";
        if (ini.TryGetSection(section, out var values) && values.ContainsKey(BodyMorphKeys[index]))
            return EnbRetailIni.GetVector3(ini, section, BodyMorphKeys[index], new System.Numerics.Vector3(1f, 1f, 1f));
        return new System.Numerics.Vector3(1f, 1f, 1f);
    }

    /// <summary>004BEBF0(race, profession, gender) into a new 0x10C allocation: the vtables, the name empty (its +0xFC
    /// allocator byte = race: no port field), 004C0310(0), +0x10 / +0x14 / +0x18 = race / profession / gender, +0xD =
    /// 2, 004C05D0(0, 0).</summary>
    public static unsafe EnbClientAvatarData CreateDefault(int race, int profession, int gender)
    {
        EnbAvatarData made = default;
        EnbAvatarData.Construct(&made, race, profession, gender);
        var data = new EnbClientAvatarData();
        new ReadOnlySpan<byte>(made.Bytes, 0xFC).CopyTo(data.Bytes);
        data.Text = made.Text.Length == 0 ? null : made.Text.Span.ToArray();
        made.Destruct();
        return data;
    }

    /// <summary>004BECC0(kind, section) into a new 0x10C allocation (<see cref="EnbAvatarData.Construct(EnbAvatarData*, int, string?)"/>); kind 0 is the default constructor 004BEB50.</summary>
    public static unsafe EnbClientAvatarData Create(int kind, string? section)
    {
        EnbAvatarData made = default;
        EnbAvatarData.Construct(&made, kind, section);
        var data = From(&made);
        made.Destruct();
        return data;
    }

    /// <summary>The data of a packet 0x61 as the managed class has it.</summary>
    public static unsafe EnbClientAvatarData From(EnbAvatarData* source)
    {
        var data = new EnbClientAvatarData();
        new ReadOnlySpan<byte>(source->Bytes, 0xFC).CopyTo(data.Bytes);
        data.Text = source->Text.Length == 0 ? null : source->Text.Span.ToArray();
        return data;
    }

    /// <summary>004C2BB0 (fastcall): with +0xD not 2 and +8 = 0: +0x24 = 0; +0x25 above 5 -> 6; +0x27 above 3 -> 4; +0x26
    /// above 3 -> 4; +0x2C = +0x25 capped at 2; +0x25 above 4 -> 5 (signed bytes); a default AvatarData 004BEBF0(+0x10,
    /// +0x14, +0x18) gives +0x6C..+0x98 then +0x60..+0x68 (skin, shirt and pants colours), its name released and it
    /// freed; +0xD = 2.</summary>
    public void ApplyCreationDefaults()
    {
        if (Bytes[0xD] == 2 || ReadInt32(8) != 0) return;
        sbyte hair = (sbyte)Bytes[0x25];
        Bytes[0x24] = 0;
        if (hair > 5) hair = 6;
        sbyte c = (sbyte)Bytes[0x27];
        Bytes[0x25] = (byte)hair;
        if (c > 3) c = 4;
        Bytes[0x27] = (byte)c;
        c = (sbyte)Bytes[0x26];
        if (c > 3) c = 4;
        Bytes[0x26] = (byte)c;
        c = hair;
        if (hair > 1) c = 2;
        Bytes[0x2C] = (byte)c;
        if (hair > 4) hair = 5;
        Bytes[0x25] = (byte)hair;
        var defaults = CreateDefault(ReadInt32(0x10), ReadInt32(0x14), ReadInt32(0x18));
        Array.Copy(defaults.Bytes, 0x6C, Bytes, 0x6C, 0x30);
        Array.Copy(defaults.Bytes, 0x60, Bytes, 0x60, 0xC);
        defaults.Release();
        Bytes[0xD] = 2;
    }
}
