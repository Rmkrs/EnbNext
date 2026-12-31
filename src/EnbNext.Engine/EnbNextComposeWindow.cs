using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Who is in a group: an account by its Id, and one of its characters. An account that has been forgotten is not among those of the server.</summary>
public readonly record struct EnbNextMember(Guid Account, string Character);

/// <summary>A group that is put together, behind its window; the App has it. The accounts are those of the server that is chosen and stay the same while the window is there.</summary>
public interface IEnbNextComposer
{
    int AccountCount { get; }

    /// <summary>Never <see cref="Guid.Empty"/>.</summary>
    Guid GetId(int account);
    string GetLogin(int account);

    /// <summary>Its password is kept: a group logs in without asking.</summary>
    bool HasPassword(int account);

    int GetCharacterCount(int account);
    string GetCharacter(int account, int index);

    /// <summary>The group as it is, or an empty name and nobody.</summary>
    string Name { get; }
    IReadOnlyList<EnbNextMember> Members { get; }

    /// <summary>It is saved just now.</summary>
    bool IsBusy { get; }

    /// <summary>What the player is to know. The same object as long as it is the same.</summary>
    string Status { get; }

    /// <summary>It is saved, or the window is not wanted any more: it closes.</summary>
    bool IsOver { get; }

    /// <summary>There is a group of that name already; the player is asked before it is written over.</summary>
    bool IsTaken(string name);

    /// <summary>The form was cleared: from here on it is a new group. The one that was edited stays as it was saved, and <see cref="Save"/> does not write over it.</summary>
    void BeginAnew();

    /// <summary>The name has no blank at its ends. The members in the order in which they log in.</summary>
    void Save(string name, ReadOnlySpan<EnbNextMember> members);

    /// <summary>The window has gone.</summary>
    void End();
}

/// <summary>Not in the original client: "Compose group", the window in which a group of characters is put together: its name, the accounts of the server on cards with their characters, one of each account, two to six in all, and the order in which they log in.
/// The box and the buttons are those of FE01A, the frames those of a question. Nothing of it is in client.exe. <para>The places are those of a screen of 640 x 480 from its upper left corner.</para></summary>
public sealed unsafe class EnbNextComposeWindow : EnbInterfaceWindow
{
    public const int ActionName = 1, ActionClear = 2, ActionCancel = 3, ActionSave = 4, ActionPrevious = 5, ActionNext = 6, ActionUp = 10, ActionDown = 20, ActionCharacter = 100;

    /// <summary>The cards of a page, the characters an account can have, how many a group has.</summary>
    public const int Cards = 9, Characters = 5, LeastMembers = 2, MostMembers = 6;

    /// <summary>The letters of a name.</summary>
    public const int MostLetters = 40;

    private const string ToChoose = "Select 2 to 6 characters, one per account.";

    private static ReadOnlySpan<byte> MiddleText => "Register_fe01a\0"u8;

    /// <summary>A button with its text; one that cannot be pressed is dim.</summary>
    private struct Button
    {
        public EnbButtonGadget? Gadget;
        public EnbInterfaceTextElementRenderObj? Text;
        public EnbTextColour? Plain;
        public bool Lit, Off;
        public string? Shown;
    }

    private enum Asked { Nothing, Clear, Overwrite }

    private readonly EnbCharacterView _view;
    private readonly IEnbNextComposer _composer;
    private readonly EnbTextColour? _green = EnbTextStyleManager.Instance!.FindColour("FA_GREEN\0"u8);
    private EnbDynamicWindow? _frame;
    private readonly EnbDynamicWindow?[] _cards = new EnbDynamicWindow?[Cards];
    private readonly EnbInterfaceTextElementRenderObj?[] _logins = new EnbInterfaceTextElementRenderObj?[Cards], _order = new EnbInterfaceTextElementRenderObj?[MostMembers];
    private EnbInterfaceTextElementRenderObj? _title, _caption, _orderTitle, _status;
    private EnbRenderObjClass? _model;
    private Vector2 _buttonSize;
    private Button _box, _clear, _cancel, _save, _previous, _next;
    private readonly Button[] _ups = new Button[MostMembers], _downs = new Button[MostMembers], _characters = new Button[Cards * Characters];
    private readonly EnbNextMember[] _members = new EnbNextMember[MostMembers];
    private readonly Guid[] _shownIds = new Guid[Cards]; // whom each card shows
    private int _page;
    private Asked _asked;
    private string? _shownStatus;
    private bool _changed = true, _busy;

    public EnbTextGadget? Name { get; private set; }
    public int MemberCount { get; private set; }

    /// <summary>For the tests.</summary>
    public ReadOnlySpan<EnbNextMember> Members => _members.AsSpan(0, MemberCount);
    public EnbButtonGadget? GetButton(int action) => Find(action).Gadget;
    public EnbInterfaceTextElementRenderObj? GetText(int action) => Find(action).Text;
    public string StatusText => Of(_status);
    public string GetLoginText(int card) => Of(_logins[card]);
    public string GetOrderText(int place) => Of(_order[place]);
    public bool HasCard(int card) => _cards[card]!.RenderObject08 is { } robj && !robj.IsHidden();

    private static string Of(EnbInterfaceTextElementRenderObj? text) => text is null || text.IsHidden() ? "" : Encoding.Latin1.GetString(text.Text.Text);

    private ref Button Find(int action)
    {
        switch (action)
        {
            case ActionName: return ref _box;
            case ActionClear: return ref _clear;
            case ActionCancel: return ref _cancel;
            case ActionSave: return ref _save;
            case ActionPrevious: return ref _previous;
            case ActionNext: return ref _next;
            case >= ActionUp and < ActionUp + MostMembers: return ref _ups[action - ActionUp];
            case >= ActionDown and < ActionDown + MostMembers: return ref _downs[action - ActionDown];
            default: return ref _characters[action - ActionCharacter];
        }
    }

    public EnbNextComposeWindow(EnbCharacterView view, IEnbSceneClass? scene, IEnbNextComposer composer) : base(view, scene, 0x84)
    {
        _view = view;
        _composer = composer;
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

    // ---- its parts ----

    private void Make(in EnbRenderLayer layer, IEnbSceneClass scene)
    {
        // The model of the login screen, of which nothing is seen but the letters of its box.
        if (EnbW3DAssetManager.Instance!.CreateRenderObj("FE01A") is not { } model) return;
        _model = model;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(model, true);
        for (int i = 0; i < model.GetNumSubObjects(); i++)
        {
            if (model.GetSubObject(i) is not { } part) continue;
            part.SetHidden(true);
            part.ReleaseRef();
        }

        _frame = MakeFrame("DIALOG_BOX_WINDOW"u8, EnbNextDrawOrder.Frame, scene, 70f, 35f, 500f, 405f);
        for (int i = 0; i < Cards; i++) _cards[i] = MakeFrame("DIALOG_BOX_INFO"u8, EnbNextDrawOrder.Frame - 1, scene, CardX(i), CardY(i), 102f, 97f);
        _title = MakeText(_frame.RenderObject08, scene, 80f, 40f, 480f, 16f, "Compose group", EnbNextLoginInterface.TitleText);
        _caption = MakeText(_frame.RenderObject08, scene, 80f, 59f, 76f, 16f, "Group name:");
        _orderTitle = MakeText(_frame.RenderObject08, scene, 405f, 84f, 150f, 15f, "Launch order");
        _status = MakeText(_frame.RenderObject08, scene, 80f, 389f, 480f, 18f, "");

        if (EnbW3DAssetManager.Instance.CreateRenderObj("FE01A.BUTTON_NAME") is not { } measure) return;
        ref readonly var size = ref measure.GetBoundingBox();
        _buttonSize = new Vector2(size.Extent.X * 2f, size.Extent.Y * 2f);
        measure.ReleaseRef();
        MakeButton(in layer, scene, ActionName, 160f, 59f, 240f, 16f, "");
        MakeButton(in layer, scene, ActionClear, 430f, 59f, 130f, 16f, "Clear form");
        MakeButton(in layer, scene, ActionCancel, 80f, 411f, 230f, 19f, "Cancel");
        MakeButton(in layer, scene, ActionSave, 320f, 411f, 240f, 19f, "Save");
        MakeButton(in layer, scene, ActionPrevious, 405f, 320f, 150f, 18f, "Previous accounts");
        MakeButton(in layer, scene, ActionNext, 405f, 342f, 150f, 18f, "Next accounts");
        for (int i = 0; i < MostMembers; i++)
        {
            _order[i] = MakeText(_frame.RenderObject08, scene, 405f, 105f + i * 29f, 100f, 20f, "");
            MakeButton(in layer, scene, ActionUp + i, 507f, 105f + i * 29f, 23f, 20f, "Up");
            MakeButton(in layer, scene, ActionDown + i, 532f, 105f + i * 29f, 28f, 20f, "Down");
        }

        for (int i = 0; i < Cards; i++)
        {
            _logins[i] = MakeText(_cards[i]!.RenderObject08, scene, CardX(i) + 3f, CardY(i) + 3f, 96f, 12f, "");
            for (int c = 0; c < Characters; c++) MakeButton(in layer, scene, ActionCharacter + i * Characters + c, CardX(i) + 4f, CardY(i) + 18f + c * 14f, 94f, 13f, "");
        }

        model.AddToScene(scene);
        PlaceBox(model);
        Name = new EnbTextGadget(this, MostLetters, "Name_fe01a\0"u8, model, 0x2C0, null) { Pastes = true };
        Name.SetText(null, false);
        Name.SetView(in layer);
        Gadgets64.Add(Name, 0, View48, true, true);
        AddKey(0x1B, ActionCancel);
    }

    private static float CardX(int card) => 80f + card % 3 * 106f;
    private static float CardY(int card) => 82f + card / 3 * 101f;
    private static Vector2 MiddleOf(float x, float y, float width, float height) => new(x + width * 0.5f - 320f, 240f - y - height * 0.5f);

    private static EnbDynamicWindow MakeFrame(ReadOnlySpan<byte> name, int level, IEnbSceneClass scene, float x, float y, float width, float height)
    {
        var frame = new EnbDynamicWindow(name);
        if (frame.RenderObject08 is { } robj) EnbRenderObjectInstanceLocal.SetModelBits(robj, 0x10000, false);
        frame.SetSortLevel(level);
        frame.SetLeastSize(new Vector2(width, height));
        frame.LayOut(new Vector2(width, height));
        var middle = MiddleOf(x, y, width, height);
        frame.CentreOn(ref middle);
        frame.AddToScene(scene);
        return frame;
    }

    private static EnbInterfaceTextElementRenderObj MakeText(EnbRenderObjClass? below, IEnbSceneClass scene, float x, float y, float width, float height, string text, ReadOnlySpan<byte> style = default)
    {
        var made = new EnbInterfaceTextElementRenderObj(style.IsEmpty ? MiddleText : style, null, "\0"u8);
        EnbNextDrawOrder.LayOn(made, below);
        EnbNextLoginInterface.Write(made, text);
        made.AddToScene(scene);
        made.SetPosition(new Vector3(MiddleOf(x, y, width, height), 0f));
        return made;
    }

    private void MakeButton(in EnbRenderLayer layer, IEnbSceneClass scene, int action, float x, float y, float width, float height, string text)
    {
        ref var made = ref Find(action);
        if (EnbW3DAssetManager.Instance!.CreateRenderObj("FE01A.BUTTON_NAME") is { } part)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, true);
            var m = EnbMatrix3D.Identity;
            var middle = MiddleOf(x, y, width, height);
            (m.M11, m.M22, m.M14, m.M24) = (width / _buttonSize.X, height / _buttonSize.Y, middle.X, middle.Y);
            part.SetTransform(m);
            part.AddToScene(scene);
            made.Gadget = new EnbNextLoginInterface.Part(part, in layer, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Gadgets64.Add(made.Gadget, action, View48, true, true);
            part.ReleaseRef();
        }

        made.Text = MakeText(made.Gadget?.Object30, scene, x, y, width, height, text);
        made.Plain = made.Text.Colour1E0;
        made.Shown = text;
    }

    // The model stands so that the letters of its box come into ours.
    private void PlaceBox(EnbRenderObjClass model)
    {
        model.SetTransform(EnbMatrix3D.Identity);
        model.UpdateSubObjectTransforms();
        if (model.GetSubObjectByName("BUTTON_NAME") is not { } part) return;
        var middle = MiddleOf(160f, 59f, 240f, 16f);
        ref readonly var box = ref part.GetBoundingBox();
        var m = EnbMatrix3D.Identity;
        (m.M14, m.M24) = (middle.X - box.Center.X, middle.Y - box.Center.Y);
        part.ReleaseRef();
        model.SetTransform(m);
        model.UpdateSubObjectTransforms();
    }

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    public override void Open()
    {
        if (Open7C || Name is null) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenBase();
            Name.SetActive(true);
            TakeName(_composer.Name);
            var there = _composer.Members;
            MemberCount = Math.Min(there.Count, MostMembers);
            for (int i = 0; i < MemberCount; i++) _members[i] = there[i];
            Show();
        }
        finally { sort.Close(); }
    }

    public override void Close()
    {
        if (!Open7C) return;
        if (_asked != Asked.Nothing) (_view.Object34 as IEnbViewQuestion)?.Close();
        _asked = Asked.Nothing;
        Name!.SetActive(false);
        CloseBase();
        _composer.End();
    }

    protected override void Destruct()
    {
        Close();
        for (int action = ActionName; action <= ActionNext; action++) Drop(ref Find(action));
        for (int i = 0; i < MostMembers; i++)
        {
            Drop(ref _ups[i]);
            Drop(ref _downs[i]);
            Drop(ref _order[i]);
        }

        foreach (ref var button in _characters.AsSpan()) Drop(ref button);
        foreach (ref var text in _logins.AsSpan()) Drop(ref text);
        if (Name is not null) EnbGadget.Destroy(Name);
        Name = null;
        _model?.RemoveFromScene();
        _model?.ReleaseRef();
        _model = null;
        Drop(ref _title);
        Drop(ref _caption);
        Drop(ref _orderTitle);
        Drop(ref _status);
        foreach (ref var card in _cards.AsSpan()) Drop(ref card);
        Drop(ref _frame);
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

    private static void Drop(ref EnbDynamicWindow? frame)
    {
        if (frame is null) return;
        frame.RemoveFromScene();
        frame.Clear(false);
        frame.ReleaseRef();
        frame = null;
    }

    // ---- what is seen ----

    private static void Hide(ref Button button, bool on)
    {
        button.Gadget?.SetHidden(on);
        button.Text!.SetHidden(on);
    }

    private static void Allow(ref Button button, bool can)
    {
        if (button.Off != can) return;
        button.Off = !can;
        button.Gadget?.SetEnabled(can);
        button.Text!.Field2FC = can ? 1f : 0.33f;
        button.Text.Byte4C5 = 0;
    }

    private void Light(ref Button button, bool on)
    {
        if (button.Lit == on) return;
        button.Lit = on;
        button.Text!.Paint(on ? _green : button.Plain);
    }

    private static void Write(ref Button button, string text)
    {
        if (button.Shown == text) return;
        button.Shown = text;
        EnbNextLoginInterface.Write(button.Text!, text);
    }

    private int Pages => Math.Max(1, (_composer.AccountCount + Cards - 1) / Cards);

    // All of it, after a change.
    private void Show()
    {
        _changed = false;
        _page = Math.Clamp(_page, 0, Pages - 1);
        int accounts = _composer.AccountCount;
        for (int i = 0; i < Cards; i++)
        {
            int account = _page * Cards + i;
            bool there = account < accounts;
            _shownIds[i] = there ? _composer.GetId(account) : Guid.Empty;
            _cards[i]!.RenderObject08?.SetHidden(!there);
            _logins[i]!.SetHidden(!there);
            bool kept = there && _composer.HasPassword(account);
            if (there) EnbNextLoginInterface.Write(_logins[i]!, kept ? _composer.GetLogin(account) : _composer.GetLogin(account) + " (save password)");
            int count = there ? Math.Min(_composer.GetCharacterCount(account), Characters) : 0;
            bool can = !_busy && kept && (MemberCount < MostMembers || PlaceOf(_shownIds[i]) >= 0);
            for (int c = 0; c < Characters; c++)
            {
                ref var button = ref _characters[i * Characters + c];
                Hide(ref button, c >= count);
                if (c >= count) continue;
                Write(ref button, _composer.GetCharacter(account, c));
                Allow(ref button, can);
            }
        }

        bool pages = accounts > Cards;
        Hide(ref _previous, !pages);
        Hide(ref _next, !pages);
        Allow(ref _previous, !_busy && _page > 0);
        Allow(ref _next, !_busy && _page < Pages - 1);
        for (int i = 0; i < MostMembers; i++)
        {
            bool there = i < MemberCount;
            _order[i]!.SetHidden(!there);
            Hide(ref _ups[i], !there);
            Hide(ref _downs[i], !there);
            if (!there) continue;
            EnbNextLoginInterface.Write(_order[i]!, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{i + 1}. {_members[i].Character}"));
            Allow(ref _ups[i], !_busy && i > 0);
            Allow(ref _downs[i], !_busy && i < MemberCount - 1);
        }

        Allow(ref _clear, !_busy);
        Allow(ref _box, !_busy);
        LightAll();
    }

    private void LightAll()
    {
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        bool free = _asked == Asked.Nothing;
        for (int action = ActionClear; action <= ActionNext; action++) Under(ref Find(action), false);
        for (int i = 0; i < MemberCount; i++)
        {
            Under(ref _ups[i], false);
            Under(ref _downs[i], false);
        }

        for (int i = 0; i < _characters.Length; i++) Under(ref _characters[i], IsChosen(_shownIds[i / Characters], _characters[i].Shown));

        void Under(ref Button button, bool chosen) => Light(ref button, chosen || free && !button.Off && button.Gadget?.HitTest(x, y) == true);
    }

    private int AccountOf(Guid id)
    {
        for (int i = 0; i < _composer.AccountCount; i++)
            if (_composer.GetId(i) == id) return i;
        return -1;
    }

    private int PlaceOf(Guid account)
    {
        for (int i = 0; i < MemberCount; i++)
            if (_members[i].Account == account) return i;
        return -1;
    }

    private bool IsChosen(Guid account, string? character) => PlaceOf(account) is >= 0 and var at && _members[at].Character == character;

    // ---- the frame ----

    public override void Step()
    {
        if (_composer.IsOver)
        {
            Close();
            return;
        }

        if (_asked != Asked.Nothing) StepAsked();
        bool busy = _composer.IsBusy;
        if (busy != _busy)
        {
            (_busy, _changed) = (busy, true);
            if (busy) Name!.SetActive(false);
        }

        string status = busy ? "Saving group..." : _composer.Status is { Length: not 0 } told ? told : ToChoose;
        if (!ReferenceEquals(status, _shownStatus)) EnbNextLoginInterface.Write(_status!, _shownStatus = status);
        Name!.Update();
        if (!Name.Active3C && Name.Escape3A)
        {
            Name.Escape3A = false;
            Close();
            return;
        }

        Name.Tab39 = false;
        if (_changed) Show();
        else LightAll();
        Allow(ref _save, CanSave);
    }

    private bool CanSave
    {
        get
        {
            if (_busy || _asked != Asked.Nothing || MemberCount < LeastMembers || LettersOf().IsEmpty) return false;
            for (int i = 0; i < MemberCount; i++)
                if (AccountOf(_members[i].Account) is not (>= 0 and var account) || !_composer.HasPassword(account)) return false;
            return true;
        }
    }

    // The name without the blanks at its ends.
    private ReadOnlySpan<byte> LettersOf()
    {
        byte* text = Name!.Text30->Text00;
        return text == null ? default : new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text)).Trim((byte)' ');
    }

    private void TakeName(string name)
    {
        Span<byte> bytes = stackalloc byte[Math.Min(name.Length, MostLetters) + 1];
        Encoding.Latin1.GetBytes(name.AsSpan(0, bytes.Length - 1), bytes);
        bytes[^1] = 0;
        fixed (byte* p = bytes) Name!.SetText(p, false);
        Name.Typed3B = name.Length != 0; // else the letters go when the box is taken again (006AA720)
    }

    // ---- what the player does ----

    private void Ask(Asked what, string text)
    {
        if (_view.Object34 is not IEnbViewQuestion question) return;
        Name!.SetActive(false);
        _asked = what;
        question.Ask("YES_NO\0"u8, Encoding.Latin1.GetBytes(text + "\0"), 0x140);
    }

    private void StepAsked()
    {
        if (_view.Asks228 || _view.Object34 is not IEnbViewQuestion question) return;
        int answer = question.TakeAnswer("YES_NO\0"u8);
        if (answer < 1 && question.Open7C) return;
        question.Close();
        var asked = _asked;
        _asked = Asked.Nothing;
        if (answer != 1) return;
        if (asked == Asked.Clear) Empty();
        else Save();
    }

    private void Empty()
    {
        _composer.BeginAnew();
        Name!.SetText(null, false);
        Name.SetActive(true);
        (MemberCount, _changed) = (0, true);
    }

    private void Save() => _composer.Save(Encoding.Latin1.GetString(LettersOf()), Members);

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
                _typed = Name!.Active3C;
                Name.SetActive(false);
            }
            else if (_typed && !_busy)
            {
                Name!.Typed3B = !LettersOf().IsEmpty; // else the letters go when the box is taken again
                Name.SetActive(true);
            }
        }
    }

    public override bool OnAction(int action)
    {
        if (IsHeld) return true;
        if (_asked != Asked.Nothing)
        {
            if (action == ActionCancel && !_view.Asks228 && _view.Object34 is IEnbViewQuestion { Open7C: true } question) question.Close(); // Escape is no
            return true;
        }
        if (action == ActionCancel)
        {
            Close();
            return true;
        }

        if (_busy) return true;
        switch (action)
        {
            case ActionName:
                Name!.SetActive(true);
                return true;
            case ActionClear:
                if (MemberCount == 0 && Name!.GetLength() == 0) Empty();
                else Ask(Asked.Clear, "Clear the group name and selected characters? Saved groups will not be removed.");
                return true;
            case ActionSave:
                if (!CanSave) return true;
                string name = Encoding.Latin1.GetString(LettersOf());
                if (_composer.IsTaken(name)) Ask(Asked.Overwrite, "Overwrite group '" + name + "'?");
                else Save();
                return true;
            case ActionPrevious when _page > 0:
            case ActionNext when _page < Pages - 1:
                _page += action == ActionNext ? 1 : -1;
                _changed = true;
                return true;
            case > ActionUp and < ActionUp + MostMembers when action - ActionUp < MemberCount:
                Swap(action - ActionUp);
                return true;
            case >= ActionDown and < ActionDown + MostMembers when action - ActionDown < MemberCount - 1:
                Swap(action - ActionDown + 1);
                return true;
            case >= ActionCharacter and < ActionCharacter + Cards * Characters:
                Choose(_shownIds[(action - ActionCharacter) / Characters], (action - ActionCharacter) % Characters);
                return true;
        }

        return false;
    }

    // With the one before.
    private void Swap(int place)
    {
        (_members[place - 1], _members[place]) = (_members[place], _members[place - 1]);
        _changed = true;
    }

    // One of each account: the same one again leaves the group, another one takes its place.
    private void Choose(Guid id, int index)
    {
        int account = AccountOf(id);
        if (account < 0 || index >= _composer.GetCharacterCount(account) || !_composer.HasPassword(account)) return;
        string character = _composer.GetCharacter(account, index);
        int at = PlaceOf(id);
        if (at < 0)
        {
            if (MemberCount == MostMembers) return;
            _members[MemberCount++] = new EnbNextMember(id, character);
        }
        else if (_members[at].Character != character) _members[at] = new EnbNextMember(id, character);
        else
        {
            MemberCount--;
            for (int i = at; i < MemberCount; i++) _members[i] = _members[i + 1];
        }

        _changed = true;
    }
}
