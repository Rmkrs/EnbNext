using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A window whose slots are the player's skills (0xBC bytes, vtable 00AF7DBC; ui_skills.cpp, 0062D1F0..0062DC80): the base of the page of the skills (ui_attrb_skills.cpp, 00549640). Its shortcuts are saved as "Skills". A skill
/// is dragged into the shortcut bar with the ability its slot stands for; in the bar a press uses it.</summary>
public class EnbSkillWindow : EnbSlotWindow
{
    /// <summary>00B8A428: ui_skills.cpp.</summary>
    private const uint File = 0x00B8A428;
    private const int Released = 0x1000;

    /// <summary>0062D1F0(client) (RET 4): a slot with nothing in it is not hidden. <paramref name="size"/>: retail's size of the derived class.</summary>
    public EnbSkillWindow(IEnbInterfaceClient? client, uint size = 0xBC) : base(client, size) => FlagsB8 = (byte)(FlagsB8 & ~HidesEmpty);

    /// <summary>0062D710.</summary>
    public EnbSkillData Skills => (EnbSkillData)Data98!;
    private EnbSkillInfoWindow? Info => Info9C as EnbSkillInfoWindow;

    /// <summary>vt+0x88 0062D270.</summary>
    protected override EnbSlotDataBase MakeData88() => new EnbSkillData(Client40);
    /// <summary>vt+0x94 005497A0.</summary>
    public override bool HasSkills94 => true;
    /// <summary>vt+0xA8 005497C0.</summary>
    protected override ReadOnlySpan<byte> ShortcutSectionA8 => "Skills"u8;

    /// <summary>vt+0x54 0062D330: with its shortcuts.</summary>
    public override void Load()
    {
        base.Load();
        MakeShortcuts();
    }

    /// <summary>vt+0xA4 0062D590(text, slot, place) (RET 0xC): the name of the skill, "Unknown Skill" for one without.</summary>
    protected override unsafe void GetSlotName(ref EnbHeapString text, int slot, int place)
    {
        byte* name = EnbSkillNames.GetName(slot);
        if (name != null) text.Assign(name);
        else fixed (byte* unknown = "Unknown Skill\0"u8) text.Assign(unknown);
    }

    /// <summary>vt+0xAC 0062D6A0(object, slot) (RET 8): the slot stands in this window; one that draws no skill is asserted ("render" 00B8A46C, line 0xA8).</summary>
    public override EnbSlotGadget? AddSlot(EnbRenderObjClass? robj, int? slot)
    {
        var gadget = base.AddSlot(robj, slot);
        if (gadget?.Render64 is EnbSkillRender render) render.Place38 = EnbSkillRender.InSkillList;
        else EnbRetailReport.ReportAssertionFailure(0x00B8A46C, File, 0xA8);
        return gadget;
    }

    /// <summary>vt+0x9C 0062DC00(skill, by the player) (RET 8; decompile): the player's level is enough for an ability that is used.</summary>
    public override bool CanHaveShortcut9C(int slot, bool byPlayer)
    {
        var abilities = EnbSkillAbilities.OfSkill(slot);
        if (abilities.ActivatedCount10 == 0) return false;
        uint level = (uint)Skills.Skills50.GetLevel(slot);
        foreach (var ability in abilities.Abilities)
            if (ability.IsActivated1C && ability.MinLevel18 <= level) return true;
        return false;
    }

    /// <summary>vt+0xA0 0062D540(gadget) (RET 4): a slot of the shortcut bar whose abilities are not open yet. No window for it is reported ("!skill_info" 00B8A45C, line 0x94).</summary>
    protected override bool CanExamineA0(EnbSlotGadget gadget)
    {
        if (Info is { } info) return info.SetSlot(gadget);
        EnbRetailReport.ReportFailIfTriggered(0x00B8A45C, File, 0x94);
        return false;
    }

    /// <summary>vt+0x98 0062D360(gadget, event, events) (RET 0xC; raw): a press has a sound. The abilities that are open close: with the button let go on their own slot, with any other slot. The right button opens them (<see cref="EnbSlotWindow.HandleSlotEvent"/>). In
    /// the shortcut bar (0x1000) the ability is used when the button is let go. Else a press takes the skill, with its ability, and letting it go says where to. True on every way out (0062D4D0). (No render for what is dragged is reported, lines 0xE0 and 0xE3: there always is one.)</summary>
    protected override bool HandleSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events)
    {
        bool released = (e.Flags & Released) != 0, right = (events & 0xF0) != 0;
        if (!released) EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav"u8);
        if (Info is { SlotB0: { } open } info)
        {
            if (open != gadget) info.Close();
            else
            {
                if (released) info.Close();
                if (right) return true;
            }
        }
        if (base.HandleSlotEvent(gadget, ref e, events) || right) return true;
        if ((events & 0x1000) != 0)
        {
            if (released) Use(gadget.AsShortcutSlot());
            return true;
        }
        if (released)
        {
            LetGo(gadget);
            return true;
        }
        if (View48!.GetMouse()?.Drag2C is not null) return true;
        var drag = DragA0!;
        drag.Begin(gadget.GetSlot(), 1, false);
        if (drag.Render18 is EnbSkillRender render) render.SetSlotOf(gadget.Render64);
        else EnbRetailReport.ReportFailIfTriggered(drag.Render18 is null ? 0x00B8A41Cu : 0x00B8A410, File, drag.Render18 is null ? 0xE0 : 0xE3);
        return true;
    }

    /// <summary>ActivateSelectedSkill 0062D730(gadget of the bar) (RET 4; decompile): the server hears of the ability; not while the player's ship is out of order, which he is told, unless it can be used then.</summary>
    private unsafe void Use(EnbShortcutSlotGadget? gadget)
    {
        if (gadget is null || gadget.GetSlot() == -1) return;
        if (gadget.Render64 is not EnbSkillRender render)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A47C, File, 0xC1);
            return;
        }
        if (render.GetSkills() is not { } skills)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A474, File, 0xC3);
            return;
        }
        int ability = render.Ability34;
        if (ability == -1) return;
        var client = Client40!.GetSClient()!;
        if (!skills.AbilitiesB0.CanBeUsedWhileIncapacitated(ability) && client.IsPlayerIncapacitated())
        {
            fixed (byte* text = "Cannot perform action while incapacitated.\0"u8) client.AddChatMessage(0x11, text, false);
            return;
        }
        client.SendAbility(ability);
    }

    /// <summary>0062DA30(gadget) (RET 4; raw): what was taken is let go. It did not move: used, when it lies in the bar. Over a place of the bar: a shortcut for its ability. Another slot than the one that was taken is reported (line 0xF2).</summary>
    private void LetGo(EnbSlotGadget gadget)
    {
        var drag = DragA0!;
        if (View48!.GetMouse()?.Drag2C != drag) return;
        int slot = gadget.GetSlot();
        if (slot != drag.GetSlot())
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A49C, File, 0xF2);
            return;
        }
        if (!drag.Drop())
        {
            Use(gadget.AsShortcutSlot());
            return;
        }
        drag.Cancel();
        if (slot == -1 || Shortcuts84 is not { } shortcuts) return;
        if (EnbGadget.FindUnderMouse(Client40!.GetSClient()!.Gadgets1278, true, false)?.AsShortcut() is { } place && gadget.Render64 is EnbSkillRender render) shortcuts.AddAndSave(slot, place, render);
    }
}
