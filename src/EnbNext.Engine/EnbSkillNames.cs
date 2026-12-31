using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a skill is called and what it says of itself (skillnam.cpp; 0xE8 bytes, made in 00817070): from its section in cskill_t.ini and cskill_ex_t.ini. Its texts are on the retail heap. Managed: one for each of the 61 skills, made
/// when the client starts. Type: +0xE8.</summary>
public sealed unsafe class EnbSkill
{
    /// <summary>+0: its name; +4: its picture, "skill_.tga" without one of its own; +8: "Category" and +0xC: "Description", null when it has none. C texts.</summary>
    public byte* Name00, Icon04, Category08, Description0C;
    /// <summary>+0x10: "Selectable".</summary>
    public bool Selectable10;
    /// <summary>+0x14: the highest level each of the nine kinds of player can have, 0 when he cannot have it.</summary>
    public readonly int[] MostLevels14 = new int[EnbSkillNames.PlayerKinds];
    /// <summary>+0x38: where each kind of player learns it.</summary>
    public readonly EnbHeapString[] Trainers38 = new EnbHeapString[EnbSkillNames.PlayerKinds];
    /// <summary>+0xC8: its range at each level, that of level 0 is 0.</summary>
    public EnbHeapVector<int> RangesC8;
    /// <summary>+0xD8: what each level brings, from 0 (not learnt) to 10 (behind the highest).</summary>
    public readonly EnbHeapString[] LevelTextsD8 = new EnbHeapString[EnbSkillNames.MostLevel + 2];

    /// <summary>00816F50.</summary>
    internal void Destruct()
    {
        EnbRetailHeap.FreeMemory(Name00);
        EnbRetailHeap.FreeMemory(Icon04);
        EnbRetailHeap.FreeMemory(Category08);
        EnbRetailHeap.FreeMemory(Description0C);
        Name00 = Icon04 = Category08 = Description0C = null;
        foreach (ref var text in LevelTextsD8.AsSpan()) text.Destruct();
        RangesC8.Destruct();
        foreach (ref var text in Trainers38.AsSpan()) text.Destruct();
    }
}

/// <summary>The skills (skillnam.cpp, 00816E60..00818710): the list 00BE8E28 in the order of the section "All Skills". The client loads them with its shared resources (<see cref="EnbSClientSharedResources"/>); who asks before that loads them then,
/// where retail finds none. A number that is no skill is reported.</summary>
public static unsafe class EnbSkillNames
{
    /// <summary>00BA7E00: skillnam.cpp.</summary>
    private const uint File = 0x00BA7E00, NoSkill = 0x00BA7E44, NoKind = 0x00BA7C50, NoLevel = 0x00BA7C90;
    /// <summary>The kinds of player (GetClassTemplateNameByIndex 0082F3C0), and the highest level a skill can have.</summary>
    public const int PlayerKinds = 9, MostLevel = 9;

    private static EnbSkill[]? s_skills;

    private static EnbSkill[] All => s_skills ??= Read(EnbClientGameObject.Files!);

    /// <summary>GetClassTemplateNameByIndex 0082F3C0, the table 00BA8A08.</summary>
    internal static ReadOnlySpan<byte> KindName(int kind) => kind switch
    {
        0 => "Enforcer"u8, 1 => "Tradesman"u8, 2 => "Scout"u8, 3 => "Defender"u8, 4 => "Seeker"u8, 5 => "Explorer"u8, 6 => "Warrior"u8, 7 => "Privateer"u8, _ => "Sentinel"u8,
    };

    /// <summary>LoadSkillDefinitionsFromIniFiles 00817070("cskill_t.ini", "cskill_ex_t.ini"): the second file adds the pictures to the sections of the first.</summary>
    public static void Load(IEnbFileFactory files)
    {
        Release();
        s_skills = Read(files);
    }

    /// <summary>00816E60.</summary>
    public static void Release()
    {
        if (s_skills is null) return;
        foreach (var skill in s_skills) skill.Destruct();
        s_skills = null;
    }

    /// <summary>For tests: they are read again by whoever asks, and what they can do too.</summary>
    internal static void Forget()
    {
        EnbSkillAbilities.Release();
        Release();
    }

    /// <summary>00817070 (decompile). Nothing in both files is reported (line 0xBC), no such section (0xBF), and one without entries (0xC2), which no file can bring: the reader leaves it out (009C8380), so it is reported as none. A key that is not its place is
    /// asserted (0xCA), a highest level below 0 reported and 0 (0xFB).</summary>
    private static EnbSkill[] Read(IEnbFileFactory files)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "cskill_t.ini");
        ini.LoadFile(files, "cskill_ex_t.ini");
        if (!ini.IsLoaded)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA7A04, File, 0xBC);
            return [];
        }
        if (ini.FindSection("All Skills"u8) is not { } section)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA7DE0, File, 0xBF);
            return [];
        }
        if (section.EntryCount == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA7DCC, File, 0xC2);
            return [];
        }
        var skills = new EnbSkill[section.EntryCount];
        int at = 0;
        for (var node = section.FirstEntry; node is { } entry && at < skills.Length; node = entry.Next)
        {
            if (EnbCrtCType.Installed.Atoi(entry.Key, 0) != at) EnbRetailReport.ReportAssertionFailure(0x00BA7DA8, File, 0xCA);
            skills[at++] = Read(ini, entry.Value);
        }
        return skills;
    }

    private static EnbSkill Read(EnbIniClass ini, ReadOnlySpan<byte> name)
    {
        var skill = new EnbSkill();
        Span<byte> icon = stackalloc byte[0xFF], key = stackalloc byte[0x20];
        ini.GetString(name, "Icon"u8, "skill_.tga"u8, icon);
        if (name.IsEmpty) EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x41);
        skill.Name00 = Copy(name.IsEmpty ? "?"u8 : name);
        skill.Icon04 = CopyOrNone(icon[..icon.IndexOf((byte)0)]);
        skill.Category08 = CopyOrNone(TextOf(ini, name, "Category"u8, default));
        skill.Description0C = CopyOrNone(TextOf(ini, name, "Description"u8, default));
        skill.Selectable10 = ini.GetBool(name, "Selectable"u8, false);
        Append(ref skill.LevelTextsD8[0], "You do not have this skill yet"u8);
        Append(ref skill.LevelTextsD8[MostLevel + 1], "You have achieved the highest level for this skill."u8);
        for (int i = 1; i <= MostLevel; i++) Append(ref skill.LevelTextsD8[i], TextOf(ini, name, Numbered(key, "Desc_"u8, i), "Skill level description not available."u8));
        skill.RangesC8.Construct();
        skill.RangesC8.Append(0);
        AddRanges(ref skill.RangesC8, TextOf(ini, name, "Range"u8, default));
        for (int i = 0; i < PlayerKinds; i++)
        {
            int most = ini.GetInt(name, KindName(i), 0);
            if (most < 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BA7C84, File, 0xFB);
                most = 0;
            }
            skill.MostLevels14[i] = most;
            ReadTrainer(ini, name, KindName(i), ref skill.Trainers38[i]);
        }
        return skill;
    }

    // atoi 00A27762 of each number (raw 008176A8..008176FA): on to the next comma, and from there to the next digit (00A26303), so what stands between is left out, a sign too.
    private static void AddRanges(ref EnbHeapVector<int> ranges, ReadOnlySpan<byte> text)
    {
        int at = 0;
        while (at < text.Length)
        {
            ranges.Append(EnbCrtCType.Installed.Atoi(text[at..], 0));
            while (at < text.Length && text[at] != (byte)',') at++;
            while (at < text.Length && !EnbCrtCType.Installed.IsDigit(text[at])) at++;
        }
    }

    /// <summary>The section "skill\kind" says who teaches it: "See ... at ... in ..., ... System." with the level "Learn Lvl" when it has one; without that section "Bug: Report Me".</summary>
    private static void ReadTrainer(EnbIniClass ini, ReadOnlySpan<byte> name, ReadOnlySpan<byte> kind, ref EnbHeapString text)
    {
        EnbHeapString whole = default;
        whole.Construct();
        Append(ref whole, name);
        Append(ref whole, "\\"u8);
        Append(ref whole, kind);
        var section = whole.Span;
        if (ini.FindSection(section) is null) Append(ref text, "Bug: Report Me"u8);
        else
        {
            Append(ref text, "See "u8);
            Append(ref text, TextOf(ini, section, "Trainer"u8, "Unknown"u8));
            Append(ref text, " at "u8);
            Append(ref text, TextOf(ini, section, "Location"u8, "Unknown"u8));
            Append(ref text, " in "u8);
            Append(ref text, TextOf(ini, section, "Sector"u8, "Unknown"u8));
            Append(ref text, ", "u8);
            Append(ref text, TextOf(ini, section, "System"u8, "Unknown"u8));
            Append(ref text, " System"u8);
            if (ini.GetInt(section, "Learn Lvl"u8, 0) != 0)
            {
                Append(ref text, " upon reaching level "u8);
                Append(ref text, TextOf(ini, section, "Learn Lvl"u8, "?"u8));
            }
            Append(ref text, "."u8);
        }
        whole.Destruct();
    }

    // 009CB020: the value as it stands there.
    internal static ReadOnlySpan<byte> TextOf(EnbIniClass ini, ReadOnlySpan<byte> section, ReadOnlySpan<byte> entry, ReadOnlySpan<byte> none)
        => ini.FindEntry(section, entry) is { } found ? found.Value : none;

    // "Desc_%d" and the like, without the 0 at the end.
    internal static ReadOnlySpan<byte> Numbered(Span<byte> room, ReadOnlySpan<byte> name, int number)
    {
        name.CopyTo(room);
        number.TryFormat(room[name.Length..], out int digits, default, CultureInfo.InvariantCulture);
        return room[..(name.Length + digits)];
    }

    internal static void Append(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) if (!text.IsEmpty) to.Append(p, (uint)text.Length);
    }

    private static byte* CopyOrNone(ReadOnlySpan<byte> text) => text.IsEmpty ? null : Copy(text);

    // DuplicateCString 009D05B0.
    private static byte* Copy(ReadOnlySpan<byte> text)
    {
        var copy = (byte*)EnbRetailHeap.AllocateMemory((uint)text.Length + 1);
        text.CopyTo(new Span<byte>(copy, text.Length));
        copy[text.Length] = 0;
        return copy;
    }

    /// <summary>GetPlayerClassIndexFromRaceAndProfession 0082F350(race, profession) (cdecl; raw): the kind of player; 9, no kind, for a race or a profession that is none (reported, chartemplate.cpp 00BA8B18, lines 0x55 and 0x56).</summary>
    public static uint KindOf(uint race, uint profession)
    {
        if (race < 3 && profession < 3) return race * 3 + profession;
        EnbRetailReport.ReportFailIfTriggered(race < 3 ? 0x00BA8AACu : 0x00BA8AE4, 0x00BA8B18, race < 3 ? 0x56 : 0x55);
        return PlayerKinds;
    }

    /// <summary>The same of somebody's looks (+0x10 and +0x14).</summary>
    internal static uint KindOf(EnbClientAvatarData looks) => KindOf((uint)looks.ReadInt32(0x10), (uint)looks.ReadInt32(0x14));

    /// <summary>The table 00BB06E0: the names of the races; of another number none, where retail reads behind it.</summary>
    internal static ReadOnlySpan<byte> RaceName(uint race) => race switch
    {
        0 => "Terran"u8,
        1 => "Jenquai"u8,
        2 => "Progen"u8,
        3 => "Vrix"u8,
        _ => default,
    };

    /// <summary>GetSkillDefinitionCount 00818590.</summary>
    public static int Count => All.Length;

    // 00B080D8: what is said of a number that is no skill (in the read-only data of the program, so it stays where it is).
    private static ReadOnlySpan<byte> NoSkillText => "?Skill Error?"u8;

    private static byte* NoSkillName => (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference("?Skill Error?\0"u8));

    // The skill of that number, or none: reported with that line.
    private static EnbSkill? Get(int skill, int line)
    {
        var all = All;
        if ((uint)skill < (uint)all.Length) return all[skill];
        EnbRetailReport.ReportFailIfTriggered(NoSkill, File, line);
        return null;
    }

    /// <summary>GetSkillNameByIndex 00818200(skill) (cdecl; raw): a C text; "?Skill Error?" for no skill.</summary>
    public static byte* GetName(int skill) => Get(skill, 0x13E) is { } found ? found.Name00 : NoSkillName;

    /// <summary>GetSkillDescriptionByIndex 00818250(skill) (cdecl): null when it has none, "?Skill Error?" for no skill.</summary>
    public static byte* GetDescription(int skill) => Get(skill, 0x145) is { } found ? found.Description0C : NoSkillName;

    /// <summary>GetSkillLevelDescription 008182A0(skill, level) (cdecl; raw): "Invalid Skill Level" above 10 (reported, line 0x7B), "?Skill Error?" for no skill.</summary>
    public static ReadOnlySpan<byte> GetLevelText(int skill, uint level)
    {
        if (Get(skill, 0x14C) is not { } found) return NoSkillText;
        if (level <= MostLevel + 1) return found.LevelTextsD8[(int)level].Span;
        EnbRetailReport.ReportFailIfTriggered(NoLevel, File, 0x7B);
        return "Invalid Skill Level"u8;
    }

    /// <summary>GetSkillRangeForRank 00818340(skill, level) (cdecl): 0 for no skill, and for a level it has no range for (reported, line 0x8B).</summary>
    public static int GetRange(int skill, uint level)
    {
        if (Get(skill, 0x152) is not { } found) return 0;
        if (level < (uint)found.RangesC8.Count) return found.RangesC8[(int)level];
        EnbRetailReport.ReportFailIfTriggered(0x00BA7E7C, File, 0x8B);
        return 0;
    }

    /// <summary>LoadSkillIconResourceByFamilyId 00818430(skill) (cdecl): its picture, counted for the caller; that of no skill is "?Skill Error?", and what is not there becomes "skill_.tga".</summary>
    public static EnbTextureClass? GetIcon(int skill)
    {
        byte* name = Get(skill, 0x15A) is { } found ? found.Icon04 : NoSkillName;
        var assets = EnbW3DAssetManager.Instance!;
        if (name != null && assets.GetTexture(Encoding.Latin1.GetString(EnbGadget.TextOf(name)), 1, 0, true) is { } texture) return texture;
        return assets.GetTexture("skill_.tga", 1, 0, true);
    }

    /// <summary>GetSkillCategoryByIndex 008184D0(skill) (cdecl): null when it has none, "?Skill Error?" for no skill.</summary>
    public static byte* GetCategory(int skill) => Get(skill, 0x171) is { } found ? found.Category08 : NoSkillName;

    /// <summary>008185C0(skill, kind of player) (cdecl): the highest level he can have; no such kind is reported (line 0x7F) and 0.</summary>
    public static int GetMostLevel(int skill, uint kind)
    {
        if (Get(skill, 0x189) is not { } found) return 0;
        if (kind < PlayerKinds) return found.MostLevels14[(int)kind];
        EnbRetailReport.ReportFailIfTriggered(NoKind, File, 0x7F);
        return 0;
    }

    /// <summary>00818640(skill, kind of player) (cdecl): where he learns it; "Bug" for no such kind (reported, line 0x84).</summary>
    public static ReadOnlySpan<byte> GetTrainer(int skill, uint kind)
    {
        if (Get(skill, 0x18F) is not { } found) return default;
        if (kind < PlayerKinds) return found.Trainers38[(int)kind].Span;
        EnbRetailReport.ReportFailIfTriggered(NoKind, File, 0x84);
        return "Bug"u8;
    }

    /// <summary>00818520(name) (cdecl): its place, whatever the case; -1 for none.</summary>
    public static int Find(byte* name)
    {
        var all = All;
        for (int i = 0; i < all.Length; i++) if (Ascii.EqualsIgnoreCase(EnbGadget.TextOf(all[i].Name00), EnbGadget.TextOf(name))) return i;
        return -1;
    }

    /// <summary>FindSkillFamilyIdByName 00818170(name) (cdecl): its place, by its exact name; of two with that name the last one; -1 for none. Retail has a table by name (00BE8E38), which gives the same.</summary>
    public static int FindExact(ReadOnlySpan<byte> name)
    {
        var all = All;
        for (int i = all.Length - 1; i >= 0; i--) if (EnbGadget.TextOf(all[i].Name00).SequenceEqual(name)) return i;
        return -1;
    }
}
