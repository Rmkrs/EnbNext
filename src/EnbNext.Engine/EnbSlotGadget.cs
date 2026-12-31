using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What draws the contents of a slot (slot_data_render.cpp, from 006A7420), as the slot's gadget uses it. Counted.</summary>
public interface IEnbSlotRender : IEnbRefCounted
{
    /// <summary>+8: the list the slot is one of.</summary>
    IEnbSlotData? Data08 { get; }
    /// <summary>+0xC: the object the slot is on.</summary>
    EnbRenderObjClass? Object0C { get; }
    /// <summary>+0x20: which slot of the list; -1 none.</summary>
    int Slot20 { get; }
    /// <summary>vt+0x28(text): the key of the tooltip in the section GD_SLOT_DATA of tooltip.ini, and the text it is about; null: no other tooltip. The key is a C text that lasts.</summary>
    unsafe byte* GetTooltip(ref EnbHeapString text);
    /// <summary>vt+0x2C(anew): once a frame.</summary>
    void Step(bool anew);
    /// <summary>vt+0x38(colour): another colour for the contents; false: the colour is as it was.</summary>
    bool GetColour(ref Vector3 colour);
    /// <summary>vt+0x3C: the slot was pressed.</summary>
    void OnPress();
    /// <summary>vt+0x40(slot): another slot of the list; -1 none.</summary>
    void SetSlot(int slot);
    /// <summary>vt+0x30(value) (RET 4): 6 for one that is dragged (006851B0).</summary>
    void Slot30(uint value);
    /// <summary>006A8EC0 (thunk 0040381E): what it has at +0x10 out of its scene and let go: in the shortcut bar and with the mouse there is none.</summary>
    void DropObject10();
    /// <summary>006A8B60(scene) (thunk 00412189, RET 4): what is in the slot (+0x18) into that scene.</summary>
    void AddToScene(IEnbSceneClass scene);
    /// <summary>006A8C40 (thunk 0040B839): out of it again.</summary>
    void RemoveFromScene();
    /// <summary>006A8CC0(place) (thunk 004140AB, RET 4).</summary>
    void SetPosition(Vector3 place);
}

/// <summary>What hears of a slot (a window of slots, ui_slot_data.cpp and ui_inv.cpp, its vt+0x98; <see cref="EnbSlotWindow"/>).</summary>
public interface IEnbSlotListener
{
    /// <summary>vt+0x98(gadget, event, events) (RET 0xC).</summary>
    void OnSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events);
}

/// <summary>The shortcut bar as the gadget of one of its contents uses it (ui_scut.cpp, <see cref="EnbShortcutBar"/>).</summary>
public interface IEnbShortcutOwner
{
    /// <summary>00611E20(gadget) (thunk 0040D9B3, RET 4): it goes; the bar calls its <see cref="EnbRenderObjectGadget.ClearShortcutOwner"/>.</summary>
    void RemoveGadget(EnbRenderObjectGadget gadget);
}

/// <summary>A slot with an item, a skill or nothing in it (0x6C bytes, vtable 00AFB0CC, 44 slots; gd_slot_data.cpp 00670650..00670DE0): a press goes to its window, what is in it to its render.
/// The windows of slots make theirs when they open (0062EF80). Managed. Type: +0x6C.</summary>
public unsafe class EnbSlotGadget : EnbWindowPartGadget
{
    /// <summary>00B8D684: gd_slot_data.cpp.</summary>
    private protected const uint File = 0x00B8D684;
    private protected const uint NoRender = 0x00B8D668;

    /// <summary>+0x60: its window, not counted.</summary>
    public IEnbSlotListener? Listener60;
    /// <summary>+0x64: what draws it, counted.</summary>
    public IEnbSlotRender? Render64;
    /// <summary>+0x68: the window hears of its events.</summary>
    public bool Tells68 = true;

    /// <summary>00670650(window, render) (thunk 0040A88A, RET 8; raw): the events 0xE55 on the render's object. No window is asserted ("SlotIFace" 00B8D678, line 0x45), no render reported ("!SlotRender"
    /// 00B8D668, line 0x46; retail has read its object by then).</summary>
    public EnbSlotGadget(IEnbSlotListener? listener, IEnbSlotRender? render) : base(render?.Object0C, 0xE55)
    {
        Listener60 = listener;
        Render64 = render;
        if (listener is null) EnbRetailReport.ReportAssertionFailure(0x00B8D678, File, 0x45);
        if (render is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x46);
            return;
        }
        render.AddRef();
        SetSlotTooltip(false);
        Flags2C &= 0xFFFFFFBF;
    }

    /// <summary>vt+0 00670780 -&gt; 006707B0 (raw): no slot any more, the render released.</summary>
    protected override void Destruct()
    {
        SetSlotHere(-1);
        Render64?.ReleaseRef();
        Render64 = null;
        Listener60 = null;
        base.Destruct();
    }

    // "Unused Slot" (00B8D658) or "Empty Slot" (00B8D6B8) in the text of NORMAL_SLOT.
    private void SetSlotTooltip(bool used) => SetLocalizedTooltip("GD_SLOT_DATA\0"u8, "NORMAL_SLOT\0"u8, used ? s_empty : s_unused);

    private static readonly byte[] s_unused = "Unused Slot\0"u8.ToArray(), s_empty = "Empty Slot\0"u8.ToArray();

    /// <summary>vt+0x10 00670740: this is one (1; retail's answer is the gadget).</summary>
    public override int Slot10() => 1;

    /// <summary>vt+0x20 00670990 (RET 4; raw): the tooltip of what is in it. No render: reported (line 0x8A).</summary>
    public override void Slot20(uint value)
    {
        if (Render64 is null) EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x8A);
        else SetContentsTooltip(this);
    }

    private protected void SetContentsTooltip(EnbGadget gadget)
    {
        EnbHeapString text = default;
        text.Construct();
        byte* key = Render64!.GetTooltip(ref text);
        if (key != null) gadget.SetLocalizedTooltip("GD_SLOT_DATA\0"u8, TextOf(key), new EnbTooltipArgument(text.CStr()));
        text.Destruct();
    }

    /// <summary>vt+0x2C 00670B20(event, x, y, events) (RET 0x10; raw): a press darkens it and holds the mouse, and its render hears of it; a release undoes that; the listener hears of each, and of
    /// the button that is held. Then the window (none: reported, "!SlotIFace" 00B8A73C, line 0xE1), unless <see cref="Tells68"/> is off.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!IsEnabled()) return false;
        bool took = false;
        if ((events & 0x11) != 0)
        {
            Dim();
            base.OnEvent(ref e, x, y, events);
            Capture();
            took = true;
            Render64?.OnPress();
        }
        if ((events & 4) != 0 && StickyLeft == this || (events & 0x40) != 0 && StickyRight == this)
        {
            Undim();
            base.OnEvent(ref e, x, y, events);
            ReleaseCapture();
            took = true;
        }
        if ((events & 2) != 0 && StickyLeft == this || (events & 0x20) != 0 && StickyRight == this) base.OnEvent(ref e, x, y, events);
        else if (!took) return false;
        if (!Tells68) return true;
        if (Listener60 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8A73C, File, 0xE1);
        else Listener60.OnSlotEvent(this, ref e, events);
        return true;
    }

    /// <summary>vt+0x40 00670AB0(on) (RET 4).</summary>
    public override void SetEnabled(bool on)
    {
        if (on) Undim();
        else Dim();
        base.SetEnabled(on);
    }

    /// <summary>vt+0x90 00670D20 (RET 4): never: asserted ("false" 00B6F5E0, line 0x109).</summary>
    public override void SetTexture(EnbTextureClass? texture) => EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x109);

    /// <summary>vt+0x9C 00670D50(out) (RET 4; raw): the contents' own colour, darkened as every other.</summary>
    public override Vector3 GetDimColour()
    {
        var colour = base.GetDimColour();
        return Render64 is not null && Render64.GetColour(ref colour) ? new Vector3(colour.X * 0.35f, colour.Y * 0.35f, colour.Z * 0.35f) : colour;
    }

    /// <summary>vt+0xA0 00670DE0(out) (RET 4; raw).</summary>
    public override Vector3 GetPlainColour()
    {
        var colour = base.GetPlainColour();
        Render64?.GetColour(ref colour);
        return colour;
    }

    /// <summary>vt+0xA4 00670760: this as the one in the shortcut bar; none here.</summary>
    public virtual EnbShortcutSlotGadget? AsShortcutSlot() => null;

    /// <summary>vt+0xA8 00670CB0(anew) (RET 4): once a frame; no render: reported (line 0xEF).</summary>
    public virtual void Step(bool anew)
    {
        if (Render64 is null) EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0xEF);
        else Render64.Step(anew);
    }

    /// <summary>vt+0xAC 00670890(slot) (RET 4; raw): another slot of the list, -1 none; no render: reported (line 0x62).</summary>
    public virtual void SetSlot(int slot) => SetSlotHere(slot);

    private void SetSlotHere(int slot)
    {
        if (Render64 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x62);
            return;
        }
        Render64.SetSlot(slot);
        SetSlotTooltip(slot != -1);
    }

    /// <summary>SlotRender_GetSlotIndex 00670910: which slot; no render: reported (line 0x6E), -1.</summary>
    public int GetSlot()
    {
        if (Render64 is not null) return Render64.Slot20;
        EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x6E);
        return -1;
    }

    /// <summary>00670950: its list; no render: reported (line 0x80), none.</summary>
    public IEnbSlotData? GetData()
    {
        if (Render64 is not null) return Render64.Data08;
        EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x80);
        return null;
    }

    // 00670C90(on) (RET 4) writes Tells68.
}

/// <summary>A slot that lies in the shortcut bar (0x70 bytes, vtable 00AFB1A4, 44 slots; gd_slot_data.cpp 00670E30..00671150): a place of the bar shows it (<see cref="EnbShortcutGadget"/>).
/// Made and freed when the player puts something into the bar or takes it out (00631000 and 00631270), and with the bar. Type: base +0x6C, +0x70.</summary>
public sealed class EnbShortcutSlotGadget : EnbSlotGadget
{
    /// <summary>+0x6C: the bar that has it, not counted.</summary>
    public IEnbShortcutOwner? Owner6C;

    /// <summary>00670E30(window, render, layer) (RET 0xC; raw); no render: reported (line 0x129) once more.</summary>
    public EnbShortcutSlotGadget(IEnbSlotListener? listener, IEnbSlotRender? render, in EnbRenderLayer layer) : base(listener, render)
    {
        SetView(in layer);
        if (Render64 is null) EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x129);
        else Render64.DropObject10();
    }

    /// <summary>vt+4 00671050: out of the bar, which has to forget it (else asserted: "!ShortcutOwner" 00B8D6C8, line 0x138).</summary>
    public override void OnDestroy()
    {
        if (Owner6C is null) return;
        Owner6C.RemoveGadget(this);
        if (Owner6C is not null) EnbRetailReport.ReportAssertionFailure(0x00B8D6C8, File, 0x138);
    }

    /// <summary>vt+0x7C 00671090(bar) (RET 4; raw): in a bar already is asserted (line 0x144).</summary>
    public override void SetShortcutOwner(IEnbShortcutOwner? owner)
    {
        if (Owner6C is not null) EnbRetailReport.ReportAssertionFailure(0x00B8D6C8, File, 0x144);
        Owner6C = owner;
        base.Step(true);
    }

    /// <summary>vt+0x80 00671110(bar) (RET 4): in none is asserted ("ShortcutOwner" 00B8D6DC, line 0x153).</summary>
    public override void ClearShortcutOwner(IEnbShortcutOwner? owner)
    {
        if (Owner6C is null) EnbRetailReport.ReportAssertionFailure(0x00B8D6DC, File, 0x153);
        Owner6C = null;
    }

    /// <summary>vt+0x84 00671150(place) (RET 4; raw): once a frame; while the place's tooltip is shown (0x100) it is this one's. No place ("!scut_gadg" 00B88EF4, line 0x15F) and no render (line
    /// 0x160) are reported.</summary>
    public override void StepShortcut(EnbShortcutGadget? shortcut)
    {
        if (shortcut is null) EnbRetailReport.ReportFailIfTriggered(0x00B88EF4, File, 0x15F);
        else if (Render64 is null) EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x160);
        else
        {
            Step(false);
            if ((shortcut.Flags2C >> 8 & 1) != 0) SetContentsTooltip(shortcut);
        }
    }

    /// <summary>vt+0x88 00670F20.</summary>
    public override bool Slot88() => Owner6C is not null;

    /// <summary>vt+0xA4 00670F00.</summary>
    public override EnbShortcutSlotGadget AsShortcutSlot() => this;
}
