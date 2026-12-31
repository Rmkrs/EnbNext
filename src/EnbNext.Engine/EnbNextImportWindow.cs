using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The import of the accounts of the site behind its window; the App has it.</summary>
public interface IEnbNextImport
{
    /// <summary>The site is asked, or the accounts are saved just now.</summary>
    bool IsBusy { get; }

    /// <summary>What the player is to know. The same object as long as it is the same.</summary>
    string Status { get; }

    /// <summary>The name for the site that was used before, or an empty one.</summary>
    string SiteUser { get; }

    /// <summary>What came: a line for each account; null as long as nothing did.</summary>
    IReadOnlyList<string>? Found { get; }

    /// <summary>The accounts are saved, or the window is not wanted any more: it closes.</summary>
    bool IsOver { get; }

    /// <summary>The window has come.</summary>
    void Begin();

    /// <summary>The accounts are asked for. Both without their zero; the spans are the window's and are cleared behind this.</summary>
    void Read(ReadOnlySpan<byte> user, ReadOnlySpan<byte> password);

    /// <summary>What was found is saved.</summary>
    void Apply();

    /// <summary>The window has gone: what is on its way is given up.</summary>
    void End();
}

/// <summary>Not in the original client: the window that brings the accounts of the site into the list of the login screen. First the name and the password for the site, then what was found, to be looked at and applied. The boxes and the buttons are those
/// of FE01A, from a model of the window's own; the frame is that of a question. Nothing of it is in client.exe. <para>The units are those of a screen of 640 x 480, (0, 0) in its middle.</para></summary>
public sealed unsafe class EnbNextImportWindow : EnbInterfaceWindow
{
    public const int ActionUser = 1, ActionPassword = 2, ActionCancel = 3, ActionGo = 4, ActionNextBox = 5;
    private const int ActionUp = 6, ActionDown = 7;

    /// <summary>As many as the site takes.</summary>
    public const int MostCharacters = 128;

    /// <summary>How many lines of what was found are seen at a time.</summary>
    public const int Rows = 14;

    private const float Width = 460f, SmallHeight = 190f, LargeHeight = 360f, Edge = 14f, RowHeight = 16f;
    private const float BoxHeight = 23f, BoxesApart = 32f;

    private static ReadOnlySpan<byte> LeftText => "N_fe01a\0"u8;
    private static ReadOnlySpan<byte> MiddleText => "Register_fe01a\0"u8;

    private readonly EnbCharacterView _view;
    private readonly IEnbNextImport _import;
    private readonly EnbTextColour? _green = EnbTextStyleManager.Instance!.FindColour("FA_GREEN\0"u8);
    private EnbDynamicWindow? _frame;
    private EnbRenderObjClass? _model;
    private readonly EnbRenderObjClass?[] _parts = new EnbRenderObjClass?[4];
    private readonly EnbNextLoginInterface.Part?[] _buttons = new EnbNextLoginInterface.Part?[4];
    private readonly EnbInterfaceTextElementRenderObj?[] _buttonTexts = new EnbInterfaceTextElementRenderObj?[2];
    private EnbInterfaceTextElementRenderObj? _title, _userCaption, _passwordCaption;
    // The window has room for two lines and grows for more; nine are the most a screen has room for.
    private readonly EnbInterfaceTextElementRenderObj?[] _status = new EnbInterfaceTextElementRenderObj?[9];
    private int _statusLines = 2;
    private readonly EnbInterfaceTextElementRenderObj?[] _rows = new EnbInterfaceTextElementRenderObj?[Rows];
    private EnbInterfaceTextElementRenderObj? _scroll;
    private string? _shownStatus;
    private IReadOnlyList<string>? _shownFound;
    private readonly List<string> _lines = [];
    private int _first, _box, _lit = -1;
    private bool _ready = true;

    /// <summary>One of the boxes takes the letters.</summary>
    private bool _types;

    /// <summary>What was typed was sent: when that has an end he types on.</summary>
    private bool _sent;

    /// <summary>The boxes; the password's shows stars.</summary>
    public EnbTextGadget? User { get; private set; }
    public EnbTextGadget? Password { get; private set; }

    /// <summary>For the tests: 0 the box of the name, 1 that of the password, 2 Cancel, 3 Import or Apply.</summary>
    public EnbButtonGadget? GetButton(int which) => _buttons[which];
    public string Title => Encoding.Latin1.GetString(_title!.Text.Text);
    public string GoText => Encoding.Latin1.GetString(_buttonTexts[1]!.Text.Text);
    public string StatusText => string.Join(" ", _status.Where(x => !x!.IsHidden()).Select(x => Encoding.Latin1.GetString(x!.Text.Text))).Trim();
    public string ScrollText => _scroll!.IsHidden() ? "" : Encoding.Latin1.GetString(_scroll.Text.Text);
    public string[] Seen => [.. _rows.Where(x => !x!.IsHidden()).Select(x => Encoding.Latin1.GetString(x!.Text.Text))];

    public EnbNextImportWindow(EnbCharacterView view, IEnbSceneClass? scene, IEnbNextImport import) : base(view, scene, 0x84)
    {
        _view = view;
        _import = import;
        Interlocked.Increment(ref EnbRetailHeap.ClearsFreed); // until it has let go of its last text
        if (scene is null) return;
        var layer = new EnbRenderLayer();
        layer.SetScene(scene);
        layer.SetCamera(view.GetUiCamera());
        var sort = new EnbLocalInterfaceSort(this);
        try { Make(in layer, scene); }
        finally
        {
            sort.Close();
            layer.Release();
        }
    }

    private void Make(in EnbRenderLayer layer, IEnbSceneClass scene)
    {
        _frame = new EnbDynamicWindow("DIALOG_BOX_WINDOW"u8);
        if (_frame.RenderObject08 is { } robj) EnbRenderObjectInstanceLocal.SetModelBits(robj, 0x10000, false);
        _frame.SetSortLevel(EnbNextDrawOrder.Frame);
        var on = _frame.RenderObject08;
        _title = MakeText(EnbNextLoginInterface.TitleText, scene, on);
        for (int i = 0; i < _status.Length; i++) _status[i] = MakeText(MiddleText, scene, on);
        _userCaption = MakeText(LeftText, scene, on);
        _passwordCaption = MakeText(LeftText, scene, on);
        EnbNextLoginInterface.Write(_userCaption, "Net-7.org username:");
        EnbNextLoginInterface.Write(_passwordCaption, "Net-7.org password:");
        for (int i = 0; i < Rows; i++) _rows[i] = MakeText(LeftText, scene, on);
        _scroll = MakeText(MiddleText, scene, on);

        // The two boxes stand as they do on the login screen, in a model of their own, of which nothing else is seen.
        if (EnbW3DAssetManager.Instance!.CreateRenderObj("FE01A") is not { } model) return;
        _model = model;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(model, true);
        for (int i = 0; i < model.GetNumSubObjects(); i++)
        {
            if (model.GetSubObject(i) is not { } part) continue;
            part.SetHidden(true);
            part.ReleaseRef();
        }

        model.AddToScene(scene);
        string[] names = ["BUTTON_NAME", "BUTTON_PASSWORD"];
        for (int i = 0; i < 4; i++)
        {
            var part = i < 2 ? model.GetSubObjectByName(names[i]) : EnbW3DAssetManager.Instance.CreateRenderObj("FE01A.BUTTON_NAME");
            if (part is null) continue;
            _parts[i] = part;
            if (i < 2) part.SetHidden(false);
            else
            {
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, true);
                part.AddToScene(scene);
                _buttonTexts[i - 2] = MakeText(MiddleText, scene, part);
            }
            _buttons[i] = new EnbNextLoginInterface.Part(part, in layer, 0x1055, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Gadgets64.Add(_buttons[i], i + 1, View48, true, true);
        }

        EnbNextLoginInterface.Write(_buttonTexts[0]!, "Cancel");
        User = MakeBox("Name_fe01a\0"u8, model, in layer);
        Password = MakeBox("Password_fe01a\0"u8, model, in layer);
        Password.AsStars5C = true;
        AddKey(0x1B, ActionCancel);
        AddKey(0xD, ActionGo);
        AddKey(9, ActionNextBox);
        var back = new EnbInputEvent { Key = 9, Flags = 0x100 };
        Keys4C.Add(in back, ActionNextBox); // there are two
        AddKey(0x101, ActionUp);
        AddKey(0x102, ActionDown);
        ShowPage();
    }

    private EnbTextGadget MakeBox(ReadOnlySpan<byte> style, EnbRenderObjClass model, in EnbRenderLayer layer)
    {
        var box = new EnbTextGadget(this, MostCharacters, style, model, 0x2C0, null) { Pastes = true };
        _buttons[0]!.GetBox(out var place);
        box.Width58 = (place.Extent.X - 4f) / model.GetBoundingBox().Extent.X; // a long text is cut to the box
        box.SetText(null, false);
        box.SetView(in layer);
        Gadgets64.Add(box, 0, View48, true, true);
        return box;
    }

    private static EnbInterfaceTextElementRenderObj MakeText(ReadOnlySpan<byte> style, IEnbSceneClass scene, EnbRenderObjClass? below)
    {
        var made = new EnbInterfaceTextElementRenderObj(style, null, "\0"u8);
        EnbNextDrawOrder.LayOn(made, below);
        made.AddToScene(scene);
        return made;
    }

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    public override void Open()
    {
        if (Open7C || _model is null) return;
        var sort = new EnbLocalInterfaceSort(this);
        try { OpenBase(); }
        finally { sort.Close(); }
        _import.Begin();
        string user = _import.SiteUser;
        Span<byte> bytes = stackalloc byte[Math.Min(user.Length, MostCharacters) + 1];
        Encoding.Latin1.GetBytes(user.AsSpan(0, bytes.Length - 1), bytes);
        bytes[^1] = 0;
        GoToBox(0);
        fixed (byte* p = bytes) User!.SetText(p, false);
    }

    public override void Close()
    {
        if (!Open7C) return;
        LeaveBoxes();
        Password!.SetText(null, false);
        CloseBase();
        _import.End();
    }

    protected override void Destruct()
    {
        Close();
        Password?.SetText(null, false);
        for (int i = 0; i < 4; i++)
        {
            if (i >= 2) _parts[i]?.RemoveFromScene();
            if (_buttons[i] is { } button) EnbGadget.Destroy(button);
            _buttons[i] = null;
            _parts[i]?.ReleaseRef();
            _parts[i] = null;
        }

        if (User is not null) EnbGadget.Destroy(User);
        if (Password is not null) EnbGadget.Destroy(Password);
        User = Password = null;
        _model?.RemoveFromScene();
        _model?.ReleaseRef();
        _model = null;
        foreach (ref var text in _buttonTexts.AsSpan()) Drop(ref text);
        foreach (ref var text in _status.AsSpan()) Drop(ref text);
        foreach (ref var text in _rows.AsSpan()) Drop(ref text);
        Drop(ref _title);
        Drop(ref _userCaption);
        Drop(ref _passwordCaption);
        Drop(ref _scroll);
        if (_frame is not null)
        {
            _frame.RemoveFromScene();
            _frame.Clear(false);
            _frame.ReleaseRef();
            _frame = null;
        }
        base.Destruct();
        Interlocked.Decrement(ref EnbRetailHeap.ClearsFreed);
    }

    private static void Drop(ref EnbInterfaceTextElementRenderObj? text)
    {
        text?.RemoveFromScene();
        text?.ReleaseRef();
        text = null;
    }

    // ---- what is seen ----

    private bool IsReview => _shownFound is not null;

    // One page or the other: the boxes, or what was found.
    private void ShowPage()
    {
        bool review = IsReview;
        float grown = RowHeight * (_statusLines - 2) * 0.5f, top = (review ? LargeHeight : SmallHeight) * 0.5f + grown;
        _frame!.RemoveFromScene();
        _frame.SetLeastSize(new Vector2(Width, top * 2f));
        _frame.LayOut(new Vector2(Width, top * 2f));
        var middle = Vector2.Zero;
        _frame.CentreOn(ref middle);
        _frame.AddToScene(Scene44);

        EnbNextLoginInterface.Write(_title!, review ? "Review imported accounts" : "Import Accounts from Net-7.org");
        Put(_title!, 0f, top - Edge - RowHeight * 0.5f);
        EnbNextLoginInterface.Write(_buttonTexts[1]!, review ? "Apply" : "Import");

        // The model stands so that its boxes come to the right half.
        float boxes = 30f + grown;
        var m = EnbMatrix3D.Identity;
        _model!.SetTransform(m);
        _model.UpdateSubObjectTransforms();
        _buttons[0]!.GetBox(out var name);
        (m.M14, m.M24) = (60f - name.Center.X, boxes - name.Center.Y);
        _model.SetTransform(m);
        _model.UpdateSubObjectTransforms();
        for (int i = 0; i < 2; i++) _parts[i]?.SetHidden(review);
        User?.Text44?.SetHidden(review);
        Password?.Text44?.SetHidden(review);
        _userCaption!.SetHidden(review);
        _passwordCaption!.SetHidden(review);
        Put(_userCaption, -Width * 0.5f + 40f, boxes);
        Put(_passwordCaption, -Width * 0.5f + 40f, boxes - BoxesApart);

        float button = -top + Edge + BoxHeight * 0.5f;
        for (int i = 2; i < 4; i++)
        {
            float x = i == 2 ? -80f : 80f;
            var at = EnbMatrix3D.Identity;
            (at.M14, at.M24) = (x, button);
            _parts[i]?.SetTransform(at);
            Put(_buttonTexts[i - 2]!, x, button);
        }

        for (int i = 0; i < _status.Length; i++) Put(_status[i]!, 0f, button + BoxHeight * 0.5f + RowHeight * (_statusLines - i) - 2f);
        for (int i = 0; i < Rows; i++) Put(_rows[i]!, -Width * 0.5f + Edge + 6f, top - Edge - RowHeight * (i + 2));
        Put(_scroll!, 0f, top - Edge - RowHeight * (Rows + 2));
        ShowRows();
    }

    private static void Put(EnbInterfaceTextElementRenderObj text, float x, float y) => text.SetPosition(new Vector3(x, y, 0f));

    private int MostFirst => Math.Max(0, _lines.Count - Rows);

    private void ShowRows()
    {
        _first = Math.Clamp(_first, 0, MostFirst);
        for (int i = 0; i < Rows; i++)
        {
            bool seen = IsReview && _first + i < _lines.Count;
            if (seen) EnbNextLoginInterface.Write(_rows[i]!, _lines[_first + i]);
            _rows[i]!.SetHidden(!seen);
        }

        bool scrolls = IsReview && _lines.Count > Rows;
        if (scrolls) EnbNextLoginInterface.Write(_scroll!, $"Scroll to review ({_first + 1}-{_first + Rows} / {_lines.Count})");
        _scroll!.SetHidden(!scrolls);
    }

    // A line for each account, broken where it is too wide.
    private void TakeLines(IReadOnlyList<string> found)
    {
        _lines.Clear();
        if (found.Count == 0) _lines.Add("No game accounts were found on this website login.");
        foreach (string line in found) Break(line, Width - 2f * (Edge + 6f), _lines);
    }

    private void Break(string line, float width, List<string> to) => EnbNextLoginInterface.Break(_rows[0]!, line, width, to);

    private bool OnWheel(bool down)
    {
        if (!IsReview) return false;
        _first += down ? 1 : -1;
        ShowRows();
        return true;
    }

    // ---- the frame ----

    public override void Step()
    {
        if (_import.IsOver)
        {
            Close();
            return;
        }

        if (!ReferenceEquals(_shownFound, _import.Found))
        {
            _shownFound = _import.Found;
            _first = 0;
            if (_shownFound is { } found)
            {
                TakeLines(found);
                LeaveBoxes();
            }
            var sort = new EnbLocalInterfaceSort(this);
            try { ShowPage(); }
            finally { sort.Close(); }
        }

        bool ready = !_import.IsBusy;
        string status = ready ? _import.Status : IsReview ? "Saving accounts..." : "Importing accounts...";
        if (!ReferenceEquals(status, _shownStatus)) ShowStatus(_shownStatus = status);
        if (ready != _ready)
        {
            _ready = ready;
            for (int i = 0; i < 4; i++) if (i != 2) _buttons[i]?.SetEnabled(ready);
            _buttonTexts[1]!.Field2FC = ready ? 1f : 0.33f;
            _buttonTexts[1]!.Byte4C5 = 0;
            if (!ready) LeaveBoxes();
        }

        if (_sent && ready && !IsHeld)
        {
            _sent = false;
            if (!IsReview) GoToBox(User!.GetLength() == 0 ? 0 : 1);
        }

        User!.Update();
        Password!.Update();
        if (_types && !User.Active3C && !Password.Active3C)
        {
            // The box was left: with Tab, with Escape or with Enter.
            _types = false;
            bool tab = User.Tab39 || Password.Tab39, escape = User.Escape3A || Password.Escape3A;
            User.Tab39 = Password.Tab39 = User.Escape3A = Password.Escape3A = false;
            if (tab) GoToBox(_box ^ 1);
            else if (OnAction(escape ? ActionCancel : ActionGo) && !Open7C) return;
        }

        EnbInputHandlers.GetMousePosition(out float x, out float y);
        int lit = _buttons[2]?.HitTest(x, y) == true ? 0 : ready && _buttons[3]?.HitTest(x, y) == true ? 1 : -1;
        if (lit == _lit) return;
        _lit = lit;
        for (int i = 0; i < 2; i++) _buttonTexts[i]!.Paint(lit == i ? _green : _scroll!.Colour1E0);
    }

    private void LeaveBoxes()
    {
        _types = false;
        User!.SetActive(false);
        Password!.SetActive(false);
    }

    // The window is as high as they need.
    private void ShowStatus(string status)
    {
        List<string> lines = [];
        Break(status, Width - 2f * Edge, lines);
        int rows = Math.Clamp(lines.Count, 2, _status.Length);
        if (rows != _statusLines)
        {
            _statusLines = rows;
            var sort = new EnbLocalInterfaceSort(this);
            try { ShowPage(); }
            finally { sort.Close(); }
        }

        for (int i = 0; i < _status.Length; i++)
        {
            bool seen = i < lines.Count;
            if (seen) EnbNextLoginInterface.Write(_status[i]!, lines[i]);
            _status[i]!.SetHidden(!seen);
        }
    }

    // ---- what the player does ----

    private void GoToBox(int box)
    {
        _box = box;
        _types = true;
        var to = (box == 0 ? User : Password)!;
        (box == 0 ? Password : User)!.SetActive(false);
        to.Typed3B = true; // else a text that nobody typed goes, and that is the name of the last time
        to.SetActive(true);
    }

    private bool _typed;

    /// <summary>A dialog is over it: it keeps what stands in it, and takes neither keys nor clicks.</summary>
    internal bool IsHeld
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (value)
            {
                _typed = _types;
                LeaveBoxes();
            }
            else if (_typed && _ready && !IsReview) GoToBox(_box);
        }
    }

    public override bool OnAction(int action)
    {
        if (IsHeld) return true;
        if (action == ActionCancel)
        {
            Close();
            return true;
        }
        if (action is ActionUp or ActionDown) return OnWheel(action == ActionDown); // the list is all there is in the window, so wherever the pointer stands
        if (!_ready) return true;
        switch (action)
        {
            case ActionUser when !IsReview:
            case ActionPassword when !IsReview:
                GoToBox(action - ActionUser);
                return true;
            case ActionNextBox:
                if (!IsReview) GoToBox(_box ^ 1);
                return true;
            case ActionGo:
                if (IsReview) _import.Apply();
                else Read();
                return true;
        }
        return false;
    }

    // The copies are cleared behind it, and so is the box of the password.
    private void Read()
    {
        byte* user = User!.CopyText(), password = Password!.CopyText();
        var second = new Span<byte>(password, EnbStringEditor.StrLen(password));
        try { _import.Read(new ReadOnlySpan<byte>(user, EnbStringEditor.StrLen(user)), second); }
        finally
        {
            second.Clear();
            EnbRetailHeap.FreeMemory(user);
            EnbRetailHeap.FreeMemory(password);
            Password.SetText(null, false);
            _sent = true;
        }
    }
}
