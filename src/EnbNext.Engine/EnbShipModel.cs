using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbDecalEntry = EnbNext.Engine.Packets.EnbDecalEntry;

namespace EnbNext.Engine;

/// <summary>A ship as a window that changes its looks shows it (0x184 bytes, constructor 00620D20; ui_shipcust.cpp 006211D0..00621E20): what it is (<see cref="EnbShipData"/>) and the models it is put
/// together from: the hull, on it the wings and the part of the profession, and on each of the three as many engines as it has places for. The window of a new character (00622180) has one at +0x84,
/// that of the station at +0xAC. Managed with its owner, for it counts models; what it is lies on the retail heap. <see cref="Release"/> gives everything back. Type: +0x184. <para>Not called:
/// 006216D0.</para></summary>
public sealed unsafe class EnbShipModel
{
    /// <summary>00B89DEC: ui_shipcust.cpp.</summary>
    private const uint File = 0x00B89DEC;
    /// <summary>What <see cref="EnbShipData.Field44"/> says without a decal.</summary>
    public const int NoDecal = 0x7FFFFFF;
    /// <summary>The kinds of a part (00621530).</summary>
    private const int KindHull = 0, KindProfession = 1, KindWing = 2, KindEngine = 3;

    /// <summary>+0x00: what it is.</summary>
    public EnbShipData* Data;
    /// <summary>+0x174, +0x178, +0x17C, +0x180: how good each part is, from 0 (only in the station, 0061F250; a new character's are 0).</summary>
    public int HullLevel174, WingLevel178, ProfessionLevel17C, EngineLevel180;
    /// <summary>+0x160, +0x164, +0x168, +0x16C and +0x170: each counted.</summary>
    public EnbRenderObjClass? Hull160, Engine164, Wing168, Profession16C, Weapon170;

    /// <summary>00620D20.</summary>
    public EnbShipModel()
    {
        Data = EnbRetailHeap.AllocateMemory<EnbShipData>();
        EnbShipData.Construct(Data);
    }

    /// <summary>What its owner's destructor does with it (00622DFF): the parts, then the rest.</summary>
    public void Release()
    {
        DropParts();
        EnbRetailHeap.FreeMemory(Data);
        Data = null;
    }

    /// <summary>00621E20: every part leaves the others and is let go.</summary>
    public void DropParts()
    {
        RemoveAll(Hull160, "~03_");
        RemoveAll(Wing168, "~03_");
        RemoveAll(Profession16C, "~03_");
        if (Weapon170 is not null) RemoveAll(Profession16C, "~weap_");
        Let(ref Wing168);
        Let(ref Profession16C);
        Let(ref Engine164);
        Let(ref Hull160);
        Let(ref Weapon170);
    }

    private static void Let(ref EnbRenderObjClass? part)
    {
        part?.ReleaseRef();
        part = null;
    }

    // The names 00B89E78 ("~03_%02d") and 00B89E60 ("~weap_%02d").
    private static ReadOnlySpan<char> Place(Span<char> to, string name, int number)
    {
        name.CopyTo(to);
        number.TryFormat(to[name.Length..], out int length, "D2");
        return to[..(name.Length + length)];
    }

    private static void RemoveAll(EnbRenderObjClass? from, string places)
    {
        if (from is null) return;
        Span<char> name = stackalloc char[0x32];
        for (int number = 1; ; number++)
        {
            int bone = from.GetBoneIndex(Place(name, places, number));
            if (bone == 0) return;
            var part = from.GetSubObjectOnBone(0, bone);
            from.RemoveSubObjectsFromBone(bone);
            part?.ReleaseRef();
        }
    }

    /// <summary>00621610(on, part, places) (RET 0xC; raw), and the same written out in 00621790: a copy of the part on each of the numbered places.</summary>
    private static void PutOnAll(EnbRenderObjClass? on, EnbRenderObjClass? part, string places)
    {
        if (on is null || part is null) return; // retail does not ask
        Span<char> name = stackalloc char[0x32];
        for (int number = 1; ; number++)
        {
            int bone = on.GetBoneIndex(Place(name, places, number));
            if (bone == 0) return;
            var copy = part.Clone();
            on.AddSubObjectToBone(copy, bone);
            copy.ReleaseRef();
        }
    }

    /// <summary>00621530(race, kind, style, level) (RET 0x10; raw): the model of a part, "S%c%c%d%d" (00B89E44): T, J or P for the race; H, P, W or E for the kind; then the style, one more than its
    /// number; the part of a profession has them in another order (warrior 2, trader 1, explorer 3), and an engine has none; the last digit is the level, one more than its number.</summary>
    public static string NameOf(int race, int kind, int style, int level)
    {
        char people = race switch { 1 => 'J', 2 => 'P', _ => 'T' };
        int number = style + 1;
        char letter = 'H';
        switch (kind)
        {
            case KindProfession:
                letter = 'P';
                number = style switch { 0 => 2, 1 => 1, 2 => 3, _ => number };
                break;
            case KindWing:
                letter = 'W';
                break;
            case KindEngine:
                letter = 'E';
                number = 0;
                break;
        }
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"S{people}{letter}{number}{level + 1}");
    }

    /// <summary>00621790(mirror, decal, decals) (RET 0xC; raw): all parts anew, in their colours, with the decal (<see cref="SetDecal"/>) and the name, the engines dark. A Progen warrior has "PU43" on
    /// each place for a weapon. The profession's part goes to "~01" and the wings to "~02" of the hull; a hull without the place is asserted ("result" 00B89E54, lines 0x1F5 and 0x1F9).</summary>
    public void Build(EnbEnvironmentMap? mirror, int decal, EnbDecalDefinitionManager? decals)
    {
        DropParts();
        var assets = EnbW3DAssetManager.Instance!;
        int race = Data->Race;
        Hull160 = assets.CreateRenderObj(NameOf(race, KindHull, Data->Hull, HullLevel174));
        Engine164 = assets.CreateRenderObj(NameOf(race, KindEngine, 0, EngineLevel180));
        PutOnAll(Hull160, Engine164, "~03_");
        Wing168 = assets.CreateRenderObj(NameOf(race, KindWing, Data->Wing, WingLevel178));
        PutOnAll(Wing168, Engine164, "~03_");
        Profession16C = assets.CreateRenderObj(NameOf(race, KindProfession, Data->Profession, ProfessionLevel17C));
        PutOnAll(Profession16C, Engine164, "~03_");
        if (race == 2 && Data->Profession == 0)
        {
            Weapon170 = assets.CreateRenderObj("PU43");
            PutOnAll(Profession16C, Weapon170, "~weap_");
        }
        PutOnHull(Profession16C, "~01", 0x1F5);
        PutOnHull(Wing168, "~02", 0x1F9);
        Paint(mirror);
        SetDecal(decal, decals);
        SetName();
        EnbShipUtils.SetEngineGlow(Hull160, false);
    }

    private void PutOnHull(EnbRenderObjClass? part, string place, int line)
    {
        // Retail does not ask whether the two are there.
        if (Hull160 is not { } hull || part is null || !hull.AddSubObjectToBone(part, hull.GetBoneIndex(place))) EnbRetailReport.ReportAssertionFailure(0x00B89E54, File, line);
    }

    /// <summary>006211D0(mirror) (RET 4; raw): each of the four parts in its two colours. A colour is glossy (-1) or flat (-2); a metal has its own number. No mirror is asserted
    /// ("environmentmapmanager != NULL" 00B89DC8, line 0xAE); retail reads through it then.</summary>
    public void Paint(EnbEnvironmentMap? mirror)
    {
        if (mirror is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B89DC8, File, 0xAE);
            return;
        }
        Span<EnbShipColorizationEntry> regions = stackalloc EnbShipColorizationEntry[EnbShipData.PartCount];
        for (int i = 0; i < EnbShipData.PartCount; i++)
        {
            ref var to = ref regions[i];
            Take(ref Data->Parts[i * 2], out to.Index0, out to.R0, out to.G0, out to.B0);
            Take(ref Data->Parts[i * 2 + 1], out to.Index1, out to.R1, out to.G1, out to.B1);
        }
        EnbShipUtils.ColorizeShip(Hull160, regions, mirror);

        static void Take(ref EnbShipPaint paint, out int index, out float r, out float g, out float b)
        {
            if (paint.Field1C == -1)
            {
                index = paint.Field18 != 0 ? -2 : -1;
                (r, g, b) = (paint.Colour[0], paint.Colour[1], paint.Colour[2]);
                return;
            }
            index = paint.Field1C;
            r = g = b = 1f;
        }
    }

    /// <summary>00621390(decal, decals) (RET 8; raw): this decal, white, on the places 1 and 2; 0 is none, the others count from 1. No decals are asserted ("decalmaterialmanager != NULL" 00B89E20, line
    /// 0xED); retail reads through them then.</summary>
    public void SetDecal(int decal, EnbDecalDefinitionManager? decals)
    {
        if (decals is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B89E20, File, 0xED);
            return;
        }
        int number = decal > 0 ? decal - 1 : decal == 0 ? NoDecal : decal;
        Span<EnbDecalEntry> places = stackalloc EnbDecalEntry[2];
        places[0] = new EnbDecalEntry { Field00 = 1, Field04 = number, Field08 = Vector4.One };
        places[1] = new EnbDecalEntry { Field00 = 2, Field04 = number, Field08 = Vector4.One };
        EnbShipUtils.SetDecals(Hull160, places, decals);
    }

    /// <summary>00621500: its name in its colour.</summary>
    public void SetName()
    {
        var name = new ReadOnlySpan<byte>(Data->Name, 0x1A);
        int end = name.IndexOf((byte)0);
        EnbShipUtils.SetNameDecal(Hull160, end < 0 ? name : name[..(end + 1)], new Vector3(Data->NameColour[0], Data->NameColour[1], Data->NameColour[2]));
    }
}
