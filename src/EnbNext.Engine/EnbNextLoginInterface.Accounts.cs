using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The saved accounts behind the login screen, those of the server that is chosen.</summary>
public interface IEnbNextAccounts
{
    /// <summary>They are read just now.</summary>
    bool IsBusy { get; }

    int Count { get; }

    /// <summary>The name of one of them. The same object as long as it is the same.</summary>
    string GetName(int index);

    /// <summary>By this it is known, never <see cref="Guid.Empty"/>: the list can change at any time (another client of the player writes it, too), and then another one stands in its place.</summary>
    Guid GetId(int index);

    /// <summary>The player takes it: its name and its password come by <see cref="TakeLogin"/>, when they are there. Nothing for one that has gone.</summary>
    void Choose(Guid id);

    /// <summary>It and its password are forgotten on this computer. The player was asked. Nothing for one that has gone.</summary>
    void Forget(Guid id);

    /// <summary>Once for each choice: what belongs into the two boxes, each with its zero; an empty password when none is kept. The window clears both spans when it has shown them.</summary>
    bool TakeLogin(Span<byte> name, Span<byte> password);
}

// The arrow at the end of the box of the name, and the list of the saved accounts below it.
public sealed unsafe partial class EnbNextLoginInterface
{
    /// <summary>What the list does; a row and the X in it: <see cref="ActionRow"/> and <see cref="ActionForget"/> and its number.</summary>
    public const int ActionList = 110, ActionUp = 111, ActionDown = 112, ActionScrollUp = 113, ActionScrollDown = 114, ActionBeside = 115, ActionRow = 120, ActionForget = 130;

    /// <summary>How many accounts are seen at a time.</summary>
    public const int Rows = 9;

    private const float ArrowWidth = 14f, SmallPart = 10f, ScrollWidth = 12f, ForgetWidth = 16f, EditWidth = 14f, BesideName = 3f;

    private IEnbNextAccounts? _accounts;
    private EnbButtonGadget? _arrow, _scrollUp, _scrollDown;
    private Beside? _beside;
    private readonly Button[] _rows = new Button[Rows];
    private readonly EnbButtonGadget?[] _forgets = new EnbButtonGadget?[Rows];
    private readonly string?[] _shownNames = new string?[Rows];
    private readonly float[] _shownRooms = new float[Rows];
    // What stands in the place of the first row when there is none: a bar like it, which cannot be pressed.
    private EnbInterfaceTextElementRenderObj? _noAccounts;
    private EnbRenderObjClass? _noAccountsBar;
    private string? _shownNone;
    // Whom each row shows, who is chosen, and whom the question speaks of.
    private readonly Guid[] _shownIds = new Guid[Rows];
    private int _first;
    private Guid _chosen, _forgetting;
    private bool _waits; // for the name and the password of the account that was chosen
    private Vector2 _mouse;

    /// <summary>The list is open.</summary>
    public bool ListOpen { get; private set; }

    /// <summary>For the tests.</summary>
    public EnbButtonGadget? Arrow => _arrow;
    public EnbButtonGadget? GetRow(int row) => _rows[row].Gadget;
    public EnbInterfaceTextElementRenderObj? GetRowText(int row) => _rows[row].Text;
    public EnbButtonGadget? GetForget(int row) => _forgets[row];
    public EnbInterfaceTextElementRenderObj? NoAccounts => _noAccounts;
    public EnbRenderObjClass? NoAccountsBar => _noAccountsBar;
    public EnbButtonGadget? ScrollUp => _scrollUp;
    public EnbButtonGadget? ScrollDown => _scrollDown;

    // A press that is on none of the list: it closes.
    private sealed class Beside(EnbNextLoginInterface window) : EnbGadget(0x11)
    {
        public override bool HitTest(float x, float y) => window.ListOpen && !window.IsOverList(x, y);
    }

    private bool IsOverList(float x, float y)
    {
        foreach (ref var row in _rows.AsSpan()) if (row.Gadget?.HitTest(x, y) == true) return true;
        foreach (var forget in _forgets) if (forget?.HitTest(x, y) == true) return true;
        return _scrollUp?.HitTest(x, y) == true || _scrollDown?.HitTest(x, y) == true || _arrow?.HitTest(x, y) == true;
    }

    private void MakeArrow(in EnbRenderLayer layer, IEnbSceneClass scene)
    {
        _accounts = _own.Accounts;
        if (_accounts is null) return;
        _wheel = OnWheel;
        _arrow = MakePart(in layer, scene, "SLIDER_DN.CLICK_DOWN", ActionList, ButtonsB4[0]!.Object30);
        MakeList(in layer, scene);
        HideList();
    }

    private EnbButtonGadget? MakePart(in EnbRenderLayer layer, IEnbSceneClass scene, string name, int action, EnbRenderObjClass? below)
    {
        if (EnbW3DAssetManager.Instance!.CreateRenderObj(name) is not { } part) return null;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, true);
        EnbNextDrawOrder.LayOn(part, below);
        var made = new Part(part, in layer, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff) { Wheel = _wheel };
        part.AddToScene(scene);
        Gadgets64.Add(made, action, View48, true, true);
        part.ReleaseRef();
        return made;
    }

    private Func<bool, bool>? _wheel;

    private bool OnWheel(bool down)
    {
        if (!ListOpen) return false;
        Scroll(down ? 1 : -1);
        return true;
    }

    // All of it is there with the window, hidden: what a window has takes part in the input from the moment it opens.
    private void MakeList(in EnbRenderLayer layer, IEnbSceneClass scene)
    {
        var name = ButtonsB4[0]!.Object30!;
        ButtonsB4[0]!.GetBox(out var box);
        float height = box.Extent.Y * 2f, width = _width - ArrowWidth;
        for (int i = 0; i < Rows; i++)
        {
            _rows[i] = MakeButton(in layer, scene, name, new Vector2(-ArrowWidth * 0.5f, -height * (i + 1)), new Vector2(width, height), ActionRow + i, "");
            if (_rows[i].Gadget is Part row) row.Wheel = _wheel;
            _forgets[i] = MakePart(in layer, scene, "TRADE00A.EXIT", ActionForget + i, _rows[i].Gadget?.Object30);
        }

        _scrollUp = MakePart(in layer, scene, "SLIDER_UP.CLICK_UP", ActionScrollUp, name);
        _scrollDown = MakePart(in layer, scene, "SLIDER_DN.CLICK_DOWN", ActionScrollDown, name);
        if (EnbW3DAssetManager.Instance!.CreateRenderObj("FE01A.BUTTON_NAME") is { } bar)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(bar, true);
            bar.AddToScene(scene);
            _noAccountsBar = bar;
        }

        _noAccounts = MakeText(MiddleText, scene, "", _noAccountsBar ?? name);
        _beside = new Beside(this);
        Gadgets64.Add(_beside, ActionBeside, View48, true, true);
        var up = new EnbInputEvent { Key = 0x26 };
        var down = new EnbInputEvent { Key = 0x28 };
        Keys4C.Add(in up, ActionUp);
        Keys4C.Add(in down, ActionDown);
    }

    private void PlaceArrow()
    {
        if (_arrow?.Object30 is not { } arrow || ButtonsB4[0]?.Object30 is not { } name) return;
        var at = name.Transform;
        ButtonsB4[0]!.GetBox(out var box);
        Fit(arrow, new Vector2(at.M14 + box.Extent.X - ArrowWidth * 0.5f, at.M24), new Vector2(ArrowWidth, box.Extent.Y * 2f - 2f), at.M34);
    }

    private void OpenList()
    {
        ListOpen = true;
        NameA4?.SetActive(false);
        PasswordA8?.SetActive(false);
        LogsInAC = false;
        // The account that stands in the box is the one that is chosen.
        int at = 0;
        if (Grouped) at = Math.Max(0, SelectedAt);
        else for (int i = 0; i < _accounts!.Count; i++)
            if (StandsInBox(_accounts.GetName(i))) at = i;
        _chosen = at < ListCount ? IdAt(at) : Guid.Empty;
        _first = Math.Clamp(at - Rows + 1, 0, MostFirst);
        EnbInputHandlers.GetMousePosition(out _mouse.X, out _mouse.Y);
        ShowMode();
        ShowList();
    }

    private static ReadOnlySpan<byte> MemoryOf(byte* text) => System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);

    /// <summary>It closes, and nothing was taken.</summary>
    public void CloseList()
    {
        if (!ListOpen) return;
        ListOpen = false;
        HideList();
        ShowMode();
    }

    private void HideList()
    {
        for (int i = 0; i < Rows; i++) HideRow(i);
        _scrollUp?.SetHidden(true);
        _scrollDown?.SetHidden(true);
        HideNone(true);
    }

    private void HideNone(bool hidden)
    {
        _noAccounts!.SetHidden(hidden);
        _noAccountsBar?.SetHidden(hidden);
    }

    private void HideRow(int row)
    {
        _rows[row].Gadget?.SetHidden(true);
        _rows[row].Text?.SetHidden(true);
        _forgets[row]?.SetHidden(true);
        _shownIds[row] = Guid.Empty;
        HideEdit(row, true);
    }

    private int PlaceOf(Guid id) => PlaceOf(id, Grouped);

    private int PlaceOf(Guid id, bool group)
    {
        int count = group ? _groups!.Count : _accounts!.Count;
        for (int i = 0; i < count; i++)
            if ((group ? _groups!.GetId(i) : _accounts!.GetId(i)) == id) return i;
        return -1;
    }

    private int MostFirst => Math.Max(0, ListCount - Rows);

    private void Scroll(int by) => _first = Math.Clamp(_first + by, 0, MostFirst);

    // The rows with their names, and where each of them is.
    private void ShowList()
    {
        int count = ListCount;
        _first = Math.Clamp(_first, 0, MostFirst);
        bool scrolls = count > Rows;
        ButtonsB4[0]!.GetBox(out var box);
        var name = ButtonsB4[0]!.Object30!.Transform;
        float right = name.M14 + box.Extent.X - ArrowWidth - (scrolls ? ScrollWidth : 0f), height = box.Extent.Y * 2f;
        for (int i = 0; i < Rows; i++)
        {
            if (i >= count)
            {
                HideRow(i);
                continue;
            }

            ref var row = ref _rows[i];
            string account = NameAt(_first + i);
            _shownIds[i] = IdAt(_first + i);
            float width = _width - ArrowWidth - (scrolls ? ScrollWidth : 0f), parts = ForgetWidth + (Grouped ? EditWidth : 0f), room = width - parts - 2f * BesideName;
            if (!ReferenceEquals(_shownNames[i], account) || _shownRooms[i] != room)
            {
                (_shownNames[i], _shownRooms[i]) = (account, room);
                string seen = CutTo(row.Text!, account, room);
                Write(row.Text!, seen);
                (row.Gadget as Part)?.Tell(ReferenceEquals(seen, account) ? null : account);
            }
            row.TextLeft = parts * 0.5f;
            row.Size.X = width;
            row.Middle.X = (width - _width) * 0.5f;
            Place(in row);
            PlaceEdit(i, _forgets[i], right, name.M24 + row.Middle.Y, name.M34);
            HideEdit(i, !Grouped);
            row.Gadget?.SetHidden(false);
            row.Text!.SetHidden(false);
            _forgets[i]?.SetHidden(false);
        }

        _scrollUp?.SetHidden(!scrolls);
        _scrollDown?.SetHidden(!scrolls);
        if (scrolls)
        {
            float x = right + ScrollWidth * 0.5f;
            if (_scrollUp?.Object30 is { } up) Fit(up, new Vector2(x, name.M24 - height * 0.5f - 7f), new Vector2(SmallPart), name.M34);
            if (_scrollDown?.Object30 is { } down) Fit(down, new Vector2(x, name.M24 - height * (Rows + 0.5f) + 7f), new Vector2(SmallPart), name.M34);
        }

        string none = _accounts!.IsBusy ? "Loading..." : "No saved accounts";
        if (!ReferenceEquals(_shownNone, none)) Write(_noAccounts!, _shownNone = none);
        HideNone(count != 0 || Grouped);
        PlaceCreate(Math.Min(count, Rows));
        var place = new Vector3(name.M14 - ArrowWidth * 0.5f, name.M24 - height, name.M34);
        if (_noAccountsBar is { } back) Fit(back, new Vector2(place.X, place.Y), new Vector2(_width - ArrowWidth, height), place.Z);
        _noAccounts!.SetPosition(place);
    }

    // As much of a text as has room.
    private static string CutTo(EnbInterfaceTextElementRenderObj where, string text, float room)
    {
        if (WidthOf(where, text) <= room) return text;
        int letters = text.Length;
        string cut;
        do cut = string.Concat(text.AsSpan(0, --letters), "...");
        while (letters > 1 && WidthOf(where, cut) > room);
        return cut;
    }

    /// <summary>How wide a text is with these letters, in units of the window.</summary>
    internal static float WidthOf(EnbInterfaceTextElementRenderObj where, string text)
    {
        Span<byte> bytes = stackalloc byte[Math.Min(text.Length, 0xFF) + 1];
        Encoding.Latin1.GetBytes(text.AsSpan(0, bytes.Length - 1), bytes);
        bytes[^1] = 0;
        return where.Font!.TextWidth(bytes) * 640f / where.DisplayWidth;
    }

    private void StepAccounts(bool ready)
    {
        if (_accounts is null) return;
        if (_arrow is { } arrow && arrow.IsEnabled() != ready) arrow.SetEnabled(ready);
        if (!ComesCA) TakeWhatWasChosen(ready);
        if (_forgetting != Guid.Empty) StepForget();
        if (!ListOpen) return;
        if (!ready)
        {
            CloseList();
            return;
        }

        // The mouse chooses when it moves; the keys keep what they chose while it stands.
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        var mouse = new Vector2(x, y);
        ShowList();
        if (_chosen == Guid.Empty && ListCount != 0) _chosen = IdAt(0); // they were still being read when the list opened
        if (mouse != _mouse)
        {
            _mouse = mouse;
            for (int i = 0; i < Rows; i++)
                if (_rows[i].Gadget?.HitTest(x, y) == true) _chosen = _shownIds[i];
        }

        for (int i = 0; i < Rows; i++) LightRow(ref _rows[i], _shownIds[i] == _chosen && _chosen != Guid.Empty);
    }

    private void LightRow(ref Button row, bool lit)
    {
        if (lit == row.Lit || row.Text is null) return;
        row.Lit = lit;
        row.Text.Paint(lit ? _green : row.Plain);
    }

    // What the keys and the buttons do while the list is open; whatever is no part of it closes it.
    private bool OnListAction(int action)
    {
        int count = ListCount;
        switch (action)
        {
            case ActionUp:
            case ActionDown:
                if (count == 0) return true;
                int at = Math.Clamp(PlaceOf(_chosen) + (action == ActionUp ? -1 : 1), 0, count - 1);
                _chosen = IdAt(at);
                _first = Math.Clamp(_first, at - Rows + 1, at);
                return true;
            case ActionScrollUp:
            case ActionScrollDown:
                Scroll(action == ActionScrollUp ? -1 : 1);
                return true;
            case ActionLogIn:       // Enter; a click on "Accept" is one beside the list
                Take(_chosen);
                return true;
            case >= ActionRow and < ActionRow + Rows:
                Take(_shownIds[action - ActionRow]);
                return true;
            case >= ActionForget and < ActionForget + Rows:
                AskToForget(_shownIds[action - ActionForget]);
                return true;
        }

        CloseList();
        return true;
    }

    // One that has gone meanwhile is not taken, and nobody else in its place.
    private void Take(Guid account)
    {
        CloseList();
        int at = PlaceOf(account);
        if (at < 0) return;
        if (Grouped)
        {
            _groups!.Select(account);
            return;
        }

        Fill(_accounts!.GetName(at));
        _waits = true;
        _accounts.Choose(account);
    }

    private void AskToForget(Guid account)
    {
        if (View98.Object34 is not IEnbViewQuestion question) return;
        CloseList();
        int at = PlaceOf(account);
        if (at < 0) return;
        (_forgetting, _deletes) = (account, Grouped);
        var text = new StringBuilder(_deletes ? "Delete group '" : "Forget saved login '").Append(NameAt(at))
            .Append(_deletes ? "'? Saved accounts and passwords will be kept.\0" : "'? This removes its saved password from this computer, not the game account.\0").ToString();
        question.Ask("YES_NO\0"u8, Encoding.Latin1.GetBytes(text), 0x140);
    }

    private void StepForget()
    {
        if (View98.Asks228 || View98.Object34 is not IEnbViewQuestion question) return;
        int answer = question.TakeAnswer("YES_NO\0"u8);
        if (answer < 1 && question.Open7C) return;
        question.Close();
        var account = _forgetting;
        _forgetting = Guid.Empty;
        if (answer != 1 || PlaceOf(account, _deletes) < 0) return;
        if (_deletes)
        {
            _groups!.Delete(account);
            return;
        }

        // Nobody logs in with it any more, and a login does not save it again.
        bool stands = StandsInBox(_accounts!.GetName(PlaceOf(account, false)));
        _accounts.Forget(account);
        if (!stands) return;
        Fill("");
        LogsInAC = false;
        _own.RemembersLogin = false;
    }

    // This name in the box of the name, whatever the case.
    private bool StandsInBox(string account)
    {
        Span<byte> one = stackalloc byte[Math.Min(account.Length, 0x100)];
        Encoding.Latin1.GetBytes(account.AsSpan(0, one.Length), one);
        return StandsInBox(one);
    }

    private bool StandsInBox(ReadOnlySpan<byte> account) => Ascii.EqualsIgnoreCase(account, MemoryOf(NameA4!.Text30->Text00));

    /// <summary>Who played last, by what Next keeps of it; before the player has written anything.</summary>
    internal void ShowName(string account)
    {
        if (NameA4 is not null && PasswordA8 is not null) Fill(account);
    }

    // The box of the name has this, that of the password nothing: its text is cleared where it lies.
    private void Fill(string account)
    {
        Span<byte> name = stackalloc byte[Math.Min(account.Length, MostCharacters) + 1];
        Encoding.Latin1.GetBytes(account.AsSpan(0, name.Length - 1), name);
        name[^1] = 0;
        NameA4!.SetActive(false);
        PasswordA8!.SetActive(false);
        fixed (byte* p = name) NameA4.SetText(p, false);
        PasswordA8.SetText(null, false);
    }

    // The name and the password of the account that was taken; the password box is next. Not when the player has written another name meanwhile, logs
    // in, or is asked something (the window is not ready then): it is dropped.
    private void TakeWhatWasChosen(bool ready)
    {
        if (NameA4 is not { } name || PasswordA8 is not { } password) return;
        Span<byte> first = stackalloc byte[MostCharacters + 1], second = stackalloc byte[MostCharacters + 1];
        try
        {
            if (!_accounts!.TakeLogin(first, second)) return;
            first[^1] = second[^1] = 0;
            var account = first[..EnbSecretBytes.IndexOf(first, 0)];
            bool free = !_waits && MemoryOf(name.Text30->Text00).IsEmpty;
            _waits = false;
            if (!ready || !free && !StandsInBox(account)) return;
            fixed (byte* a = first, b = second)
            {
                name.SetActive(false);
                name.SetText(a, false);
                password.SetActive(true);
                password.SetText(b, false);
            }
        }
        finally
        {
            first.Clear();
            second.Clear();
        }
        _own.RemembersLogin = true;
        BoxD0 = 1;
        LogsInAC = true;
    }

    private void DropAccounts()
    {
        Drop(ref _arrow);
        Drop(ref _scrollUp);
        Drop(ref _scrollDown);
        for (int i = 0; i < Rows; i++)
        {
            Drop(ref _rows[i]);
            Drop(ref _forgets[i]);
        }
        Drop(ref _noAccounts);
        _noAccountsBar?.RemoveFromScene();
        _noAccountsBar?.ReleaseRef();
        _noAccountsBar = null;
        if (_beside is not null) EnbGadget.Destroy(_beside);
        _beside = null;
    }

    private static void Drop(ref EnbButtonGadget? part)
    {
        if (part is null) return;
        part.Object30?.RemoveFromScene();
        EnbGadget.Destroy(part);
        part = null;
    }
}
