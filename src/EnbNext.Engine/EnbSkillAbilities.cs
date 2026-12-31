using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One thing a skill can do (skill_ability_names.cpp; 0x40 bytes, made in 00814A30), or gives without being used. Managed: one for each of them, made when the client starts; its texts are on the retail heap. Type: +0x40.</summary>
public sealed class EnbSkillAbility
{
    /// <summary>+0: its name; +0x30: "Desc".</summary>
    public EnbHeapString Name00, Description30;
    /// <summary>+0x10: its number, by which the server knows it; +0x14: its skill; +0x18: the level of the skill it needs, 1 and more.</summary>
    public int Id10 = -1, Skill14 = -1;
    public uint MinLevel18;
    /// <summary>+0x1C: the player uses it; false for what works by itself.</summary>
    public bool IsActivated1C;
    /// <summary>+0x20: the colour of its picture.</summary>
    public Vector3 Colour20 = Vector3.One;
    /// <summary>+0x2C: the energy it takes; below 0 it is not the same each time.</summary>
    public int Cost2C;
}

/// <summary>The abilities of one skill (0x14 bytes), by the level they need. Type: +0x14.</summary>
public sealed class EnbSkillAbilityList
{
    // +4 / +8: in a std::vector in retail.
    private EnbSkillAbility[] _abilities = [];

    /// <summary>+0x10: how many of them the player can use.</summary>
    public int ActivatedCount10;

    public ReadOnlySpan<EnbSkillAbility> Abilities => _abilities;

    internal void Add(EnbSkillAbility ability)
    {
        Array.Resize(ref _abilities, _abilities.Length + 1);
        _abilities[^1] = ability;
        if (ability.IsActivated1C) ActivatedCount10++;
    }

    /// <summary>The order of 00816B90 (raw), which leaves those of the same level as they came. Retail puts more than 16 in order in another way first, which no skill has.</summary>
    internal void Sort()
    {
        for (int i = 1; i < _abilities.Length; i++)
        {
            var ability = _abilities[i];
            int at = i;
            for (; at > 0 && ability.MinLevel18 < _abilities[at - 1].MinLevel18; at--) _abilities[at] = _abilities[at - 1];
            _abilities[at] = ability;
        }
    }
}

/// <summary>What the skills can do (skill_ability_names.cpp, 00814430..00815BF0): cskill_ability_t.ini and cskill_ability_ex_t.ini. The client loads them with its shared resources, after the skills.</summary>
public static unsafe class EnbSkillAbilities
{
    /// <summary>00BA7A18: skill_ability_names.cpp.</summary>
    private const uint File = 0x00BA7A18, NoAbility = 0x00BA7B40;

    // 00BE8DA8: by number; 00BE8DB8: by skill, with one more.
    private static EnbSkillAbility?[]? s_all;
    private static EnbSkillAbilityList[] s_bySkill = [];
    // 00BE8D60 and 00BE8DE0: what is given for none.
    private static readonly EnbSkillAbility s_none = new();
    private static readonly EnbSkillAbilityList s_noList = new();

    private static EnbSkillAbility?[] All
    {
        get
        {
            if (s_all is null) Load(EnbClientGameObject.Files!);
            return s_all!;
        }
    }

    /// <summary>LoadSkillAbilityCatalogFromIniFiles 00814620("cskill_ability_t.ini", "cskill_ability_ex_t.ini") (cdecl; decompile): those that are used first, then those that work by themselves, whose numbers go on. Nothing in both files is reported (line 0x4A).</summary>
    public static void Load(IEnbFileFactory files)
    {
        Release();
        s_all = [];
        EnbSkillNames.Append(ref s_none.Name00, "null"u8);
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "cskill_ability_t.ini");
        ini.LoadFile(files, "cskill_ability_ex_t.ini");
        if (!ini.IsLoaded)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA7A04, File, 0x4A);
            return;
        }
        s_bySkill = new EnbSkillAbilityList[EnbSkillNames.Count + 1];
        for (int i = 0; i < s_bySkill.Length; i++) s_bySkill[i] = new EnbSkillAbilityList();
        int next = 0;
        Read(ini, "Activated Abilities"u8, true, ref next);
        Read(ini, "Passive Abilities"u8, false, ref next);
        foreach (var list in s_bySkill) list.Sort();
    }

    /// <summary>LoadSkillAbilityIndexSection 00814A30 (decompile and raw): the abilities of a section, whose keys are their numbers: from the next free one, as many as it has. Reported, and no ability: a number that is not there (line 0x72), one without
    /// "Skill" (0x7C), with a "MinLevel" below 1 (0x7F), or of a skill that is none (0x89). The colour is that of the level in "AbilityColors", unless it has a "Color" of its own.</summary>
    private static void Read(EnbIniClass ini, ReadOnlySpan<byte> section, bool activated, ref int next)
    {
        int count = next + (ini.FindSection(section)?.EntryCount ?? 0);
        Array.Resize(ref s_all, count);
        Span<byte> number = stackalloc byte[0x20], text = stackalloc byte[0xFFF];
        for (; next < count; next++)
        {
            if (ini.FindEntry(section, EnbSkillNames.Numbered(number, default, next)) is not { } entry)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BA7B1C, File, 0x72);
                continue;
            }
            if (EnbCrtCType.Installed.Atoi(entry.Key, 0) != next) EnbRetailReport.ReportAssertionFailure(0x00BA7AE4, File, 0x74);
            ReadOnlySpan<byte> name = entry.Value;
            int length = ini.GetString(name, "Skill"u8, default, text);
            if (length == 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BA7AC4, File, 0x7C);
                continue;
            }
            int level = ini.GetInt(name, "MinLevel"u8, 0);
            if (level < 1)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BA7AAC, File, 0x7F);
                continue;
            }
            var colour = ini.GetVector3("AbilityColors"u8, EnbSkillNames.Numbered(number, "Level_"u8, level), Vector3.One);
            colour = ini.GetVector3(name, "Color"u8, colour);
            int skill = EnbSkillNames.FindExact(text[..length]);
            if ((uint)skill >= (uint)s_bySkill.Length)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BA7A60, File, 0x89);
                continue;
            }
            float cost = ini.GetFloat(name, "Cost"u8, 0f);
            length = ini.GetString(name, "Desc"u8, default, text);
            var ability = new EnbSkillAbility { Id10 = next, Skill14 = skill, MinLevel18 = (uint)level, IsActivated1C = activated, Colour20 = colour, Cost2C = unchecked((int)EnbX87.Ftol(cost)) };
            EnbSkillNames.Append(ref ability.Name00, name);
            EnbSkillNames.Append(ref ability.Description30, text[..length]);
            s_all![next] = ability;
            s_bySkill[skill].Add(ability);
        }
    }

    /// <summary>ReleaseSkillAbilityCatalog 00814430.</summary>
    public static void Release()
    {
        if (s_all is null) return;
        foreach (var ability in s_all)
        {
            if (ability is null) continue;
            ability.Name00.Destruct();
            ability.Description30.Destruct();
        }
        s_none.Name00.Destruct();
        s_all = null;
        s_bySkill = [];
    }

    /// <summary>How many numbers there are.</summary>
    public static int Count => All.Length;

    /// <summary>00815260(name) (cdecl): the number of the ability, by its exact name; of two with that name the last one; -1 for none. Retail has a table by name (00BE8DCC), which gives the same.</summary>
    public static int Find(ReadOnlySpan<byte> name)
    {
        var all = All;
        for (int i = all.Length - 1; i >= 0; i--) if (all[i] is { } ability && ability.Name00.Span.SequenceEqual(name)) return i;
        return -1;
    }

    /// <summary>GetSkillAbilityDefinitionById 00815320(number) (cdecl): one that is called "null" for a number that is too high, and for one without an ability, which is reported (line 0xC3).</summary>
    public static EnbSkillAbility Get(int number)
    {
        var all = All;
        if ((uint)number >= (uint)all.Length) return s_none;
        if (all[number] is { } ability) return ability;
        EnbRetailReport.ReportFailIfTriggered(0x00BA7B2C, File, 0xC3);
        return s_none;
    }

    /// <summary>008155B0(skill) (cdecl): its abilities; an empty list for no skill.</summary>
    public static EnbSkillAbilityList OfSkill(int skill)
    {
        _ = All;
        return (uint)skill < (uint)s_bySkill.Length ? s_bySkill[skill] : s_noList;
    }

    /// <summary>GetSkillAbilityFamilyIconAndTint 00815690(number, colour) (cdecl): the picture of its skill, counted for the caller, with its own colour. No such number is reported (line 0xD6): none.</summary>
    public static EnbTextureClass? GetIcon(int number, ref Vector3 colour)
    {
        if ((uint)number >= (uint)All.Length)
        {
            EnbRetailReport.ReportFailIfTriggered(NoAbility, File, 0xD6);
            return null;
        }
        var ability = Get(number);
        colour = ability.Colour20;
        return EnbSkillNames.GetIcon(ability.Skill14);
    }

    /// <summary>BuildSkillAbilityDescriptionText 00815720(text, number, needs a higher level, level) (cdecl; raw where the range is): its name, what it costs, how far it reaches at that level, or at the one it needs when that is higher, and what it
    /// does in lines of 40 letters; with <paramref name="needs"/> the level it needs. No such number is reported (line 0xE5).</summary>
    public static void Describe(ref EnbHeapString text, int number, bool needs, uint level)
    {
        text.Erase(0, EnbHeapString.Npos);
        if ((uint)number >= (uint)All.Length)
        {
            EnbRetailReport.ReportFailIfTriggered(NoAbility, File, 0xE5);
            EnbSkillNames.Append(ref text, "Error: Invalid skill index."u8);
            return;
        }
        var ability = Get(number);
        int range = EnbSkillNames.GetRange(ability.Skill14, Math.Max(ability.MinLevel18, level));
        Span<byte> cost = stackalloc byte[0x40], line = stackalloc byte[0x80];
        if (ability.Cost2C < 0) "Variable"u8.CopyTo(cost);
        else ability.Cost2C.TryFormat(cost, out _, default, System.Globalization.CultureInfo.InvariantCulture);
        EnbSkillNames.Append(ref text, ability.Name00.Span);
        var print = new EnbCrtSnprintf(line, "\n\nEnergy cost: %s\nRange: %0.2fk units\n\n"u8);
        print.Str(cost[..cost.IndexOf((byte)0)]);
        print.Float(range * 0.001f);
        EnbSkillNames.Append(ref text, line[..print.End()]);
        var wrap = new EnbTextWrap();
        wrap.Wrap(ability.Description30.CStr(), 40f, 0);
        for (int i = 0; i < wrap.LineCount; i++)
        {
            text.Append(wrap.Line(i));
            EnbSkillNames.Append(ref text, "\n"u8);
        }
        if (needs)
        {
            line.Clear();
            print = new EnbCrtSnprintf(line, "\nRequires Level %d Skill Upgrade"u8);
            print.Int((int)ability.MinLevel18);
            EnbSkillNames.Append(ref text, line[..print.End()]);
        }
        wrap.Destruct();
    }
}
