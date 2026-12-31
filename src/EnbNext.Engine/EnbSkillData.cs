using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The skills of the player as the slots of a window (skill_data.cpp; 0x110 bytes, vtable 00AFD524, constructor 006A45D0): a slot for each skill he can have, by the numbers of <see cref="EnbSkillNames"/>, and what there is to say of each
/// and of what it can do. Type: +0x110.</summary>
public sealed unsafe class EnbSkillData : EnbSlotDataBase
{
    /// <summary>00B91300: skill_data.cpp.</summary>
    private const uint File = 0x00B91300, NoTree = 0x00B912EC, NoInt = 0x00B912E0, NoTime = 0x00B91334, NoClient = 0x00B7DB1C;

    private static readonly byte* s_points = EnbInternedText.Intern("RPGInfo.SkillPoints"u8);
    private static readonly byte* s_powerup = EnbInternedText.Intern("RPGInfo.SkillPowerupAbilityNumber"u8);
    private static readonly byte* s_powerupStart = EnbInternedText.Intern("RPGInfo.SkillPowerupStart"u8);
    private static readonly byte* s_powerupEnd = EnbInternedText.Intern("RPGInfo.SkillPowerupEnd"u8);

    /// <summary>+0x50: what he has of each skill; +0xB0: what he can do now with each ability.</summary>
    public EnbSkillPeek Skills50;
    public EnbSkillAbilityPeek AbilitiesB0;

    /// <summary>006A45D0(client) (RET 4).</summary>
    public EnbSkillData(IEnbInterfaceClient? client) : base(client, 0x110)
    {
        Skills50.Construct();
        AbilitiesB0.Construct();
        Bind();
    }

    private void Bind()
    {
        var tree = Find1C();
        Skills50.Bind(tree);
        AbilitiesB0.Bind(tree);
    }

    /// <summary>vt+0x18 006A4F00.</summary>
    public override bool IsNew18() => Skills50.IsNew() || AbilitiesB0.IsNew();

    /// <summary>vt+0x1C 006A4EE0: the tree of the player himself; he is no object it listens to.</summary>
    protected override EnbAuxDataObject* Find1C() => Client20 is { } client ? client.PlayerTree12C0 : null;

    /// <summary>vt+0x20 006A4F40 (decompile): once, while there are no slots yet. A skill he cannot have (0 or 1 in the first number of "Availability") is an empty place. No skills at all are asserted (line 0x9B).</summary>
    protected override bool Fill20()
    {
        if (Keys40.Count != 0) return false;
        base.Clear();
        int count = EnbSkillNames.Count;
        if (count == 0) EnbRetailReport.ReportAssertionFailure(0x00B913A4, File, 0x9B);
        for (int i = 0; i < count; i++)
        {
            if (Skills50.GetAvailability(i).Value0 is 0 or 1)
            {
                Items30.Append(-1);
                continue;
            }
            Items30.Append(Keys40.Count);
            Keys40.Append(i);
        }
        return true;
    }

    /// <summary>vt+0x24 006A4EA0: the lists of the tree as it is now, and no slots.</summary>
    public override void Clear()
    {
        Bind();
        base.Clear();
    }

    // Not there or not valid: reported with that line, 0.
    private int ReadInt(byte* text, int noTree, int none)
    {
        if (AuxData24 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoTree, File, noTree);
            return 0;
        }
        EnbAuxDataName name = default;
        name.Construct(text);
        var value = EnbAuxDataTrees.FindValidValue<int>(AuxData24, &name);
        if (value != null) return value->Value;
        EnbRetailReport.ReportFailIfTriggered(NoInt, File, none);
        return 0;
    }

    /// <summary>GetAvailableSkillPoints 006A47E0 (reported, lines 0x3E and 0x41).</summary>
    public int GetPoints() => ReadInt(s_points, 0x3E, 0x41);

    /// <summary>SkillData_GetPowerupAbilityNumber 006A4B40 (reported, lines 0x59 and 0x5C): the ability that is being prepared; the server says -1 for none.</summary>
    public int GetPowerupAbility() => ReadInt(s_powerup, 0x59, 0x5C);

    // shared/duration.h: the milliseconds in 32 bits; more than that is reported (line 0xBE).
    private uint ReadTime(byte* text, int noTree, int none)
    {
        if (AuxData24 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoTree, File, noTree);
            return 0;
        }
        EnbAuxDataName name = default;
        name.Construct(text);
        var time = EnbAuxDataTrees.FindTime(AuxData24, &name);
        if (time == null || time->Property.State == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(NoTime, File, none);
            return 0;
        }
        if (time->Value > int.MaxValue)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B73118, 0x00B7312C, 0xBE);
            return int.MaxValue;
        }
        return time->Value < int.MinValue ? 0x80000000 : (uint)time->Value;
    }

    /// <summary>SkillData_GetPowerupProgress 006A4C20 (raw at the end): how far that is, 0 to 1; 0 before it begins and when it is over. No client is reported (line 0x63), no tree and no times too (0x48, 0x4A; 0x50, 0x52).</summary>
    public float GetPowerupProgress()
    {
        if (Client20 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0x63);
            return 0f;
        }
        uint start = ReadTime(s_powerupStart, 0x48, 0x4A), end = ReadTime(s_powerupEnd, 0x50, 0x52), now = client.FrameTime10BC;
        if (now >= end || start >= now) return 0f;
        return (float)((double)(now - start) / (int)(end - start));
    }
}
