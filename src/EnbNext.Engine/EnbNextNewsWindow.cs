using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the news of Net-7 over the login screen, the page its launcher shows: retail's window for a page ("Credits", <see cref="EnbPopupBrowserWindow"/>), with the browser in it. The page is asked for when the player presses "News" and at no other
/// time: first by https, and when that does not come by http, as the launcher does. What does not come is said in the page's place.</summary>
public sealed class EnbNextNewsWindow : EnbChatPanelBase
{
    internal const int ExitId = 1;
    private const string Loads = "Loading the news...", Nothing = "The news could not be loaded. Please try again later.";

    private EnbInterfaceTextElementRenderObj? _words;
    private int _tries;
    private bool _failed;

    internal EnbUiButtonGadget? Exit { get; private set; }
    /// <summary>For the tests: what stands in the page's place.</summary>
    internal string Words { get; private set; } = "";

    public EnbNextNewsWindow() : base(null, 0xCC) => Layer74 = 1;

    protected override void Destruct()
    {
        Close();
        _words?.RemoveFromScene();
        _words?.ReleaseRef();
        _words = null;
        base.Destruct();
    }

    public override void Load()
    {
        if (!LoadModel("JWEB01\0"u8, "fc_jweb01.ini\0"u8)) return;
        Exit = AddButton("exit_button", ExitId, default);
        Exit?.SetFirstSortGroup(true);
        EnbAttachedTexts.Instance!.Get("TITLE_JWEB01\0"u8, Model84).SetTextWidgetText("News\0"u8, 0);
        AddBack(false, default)?.SetFirstSortGroup(true);
        var escape = new EnbInputEvent { Key = 0x1B };
        Keys4C.Add(in escape, ExitId);
    }

    public override void Open()
    {
        if (Open7C || Model84 is null) return;
        OpenPanel();
        if (!Open7C) return;
        if (_words is null)
        {
            _words = new EnbInterfaceTextElementRenderObj("Register_fe01a\0"u8, null, "\0"u8);
            EnbNextDrawOrder.LayOn(_words, Model84);
        }

        if (_words.PeekScene() is null) _words.AddToScene(Scene44!);
        _tries = 0;
        _failed = false;
        Ask();
    }

    private void Say(string words)
    {
        if (Words != words) EnbNextLoginInterface.Write(_words!, Words = words);
        if (Model84!.GetSubObjectByName("BROWSER") is not { } part) return;
        var middle = part.GetBoundingBox().Center;
        part.ReleaseRef();
        _words!.SetPosition(new Vector3(middle.X, middle.Y, 0f));
    }

    private void Ask()
    {
        if (_tries == 2 || IEnbBrowserLinks.Instance is not { } links || Model84!.GetSubObjectByName("BROWSER") is not { } part)
        {
            _failed = true;
            Say(Nothing);
            return;
        }

        links.Open(EnbWebLinks.LauncherNews, in part.GetBoundingBox(), _tries++ == 0 ? "https://www.net-7.org/LauncherUpdates/\0"u8 : "http://www.net-7.org/LauncherUpdates/\0"u8);
        part.ReleaseRef();
        Say(Loads);
    }

    public override void Close()
    {
        if (!Open7C) return;
        IEnbBrowserLinks.Instance?.Close(EnbWebLinks.LauncherNews);
        _words?.RemoveFromScene();
        CloseBase();
    }

    public override void Step()
    {
        if (!Open7C || _failed || IEnbBrowserLinks.Instance?.Keep(EnbWebLinks.LauncherNews, out bool failed) != false) return;
        if (failed) Ask();
        else Close(); // Escape, in the page
    }

    public override bool OnAction(int id)
    {
        if (id != ExitId) return false;
        EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2);
        Close();
        return true;
    }
}

// The news over the login screen; this window waits behind it.
public sealed unsafe partial class EnbNextLoginInterface
{
    public const int ActionNews = 104;
    /// <summary>How wide its button is, left of "Register".</summary>
    private const float NewsWidth = 43f;

    private Button _news;

    public EnbButtonGadget? News => _news.Gadget;
    public EnbInterfaceTextElementRenderObj? NewsText => _news.Text;
    public EnbNextNewsWindow? NewsWindow { get; private set; }

    private void OpenNews()
    {
        StandBack();
        NewsWindow = new EnbNextNewsWindow();
        NewsWindow.Load();
        NewsWindow.SetView(View98, false);
        NewsWindow.Open();
    }

    private void StepNews()
    {
        if (NewsWindow is not { } window) return;
        if (View98.Object34 is IEnbViewQuestion { Open7C: true }) window.Close(); // he closes the program: the page would lie over the question
        window.Step();       // the view steps its screen alone
        if (window.Open7C) return;
        DropNews();
        ComeBack();
    }

    private void DropNews()
    {
        if (NewsWindow is not { } window) return;
        NewsWindow = null;
        window.SetView(null, false);
        window.Release();
    }
}
