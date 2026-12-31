using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The terminal of a station that shows a page of the web, its news (0xB8 bytes, vtable 00AF96B0, model JWEB00; 0065A020..0065A6B0). The page lies over the part "BROWSER" (<see cref="IEnbBrowserLinks"/>), twenty frames after the window, and has the
/// mouse as long as the window is open. The station makes it (0069F8F0, case 9: the chat's two windows close first, then this one, its Load and SetView(view, true)). Type: base +0xAC (its two buttons), +0xB4.</summary>
public sealed class EnbStationNewsWindow : EnbMeshWindow
{
    private const int FramesUntilPage = 20;

    private static ReadOnlySpan<byte> LayoutFile => "FA_JWEB00.INI\0"u8; // 00B8C598

    /// <summary>+0xAC: "exit" and "exit_button".</summary>
    private readonly EnbUiButtonGadget?[] _buttonsAC = new EnbUiButtonGadget?[2];
    /// <summary>+0xB4: so many frames until the page is asked for; 0: it was.</summary>
    internal int FramesB4 { get; private set; }
    // Not in the original client: the station was asked already because the page is gone.
    private bool _left, _hides;

    internal EnbUiButtonGadget? Button(int place) => _buttonsAC[place];

    /// <summary>0065A020(client) (RET 4; decompile).</summary>
    public EnbStationNewsWindow(IEnbInterfaceClient? client) : base(new EnbBridgeInterfaceMesh("JWEB00", 1), client, 0xB8) // 00B8C5A8
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
    }

    /// <summary>vt+0 0065A130 -> 0065A160 (decompile).</summary>
    protected override void Destruct()
    {
        Close();
        EnbAttachedTexts.Instance!.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance!.Release(EnbClientGameObject.Files!, LayoutFile);
        base.Destruct();
    }

    /// <summary>vt+0x54 0065A250 (raw): the buttons with the numbers 1 and 2, Escape for the first, and the background, which lets nothing through.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        for (int i = 0; i < _buttonsAC.Length; i++)
        {
            if (model.GetSubObjectByName(i == 0 ? "exit" : "exit_button") is not { } part) continue; // 00B8C58C
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = new EnbUiButtonGadget(part, 0x55, 3);
            _buttonsAC[i] = button;
            Gadgets64.Add(button, i + 1, View48);
            AddMeshGadget(button);
            part.ReleaseRef();
        }
        var escape = new EnbInputEvent { Key = 0x1B };
        Keys4C.Add(in escape, 1);
        var back = model.GetSubObjectByName("Box01"); // 00B8C5B0
        Gadgets64.Add(new EnbWindowBackGadget(back), 4, View48);
        back?.ReleaseRef();
    }

    /// <summary>vt+0x58 0065A4A0 (decompile): the mouse of the game goes, for the page has its own.</summary>
    public override void Open()
    {
        if (_hides = EnbPopupBrowserWindow.HidesTheMouse) Client40?.GetSClient()?.Mouse1274.Hide005153B0();
        (FramesB4, _left) = (FramesUntilPage, false);
        OpenMesh();
    }

    /// <summary>vt+0x5C 0065A4E0 (decompile).</summary>
    public override void Close()
    {
        if (IEnbBrowserLinks.Instance is { } links && links.IsActive(EnbWebLinks.StationNews)) links.Close(EnbWebLinks.StationNews);
        CloseMesh();
        if (_hides) Client40?.GetSClient()?.Mouse1274.Restore00515400();
    }

    /// <summary>vt+0x60 0065A530 (raw): the page comes once, then the model moves. Behind it Next's own: a page that is not there any more takes its window along (<see cref="EnbPopupBrowserWindow.PageIsGone"/>).</summary>
    public override void Step()
    {
        if (FramesB4 != 0)
        {
            if (--FramesB4 == 0 && Mesh84.Model1C?.GetSubObjectByName("BROWSER") is { } part) // 00B846AC
            {
                IEnbBrowserLinks.Instance?.Open(EnbWebLinks.StationNews, in part.GetBoundingBox(), default);
                part.ReleaseRef();
            }
        }
        else if (!_left && EnbPopupBrowserWindow.PageIsGone(Client40, EnbWebLinks.StationNews))
        {
            _left = true;
            OnAction(1);
            return;
        }
        Mesh84.Step();
    }

    /// <summary>vt+0x68 0065A620(id) (RET 4; decompile): the station takes it away.</summary>
    public override bool OnAction(int id)
    {
        if (id is not (1 or 2)) return false;
        EnbRslSoundSystem.LoadAudioResource("INTERFACE_MenuSlide01C.wav"u8, 2); // 00B80908
        (View48 as IEnbStationTerminals)?.AskToLeave();
        return true;
    }
}
