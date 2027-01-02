using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the shortcut bar has of the slots of one window (0x60 bytes, vtable 00AF82A8, constructor 00630490; ui_slot_scut.cpp), as the window uses it: <see cref="EnbSlotShortcuts"/>, which the client makes
/// (<see cref="IEnbInterfaceClient.MakeSlotShortcuts"/>).</summary>
public interface IEnbSlotShortcuts
{
    /// <summary>vt+0, with the memory.</summary>
    void Destroy();
    /// <summary>vt+4(bar) (RET 4): its shortcuts into that bar; the main view may have none.</summary>
    void Attach(EnbInterfaceWindow? bar);
    /// <summary>vt+8: out of the bar.</summary>
    void Detach();
    /// <summary>ShortcutSection_CreateAndAttachShortcutGadget 00614360(slot, place of the bar) (thunk 004134F8, RET 8), then 006152C0: a shortcut for that slot in that place, and all of them saved.</summary>
    void AddAndSave(int slot, EnbShortcutGadget place);
    /// <summary>In 0062DA30: the same for a skill; the shortcut stands for the ability of that slot.</summary>
    void AddAndSave(int slot, EnbShortcutGadget place, EnbSkillRender like);
}

/// <summary>What a window of items shows (+0xBC of the window of items, ui_inv.cpp), in the order of its table 0059F7EC; the names are those the shortcuts of such a window are saved under.</summary>
public enum EnbInventoryWindowKind
{
    None = -1, ShipCargo = 0, ShipEquip = 1, HulkCargo = 2, HulkEquip = 3, HarvestCargo = 4, ExchangeCargo = 5, ExchangeVendor = 6, VendorTrade = 7, ShipEquipCargo = 8, ShipEquipEquip = 9, PdaCargo = 10, PdaEquip = 11,
    ManufactureDisplay = 12, ManufactureSlot = 13, ManufacturingOverride = 14, PlayerTrade = 15, TargetTrade = 16, PlayerVault = 17, RewardSlot = 18,
}

/// <summary>A window with slots: the base of the windows of items and of skills (0xBC bytes, vtable 00AF7F5C, constructor 0062DE80; ui_slot_data.cpp). <para>A derived class says what list it shows (<see
/// cref="MakeData88"/>) and what a slot is called (<see cref="GetSlotName"/>); after <see cref="Load"/> it makes its slots, each on a part of its model (<see cref="AddSlots"/> by their names, <see cref="AddSlot"/>
/// for one). There can be more slots in the list than on the window: <see cref="SetPageByNotch"/> says which are shown. Its step looks for changes of the list; a press goes to <see cref="HandleSlotEvent"/>.</para>
/// Managed with the other windows. Type: base +0x84, +0xBC.</summary>
public abstract unsafe class EnbSlotWindow : EnbInterfaceWindow, IEnbSlotWindow, IEnbSlotListener
{
    /// <summary>00B8A4F4: ui_slot_data.cpp.</summary>
    private const uint File = 0x00B8A4F4;
    private const uint NoGadget = 0x00B76BEC, NoButton = 0x00B832D0, NoObject = 0x00B7200C, NoNotch = 0x00B8A580, NotWhole = 0x00B8A554;

    /// <summary>The bits of <see cref="FlagsB8"/>: a press chooses the slot; a release takes what is in it (the hulk and what is harvested); it can be dragged; a slot with nothing in it is hidden.</summary>
    protected const byte Chooses = 1, Takes = 2, Drags = 4, HidesEmpty = 8;

    private static readonly EnbSignalHandler<EnbSlotDataChangeEvent> OnData =
        static (object target, ref EnbSlotDataChangeEvent e, nuint key, object? sender) => ((EnbSlotWindow)target).OnDataChange(in e, key);

    /// <summary>+0x84: its part of the shortcut bar; none for a window that has no shortcuts.</summary>
    public IEnbSlotShortcuts? Shortcuts84 { get; private set; }
    /// <summary>+0x88 (its entries +0x8C..+0x94): the gadgets of its slots, which it destroys itself.</summary>
    private readonly EnbStdVector<EnbSlotGadget?> _gadgets88 = new();
    /// <summary>+0x98: its list, counted.</summary>
    public EnbSlotDataBase? Data98 { get; private set; }
    /// <summary>+0x9C: the window that examines one of its slots, counted.</summary>
    public EnbSlotInfoWindow? Info9C { get; private set; }
    /// <summary>+0xA0: what is dragged out of it.</summary>
    public EnbSlotDrag? DragA0 { get; private set; }
    /// <summary>+0xA4: the light round the chosen slot, counted.</summary>
    public EnbRenderObjClass? SelectedA4 { get; private set; }
    /// <summary>+0xA8: the place in the list of the first slot that is shown; +0xAC: how many slots the window has.</summary>
    public int FirstA8 { get; protected set; }
    /// <summary>+0xAC.</summary>
    public int VisibleAC { get; protected set; }
    /// <summary>+0xB0: the sort of the slots' gadgets.</summary>
    public int SortB0 { get; protected set; } = -1;
    /// <summary>+0xB4: the chosen slot; -1 none.</summary>
    public int SelectedB4 { get; protected set; } = -1;
    /// <summary>+0xB8.</summary>
    public byte FlagsB8 { get; protected set; } = HidesEmpty;

    IEnbSlotData? IEnbSlotWindow.SlotData98 => Data98;

    /// <summary>0062DE80(client) (RET 4; raw). <paramref name="size"/>: retail's size of the derived class.</summary>
    protected EnbSlotWindow(IEnbInterfaceClient? client, uint size) : base(client, size) { }

    // ---- what a derived class says ----

    /// <summary>vt+0x88: the list it shows, made for it (its count goes to the window).</summary>
    protected abstract EnbSlotDataBase MakeData88();
    /// <summary>vt+0x90, the window of items or none, and its +0xBC: what a window of items shows.</summary>
    public virtual EnbInventoryWindowKind ItemsKind90 => EnbInventoryWindowKind.None;
    /// <summary>vt+0x94: it is a window of skills.</summary>
    public virtual bool HasSkills94 => false;
    /// <summary>vt+0x9C 0062DE30(slot, by the player) (RET 8): the slot can have a shortcut; none here.</summary>
    public virtual bool CanHaveShortcut9C(int slot, bool byPlayer) => false;
    /// <summary>vt+0xA0 00585180(gadget) (RET 4): that slot can be examined.</summary>
    protected virtual bool CanExamineA0(EnbSlotGadget gadget) => true;
    /// <summary>vt+0xA4(text, slot, place) (RET 0xC): the name of the gadget at that place, which shows that slot (-1 none).</summary>
    protected abstract void GetSlotName(ref EnbHeapString text, int slot, int place);
    /// <summary>vt+0xA8: the section its shortcuts are saved in.</summary>
    protected abstract ReadOnlySpan<byte> ShortcutSectionA8 { get; }

    // ---- made and freed ----

    /// <summary>vt+0x54 0062DF90 (raw): the list, what is dragged out of it, the light round the chosen slot (none: asserted, "SelectedHilight" 00B8A4C8, line 0xA0), the window that examines a slot. Loaded already: asserted
    /// ("!SlotData" 00B8A4E8, line 0x95).</summary>
    public override void Load()
    {
        base.Load();
        if (Data98 is not null) EnbRetailReport.ReportAssertionFailure(0x00B8A4E8, File, 0x95);
        Data98 = MakeData88();
        var render = EnbSlotRenders.Make(EnbSlotRenders.Dragged, this, null);
        DragA0 = new EnbSlotDrag(Client40!.GetSClient()!, render);
        render?.ReleaseRef();
        SelectedA4 = EnbW3DAssetManager.Instance!.CreateRenderObj("select01");
        if (SelectedA4 is null) EnbRetailReport.ReportAssertionFailure(0x00B8A4C8, File, 0xA0);
        Info9C = EnbSlotRenders.MakeExamination(Client40.GetSClient(), Data98);
        Info9C?.Load();
        EnbSlotSignals.Map.Connect(Data98.SignalKey, this, OnData);
    }

    /// <summary>0062E150 (decompile): its part of the shortcut bar. There already: reported ("ShortcutUI" 00B8A528, line 0xAC); the window is open: asserted ("!Is_Active()" 00B7A310, line 0xAD).</summary>
    protected void MakeShortcuts()
    {
        if (Shortcuts84 is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A528, File, 0xAC);
            return;
        }
        if (Open7C) EnbRetailReport.ReportAssertionFailure(0x00B7A310, File, 0xAD);
        Shortcuts84 = Client40!.GetSClient()!.MakeSlotShortcuts(this, ShortcutSectionA8);
    }

    /// <summary>vt+0 0062DE50 -&gt; 0062E320 (decompile): out of its view, the shortcuts, the examination, the drag, the slots, the light, the list. (One that was never loaded has no list to hear of; retail looks for the key 0.)</summary>
    protected override void Destruct()
    {
        SetSlotView(null, false);
        Shortcuts84?.Destroy();
        Shortcuts84 = null;
        Info9C?.Release();
        Info9C = null;
        DragA0?.Destroy();
        DragA0 = null;
        RemoveSlotsHere();
        if (Data98 is not null) EnbSlotSignals.Map.Disconnect(Data98.SignalKey, this, OnData);
        SelectedA4?.ReleaseRef();
        SelectedA4 = null;
        Data98?.ReleaseRef();
        Data98 = null;
        _gadgets88.Tidy();
        base.Destruct();
    }

    // ---- as a window ----

    /// <summary>vt+0x7C 0062E660(view, open) (RET 8; raw): another view: the shortcuts leave the bar, the examination closes; in the main view the shortcuts go into its bar, and in any view the list is read anew.</summary>
    public override void SetView(EnbUiView? view, bool open) => SetSlotView(view, open);

    private void SetSlotView(EnbUiView? view, bool open)
    {
        if (view == View48)
        {
            SetViewBase(view, open);
            return;
        }
        Shortcuts84?.Detach();
        SetViewBase(view, open);
        Info9C?.SetView(null, false);
        if (view is null) return;
        if (Shortcuts84 is not null && Client40?.GetSClient() is { } client && client.IsMainView1354(view)) Shortcuts84.Attach(client.ShortcutBar00514400);
        Data98?.Refresh();
    }

    /// <summary>vt+0x58 0062E7C0 (raw): opened, the list is read anew; not that of the skills.</summary>
    public override void Open()
    {
        OpenBase();
        if (!HasSkills94) Data98!.Refresh();
    }

    /// <summary>vt+0x5C 0062E800 (raw): the examination closes, what is dragged goes back, no slot is chosen.</summary>
    public override void Close()
    {
        Info9C?.Close();
        DragA0!.Cancel();
        SelectedB4 = -1;
        ShowSelectedC8();
        CloseBase();
    }

    /// <summary>vt+0x60 0062E870 (raw).</summary>
    public override void Step() => Data98!.Step();
    /// <summary>vt+0x64 0062E890 (raw).</summary>
    public override void StepClosed() => Data98!.Step();
    /// <summary>vt+0x68 0062E850(id) (RET 4; raw).</summary>
    public override bool OnAction(int id) => true;

    // ---- the list ----

    /// <summary>0062E5D0(event, list) (thunk 00408A0D, RET 8; decompile): another list than its own: reported ("SlotData != slot_data" 00B8A538, line 0xED). (No event is reported in retail, line 0xEC; here there always is one.)</summary>
    private void OnDataChange(in EnbSlotDataChangeEvent e, nuint key)
    {
        if (Data98 is null || Data98.SignalKey != key) EnbRetailReport.ReportFailIfTriggered(0x00B8A538, File, 0xED);
        else if (e.Kind == EnbSlotDataBase.ContentsChanged) OnContentsChangedD0();
        else if (e.Kind == EnbSlotDataBase.SlotsChanged) OnSlotsChangedCC();
    }

    /// <summary>vt+0xCC 0062E580 (raw): the slots themselves are others: shown from the first one.</summary>
    protected virtual void OnSlotsChangedCC()
    {
        FirstA8 = 0;
        ShowSlotsB0();
    }

    /// <summary>vt+0xD0 0062E5B0 (raw): what is in them is new.</summary>
    protected virtual void OnContentsChangedD0() => StepSlotsB8(false);

    // ---- the slots ----

    /// <summary>How many gadgets there are; <see cref="VisibleAC"/> says how many of them are used.</summary>
    public int GadgetCount => _gadgets88.Count;
    /// <summary>The gadget at a place of the window.</summary>
    public EnbSlotGadget? GetGadget(int place) => _gadgets88[place];

    /// <summary>0062F5B0(on) (thunk, RET 4; decompile): what is in the slots can be dragged, and the window hears of their events (00670C90), or neither.</summary>
    public void SetDrags(bool on)
    {
        FlagsB8 = (byte)(on ? FlagsB8 | Drags : FlagsB8 & ~Drags);
        foreach (var gadget in _gadgets88.AsSpan()) if (gadget is not null) gadget.Tells68 = on;
    }

    /// <summary>What is in the slots can be dragged now, for Next's own windows.</summary>
    internal virtual bool IsDragged => (FlagsB8 & Drags) != 0;

    /// <summary>005D0A20(on) (RET 4; decompile; it lies with the hold): a press chooses the slot.</summary>
    public void SetChooses(bool on) => FlagsB8 = (byte)(on ? FlagsB8 | Chooses : FlagsB8 & ~Chooses);

    /// <summary>0062F620(kind) (thunk 0040E147, RET 4; decompile): the kind of items that is bright in every slot ("All" or a name of the table 00B83834); the slots show it when they step next.</summary>
    public void SetKind(ReadOnlySpan<byte> kind)
    {
        fixed (byte* text = kind)
        {
            foreach (var gadget in _gadgets88.AsSpan()) if (gadget?.Render64 is EnbInventoryRender render) render.Kind44.Assign(text, (uint)kind.Length);
        }
    }

    /// <summary>vt+0x98 0062E8B0(gadget, event, events) (RET 0xC; raw): the right button let go on a slot examines it, beside the mouse, and the server is told (14). True: it did.</summary>
    protected virtual bool HandleSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events)
    {
        if ((events & 0xF0) == 0 || (e.Flags & 0x1000) == 0 || !CanExamineA0(gadget)) return false;
        Examine(gadget.GetSlot());
        return true;
    }

    // In line there.
    private void Examine(int slot)
    {
        Info9C?.Show(View48, slot, true, false);
        Client40!.GetSClient()!.SendUiTrigger(0xE);
    }

    void IEnbSlotListener.OnSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events) => HandleSlotEvent(gadget, ref e, events);

    /// <summary>0062E940(notch, slots of a notch) (thunk 0040DE45, RET 8; raw): the slots from that notch on are shown. A notch without slots is reported ("notch_size == 0" 00B8A580, line 0x1C4), and one that does not divide
    /// the slots of the window (00B8A554, line 0x1C5). As in retail: with a notch above 0 when all slots are on the window, none is the first one (-1) until the list tells of other slots; the slider asks for no such notch.</summary>
    public bool SetPageByNotch(uint notch, uint size)
    {
        if (!IsWhole(size, 0x1C4)) return false;
        if (notch * size == (uint)FirstA8) return false;
        FirstA8 = -1;
        return ScrollByNotches(notch, size);
    }

    void IEnbSlotWindow.SetPageByNotch(uint notch, uint size) => SetPageByNotch(notch, size);

    private bool IsWhole(uint size, int line)
    {
        if (size == 0) EnbRetailReport.ReportFailIfTriggered(NoNotch, File, line);
        else if ((uint)VisibleAC % size != 0) EnbRetailReport.ReportFailIfTriggered(NotWhole, File, line + 1);
        else return true;
        return false;
    }

    /// <summary>0062EAA0(notches, slots of a notch) (thunk 004163A6, RET 8; raw): that many notches on, at most to the last one (lines 0x1FF and 0x200). False: there is no more.</summary>
    private bool ScrollByNotches(uint notches, uint size)
    {
        if (!IsWhole(size, 0x1FF)) return false;
        uint seen = (uint)VisibleAC / size;
        uint all = ((uint)Data98!.GetSlotCount() + (size - (uint)FirstA8) - 1) / size;
        if (all <= seen) return false;
        notches = Math.Min(notches, all - seen);
        if (FirstA8 == -1) FirstA8 = (int)(notches * size);
        else if (notches == 0) return false;
        else FirstA8 += (int)(notches * size);
        ShowSlotsB0();
        return true;
    }

    /// <summary>vt+0xB0 0062ED40 (raw): each gadget gets its slot of the list, then the light its place.</summary>
    protected virtual void ShowSlotsB0()
    {
        int count = _gadgets88.Count;
        for (int i = 0; i < count; i++) SetSlotB4(Data98!.GetKey(FirstA8 + i), i);
        ShowSelectedC8();
    }

    /// <summary>vt+0xB4 0062EB90(slot, place) (RET 8; raw): the gadget there shows that slot; none (-1), or a gadget that is not used: it is off, and hidden when the window hides empty ones. Then it gets its name. No gadget: reported
    /// ("!gadget" 00B76BEC, line 0x235).</summary>
    protected virtual void SetSlotB4(int slot, int place)
    {
        if (_gadgets88[place] is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(NoGadget, File, 0x235);
            return;
        }
        if (place < VisibleAC && slot != -1)
        {
            gadget.SetEnabled(true);
            gadget.SetHidden(false);
            gadget.SetSlot(slot);
        }
        else
        {
            gadget.SetEnabled(false);
            if ((FlagsB8 & HidesEmpty) != 0) gadget.SetHidden(true);
            gadget.SetSlot(-1);
        }
        EnbHeapString name = default;
        name.Construct();
        GetSlotName(ref name, slot, place);
        gadget.SetName(EnbGadget.TextOf(name.CStr()));
        name.Destruct();
    }

    /// <summary>vt+0xB8 0062EE10(anew) (RET 4; raw): the step of each slot; no gadget: reported (line 0x28F), and the next one.</summary>
    protected virtual void StepSlotsB8(bool anew)
    {
        int count = _gadgets88.Count;
        for (int i = 0; i < count; i++)
        {
            if (_gadgets88[i] is { } gadget) gadget.Step(anew);
            else EnbRetailReport.ReportFailIfTriggered(NoGadget, File, 0x28F);
        }
    }

    /// <summary>vt+0xBC 0062EEA0 (raw): no slots any more.</summary>
    protected virtual void RemoveSlotsBC() => RemoveSlotsHere();

    private void RemoveSlotsHere()
    {
        int count = _gadgets88.Count;
        for (int i = 0; i < count; i++)
        {
            Gadgets64.Remove(_gadgets88[i]);
            EnbGadget.Destroy(_gadgets88[i]);
            _gadgets88.AsWritableSpan()[i] = null;
        }
        _gadgets88.Erase(0, count);
    }

    /// <summary>vt+0xAC 0062EF80(object, slot) (RET 8; raw): a slot on that object, the next place of the window (its event's id is the place + 1); without <paramref name="slot"/> it shows the one of the list at its place. Then all
    /// gadgets are used, from the first slot on. No object is reported ("!robj" 00B7200C, line 0x2BD), nothing that draws it too ("!slot_render" 00B8A594, line 0x2C0).</summary>
    public virtual EnbSlotGadget? AddSlot(EnbRenderObjClass? robj, int? slot)
    {
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x2BD);
            return null;
        }
        if (EnbSlotRenders.Make(EnbSlotRenders.InWindow, this, robj) is not { } render)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A594, File, 0x2C0);
            return null;
        }
        int place = _gadgets88.Count;
        var gadget = new EnbSlotGadget(this, render);
        render.ReleaseRef();
        _gadgets88.PushBack(gadget);
        gadget.SetSort(SortB0);
        Gadgets64.Add(gadget, place + 1, View48, true, true);
        VisibleAC = _gadgets88.Count;
        FirstA8 = 0;
        SetSlotB4(slot ?? Data98!.GetKey(place), place);
        return gadget;
    }

    /// <summary>vt+0xC4 0062F190(model, name with a %d or the like, how many) (RET 0xC; raw), and vt+0xC0 0062F260, the same with a pointer that counts: a slot on each part of the model with that name and a number from 0, its materials
    /// made its own. A part that is not there: reported ("!bttn" 00B832D0, line 0x2F9), no more slots, false.</summary>
    public virtual bool AddSlots(EnbRenderObjClass model, string format, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (model.GetSubObjectByName(EnbSlotRenders.PartName(format, i)) is not { } part)
            {
                EnbRetailReport.ReportFailIfTriggered(NoButton, File, 0x2F9);
                return false;
            }
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            AddSlot(part, null);
            part.ReleaseRef();
        }
        return true;
    }

    /// <summary>vt+0xC8 0062F300 (raw): the light round the chosen slot (+0xB4), when that slot is on the window: at the place of its gadget, before the interface (z -1), three levels under the slot; else it is in no scene.</summary>
    protected virtual void ShowSelectedC8()
    {
        var light = SelectedA4!;
        if (light.PeekScene() is not null) light.RemoveFromScene();
        if (SelectedB4 == -1) return;
        int place = Data98!.GetItem(SelectedB4) - FirstA8;
        if (place < 0 || place >= VisibleAC) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            var gadget = _gadgets88[place]!;
            var transform = gadget.GetTransform();
            light.AddToScene(Scene44!);
            light.SetStaticSortLevel(gadget.Object30!.GetStaticSortLevel() - 3);
            transform.M34 = -1f;
            light.SetTransform(transform);
            light.SetHidden(false);
        }
        finally { sort.Close(); }
    }

    /// <summary>For Next's own window over it: as a press on that slot, wherever it stands.</summary>
    internal void ChooseSlot(int slot)
    {
        SelectedB4 = slot;
        ShowSelectedC8();
    }

    /// <summary>In line in 00651510: no slot is chosen any more.</summary>
    public void Unchoose()
    {
        SelectedB4 = -1;
        ShowSelectedC8();
    }

    /// <summary>0062F4D0(object, id) (RET 8; decompile): the background of the window, which takes what no slot takes. No object: reported (line 0x336).</summary>
    protected void AddBackground(EnbRenderObjClass? robj, int id)
    {
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x336);
            return;
        }
        Gadgets64.Add(new EnbWindowBackGadget(robj), id, View48);
    }
}
