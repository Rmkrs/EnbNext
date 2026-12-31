using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a skill brings, beside the list of the skills, and its training (0xDC bytes, vtable 00AEF3B0; 005482B0..00549620): its name with the words of its level, what it is about, what the level brings and what the next one,
/// what is missing for it and what it costs. The model is TSI12C. The button that trains it asks nothing, as in retail: one click, one packet; it works while the server says that the next level can be learned. Managed with the other
/// windows. Type: base +0xAC, +0xDC.</summary>
public sealed unsafe class EnbSkillTrainingWindow : EnbMeshWindow
{
    public const int ExitId = 1, TrainId = 2, BackId = 3;
    private const int Room = 0x40;

    // The bits of the second number of "Availability".
    private const uint NeedsLevel = 1, NeedsPoints = 2, NeedsCombat = 8, NeedsTrade = 0x10, NeedsExplore = 0x20, AtTheTop = 0x40, NotForHim = 0x80;

    private static ReadOnlySpan<byte> LayoutFile => "fa_tsi12c.ini\0"u8;

    /// <summary>+0xAC: the skill.</summary>
    public int SkillAC { get; private set; }
    /// <summary>+0xB4 / +0xB8.</summary>
    public EnbUiButtonGadget? TrainB4 { get; private set; }
    /// <inheritdoc cref="TrainB4"/>
    public EnbUiButtonGadget? ExitB8 { get; private set; }
    /// <summary>+0xBC: the texts of the model.</summary>
    private EnbAttachedTextSet? _textsBC;
    /// <summary>+0xC0..+0xD8, counted: the heads of what the level brings and of what there is before it is learned, that of the next level (nothing is done with it), and what stands on the button, the points, what is missing and what it costs.</summary>
    private EnbInterfaceTextElementRenderObj? _levelC0, _notYetC4, _nextC8, _buttonCC, _pointsD0, _needsD4, _costsD8;

    /// <summary>005482B0(sclient) (RET 4).</summary>
    public EnbSkillTrainingWindow(IEnbInterfaceClient? client) : base(new EnbBridgeInterfaceMesh("TSI12C", 1), client, 0xDC)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
    }

    /// <summary>vt+0 00548410 -> 00548440.</summary>
    protected override void Destruct()
    {
        _textsBC = null;
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        Let(ref _costsD8);
        Let(ref _needsD4);
        Let(ref _pointsD0);
        Let(ref _buttonCC);
        Let(ref _nextC8);
        Let(ref _notYetC4);
        Let(ref _levelC0);
        base.Destruct();
    }

    private static void Let(ref EnbInterfaceTextElementRenderObj? text)
    {
        text?.ReleaseRef();
        text = null;
    }

    /// <summary>vt+0x54 00548610.</summary>
    public override void Load()
    {
        ExitB8 = new EnbUiButtonGadget(Mesh84, "EXIT", 0x55, 3);
        Gadgets64.Add(ExitB8, ExitId, View48);
        TrainB4 = new EnbUiButtonGadget(Mesh84, "UPGRADE", 0x55, 3);
        Gadgets64.Add(TrainB4, TrainId, View48);
        var texts = EnbAttachedTexts.Instance!;
        var model = Mesh84.Model1C;
        _textsBC = texts.Peek(model);
        _levelC0 = texts.Hold("LVL_ATT\0"u8, model);
        _notYetC4 = texts.Hold("NOT_ACQUIRED_ATT\0"u8, model);
        _nextC8 = texts.Hold("NEXT_LVL_ATT\0"u8, model);
        _buttonCC = texts.Hold("UPGRADE_BUTTON_ATT\0"u8, model);
        _pointsD0 = texts.Hold("POINTS_AVAILABLE_ATT\0"u8, model);
        _needsD4 = texts.Hold("UPGRADE_REQUIRES_ATT\0"u8, model);
        _costsD8 = texts.Hold("UPGRADE_COSTS_ATT\0"u8, model);
        Gadgets64.Add(new EnbWindowBackGadget(model), BackId, View48);
    }

    /// <summary>vt+0x68 00548C50(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                Close();
                return true;
            case TrainId:
                EnbBridgeInterfaceMesh.PlaySound("skill_train_1.wav"u8);
                Client40!.SendTrainSkill(SkillAC);
                return true;
            default:
                return false;
        }
    }

    // 00B79F04: the word before the name, by the level.
    private static ReadOnlySpan<byte> WordOf(int level) => level switch
    {
        2 => "Improved"u8,
        3 => "Advanced"u8,
        4 => "Expert"u8,
        5 => "Super"u8,
        6 => "Ultra"u8,
        7 => "Master"u8,
        8 => "Extreme"u8,
        9 => "Awesome"u8,
        _ => default,
    };

    // The parts one after the other, cut at the room of retail's text, with a 0 behind it.
    private static Span<byte> Say(Span<byte> into, scoped ReadOnlySpan<byte> a, scoped ReadOnlySpan<byte> b = default, scoped ReadOnlySpan<byte> c = default)
    {
        into.Clear();
        int at = 0;
        Add(into, a, ref at);
        Add(into, b, ref at);
        Add(into, c, ref at);
        return into;

        static void Add(Span<byte> into, ReadOnlySpan<byte> part, ref int at)
        {
            int length = Math.Min(part.Length, into.Length - 1 - at);
            part[..length].CopyTo(into[at..]);
            at += length;
        }
    }

    private static Span<byte> Say(Span<byte> into, scoped ReadOnlySpan<byte> before, int number, scoped ReadOnlySpan<byte> after = default)
    {
        Span<byte> digits = stackalloc byte[0xC];
        return Say(into, before, EnbSkillNames.Numbered(digits, default, number), after);
    }

    // Lines of a text without its 0; a C text that is none is empty (retail falls).
    private void SetLines(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text)
    {
        EnbHeapString copy = default;
        copy.Construct();
        EnbSkillNames.Append(ref copy, text);
        _textsBC!.SetLines(name, new ReadOnlySpan<byte>(copy.CStr(), (int)copy.Length + 1));
        copy.Destruct();
    }

    private static ReadOnlySpan<byte> TextOf(byte* text) => text == null ? default : EnbGadget.TextOf(text);

    /// <summary>00548D60(list of the skills, skill, kind of player) (RET 0xC; raw): opens it with that skill. The first number of "Availability" 3, or a level that only a mission can give next ("QuestOnlyLevels" is not above his), and it cannot be trained here;
    /// the second says what is missing, the third how much of it, the fourth the points it costs. (Retail falls over a skill without a category; here its colour is that of the rest.)</summary>
    public void Show(EnbSkillData skills, int skill, uint kind)
    {
        SkillAC = skill;
        var can = skills.Skills50.GetAvailability(skill);
        int level = skills.Skills50.GetLevel(skill);
        bool elsewhere = can.Value0 == 3 || level >= skills.Skills50.GetQuestOnlyLevels(skill);
        var category = TextOf(EnbSkillNames.GetCategory(skill));
        var name = TextOf(EnbSkillNames.GetName(skill));
        var title = EnbAttachedTexts.Instance!.Get("TITLE_ATT\0"u8, Mesh84.Model1C);
        Span<byte> text = stackalloc byte[Room];
        Vector3 colour;
        if (category.SequenceEqual("Combat"u8)) colour = new Vector3(0.5f, 1f, 0.5f);
        else if (category.SequenceEqual("Trade"u8)) colour = new Vector3(0.75f, 0.25f, 1f);
        else if (category.SequenceEqual("Explore"u8)) colour = new Vector3(0.2f, 0.5f, 1f);
        else colour = Vector3.Zero;
        if (colour != Vector3.Zero) Say(text, WordOf(level), " "u8, name);
        else
        {
            Span<byte> word = stackalloc byte[Room];
            Say(word, name, " Level "u8);
            Say(text, TextOfSpan(word), level);
            colour = new Vector3(0f, 1f, 1f);
        }
        title.SetTextWidgetText(text, 0);
        title.Colour494 = new Vector4(colour, title.Colour494.W);
        title.Colour4A4 = title.Colour494;
        SetLines("WRAP_SKILL_DESC_ATT\0"u8, TextOf(EnbSkillNames.GetDescription(skill)));
        _levelC0!.SetHidden(level == 0);
        _notYetC4!.SetHidden(level != 0);
        SetLines("WRAP_LEVEL_DETAIL_ATT\0"u8, level == 0 ? EnbSkillNames.GetTrainer(skill, kind) : EnbSkillNames.GetLevelText(skill, (uint)level));
        uint needs = can.Value4;
        int much = (int)can.Value8;
        if ((needs & AtTheTop) != 0)
        {
            SetLines("WRAP_NEXT_LEVEL_DETAIL_ATT\0"u8, "You have already attained the maximum level for this skill."u8);
            Say(text, "Maximum Level Attained"u8);
        }
        else
        {
            SetLines("WRAP_NEXT_LEVEL_DETAIL_ATT\0"u8, EnbSkillNames.GetLevelText(skill, (uint)(level + 1)));
            if ((needs & NotForHim) != 0) Say(text, TextOf(skills.Skills50.GetAffiliations(skill)), " Only."u8);
            else if (elsewhere) text.Clear();
            else if ((needs & NeedsLevel) != 0) Say(text, "Upgrade requires level "u8, much);
            else if ((needs & NeedsCombat) != 0) Say(text, "Requires combat level "u8, much);
            else if ((needs & NeedsTrade) != 0) Say(text, "Requires trade level "u8, much);
            else if ((needs & NeedsExplore) != 0) Say(text, "Requires explore level "u8, much);
            else Say(text, (needs & NeedsPoints) != 0 ? "Insufficient skill points"u8 : " "u8);
        }
        _needsD4!.SetTextWidgetText(text, 0);
        _pointsD0!.SetTextWidgetText(Say(text, "Skill points available: "u8, skills.GetPoints()), 0);
        _costsD8!.SetTextWidgetText(!elsewhere && (needs & AtTheTop) == 0 ? Say(text, "Upgrade costs "u8, (int)can.ValueC, " skill points"u8) : Say(text, " "u8), 0);
        Open();
        SetTrains(needs == 0 && !elsewhere);
    }

    private static ReadOnlySpan<byte> TextOfSpan(ReadOnlySpan<byte> text) => text[..text.IndexOf((byte)0)];

    /// <summary>005494E0(on) (RET 4; raw): the button and what stands on it, or what is missing in its place.</summary>
    private void SetTrains(bool on)
    {
        TrainB4!.SetEnabled(on);
        TrainB4.SetHidden(!on);
        _buttonCC!.SetHidden(!on);
        _needsD4!.SetHidden(on);
    }
}
