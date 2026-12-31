using System.Globalization;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A shortcut as shortcut.ini has it (0x1C bytes in a std::list of retail).</summary>
internal struct EnbShortcutEntry
{
    /// <summary>+0: what its window makes the contents from (<see cref="EnbSlotRenderBase.Save"/>); +0x10 / +0x14 / +0x18: where it lies.</summary>
    public EnbHeapString Key00;
    public int Bar10, Group14, Button18;
}

/// <summary>What a window has in the shortcuts (ui_scut_gadgets.cpp; 0x48 bytes, vtable 00AF75DC, constructor 006136D0): its gadgets in the places of the bars, and its section of shortcut.ini, "player_section", which is read when the window is made and
/// written when something changes and when it leaves the bars. Type: +0x48.</summary>
public abstract unsafe class EnbShortcutSection : IEnbSlotShortcuts
{
    /// <summary>00B88EBC: ui_scut_gadgets.cpp.</summary>
    private const uint File = 0x00B88EBC, NoGadget = 0x00B88EF4, NoClient = 0x00B76408;
    /// <summary>00B88EA0: the file.</summary>
    public const string FileName = "shortcut.ini";

    /// <summary>What <see cref="State"/> answers: in no bars that are open; there, but not read back; there.</summary>
    protected const int Away = 0, NotRestored = 1, Restored = 2;

    /// <summary>+4: the bars it is in, counted.</summary>
    protected EnbShortcutBarWindow? Window04;
    /// <summary>+0xC: its gadgets there; its own.</summary>
    protected readonly EnbStdVector<EnbShortcutSlotGadget> Gadgets0C = new();
    /// <summary>+0x18: its section; +0x28: the player's name, only to be read by people. Both C texts.</summary>
    private EnbHeapString _section18, _name28;
    /// <summary>+0x38: what is to be put into the bars when they are open.</summary>
    private EnbHeapVector<EnbShortcutEntry> _entries38;
    /// <summary>+0x44: there has been a shortcut, so none is made by itself any more.</summary>
    protected bool BeenCreated44;

    public ReadOnlySpan<byte> Section18 => _section18.Span;
    public int GadgetCount => Gadgets0C.Count;
    public EnbShortcutSlotGadget GetGadget(int index) => Gadgets0C[index];
    public bool HasBeenCreated => BeenCreated44;
    internal ReadOnlySpan<EnbShortcutEntry> Entries => _entries38.Entries;

    /// <summary>ShortcutSection_CtorAndLoad 006136D0(section, client) (RET 8): no client is reported (line 0x41).</summary>
    protected EnbShortcutSection(ReadOnlySpan<byte> section, IEnbInterfaceClient? client)
    {
        _section18.Construct();
        _name28.Construct();
        _entries38.Construct();
        if (client is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x41);
            return;
        }
        Span<byte> id = stackalloc byte[0x20];
        client.AvatarId12E8.TryFormat(id, out int digits, default, CultureInfo.InvariantCulture);
        EnbSkillNames.Append(ref _section18, id[..digits]);
        EnbSkillNames.Append(ref _section18, "_"u8);
        EnbSkillNames.Append(ref _section18, section);
        TakeName(client);
        Read();
    }

    private void TakeName(IEnbInterfaceClient client)
    {
        if (_name28.Length == 0) client.GetPlayerObject()?.GetDisplayName(ref _name28);
    }

    /// <summary>vt+0 006139F0 -&gt; 00613A20.</summary>
    public virtual void Destroy()
    {
        Clear(ref _entries38);
        _entries38.Destruct();
        _name28.Destruct();
        _section18.Destruct();
        Gadgets0C.Tidy();
        Window04?.Release();
        Window04 = null;
    }

    private static void Clear(ref EnbHeapVector<EnbShortcutEntry> entries)
    {
        foreach (ref var entry in entries.Entries) entry.Key00.Destruct();
        entries.Clear();
    }

    // ---- what a derived class says ----

    /// <summary>vt+0xC(slot) (RET 4): a gadget for the bars with that slot of its window; none when it may have none.</summary>
    protected abstract EnbShortcutSlotGadget? Make0C(int slot);
    /// <summary>vt+0x10(gadget, text) (RET 8): what makes that one again.</summary>
    protected abstract bool GetKey10(EnbShortcutSlotGadget gadget, ref EnbHeapString key);
    /// <summary>vt+0x14(text) (RET 4): one from that text.</summary>
    protected abstract EnbShortcutSlotGadget? Make14(byte* key);
    /// <summary>vt+0x18 006139D0: the bar its shortcuts go into by themselves.</summary>
    protected virtual int Bar18 => 0;

    // ---- in the bars ----

    /// <summary>00613F50.</summary>
    protected int State => Window04 is not { Open7C: true } ? Away : _entries38.Count != 0 ? NotRestored : Restored;

    /// <summary>vt+4 00613BA0(bars) (RET 4; decompile): out of the bars it is in, written, and into those.</summary>
    public virtual void Attach(EnbInterfaceWindow? bar)
    {
        if (Window04 is not null) TakeOut();
        var window = bar as EnbShortcutBarWindow;
        if (window is not null) window.Count3C++;
        Window04?.Release();
        Window04 = window;
        if (window is null || _name28.Length != 0) return;
        if (window.Client40 is { } client) TakeName(client);
        else EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0x1B2);
    }

    /// <summary>vt+8 00613D70 (decompile): out of the bars, written.</summary>
    public void Detach()
    {
        if (Window04 is null) return;
        if (Window04.Client40 is { } client) TakeName(client);
        else if (_name28.Length == 0) EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0x1B2);
        TakeOut();
        Window04.Release();
        Window04 = null;
    }

    // What lies in the bars is kept in the entries, for the next time, and in the file. What was never put into the bars, for these were not open, is lost with it, as in retail.
    private void TakeOut()
    {
        Collect(ref _entries38);
        Write(ref _entries38);
        for (int i = Gadgets0C.Count - 1; i >= 0; i--) RemoveAt(i);
    }

    /// <summary>ShortcutSection_RestoreIfNeeded 00613F80 (decompile): what was read into the bars, once they are open; true when at least one is there. Not the time for it is reported (line 0x87).</summary>
    protected bool Restore()
    {
        if (State != NotRestored)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B88F38, File, 0x87);
            return false;
        }
        bool any = false;
        foreach (ref var entry in _entries38.Entries)
        {
            // 00614040: one that cannot be made any more is left out, which is asserted behind one that could.
            if (Make14(entry.Key00.CStr()) is not { } gadget)
            {
                if (any) EnbRetailReport.ReportAssertionFailure(0x00B88F60, File, 0xA6);
                continue;
            }
            if (!Window04!.Put(gadget, entry.Bar10, entry.Group14, entry.Button18))
            {
                EnbRetailReport.ReportAssertionFailure(0x00B88F6C, File, 0xA0);
                EnbGadget.Destroy(gadget);
                continue;
            }
            Gadgets0C.PushBack(gadget);
            any = true;
        }
        Clear(ref _entries38);
        return any;
    }

    /// <summary>ShortcutSection_CreateAndAttachShortcutGadget 00614360(slot, place) (RET 8; decompile): into that place of a bar, or without one into its own bar or the first that has room; heard once the bars are open. No bars are reported (line 0xBB).</summary>
    public bool Add(int slot, EnbShortcutGadget? place)
    {
        if (Window04 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B88F94, File, 0xBB);
            return false;
        }
        if (Make0C(slot) is not { } gadget) return false;
        if (place is not null) place.PutHere(gadget);
        else if (!Window04.AddToBar(gadget, Bar18) && !Window04.AddAnywhere(gadget))
        {
            EnbGadget.Destroy(gadget);
            return false;
        }
        if (State == Restored) EnbBridgeInterfaceMesh.PlaySound("shortcut_created_sn_1.wav\0"u8);
        Gadgets0C.PushBack(gadget);
        BeenCreated44 = true;
        return true;
    }

    public void AddAndSave(int slot, EnbShortcutGadget place)
    {
        Add(slot, place);
        Save();
    }

    /// <summary>One that draws no skill is reported ("!new_render" 00B8A48C, ui_skills.cpp, line 0x115). None that could be made: nothing, where retail reads through a null.</summary>
    public void AddAndSave(int slot, EnbShortcutGadget place, EnbSkillRender like)
    {
        if (!Add(slot, place)) return;
        if (Gadgets0C[Gadgets0C.Count - 1].Render64 is not EnbSkillRender made)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A48C, 0x00B8A428, 0x115);
            return;
        }
        made.SetAbility(like.Ability34, true);
        made.SetSlot(like.Slot20);
        Save();
    }

    /// <summary>ShortcutSection_RemoveShortcutGadgetAtIndex 00614660(index) (RET 4): no such one is reported (line 0xEB).</summary>
    protected bool RemoveAt(int index)
    {
        if ((uint)index >= (uint)Gadgets0C.Count)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B88F04, File, 0xEB);
            return false;
        }
        var gadget = Gadgets0C[index];
        Gadgets0C.Erase(index, index + 1);
        EnbGadget.Destroy(gadget);
        return true;
    }

    /// <summary>ShortcutSection_RebuildShortcutEntriesFromRuntimeGadgets 00614FB0(entries) (RET 4; decompile): one that lies in no place any more goes, unless the mouse holds it; the others with their places. One that is in no bar is reported (line 0x19B).</summary>
    private void Collect(ref EnbHeapVector<EnbShortcutEntry> into)
    {
        for (int i = 0; i < Gadgets0C.Count; i++)
        {
            var gadget = Gadgets0C[i];
            if (!gadget.Slot88() && EnbGadget.StickyLeft != gadget && EnbGadget.StickyRight != gadget && RemoveAt(i)) i--;
        }
        Clear(ref into);
        for (int i = 0; i < Gadgets0C.Count; i++)
        {
            var gadget = Gadgets0C[i];
            if (!Window04!.Find(gadget, out int bar, out int group, out int place))
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B89010, File, 0x19B);
                continue;
            }
            EnbShortcutEntry entry = new() { Bar10 = bar, Group14 = group, Button18 = place };
            entry.Key00.Construct();
            if (GetKey10(gadget, ref entry.Key00)) into.Append(entry);
            else entry.Key00.Destruct();
        }
    }

    /// <summary>006152C0: as they lie now into the file.</summary>
    protected void Save()
    {
        if (Window04 is null) return;
        EnbHeapVector<EnbShortcutEntry> now = default;
        now.Construct();
        Collect(ref now);
        Write(ref now);
        Clear(ref now);
        now.Destruct();
    }

    /// <summary>Not in the original client: one was taken out, or stands for another ability; retail writes that when it leaves the bars.</summary>
    internal void SaveNow() => Save();

    // ---- the file ----

    // "%d_Bar" and the like.
    private static ReadOnlySpan<byte> EntryName(Span<byte> room, int number, ReadOnlySpan<byte> what)
    {
        number.TryFormat(room, out int digits, default, CultureInfo.InvariantCulture);
        what.CopyTo(room[digits..]);
        return room[..(digits + what.Length)];
    }

    /// <summary>ShortcutSection_LoadFromShortcutIni 00614980 (decompile): "Num" of them; one without its bar, its group or its button is reported and left out (lines 0x14E, 0x152, 0x156).</summary>
    private void Read()
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, FileName);
        var section = _section18.Span;
        BeenCreated44 = ini.GetBool(section, "ShortcutBeenCreated"u8, false);
        int count = ini.GetInt(section, "Num"u8, 0);
        Span<byte> name = stackalloc byte[0x20], key = stackalloc byte[0x40];
        for (int i = 0; i < count; i++)
        {
            EnbShortcutEntry entry = default;
            if ((entry.Bar10 = ini.GetInt(section, EntryName(name, i, "_Bar"u8), -1)) < 0) EnbRetailReport.ReportFailIfTriggered(0x00B88FE0, File, 0x14E);
            else if ((entry.Group14 = ini.GetInt(section, EntryName(name, i, "_Group"u8), -1)) < 0) EnbRetailReport.ReportFailIfTriggered(0x00B88FC8, File, 0x152);
            else if ((entry.Button18 = ini.GetInt(section, EntryName(name, i, "_Button"u8), -1)) < 0) EnbRetailReport.ReportFailIfTriggered(0x00B88FAC, File, 0x156);
            else
            {
                int length = ini.GetString(section, EntryName(name, i, "_Key"u8), default, key);
                entry.Key00.Construct();
                EnbSkillNames.Append(ref entry.Key00, key[..length]);
                _entries38.Append(entry);
            }
        }
    }

    /// <summary>ShortcutSection_SaveToShortcutIni 00614D90(entries) (RET 4; decompile): the file is read, the section made anew, and all of it written again.</summary>
    private void Write(ref EnbHeapVector<EnbShortcutEntry> entries)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, FileName);
        var section = _section18.Span;
        ini.RemoveSection(section);
        if (_name28.Length != 0) ini.PutString(section, "Name"u8, _name28.Span);
        Span<byte> name = stackalloc byte[0x20], number = stackalloc byte[0x10];
        int i = 0;
        foreach (ref var entry in entries.Entries)
        {
            ini.PutString(section, EntryName(name, i, "_Bar"u8), EntryName(number, entry.Bar10, default));
            ini.PutString(section, EntryName(name, i, "_Group"u8), EntryName(number, entry.Group14, default));
            ini.PutString(section, EntryName(name, i, "_Button"u8), EntryName(number, entry.Button18, default));
            ini.PutString(section, EntryName(name, i, "_Key"u8), entry.Key00.Span);
            i++;
        }
        ini.PutString(section, "Num"u8, EntryName(number, i, default));
        ini.PutString(section, "ShortcutBeenCreated"u8, BeenCreated44 ? "yes"u8 : "no"u8);
        if (EnbIniClass.WritingFiles is { } writing) ini.Save(writing, FileName);
    }
}

/// <summary>The shortcuts of a window with slots (ui_slot_scut.cpp; 0x60 bytes, vtable 00AF82A8, constructor 00630490): what comes into a slot gets a shortcut by itself, but only what was not there when the slots were looked at before. Made with the window
/// (0062E150). Type: base +0x48, +0x60.</summary>
public sealed unsafe class EnbSlotShortcuts : EnbShortcutSection
{
    /// <summary>00B8A74C: ui_slot_scut.cpp.</summary>
    private const uint File = 0x00B8A74C, NoWindow = 0x00B8A73C, NoSlots = 0x00B8A730, NoRender = 0x00B8A594, NoGadget = 0x00B8A780;

    private static readonly EnbSignalHandler<EnbSlotDataChangeEvent> OnData = static (object target, ref EnbSlotDataChangeEvent e, nuint key, object? sender) => ((EnbSlotShortcuts)target).Update();

    /// <summary>+0x48: the window, not counted.</summary>
    public readonly EnbSlotWindow? Window48;
    /// <summary>+0x4C: the slots have been looked at once.</summary>
    private bool _looked4C;
    /// <summary>+0x50: the slots that can have a shortcut, as they were then, in their order (a std::set in retail).</summary>
    private EnbHeapVector<int> _slots50;

    /// <summary>ShortcutUi_Ctor 00630490(window, section, client) (RET 0xC): no window is reported (line 0x3D), and one without a list (0x40).</summary>
    public EnbSlotShortcuts(EnbSlotWindow? window, ReadOnlySpan<byte> section, IEnbInterfaceClient? client) : base(section, client)
    {
        Window48 = window;
        _slots50.Construct();
        if (window is null) EnbRetailReport.ReportFailIfTriggered(NoWindow, File, 0x3D);
        else if (window.Data98 is not { } data) EnbRetailReport.ReportFailIfTriggered(NoSlots, File, 0x40);
        else EnbSlotSignals.Map.Connect(data.SignalKey, this, OnData);
    }

    /// <summary>vt+0 00630650 -&gt; 006307B0: a window without a list is reported (line 0x48).</summary>
    public override void Destroy()
    {
        if (Window48?.Data98 is { } data) EnbSlotSignals.Map.Disconnect(data.SignalKey, this, OnData);
        else EnbRetailReport.ReportFailIfTriggered(NoSlots, File, 0x48);
        _slots50.Destruct();
        base.Destroy();
    }

    /// <summary>vt+4 00630980(bars) (RET 4): and what is new gets its place at once.</summary>
    public override void Attach(EnbInterfaceWindow? bar)
    {
        base.Attach(bar);
        if (Window48?.Data98 is null) EnbRetailReport.ReportFailIfTriggered(NoSlots, File, 0x53);
        else Update();
    }

    /// <summary>ShortcutUi_ReconcileSlotGadgetsFromSlotData 006309F0 (decompile), also when the list tells of a change (006309D0). Nothing while the bars are not open, or the list has no slots yet. The saved shortcuts come first (none of them: asserted, line
    /// 0x8A). Then those slots get one that can have it (vt+0x9C) and could not when they were looked at last, unless they lie in the bars already (the file is written then too); the first time only when the player has never had a shortcut. Then each is shown as it is now.</summary>
    private void Update()
    {
        if (Window48 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoWindow, File, 0x5F);
            return;
        }
        if (Window48.Data98 is not { } data)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSlots, File, 0x60);
            return;
        }
        int state = State, count = data.GetSlotCount();
        if (state == Away || data.AuxData24 == null || count == 0) return;
        bool add = _looked4C || !BeenCreated44;
        _looked4C = true;
        if (state == NotRestored && !Restore()) EnbRetailReport.ReportAssertionFailure(0x00B8A790, File, 0x8A);
        EnbHeapVector<int> now = default;
        now.Construct();
        for (int i = 0; i < count; i++)
        {
            int slot = data.GetKey(i);
            if (Window48.CanHaveShortcut9C(slot, true)) Insert(ref now, slot);
        }
        if (add)
        {
            bool any = false;
            for (int i = 0; i < now.Count; i++)
            {
                if (Has(ref _slots50, now[i])) continue;
                any = true;
                if (!IsInBars(now[i])) Add(now[i], null);
            }
            if (any) Save();
        }
        (_slots50, now) = (now, _slots50);
        now.Destruct();
        for (int i = 0; i < Gadgets0C.Count; i++) Gadgets0C[i].Step(false);
    }

    private static bool Has(ref EnbHeapVector<int> slots, int slot) => slots.Entries.BinarySearch(slot) >= 0;

    private static void Insert(ref EnbHeapVector<int> slots, int slot)
    {
        int at = slots.Entries.BinarySearch(slot);
        if (at >= 0) return;
        slots.Append(slot);
        for (int i = slots.Count - 1; i > ~at; i--) slots.Entries[i] = slots.Entries[i - 1];
        slots.Entries[~at] = slot;
    }

    // Those that were in no bar when the new ones were counted do not count (vt+0x88).
    private bool IsInBars(int slot)
    {
        for (int i = 0; i < Gadgets0C.Count; i++) if (Gadgets0C[i].Slot88() && Gadgets0C[i].GetSlot() == slot) return true;
        return false;
    }

    private EnbSlotRenderBase? MakeRender(int noView, int noRender)
    {
        if (Window48!.View48 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A79C, File, noView);
            return null;
        }
        var render = EnbSlotRenders.Make(EnbSlotRenders.InShortcutBar, Window48, null);
        if (render is null) EnbRetailReport.ReportFailIfTriggered(NoRender, File, noRender);
        return render;
    }

    // In the layer of the window's view (vt+0x50, vt+0x54).
    private EnbShortcutSlotGadget MakeGadget(EnbSlotRenderBase render)
    {
        var layer = new EnbRenderLayer();
        layer.SetScene(Window48!.View48!.GetScene());
        layer.SetCamera(Window48.View48.GetUiCamera());
        var gadget = new EnbShortcutSlotGadget(Window48, render, in layer);
        layer.Release();
        return gadget;
    }

    /// <summary>vt+0xC 00631000(slot) (RET 4; decompile): reported: no window (line 0xF7), no view (0xFC), nothing to draw it (0x100).</summary>
    protected override EnbShortcutSlotGadget? Make0C(int slot)
    {
        if (Window48 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoWindow, File, 0xF7);
            return null;
        }
        if (!Window48.CanHaveShortcut9C(slot, false) || MakeRender(0xFC, 0x100) is not { } render) return null;
        render.SetSlot(slot);
        var gadget = MakeGadget(render);
        render.ReleaseRef();
        return gadget;
    }

    /// <summary>vt+0x14 00631270(text) (RET 4; decompile): reported: no window (line 0x10D), no text (0x10E), no view (0x111), nothing to draw it (0x114); a text that makes nothing gives none.</summary>
    protected override EnbShortcutSlotGadget? Make14(byte* key)
    {
        if (Window48 is null || key == null)
        {
            EnbRetailReport.ReportFailIfTriggered(Window48 is null ? NoWindow : 0x00B8A7A4, File, Window48 is null ? 0x10D : 0x10E);
            return null;
        }
        if (MakeRender(0x111, 0x114) is not { } render) return null;
        var gadget = render.Load(key) != null ? MakeGadget(render) : null;
        render.ReleaseRef();
        return gadget;
    }

    /// <summary>vt+0x10 00631540(gadget, text) (RET 8): one without a render is reported (line 0x12A).</summary>
    protected override bool GetKey10(EnbShortcutSlotGadget gadget, ref EnbHeapString key)
    {
        if (gadget.Render64 is not EnbSlotRenderBase render)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A7AC, File, 0x12A);
            return false;
        }
        render.Save(ref key);
        return true;
    }

    /// <summary>vt+0x18 006315C0: skills go into the second bar.</summary>
    protected override int Bar18
    {
        get
        {
            if (Window48 is not null) return Window48.HasSkills94 ? 1 : 0;
            EnbRetailReport.ReportFailIfTriggered(NoWindow, File, 0x132);
            return 0;
        }
    }
}
