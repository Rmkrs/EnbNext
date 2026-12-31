using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A window that is one dynamic window (0xAC bytes, vtables 00AF12DC and, at +0x84, 00AF12AC; ui_dynamicwindow.cpp): the menus, the questions and the windows that examine something are one
/// or have one as their base. It closes when the mouse was away from it for a second, or by a click beside its parts. Type: base +0x84, +0xAC.</summary>
public class EnbPopupWindow : EnbInterfaceWindow, IEnbGadgetCollection
{
    /// <summary>00B7EF24: ui_dynamicwindow.cpp.</summary>
    private const uint File = 0x00B7EF24;
    /// <summary>The id of a click beside the parts.</summary>
    private const int BackId = 0xFFFFFF;
    /// <summary>The milliseconds without the mouse before it goes.</summary>
    private const uint MostIdle = 1000;

    /// <summary>+0x88: what is seen of it, counted.</summary>
    private EnbDynamicWindow? _window88;
    /// <summary>+0x8C: the gadget behind the others.</summary>
    private EnbDynamicObjectGadget? _back8C;
    /// <summary>+0x90.</summary>
    private int _nextId90 = 0x457;
    /// <summary>+0x98: the gadgets of its parts; it destroys them.</summary>
    private readonly EnbStdVector<EnbGadget?> _gadgets98 = new();
    /// <summary>+0xA4: how long the mouse is away.</summary>
    private uint _idleA4;

    /// <summary>+0xA8: it closes when the mouse is away.</summary>
    public bool ClosesA8 = true;
    /// <summary>+0xA9: it closes when a click is beside its parts.</summary>
    public bool ClosesA9 = true;

    /// <summary>+0x88.</summary>
    public EnbDynamicWindow Window88 => _window88!;
    /// <summary>+0x98: how many gadgets its parts have.</summary>
    public int PartGadgets => _gadgets98.Count;
    /// <summary>One of them.</summary>
    public EnbGadget? PartGadget(int index) => _gadgets98[index];

    /// <summary>00589D30(client, section of dynawin.ini, level) (RET 0xC; raw): no name: STANDARD_BLANK_WINDOW (00B7EEF8). <paramref name="size"/>: retail's size of the derived class.</summary>
    public EnbPopupWindow(IEnbInterfaceClient? client, ReadOnlySpan<byte> name, int level, uint size = 0xAC) : base(client, size)
    {
        _window88 = new EnbDynamicWindow(name.IsEmpty || name[0] == 0 ? "STANDARD_BLANK_WINDOW"u8 : name);
        _window88.SetSortLevel(level);
        _back8C = new EnbDynamicObjectGadget(_window88, 0x55, 3, false);
        _back8C.SetSort(1000);
        _back8C.SetDynamic(_window88);
        Gadgets64.Add(_back8C, BackId, View48, true, true);
    }

    /// <summary>0058A080 -&gt; 0058A0B0: its parts' gadgets, what is in it, the back gadget and the window. Still open: the gadgets are reported (<see cref="ClearGadgets"/>) and stay.</summary>
    protected override void Destruct()
    {
        ClearGadgets();
        _window88!.Clear(false);
        if (_back8C is not null)
        {
            Gadgets64.Remove(_back8C);
            EnbGadget.Destroy(_back8C);
            _back8C = null;
        }
        _window88.ReleaseRef();
        _window88 = null;
        _gadgets98.Tidy();
        base.Destruct();
    }

    // ---- the slots ----

    /// <summary>vt+0x58 0058A2C0 (raw): laid out as large as it has to be, on its own layer. (Without a view retail ends here; there is nothing to open then.)</summary>
    public override void Open()
    {
        if (Open7C || View48 is not { } view) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _idleA4 = 0;
            _window88!.LayOut(_window88.GetSize());
            _window88.AddToScene(view.GetScene());
            OpenBase();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0058A390.</summary>
    public override void Close()
    {
        _window88!.RemoveFromScene();
        CloseBase();
    }

    /// <summary>vt+0x60 0058A4B0 (raw): over a second since the mouse was on it (its back gadget's +0x2C, 4): it closes.</summary>
    public override void Step()
    {
        if (!ClosesA8) return;
        if ((_back8C!.Flags2C >> 2 & 1) != 0)
        {
            _idleA4 = 0;
            return;
        }
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        _idleA4 += dx8.TextureClock - dx8.PreviousTextureClock;
        if (_idleA4 > MostIdle) Close();
    }

    /// <summary>vt+0x68 0058A3C0(id) (RET 4; raw): a gadget of a part: <see cref="EnbCollectionGadgetEvent"/> is sent, on its own layer. The back gadget: it closes.</summary>
    public override bool OnAction(int id)
    {
        if (id == BackId)
        {
            if (ClosesA9) Close();
            return true;
        }
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            var e = new EnbCollectionGadgetEvent { Id00 = id };
            EnbSignalMap.Game.Emit(CollectionKey, this, ref e);
        }
        finally { sort.Close(); }
        return false;
    }

    // ---- what is in it ----

    /// <summary>0058A950(element, row) (RET 8): <see cref="EnbDynamicWindow.Add"/>.</summary>
    public void Add(EnbDynamicElement? element, int row) => _window88!.Add(element, row);

    /// <summary>0058A6C0(element) (RET 4; raw): out of it, wherever it is. None: reported ("!object" 00B76A24, line 0x102).</summary>
    public void Remove(EnbDynamicElement? element)
    {
        if (element is null) EnbRetailReport.ReportFailIfTriggered(0x00B76A24, File, 0x102);
        else _window88!.Remove(element);
    }

    /// <summary>0058A9A0(deep) (RET 4): all its rows.</summary>
    public void Clear(bool deep) => _window88!.Clear(deep);

    /// <summary>0058B160(window, style, row, flags, format, ...) (cdecl): a line of text that takes the room there is; the caller has formatted it (0x1FF characters in retail). Both texts end with a 0.</summary>
    public void AddText(ReadOnlySpan<byte> font, int row, uint flags, ReadOnlySpan<byte> text)
    {
        var line = EnbDynamicText.Make(font, text, flags | EnbDynamicElement.GrowX | EnbDynamicElement.GrowY);
        _window88!.Add(line, row);
        line?.ReleaseRef();
    }

    /// <summary>0058A580(middle) (RET 8; raw): there, inside the screen (<see cref="EnbDynamicWindow.CentreOn"/>).</summary>
    public void CentreOn(Vector2 middle)
    {
        if (View48 is null)
        {
            _window88!.CentreOn(ref middle);
            return;
        }
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _window88!.CentreOn(ref middle);
        }
        finally { sort.Close(); }
    }

    /// <summary>0058A640(out) (RET 4).</summary>
    public Vector2 GetMiddle() => _window88!.GetMiddle();

    // ---- the gadgets of its parts ----

    /// <summary>+0x84.</summary>
    public nuint CollectionKey => Key + 0x84;

    /// <summary>vt+4 0058AA40.</summary>
    public EnbGadget? BackGadget => _back8C;

    /// <summary>vt+8 0058AA60 (raw): while it is open reported ("Is_Active()" 00B7EF14, line 0x130), and none ("!gadget" 00B76BEC, line 0x132).</summary>
    public void AddGadget(EnbGadget? gadget, int id, int sort)
    {
        if (Open7C)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EF14, File, 0x130);
            return;
        }
        if (gadget is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0x132);
            return;
        }
        gadget.SetSortFrom(sort, _back8C);
        Gadgets64.Add(gadget, id, View48, true, true);
        _gadgets98.PushBack(gadget);
    }

    /// <summary>vt+0xC 0058AD00 (raw).</summary>
    public void RemoveGadget(EnbGadget? gadget)
    {
        int at = 0;
        while (at < _gadgets98.Count && _gadgets98[at] != gadget) at++;
        if (at < _gadgets98.Count) _gadgets98.Erase(at, at + 1);
        Gadgets64.Remove(gadget);
    }

    /// <summary>vt+0x10 0058AD80.</summary>
    public int NewId() => _nextId90++;

    /// <summary>0058ADA0 (raw): its parts' gadgets destroyed; while it is open reported (line 0x153).</summary>
    public void ClearGadgets()
    {
        if (Open7C)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EF14, File, 0x153);
            return;
        }
        for (int i = 0; i < _gadgets98.Count; i++)
        {
            Gadgets64.Remove(_gadgets98[i]);
            EnbGadget.Destroy(_gadgets98[i]);
        }
        _gadgets98.Erase(0, _gadgets98.Count);
    }
}

/// <summary>What moves a <see cref="EnbPopupWindow"/> with the mouse (0xC bytes, vtable 00AED610; dynamic_window_move.cpp). Type: base +0x8, +0xC.</summary>
public sealed class EnbPopupMoveTarget(EnbPopupWindow window) : EnbMoveTarget
{
    /// <summary>+8: not counted.</summary>
    private readonly EnbPopupWindow _window08 = window;

    /// <summary>vt+8 0051A940.</summary>
    public override void SetPlace(Vector3 place) => _window08.CentreOn(new Vector2(place.X, place.Y));

    /// <summary>vt+0xC 0051A980.</summary>
    public override Vector3 GetPlace() => new(_window08.GetMiddle(), 0f);

    /// <summary>vt+0x10 0051A8A0: none.</summary>
    public override EnbRenderObjClass? GetRenderObject() => null;
}

/// <summary>The background a <see cref="EnbPopupWindow"/> is moved by (0xA8 bytes, vtable 00AED628 on 00AFB6B8; dynamic_window_move.cpp): it is hit where the window's back gadget is. Type: base
/// +0xA4, +0xA8.</summary>
public sealed class EnbPopupMoveGadget : EnbMovableBackGadget
{
    /// <summary>00B76C00: dynamic_window_move.cpp.</summary>
    private new const uint File = 0x00B76C00;

    /// <summary>+0xA4.</summary>
    private readonly EnbGadget _backA4;

    private EnbPopupMoveGadget(EnbRenderObjClass robj, EnbMoveTarget target, EnbGadget back) : base(robj, target)
    {
        _backA4 = back;
        SetSort(1000);
    }

    /// <summary>0051A9C0(window) (cdecl; raw): no object ("!robj" 00B7200C, line 0x3A) and no back gadget (line 0x3C) are reported, none.</summary>
    public static EnbPopupMoveGadget? Make(EnbPopupWindow window)
    {
        if (window.Window88.RenderObject08 is not { } robj)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0x3A);
            return null;
        }
        if (window.BackGadget is not { } back)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0x3C);
            return null;
        }
        var target = new EnbPopupMoveTarget(window);
        var made = new EnbPopupMoveGadget(robj, target, back);
        target.ReleaseRef();
        return made;
    }

    /// <summary>vt+0x30 0051AEE0(x, y) (RET 8): the back gadget's.</summary>
    public override bool HitTest(float x, float y) => _backA4.HitTest(x, y);
}
