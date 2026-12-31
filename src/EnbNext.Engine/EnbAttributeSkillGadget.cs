using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A skill in the list of the window of skills (0x114 bytes, vtable 00AF9D1C, 42 slots; gd_attrb_skills.cpp 00662DC0..00665110): its name on a button, a dot for each level, dark while the player does not have it, and, for a skill that is
/// used, large with the abilities in it. The window makes one for each place of its list and says which skill it shows (<see cref="Attach"/>) and where (<see cref="Show"/>). Managed like every gadget. Type: +0x114.</summary>
public sealed unsafe class EnbAttributeSkillGadget : EnbUiButtonGadget
{
    /// <summary>00B8CCCC: gd_attrb_skills.cpp.</summary>
    private const uint File = 0x00B8CCCC, NoAttachTo = 0x00B8CD4C;

    /// <summary>The dots a skill has at most, and the abilities.</summary>
    public const int MaxSkills = 11, MaxAbilities = 7;

    /// <summary>+0x64: what its model hangs on, the list of the window; counted.</summary>
    public EnbRenderObjClass? AttachTo64 { get; private set; }
    /// <summary>+0x68: the skills of the player, counted.</summary>
    public EnbSkillData? SkillData68 { get; private set; }
    /// <summary>+0x6C: which one; -1 none.</summary>
    public int Skill6C { get; private set; } = -1;
    /// <summary>+0x70: the model "TSI12D".</summary>
    public readonly EnbRenderObjClass Model70;
    /// <summary>+0x74 / +0x78: the button with and without abilities; +0x7C / +0x80: what lies dark over it.</summary>
    public readonly EnbRenderObjClass? LargeBttn74, SmallBttn78, LargeDarken7C, SmallDarken80;
    /// <summary>+0x84: he can learn the next level.</summary>
    public readonly EnbRenderObjClass? UpgradeRObj84;
    /// <summary>+0x88: the dot under the mouse; -1 none.</summary>
    public int Dot88 { get; private set; } = -1;
    /// <summary>+0x8C.</summary>
    public readonly EnbRenderObjClass?[] Dots8C = new EnbRenderObjClass?[MaxSkills];
    /// <summary>+0xB8 / +0xD4: where an ability is drawn, and the frame round it.</summary>
    public readonly EnbRenderObjClass?[] IconsB8 = new EnbRenderObjClass?[MaxAbilities], BoxesD4 = new EnbRenderObjClass?[MaxAbilities];
    /// <summary>+0xF0 (its entries +0xF4..+0xFC): the slots of its abilities, which are the window's.</summary>
    private readonly EnbStdVector<EnbSlotGadget> _slotsF0 = new();
    /// <summary>+0x100: the name.</summary>
    public readonly EnbInterfaceTextElementRenderObj Name100;
    /// <summary>+0x104 / +0x108: his level, and the highest he can have.</summary>
    public int Level104 { get; private set; }
    /// <summary>+0x108.</summary>
    public int MostLevel108 { get; private set; } = MaxSkills;
    /// <summary>+0x10C: he can learn the next level now; +0x10D: it is large.</summary>
    public bool CanUpgrade10C { get; private set; }
    /// <summary>+0x10D.</summary>
    public bool Large10D { get; private set; }
    /// <summary>+0x110: how many abilities it shows.</summary>
    public int Abilities110 { get; private set; }

    /// <summary>The slots of its abilities.</summary>
    public ReadOnlySpan<EnbSlotGadget> Slots => _slotsF0.AsSpan();

    /// <summary>00662DC0 (thunk 00409F89; raw). A part that is not there is asserted (lines 0x4F to 0x53, 0x64, 0x68), a dot is not.</summary>
    public EnbAttributeSkillGadget() : base(null, 5, DimsHeld | DimsOff)
    {
        Model70 = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI12D")!;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Model70, true);
        Name100 = new EnbInterfaceTextElementRenderObj("SKILL_NAME_ATT\0"u8, null, null);
        Model70.AddSubObjectToBone(Name100, "DESC00");
        LargeBttn74 = Part("HIGHLIGHT01", 0x00B8CCC0, 0x4F);
        SmallBttn78 = Part("HIGHLIGHT00", 0x00B8CCA4, 0x50);
        LargeDarken7C = Part("DARKEN01", 0x00B8CC88, 0x51);
        SmallDarken80 = Part("DARKEN00", 0x00B8CC6C, 0x52);
        UpgradeRObj84 = Part("UP00", 0x00B8CC54, 0x53);
        LargeDarken7C?.SetStaticSortLevel(Name100.GetStaticSortLevel() - 1);
        SmallDarken80?.SetStaticSortLevel(Name100.GetStaticSortLevel() - 1);
        for (int i = 0; i < MaxSkills; i++) Dots8C[i] = Model70.GetSubObjectByName(EnbSlotRenders.PartName("DOT00_%02d", i));
        for (int i = 0; i < MaxAbilities; i++)
        {
            BoxesD4[i] = Part(EnbSlotRenders.PartName("SKILL_BOX%02d", i), 0x00B8CC1C, 0x64);
            IconsB8[i] = Part(EnbSlotRenders.PartName("ICON_BOX%02d", i), 0x00B8CBF8, 0x68);
        }
        SetObject(SmallBttn78);
    }

    private EnbRenderObjClass? Part(string name, uint text, int line)
    {
        var part = Model70.GetSubObjectByName(name);
        if (part is null) EnbRetailReport.ReportAssertionFailure(text, File, line);
        return part;
    }

    /// <summary>vt+0 006636B0 -&gt; 006636E0 (decompile): no object, the name out of the model, and all it counts.</summary>
    protected override void Destruct()
    {
        SetObject(null);
        Name100.RemoveFromScene();
        Name100.ReleaseRef();
        _slotsF0.Tidy();
        foreach (var box in BoxesD4) box?.ReleaseRef();
        foreach (var icon in IconsB8) icon?.ReleaseRef();
        foreach (var dot in Dots8C) dot?.ReleaseRef();
        UpgradeRObj84?.ReleaseRef();
        SmallDarken80?.ReleaseRef();
        LargeDarken7C?.ReleaseRef();
        SmallBttn78?.ReleaseRef();
        LargeBttn74?.ReleaseRef();
        Model70.ReleaseRef();
        SkillData68?.ReleaseRef();
        SkillData68 = null;
        AttachTo64?.ReleaseRef();
        AttachTo64 = null;
        base.Destruct();
    }

    // ---- as a gadget ----

    /// <summary>vt+0x24 00663B50(position, frame, with arrows) (RET 0xC): the dot under the mouse flashes, without one the button.</summary>
    public override EnbRenderObjClass? GetFlashObject(ref Vector3 position, ref float frame, bool arrows)
    {
        if (Dot88 == -1) return base.GetFlashObject(ref position, ref frame, arrows);
        var dot = Dots8C[Dot88]!;
        dot.ValidateTransform();
        position = new Vector3(dot.Transform.M14, dot.Transform.M24, dot.Transform.M34);
        return dot;
    }

    /// <summary>vt+0x28 00663DA0(layer) (RET 4): its slots and itself.</summary>
    public override void SetView(ref readonly EnbRenderLayer layer)
    {
        foreach (var slot in _slotsF0.AsSpan()) slot.SetView(in layer);
        base.SetView(in layer);
    }

    /// <summary>vt+0x30 00663950(x, y) (RET 8; decompile): hit, it looks for the dot that is under the mouse; the tooltip says what that level brings. More levels than dots are reported ("lp &gt;= MAX_SKILLS" 00B8CD38, line 0x88).</summary>
    public override bool HitTest(float x, float y)
    {
        if (!base.HitTest(x, y))
        {
            ForgetDot();
            return false;
        }
        bool changed = false;
        if (Dot88 != -1)
        {
            if (IsUnder(Dots8C[Dot88], x, y)) return true;
            Dot88 = -1;
            changed = true;
        }
        for (int i = 0; i < MostLevel108; i++)
        {
            if (i >= MaxSkills)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8CD38, File, 0x88);
                break;
            }
            if (!IsUnder(Dots8C[i], x, y)) continue;
            Dot88 = i;
            changed = true;
            break;
        }
        if (changed) SetSkillTooltip();
        return true;
    }

    private bool IsUnder(EnbRenderObjClass? dot, float x, float y) => dot is not null && EnbRenderObjFunctions.IsUnderScreenPoint(dot, x, y, Layer38.Scene1C, Layer38.Camera20);

    private void ForgetDot()
    {
        if (Dot88 == -1) return;
        Dot88 = -1;
        SetSkillTooltip();
    }

    // ---- the skill ----

    /// <summary>vt+0xA4 00663BE0(anew) (RET 4; decompile): his level and what he can have of it, when the server said something new of the skill or <paramref name="anew"/>. In no list: reported (line 0xAB); no skills: asserted
    /// (ref_ptr.h 00B78758, line 0x164), which ends the client in retail: refused.</summary>
    public void Step(bool anew)
    {
        if (AttachTo64 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoAttachTo, File, 0xAB);
            return;
        }
        if (SkillData68 is not { } data)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B78748, 0x00B78758, 0x164);
            return;
        }
        if (!anew && !data.Skills50.IsNew(Skill6C)) return;
        var availability = data.Skills50.GetAvailability(Skill6C);
        Level104 = data.Skills50.GetLevel(Skill6C);
        MostLevel108 = data.Skills50.GetMostLevel(Skill6C);
        CanUpgrade10C = availability.Value4 == 0 && availability.Value0 == 4;
        (Large10D ? LargeDarken7C : SmallDarken80)?.SetHidden(Level104 >= 1);
        UpgradeRObj84?.SetHidden(!CanUpgrade10C);
        ShowDots();
        SetSkillTooltip();
    }

    /// <summary>00663DF0(window, skill, kind of player) (thunk 0040C130, RET 0xC; decompile): it shows that skill of the window's list from now on, with a slot of the window for each ability that is used and that such a player can reach. How many; -1
    /// for a fault, all of which are reported: no window (00B8CE08, line 0xE4), a skill already (00B8CDFC, 0xE7; 00B8CDF0, 0xE8), parts that are not there (0xEA to 0xED), a window without a list (0xF0). A place without its parts is reported
    /// (00B8CDA4, line 0x104; 00B8CD98, 0x105) and passed over; more abilities than places, no slot and a slot without a skill are asserted (00B8CD58, 0x130; 00B88D50, 0x124; 00B8CD88, 0x121).
    /// <paramref name="attachTo"/>: +0xBC of the window of skills, which has its list there (<see cref="EnbSkillPage"/>).</summary>
    public int Attach(EnbSlotWindow? window, EnbRenderObjClass? attachTo, int skill, uint kind)
    {
        if (window is null) return Fault(0x00B8CE08, 0xE4);
        if (AttachTo64 is not null) return Fault(0x00B8CDFC, 0xE7);
        if (SkillData68 is not null) return Fault(0x00B8CDF0, 0xE8);
        if (LargeBttn74 is null) return Fault(0x00B8CDE0, 0xEA);
        if (SmallBttn78 is null) return Fault(0x00B8CDD0, 0xEB);
        if (LargeDarken7C is null) return Fault(0x00B8CDC0, 0xEC);
        if (SmallDarken80 is null) return Fault(0x00B8CDB0, 0xED);
        attachTo?.AddRef();
        AttachTo64 = attachTo;
        if (attachTo is null) return Fault(NoAttachTo, 0xF0);
        SkillData68 = window.Data98 as EnbSkillData;
        SkillData68?.AddRef();
        Skill6C = skill;
        byte* name = EnbSkillNames.GetName(skill);
        Name100.SetTextWidgetText(new ReadOnlySpan<byte>(name, EnbStringEditor.StrLen(name) + 1), 0);
        var list = EnbSkillAbilities.OfSkill(skill);
        Abilities110 = list.ActivatedCount10;
        var abilities = list.Abilities;
        int at = 0, count = 0;
        for (int i = 0; i < MaxAbilities; i++)
        {
            if (IconsB8[i] is not { } icon)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8CDA4, File, 0x104);
                continue;
            }
            if (BoxesD4[i] is not { } box)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8CD98, File, 0x105);
                continue;
            }
            icon.SetHidden(true);
            box.SetHidden(true);
            if (at == abilities.Length) continue;
            var ability = abilities[at++]; // none is asserted in retail ("ability" 00B8CD7C, line 0x129); here there is always one
            if (!ability.IsActivated1C || ability.MinLevel18 > (uint)EnbSkillNames.GetMostLevel(Skill6C, kind)) continue;
            if (window.AddSlot(icon, Skill6C) is not { } slot)
            {
                EnbRetailReport.ReportAssertionFailure(0x00B88D50, File, 0x124);
                continue;
            }
            _slotsF0.PushBack(slot);
            count++;
            if (slot.Render64 is EnbSkillRender render) render.SetAbility(ability.Id10, true);
            else EnbRetailReport.ReportAssertionFailure(0x00B8CD88, File, 0x121);
        }
        if (at != abilities.Length) EnbRetailReport.ReportAssertionFailure(0x00B8CD58, File, 0x130);
        return Abilities110 = count;
    }

    private static int Fault(uint text, int line)
    {
        EnbRetailReport.ReportFailIfTriggered(text, File, line);
        return -1;
    }

    /// <summary>00664430 (thunk 00413809; decompile): it goes, and shows no skill any more. The slots are the window's, which frees them.</summary>
    public void Detach()
    {
        Hide();
        AttachTo64?.ReleaseRef();
        AttachTo64 = null;
        SkillData68?.ReleaseRef();
        SkillData68 = null;
        Skill6C = -1;
        Abilities110 = 0;
        _slotsF0.Erase(0, _slotsF0.Count);
    }

    /// <summary>00664500 (thunk 004116FD; decompile): his level is another: an ability he can use now tells the window of its presses, one he cannot does not.</summary>
    public void StepSlots()
    {
        foreach (var slot in _slotsF0.AsSpan())
        {
            if (!slot.IsEnabled()) continue;
            bool can = CanUse(((EnbSkillRender)slot.Render64!).Ability34);
            if (can == slot.Tells68) continue;
            slot.Tells68 = can;
            slot.Dim();
            slot.Undim();
        }
    }

    private bool CanUse(int ability) => EnbSkillAbilities.Get(ability).MinLevel18 <= (uint)Level104;

    // ---- shown and hidden ----

    /// <summary>006645A0(place, with its abilities) (thunk 00404309, RET 8; decompile, raw at the start): in that place of the list ("FILL_BONE%02d" 00B8CE0C), large when it has abilities to show. How many it has; in no list: reported
    /// (line 0x168), 0. A slot without a skill is reported (00B8A47C, line 0x187).</summary>
    public int Show(int place, bool withAbilities)
    {
        ForgetDot();
        if (AttachTo64 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoAttachTo, File, 0x168);
            return 0;
        }
        AttachTo64.AddSubObjectToBone(Model70, EnbSlotRenders.PartName("FILL_BONE%02d", place));
        Large10D = Abilities110 != 0 && withAbilities;
        LargeBttn74!.SetHidden(!Large10D);
        SmallBttn78!.SetHidden(Large10D);
        SetObject(Large10D ? LargeBttn74 : SmallBttn78);
        LargeDarken7C!.SetHidden(true);
        SmallDarken80!.SetHidden(true);
        SetSelected(false);
        Step(true);
        if (withAbilities)
        {
            var slots = _slotsF0.AsSpan();
            for (int i = 0; i < slots.Length; i++)
            {
                BoxesD4[i]!.SetHidden(false);
                slots[i].SetEnabled(true);
                slots[i].SetHidden(false);
                if (slots[i].Render64 is EnbSkillRender render) slots[i].Tells68 = CanUse(render.Ability34);
                else EnbRetailReport.ReportFailIfTriggered(0x00B8A47C, File, 0x187);
            }
        }
        SetEnabled(true);
        return Abilities110;
    }

    /// <summary>006647F0 (thunk 0040FC86; decompile): out of the list with its slots; nothing when it is.</summary>
    public void Hide()
    {
        if (!IsEnabled()) return;
        SetEnabled(false);
        var slots = _slotsF0.AsSpan();
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].SetEnabled(false);
            slots[i].SetHidden(true);
            slots[i].Tells68 = false;
            BoxesD4[i]!.SetHidden(true);
        }
        Model70.RemoveFromScene();
    }

    /// <summary>00664890(on) (thunk 00408C1A, RET 4; decompile): the picture of the chosen one ("I_BLANK_SEL.tga" 00B8CE2C) or of every other ("co0101.tga" 00B8CE1C).</summary>
    public void SetSelected(bool on)
    {
        if (EnbW3DAssetManager.Instance!.GetTexture(on ? "I_BLANK_SEL.tga" : "co0101.tga", 0, 0, true) is not { } texture) return;
        SetTexture(texture);
        texture.ReleaseRef();
    }

    /// <summary>006649F0 and 00664AE0(dot, lit) (decompile): lit up to his level ("IF_DOT01.tga" 00B8CE40), empty up to the highest ("IF_DOT00.tga" 00B8CE50), all from the highest on hidden, also those of a level above it. (Retail reads behind its dots for more levels than those; here they end.)</summary>
    private void ShowDots()
    {
        for (int i = 0; i < MaxSkills; i++)
        {
            if (Dots8C[i] is not { } dot) continue;
            bool lit = i < Level104, shown = i < MostLevel108;
            if ((lit || shown) && EnbW3DAssetManager.Instance!.GetTexture(lit ? "IF_DOT01.tga" : "IF_DOT00.tga", 0, 0, true) is { } texture)
            {
                EnbClientAvatarObject.ReplaceMaterialTexture(dot, texture, 0);
                texture.ReleaseRef();
            }
            dot.SetHidden(!shown);
        }
    }

    /// <summary>00664C60 (thunk 00405385; decompile): his level and what the skill does, in lines of 40 letters (00B0804C); with a dot under the mouse what that level brings.</summary>
    private void SetSkillTooltip()
    {
        EnbHeapString text = default;
        text.Construct();
        if (Dot88 != -1) EnbSkillNames.Append(ref text, EnbSkillNames.GetLevelText(Skill6C, (uint)(Dot88 + 1)));
        else
        {
            if (Level104 < 1) EnbSkillNames.Append(ref text, "Unavailable "u8); // 00B8CE7C
            else
            {
                Span<byte> room = stackalloc byte[0x20];
                EnbSkillNames.Append(ref text, EnbSkillNames.Numbered(room, "Level "u8, Level104)); // 00B8CE90
                EnbSkillNames.Append(ref text, " "u8);
            }
            EnbSkillNames.Append(ref text, Abilities110 != 0 ? "Activated Skill\n\n"u8 : "Passive Skill\n\n"u8); // 00B8CEB0, 00B8CEA0
            var wrap = new EnbTextWrap();
            wrap.Wrap(EnbSkillNames.GetDescription(Skill6C), 40f, 0);
            for (int i = 0; i < wrap.LineCount; i++)
            {
                text.Append(wrap.Line(i));
                EnbSkillNames.Append(ref text, "\n"u8);
            }
            EnbSkillNames.Append(ref text, "\nClick for description"u8); // 00B8CE60
            wrap.Destruct();
        }
        SetTooltip(TextOf(text.CStr()));
        text.Destruct();
    }
}
