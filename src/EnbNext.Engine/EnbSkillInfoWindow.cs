using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a skill can do, opened beside its slot (0xCC bytes, vtables 00AF7C64 and, at +0x84, 00AF7C34; ui_skill_info.cpp, 0062B930..0062D1A0): a row for each ability the player's level is enough for, and a press on one makes the slot stand
/// for it. It lies on the slot and goes a second after the mouse has left both. The window that examines a slot of <see cref="EnbSkillWindow"/>. Type: base +0xB0, +0xCC.</summary>
public sealed unsafe class EnbSkillInfoWindow : EnbSlotInfoWindow
{
    /// <summary>00B8A3B8: ui_skill_info.cpp.</summary>
    private const uint File = 0x00B8A3B8;
    private const uint NoRender = 0x00B8A3A8;
    private const string Part = "SKILL";

    private static ReadOnlySpan<byte> LayoutFile => "fc_skillinfo.ini\0"u8;

    /// <summary>A row (0x14 bytes in retail): +0 its model, +4 the circle with the picture, +8 the picture in it, all counted; +0xC its texts, by the model; +0x10 the ability.</summary>
    private readonly record struct Row(EnbRenderObjClass Panel00, EnbRenderObjClass Circle04, EnbRenderObjClass? Icon08, int Ability10);

    /// <summary>+0xB0: the slot it is about, not counted.</summary>
    public EnbSlotGadget? SlotB0 { get; private set; }
    /// <summary>+0xB4: what draws it, counted.</summary>
    private EnbSkillRender? _renderB4;
    /// <summary>+0xB8: the skills, not counted: they are the window's, which has this one too.</summary>
    private readonly EnbSkillData? _dataB8;
    /// <summary>+0xBC (its entries +0xC0..+0xC8).</summary>
    private readonly EnbStdVector<Row> _rowsBC = new();

    public int RowCount => _rowsBC.Count;
    public int GetAbility(int row) => _rowsBC[row].Ability10;
    public EnbRenderObjClass GetPanel(int row) => _rowsBC[row].Panel00;
    public EnbRenderObjClass GetCircle(int row) => _rowsBC[row].Circle04;

    /// <summary>0062B930(client, skills) (RET 8).</summary>
    public EnbSkillInfoWindow(IEnbInterfaceClient? client, EnbSkillData? data) : base(client, "SKILL_INFO_MAIN"u8, 0xCC)
    {
        _dataB8 = data;
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        ClosesA9 = false;
    }

    /// <summary>vt+0 0062BA40 -> 0062BA70.</summary>
    protected override void Destruct()
    {
        Close();
        RemoveRows();
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        _rowsBC.Tidy();
        base.Destruct();
    }

    // In line in 0062BA70 and 0062BC40 (its copy 0062CBB0 is dead).
    private void RemoveRows()
    {
        ClearGadgets();
        Clear(true);
        foreach (var row in _rowsBC.AsSpan())
        {
            EnbAttachedTexts.Instance?.Remove(row.Panel00);
            row.Circle04.RemoveFromScene();
            row.Icon08?.ReleaseRef();
            row.Circle04.ReleaseRef();
            row.Panel00.ReleaseRef();
        }
        _rowsBC.Erase(0, _rowsBC.Count);
    }

    /// <summary>vt+0x94 0062BC40 (decompile): the rows anew. No slot (line 0x51) and no skills (0x52) are reported, false.</summary>
    protected override bool Fill()
    {
        RemoveRows();
        if (_renderB4 is not { } render)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x51);
            return false;
        }
        if (_dataB8 is not { } data)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A398, File, 0x52);
            return false;
        }
        uint level = (uint)data.Skills50.GetLevel(render.Slot20);
        int id = 1;
        foreach (var ability in EnbSkillAbilities.OfSkill(render.Slot20).Abilities)
        {
            if (ability.MinLevel18 > level) continue;
            // Retail reads through a null when one of the models is not there; here there is no row.
            if (EnbW3DAssetManager.Instance!.CreateRenderObj("tsi01a_right") is not { } panel) continue;
            if (EnbW3DAssetManager.Instance.CreateRenderObj("tsi01a_circle") is not { } circle)
            {
                panel.ReleaseRef();
                continue;
            }
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(panel, false);
            EnbAttachedTexts.Instance!.Add(panel);
            EnbAttachedTexts.Instance.Peek(panel)!.SetLines("WRAP_SKILL_INFO_NAME_RIGHT\0"u8, new ReadOnlySpan<byte>(ability.Name00.CStr(), EnbGadget.TextOf(ability.Name00.CStr()).Length + 1));
            var element = new EnbDynamicObject(panel, EnbDynamicElement.GrowX | EnbDynamicElement.GrowY);
            Add(element, id - 1);
            element.ReleaseRef();
            var part = panel.GetSubObjectByName(Part);
            var button = new EnbUiButtonGadget(part, 5, 3);
            part?.ReleaseRef();
            button.SetLocalizedTooltip("UI_SKILL_INFO\0"u8, "ABILITY\0"u8);
            AddGadget(button, id++, -1);
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(circle, false);
            var icon = circle.GetSubObjectByName("ICON");
            var colour = Vector3.One;
            var texture = EnbSkillAbilities.GetIcon(ability.Id10, ref colour);
            EnbClientAvatarObject.ReplaceMaterialTexture(icon, texture, 0);
            texture?.ReleaseRef();
            EnbEffectMaterials.SetEmissiveRecursive(icon, colour.X, colour.Y, colour.Z);
            _rowsBC.PushBack(new Row(panel, circle, icon, ability.Id10));
        }
        return true;
    }

    /// <summary>vt+0x58 0062C520 (raw), on its own layer: with its left side on that of the slot and over it; it goes when the mouse has left it. Then each circle on its row, one level before it, and the picture two. Reported: no slot (line 0x9F), one without an
    /// object (0xA4), a row without what the circle lies on (0xBD). As in retail that is the part of the model whose number the bone of "SKILL" in the first row has.</summary>
    public override void Open()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (_renderB4 is not { } render)
            {
                EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x9F);
                return;
            }
            if (render.Object0C is not { } slot)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8A3FC, File, 0xA4);
                return;
            }
            var size = Window88.GetGivenSize();
            ref readonly var box = ref slot.GetBoundingBox();
            CentreOn(new Vector2((float)(size.X * 0.5f + (box.Center.X - box.Extent.X)), (float)(size.Y * 0.5f + box.Extent.Y + box.Center.Y)));
            ClosesA8 = false;
            base.Open();
            int bone = 0;
            foreach (var row in _rowsBC.AsSpan())
            {
                if (bone == 0)
                {
                    if (row.Panel00.GetSubObjectByName(Part) is not { } part) continue; // retail reads through a null
                    bone = row.Panel00.GetSubObjectBoneIndex(part);
                    part.ReleaseRef();
                }
                row.Panel00.AddSubObjectToBone(row.Circle04, bone);
                if (row.Panel00.GetSubObject(bone) is not { } on)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B8A3F0, File, 0xBD);
                    continue;
                }
                int level = on.GetStaticSortLevel();
                on.ReleaseRef();
                EnbRenderObjFunctions.SetSortLevel(row.Circle04, level - 1, false);
                EnbRenderObjFunctions.SetSortLevel(row.Icon08, level - 2, false);
                EnbAttachedTexts.Instance!.Peek(row.Panel00)?.SetSortLevel(level - 1);
            }
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0062C8E0: it is about no slot any more.</summary>
    public override void Close()
    {
        SetSlot(null);
        base.Close();
    }

    /// <summary>vt+0x60 0062C9B0: it stays while the mouse is on the slot (0x4 of its gadget's +0x2C).</summary>
    public override void Step()
    {
        if (SlotB0 is { } slot) ClosesA8 = (slot.Flags2C & 4) == 0;
        base.Step();
    }

    /// <summary>vt+0x68 0062C910(id) (RET 4; decompile): the ability of a row is that of the slot, and it closes. No slot: reported (line 0xD1).</summary>
    public override bool OnAction(int id)
    {
        if (_renderB4 is not { } render)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0xD1);
            return false;
        }
        if ((uint)(id - 1) >= (uint)_rowsBC.Count) return base.OnAction(id);
        render.SetAbility(_rowsBC[id - 1].Ability10, true);
        Close();
        return true;
    }

    /// <summary>0062CA20(gadget) (RET 4; decompile): it is about that slot, or about none; true: it can be opened. One that draws no skill is reported (line 0xF3); one that is about something else already is refused, so are those of the window of the skills itself,
    /// which say where they stand (<see cref="EnbSkillRender.InSkillList"/>).</summary>
    public bool SetSlot(EnbSlotGadget? gadget)
    {
        if (gadget is null)
        {
            if (_renderB4 is { } old)
            {
                old.Place38 = EnbSkillRender.InShortcutBar;
                old.ReleaseRef();
                _renderB4 = null;
                SlotB0 = null;
            }
            return false;
        }
        var render = gadget.Render64 as EnbSkillRender;
        render?.AddRef();
        _renderB4?.ReleaseRef();
        _renderB4 = render;
        if (render is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0xF3);
            return false;
        }
        if (render.Place38 == EnbSkillRender.InShortcutBar)
        {
            SlotB0 = gadget;
            render.Place38 = EnbSkillRender.InOpenShortcut;
            return true;
        }
        render.ReleaseRef();
        _renderB4 = null;
        return false;
    }
}
