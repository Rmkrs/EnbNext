using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>SlotDataEventDataChange (type descriptor 00B8D100, its functor's vtable 00AFA3D8): a list of slots changed; sent on
/// <see cref="EnbSlotSignals.Map"/> with the list as the key. Type: +0x4.</summary>
public struct EnbSlotDataChangeEvent
{
    /// <summary>+0: what changed; the slider looks for 2 only.</summary>
    public int Kind;
}

/// <summary>The signal map of the slot lists.</summary>
public static class EnbSlotSignals
{
    /// <summary>006A7AB0 (thunk 0041413C): 00BE6688 (made on the first call behind 00BE6680, destroyed at the process's exit by 006A7B00).</summary>
    public static readonly EnbSignalMap Map = new();
}

/// <summary>SlotDataClass (gd_slot_data.cpp) as the inventory's slider uses it; its count is at +0x1C.</summary>
public interface IEnbSlotData : IEnbRefCounted
{
    /// <summary>Its key on <see cref="EnbSlotSignals.Map"/>, its address in retail.</summary>
    nuint SignalKey { get; }
    /// <summary>GetSlotKeyCount 006A7990 (thunk 004028DD) of what its vt+0x10 answers: how many slots.</summary>
    int GetSlotCount();
}

/// <summary>The window of slots (ui_slot_data.cpp, <see cref="EnbSlotWindow"/>) as the inventory's slider uses it.</summary>
public interface IEnbSlotWindow
{
    /// <summary>+0x98: its list.</summary>
    IEnbSlotData? SlotData98 { get; }
    /// <summary>ShortcutUi_SetPageByNotch 0062E940(notch, slots of a notch) (thunk 0040DE45): the first slot that is shown.</summary>
    void SetPageByNotch(uint notch, uint size);
}

/// <summary>GadgetInvSlider (0x13C bytes, vtable 00AFA3F4 over the slider's; gd_inv_slider.cpp): the scroll bar of a window of slots, a notch for
/// each row (or column) of them. Type: +0x13C.</summary>
public sealed class EnbInventorySliderGadget : EnbSliderGadget
{
    /// <summary>00B8D080: gd_inv_slider.cpp.</summary>
    private const uint File = 0x00B8D080;

    /// <summary>+0x128: the window, not counted.</summary>
    public IEnbSlotWindow? Window128;
    /// <summary>+0x12C: its list, counted.</summary>
    public IEnbSlotData? SlotData12C;
    /// <summary>+0x130: the slots of a notch, +0x134 the notches that are seen, +0x138 the slots there are.</summary>
    public int SlotsPerNotch130, VisibleNotches134, SlotCount138;

    /// <summary>00669FB0(window, layer) (thunk 0040346D, RET 8): hears of every change of the window's list. No window, or one without a list: reported
    /// ("!Inventory" 00B8D070 and "!SlotData" 00B8A4E8, lines 0x22 and 0x25).</summary>
    public EnbInventorySliderGadget(IEnbSlotWindow? window, in EnbRenderLayer layer) : base(false, in layer) => Take(window);

    /// <summary>The same without a layer (0).</summary>
    public EnbInventorySliderGadget(IEnbSlotWindow? window) : base(false) => Take(window);

    private void Take(IEnbSlotWindow? window)
    {
        Window128 = window;
        if (window is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D070, File, 0x22);
            return;
        }
        SlotData12C = window.SlotData98;
        if (SlotData12C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A4E8, File, 0x25);
            return;
        }
        SlotData12C.AddRef();
        EnbSlotSignals.Map.Connect<EnbSlotDataChangeEvent>(SlotData12C.SignalKey, this, OnSlotDataChange);
    }

    /// <summary>vt+0 0066A160 -&gt; 0066A190: no longer connected, the list let go, then the slider's.</summary>
    protected override void Destruct()
    {
        if (SlotData12C is not null) EnbSlotSignals.Map.Disconnect<EnbSlotDataChangeEvent>(SlotData12C.SignalKey, this, OnSlotDataChange);
        Window128 = null;
        SlotData12C?.ReleaseRef();
        SlotData12C = null;
        base.Destruct();
    }

    /// <summary>vt+0x30 0066A280(x, y) (RET 8): the slots counted again first.</summary>
    public override bool HitTest(float x, float y)
    {
        CountSlots(false);
        return base.HitTest(x, y);
    }

    /// <summary>vt+0xA4 0066A2B0(value, always) (RET 8): the slider's; the window shows the slots from the notch nearest to the value.</summary>
    public override void SetValue(float value, bool always)
    {
        base.SetValue(value, always);
        if (SlotsPerNotch130 != 0) Window128!.SetPageByNotch((uint)(int)(Value_D4 + 0.5f), (uint)SlotsPerNotch130);
    }

    /// <summary>0066A300(rows, columns) (thunk 0040CB94, RET 8): how the window's slots lie: across the slider's way they are the slots of a notch, along it the notches
    /// that are seen. No window or no object: reported (lines 0x5A and, "!Is_Attached()" 00B8D0B8, 0x5B).</summary>
    public void SetSlots(int rows, int columns)
    {
        if (Window128 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D070, File, 0x5A);
        else if (Slider60 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D0B8, File, 0x5B);
        else
        {
            (SlotsPerNotch130, VisibleNotches134) = Horizontal84 ? (rows, columns) : (columns, rows);
            CountSlots(true);
        }
    }

    /// <summary>0066A3C0(always) (thunk 004015AA, RET 4): another number of slots: the slider's range in notches, a part of one counts whole. Reported:
    /// no object (0x6A), no window (0x6C), no slots of a notch ("SlotsPerNotch &lt;= 0" 00B8D0E4, 0x6D), no notch seen (00B8D0CC, 0x6E).</summary>
    public void CountSlots(bool always)
    {
        if (Slider60 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D0B8, File, 0x6A);
        else if (Window128 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D070, File, 0x6C);
        else if (SlotsPerNotch130 <= 0) EnbRetailReport.ReportFailIfTriggered(0x00B8D0E4, File, 0x6D);
        else if (VisibleNotches134 <= 0) EnbRetailReport.ReportFailIfTriggered(0x00B8D0CC, File, 0x6E);
        else
        {
            int count = Window128.SlotData98!.GetSlotCount();
            if (!always && count == SlotCount138) return;
            SlotCount138 = count;
            SetRange((SlotsPerNotch130 + count - 1) / SlotsPerNotch130, VisibleNotches134, true);
        }
    }

    /// <summary>0066A4E0(event, list) (thunk 0040E61A, RET 8): the kind 2: the value set again, so the window shows its slots anew. (No event is reported in retail,
    /// line 0x7F; here there always is one.)</summary>
    private static void OnSlotDataChange(object target, ref EnbSlotDataChangeEvent e, nuint key, object? sender)
    {
        var slider = (EnbInventorySliderGadget)target;
        if (e.Kind == 2) slider.SetValue(slider.Value_D4, true);
    }
}
