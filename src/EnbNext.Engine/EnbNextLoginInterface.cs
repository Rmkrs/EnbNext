using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the server that is chosen said when it was asked.</summary>
public enum EnbNextServerStatus
{
    /// <summary>It was not asked yet: there is no word about it, and no button to ask again.</summary>
    Unknown,
    Checking,
    Online,
    Starting,
    Offline,
}

/// <summary>What stands behind Next's own things on the login screen: the choice of the server, its status, whether the login is remembered, the import of accounts. They are Next's stores, in the App.</summary>
public interface IEnbNextLogin
{
    /// <summary>The name of the server that is chosen.</summary>
    string Server { get; }

    /// <summary>The next of them, kept, and asked how it is.</summary>
    void ChooseNextServer();

    EnbNextServerStatus Status { get; }

    /// <summary>The words for it: "ONLINE - 42 PLAYERS". The same object as long as it is the same.</summary>
    string StatusText { get; }

    /// <summary>The server is asked how it is.</summary>
    void AskStatus();

    /// <summary>The next login that succeeds is kept.</summary>
    bool RemembersLogin { get; set; }

    /// <summary>What brings the accounts of the site; none: the button does nothing.</summary>
    IEnbNextImport? Import { get; }

    /// <summary>The saved accounts; none: there is no arrow in the box of the name.</summary>
    IEnbNextAccounts? Accounts { get; }

    /// <summary>The groups; none: the list has accounts alone.</summary>
    IEnbNextGroups? Groups { get; }

    /// <summary>Asked in each frame as long as a login that was pressed waits: no update of the game's files is in its way.</summary>
    bool MayLogIn() => true;
    /// <summary>All files of the game can be held against the server's now, and what is damaged fetched again. What comes of it is said by <see cref="Update"/>.</summary>
    bool CanRepair => false;
    void Repair() { }
    /// <summary>What is said about that update; null: nothing.</summary>
    IEnbNextUpdate? Update => null;
}

/// <summary>The login of retail with what Next has of its own beside it (all of it stays): the server above the boxes, with its status and "Check"; "Import Accounts" beside "Register", which stands in the left part of its place; "Remember login"
/// below the password. Nothing of it is in client.exe. Its buttons are the box of the name (BUTTON_NAME of FE01A) once more, in other sizes, with the texts and the colours of the window's own; they come and go with the model, and are off while the
/// window is. <para>The units of the model are those of a screen of 640 x 480, (0, 0) in its middle.</para></summary>
public sealed unsafe partial class EnbNextLoginInterface : EnbLoginInterface
{
    /// <summary>What Next's buttons do, behind retail's nine.</summary>
    public const int ActionServer = 100, ActionCheck = 101, ActionRemember = 102, ActionImport = 103, ActionBoxBefore = 106;

    protected override bool EnterInNameLogsIn => true;

    /// <summary>The middle of the row of the server, 70 from the top; what "Check" has of it, and the space between two buttons.</summary>
    private const float ServerRow = 240f - 70f, CheckWidth = 40f, Gap = 4f;

    /// <summary>The part of its place that "Register" keeps, and the space beside it. (Until now 0.56, with both texts made smaller until "Import Accounts" had room; a text of this window has one size.)</summary>
    private const float RegisterPart = 0.38f, RegisterGap = 3f;

    /// <summary>The box of "Remember login": its size, how far it is below the password, and its text beside it.</summary>
    private const float CheckBox = 10f, BelowPassword = 7f, BesideBox = 4f;

    /// <summary>From the middle of a box to the words "&lt;&lt; Enter ..." beside it: there the status stands, too.</summary>
    private const float Words = 108f;

    private static ReadOnlySpan<byte> LeftText => "N_fe01a\0"u8;
    /// <summary>The large letters of retail's dialogs, for the title of a window of Next's.</summary>
    internal static ReadOnlySpan<byte> TitleText => "DIALOG_INFO\0"u8;
    private static ReadOnlySpan<byte> MiddleText => "Register_fe01a\0"u8;

    private readonly IEnbNextLogin _own;
    private readonly EnbTextColour? _yellow = EnbTextStyleManager.Instance!.FindColour("FA_YELLOW\0"u8), _green = EnbTextStyleManager.Instance.FindColour("FA_GREEN\0"u8), _red = EnbTextStyleManager.Instance.FindColour("FA_RED\0"u8);

    /// <summary>A button of Next's with its text.</summary>
    private struct Button
    {
        public EnbButtonGadget? Gadget;
        public EnbInterfaceTextElementRenderObj? Text;
        /// <summary>Its middle and its size, at the place of the part it belongs to.</summary>
        public Vector2 Middle, Size;
        public EnbRenderObjClass? Of;
        public Vector2 From;
        /// <summary>Its own colour, when it is not green under the mouse.</summary>
        public EnbTextColour? Plain;
        public bool Lit;
        /// <summary>How far its text is left of its middle.</summary>
        public float TextLeft;
    }

    // The rays of the mouse see no size in a transform: the box is asked. (At z 0 the camera of the interface shows one unit as one of 640.)
    private static bool IsOver(EnbRenderObjClass? part, float x, float y)
    {
        if (part is null || part.IsHidden()) return false;
        ref readonly var box = ref part.GetBoundingBox();
        return MathF.Abs(x * 640f - 320f - box.Center.X) <= box.Extent.X && MathF.Abs(240f - y * 480f - box.Center.Y) <= box.Extent.Y;
    }

    internal sealed class Part(EnbRenderObjClass part, in EnbRenderLayer layer, uint events, uint looks) : EnbUiButtonGadget(part, in layer, events, looks)
    {
        public override bool HitTest(float x, float y) => IsOver(Object30, x, y);

        private string? _tip;

        /// <summary>Its tooltip, or none.</summary>
        public void Tell(string? tip)
        {
            if (ReferenceEquals(tip, _tip)) return;
            _tip = tip;
            Span<byte> text = stackalloc byte[Math.Min(tip?.Length ?? 0, 0xFF) + 1];
            Encoding.Latin1.GetBytes(tip.AsSpan(0, text.Length - 1), text);
            text[^1] = 0;
            SetTooltip(text);
        }

        /// <summary>What the wheel does over it: down or not; whether it was wanted.</summary>
        public Func<bool, bool>? Wheel;

        public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
            => (events & 0x1000) != 0 ? Wheel?.Invoke(e.Key == 0x102) == true : base.OnEvent(ref e, x, y, events);
    }

    // The words beside it are a part of it: so wide, and 12 high from its upper edge.
    private sealed class Mark(EnbRenderObjClass part, in EnbRenderLayer layer, uint looks, float width) : EnbCheckGadget(part, in layer, looks)
    {
        public override bool HitTest(float x, float y)
        {
            if (Object30 is not { } mark || mark.IsHidden()) return false;
            ref readonly var box = ref mark.GetBoundingBox();
            float right = x * 640f - 320f - (box.Center.X - box.Extent.X), down = box.Center.Y + box.Extent.Y - (240f - y * 480f);
            return right >= 0f && right <= width && down is >= 0f and <= 12f;
        }
    }

    private Button _server, _check, _register, _import;
    private EnbCheckGadget? _remember;
    private EnbInterfaceTextElementRenderObj? _rememberText, _statusText;
    private string? _shownServer, _shownStatusText;
    private EnbNextServerStatus _shownStatus = EnbNextServerStatus.Unknown;
    private bool _isReady = true;

    public EnbNextLoginInterface(EnbCharacterView view, IEnbSceneClass? scene, IEnbLoginTask task, IEnbNextLogin own) : base(view, scene, task)
    {
        _own = own;
        if (View98.Models1B8[0] is null || ButtonsB4[0]?.Object30 is not { } name || ButtonsB4[1]?.Object30 is not { } password || ButtonsB4[3]?.Object30 is not { } account) return;
        var layer = new EnbRenderLayer();
        layer.SetScene(scene);
        layer.SetCamera(view.GetUiCamera());
        var sort = new EnbLocalInterfaceSort(this);
        try { Make(in layer, scene!, name, password, account); }
        finally
        {
            sort.Close();
            layer.Release();
        }
        if (_server.Text is null) return;
        MakeRoomForCheck();
        ShowOwn();
        _follow = Follow;
        view.AfterPlays = _follow;
    }

    private readonly Action? _follow;

    /// <summary>The gadgets, for the tests and for the panels that open over them.</summary>
    public EnbButtonGadget? Server => _server.Gadget;
    public EnbButtonGadget? Check => _check.Gadget;
    public EnbButtonGadget? Import => _import.Gadget;
    public EnbButtonGadget? Register => _register.Gadget;
    public EnbCheckGadget? Remember => _remember;
    public EnbInterfaceTextElementRenderObj? ServerText => _server.Text;
    public EnbInterfaceTextElementRenderObj? StatusText => _statusText;
    public EnbInterfaceTextElementRenderObj? RememberText => _rememberText;
    public EnbInterfaceTextElementRenderObj? CheckText => _check.Text;
    public EnbInterfaceTextElementRenderObj? RegisterText => _register.Text;
    public EnbInterfaceTextElementRenderObj? ImportText => _import.Text;

    private void Make(in EnbRenderLayer layer, IEnbSceneClass scene, EnbRenderObjClass name, EnbRenderObjClass password, EnbRenderObjClass account)
    {
        var texts = EnbAttachedTexts.Instance!;
        ButtonsB4[0]!.GetBox(out var box);
        float width = _width = box.Extent.X * 2f, height = box.Extent.Y * 2f;
        name.ValidateTransform();
        float up = ServerRow - box.Extent.Y - name.Transform.M24;
        _server = MakeButton(in layer, scene, name, new Vector2(0f, up), new Vector2(width, height), ActionServer, _own.Server);
        _check = MakeButton(in layer, scene, name, new Vector2((width - CheckWidth) * 0.5f, up), new Vector2(CheckWidth, height), ActionCheck, "Check");

        // "Register" keeps the left part of its place.
        ButtonsB4[3]!.GetBox(out var place);
        float whole = place.Extent.X * 2f, left = (whole - RegisterGap) * RegisterPart, right = whole - RegisterGap - left;
        _import = MakeButton(in layer, scene, account, new Vector2((whole - right) * 0.5f, 0f), new Vector2(right, place.Extent.Y * 2f), ActionImport, "Import Accounts");
        _register = MakeButton(in layer, scene, account, new Vector2((left - whole) * 0.5f, 0f), new Vector2(left, place.Extent.Y * 2f), ActionAccount, "Register");
        _news = MakeButton(in layer, scene, account, new Vector2(-(whole + NewsWidth) * 0.5f - RegisterGap, 0f), new Vector2(NewsWidth, place.Extent.Y * 2f), ActionNews, "News");
        _repair = MakeButton(in layer, scene, account, new Vector2((whole + RepairWidth) * 0.5f + RegisterGap, 0f), new Vector2(RepairWidth, place.Extent.Y * 2f), ActionRepair, "Repair Game");
        account.SetHidden(true);
        texts.Get(MiddleText, View98.Models1B8[0]).SetHidden(true);

        var back = new EnbInputEvent { Key = 9, Flags = 0x100 };
        Keys4C.Add(in back, ActionBoxBefore);
        texts.Get("Banner_fe01a\0"u8, View98.Models1B8[0]).SetHidden(true); // retail's running line at the top ("... your EA Member name ..."): left out
        texts.SetText(LeftText, "<< Enter Net7 Member Name\0"u8, View98.Models1B8[0], 0);
        texts.SetText("P_fe01a\0"u8, "<< Enter Net7 Password\0"u8, View98.Models1B8[0], 0);
        _statusText = MakeText(LeftText, scene, "", View98.Models1B8[0]);
        _rememberText = MakeText(LeftText, scene, "Remember login", View98.Models1B8[0]);
        if (EnbW3DAssetManager.Instance!.CreateRenderObj("OPT04A.CHECK00") is { } mark)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(mark, true);
            EnbNextDrawOrder.LayOn(mark, View98.Models1B8[0]);
            _remember = new Mark(mark, in layer, EnbButtonGadget.DimsOff, _width);
            mark.AddToScene(scene);
            _remember.SetOn(_own.RemembersLogin);
            Gadgets64.Add(_remember, ActionRemember, View48, true, true);
            mark.ReleaseRef();
        }
        _password = password;
        MakeArrow(in layer, scene);
        if (_accounts is not null) MakeGroups(in layer, scene);
        MakeLine(scene);
    }

    private EnbRenderObjClass? _password;
    private float _width;

    // Before the server was asked it has the whole row; then "Check" has the end of it.
    private void MakeRoomForCheck()
    {
        bool asked = _shownStatus != EnbNextServerStatus.Unknown;
        _server.Size.X = asked ? _width - CheckWidth - Gap : _width;
        _server.Middle.X = (_server.Size.X - _width) * 0.5f;
        _check.Gadget?.SetHidden(!asked);
        _check.Text!.SetHidden(!asked);
        _statusText!.SetHidden(!asked);
        Place();
    }

    private Button MakeButton(in EnbRenderLayer layer, IEnbSceneClass scene, EnbRenderObjClass of, Vector2 middle, Vector2 size, int action, string text)
    {
        ButtonsB4[0]!.GetBox(out var box);
        var part = EnbW3DAssetManager.Instance!.CreateRenderObj("FE01A.BUTTON_NAME");
        var made = new Button { Of = of, Middle = middle, Size = size, From = new Vector2(box.Extent.X * 2f, box.Extent.Y * 2f) };
        if (part is not null)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, true);
            made.Gadget = new Part(part, in layer, action >= ActionRow ? 0x1055u : 0x55u, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            part.AddToScene(scene);
            Gadgets64.Add(made.Gadget, action, View48, true, true);
        }
        made.Text = MakeText(MiddleText, scene, text, part);
        made.Plain = made.Text.Colour1E0;
        part?.ReleaseRef();
        return made;
    }

    private static EnbInterfaceTextElementRenderObj MakeText(ReadOnlySpan<byte> style, IEnbSceneClass scene, string text, EnbRenderObjClass? below)
    {
        var made = new EnbInterfaceTextElementRenderObj(style, null, "\0"u8);
        EnbNextDrawOrder.LayOn(made, below);
        Write(made, text);
        made.AddToScene(scene);
        return made;
    }

    internal static void Write(EnbInterfaceTextElementRenderObj to, string text)
    {
        Span<byte> bytes = stackalloc byte[Math.Min(text.Length, 0xFF) + 1];
        Encoding.Latin1.GetBytes(text.AsSpan(0, bytes.Length - 1), bytes);
        bytes[^1] = 0;
        to.SetTextWidgetText(bytes, 0);
    }

    protected override void Destruct()
    {
        if (View98.AfterPlays == _follow) View98.AfterPlays = null;
        DropImport();
        DropCompose();
        DropNews();
        DropGroups();
        DropAccounts();
        DropUpdate();
        Drop(ref _server);
        Drop(ref _check);
        Drop(ref _import);
        Drop(ref _register);
        Drop(ref _news);
        Drop(ref _repair);
        if (_remember is not null)
        {
            _remember.Object30?.RemoveFromScene();
            EnbGadget.Destroy(_remember);
            _remember = null;
        }
        Drop(ref _rememberText);
        Drop(ref _statusText);
        base.Destruct();
    }

    private static void Drop(ref Button button)
    {
        button.Gadget?.Object30?.RemoveFromScene();
        if (button.Gadget is not null) EnbGadget.Destroy(button.Gadget);
        Drop(ref button.Text);
        button = default;
    }

    private static void Drop(ref EnbInterfaceTextElementRenderObj? text)
    {
        text?.RemoveFromScene();
        text?.ReleaseRef();
        text = null;
    }

    public override void Step()
    {
        GiveKeysToQuestion(); // before the window would log in with an Enter
        base.Step();
        StepImport();
        StepCompose();
        StepNews();
        StepRepair();
        if (_server.Text is null) return;
        _follows = ComesCA || GoesCB;
        ShowOwn();
        StepUpdate();
        GiveKeysToQuestion();
    }

    private bool _follows;

    // The view has moved its models for this picture.
    private void Follow()
    {
        if (_follows && _server.Text is not null) Place();
    }

    // Each where the part is that it belongs to: the model slides in and out.
    private void Place()
    {
        Place(in _server);
        Place(in _check);
        Place(in _import);
        Place(in _register);
        Place(in _news);
        Place(in _repair);
        if (_password is not { } password) return;
        var row = _server.Of!.Transform;
        _statusText!.SetPosition(new Vector3(row.M14 + Words, row.M24 + _server.Middle.Y, row.M34));
        password.ValidateTransform();
        var at = password.Transform;
        ButtonsB4[1]!.GetBox(out var box);
        var mark = new Vector2(at.M14 - box.Extent.X + CheckBox * 0.5f, at.M24 - box.Extent.Y - BelowPassword - CheckBox * 0.5f);
        if (_remember?.Object30 is { } part) Fit(part, mark, new Vector2(CheckBox), at.M34);
        PlaceArrow();
        PlaceGroups();
        _rememberText!.SetPosition(new Vector3(mark.X + CheckBox * 0.5f + BesideBox, mark.Y, at.M34));
    }

    // A part of another model, in this size with its middle there.
    private static void Fit(EnbRenderObjClass part, Vector2 middle, Vector2 size, float z)
    {
        var m = EnbMatrix3D.Identity;
        part.SetTransform(m);
        var own = part.GetBoundingBox();
        m.M11 = size.X / (own.Extent.X * 2f);
        m.M22 = size.Y / (own.Extent.Y * 2f);
        (m.M14, m.M24, m.M34) = (middle.X - own.Center.X * m.M11, middle.Y - own.Center.Y * m.M22, z);
        part.SetTransform(m);
    }

    private void Place(in Button button)
    {
        if (button.Of is not { } of) return;
        of.ValidateTransform();
        var at = of.Transform;
        var place = new Vector3(at.M14 + button.Middle.X, at.M24 + button.Middle.Y, at.M34);
        if (button.Gadget?.Object30 is { } part)
        {
            var m = EnbMatrix3D.Identity;
            (m.M11, m.M22) = (button.Size.X / button.From.X, button.Size.Y / button.From.Y);
            (m.M14, m.M24, m.M34) = (place.X, place.Y, place.Z);
            part.SetTransform(m);
        }
        button.Text?.SetPosition(place with { X = place.X - button.TextLeft });
    }

    // What the stores say, written only when it is another thing.
    private void ShowOwn()
    {
        bool ready = !WaitsC9 && !ComesCA && !GoesCB && !IsBehind;
        var status = _own.Status;
        if (!ReferenceEquals(_shownServer, _own.Server)) Write(_server.Text!, _shownServer = _own.Server);
        if (!ReferenceEquals(_shownStatusText, _own.StatusText)) Write(_statusText!, _shownStatusText = _own.StatusText);
        if (status != _shownStatus)
        {
            bool room = _shownStatus == EnbNextServerStatus.Unknown || status == EnbNextServerStatus.Unknown;
            _shownStatus = status;
            if (room) MakeRoomForCheck();
            _statusText!.Paint(status switch { EnbNextServerStatus.Checking => _yellow, EnbNextServerStatus.Online => _green, _ => _red });
        }

        if (ready != _isReady)
        {
            _isReady = ready;
            _server.Gadget?.SetEnabled(ready);
            _import.Gadget?.SetEnabled(ready);
            _register.Gadget?.SetEnabled(ready);
            _news.Gadget?.SetEnabled(ready);
            _remember?.SetEnabled(ready);
            See(_server.Text!, ready);
            See(_import.Text!, ready);
            See(_register.Text!, ready);
            See(_news.Text!, ready);
            See(_rememberText!, ready);
        }
        bool repairs = ready && _own.CanRepair;
        if (_repair.Gadget is { } repair && repair.IsEnabled() != repairs)
        {
            repair.SetEnabled(repairs);
            See(_repair.Text!, repairs);
        }
        bool asks = ready && status is not (EnbNextServerStatus.Checking or EnbNextServerStatus.Unknown);
        if (_check.Gadget is { } check && check.IsEnabled() != asks)
        {
            check.SetEnabled(asks);
            See(_check.Text!, asks);
        }
        if (_remember is { } remember && remember.On64 != _own.RemembersLogin) remember.SetOn(_own.RemembersLogin);

        EnbInputHandlers.GetMousePosition(out float x, out float y);
        Light(ref _server, ready, x, y, _green);
        Light(ref _check, asks, x, y, _green);
        Light(ref _import, ready, x, y, _green);
        Light(ref _register, ready, x, y, _green);
        Light(ref _news, ready, x, y, _green);
        Light(ref _repair, repairs, x, y, _green);
        StepAccounts(ready);
        StepGroups(ready);
        ShowTips(ready);
    }

    // What the mouse is told; nothing while the window is off.
    private void ShowTips(bool ready)
    {
        (_import.Gadget as Part)?.Tell(ready && !(ListOpen && !Grouped) ? "Import your game accounts and character names from Net-7.org. Review them before saving." : null);
        if (_accounts is not { } accounts) return;
        (_arrow as Part)?.Tell(!ready || Grouped || accounts.Count != 0 ? null : accounts.IsBusy ? "Loading saved accounts..." : "No saved accounts for this server. Use Remember login when signing in, or Import Accounts to import from Net-7.org.");
        string? forget = !ready ? null : Grouped ? "Delete this group." : "Forget this login.", edit = ready ? "Edit this group." : null;
        foreach (var part in _forgets) (part as Part)?.Tell(forget);
        (_deleteChosen as Part)?.Tell(forget);
        foreach (var part in _edits) (part as Part)?.Tell(edit);
    }

    private static void See(EnbInterfaceTextElementRenderObj text, bool on)
    {
        text.Field2FC = on ? 1f : 0.33f;
        text.Byte4C5 = 0;
    }

    private static void Light(ref Button button, bool can, float x, float y, EnbTextColour? green)
    {
        bool lit = can && button.Gadget?.HitTest(x, y) == true;
        if (lit == button.Lit) return;
        button.Lit = lit;
        button.Text!.Paint(lit ? green : button.Plain);
    }

    /// <summary>The window of the import, as long as it is there; this one waits behind it.</summary>
    public EnbNextImportWindow? ImportWindow { get; private set; }

    private bool OpenImport()
    {
        if (_own.Import is not { } import) return false;
        StandBack();
        ImportWindow = new EnbNextImportWindow(View98, Scene44, import);
        ImportWindow.Open();
        return true;
    }

    private void StepImport()
    {
        if (ImportWindow is not { } window) return;
        if (window.Open7C) window.Step();       // the view steps its screen alone
        if (window.Open7C) return;
        DropImport();
        ComeBack();
    }

    private void DropImport()
    {
        if (ImportWindow is not { } window) return;
        ImportWindow = null;
        window.SetView(null, false);
        window.Release();
    }

    public override bool OnAction(int action)
    {
        if (IsBehind || SaysUpdate || AsksRepair) return true;
        if (action == ActionQuit && _forgetting != Guid.Empty && !View98.Asks228 && View98.Object34 is IEnbViewQuestion { Open7C: true } question)
        {
            question.Close(); // Escape is no
            return true;
        }
        if (!WaitsC9 && !ComesCA && !GoesCB && OnGroupAction(action))
        {
            EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);
            return true;
        }
        if (ListOpen && !WaitsC9 && !ComesCA && !GoesCB && OnListAction(action)) return true;
        if (action < ActionServer) return base.OnAction(action);
        if (WaitsC9 || ComesCA || GoesCB) return false;
        switch (action)
        {
            case ActionServer:
                _own.ChooseNextServer();
                break;
            case ActionCheck:
                _own.AskStatus();
                break;
            case ActionRemember:
                _own.RemembersLogin = !_own.RemembersLogin;
                break;
            case ActionImport:
                if (!OpenImport()) return false;
                break;
            case ActionNews:
                OpenNews();
                break;
            case ActionRepair:
                if (!AskToRepair()) return false;
                break;
            case ActionBoxBefore:
                GoBackTo(1); // from no box to the last one
                break;
            case ActionList when _accounts is not null:
                OpenList();
                break;
            default:
                return false;
        }
        EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);
        return true;
    }
}
