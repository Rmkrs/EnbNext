using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The event a gadget sends on the interface's signal map when it starts or stops to flash (FlashingGadgetEvent,
/// type descriptor 00B78FC0): the address of a variable with the gadget. Type: +0x4.</summary>
public struct EnbFlashingGadgetEvent
{
    /// <summary>+0: the gadget.</summary>
    public EnbGadget? Gadget;
}

/// <summary>The event DestroyGadget sends with the gadget as the key (type descriptor 00B8CA28). Type: +0x4.</summary>
public struct EnbDestroyGadgetEvent
{
    /// <summary>+0: the gadget.</summary>
    public EnbGadget? Gadget;
}

/// <summary>GadgetGroupToFrontEvent (type descriptor 00B794F0): a click brought a gadget's group in front of the other
/// groups; sent with the group as the key. Type: +0x4.</summary>
public struct EnbGadgetGroupToFrontEvent
{
    /// <summary>+0: the group.</summary>
    public nuint Group;
}

/// <summary>What a gadget's +0x18 points at: the window that takes its events. Only its vt+0x44 is called by the
/// gadget.</summary>
public interface IEnbGadgetListener
{
    /// <summary>vt+0x44(events, event, gadget) (0065F4B0).</summary>
    void OnGadgetEvent(uint events, ref EnbInputEvent e, EnbGadget gadget);
}

/// <summary>An argument of a localized tooltip's format: a number or a C text. Type: +0x4.</summary>
public readonly unsafe struct EnbTooltipArgument
{
    internal readonly int Number;
    internal readonly byte[]? Text;
    /// <summary>A C text that is read during the call.</summary>
    internal readonly byte* Place;
    public EnbTooltipArgument(byte* text) => Place = text;
    private EnbTooltipArgument(int number, byte[]? text) => (Number, Text) = (number, text);
    public static implicit operator EnbTooltipArgument(int number) => new(number, null);
    public static implicit operator EnbTooltipArgument(byte[] text) => new(0, text);
}

/// <summary>What a flashing gadget has at +0x20: a block of 0x10 bytes AllocateMemory gives 006603A0, fields of the gadget
/// here (its parts are managed render objects). Type: +0x10.</summary>
public struct EnbGadgetFlashBlock
{
    /// <summary>+0x20 is not 0.</summary>
    public bool Present;
    /// <summary>+0: the gadget's own render object, counted.</summary>
    public EnbRenderObjClass? Object0;
    /// <summary>+4: its clone (vt+8), the one that is in the scene and blinks.</summary>
    public EnbRenderObjClass? Object4;
    /// <summary>+8: the four arrows round the object, or none.</summary>
    public EnbUserClickIndicator? Indicator8;
    /// <summary>+0xC: the mouse has been on the gadget since the flash began.</summary>
    public bool Entered0C;
}

/// <summary>GadgetClass (0x30 bytes, vtable 00AF9AF0, 29 slots; ConstructGadgetBase 0065ED50; gadget.cpp): the base of
/// everything in a window that takes the mouse. Its two texts are on the retail heap; the object is managed. The slots
/// gadget.h leaves empty (0050A8C0..0050AAC0) answer 0. Type: +0x30.</summary>
public abstract unsafe class EnbGadget : IEnbViewInterfaceObject
{
    /// <summary>00B8C9F4: gadget.cpp.</summary>
    private const uint File = 0x00B8C9F4;

    private const uint FirstNumber = 0x8000, LastNumber = 0xFFFF;

    /// <summary>00B8C9E0 (0x8000 in the image): the next gadget's number. An event of a gadget has the low 16 bits of it as its key, so it must not come down to the keys of the keyboard: not as in retail, where the number only
    /// grows, and the gadgets made after the 32,768th share their numbers with keys (the click on one of them is then the key, and the key the click). Here the numbers begin anew behind 0xFFFF, without those that a gadget still has.</summary>
    public static uint NextNumber = FirstNumber;
    private static readonly ulong[] s_numbers = new ulong[(LastNumber - FirstNumber + 1) / 64];

    private static uint TakeNumber()
    {
        uint number = NextNumber;
        for (uint tries = FirstNumber; tries <= LastNumber; tries++)
        {
            number = NextNumber;
            NextNumber = number >= LastNumber ? FirstNumber : number + 1;
            ref ulong taken = ref s_numbers[(number - FirstNumber) / 64];
            if ((taken & 1ul << (int)(number % 64)) != 0) continue;
            taken |= 1ul << (int)(number % 64);
            break;
        }
        return number;
    }
    /// <summary>00BE5F24: the gadget that holds the left button.</summary>
    public static EnbGadget? StickyLeft;
    /// <summary>00BE5F28: the gadget that holds the right button.</summary>
    public static EnbGadget? StickyRight;
    /// <summary>00BE5F2C: the gadget whose event ran last in this step.</summary>
    public static EnbGadget? EventGadget;
    /// <summary>00BE5F30: the front gadget under the mouse.</summary>
    public static EnbGadget? FrontGadget;
    /// <summary>00BE5F34: the events <see cref="EventGadget"/> got.</summary>
    public static uint EventFlags;
    /// <summary>00BE5EB0: the event of the last step.</summary>
    public static EnbInputEvent LastEvent;
    /// <summary>00BE5E98: the vector the next step fills with the gadgets under the mouse; it changes places with the
    /// manager's.</summary>
    private static EnbStdVector<EnbGadget> s_underMouse = new();
    /// <summary>00BE5EC4: the name <see cref="SetName"/> got last (a C text).</summary>
    private static readonly byte[] s_lastName = new byte[0x20];
    /// <summary>00BE5F38: how often in a row.</summary>
    private static int s_nameNumber;
    /// <summary>00BE5F10: tooltip.ini.</summary>
    private static readonly EnbIniClass s_tooltips = new();
    /// <summary>For tests: the next one reads tooltip.ini again.</summary>
    internal static void ForgetTooltips() => s_tooltips.Clear();

    /// <summary>+4: the gadget's number; its low word goes into an event.</summary>
    public readonly uint Number04;
    /// <summary>+8: its group in the list, the key of the group event: the window's address in retail (a window gives its
    /// +0x78: 00541550, 006871D0 and 00686990), the window's key (<see cref="EnbSignalMap.NewKey"/>) here; 0 none
    /// (InventoryTransaction_Start 00690AA0 gives 0).</summary>
    public nuint Group08;
    /// <summary>+0xC: its place in the drawing order.</summary>
    public int Sort0C;
    /// <summary>+0x10: the mouse events it takes.</summary>
    public uint EventMask10;
    /// <summary>+0x14: the tooltip, a C text on the retail heap.</summary>
    public byte* Tooltip14;
    /// <summary>+0x18: who gets its events (vt+0x48 sets it).</summary>
    public IEnbGadgetListener? Listener18;
    /// <summary>+0x20.</summary>
    public EnbGadgetFlashBlock Flash20;
    /// <summary>+0x24: the name, a C text on the retail heap.</summary>
    public byte* Name24;
    /// <summary>+0x28: the time left for a double click.</summary>
    public float DoubleClick28;
    /// <summary>+0x2C: 1 double click, 2 in a list, 4 under the mouse, 8 the first enabled one under it, 0x10 the front one
    /// under it, 0x20 enabled, 0x80 its tooltip changed, 0x200 destroyed, 0x400 no flash (006603A0), 0x800 it flashes on
    /// after the mouse left, 0x1000 in the front group and 0x2000 in the rear one, for every window.</summary>
    public uint Flags2C;
    /// <summary>The key of this gadget on the signal map, its address in retail; given back when it is destroyed. (A derived class is
    /// larger in retail, so which later object gets the address again can differ.)</summary>
    public readonly nuint SignalKey = EnbSignalMap.NewKey(0x30);
    /// <summary>+0 is the base's vtable again: the destructor 0065EE60 ran. A step of the input can still come by such a gadget.</summary>
    private bool _baseSlots;
    /// <summary>It went away: nothing is under the mouse there.</summary>
    internal bool IsGone => _baseSlots;

    /// <summary>0065ED50(events): the next number; +8, +0xC, +0x14..+0x28 0; the flags' low 14 bits 0x20. The bits above
    /// keep what the memory held (0 here).</summary>
    protected EnbGadget(uint eventMask)
    {
        Number04 = TakeNumber();
        EventMask10 = eventMask;
        Flags2C = 0x20;
    }

    // ---- the slots ----

    /// <summary>vt+0 0065EDD0 -&gt; 0065EE60, the destructor: not marked destroyed is asserted ("Destroyed" 00B8C9E8, line
    /// 0x97); the tooltip and the name freed. A derived class releases its own parts first.</summary>
    protected virtual void Destruct()
    {
        if (!_baseSlots) s_numbers[(Number04 - FirstNumber) / 64] &= ~(1ul << (int)(Number04 % 64));
        _baseSlots = true;
        if ((Flags2C & 0x200) == 0) EnbRetailReport.ReportAssertionFailure(0x00B8C9E8, File, 0x97);
        EnbRetailHeap.FreeMemory(Tooltip14);
        Tooltip14 = null;
        EnbRetailHeap.FreeMemory(Name24);
        Name24 = null;
    }

    /// <summary>vt+4 0065EF90: called before the destructor.</summary>
    public virtual void OnDestroy() { }
    /// <summary>vt+8 0050A8C0: this as a gadget that is a render object, or none.</summary>
    public virtual EnbRenderObjectGadget? AsRenderObjectGadget() => null;
    /// <summary>vt+0xC 0050A8E0: this as a proxy with a picture, or none.</summary>
    public virtual EnbPictureProxyGadget? AsPictureProxy() => null;
    /// <summary>vt+0x10 0050A900.</summary>
    public virtual int Slot10() => 0;
    /// <summary>vt+0x14 0050A920: this as a place of the shortcut bar, or none.</summary>
    public virtual EnbShortcutGadget? AsShortcut() => null;
    /// <summary>vt+0x18 0050A940.</summary>
    public virtual int Slot18() => 0;

    /// <summary>Not in the original client: it stands for space itself or for the room of a station, and has the mouse also while the player has hidden the interface (<see cref="EnbOwnInterface.IsHidden"/>).</summary>
    internal virtual bool IsOfSpace => false;
    /// <summary>vt+0x1C 0050A960.</summary>
    public virtual int Slot1C() => 0;
    /// <summary>vt+0x20 0050A980 (RET 4).</summary>
    public virtual void Slot20(uint value) { }
    /// <summary>vt+0x24 0050A9A0(position, frame, with arrows) (RET 0xC): the render object that flashes, its place and its
    /// animation's frame. Not counted for the caller.</summary>
    public virtual EnbRenderObjClass? GetFlashObject(ref System.Numerics.Vector3 position, ref float frame, bool arrows) => null;
    /// <summary>vt+0x28 0050A9C0(layer) (RET 4): the scene and the camera of its window's view (00687360).</summary>
    public virtual void SetView(ref readonly EnbRenderLayer layer) { }

    /// <summary>vt+0x2C 0065F4B0(event, x, y, events) (RET 0x10): the listener's vt+0x44(events, event, this); the event's key
    /// = this gadget's number; 00BE5F34 / 00BE5F2C = the events and this; true.</summary>
    public virtual bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        Listener18?.OnGadgetEvent(events, ref e, this);
        e.Key = (ushort)Number04;
        EventFlags = events;
        EventGadget = this;
        return true;
    }

    /// <summary>vt+0x30: (x, y) is on the gadget (pure in the base: 009CCD10, 0).</summary>
    public virtual bool HitTest(float x, float y) => false;

    /// <summary>vt+0x34 0065F500(event, x, y, events) (RET 0x10; raw): with double-click time left, the frame's time off it,
    /// not below 0. The events the gadget takes (+0x10). A left press: time left -&gt; the double-click flag and no time, else
    /// the flag off and 0.5 s. Any event left: vt+0x2C, else false.</summary>
    public virtual bool HandleInput(ref EnbInputEvent e, float x, float y, uint events)
    {
        events &= EventMask10;
        if (DoubleClick28 > 0f)
        {
            float left = DoubleClick28 - (float)FrameMilliseconds() * 0.001f;
            if (0f > left) left = 0f;
            DoubleClick28 = left;
        }
        if ((events & 1) != 0) CountClick();
        return events != 0 && OnEvent(ref e, x, y, events);
    }

    /// <summary>vt+0x40 0065F640(on): the flag 0x20. Off: no longer the holder of a mouse button, and the flash
    /// ends.</summary>
    public virtual void SetEnabled(bool on) => SetEnabledBase(on);

    /// <summary>The same for a gadget whose own calls it past the class between (0058E6F0).</summary>
    protected void SetEnabledBase(bool on)
    {
        Flags2C = (on ? 0x20u : 0u) | Flags2C & 0xFFFFFFDF;
        if (on) return;
        if (StickyLeft == this) StickyLeft = null;
        if (StickyRight == this) StickyRight = null;
        StopFlash();
    }
    /// <summary>vt+0x48 0050AA40.</summary>
    public virtual void SetListener(IEnbGadgetListener? listener) => Listener18 = listener;

    /// <summary>vt+0x54 006600F0(manager, group): the group, then into the manager's list (00661700) and the flag 2. No
    /// manager: reported ("!manager" 00B7D218, line 0x2E4).</summary>
    public virtual void AddToList(EnbGadgetListManager? manager, nuint group)
    {
        if (manager is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x2E4);
            return;
        }
        Group08 = group;
        manager.Add(this);
        Flags2C |= 2;
    }

    /// <summary>vt+0x58 00660140(manager): out of the list (006617E0), no group, the flag 2 off, and no longer the holder of
    /// a button or of the last event. No manager: reported (line 0x2EC).</summary>
    public virtual void RemoveFromList(EnbGadgetListManager? manager)
    {
        if (manager is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x2EC);
            return;
        }
        manager.Remove(this);
        Group08 = 0;
        Flags2C &= 0xFFFFFFFD;
        if (StickyLeft == this) StickyLeft = null;
        if (StickyRight == this) StickyRight = null;
        if (EventGadget == this)
        {
            EventGadget = null;
            EventFlags = 0;
        }
    }

    /// <summary>vt+0x5C 0050AAA0.</summary>
    public virtual uint GetNumber() => Number04;
    /// <summary>vt+0x60 0050AAC0.</summary>
    public virtual bool IsEnabled() => (Flags2C >> 5 & 1) != 0;
    // As a window's model has it in its list of buttons (005B9A20): the same two slots.
    int IEnbViewInterfaceObject.Slot5C() => (int)GetNumber();
    void IEnbViewInterfaceObject.Slot40(bool flag) => SetEnabled(flag);

    /// <summary>vt+0x64 006602F0(box): all 0.</summary>
    public virtual void GetBox(out EnbAABoxClass box) => box = default;

    /// <summary>vt+0x68 006601E0 (raw): this holds the button whose event runs (00BE5F34: 0x10 or any of 0xF0 the right one,
    /// before that any of 0xF the left one). Neither: false. One holds it already: asserted (00B8CAE4, line 0x309), nobody
    /// holds it then, false.</summary>
    public virtual bool Capture()
    {
        bool right = (EventFlags & 0x10) != 0;
        if (!right && (EventFlags & 0xF) == 0)
        {
            if ((EventFlags & 0xF0) == 0) return false;
            right = true;
        }
        ref var sticky = ref right ? ref StickyRight : ref StickyLeft;
        if (sticky is not null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B8CAE4, File, 0x309);
            sticky = null;
            return false;
        }
        sticky = this;
        return true;
    }

    /// <summary>vt+0x6C 00660250 (raw): the button let go, chosen as in <see cref="Capture"/> with 0x40 for 0x10. Another
    /// gadget holds it: asserted (00B8CB48, line 0x325; the line 00B8CAF8 for DebugLogInfo after it is left out: the port has no
    /// DebugLogInfo).</summary>
    public virtual void ReleaseCapture()
    {
        bool right = (EventFlags & 0x40) != 0;
        if (!right && (EventFlags & 0xF) == 0)
        {
            if ((EventFlags & 0xF0) == 0) return;
            right = true;
        }
        ref var sticky = ref right ? ref StickyRight : ref StickyLeft;
        if (sticky == this) sticky = null;
        else if (sticky is not null) EnbRetailReport.ReportAssertionFailure(0x00B8CB48, File, 0x325);
    }

    /// <summary>vt+0x70 006602C0: vt+0x6C of both holders.</summary>
    public virtual void ReleaseAllCaptures() => ReleaseCaptures();

    // ---- the functions ----

    /// <summary>006602C0 (thunk 0040D805).</summary>
    public static void ReleaseCaptures()
    {
        StickyLeft?.ReleaseCapture();
        StickyRight?.ReleaseCapture();
    }

    /// <summary>DestroyGadget 0065EED0 (thunk 004050DD): none: reported ("!del_me" 00B8CA50, line 0xA2). The destroy event with the gadget as the
    /// key, vt+0x40(0), the flag 0x200, vt+4, vt+0(1).</summary>
    public static void Destroy(EnbGadget? gadget)
    {
        if (gadget is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CA50, File, 0xA2);
            return;
        }
        var e = new EnbDestroyGadgetEvent { Gadget = gadget };
        EnbSignalMap.Interface.Emit(gadget.SignalKey, gadget, ref e);
        gadget.SetEnabled(false);
        gadget.Flags2C |= 0x200;
        gadget.OnDestroy();
        // Destroyed once before: the key is back already and may be another object's.
        bool gone = gadget._baseSlots;
        gadget.Destruct();
        if (!gone) EnbSignalMap.FreeKey(gadget.SignalKey);
    }

    private static uint FrameMilliseconds()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        return dx8.TextureClock - dx8.PreviousTextureClock;
    }

    /// <summary>00660960 (and inline in 0065F500): time left -&gt; the double-click flag and no time; else the flag off and
    /// 0.5 s.</summary>
    public void CountClick()
    {
        if (DoubleClick28 > 0f)
        {
            DoubleClick28 = 0f;
            Flags2C |= 1;
            return;
        }
        DoubleClick28 = 0.5f;
        Flags2C &= 0xFFFFFFFE;
    }

    /// <summary>00660940: the last click was a double one.</summary>
    public bool IsDoubleClick() => (Flags2C & 1) != 0;

    /// <summary>0065FFA0(sort).</summary>
    public void SetSort(int sort) => Sort0C = sort;

    /// <summary>0065FFC0(offset, other): the sort of the other (this without one) + the offset.</summary>
    public void SetSortFrom(int offset, EnbGadget? other) => Sort0C = (other ?? this).Sort0C + offset;

    /// <summary>0065FFF0(on): the front group for every window (0x1000). In a list, or in the rear group: reported ("InList"
    /// 00B8CAC8, 0x2D6; "LastSortGroup" 00B8CAB8, 0x2D7) and unchanged.</summary>
    public void SetFirstSortGroup(bool on)
    {
        if ((Flags2C & 2) != 0) EnbRetailReport.ReportFailIfTriggered(0x00B8CAC8, File, 0x2D6);
        else if ((Flags2C & 0x2000) != 0) EnbRetailReport.ReportFailIfTriggered(0x00B8CAB8, File, 0x2D7);
        else Flags2C = (on ? 0x1000u : 0u) | Flags2C & 0xFFFFEFFF;
    }

    /// <summary>00660070(on): the rear group (0x2000), reported at 0x2DD and ("FirstSortGroup" 00B8CAD0) 0x2DE.</summary>
    public void SetLastSortGroup(bool on)
    {
        if ((Flags2C & 2) != 0) EnbRetailReport.ReportFailIfTriggered(0x00B8CAC8, File, 0x2DD);
        else if ((Flags2C & 0x1000) != 0) EnbRetailReport.ReportFailIfTriggered(0x00B8CAD0, File, 0x2DE);
        else Flags2C = (on ? 0x2000u : 0u) | Flags2C & 0xFFFFDFFF;
    }

    // ---- the texts ----

    /// <summary>A C text on the retail heap.</summary>
    public static ReadOnlySpan<byte> TextOf(byte* text) => MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);

    private static ReadOnlySpan<byte> Cut(ReadOnlySpan<byte> text)
    {
        int end = text.IndexOf((byte)0);
        return end < 0 ? text : text[..end];
    }

    private static bool IsNull(ReadOnlySpan<byte> text) => Unsafe.IsNullRef(ref MemoryMarshal.GetReference(text));

    /// <summary>DuplicateCString 009D05B0: AllocateMemory(length + 1), the text and its 0.</summary>
    private static byte* Duplicate(ReadOnlySpan<byte> text)
    {
        text = Cut(text);
        byte* copy = (byte*)EnbRetailHeap.AllocateMemory((uint)(text.Length + 1));
        text.CopyTo(new Span<byte>(copy, text.Length));
        copy[text.Length] = 0;
        return copy;
    }

    /// <summary>0065F2D0(text): the tooltip itself; none or an empty one clears it. The flag 0x80 either way.</summary>
    public void SetTooltip(ReadOnlySpan<byte> text)
    {
        if (Tooltip14 != null)
        {
            EnbRetailHeap.FreeMemory(Tooltip14);
            Tooltip14 = null;
        }
        if (Cut(text).Length != 0) Tooltip14 = Duplicate(text);
        Flags2C |= 0x80;
    }

    /// <summary>0065F320.</summary>
    public byte* GetTooltip() => Tooltip14;

    /// <summary>In 0065EFB0: the text of tooltip.ini with its arguments, into 0x400 bytes, or as it lies in the file.</summary>
    internal static ReadOnlySpan<byte> Localized(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, Span<byte> into, params ReadOnlySpan<EnbTooltipArgument> arguments)
    {
        if (!s_tooltips.IsLoaded)
            s_tooltips.LoadFile(EnbClientGameObject.Files!, "tooltip.ini");
        into.Clear();
        // 009CB1A0's strdup of the entry is read here where it lies; the CRT block is freed again in the same call.
        if (!IsNull(key) && s_tooltips.FindEntry(Cut(section), Cut(key)) is { } entry)
        {
            Fill(into, Cut(entry.Value), arguments);
            return into[0] != 0 ? into : Cut(entry.Value);
        }
        Span<byte> missing = stackalloc byte[0x400];
        missing.Clear();
        var none = new EnbCrtSnprintf(missing[..0x3FF], "ToolTip [%s]:%s not found!"u8);
        none.Str(Cut(section));
        none.Str(Cut(key), IsNull(key));
        none.End();
        if (IsNull(key))
        {
            EnbRetailReport.ReportAssertionFailure(0x00B8CA5C, File, 0xF9);
            missing.CopyTo(into);
        }
        else Fill(into, Cut(missing), arguments);
        return into;
    }

    /// <summary>The same as a text of its own, for Next's own windows.</summary>
    internal static string LocalizedText(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, params ReadOnlySpan<EnbTooltipArgument> arguments)
    {
        Span<byte> into = stackalloc byte[0x400];
        return System.Text.Encoding.Latin1.GetString(Cut(Localized(section, key, into, arguments)));
    }

    private static void Fill(Span<byte> into, ReadOnlySpan<byte> text, ReadOnlySpan<EnbTooltipArgument> arguments)
    {
        var format = new EnbCrtSnprintf(into[..0x3FF], text);
        foreach (ref readonly var argument in arguments)
        {
            if (argument.Place != null) format.Str(TextOf(argument.Place));
            else if (argument.Text is { } words) format.Str(Cut(words));
            else format.Int(argument.Number);
        }
        format.End();
    }

    /// <summary>SetLocalizedTooltip 0065EFB0(gadget, section, key, ...) (cdecl; thunk 004057DB): no section: the tooltip
    /// cleared, with the flag 0x80 when there was one. Else a gadget without a name gets "section_key"
    /// (<see cref="SetName"/>); tooltip.ini read when it is not loaded; the entry's text ("ToolTip [section]:key not found!"
    /// without one) formatted with the arguments into 0x3FF bytes, or itself when that gives nothing. No key: asserted
    /// ("newtip" 00B8CA5C, line 0xF9) and the not-found text. The same text as before is dropped again; a new one replaces the old
    /// and sets 0x80.</summary>
    public void SetLocalizedTooltip(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, params ReadOnlySpan<EnbTooltipArgument> arguments)
    {
        if (IsNull(section))
        {
            if (Tooltip14 == null) return;
            EnbRetailHeap.FreeMemory(Tooltip14);
            Tooltip14 = null;
            Flags2C |= 0x80;
            return;
        }
        if (Name24 == null)
        {
            Span<byte> name = stackalloc byte[0x20];
            name.Clear();
            var format = new EnbCrtSnprintf(name[..0x1F], "%s_%s"u8);
            format.Str(Cut(section));
            format.Str(Cut(key), IsNull(key));
            format.End();
            SetName(name);
        }
        Span<byte> buffer = stackalloc byte[0x400];
        byte* tip = Duplicate(Localized(section, key, buffer, arguments));
        if (Tooltip14 != null && TextOf(Tooltip14).SequenceEqual(TextOf(tip)))
        {
            EnbRetailHeap.FreeMemory(tip);
            return;
        }
        EnbRetailHeap.FreeMemory(Tooltip14);
        Tooltip14 = tip;
        Flags2C |= 0x80;
    }

    /// <summary>0065F340(gadget, format, ...) (cdecl; raw; thunk 0040556A), the format already applied by the caller: nothing for none or an
    /// empty one. At most 0x1F bytes of it, then "_%d" (00B80580) of a counter that starts again when the text is not the
    /// one of the call before. (Retail's stack buffer has 0x24 bytes, so a cut text with a number of four digits
    /// writes over its frame; here the name is as long as it gets.)</summary>
    public void SetName(ReadOnlySpan<byte> text)
    {
        text = Cut(text);
        if (text.Length == 0) return;
        if (Name24 != null) EnbRetailHeap.FreeMemory(Name24);
        Name24 = null;              // not in retail: without memory for the new one nobody frees the old one again
        if (text.Length > 0x1F) text = text[..0x1F];
        Span<byte> name = stackalloc byte[0x30];
        name.Clear();
        text.CopyTo(name);
        if (!Cut(s_lastName).SequenceEqual(text))
        {
            s_nameNumber = 0;
            s_lastName.AsSpan().Clear();
            text.CopyTo(s_lastName);
        }
        var number = new EnbCrtSnprintf(name[text.Length..], "_%d"u8);
        number.Int(s_nameNumber++);
        number.End();
        Name24 = Duplicate(name);
    }

    // ---- the flash ----

    private void SendFlash()
    {
        var e = new EnbFlashingGadgetEvent { Gadget = this };
        EnbSignalMap.Interface.Emit(0, null, ref e);
    }

    /// <summary>006607D0 (and inline in 0065F640, 0065F780, 006603A0 and 006609A0): a flash ends: the clone out of the
    /// scene (vt+0x38), the block released (00660320: the object, the clone, the arrows) and freed, then the flash event
    /// with the key 0.</summary>
    public void StopFlash()
    {
        if (!Flash20.Present) return;
        Flash20.Object4!.RemoveFromScene();
        Flash20.Object0?.ReleaseRef();
        Flash20.Object0 = null;
        Flash20.Object4?.ReleaseRef();
        Flash20.Object4 = null;
        Flash20.Indicator8?.Destroy();
        Flash20 = default;
        SendFlash();
    }

    /// <summary>006603A0(with arrows, view) (thunk 004170A3, RET 8; raw). The object of vt+0x24 (none with the flag 0x400). A flash of the
    /// same object goes on; one of another ends (still a block after that is asserted, "!Flash" 00B8CB5C, line 0x360). Then, with the local
    /// interface sort of the object's scene open: a block with the object (counted) and its clone, the clone's
    /// first pass made additive (00496620). A clone without a mesh, and no arrows asked: the flash ends at once.
    /// Else the clone one sort level in front of the object (004967F0), its materials its own, the object's animation at
    /// that frame, into the object's scene; the arrows (0x3C object) when asked and when the view takes them; the flash event; the first step.</summary>
    public void StartFlash(bool arrows, IEnbGadgetView? view)
    {
        float frame = 0f;
        System.Numerics.Vector3 position = default;
        var robj = (Flags2C & 0x400) == 0 && !_baseSlots ? GetFlashObject(ref position, ref frame, arrows) : null;
        if (Flash20.Present)
        {
            if (robj == Flash20.Object0) return;
            StopFlash();
            if (Flash20.Present) EnbRetailReport.ReportAssertionFailure(0x00B8CB5C, File, 0x360);
        }
        // Not in the original client: what is in no scene does not flash. Retail reads through the null; there the cockpit is never out of its scene (EnbMeshWindow.SetUnseen).
        if (robj?.PeekScene() is not { } scene) return;
        var sort = new EnbLocalInterfaceSort(robj);
        Flash20 = new EnbGadgetFlashBlock { Present = true, Object4 = robj.Clone() };
        robj.AddRef();
        Flash20.Object0 = robj;
        if (!EnbRenderObjFunctions.MakeFirstPassAdditive(Flash20.Object4) && !arrows)
        {
            StopFlash();
        }
        else
        {
            EnbRenderObjFunctions.AdjustSortLevel(Flash20.Object4, -1, Flash20.Object0);
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Flash20.Object4, false);
            if (robj.PeekAnimation() is { } anim) Flash20.Object4!.SetAnimation(anim, frame, 0);
            Flash20.Object4!.AddToScene(scene);
            if (arrows)
            {
                Flash20.Indicator8 = new EnbUserClickIndicator();
                if (!Flash20.Indicator8.Show(view))
                {
                    Flash20.Indicator8?.Destroy();
                    Flash20.Indicator8 = null;
                }
            }
            SendFlash();
            StepFlash();
        }
        sort.Close();
    }

    /// <summary>006608F0: the clone takes the object's transform (vt+0x4C, vt+0x50).</summary>
    public void FollowFlashObject()
    {
        if (!Flash20.Present || Flash20.Object4 is null || Flash20.Object0 is not { } robj) return;
        robj.ValidateTransform();
        Flash20.Object4.SetTransform(robj.Transform);
    }

    /// <summary>006609A0 (thunk 00417AA3; raw): a frame of the flash. No block: reported ("!Flash" 00B8CB5C, line 0x40C).
    /// <para>On the gadget (the flags 4 and 8): the first time full brightness is set, then it stays. Not on it: once
    /// entered, the flash ends, or with the flag 0x800 it goes on as if never entered. Else the brightness goes 1..0..1
    /// over each second: t = ms % 1000 * 0.001f - 0.5f; below 0 (or unordered) t * -2, else t + t.</para>
    /// <para>The object of vt+0x24 again: another one, or the first texture of the clone is not the object's: the flash
    /// starts anew. The clone moves when the place is not its translation; the arrows close in on its bounding sphere; the
    /// brightness goes into the emissive colour of its materials (00496110), or, without any, below 0.5 it is hidden.</para></summary>
    public void StepFlash()
    {
        if (!Flash20.Present)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CB5C, File, 0x40C);
            return;
        }
        if (Flash20.Object0!.PeekScene() is null)
        {
            StopFlash(); // Not in the original client: it was taken out of the scene, and its clone goes too
            return;
        }
        float bright = 1f;
        bool set = true;
        if ((Flags2C & 0xC) == 0xC)
        {
            if (Flash20.Entered0C) set = false;
            else Flash20.Entered0C = true;
        }
        else
        {
            if (Flash20.Entered0C)
            {
                if ((Flags2C & 0x800) != 0) Flash20.Entered0C = false;
                else StopFlash();
                return;
            }
            float t = (float)((float)(EnbTimerOrigin.GetMilliseconds() % 1000) * 0.001f) - 0.5f;
            bright = !(t >= 0f) ? t * -2f : t + t;
        }

        float frame = 0f;
        System.Numerics.Vector3 position = default;
        var robj = GetFlashObject(ref position, ref frame, Flash20.Indicator8 is not null);
        if (robj != Flash20.Object0
            || EnbRenderObjFunctions.GetTexture(Flash20.Object4, 0) != EnbRenderObjFunctions.GetTexture(robj, 0))
        {
            StopFlash();
            if (robj is null) return;
            StartFlash(false, null);
            if (!Flash20.Present) return;
        }
        var clone = Flash20.Object4!;
        clone.ValidateTransform();
        float x = clone.Transform.M14, y = clone.Transform.M24, z = clone.Transform.M34;
        if (position.X < x || position.X > x || position.Y < y || position.Y > y || position.Z < z || position.Z > z)
            clone.SetPosition(position);
        Flash20.Indicator8?.Step(clone.GetBoundingSphere());
        if (set && !EnbEffectMaterials.SetEmissiveRecursive(clone, bright, bright, bright)) clone.SetHidden(!(bright >= 0.5f));
    }

    // ---- the input ----

    /// <summary>0065F780(manager) -&gt; the event (cdecl; raw; thunk 004107E9), once a frame: the events of the input
    /// queue up to the first that is not a middle button (0x10, 0x11, 0x12); none: the mouse's place. It is 00BE5EB0 then, and its
    /// place clamped to 0..1 is what the gadgets see.
    /// <para>The mouse events: a left press 1, release 4, held 2, not held 8; the right button the same shifted by 4; the
    /// wheel 0x1000; any other key 0x100; with shift 0x200, control 0x400, alt 0x800. The held bits only without a
    /// key or with a button's.</para>
    /// <para>The gadget that holds a button (left before right; press and release, then held, then not held) gets the
    /// event first and is the taker as long as it holds the button. Then every gadget of the manager, front group first (a
    /// gadget is left before it runs, so it may go away; one that went away before its turn has the base's slots: not hit, no flash): a flash's step; on it: into the new list of gadgets under the
    /// mouse, the flags 4, 0x10 (front one) and 8 (first enabled one without a taker); that one, when it was the front one in the last
    /// step too, starts to flash. Without a taker an enabled one gets vt+0x34; what takes the event starts to flash, or ends its flash. Not
    /// on it: the flag 4 off, and a key goes to it when it takes 0x100.</para>
    /// <para>Last the new list becomes the manager's, and a press, a key or the wheel brings the taker's group to the front, with
    /// the event for its window when it was not there.</para></summary>
    public static EnbInputEvent RunInput(EnbGadgetListManager manager)
    {
        LetGoElsewhere.Clear();
        EventGadget = null;
        EventFlags = 0;
        EnbOwnInterface.Ask(manager);
        EnbInputHandlers.Settle();
        bool more = EnbInputHandlers.PeekEvent(out var e);
        while (more)
        {
            EnbInputHandlers.GetEvent(out e);
            bool taken = EnbOwnSmallMenus.Take(in e, manager) || EnbOwnInterface.Take(in e);
            if (!taken && e.Key is not (0x10 or 0x11 or 0x12)) break;
            if (taken && IsKeyLetGo(in e)) LetGoElsewhere.Add(e);
            more = EnbInputHandlers.PeekEvent(out e);
        }
        if (e.Key == 0)
        {
            e.Flags = 0;
            EnbInputHandlers.GetMousePosition(out e.X, out e.Y);
            e.Time = 0;
        }
        LastEvent = e;
        float x = Clamp01(e.X), y = Clamp01(e.Y);
        uint events = EventsOf(e);
        // Not in the original client: what is under the mouse there is not the client's, and what Next has a window of its own for is not either.
        bool covered = EnbOwnInterface.HasMouse || EnbOwnSmallMenus.HasMouse;

        bool first = false, front = false;
        EnbGadget? taker = null, holder = null;
        ref var sticky = ref Unsafe.NullRef<EnbGadget?>();
        if ((events & 5) != 0 && StickyLeft is not null) sticky = ref StickyLeft;
        else if ((events & 0x50) != 0 && StickyRight is not null) sticky = ref StickyRight;
        else if ((events & 2) != 0 && StickyLeft is not null) sticky = ref StickyLeft;
        else if ((events & 0x20) != 0 && StickyRight is not null) sticky = ref StickyRight;
        else if ((events & 8) != 0 && StickyLeft is not null) sticky = ref StickyLeft;
        else if ((events & 0x80) != 0 && StickyRight is not null) sticky = ref StickyRight;
        if (!Unsafe.IsNullRef(ref sticky))
        {
            holder = sticky;
            float ownX = x, ownY = y;
            EnbOwnClassicLayout.ToWindow(holder!.Group08, ref ownX, ref ownY);
            holder.HitTest(ownX, ownY);
            sticky!.HandleInput(ref e, ownX, ownY, events);
            if (sticky is not null)
            {
                taker = sticky;
                first = front = true;
            }
        }

        s_underMouse.Erase(0, s_underMouse.Count);
        var frontBefore = FrontGadget;
        FrontGadget = null;
        var at = new EnbGadgetIterator(manager);
        while (at.Current() is { } gadget)
        {
            at.Next();
            if (gadget.Flash20.Present) gadget.StepFlash();
            if (gadget == holder) continue;
            bool replaced = EnbOwnInterface.Replaces(gadget.Group08);
            float ownX = x, ownY = y;
            EnbOwnClassicLayout.ToWindow(gadget.Group08, ref ownX, ref ownY);
            if (gadget._baseSlots || covered && !(EnbOwnInterface.IsHidden && gadget.IsOfSpace) || replaced || !gadget.HitTest(ownX, ownY))
            {
                gadget.Flags2C &= 0xFFFFFFFB;
                if (taker is null && (gadget.EventMask10 & events & 0x100) != 0 && (gadget.Flags2C & 0x20) != 0 && (!replaced || EnbOwnInterface.Hears(gadget))
                    && gadget.HandleInput(ref e, ownX, ownY, events)) taker = gadget;
                continue;
            }
            s_underMouse.PushBack(gadget);
            gadget.Flags2C |= 4;
            if (!front)
            {
                front = true;
                gadget.Flags2C |= 0x10;
                FrontGadget = gadget;
            }
            else gadget.Flags2C &= 0xFFFFFFEF;
            gadget.Flags2C &= 0xFFFFFFF7;
            if (taker is not null || (gadget.Flags2C & 0x20) == 0) continue;
            if (!first)
            {
                first = true;
                gadget.Flags2C |= 8;
                if (frontBefore == gadget && !gadget.Flash20.Present) gadget.StartFlash(false, null);
            }
            if (!gadget.HandleInput(ref e, ownX, ownY, events)) continue;
            taker = gadget;
            if (gadget.Flash20.Present) gadget.StopFlash();
            else gadget.StartFlash(false, null);
        }

        // A line that is typed in has made the event its own.
        if (IsKeyLetGo(in LastEvent) && e.Key != LastEvent.Key) LetGoElsewhere.Add(LastEvent);
        (manager.UnderMouse3C, s_underMouse) = (s_underMouse, manager.UnderMouse3C);
        if (taker is not null && (events & 0x1111) != 0 && manager.BringToFront(taker.Group08))
        {
            var toFront = new EnbGadgetGroupToFrontEvent { Group = taker.Group08 };
            EnbSignalMap.Interface.Emit(taker.Group08, null, ref toFront);
        }
        return e;
    }

    /// <summary>Not in the original client: the keys whose release went to a line or a window in the last <see cref="RunInput"/>, and to nobody else. Who was told that one of them is held has to hear of it (<see cref="EnbSClient.HandleEvent"/>).</summary>
    internal static readonly List<EnbInputEvent> LetGoElsewhere = [];

    private static bool IsKeyLetGo(in EnbInputEvent e) => (e.Flags & 0x1000) != 0 && e.Key is > 4 and < 0x100;

    private static float Clamp01(float v) => !(v >= 0f) ? 0f : v > 1f ? 1f : v;

    private static uint EventsOf(in EnbInputEvent e)
    {
        uint events = 0;
        if (e.Key != 0)
        {
            events = e.Key switch
            {
                1 => (e.Flags & 0x1000) != 0 ? 4u : 1u,
                2 => (e.Flags & 0x1000) != 0 ? 0x40u : 0x10u,
                0x101 or 0x102 => 0x1000,
                _ => 0x100,
            };
            if ((e.Flags & 0x100) != 0) events |= 0x200;
            if ((e.Flags & 0x200) != 0) events |= 0x400;
            if ((e.Flags & 0x400) != 0) events |= 0x800;
            if (e.Key is not (1 or 2 or 0x10 or 0x11 or 0x12)) return events;
        }
        events |= EnbInputHandlers.KeyboardQuery(1, 0) ? 2u : 8u;
        events |= EnbInputHandlers.KeyboardQuery(2, 0) ? 0x20u : 0x80u;
        return events;
    }

    /// <summary>Not in the original client: what an item is let go on that a window of Next's held. While such a window has the mouse no gadget of the client is under it (<see cref="EnbOwnInterface.HasMouse"/>), and none of them holds the item, so what lies
    /// there is asked by the place: the first one in the order of <see cref="RunInput"/> that is enabled and not of a window Next's stands for. The flags of the frame stay as they are.</summary>
    internal static EnbGadget? At(EnbGadgetListManager? manager, float x, float y)
    {
        if (manager is null) return null;
        for (var at = new EnbGadgetIterator(manager); at.Current() is { } gadget; at.Next())
            if (!gadget._baseSlots && gadget.IsEnabled() && !EnbOwnInterface.Replaces(gadget.Group08) && gadget.HitTest(x, y)) return gadget;
        return null;
    }

    /// <summary>0065F5F0(manager, enabled only, front) (thunk 004123CD): <see cref="EnbGadgetListManager.FindUnderMouse"/>; no
    /// manager: reported (00B7D218, line 0x1A4), none.</summary>
    public static EnbGadget? FindUnderMouse(EnbGadgetListManager? manager, bool enabledOnly, bool front)
    {
        if (manager is not null) return manager.FindUnderMouse(enabledOnly, front);
        EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x1A4);
        return null;
    }
}
