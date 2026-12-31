using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the connection knows of itself (its vt+0x2C): bytes a second out and in, the time of a round trip in milliseconds, the window and how much of it is used, the packets that are lost in
/// percent, and how long nothing has come.</summary>
public struct EnbNetworkStatistics
{
    public float Sent, Received, RoundTrip, WindowSize, WindowUsed, Lost;
    public int NothingFor;
}

/// <summary>The light of the connection beside the ship's numbers (0xC0 bytes, vtable 00AF5768; ui_ping.cpp 005D7630..005D8A8D), with the model TSI05C: green, yellow or red by the time of a round trip,
/// and how much of what is sent comes through; a click opens the numbers in a window of their own. The windows of the player make it (00693577). Type: +0xC0. <para>Not ported: the seven lines NET_STATS
/// that each refresh writes into the developers' log.</para></summary>
public sealed class EnbNetworkStatisticsWindow : EnbInterfaceWindow
{
    /// <summary>00B84560: ui_ping.cpp.</summary>
    private const uint File = 0x00B84560;
    private const int ActionToggle = 1, ActionBack = 3, LineCount = 3;
    /// <summary>A round trip is slow above the first and quick below the second, in milliseconds (00AE7848, 00AF580C).</summary>
    private const float Slow = 500f, Quick = 200f;
    /// <summary>Below this much that comes through, or above this many bytes a second, the number has its other colour.</summary>
    private const int GoodEfficiency = 0x4B, MuchData = 1000;

    private static ReadOnlySpan<byte> LayoutFile => "fc_ping.ini\0"u8;
    /// <summary>00B84410.</summary>
    private static ReadOnlySpan<byte> Label(int line) => line switch { 0 => "Latency : "u8, 1 => "Data Vol : "u8, _ => "Efficiency : "u8 };

    /// <summary>+0x84: the model, counted.</summary>
    public EnbRenderObjClass? Model84 { get; private set; }
    /// <summary>+0x88: how much comes through, on the model, counted.</summary>
    internal EnbInterfaceTextElementRenderObj? Efficiency88;
    /// <summary>+0x8C: the window of the numbers; +0x90 and +0x98: its two rows; all counted.</summary>
    private EnbDynamicWindow? _window8C, _head90, _lines98;
    /// <summary>+0x94: the headline, counted (an empty text: nothing gives it one); +0x9C: the three lines, counted.</summary>
    private EnbDynamicObject? _headline94;
    private readonly EnbDynamicObject?[] _line9C = new EnbDynamicObject?[LineCount];
    /// <summary>+0xA8: the light, the list's.</summary>
    internal EnbUiButtonGadget? LightA8;
    /// <summary>+0xB8: the seconds since the numbers were asked for.</summary>
    public float SecondsB8 { get; private set; }
    /// <summary>+0xBC: the window of the numbers is open.</summary>
    public bool ShowsNumbersBC { get; private set; }

    internal EnbDynamicWindow Numbers => _window8C!;
    internal EnbInterfaceTextElementRenderObj Line(int line) => (EnbInterfaceTextElementRenderObj)_line9C[line]!.RenderObject08!;

    /// <summary>ConstructNetworkStatisticsView 005D7630(client) (RET 4; raw).</summary>
    public EnbNetworkStatisticsWindow(IEnbInterfaceClient? client) : base(client, 0xC0)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        _window8C = new EnbDynamicWindow("DIALOG_BOX_WINDOW"u8);
        _window8C.SetSortLevel(3);
        _head90 = new EnbDynamicWindow("DIALOG_BOX_INFO"u8);
        _window8C.Add(_head90, 0);
        _lines98 = new EnbDynamicWindow("DIALOG_BOX_INFO"u8);
        _window8C.Add(_lines98, 1);
    }

    /// <summary>vt+0x54 InitializeNetworkStatisticsViewWidgets 005D7D60 (raw): the model with its light, its background and its number, and the lines of the window.</summary>
    public override void Load()
    {
        Model84 = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI05C");
        // Not as in retail, which goes on without the model and ends.
        if (Model84 is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B844C0, File, 0);
            return;
        }
        Objects58.Add(model, null);
        if (model.GetSubObjectByName("color") is { } part)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            LightA8 = new EnbUiButtonGadget(part, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Gadgets64.Add(LightA8, ActionToggle, View48);
            LightA8.Flags2C |= 0x400;
            LightA8.SetLocalizedTooltip("UI_PING\0"u8, "PING\0"u8);
            part.ReleaseRef();
        }
        var back = new EnbWindowBackGadget(model);
        Gadgets64.Add(back, ActionBack, View48);
        back.SetLocalizedTooltip("UI_PING\0"u8, "PING\0"u8);
        Efficiency88 = new EnbInterfaceTextElementRenderObj("PING_EFFICIENCY\0"u8, null, null);
        model.AddSubObjectToBone(Efficiency88, "value");
        _headline94 = MakeText(_head90!, "HEADER_INFO\0"u8, 0);
        Span<byte> text = stackalloc byte[0x20];
        for (int i = 0; i < LineCount; i++)
        {
            text.Clear();
            var name = new EnbCrtSnprintf(text, "PING_INFO_%d"u8);
            name.Int(i);
            name.End();
            _line9C[i] = MakeText(_lines98!, text, i);
            text.Clear();
            Label(i).CopyTo(text);
            "000"u8.CopyTo(text[Label(i).Length..]);
            Line(i).SetTextWidgetText(text, 0);
        }
    }

    private static EnbDynamicObject MakeText(EnbDynamicWindow window, ReadOnlySpan<byte> style, int row)
    {
        var shown = new EnbInterfaceTextElementRenderObj(style, null, null);
        var element = new EnbDynamicObject(shown, EnbDynamicElement.GrowX | EnbDynamicElement.GrowY);
        window.Add(element, row);
        shown.ReleaseRef();
        return element;
    }

    /// <summary>vt+0 005D79D0 -&gt; 005D7A00 (raw).</summary>
    protected override void Destruct()
    {
        Close();
        if (Efficiency88 is not null)
        {
            Efficiency88.RemoveFromScene();
            Efficiency88.ReleaseRef();
            Efficiency88 = null;
        }
        if (Model84 is not null)
        {
            Objects58.Remove(Model84);
            Model84.ReleaseRef();
            Model84 = null;
        }
        foreach (ref var line in _line9C.AsSpan())
        {
            line?.ReleaseRef();
            line = null;
        }
        _headline94?.ReleaseRef();
        _headline94 = null;
        Let(ref _head90);
        Let(ref _lines98);
        Let(ref _window8C);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        base.Destruct();
    }

    private static void Let(ref EnbDynamicWindow? window)
    {
        window!.Clear(false);
        window.ReleaseRef();
        window = null;
    }

    /// <summary>vt+0x58 ActivateNetworkStatisticsView 005D83D0.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenBase();
            Refresh();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005D8460 (raw): with the window of the numbers.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        if (ShowsNumbersBC)
        {
            _window8C!.RemoveFromScene();
            ShowsNumbersBC = false;
        }
        CloseBase();
    }

    /// <summary>vt+0x60 UpdateNetworkStatisticsView 005D84A0 (raw), once a frame: the numbers are asked for once a second.</summary>
    public override void Step()
    {
        if (!Open7C) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        SecondsB8 = (float)((dx8.TextureClock - dx8.PreviousTextureClock) * (double)0.001f + SecondsB8);
        if (SecondsB8 > 1f) Refresh();
    }

    /// <summary>vt+0x68 ToggleNetworkStatisticsDetails 005D8510(id) (RET 4; raw): the window of the numbers comes in the top left corner, or goes. It is never the end of the action.</summary>
    public override bool OnAction(int id)
    {
        if (id != ActionToggle) return false;
        ShowsNumbersBC = !ShowsNumbersBC;
        if (ShowsNumbersBC)
        {
            var middle = new Vector2(-320f, 180f);
            _window8C!.CentreOn(ref middle);
            _window8C.AddToScene(Scene44);
        }
        else _window8C!.RemoveFromScene();
        Refresh();
        return false;
    }

    /// <summary>RefreshNetworkStatisticsView 005D85B0 (raw): without a client it is reported ("!client" 00B76408, line 0x100); a connection that has no numbers leaves what is there.</summary>
    private void Refresh()
    {
        SecondsB8 = 0f;
        if (Client40 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76408, File, 0x100);
            return;
        }
        if (!client.GetNetworkStatistics(out var now)) return;
        if (LightA8 is not null)
        {
            var (red, green) = now.RoundTrip > Slow ? (1f, 0f) : now.RoundTrip < Quick ? (0f, 1f) : (1f, 1f);
            EnbEffectMaterials.SetEmissiveRecursive(LightA8.Object30, red, green, 0f);
        }
        int through = unchecked(100 - (int)EnbX87.Ftol(now.Lost));
        if (Efficiency88 is not null)
        {
            int shown = through < 0 ? 0 : through;
            SetNumber(Efficiency88, default, shown);
            Efficiency88.SetActiveColour(shown < GoodEfficiency);
        }
        if (!ShowsNumbersBC || _line9C[0] is null) return;
        SetLine(0, (int)EnbX87.Ftol(now.RoundTrip), now.RoundTrip > Slow);
        int data = (int)EnbX87.Ftol(now.Sent + now.Received);
        SetLine(1, data, data > MuchData);
        SetLine(2, through, through < GoodEfficiency);
    }

    private void SetLine(int line, int number, bool bad)
    {
        SetNumber(Line(line), Label(line), number);
        Line(line).SetActiveColour(bad);
        _line9C[line]!.Changed();
    }

    // "%s%d"
    private static void SetNumber(EnbInterfaceTextElementRenderObj element, ReadOnlySpan<byte> label, int number)
    {
        Span<byte> text = stackalloc byte[0x20];
        text.Clear();
        label.CopyTo(text);
        System.Buffers.Text.Utf8Formatter.TryFormat(number, text[label.Length..], out _);
        element.SetTextWidgetText(text, 0);
    }
}
