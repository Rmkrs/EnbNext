using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The menu of the signs one sends to somebody of the group (0xAC bytes, vtable 00AF8A08; ui_symbolchat.cpp 0064A330..0064B690): what symbolchatdef.ini has, in three parts below each other ("GENERIC", "TEAM",
/// "CONTEXT"), at the mouse. The group's window (00594106, 0059458F, 00596DD2) has one, fills it anew before it opens and asks each frame what was chosen. Type: +0xAC.</summary>
public sealed unsafe class EnbSymbolChatMenu : EnbInterfaceWindow, IEnbOwnSmallMenu
{
    /// <summary>A sign (0x14 bytes, 0064A330).</summary>
    private sealed class Sign
    {
        public EnbDynamicWindow Frame00 = null!;
        public EnbDynamicObject Text04 = null!;
        public EnbDynamicObjectGadget Gadget08 = null!;
        /// <summary>+0xC: "SymbolAsset", a C text on the retail heap.</summary>
        public byte* Asset0C;
        /// <summary>+0x10: it is of the part "CONTEXT", so it is about the target.</summary>
        public bool Context10;
    }

    /// <summary>00B8BB48: ui_symbolchat.cpp.</summary>
    private const uint File = 0x00B8BB48;
    private const int Parts = 3, ContextPart = 2;
    private static ReadOnlySpan<byte> LayoutFile => "fc_symbolchat.ini\0"u8; // 00B7D6EC

    /// <summary>+0x84: the number of the chosen sign, from 1; 0 none.</summary>
    private int _chosen84;
    /// <summary>+0x88: what is seen, and +0x8C the three parts in it.</summary>
    private readonly EnbDynamicWindow _window88;
    private readonly EnbDynamicWindow[] _parts8C = new EnbDynamicWindow[Parts];
    /// <summary>+0x98: takes the clicks beside the signs.</summary>
    private readonly EnbDynamicObjectGadget _back98;
    /// <summary>+0x9C.</summary>
    private readonly List<Sign> _signs9C = [];

    internal int Count => _signs9C.Count;
    internal EnbGadget GetGadget(int i) => _signs9C[i].Gadget08;
    internal EnbInterfaceTextElementRenderObj GetText(int i) => (EnbInterfaceTextElementRenderObj)_signs9C[i].Text04.RenderObject08!;
    internal EnbDynamicWindow Window88 => _window88;
    internal EnbGadget Back98 => _back98;

    /// <summary>0064A480(client) (RET 4).</summary>
    public EnbSymbolChatMenu(IEnbInterfaceClient? client) : base(client, 0xAC)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        _window88 = new EnbDynamicWindow("SYMBOL_CHAT_WINDOW\0"u8); // 00B7D6D4
        _window88.SetSortLevel(8);
        for (int i = 0; i < Parts; i++)
        {
            _parts8C[i] = new EnbDynamicWindow("SYMBOL_CHAT_SECTION\0"u8); // 00B7D6BC
            _window88.Add(_parts8C[i], i);
        }
        _back98 = new EnbDynamicObjectGadget(_window88, 0x55, 3, false);
        Gadgets64.Add(_back98, 0, View48, true, true);
        _back98.SetSort(-1);
    }

    /// <summary>vt+0 0064A7A0 -&gt; 0064A7D0.</summary>
    protected override void Destruct()
    {
        Close();
        RemoveSigns();
        Gadgets64.Remove(_back98);
        EnbGadget.Destroy(_back98);
        foreach (var part in _parts8C)
        {
            part.Clear(false);
            part.ReleaseRef();
        }
        _window88.Clear(false);
        _window88.ReleaseRef();
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        base.Destruct();
    }

    /// <summary>0064B2C0: the signs as the file has them now, while it is closed.</summary>
    public void Fill()
    {
        if (Open7C) return;
        RemoveSigns();
        LoadSigns();
    }

    // 0064AF80, with 0064A360 for each.
    private void RemoveSigns()
    {
        foreach (var sign in _signs9C)
        {
            Gadgets64.Remove(sign.Gadget08);
            sign.Frame00.Clear(false);
            sign.Frame00.ReleaseRef();
            sign.Text04.ReleaseRef();
            EnbGadget.Destroy(sign.Gadget08);
            EnbRetailHeap.FreeMemory(sign.Asset0C);
        }
        _signs9C.Clear();
        foreach (var part in _parts8C) part.Clear(false);
    }

    /// <summary>0064A9B0: "GENERIC_INFO_0" and on, up to the first number that is not there, and the same for "TEAM" and "CONTEXT". No file: logged (line 0x98).</summary>
    private void LoadSigns()
    {
        using var ini = new EnbIniClass();
        if (!ini.LoadFile(EnbClientGameObject.Files!, "symbolchatdef.ini")) // 00B8BBA8
        {
            EnbRetailReport.LogErrorMessage(0x00B8BB38, 0x00BDA908, File, 0x98, 0x00B8BB80, default);
            return;
        }
        Span<byte> name = stackalloc byte[0x20];
        for (int part = 0; part < Parts; part++)
        {
            for (int i = 0; ; i++)
            {
                // 00B8BB28, 00B8BAE0.
                var text = new EnbCrtSnprintf(name, "%s_INFO_%d"u8);
                text.Str(part switch { 0 => "GENERIC"u8, 1 => "TEAM"u8, _ => "CONTEXT"u8 });
                text.Int(i);
                if (ini.FindSection(name[..text.End()]) is not { } section) break;
                AddSign(part, i + 1, Entry(section, "SymbolString"u8), Entry(section, "SymbolAsset"u8)); // 00B8BB18, 00B8BB08
            }
        }
    }

    private static ReadOnlySpan<byte> Entry(EnbIniSection section, ReadOnlySpan<byte> entry)
        => EnbIniClass.FindEntry(section, entry) is { } found ? found.Value : default;

    // The loop of 0064A9B0.
    private void AddSign(int part, int row, ReadOnlySpan<byte> shown, ReadOnlySpan<byte> asset)
    {
        var text = new EnbInterfaceTextElementRenderObj("Symbol_Chat_Default\0"u8, null, null); // 00B7D71C
        Span<byte> line = stackalloc byte[0x100]; // its 0 behind it; the longest that is installed has 10 letters
        line.Clear();
        shown[..Math.Min(shown.Length, line.Length - 1)].CopyTo(line);
        text.SetTextWidgetText(line, 0);
        var sign = new Sign { Frame00 = new EnbDynamicWindow("SYMBOL_CHAT_OPTION\0"u8) }; // 00B7D704
        _parts8C[part].Add(sign.Frame00, row);
        sign.Text04 = new EnbDynamicObject(text, 6);
        sign.Frame00.Add(sign.Text04, 0);
        sign.Gadget08 = new EnbDynamicObjectGadget(sign.Frame00, 5, 3, false);
        Gadgets64.Add(sign.Gadget08, _signs9C.Count + 1, View48, true, true);
        sign.Gadget08.SetSort(-1); // the last one that was added gets the mouse first
        sign.Asset0C = (byte*)EnbRetailHeap.AllocateMemory((uint)asset.Length + 1); // DuplicateCString 009D05B0
        asset.CopyTo(new Span<byte>(sign.Asset0C, asset.Length));
        sign.Asset0C[asset.Length] = 0;
        sign.Context10 = part == ContextPart;
        _signs9C.Add(sign);
        text.ReleaseRef();
    }

    /// <summary>vt+0x58 0064B050 (raw): with its middle at the mouse, and a sound.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _chosen84 = 0;
            EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
            var middle = new Vector2(x * 640f - 320f, 240f - y * 480f); // 00AEF780, 00AEF77C, 00AEF778, 00AEF774
            _window88.CentreOn(ref middle);
            _window88.AddToScene(View48?.GetScene());
            OpenBase();
            EnbOwnSmallMenus.Opened(this);
            EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2); // 00B7A2D8
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0064B180.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        CloseBase();
        EnbOwnSmallMenus.Closed(this);
        _chosen84 = 0;
        _window88.RemoveFromScene();
    }

    EnbInterfaceWindow IEnbOwnSmallMenu.Window => this;
    bool IEnbOwnSmallMenu.Has(float x, float y) => _back98.HitTest(x, y);

    bool IEnbOwnSmallMenu.Dismiss()
    {
        Close();
        return true;
    }

    /// <summary>vt+0x60 0064B230 (raw): a button pressed beside it closes it. Next's own: not before the press itself was heard (<see cref="EnbOwnSmallMenus"/>).</summary>
    public override void Step()
    {
        if (!Open7C || EnbOwnSmallMenus.PressWaits) return;
        EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
        if (!_back98.HitTest(x, y) && (EnbInputHandlers.KeyboardQuery(1, 0) || EnbInputHandlers.KeyboardQuery(2, 0))) Close();
    }

    /// <summary>vt+0x68 0064B1C0(id) (RET 4): a sign was pressed.</summary>
    public override bool OnAction(int id)
    {
        if (id == 0) return false;
        _chosen84 = id;
        EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);
        return true;
    }

    /// <summary>vt+0x7C 0064B200(view, open) (RET 8).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 != view) SetViewBase(view, open);
    }

    /// <summary>0064B2F0(asset, about the target) (RET 8; raw): the number of what was chosen, once, with the name of its picture; 0 nothing, and then nothing is written. Not as in retail: the name ends with its room.</summary>
    public int TakeChosen(Span<byte> asset, ref bool context)
    {
        int chosen = _chosen84;
        _chosen84 = 0;
        if (chosen == 0) return 0;
        var sign = _signs9C[chosen - 1];
        var name = EnbGadget.TextOf(sign.Asset0C);
        if (name.Length >= asset.Length) name = name[..(asset.Length - 1)];
        name.CopyTo(asset);
        asset[name.Length] = 0;
        context = sign.Context10;
        return chosen;
    }
}
