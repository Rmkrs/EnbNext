using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The menu of who can be answered (0xA4 bytes, vtable 00AF024C; ui_chat_panel_base.cpp 0056E2A0..0056F400): the names below each other at the mouse, as large as they are. The panel has one, gives it at most
/// five names while it is closed (00567540) and asks each frame what was chosen (00567760). Not called: 0056EC50, 0056EEB0. Type: +0xA4.</summary>
public sealed unsafe class EnbChatReplyMenu : EnbInterfaceWindow, IEnbOwnSmallMenu
{
    /// <summary>A name with its gadget (0xC bytes).</summary>
    private sealed class Line
    {
        public EnbDynamicWindow Frame00 = null!;
        public EnbDynamicObject Text04 = null!;
        public EnbDynamicObjectGadget Gadget08 = null!;
    }

    private static ReadOnlySpan<byte> LayoutFile => "fc_symbolchat.ini\0"u8; // 00B7D6EC

    /// <summary>+0x84: the number of the name that was chosen, from 1; 0 none.</summary>
    private int _chosen84;
    /// <summary>+0x88: what is seen, and +0x8C what has the names in it.</summary>
    private readonly EnbDynamicWindow _window88, _names8C;
    /// <summary>+0x90: takes the clicks beside the names.</summary>
    private readonly EnbDynamicObjectGadget _back90;
    /// <summary>+0x94: the names.</summary>
    private Line[] _lines94 = [];
    internal int Count => _lines94.Length;
    internal EnbGadget GetGadget(int i) => _lines94[i].Gadget08;
    internal EnbDynamicWindow Window88 => _window88;
    internal EnbGadget Back90 => _back90;
    internal EnbInterfaceTextElementRenderObj GetText(int i) => (EnbInterfaceTextElementRenderObj)_lines94[i].Text04.RenderObject08!;

    /// <summary>0056E2A0(client) (RET 4).</summary>
    public EnbChatReplyMenu(IEnbInterfaceClient? client) : base(client, 0xA4)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        _window88 = new EnbDynamicWindow("SYMBOL_CHAT_WINDOW\0"u8); // 00B7D6D4
        _window88.SetSortLevel(8);
        _names8C = new EnbDynamicWindow("SYMBOL_CHAT_SECTION\0"u8); // 00B7D6BC
        _window88.Add(_names8C, 0);
        _back90 = new EnbDynamicObjectGadget(_window88, 0x55, 3, false);
        Gadgets64.Add(_back90, 0, View48, true, true);
    }

    /// <summary>vt+0 0056E570 -&gt; 0056E5A0.</summary>
    protected override void Destruct()
    {
        Close();
        RemoveLines();
        Gadgets64.Remove(_back90);
        EnbGadget.Destroy(_back90);
        _names8C.Clear(false);
        _names8C.ReleaseRef();
        _window88.Clear(false);
        _window88.ReleaseRef();
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        base.Destruct();
    }

    // The loop of 0056E5A0 and 0056EED0, with 0056E190 for each.
    private void RemoveLines()
    {
        foreach (var line in _lines94)
        {
            Gadgets64.Remove(line.Gadget08);
            line.Frame00.Clear(false);
            line.Frame00.ReleaseRef();
            line.Text04.ReleaseRef();
            EnbGadget.Destroy(line.Gadget08);
        }
        _lines94 = [];
    }

    /// <summary>0056EED0(names) (RET 8), 0056E7F0: other names, while it is closed; retail takes a std::list of them, made by the panel for this call.</summary>
    public void SetNames(ReadOnlySpan<EnbHeapString> names)
    {
        if (Open7C) return;
        RemoveLines();
        _names8C.Clear(false);
        if (names.IsEmpty) return;
        _lines94 = new Line[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var text = new EnbInterfaceTextElementRenderObj("Symbol_Chat_Default\0"u8, null, null); // 00B7D71C
            text.SetTextWidgetText(new ReadOnlySpan<byte>(names[i].CStr(), EnbStringEditor.StrLen(names[i].CStr()) + 1), 0);
            var line = _lines94[i] = new Line { Frame00 = new EnbDynamicWindow("SYMBOL_CHAT_OPTION\0"u8) }; // 00B7D704
            _names8C.Add(line.Frame00, i + 1);
            line.Text04 = new EnbDynamicObject(text, 6);
            line.Frame00.Add(line.Text04, 0);
            line.Gadget08 = new EnbDynamicObjectGadget(line.Frame00, 0x55, 3, false);
            Gadgets64.Add(line.Gadget08, i + 1, View48, true, true);
            line.Gadget08.SetSort(-1001);
            text.ReleaseRef();
        }
    }

    /// <summary>vt+0x58 0056ED10 (raw): with its middle at the mouse, and a sound.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _chosen84 = 0;      // not as in retail: what was chosen when something else closed it is not done with other names
            EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
            var middle = new Vector2(x * 640f - 320f, 240f - y * 480f);
            _window88.CentreOn(ref middle);
            _window88.AddToScene(View48?.GetScene());
            OpenBase();
            EnbOwnSmallMenus.Opened(this);
            EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2); // 00B7A2D8
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0056EE40.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        CloseBase();
        EnbOwnSmallMenus.Closed(this);
        _window88.RemoveFromScene();
    }

    EnbInterfaceWindow IEnbOwnSmallMenu.Window => this;
    bool IEnbOwnSmallMenu.Has(float x, float y) => _back90.HitTest(x, y);

    bool IEnbOwnSmallMenu.Dismiss()
    {
        Close();
        return true;
    }

    /// <summary>vt+0x68 0056EE70(id) (RET 4): a name was pressed.</summary>
    public override bool OnAction(int id)
    {
        if (id == 0) return false;
        _chosen84 = id;
        EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);
        return true;
    }

    /// <summary>0056EFB0: what was chosen, once.</summary>
    public int TakeChosen()
    {
        int chosen = _chosen84;
        _chosen84 = 0;
        return chosen;
    }
}
