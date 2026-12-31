using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What one can do with another player in a room of a station (0xA4 bytes, vtable 00AF84CC; 00644E70..00646170): a word, a trade, the group, or nothing, below each other at the mouse. The room has one, makes its lines anew before it opens (0063B630) and asks each frame what was
/// chosen (0063DFE0). Type: +0xA4.</summary>
public sealed unsafe class EnbStationPlayerMenu : EnbInterfaceWindow, IEnbOwnSmallMenu
{
    public const int Cancel = 1, Chat = 2, Trade = 3, Invite = 4;

    /// <summary>A line with its gadget (0xC bytes, end 00644E70).</summary>
    private sealed class Line
    {
        public EnbDynamicWindow Frame00 = null!;
        public EnbDynamicObject Text04 = null!;
        public EnbDynamicObjectGadget Gadget08 = null!;
    }

    private static ReadOnlySpan<byte> LayoutFile => "fc_symbolchat.ini\0"u8;        // 00B7D6EC

    /// <summary>+0x84: what was chosen; 0 nothing.</summary>
    private int _chosen84;
    /// <summary>+0x88: what is seen, and +0x8C what has the lines in it.</summary>
    private readonly EnbDynamicWindow _window88, _lines8C;
    /// <summary>+0x90: takes the clicks beside the lines.</summary>
    private readonly EnbDynamicObjectGadget _back90;
    /// <summary>+0x94: the four lines, once they are made.</summary>
    private readonly List<Line> _lines94 = [];

    internal int Count => _lines94.Count;
    internal EnbGadget GetGadget(int i) => _lines94[i].Gadget08;
    internal EnbInterfaceTextElementRenderObj GetText(int i) => (EnbInterfaceTextElementRenderObj)_lines94[i].Text04.RenderObject08!;
    internal EnbDynamicWindow Window88 => _window88;
    internal EnbGadget Back90 => _back90;

    /// <summary>00644F80(client) (RET 4).</summary>
    public EnbStationPlayerMenu(IEnbInterfaceClient? client) : base(client, 0xA4)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        _window88 = new EnbDynamicWindow("SYMBOL_CHAT_WINDOW\0"u8);       // 00B7D6D4
        _window88.SetSortLevel(8);
        _lines8C = new EnbDynamicWindow("SYMBOL_CHAT_SECTION\0"u8);       // 00B7D6BC
        _window88.Add(_lines8C, 0);
        _back90 = new EnbDynamicObjectGadget(_window88, 0x55, 3, false);
        Gadgets64.Add(_back90, 0, View48, true, true);
        _back90.SetSort(-1);
    }

    /// <summary>vt+0 00645290 -> 006452C0.</summary>
    protected override void Destruct()
    {
        Close();
        RemoveLines();
        Gadgets64.Remove(_back90);
        EnbGadget.Destroy(_back90);
        _lines8C.ReleaseRef();
        _window88.Clear(false);
        _window88.ReleaseRef();
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        base.Destruct();
    }

    // 00645A60, with 00644E70 for each.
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

        _lines94.Clear();
        _lines8C.Clear(false);
    }

    /// <summary>00645CE0: the lines anew, while it is closed.</summary>
    public void Fill()
    {
        if (Open7C) return;
        RemoveLines();
        MakeLines();
    }

    // 00645510: four of them; who is in a group and does not lead it cannot ask anybody into it, so that line has the other looks and cannot be pressed.
    private void MakeLines()
    {
        var sclient = Client40?.GetSClient();
        for (int i = Cancel; i <= Invite; i++)
        {
            bool can = i != Invite || sclient is not EnbSClient client || client.IsGroupLeader() || !client.IsInGroup();
            var text = new EnbInterfaceTextElementRenderObj(can ? "Symbol_Chat_Default\0"u8 : "Symbol_Chat_Unusable\0"u8, null, null);       // 00B7D71C, 00B8B834
            text.SetTextWidgetText(i switch { Cancel => "Cancel\0"u8, Chat => "Chat\0"u8, Trade => "Trade\0"u8, _ => "Group Invite\0"u8 }, 0);        // 00B858F0, 00B7D188, 00B78624, 00B8B850
            var line = new Line { Frame00 = new EnbDynamicWindow("SYMBOL_CHAT_OPTION\0"u8) };     // 00B7D704
            _lines8C.Add(line.Frame00, i);
            line.Text04 = new EnbDynamicObject(text, 6);
            line.Frame00.Add(line.Text04, 0);
            line.Gadget08 = new EnbDynamicObjectGadget(line.Frame00, 0x55, 3, false);
            Gadgets64.Add(line.Gadget08, i, View48, true, true);
            line.Gadget08.SetSort(-1);
            line.Gadget08.SetEnabled(can);
            _lines94.Add(line);
            text.ReleaseRef();
        }
    }

    /// <summary>vt+0x58 00645B20 (raw): with its middle at the mouse, and a sound.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _chosen84 = 0;      // not as in retail: what was chosen when something else closed it is not done to the next one
            EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
            var middle = new Vector2(x * 640f - 320f, 240f - y * 480f);         // 00AEF780, 00AEF77C, 00AEF774, 00AEF778
            _window88.CentreOn(ref middle);
            _window88.AddToScene(View48?.GetScene());
            OpenBase();
            EnbOwnSmallMenus.Opened(this);
            EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);      // 00B7A2D8
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 00645C50.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        CloseBase();
        EnbOwnSmallMenus.Closed(this);
        _window88.RemoveFromScene();
    }

    // The room does what Cancel does, with its next step.
    EnbInterfaceWindow IEnbOwnSmallMenu.Window => this;
    bool IEnbOwnSmallMenu.Has(float x, float y) => _back90.HitTest(x, y);

    bool IEnbOwnSmallMenu.Dismiss()
    {
        OnAction(Cancel);
        return true;
    }

    /// <summary>vt+0x68 00645C80(id) (RET 4): a line was pressed.</summary>
    public override bool OnAction(int id)
    {
        if (id == 0) return false;
        _chosen84 = id;
        EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);
        return true;
    }

    /// <summary>00645DC0: what was chosen, once.</summary>
    public int TakeChosen()
    {
        int chosen = _chosen84;
        _chosen84 = 0;
        return chosen;
    }
}
