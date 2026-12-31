using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The seven colours of a person that are picked on a palette.</summary>
public enum EnbPaletteColour { Hair, Skin, Eye, ShirtPrimary, ShirtSecondary, PantsPrimary, PantsSecondary }

// avatar_data.cpp 004C1AC0..004C2240: what avatardef.ini says of a person's choices. As in retail the file is not read here: before the first
// AvatarData (004C05D0) every answer is the default.
public sealed partial class EnbClientAvatarData
{
    // 00B742D4, 00B742E4, 00B742F4, 00B74300, 00B74318, 00B74334, 00B7434C.
    private static readonly string[] OffsetKeys = ["HairOffset", "SkinOffset", "EyeOffset", "ShirtPrimaryOffset", "ShirtSecondaryOffset", "PantsPrimaryOffset", "PantsSecondaryOffset"];

    /// <summary>Of each of the two names +0xD4 and +0xE8.</summary>
    public const int NameSize = 0x14;

    /// <summary>004C1200(string) (thiscall RET 4; decompile i270D): the first name (+0xD4), and the last one (+0xE8) behind a space (00B6E948) when there is one, with a 0; how long it is. There is room for
    /// 2 * <see cref="NameSize"/> + 2. Not as in retail: a name ends with its 0x14 bytes, where retail reads on to the next 0.</summary>
    public static unsafe int FullName(EnbClientAvatarData data, byte* to)
    {
        int length = Name(data, 0xD4, to);
        if (data.Bytes[0xE8] != 0)
        {
            to[length++] = (byte)' ';
            length += Name(data, 0xE8, to + length);
        }
        to[length] = 0;
        return length;
    }

    /// <summary>The first name alone (+0xD4), without a 0: how long it is.</summary>
    internal static unsafe int FirstName(EnbClientAvatarData data, byte* to) => Name(data, 0xD4, to);

    private static unsafe int Name(EnbClientAvatarData data, int at, byte* to)
    {
        var name = data.Bytes.AsSpan(at, NameSize);
        int end = name.IndexOf((byte)0);
        if (end >= 0) name = name[..end];
        name.CopyTo(new Span<byte>(to, NameSize));
        return name.Length;
    }

    /// <summary>004C1B80, 004C1CA0, 004C1DC0, 004C1EE0, 004C2000, 004C2120, 004C2240 (thiscall RET 4): where on the palette the colour lies with which a person
    /// of this gender, race and profession ("%s%s%s" 00B741A0, +0x18, +0x10, +0x14) begins; the middle (0.5, 0.5) without the section or the key.</summary>
    public System.Numerics.Vector2 GetPaletteOffset(EnbPaletteColour colour)
    {
        var middle = new System.Numerics.Vector2(0.5f, 0.5f);
        if (AvatarDefIni is not { } ini) return middle;
        string section = EnbAvatarData.SectionParts[ReadInt32(0x18)] + EnbAvatarData.SectionParts[2 + ReadInt32(0x10)] + EnbAvatarData.SectionParts[5 + ReadInt32(0x14)];
        return EnbRetailIni.GetVector2(ini, section, OffsetKeys[(int)colour], middle);
    }

    /// <summary>004C1AC0(movable, scale) (thiscall RET 8): what "FacialFeature-%02d" (00B742BC) of the tattoo (+0x2D, signed) says: whether the player can move
    /// it ("Movable" 00B742B0, else not) and its size ("Scale" 00B719D4, else 1).</summary>
    public (bool Movable, int Scale) GetFacialFeature() => GetFacialFeature((sbyte)Bytes[0x2D]);

    /// <summary>Retail as it is played, not the bare client.exe: the launcher brings the tattoos 10 to 34, of which avatardef.ini says nothing, and net7proxy.exe patches the client so that in the window of a station each of them has what the first one
    /// has, and so can be moved and sized. It does so for the next one only; here for the one before and for the one he comes with too. The number itself stays as it is.</summary>
    public (bool Movable, int Scale) GetFacialFeatureInStation() => GetFacialFeature((sbyte)Bytes[0x2D] is var tattoo and < FirstOfNet7 ? tattoo : 1);

    private const int FirstOfNet7 = 10;

    private static (bool Movable, int Scale) GetFacialFeature(int tattoo)
    {
        if (AvatarDefIni is not { } ini) return (false, 1);
        string section = "FacialFeature-" + EnbClientAvatarObject.Zd(tattoo, 2);
        return (EnbRetailIni.GetBool(ini, section, "Movable", false), EnbRetailIni.GetInt(ini, section, "Scale", 1));
    }
}
