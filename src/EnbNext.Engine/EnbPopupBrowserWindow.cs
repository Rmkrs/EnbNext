using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A page of the browser in a window of the game (0xCC bytes, vtable 00AF5A10, model JWEB01; ui_popup_browser.cpp 005DAE90..005DB660): "Credits" and "Self Help" of the chat, the key for help (<see
/// cref="EnbChatPanel.MakePage"/>) and the three pages of the window for help. The page lies over the part "BROWSER" (<see cref="IEnbBrowserLinks"/>), and has the mouse as long as it is open. Type: +0xCC.</summary>
public sealed unsafe class EnbPopupBrowserWindow : EnbChatPanelBase
{
    internal const int ExitId = 1;
    /// <summary>How many frames after the window its page comes.</summary>
    private const int FramesUntilPage = 5;

    /// <summary>+0xA0.</summary>
    internal EnbUiButtonGadget? ExitA0 { get; private set; }
    /// <summary>+0xA4: so many frames until the page is asked for; 0: it was.</summary>
    internal int FramesA4 { get; private set; }
    /// <summary>+0xA8: the address of the page; empty: the one its number has.</summary>
    private EnbHeapString _addressA8;
    /// <summary>+0xB8: what stands over it.</summary>
    private EnbHeapString _titleB8;
    private bool _hides;
    private static EnbPopupBrowserWindow? s_shown;
    /// <summary>+0xC8: the number of the page (<see cref="EnbWebLinks"/>).</summary>
    internal int PageC8 { get; }

    /// <summary>005DAE90(client, page, title, address) (RET 0x10; raw). The texts with a 0; empty: retail's null.</summary>
    public EnbPopupBrowserWindow(IEnbInterfaceClient? client, int page, ReadOnlySpan<byte> title, ReadOnlySpan<byte> address) : base(client, 0xCC)
    {
        Layer74 = 1;
        Fill(ref _addressA8, address);
        Fill(ref _titleB8, title);
        PageC8 = page;
    }

    private static void Fill(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        if (text.IsEmpty) to.Construct();
        else fixed (byte* p = text) to.Construct(p);
    }

    /// <summary>vt+0 005DB140 -> 005DB170 (raw).</summary>
    protected override void Destruct()
    {
        Shut();
        _titleB8.Destruct();
        _addressA8.Destruct();
        base.Destruct();
    }

    /// <summary>vt+0x54 005DB2D0 (raw). "!font" (00B76DB0, line 0x55) is dead: the texts always answer with an element.</summary>
    public override void Load()
    {
        if (!LoadModel("JWEB01\0"u8, "fc_jweb01.ini\0"u8)) return; // 00B84694, 00B8469C
        ExitA0 = AddButton("exit_button", ExitId, default); // 00B8463C
        ExitA0?.SetFirstSortGroup(true);
        EnbAttachedTexts.Instance!.Get("TITLE_JWEB01\0"u8, Model84).SetTextWidgetText( // 00B84684
            _titleB8.Length == 0 ? "\0"u8 : new ReadOnlySpan<byte>(_titleB8.Ptr, (int)_titleB8.Length + 1), 0);
        AddBack(false, default)?.SetFirstSortGroup(true);
        FramesA4 = FramesUntilPage;
    }

    /// <summary>vt+0x58 005DB4A0 (raw): the mouse of the game goes, for the page has its own.</summary>
    public override void Open()
    {
        if (Open7C) return;
        OpenPanel();
        s_shown = this;
        if (_hides = HidesTheMouse) Client40?.GetSClient()?.Mouse1274.Hide005153B0();
    }

    /// <summary>Retail's way. Not where the host says when the pointer is over the page: the game has its own round it.</summary>
    internal static bool HidesTheMouse => IEnbBrowserLinks.Instance?.OverPage is null;

    /// <summary>Not in the original client: the one of that client that is open, whoever opened it (the chat, the options, the window for help).</summary>
    internal static EnbPopupBrowserWindow? OpenOf(IEnbInterfaceClient client) => s_shown is { Open7C: true } page && page.Client40 == client ? page : null;

    internal string Title => _titleB8.Length == 0 ? "" : System.Text.Encoding.Latin1.GetString(_titleB8.Ptr, (int)_titleB8.Length).TrimEnd('\0');

    /// <summary>vt+0x5C 005DB4E0 (raw).</summary>
    public override void Close() => Shut();

    private void Shut()
    {
        if (!Open7C) return;
        IEnbBrowserLinks.Instance?.Close(PageC8);
        CloseBase();
        if (s_shown == this) s_shown = null;
        if (_hides) Client40?.GetSClient()?.Mouse1274.Restore00515400();
    }

    /// <summary>vt+0x60 005DB580 (raw): the page comes once, over its part. Retail reads through a part that is not there. Behind it Next's own: <see cref="PageIsGone"/>.</summary>
    public override void Step()
    {
        if (FramesA4 == 0)
        {
            if (PageIsGone(Client40, PageC8)) OnAction(ExitId);
            return;
        }
        if (--FramesA4 != 0) return;
        if (Model84?.GetSubObjectByName("BROWSER") is not { } part) return; // 00B846AC
        IEnbBrowserLinks.Instance?.Open(PageC8, in part.GetBoundingBox(), _addressA8.Span);
        part.ReleaseRef();
    }

    /// <summary>Not in retail, whose window stays there empty and without a pointer: a page that could not be opened, which the player is told in the chat, or that he left with Escape takes its window along. Without a browser nothing is asked.</summary>
    internal static bool PageIsGone(IEnbInterfaceClient? client, int number)
    {
        if (IEnbBrowserLinks.Instance is not { } links || links.Keep(number, out bool failed)) return false;
        if (failed)
            fixed (byte* text = "The page could not be opened.\0"u8) client?.GetSClient()?.AddChatMessage(0x11, text, false);
        return true;
    }

    /// <summary>vt+0x68 005DB530(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
        if (id != ExitId) return false;
        Close();
        Value98 = 1;
        return true;
    }
}
