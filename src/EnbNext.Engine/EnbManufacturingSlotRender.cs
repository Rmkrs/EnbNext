using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What draws an item in a slot of the manufacturing window (inv_manu_render.cpp; 0x30 bytes, vtable 00AFCAF0, constructor 0068B370): the icon, half as bright when there is none of it, and the level in Roman numbers. Managed as
/// its base. Type: +0x30.</summary>
public sealed unsafe class EnbManufacturingSlotRender : EnbSlotRenderBase
{
    /// <summary>00B900CC: inv_manu_render.cpp.</summary>
    private new const uint File = 0x00B900CC;

    /// <summary>+0x2C: the level ("INVENTORY_LEVEL"), counted.</summary>
    public EnbInterfaceTextElementRenderObj? Level2C = new("INVENTORY_LEVEL\0"u8, null, null);

    /// <summary>0068B540 (decompile).</summary>
    protected override void Destruct()
    {
        if (Level2C is not null)
        {
            Level2C.RemoveFromScene();
            Level2C.ReleaseRef();
            Level2C = null;
        }
        base.Destruct();
    }

    // The list as one of items: none is reported (line 0x9D), one of skills asserted (0xA0). Not as in retail: nothing is done then, where retail reads through the null.
    private EnbInventoryData? GetItems()
    {
        if (Data08 is null) EnbRetailReport.ReportFailIfTriggered(0x00B900C8, File, 0x9D);
        else if (Data08 is EnbInventoryData items) return items;
        else EnbRetailReport.ReportAssertionFailure(0x00B900C4, File, 0xA0);
        return null;
    }

    /// <summary>vt+0x2C 0068B5E0(anew) (RET 4; raw): the level when something of the item came with the last update; in every frame bright with some of it and at half without.</summary>
    public override void Step(bool anew)
    {
        int slot = Slot20;
        if (slot == -1)
        {
            if (anew) Detach(Level2C);
            base.Step(anew);
            return;
        }
        if (GetItems() is not { } data) return;
        ref var items = ref data.Items54;
        var item = items.FindItem(slot, false);
        anew |= items.State80 == EnbPeekState.New;
        if (item is null)
        {
            if (anew) Detach(Level2C);
        }
        else
        {
            int count = items.GetStackCount(slot);
            anew |= items.State80 == EnbPeekState.New;
            ref var ammo = ref data.AmmoD8;
            var loaded = ammo.FindItem(slot, false);
            anew |= ammo.State80 == EnbPeekState.New;
            if (loaded is not null)
            {
                count = ammo.GetStackCount(slot);
                anew |= ammo.State80 == EnbPeekState.New;
            }
            if (anew)
            {
                if (item.TechLevel48 < 1) Detach(Level2C);
                else
                {
                    Level2C!.SetTextWidgetText(EnbInventoryRender.ToRoman(item.TechLevel48), 0);
                    Attach(Level2C);
                }
            }
            if (Mesh0C is not null)
            {
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Mesh0C, false);
                float bright = count == 0 ? 0.5f : 1f;
                EnbEffectMaterials.SetEmissiveRecursive(Mesh0C, bright, bright, bright);
            }
        }
        base.Step(anew);
    }

    /// <summary>vt+0x34 0068B860 (decompile): the icon of the ammunition, or without any that of the item.</summary>
    protected override EnbTextureClass? GetIcon() => Slot20 == -1 || GetItems() is not { } data ? null : EnbInventoryRender.IconOf(data, Slot20);

    /// <summary>vt+0x28 0068B980(text) (RET 4; decompile): the name of the item and its quality (not with the structure -1); "Empty Slot".</summary>
    public override byte* GetTooltip(ref EnbHeapString text)
    {
        base.GetTooltip(ref text);
        return GetItems() is { } data ? Describe(data, Slot20, ref text) : null;
    }

    /// <summary>The same for a slot of a list, for Next's own windows, which have no gadgets.</summary>
    internal static byte* Describe(EnbInventoryData data, int slot, ref EnbHeapString text)
    {
        ref var items = ref data.Items54;
        if (items.FindItem(slot, false) is not { } item) EnbInventoryRender.Append(ref text, "Empty Slot\n"u8);
        else
        {
            text.Append(in item.Name14);
            EnbInventoryRender.Append(ref text, "\n"u8);
            float structure = items.GetStructure(slot), quality = items.GetQuality(slot);
            if (structure != -1f) EnbInventoryRender.AppendPercent(ref text, "Quality %0.0f%%\n"u8, quality);
        }
        return EnbInventoryRender.s_normalSlot;
    }

    /// <summary>vt+0x30 0068BD60(level) (RET 4; raw).</summary>
    public override void Slot30(uint value)
    {
        base.Slot30(value);
        EnbRenderObjFunctions.SetSortLevel(Level2C, value == 0 ? 0 : (int)value - 1, false);
    }
}
