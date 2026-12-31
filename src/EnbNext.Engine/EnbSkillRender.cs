using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What draws a skill in a slot (skill_render.cpp; 0x5C bytes, vtable 00AFD664, constructor 006A5EA0): the picture of the skill in the colour of the ability the slot stands for; over it how far that is being prepared, whether it can be used
/// now, and how far the target is from its range. Managed as its base. Type: +0x5C.</summary>
public sealed unsafe class EnbSkillRender : EnbSlotRenderBase
{
    /// <summary>Where it stands (+0x38): in the shortcut bar, in the bar's open list, or among the abilities of the skills window.</summary>
    public const int InShortcutBar = 0, InOpenShortcut = 1, InSkillList = 2;

    /// <summary>00B91528: skill_render.cpp.</summary>
    private new const uint File = 0x00B91528;
    private const uint NoData = 0x00B900C8, NoSkills = 0x00B91578, NoSkillData = 0x00B9155C, EmptyText = 0x00B9158C;

    /// <summary>+0x2C: it is being prepared ("itemon01"), counted; +0x30: how far ("REACTOR_BAR1" of it).</summary>
    public EnbRenderObjClass? Powerup2C;
    public EnbGaugeGadget? Progress30;
    /// <summary>+0x34: the ability, -1 none.</summary>
    public int Ability34 = -1;
    /// <summary>+0x38</summary>
    public int Place38;
    /// <summary>+0x3C: it cannot be used now ("item_dark"); +0x40: not on this target ("item_noskill"); +0x44: not ready yet ("item_timer"). All counted.</summary>
    public EnbRenderObjClass? Dark3C, Wrong40, Timer44;
    /// <summary>+0x48: the ring that shows the range.</summary>
    public EnbShortcutRangeGauge? Gauge48;
    /// <summary>+0x4C: how far the target is, -1 without one; +0x50: the range.</summary>
    public float Distance4C = -1f, Range50;
    /// <summary>+0x54 / +0x58: why it cannot be used, and that it is ready, as they were shown last.</summary>
    public uint Validity54;
    public bool Ready58;

    /// <summary>006A5EA0 (raw).</summary>
    public EnbSkillRender()
    {
        Powerup2C = EnbW3DAssetManager.Instance!.CreateRenderObj("itemon01");
        Progress30 = new EnbGaugeGadget(Powerup2C, "REACTOR_BAR1");
    }

    private static void Drop(ref EnbRenderObjClass? robj)
    {
        if (robj is null) return;
        robj.RemoveFromScene();
        robj.ReleaseRef();
        robj = null;
    }

    /// <summary>006A6070 (decompile).</summary>
    protected override void Destruct()
    {
        Drop(ref Powerup2C);
        if (Progress30 is not null) EnbGadget.Destroy(Progress30);
        Progress30 = null;
        Drop(ref Dark3C);
        Drop(ref Wrong40);
        Drop(ref Timer44);
        Gauge48?.Destroy();
        Gauge48 = null;
        base.Destruct();
    }

    private static void Make(ref EnbRenderObjClass? robj, string name, uint text, int line)
    {
        var made = EnbW3DAssetManager.Instance!.CreateRenderObj(name);
        robj?.ReleaseRef();
        robj = made;
        if (made is null) EnbRetailReport.ReportAssertionFailure(text, File, line);
    }

    /// <summary>vt+8 006A6250(list, mesh) (RET 8; decompile): after the base's the three pictures, each asserted when there is none (lines 0x72 to 0x74), and the ring of the range.</summary>
    public override bool Init(IEnbSlotData? data, EnbRenderObjClass? mesh)
    {
        if (!base.Init(data, mesh)) return false;
        Make(ref Dark3C, "item_dark", 0x00B9038C, 0x72);
        Make(ref Wrong40, "item_noskill", 0x00B91508, 0x73);
        Make(ref Timer44, "item_timer", 0x00B90364, 0x74);
        if (Mesh0C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76B50, File, 0x77);
            return false;
        }
        Gauge48?.Destroy();
        Gauge48 = null;
        Gauge48 = new EnbShortcutRangeGauge(Mesh0C);
        return true;
    }

    /// <summary>SkillRender_GetSkillData 006A7310 and in many places: the list as one of skills. None is reported (line 0x1AD), one of items asserted (0x1B0).</summary>
    public EnbSkillData? GetSkills()
    {
        if (Data08 is null) EnbRetailReport.ReportFailIfTriggered(NoData, File, 0x1AD);
        else if (Data08 is EnbSkillData skills) return skills;
        else EnbRetailReport.ReportAssertionFailure(NoSkills, File, 0x1B0);
        return null;
    }

    /// <summary>vt+0x2C SkillRender_RefreshActivationIndicators 006A6550(anew) (RET 4; raw), once a frame. Anew also when something of the skill came with the last update. In the bar and its open list: the preparing of its ability, the ring of the range,
    /// and the three pictures when one of them has changed; among the abilities of the skills window none of them. Reported: no list of skills (line 0x8E, 0xDD), no client (0xCC); asserted: it stands nowhere (0xC5).</summary>
    public override void Step(bool anew)
    {
        if (GetSkills() is not { } data)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9156C, File, 0x8E);
            return;
        }
        int skill = Slot20;
        if (skill != -1 && data.Skills50.IsNew(skill)) anew = true;
        base.Step(anew);
        bool isLive = Place38 is InShortcutBar or InOpenShortcut;
        if (isLive) ShowPowerup(data);
        Distance4C = -1f;
        if (!isLive)
        {
            if (!anew) return;
            Detach(Dark3C);
            Detach(Wrong40);
            Detach(Timer44);
            if (Place38 != InSkillList) EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0xC5);
            return;
        }
        if (data.Client20 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0xCC);
            return;
        }
        if (client.GetCurrentTarget00744FE0() is { } target && client.GetPlayerObject() is { } player) Distance4C = EnbClientDistance.BetweenSurfaces(target, player);
        ref var abilities = ref data.AbilitiesB0;
        uint validity = abilities.GetValidity(Ability34), targets = abilities.GetTargets(Ability34);
        Range50 = abilities.GetRange(Ability34);
        Gauge48?.Update(Distance4C, Range50, (validity & 0x3F8) == 0 && (targets & 0x34) != 0 ? 2 : 0, true);
        bool ready = unchecked(data.Skills50.GetLastActivation(skill) + data.Skills50.GetRecycleTime(skill)) <= client.FrameTime10BC;
        if (!anew && validity == Validity54 && Ready58 == ready) return;
        Show((validity & 0x170) != 0, Wrong40);
        Show(validity != 0 || !ready, Dark3C);
        Show(!ready, Timer44);
        Validity54 = validity;
        Ready58 = ready;
    }

    // 006A65E3..006A666E (raw): the picture hangs beside the mesh, one below it, only while the ability of the slot is being prepared.
    private void ShowPowerup(EnbSkillData data)
    {
        if (data.GetPowerupAbility() != Ability34 || Ability34 == -1)
        {
            if (Powerup2C?.GetContainer() is not null) Powerup2C.RemoveFromScene();
            return;
        }
        if (Powerup2C is null) return;
        if (Powerup2C.GetContainer() is null && Container18 is not null && Mesh0C is not null)
        {
            Container18.AddSubObject(Powerup2C);
            EnbRenderObjFunctions.SetSortLevel(Powerup2C, Mesh0C.GetStaticSortLevel() - 1, false);
        }
        Progress30!.SetValue(data.GetPowerupProgress());
    }

    private void Show(bool on, EnbRenderObjClass? robj)
    {
        if (on) Attach(robj);
        else Detach(robj);
    }

    /// <summary>vt+0xC 006A6A80(text) (RET 4; decompile): the slot, the name of the skill and that of the ability, "&lt;12/&gt;&lt;Cloak/&gt;&lt;Combat Cloak/&gt;".</summary>
    public override void Save(ref EnbHeapString text)
    {
        base.Save(ref text);
        AppendElement(EnbSkillNames.GetName(Slot20), ref text);
        AppendElement(EnbSkillAbilities.Get(Ability34).Name00.CStr(), ref text);
    }

    /// <summary>vt+0x10 006A6C00(text) (RET 4; decompile): the skill and the ability of those names; where the text goes on. Reported, and null: no text (line 0x11A), no name of a skill (0x121), or of one that is none (0x124), no name of an ability (0x12C).
    /// One of an ability that is none leaves it to <see cref="SetSlot"/>.</summary>
    public override byte* Load(byte* text)
    {
        text = base.Load(text);
        if (text == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B915A0, File, 0x11A);
            return null;
        }
        EnbHeapString name = default;
        name.Construct();
        text = ReadElement(text, ref name);
        int skill = -1;
        if (name.Length == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(EmptyText, File, 0x121);
            text = null;
        }
        else if ((skill = EnbSkillNames.Find(name.CStr())) < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91580, File, 0x124);
            text = null;
        }
        else
        {
            text = ReadElement(text, ref name);
            if (name.Length == 0)
            {
                EnbRetailReport.ReportFailIfTriggered(EmptyText, File, 0x12C);
                text = null;
            }
            else
            {
                Ability34 = EnbSkillAbilities.Find(name.Span);
                SetSlot(skill);
            }
        }
        name.Destruct();
        return text;
    }

    /// <summary>vt+0x34 006A6EA0.</summary>
    protected override EnbTextureClass? GetIcon() => EnbSkillNames.GetIcon(Slot20);

    /// <summary>vt+0x38 006A6EC0(colour) (RET 4; decompile): the colour of the ability; dark when the player's level is too low for it, or without one.</summary>
    public override bool GetColour(ref Vector3 colour)
    {
        int level = GetSkills() is { } data ? data.Skills50.GetLevel(Slot20) : 0;
        colour = new Vector3(0.2f);
        if (Ability34 >= 0 && EnbSkillAbilities.Get(Ability34) is var ability && ability.MinLevel18 <= (uint)level) colour = ability.Colour20;
        return true;
    }

    /// <summary>vt+0x44 006A6F90(other) (RET 4): with its ability. None is reported (line 0x150), one that draws no skill too (0x153).</summary>
    public override void SetSlotOf(IEnbSlotRender? other)
    {
        if (other is null) EnbRetailReport.ReportFailIfTriggered(0x00B8A41C, File, 0x150);
        else if (other is not EnbSkillRender render) EnbRetailReport.ReportFailIfTriggered(0x00B8A47C, File, 0x153);
        else
        {
            Ability34 = render.Ability34;
            base.SetSlotOf(other);
        }
    }

    /// <summary>vt+0x40 SkillRender_SetSkillFamilyAndResolveAbility 006A7020(skill) (RET 4; decompile): without an ability yet, the last one the player's level is enough for. Reported, and left as it is: a skill that has none that are used (line 0x163), no
    /// list of skills (0x167).</summary>
    public override void SetSlot(int slot)
    {
        if (slot == -1) Ability34 = -1;
        else if (Ability34 == -1)
        {
            var list = EnbSkillAbilities.OfSkill(slot);
            if (list.ActivatedCount10 == 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B915A8, File, 0x163);
                return;
            }
            if (GetSkills() is not { } data)
            {
                EnbRetailReport.ReportFailIfTriggered(NoSkillData, File, 0x167);
                return;
            }
            uint level = (uint)data.Skills50.GetLevel(slot);
            foreach (var ability in list.Abilities) if (ability.IsActivated1C && ability.MinLevel18 <= level) Ability34 = ability.Id10;
        }
        base.SetSlot(slot);
    }

    /// <summary>006A72E0(ability, show) (RET 8).</summary>
    public void SetAbility(int ability, bool show)
    {
        Ability34 = ability;
        if (show) Step(true);
    }

    private static readonly byte* s_shortcut = EnbInternedText.Intern("LOC_SHORTCUT"u8), s_open = EnbInternedText.Intern("LOC_SHORTCUT_OPEN"u8), s_list = EnbInternedText.Intern("LOC_SKILL_LIST"u8),
        s_notYet = EnbInternedText.Intern("LOC_SKILL_LIST_NA"u8);

    /// <summary>vt+0x28 006A7150(text) (RET 4; decompile): what the ability is and does; which of the tooltips it goes into says where it stands. In the open list there is no text. No such place is asserted (line 0x196).</summary>
    public override byte* GetTooltip(ref EnbHeapString text)
    {
        base.GetTooltip(ref text);
        if (Place38 == InOpenShortcut) return s_open;
        var ability = EnbSkillAbilities.Get(Ability34);
        uint level = GetSkills() is { } data ? (uint)data.Skills50.GetLevel(Slot20) : 0;
        bool notYet = level < ability.MinLevel18;
        EnbSkillAbilities.Describe(ref text, ability.Id10, notYet, level);
        if (Place38 == InShortcutBar) return s_shortcut;
        if (Place38 != InSkillList) EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x196);
        else if (!notYet) return s_list;
        return s_notYet;
    }

    /// <summary>vt+0x4C 006A72C0: none, so an empty slot has the texture its mesh came with.</summary>
    protected override string? GetEmptyTextureName() => null;
}
