using System.Buffers.Text;
using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What buffs.ini says of a buff (00677660 finds it by its name; the entries of 00BE6014). The gadget reads its two texts. On the retail heap, not the gadget's. Type: +0x14.</summary>
public unsafe struct EnbBuffInfo
{
    /// <summary>+0: its name in the server's data. +4: its model.</summary>
    public byte* Key00, Model04;
    /// <summary>+8: what the tooltip says, and +0xC what it says after a click.</summary>
    public byte* Text08, LongText0C;
    /// <summary>+0x10: it is a good one.</summary>
    public bool Good10;
}

/// <summary>What gives a buff (0x30 bytes, 00665940; gd_buffgadg.cpp): one of at most five of it. Lies in the vector of an <see cref="EnbBuffState"/>. Type: +0x30.</summary>
public unsafe struct EnbBuffSource
{
    /// <summary>+0: who; empty: not known. +0x10: how much.</summary>
    public EnbHeapString Name00, Amount10;
    /// <summary>+0x20: until when.</summary>
    public long Until20;
    /// <summary>+0x28: the number of the amount.</summary>
    public int Value28;
    /// <summary>+0x2C: it is one that counts now.</summary>
    public bool Active2C;

    /// <summary>00665940(name, amount, value, until, active) (RET 0x14).</summary>
    public void Construct(ref readonly EnbHeapString name, ref readonly EnbHeapString amount, int value, long until, bool active)
    {
        Name00.ConstructCopy(in name);
        Amount10.ConstructCopy(in amount);
        (Value28, Until20, Active2C) = (value, until, active);
    }

    /// <summary>00667230 and 00667A60: the copy constructor.</summary>
    internal static void Copy(EnbBuffSource* to, EnbBuffSource* from) => to->Construct(in from->Name00, in from->Amount10, from->Value28, from->Until20, from->Active2C);

    /// <summary>005619D0 (00667510): the amount, then the name.</summary>
    internal static void Free(EnbBuffSource* source)
    {
        source->Amount10.Destruct();
        source->Name00.Destruct();
    }

    /// <summary>00667950(a, b) (thunk 00418624; raw): a comes first: the ones that count, then by the value and the time, the larger first, then by the name and the amount, whatever the case.</summary>
    internal static bool IsBefore(EnbBuffSource* a, EnbBuffSource* b)
    {
        if (a->Active2C != b->Active2C) return a->Active2C;
        if (a->Value28 != b->Value28) return b->Value28 < a->Value28;
        if (a->Until20 != b->Until20) return b->Until20 < a->Until20;
        int way = CompareNoCase(a->Name00.CStr(), b->Name00.CStr());
        return way != 0 ? way < 0 : CompareNoCase(a->Amount10.CStr(), b->Amount10.CStr()) < 0;
    }

    // _stricmp in the C locale.
    private static int CompareNoCase(byte* a, byte* b)
    {
        for (; ; a++, b++)
        {
            int x = *a is >= (byte)'A' and <= (byte)'Z' ? *a + 0x20 : *a, y = *b is >= (byte)'A' and <= (byte)'Z' ? *b + 0x20 : *b;
            if (x != y) return x - y;
            if (x == 0) return 0;
        }
    }
}

/// <summary>A buff as the server says it is (0x30 bytes, 00665180; gd_buffgadg.cpp). The window of the buffs (ui_buff.cpp 005615C0) fills one from the player's data once a frame and gives it
/// to the gadget, which keeps a copy. The blocks are on the retail heap. Never copied as a value. Type: +0x30.</summary>
public unsafe struct EnbBuffState
{
    /// <summary>+0: the name behind the text, in brackets.</summary>
    public EnbHeapString Name00;
    /// <summary>+0x10: it does not end.</summary>
    public bool Permanent10;
    /// <summary>+0x18: when it ends; 0: it has ended.</summary>
    public long Until18;
    /// <summary>+0x20: what gives it.</summary>
    public EnbHeapVector<EnbBuffSource> Sources20;

    /// <summary>00665180.</summary>
    public void Construct()
    {
        Name00.Construct();
        Permanent10 = false;
        Until18 = 0;
        Sources20.Construct();
    }

    /// <summary>00561BD0, the block and the name.</summary>
    public void Destruct()
    {
        Sources20.Destruct(&EnbBuffSource.Free);
        Name00.Destruct();
    }

    /// <summary>00665390(source) (RET 4): a copy of it at the end.</summary>
    public void Add(ref readonly EnbBuffSource source)
    {
        fixed (EnbBuffSource* from = &source) Sources20.Append(from, &EnbBuffSource.Copy, &EnbBuffSource.Free);
    }

    /// <summary>00665A10 -&gt; 00667540: the sources in their order (<see cref="EnbBuffSource.IsBefore"/>). Up to 16 retail inserts one after the other, as here; the server sends 5.</summary>
    public readonly void Sort()
    {
        for (int i = 1; i < Sources20.Count; i++)
        {
            var one = Sources20.First[i];
            int at = i;
            for (; at > 0 && EnbBuffSource.IsBefore(&one, Sources20.First + at - 1); at--) Sources20.First[at] = Sources20.First[at - 1];
            Sources20.First[at] = one;
        }
    }

    /// <summary>What 006661F0 does with the other's fields: 00414E75 for the name, 00666B80 for the sources, whose block stays when it is large enough.</summary>
    internal void Assign(ref readonly EnbBuffState other)
    {
        Name00.Assign(in other.Name00);
        Permanent10 = other.Permanent10;
        Until18 = other.Until18;
        Sources20.Clear(&EnbBuffSource.Free);
        int count = other.Sources20.Count;
        if (count > Sources20.End - Sources20.First)
        {
            EnbRetailHeap.FreeMemory(Sources20.First);
            Sources20.Construct();
            Sources20.First = Sources20.Last = (EnbBuffSource*)EnbRetailHeap.AllocateMemory((uint)(count * sizeof(EnbBuffSource)));
            Sources20.End = Sources20.First + count;
        }
        for (int i = 0; i < count; i++) EnbBuffSource.Copy(Sources20.Last++, other.Sources20.First + i);
    }
}

/// <summary>A buff on the screen (0xD8 bytes, vtable 00AF9E70; gd_buffgadg.cpp 00665A40..006664E0): its picture, which flashes up when it comes and pulses in the last half minute, the number of
/// what gives it, and its text as the tooltip. 006656A0's report of a source that is not there cannot come here. <para>DURING PLAY: made and freed by the window of the buffs whenever one of the
/// player's 15 comes or goes (00560D20 and 00561030). Managed; its texts and sources are on the retail heap. Type: +0xD8.</para></summary>
public sealed unsafe class EnbBuffGadget : EnbMovingButtonGadget
{
    /// <summary>00B8CEF0: gd_buffgadg.cpp.</summary>
    private const uint File = 0x00B8CEF0;
    /// <summary>00BE5FA0: the seconds it pulses before it ends.</summary>
    private const long PulseSeconds = 30;

    /// <summary>+0x80: what it is; none: no text of its own.</summary>
    public readonly EnbBuffInfo* Info80;
    /// <summary>+0x84: the tooltip is the long text (<see cref="ShowLongText"/>).</summary>
    public bool LongText84;
    /// <summary>+0x88: what the server said last.</summary>
    private EnbBuffState _state88;
    /// <summary>+0xB8: the length of the flash, in seconds, 0 without one; +0xBC: where it is, or the angle of the pulse.</summary>
    private float _flashB8, _timeBC;
    /// <summary>+0xC0: the number, counted.</summary>
    private EnbInterfaceTextElementRenderObj? _countC0;
    /// <summary>+0xC4: the tooltip.</summary>
    private EnbHeapString _textC4;
    /// <summary>+0xD4: the client.</summary>
    private readonly IEnbInterfaceClient _clientD4;

    /// <summary>+0x88.</summary>
    public ref readonly EnbBuffState State88 => ref _state88;
    /// <summary>+0xC0.</summary>
    public EnbInterfaceTextElementRenderObj Count => _countC0!;

    /// <summary>00665A40(client, info, state, object, textured, layer) (RET 0x18): the number's text ("BuffCount" 00B8CF24) hangs on the object; without an object it is asserted ("obj" 00B78C78, line
    /// 0xA7).</summary>
    public EnbBuffGadget(IEnbInterfaceClient client, EnbBuffInfo* info, ref readonly EnbBuffState state, EnbRenderObjClass? robj, EnbRenderObjClass? textured, in EnbRenderLayer layer)
        : base(robj, textured, in layer, 0, 0, 3)
    {
        Info80 = info;
        _state88.Construct();
        _textC4.Construct();
        _clientD4 = client;
        Looks60 &= 0xFFFFFFFC;
        _countC0 = new EnbInterfaceTextElementRenderObj("BuffCount\0"u8, null, null);
        if (robj is null) EnbRetailReport.ReportAssertionFailure(0x00B78C78, File, 0xA7);
        else robj.AddSubObject(_countC0);
        Update(in state, client.FrameTime10BC);
        BuildText();
        SetTooltip();
    }

    /// <summary>vt+0 00665D30 -&gt; 00665D60: the number off the object (none: asserted, line 0xB6), then what it holds.</summary>
    protected override void Destruct()
    {
        if (Object30 is null) EnbRetailReport.ReportAssertionFailure(0x00B78C78, File, 0xB6);
        else Object30.RemoveSubObject(_countC0!);
        _textC4.Destruct();
        _countC0?.ReleaseRef();
        _countC0 = null;
        _state88.Destruct();
        base.Destruct();
    }

    /// <summary>vt+0xAC 00665F20 (raw), once a frame: the flash; without one in the last half minute the pulse, 3 at first and 15 at the end; else as it is. Then the texture, which here runs down
    /// by one a second.</summary>
    public override void Step()
    {
        float seconds = FrameSeconds();
        long until = _state88.Until18, now = _clientD4.FrameTime10BC;
        if (_state88.Permanent10) Rest();
        else if (_flashB8 > _timeBC)
        {
            _timeBC = seconds + _timeBC;
            if (_timeBC > _flashB8)
            {
                Rest();
            }
            else SetOpacity(_timeBC / _flashB8);
        }
        else
        {
            long left = until != 0 && now <= until ? until - now : 0;
            if (left < PulseSeconds * 1000)
            {
                float speed = (float)(int)(PulseSeconds * 1000 - left) * 0.0005f;
                if (speed < 3f) speed = 3f;
                else if (speed > 15f) speed = 15f;
                float angle = (float)((int)EnbX87.Ftol(speed) * seconds) + _timeBC;
                _timeBC = angle;
                SetOpacity((float)(Math.Cos((double)angle) + 1.0) * 0.5f);
            }
            else Rest();
        }
        if (!Texture68.Present || !Runs74) return;
        Time6C = seconds + Time6C;
        Texture68.SetOffset(Time6C, 0f);
    }

    private void Rest()
    {
        SetOpacity(1f);
        _flashB8 = 0f;
        _timeBC = 0f;
    }

    /// <summary>006661F0(state, now) (RET 8; raw): what the server says now. True: there is more of it, by another source or a later end, and the window flashes it. (Retail compares the end with
    /// the one it has just taken over to end a flash, which is never another one.)</summary>
    public bool Update(ref readonly EnbBuffState state, long now)
    {
        int count = state.Sources20.Count;
        bool more = count > _state88.Sources20.Count;
        bool later = state.Until18 > now && !_state88.Permanent10 && state.Until18 > _state88.Until18;
        _state88.Assign(in state);
        BuildText();
        if (!LongText84) SetTooltip();
        Span<byte> number = stackalloc byte[0xC];
        number.Clear();
        if (count > 1) Utf8Formatter.TryFormat((uint)count, number, out _);
        _countC0!.SetTextWidgetText(number, 0);
        return more || later;
    }

    /// <summary>00666440: it flashes up, within a second.</summary>
    public void Flash() => (_flashB8, _timeBC) = (1f, 0f);

    /// <summary>00666470 (raw): it has ended.</summary>
    public bool IsOver() => !_state88.Permanent10 && (_state88.Until18 == 0 || _clientD4.FrameTime10BC > _state88.Until18);

    /// <summary>006664E0(on) (RET 4): the long text, whose tooltip comes sooner (0x40), or the short one again.</summary>
    public void ShowLongText(bool on)
    {
        if (on == LongText84) return;
        LongText84 = on;
        Flags2C = on ? Flags2C | 0x40 : Flags2C & 0xFFFFFFBF;
        if (Info80 == null) return;
        if (!on) SetTooltip();
        else SetTooltip(Info80->LongText0C == null ? default : TextOf(Info80->LongText0C));
    }

    private void SetTooltip() => SetTooltip(TextOf(_textC4.CStr()));

    /// <summary>00666570: the text, the name in brackets on a line of its own, and a line for each source: with a + when it counts now, who, and how much.</summary>
    private void BuildText()
    {
        fixed (byte* empty = "\0"u8, line = "\n\0"u8, open = "(\0"u8, close = ")\0"u8, next = "\n \0"u8, unknown = "(unknown)\0"u8, colon = ": \0"u8)
        {
            _textC4.Assign(empty);
            if (Info80 != null && Info80->Text08 != null) _textC4.Append(Info80->Text08);
            if (_state88.Name00.Length != 0)
            {
                if (_textC4.Length != 0) _textC4.Append(line);
                _textC4.Append(open);
                _textC4.Append(in _state88.Name00);
                _textC4.Append(close);
            }
            for (var source = _state88.Sources20.First; source != _state88.Sources20.Last; source++)
            {
                _textC4.Append(next);
                _textC4.Append(1, source->Active2C ? (byte)'+' : (byte)' ');
                if (source->Name00.Length == 0) _textC4.Append(unknown);
                else _textC4.Append(in source->Name00);
                _textC4.Append(colon);
                _textC4.Append(in source->Amount10);
            }
        }
    }
}

/// <summary>A gadget where an element of a dynamic window is (0x34 bytes, vtable 00AF9F48; gd_buffgadg.cpp 006686F0): the switches of dynamic_window_toggle.cpp and the lines of the windows
/// that examine an item (0051DEB0, 00533450, 00535CB0, 00538350) are made with it. Type: +0x34.</summary>
public sealed class EnbDynamicAreaGadget : EnbGadget
{
    /// <summary>+0x30: the element, not counted.</summary>
    public readonly EnbDynamicElement Element30;

    /// <summary>006686F0(element) (thunk, RET 4): the events 0x55.</summary>
    public EnbDynamicAreaGadget(EnbDynamicElement element) : base(0x55) => Element30 = element;

    /// <summary>vt+0x30 00668770(x, y) (RET 8; raw): in the element's room.</summary>
    public override bool HitTest(float x, float y)
    {
        Element30.GetBox30(out var box);
        x = (float)(x * 640f) - 320f;
        y = 240f - (float)(y * 480f);
        return x >= (float)(box.Center.X - box.Extent.X) && !(x > (float)(box.Extent.X + box.Center.X))
            && !((float)(box.Center.Y - box.Extent.Y) > y) && (float)(box.Extent.Y + box.Center.Y) >= y;
    }

    /// <summary>vt+0x64 00668840(out) (RET 4).</summary>
    public override void GetBox(out EnbAABoxClass box) => Element30.GetBox30(out box);
}
