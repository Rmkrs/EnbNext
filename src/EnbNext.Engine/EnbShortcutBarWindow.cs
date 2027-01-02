using System.Globalization;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The shortcuts of the player beside the radar (ui_scut.cpp; 0xB8 bytes, vtable 00AF73D8, constructor 00610570; raw 006120E0): two bars of three places, each with two banks of contents, the bank that is not shown behind a button. What
/// lies in a place is a gadget of the window it belongs to (<see cref="EnbShortcutSection"/>). Made with the cockpit (0057DD20). Type: base +0xAC, +0xB8.</summary>
public sealed class EnbShortcutBarWindow : EnbMeshWindow
{
    /// <summary>00B88C70: ui_scut.cpp.</summary>
    internal const uint File = 0x00B88C70;
    public const int BarCount = 2;
    private const int DeleteUnderMouse = 1, FirstNumber = 2;
    private const uint NoBar = 0x00B88CC0;

    /// <summary>+0xAC: the bars.</summary>
    public readonly EnbShortcutBar[] BarsAC = new EnbShortcutBar[BarCount];
    /// <summary>+0xB4: Alt is held, so the other banks are shown.</summary>
    private bool _altB4;

    /// <summary>00610570(view, layer) (RET 8; decompile): the model TSI01A_SHORT; the tooltips of its places are those of the text UI_SCUT_SHORTCUTS.</summary>
    public EnbShortcutBarWindow(EnbUiView view, in EnbRenderLayer layer) : base(new EnbBridgeInterfaceMesh("tsi01a_short", 2), view, in layer, 0xB8)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_scut.ini\0"u8);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C!);
        int number = FirstNumber;
        for (int i = 0; i < BarCount; i++) BarsAC[i] = new EnbShortcutBar(this, Mesh84, in layer, i, ref number);
        foreach (var bar in BarsAC)
            foreach (var place in bar.Places10) place.SetName("UI_SCUT_SHORTCUTS\0"u8);
    }

    /// <summary>vt+0 00610750 -&gt; 00610800: the bars, the ini file, the base's. (Retail leaves the texts of the model where they are: 006D2220 is not called; here they go too.)</summary>
    protected override void Destruct()
    {
        foreach (var bar in BarsAC) bar.Destroy();
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, "fc_scut.ini\0"u8);
        EnbAttachedTexts.Instance!.Remove(Mesh84.Model1C!);
        base.Destruct();
    }

    /// <summary>vt+0x54 00610940: the first bank of each.</summary>
    public override void Load()
    {
        base.Load();
        foreach (var bar in BarsAC) bar.SetGroup(0);
    }

    // Which bank each showed when it went behind the Modern UI.
    private readonly int[] _shown = new int[BarCount];

    /// <summary>Not in the original client: with the pictures of what lies in it. The Modern UI shows both banks, each place with a key of its own: so it has its first one there, and Alt is none of its keys.</summary>
    internal override void SetUnseen(bool on)
    {
        if (on == IsUnseen) return;
        if (on)
        {
            Shift(false);
            for (int i = 0; i < BarCount; i++)
            {
                _shown[i] = BarsAC[i].Group4C;
                BarsAC[i].SetGroup(0);
            }
        }
        WithOtherKeys(() => base.SetUnseen(on));
        // One whose key is held hears nothing of its end.
        foreach (var bar in BarsAC) foreach (var place in bar.Places10) place.KeyHeld6C = false;
        if (!on) for (int i = 0; i < BarCount; i++) BarsAC[i].SetGroup(_shown[i]);
        // One that is closed has its pictures in no scene; they come when it opens.
        if (on || Open7C) SetPictures();
        else _anew = true;
    }

    private bool _anew;

    private void SetPictures()
    {
        _anew = false;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            foreach (var bar in BarsAC)
                foreach (var place in bar.Places10)
                {
                    place.IsUnseen = IsUnseen;
                    place.SetTarget(place.Target64);
                }
        }
        finally { sort.Close(); }
    }

    public override void Open()
    {
        base.Open();
        if (_anew && Open7C) SetPictures();
    }

    /// <summary>vt+0x60 00610980: each place's contents; as long as Alt is held (0042EC60(0x12, 0)) the other banks.</summary>
    public override void Step()
    {
        foreach (var bar in BarsAC) bar.Step();
        Shift(!IsUnseen && EnbInputHandlers.Keyboard is not null && EnbInputHandlers.KeyboardQuery(0x12, 0));
        base.Step();
    }

    private void Shift(bool alt)
    {
        if (alt == _altB4) return;
        _altB4 = alt;
        foreach (var bar in BarsAC) bar.SetGroup(bar.Group4C + (alt ? 1 : -1));
    }

    /// <summary>vt+0x70 00610780 -&gt; 00611300: "Use Slot 1" to 6: pressed and let go, alone and with Alt.</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        Span<byte> name = stackalloc byte[0x20];
        foreach (var bar in BarsAC)
        {
            for (int i = 0; i < EnbShortcutBar.PlaceCount; i++)
            {
                var key = KeyName(name, bar, i);
                keys?.AddKeys(Keys4C, key, bar.PressNumber50 + i);
                keys?.AddKeys(Keys4C, key, bar.ReleaseNumber54 + i, 0x1000);
                if (IsUnseen) continue;
                keys?.AddKeys(Keys4C, key, bar.PressNumber50 + i, 0x400);
                keys?.AddKeys(Keys4C, key, bar.ReleaseNumber54 + i, 0x1400);
            }
        }
    }

    /// <summary>vt+0x74 006107C0 -&gt; 00611710. (With the flag 1 too, which no key has.)</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        Span<byte> name = stackalloc byte[0x20];
        foreach (var bar in BarsAC)
        {
            for (int i = 0; i < EnbShortcutBar.PlaceCount; i++)
            {
                var key = KeyName(name, bar, i);
                keys?.RemoveKeys(Keys4C, key);
                keys?.RemoveKeys(Keys4C, key, 0x1000);
                if (IsUnseen) continue;
                keys?.RemoveKeys(Keys4C, key, 0x400);
                keys?.RemoveKeys(Keys4C, key, 0x1400);
            }
        }
    }

    // "Use Slot %d" (00B88D24), without the 0 at its end.
    private static ReadOnlySpan<byte> KeyName(Span<byte> room, EnbShortcutBar bar, int place)
    {
        "Use Slot "u8.CopyTo(room);
        (bar.Index3C * EnbShortcutBar.PlaceCount + place + 1).TryFormat(room[9..], out int digits, default, CultureInfo.InvariantCulture);
        return room[..(9 + digits)];
    }

    /// <summary>vt+0x68 00610A40(id) (RET 4; decompile): 1 takes the contents of the place under the mouse away, which nothing sends; the others are the bars'.</summary>
    public override bool OnAction(int id)
    {
        if (id == DeleteUnderMouse)
        {
            if (View48?.AsClientView()?.Client4C?.Gadgets1278 is { } gadgets && EnbGadget.FindUnderMouse(gadgets, true, true) is EnbShortcutGadget place) place.Bar78.SetGadgetAtGroupButton(null, place.Button7C, -1, true);
            return false;
        }
        foreach (var bar in BarsAC) if (bar.OnAction(id)) return true;
        return false;
    }

    // ---- what the sections ask ----

    /// <summary>ShortcutUiBank_AddGadgetFirstAvailableAcrossBars 00610B00(gadget) (RET 4): the first free place of both bars: a free one before none (00613090), then the lower bank, then the first bar.</summary>
    public bool AddAnywhere(EnbRenderObjectGadget gadget)
    {
        int bar = -1, group = 0, place = 0;
        for (int i = 0; i < BarCount; i++)
        {
            if (!BarsAC[i].FindFree(out int itsGroup, out int itsPlace) || bar != -1 && itsGroup >= group) continue;
            (bar, group, place) = (i, itsGroup, itsPlace);
        }
        return bar != -1 && BarsAC[bar].Set(gadget, place, group, true);
    }

    /// <summary>ShortcutUiBank_AddGadgetToBarFirstAvailable 00610C70(gadget, bar) (RET 8): no such bar is reported (line 0x145).</summary>
    public bool AddToBar(EnbRenderObjectGadget gadget, int bar)
    {
        if ((uint)bar < BarCount) return BarsAC[bar].FindFree(out int group, out int place) && BarsAC[bar].Set(gadget, place, group, true);
        EnbRetailReport.ReportFailIfTriggered(NoBar, File, 0x145);
        return false;
    }

    /// <summary>00610D00(gadget, bar, group, place) (RET 0x10): there, without showing it; no such bar is reported (line 0x150).</summary>
    public bool Put(EnbRenderObjectGadget gadget, int bar, int group, int place)
    {
        if ((uint)bar < BarCount) return BarsAC[bar].Set(gadget, place, group, false);
        EnbRetailReport.ReportFailIfTriggered(NoBar, File, 0x150);
        return false;
    }

    /// <summary>ShortcutUiBank_FindGadgetBarGroupButton 00610E10(gadget, bar, group, place) (RET 0x10).</summary>
    public bool Find(EnbRenderObjectGadget gadget, out int bar, out int group, out int place)
    {
        for (bar = 0; bar < BarCount; bar++) if (BarsAC[bar].Find(gadget, out group, out place)) return true;
        bar = group = place = 0;
        return false;
    }
}

/// <summary>Three places of the shortcuts with two banks of contents (0x58 bytes, vtable 00AF7484, constructor 00610F80; ui_scut.cpp). Its places get the contents of the bank that is shown. Type: +0x58.</summary>
public sealed unsafe class EnbShortcutBar : IEnbShortcutBar, IEnbShortcutOwner
{
    public const int PlaceCount = 3, GroupCount = 2;
    private const uint File = EnbShortcutBarWindow.File;

    // +4: its window.
    private readonly EnbShortcutBarWindow _window04;
    /// <summary>+0x10: the places.</summary>
    public readonly EnbShortcutGadget[] Places10 = new EnbShortcutGadget[PlaceCount];
    /// <summary>+0x1C: the contents, bank after bank; +0x34: how many each has.</summary>
    private readonly EnbRenderObjectGadget?[] _contents1C = new EnbRenderObjectGadget?[GroupCount * PlaceCount];
    private readonly int[] _counts34 = new int[GroupCount];
    /// <summary>+0x3C: which bar.</summary>
    public readonly int Index3C;
    /// <summary>+0x40: the button of the banks.</summary>
    public readonly EnbShortcutGroupToggle Toggle40;
    /// <summary>+0x44: its number in the window.</summary>
    public readonly int ToggleNumber44;
    /// <summary>+0x48: the place the player holds with the mouse.</summary>
    public EnbShortcutGadget? Active48 { get; private set; }
    /// <summary>+0x4C: the bank that is shown.</summary>
    public int Group4C { get; private set; }
    /// <summary>+0x50 / +0x54: the first number of its places when a key is pressed (their gadgets have it too), and when it is let go.</summary>
    public readonly int PressNumber50, ReleaseNumber54;

    /// <summary>00610F80(window, mesh, layer, which, number, which) (RET 0x18; decompile). (It also listens to the model for an animation that is its own, 00612510, and there is none.)</summary>
    internal EnbShortcutBar(EnbShortcutBarWindow window, EnbBridgeInterfaceMesh mesh, in EnbRenderLayer layer, int index, ref int number)
    {
        (_window04, Index3C, PressNumber50, ReleaseNumber54) = (window, index, number, number + PlaceCount);
        for (int i = 0; i < PlaceCount; i++)
        {
            var part = mesh.FindSubObject($"bttn_{index}_{i:00}");
            var place = Places10[i] = new EnbShortcutGadget(this, part, in layer, 0x55, i);
            SetTooltip(place);
            window.Gadgets64.Add(place, number + i, window.View48, true, false);
            part?.ReleaseRef();
        }
        number = ReleaseNumber54 + PlaceCount;
        Toggle40 = new EnbShortcutGroupToggle(index, mesh, in layer);
        ToggleNumber44 = number++;
        window.Gadgets64.Add(Toggle40, ToggleNumber44, window.View48, true, false);
    }

    /// <summary>In 00610800: the contents are the sections'.</summary>
    internal void Destroy() => Active48 = null;

    private static void SetTooltip(EnbGadget place) => place.SetLocalizedTooltip("UI_SCUT\0"u8, "SHORTCUTS\0"u8);

    public EnbRenderObjectGadget? GetContents(int group, int place) => _contents1C[group * PlaceCount + place];

    /// <summary>ShortcutBar_FindFirstFreeGroupButton 00611B10(group, place) (RET 8; decompile): from the bank that is shown on. A bank whose count says that it has room and has none is asserted (line 0x234).</summary>
    public bool FindFree(out int group, out int place)
    {
        for (int i = 0; i < GroupCount; i++)
        {
            group = (Group4C + i) % GroupCount;
            if (_counts34[group] == PlaceCount) continue;
            for (place = 0; place < PlaceCount; place++) if (GetContents(group, place) is null) return true;
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x234);
        }
        (group, place) = (GroupCount, PlaceCount);
        return false;
    }

    /// <summary>ShortcutBar_SetGadgetAtGroupButton 00611BD0(gadget, place, group, show) (RET 0x10; decompile): what lay there is told that it does no more (vt+0x80), the new one that it does (vt+0x7C). A place below 0 is the first free one, a group below 0
    /// the one that is shown; other numbers than -1 are asserted (lines 0x24E, 0x25B), and so is nothing for the first free place (0x24F). <paramref name="show"/>: its bank is shown. Not as in retail: a place 3 is refused, which retail takes for the first of
    /// the next bank.</summary>
    public bool Set(EnbRenderObjectGadget? gadget, int place, int group, bool show)
    {
        var sort = new EnbLocalInterfaceSort(_window04);
        try
        {
            if ((uint)place >= PlaceCount)
            {
                if (place != -1) EnbRetailReport.ReportAssertionFailure(0x00B88D58, File, 0x24E);
                if (gadget is null) EnbRetailReport.ReportAssertionFailure(0x00B88D50, File, 0x24F);
                if (!FindFree(out group, out place)) return false;
            }
            if ((uint)group >= GroupCount)
            {
                if (group != -1) EnbRetailReport.ReportAssertionFailure(0x00B88D34, File, 0x25B);
                group = Group4C;
            }
            ref var there = ref _contents1C[group * PlaceCount + place];
            if (there is not null)
            {
                there.ClearShortcutOwner(this);
                _counts34[group]--;
            }
            there = gadget;
            if (gadget is not null)
            {
                gadget.SetShortcutOwner(this);
                _counts34[group]++;
            }
            if (group == Group4C)
            {
                Places10[place].SetTarget(gadget);
                SetTooltip(Places10[place]);
            }
            if (show && gadget is not null && Shows is { } shows)
            {
                SetGroup(group, false);
                shows(group);
            }
            else if (show) SetGroup(group);
            else if (gadget is not null) Toggle40.SetEnabled(true);
            return true;
        }
        finally { sort.Close(); }
    }

    void IEnbShortcutBar.SetGadgetAtGroupButton(EnbRenderObjectGadget? gadget, int button, int group, bool tell) => Set(gadget, button, group, tell);
    /// <summary>006124F0(place) (RET 4).</summary>
    public void SetActiveShortcut(EnbShortcutGadget? shortcut) => Active48 = shortcut;

    /// <summary>00611E20(gadget) (RET 4): out of each place it lies in.</summary>
    public void RemoveGadget(EnbRenderObjectGadget gadget)
    {
        for (int i = 0; i < _contents1C.Length; i++) if (_contents1C[i] == gadget) Set(null, i % PlaceCount, i / PlaceCount, false);
    }

    /// <summary>ShortcutBar_FindGadgetGroupButton 00611E70(gadget, group, place) (RET 0xC).</summary>
    public bool Find(EnbRenderObjectGadget gadget, out int group, out int place)
    {
        for (int i = 0; i < _contents1C.Length; i++)
        {
            if (_contents1C[i] != gadget) continue;
            (group, place) = (i / PlaceCount, i % PlaceCount);
            return true;
        }
        group = place = 0;
        return false;
    }

    /// <summary>ShortcutBar_SetCurrentGroup 00611F60(bank) (RET 4; decompile): there are as many banks to show as have something in them, and one behind the last of those; the number goes round them. Another one is heard, and its contents come into the places. The
    /// button works while there is more than one.</summary>
    public void SetGroup(int group) => SetGroup(group, true);

    /// <summary>Not in the original client: nothing lies in either bank, so there is one to show.</summary>
    internal bool IsEmpty => _counts34[0] == 0 && _counts34[1] == 0;

    internal void SetGroup(int group, bool isHeard)
    {
        var sort = new EnbLocalInterfaceSort(_window04);
        try
        {
            int shown = 1;
            for (int i = 0; i < GroupCount; i++) if (_counts34[i] != 0) shown = Math.Min(i + 2, GroupCount);
            group %= shown;
            if (group < 0) group += shown;
            if (Group4C != group)
            {
                Group4C = group;
                Toggle40.SetGroup(group);
                if (isHeard) EnbBridgeInterfaceMesh.PlaySound(group == 0 ? "bank_toggle_b_sn_1.wav\0"u8 : "bank_toggle_a_sn_1.wav\0"u8);
                _window04.Mesh84.Model1C!.Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
                for (int i = 0; i < PlaceCount; i++)
                {
                    Places10[i].SetTarget(GetContents(group, i));
                    SetTooltip(Places10[i]);
                }
            }
            Toggle40.SetEnabled(shown > 1);
        }
        finally { sort.Close(); }
    }

    /// <summary>00612430 (decompile), once a frame. A place the player holds is emptied when he drags its contents away (the drag moves, +0x10 is 2); before it moves it stays held.</summary>
    internal void Step()
    {
        foreach (var place in Places10) place.StepTarget();
        if (Active48 is not { } active) return;
        if (active.Bar78 != this) EnbRetailReport.ReportAssertionFailure(0x00B88DF0, File, 0x388);
        if (_window04.Client40?.Mouse1274.Drag2C is { } drag)
        {
            if (drag.State10 != EnbMouseDrag.Moves) return;
            Set(null, active.Button7C, -1, true);
        }
        Active48 = null;
    }

    /// <summary>006120E0(id) (RET 4; raw): its button shows the next bank. A key of a place is a press of the left button on its contents, at the middle of the picture, and letting it go a release: until then it counts as held. Not while the player cannot
    /// act, which is said. (Retail counts in +0x28 of the mouse meanwhile, which smouse.cpp does not read, and gives the client an event without a key, 00743380, which is nobody's.)</summary>
    internal bool OnAction(int id)
    {
        if (id == ToggleNumber44)
        {
            EnbBridgeInterfaceMesh.PlaySound("SR_generalclick04.wav\0"u8);
            SetGroup(Group4C + 1);
            return true;
        }
        if (_window04.View48?.AsClientView()?.Client4C?.GetSClient() is not { } client) return true;
        int pressed = id - PressNumber50, released = id - ReleaseNumber54;
        if ((uint)pressed < PlaceCount)
        {
            var place = Places10[pressed];
            if (place.Target64 is not { } target || place.KeyHeld6C) return true;
            if (client.IsPlayerIncapacitated())
            {
                fixed (byte* text = "Cannot perform action while incapacitated.\0"u8) client.AddChatMessage(0x11, text, false);
                return true;
            }
            place.BorrowLeftButton(false);
            Tell(target, default, 0x1000 | target.EventMask10 & 1);
            place.KeyHeld6C = true;
            place.ReturnLeftButton();
            return true;
        }
        if ((uint)released < PlaceCount && Places10[released] is { KeyHeld6C: true } held)
        {
            held.BorrowLeftButton(true);
            if (held.Target64 is { } target)
            {
                Tell(target, new EnbInputEvent { Flags = 0x1000 }, 0x1000 | target.EventMask10 & 4);
                Used?.Invoke(target);
            }
            held.KeyHeld6C = false;
            held.ReturnLeftButton();
            return true;
        }
        return false;
    }

    /// <summary>Not in the original client: the same press and release on what lies in that place of that bank, also when the other bank is shown. False: nothing does, or its key is held.</summary>
    public bool PressContents(int group, int place)
    {
        if (GetContents(group, place) is not { } target || Places10[place].KeyHeld6C && group == Group4C) return false;
        var holder = EnbGadget.StickyLeft;
        EnbGadget.StickyLeft = null;
        Tell(target, default, 0x1000 | target.EventMask10 & 1);
        EnbGadget.StickyLeft = target;
        Tell(target, new EnbInputEvent { Flags = 0x1000 }, 0x1000 | target.EventMask10 & 4);
        EnbGadget.StickyLeft = holder;
        return true;
    }

    /// <summary>Not in the original client: the release alone, for the action bar, which has said the press itself.</summary>
    internal void ReleaseContents(int group, int place)
    {
        if (GetContents(group, place) is not { } target) return;
        var holder = EnbGadget.StickyLeft;
        EnbGadget.StickyLeft = target;
        Tell(target, new EnbInputEvent { Flags = 0x1000 }, 0x1000 | target.EventMask10 & 4);
        EnbGadget.StickyLeft = holder;
        Used?.Invoke(target);
    }

    /// <summary>Not in the original client: the client has put something into that bank and shows it. Who hears of it says which one is seen, and with what sound.</summary>
    internal Action<int>? Shows;

    /// <summary>Not in the original client: hears of what was used, by its key or from the action bar.</summary>
    internal Action<EnbRenderObjectGadget>? Used;

    private static void Tell(EnbRenderObjectGadget target, EnbInputEvent e, uint events)
    {
        var at = target.GetTransform();
        target.OnEvent(ref e, at.M14, at.M24, events);
    }
}

/// <summary>The button that changes the bank of a bar (0x70 bytes, vtable 00AF7490, constructor 006125B0; ui_scut.cpp): the picture of the bank that is shown lies on it. Type: base +0x64, +0x70.</summary>
public sealed class EnbShortcutGroupToggle : EnbUiButtonGadget
{
    /// <summary>+0x64: the picture of each bank, counted.</summary>
    private readonly EnbRenderObjClass?[] _pictures64 = new EnbRenderObjClass?[EnbShortcutBar.GroupCount];
    /// <summary>+0x6C: the bank.</summary>
    public int Group6C { get; private set; }

    /// <summary>006125B0(which bar, mesh, layer) (RET 0xC; decompile): a picture that is not there is reported (line 0x3D2).</summary>
    public EnbShortcutGroupToggle(int bar, EnbBridgeInterfaceMesh mesh, in EnbRenderLayer layer) : base(null, in layer, 0x55, 4)
    {
        var part = mesh.FindSubObject($"bank_{bar}");
        SetObject(part);
        part?.ReleaseRef();
        for (int i = 0; i < _pictures64.Length; i++)
        {
            _pictures64[i] = mesh.FindSubObject($"bank_{bar}_{i}");
            if (_pictures64[i] is { } picture) picture.SetHidden(true);
            else EnbRetailReport.ReportFailIfTriggered(0x00B88E14, EnbShortcutBarWindow.File, 0x3D2);
        }
        SetGroup(Group6C);
    }

    /// <summary>vt+0 00612710 -&gt; 00612740.</summary>
    protected override void Destruct()
    {
        foreach (ref var picture in _pictures64.AsSpan())
        {
            picture?.ReleaseRef();
            picture = null;
        }
        base.Destruct();
    }

    /// <summary>vt+0x40 006127E0(on) (RET 4): with the picture.</summary>
    public override void SetEnabled(bool on)
    {
        _pictures64[Group6C]?.SetHidden(!on);
        base.SetEnabled(on);
    }

    /// <summary>ShortcutGroupToggle_SetCurrentGroupVisual 00612820(bank) (RET 4; decompile): no such bank is reported (lines 0x3EC, 0x3ED), and one without a picture (0x3F1).</summary>
    public void SetGroup(int group)
    {
        if ((uint)group >= (uint)_pictures64.Length)
        {
            EnbRetailReport.ReportFailIfTriggered(group < 0 ? 0x00B88E7Cu : 0x00B88E64u, EnbShortcutBarWindow.File, group < 0 ? 0x3EC : 0x3ED);
            return;
        }
        if (Group6C != group)
        {
            if (_pictures64[group] is not { } picture)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B88E50, EnbShortcutBarWindow.File, 0x3F1);
                return;
            }
            _pictures64[Group6C]?.SetHidden(true);
            Group6C = group;
            if ((Flags2C & 0x20) != 0) picture.SetHidden(false);
        }
        SetLocalizedTooltip("UI_SCUT\0"u8, group == 0 ? "GROUP_0\0"u8 : "GROUP_1\0"u8);
    }
}
