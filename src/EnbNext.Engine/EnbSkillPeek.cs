using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One list of the player's own data whose elements are objects with the same fields, and the way to a field of each: what 006A5330 (the skills) and 008139F0 (the abilities) have in common, for retail has the same code twice.
/// It owns nothing. What is not there gives the default and <see cref="EnbPeekState.None"/>. Type: +0x60.</summary>
internal unsafe struct EnbPlayerListPeek
{
    public const int FieldCount = 7;

    private const uint False = 0x00B6F5E0, NoElement = 0x00B914DC, NoContainer = 0x00B90080, NoName = 0x00B90090;

    /// <summary>+4: the name of the list; +0x38: the list, null until <see cref="Bind"/> finds it; +0x3C: how many it has.</summary>
    public EnbAuxDataName Name04;
    public EnbAuxDataObject* List38;
    public int Count3C;
    /// <summary>+0x40: where each field lies in an element, -1 without it.</summary>
    public fixed int Fields40[FieldCount];
    /// <summary>+0x5C</summary>
    public EnbPeekState State5C;
    // The file the reports name, that of the reading of a value, and by how much its lines differ from those of the skills.
    private uint _file, _header;
    private int _lines;
    private byte** _names;

    public void Construct(byte* name, byte** fields, uint file, uint header, int lines)
    {
        Name04.Construct(name);
        _names = fields;
        (_file, _header, _lines) = (file, header, lines);
        List38 = null;
        Count3C = 0;
        State5C = EnbPeekState.None;
        FindFields();
    }

    private static int CountOf(EnbAuxDataObject* list) => (int)(list->End - list->Begin);

    /// <summary>006A53A0 and 00813A60 (tree) (RET 4): the list in that tree, or none.</summary>
    public void Bind(EnbAuxDataObject* tree)
    {
        List38 = null;
        Count3C = 0;
        if (tree != null && *Name04.Text != 0)
        {
            EnbAuxDataProperty* list;
            fixed (EnbAuxDataName* name = &Name04) list = EnbAuxDataLookup.Of(tree)->Find(name);
            if (list != null)
            {
                List38 = list->Vt->AsObject(list);
                if (List38 != null) Count3C = CountOf(List38);
            }
        }
        FindFields();
    }

    /// <summary>006A5BD0 and 00814000: the first element tells where the fields are. Reported: a list without a first element (line 0xEC) or one that is no object (0xEF), a field that is not there (0xF5) or has no name (0xFA). Not as in retail: a list
    /// without any element has no fields, where retail reads its first one.</summary>
    private void FindFields()
    {
        for (int i = 0; i < FieldCount; i++) Fields40[i] = -1;
        if (List38 == null || Count3C == 0) return;
        var first = *List38->Begin;
        if (first == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoElement, _file, 0xEC - _lines + LateLines);
            return;
        }
        var element = first->Vt->AsObject(first);
        if (element == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoContainer, _file, 0xEF - _lines + LateLines);
            return;
        }
        int count = CountOf(element);
        for (int i = 0; i < count; i++)
        {
            var field = element->Begin[i];
            if (field == null) EnbRetailReport.ReportFailIfTriggered(NoElement, _file, 0xF5 - _lines + LateLines);
            else if (field->Name.Text == null) EnbRetailReport.ReportFailIfTriggered(NoName, _file, 0xFA - _lines + LateLines);
            else
            {
                for (int k = 0; k < FieldCount; k++)
                {
                    if (!EnbGadget.TextOf(field->Name.Text).SequenceEqual(EnbGadget.TextOf(_names[k]))) continue;
                    Fields40[k] = i;
                    break;
                }
            }
        }
    }

    // The abilities' lines are 0x1B before those of the skills where an element is looked for, and 0x18 where the fields are.
    private readonly int LateLines => _lines == 0 ? 0 : 3;

    /// <summary>006A5440 and 00813B00: something in the list came with the last update.</summary>
    public readonly bool IsNew() => List38 != null && List38->Property.State > 1;

    /// <summary>SkillState_IsSkillEntryFreshlyUpdated 006A5470(element) (RET 4): something in that element did.</summary>
    public bool IsNew(int element)
    {
        var found = FindElement(element);
        return found != null && found->Property.State > 1;
    }

    private static EnbPeekState StateOf(uint state) => state == 0 ? EnbPeekState.None : state < 2 ? EnbPeekState.Known : EnbPeekState.New;

    /// <summary>006A5A50 and 00813E80 (element) (RET 4): null behind the end, and reported when there is none (line 0xBA) or no object (0xBD).</summary>
    private EnbAuxDataObject* FindElement(int element)
    {
        State5C = EnbPeekState.None;
        if (List38 == null || (uint)element >= (uint)Count3C) return null;
        var property = List38->Begin[element];
        if (property == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoElement, _file, 0xBA - _lines);
            return null;
        }
        var found = property->Vt->AsObject(property);
        if (found == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoContainer, _file, 0xBD - _lines);
            return null;
        }
        State5C = StateOf(found->Property.State);
        return found;
    }

    /// <summary>006A5B10 and 00813F40 (element, field) (RET 8): one that is not valid is given all the same, with the state None. Not there: reported (line 0xD3). Not as in retail: an element with fewer fields than the first one has none there,
    /// where retail reads behind its list.</summary>
    private EnbAuxDataProperty* FindField(int element, int field)
    {
        State5C = EnbPeekState.None;
        int place = Fields40[field];
        if (place == -1) return null;
        var found = FindElement(element);
        if (found == null) return null;
        var property = place < CountOf(found) ? found->Begin[place] : null;
        if (property == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoElement, _file, 0xD3 - _lines);
            State5C = EnbPeekState.None;
            return null;
        }
        State5C = StateOf(property->State);
        return property;
    }

    /// <summary>The value of a field of the class T, or the default; one of another class is asserted.</summary>
    public T Read<T>(int element, int field, int line) where T : unmanaged
    {
        var property = FindField(element, field);
        if (property != null)
        {
            if (property->TypeTag == EnbAuxDataValue<T>.Tag) return ((EnbAuxDataValue<T>*)property)->Value;
            EnbRetailReport.ReportAssertionFailure(False, _header, line);
        }
        State5C = EnbPeekState.None;
        return default;
    }

    /// <summary>The text of a field, which the tree owns; null when it is not there, one of another class is asserted.</summary>
    public byte* ReadText(int element, int field, int line)
    {
        var property = FindField(element, field);
        if (property != null)
        {
            if (property->TypeTag == EnbAuxDataString.Tag) return ((EnbAuxDataString*)property)->Value;
            EnbRetailReport.ReportAssertionFailure(False, _header, line);
        }
        State5C = EnbPeekState.None;
        return null;
    }

    public long ReadTime(int element, int field, int line)
    {
        var property = FindField(element, field);
        if (property != null)
        {
            if (property->TypeTag == EnbAuxDataTime.Tag) return ((EnbAuxDataTime*)property)->Value;
            EnbRetailReport.ReportAssertionFailure(False, _header, line);
        }
        State5C = EnbPeekState.None;
        return 0;
    }
}

/// <summary>What the player has of each skill ("RPGInfo.Skills", skill_data_peek.cpp; 0x60 bytes, constructor 006A5330). The state of the value that was read last is <see cref="State5C"/>. The text "Affiliations" (006A5730) is asked for by the skills
/// window alone (0054915D, <see cref="EnbSkillPage"/>). Type: +0x60.</summary>
public unsafe struct EnbSkillPeek
{
    private const int Level = 0, RecycleTime = 1, LastActivation = 2, Availability = 3, Affiliations = 4, QuestOnlyLevels = 5, MostLevels = 6;

    // 00B913DC
    private static readonly byte** s_fields = EnbSkillPeekNames.Make("Level"u8, "RecycleTime"u8, "LastActivation"u8, "Availability"u8, "Affiliations"u8, "QuestOnlyLevels"u8, "MaxSkillLevels"u8);
    private static readonly byte* s_name = EnbInternedText.Intern("RPGInfo.Skills"u8);

    private EnbPlayerListPeek _list;

    public readonly EnbPeekState State5C => _list.State5C;
    public readonly int Count3C => _list.Count3C;

    /// <summary>006A5330.</summary>
    public void Construct() => _list.Construct(s_name, s_fields, 0x00B914A4, 0x00B9146C, 0);
    /// <summary>006A53A0(tree) (RET 4).</summary>
    public void Bind(EnbAuxDataObject* tree) => _list.Bind(tree);
    /// <summary>006A5440.</summary>
    public readonly bool IsNew() => _list.IsNew();
    /// <summary>006A5470(skill) (RET 4).</summary>
    public bool IsNew(int skill) => _list.IsNew(skill);
    /// <summary>GetSkillLevelByIndex 006A54B0(skill) (RET 4): 0 when he has it not.</summary>
    public int GetLevel(int skill) => _list.Read<int>(skill, Level, 0x8A);
    /// <summary>SkillState_GetRechargeDurationOrOffset 006A5520(into, skill) (RET 8): the milliseconds from one use to the next.</summary>
    public long GetRecycleTime(int skill) => _list.Read<int>(skill, RecycleTime, 0x8A);
    /// <summary>SkillState_GetRechargeBaseTime 006A55B0(into, skill) (RET 8): when it was used last.</summary>
    public long GetLastActivation(int skill) => _list.ReadTime(skill, LastActivation, 0x82);
    /// <summary>006A5640(skill) (RET 4): four numbers, the first of them 0 or 1 for a skill he cannot have.</summary>
    public EnbSkillAvailability GetAvailability(int skill) => _list.Read<EnbSkillAvailability>(skill, Availability, 0x90);
    /// <summary>006A5730(into, skill) (RET 8; decompile): who alone can have it, for 0054915D; the tree owns the text, null when it is not there (retail: an empty copy).</summary>
    public byte* GetAffiliations(int skill) => _list.ReadText(skill, Affiliations, 0x9C);
    /// <summary>006A5970(skill) (RET 4): from that level on only a mission gives the next one.</summary>
    public int GetQuestOnlyLevels(int skill) => _list.Read<int>(skill, QuestOnlyLevels, 0x8A);
    /// <summary>006A59E0(skill) (RET 4): the highest level he can have.</summary>
    public int GetMostLevel(int skill) => _list.Read<int>(skill, MostLevels, 0x8A);
}

/// <summary>What the player can do now with each ability ("RPGInfo.SkillAbilities", skill_ability_peek.cpp; 0x60 bytes, constructor 008139F0). Type: +0x60.</summary>
public unsafe struct EnbSkillAbilityPeek
{
    private const int Targets = 2, Range = 3, Validity = 5, WhileIncapacitated = 6;

    // 00BA7910
    private static readonly byte** s_fields = EnbSkillPeekNames.Make("HasAbility"u8, "Usage"u8, "Targets"u8, "Range"u8, "Radius"u8, "Validity"u8, "CanBeUsedWhileIncapacitated"u8);
    private static readonly byte* s_name = EnbInternedText.Intern("RPGInfo.SkillAbilities"u8);

    private EnbPlayerListPeek _list;

    /// <summary>SkillAbilityRuntimeMap_Ctor 008139F0.</summary>
    public void Construct() => _list.Construct(s_name, s_fields, 0x00BA7990, 0x00BA7950, 0x1B);
    /// <summary>00813A60(tree) (RET 4).</summary>
    public void Bind(EnbAuxDataObject* tree) => _list.Bind(tree);
    /// <summary>00813B00.</summary>
    public readonly bool IsNew() => _list.IsNew();
    /// <summary>GetSkillAbilityTargets 00813C50(ability) (RET 4): bits, what it works on.</summary>
    public uint GetTargets(int ability) => (uint)_list.Read<EnbAbilityTargets>(ability, Targets, 0x86);
    /// <summary>GetSkillAbilityRange 00813CC0(ability) (RET 4).</summary>
    public int GetRange(int ability) => _list.Read<int>(ability, Range, 0x86);
    /// <summary>GetSkillAbilityValidity 00813DA0(ability) (RET 4): bits, why it cannot be used now; 0 when it can.</summary>
    public uint GetValidity(int ability) => (uint)_list.Read<EnbAbilityValidity>(ability, Validity, 0x86);
    /// <summary>00813E10(ability) (RET 4).</summary>
    public bool CanBeUsedWhileIncapacitated(int ability) => _list.Read<byte>(ability, WhileIncapacitated, 0x86) != 0;
}

internal static unsafe class EnbSkillPeekNames
{
    public static byte** Make(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, ReadOnlySpan<byte> c, ReadOnlySpan<byte> d, ReadOnlySpan<byte> e, ReadOnlySpan<byte> f, ReadOnlySpan<byte> g)
    {
        var names = (byte**)System.Runtime.CompilerServices.RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(EnbSkillPeekNames), EnbPlayerListPeek.FieldCount * sizeof(byte*));
        names[0] = EnbInternedText.Intern(a);
        names[1] = EnbInternedText.Intern(b);
        names[2] = EnbInternedText.Intern(c);
        names[3] = EnbInternedText.Intern(d);
        names[4] = EnbInternedText.Intern(e);
        names[5] = EnbInternedText.Intern(f);
        names[6] = EnbInternedText.Intern(g);
        return names;
    }
}
