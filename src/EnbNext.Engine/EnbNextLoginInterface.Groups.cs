using System.Numerics;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The groups of accounts behind the login screen, those of the server that is chosen: a group logs several characters in, one after the other.</summary>
public interface IEnbNextGroups
{
    /// <summary>The player logs in with a group, not with an account. Kept.</summary>
    bool GroupMode { get; set; }

    int Count { get; }

    /// <summary>The name of one of them. The same object as long as it is the same.</summary>
    string GetName(int index);

    /// <summary>By this it is known, never <see cref="Guid.Empty"/>; as with the accounts.</summary>
    Guid GetId(int index);

    /// <summary>The one that is chosen; <see cref="Guid.Empty"/>, or one that has gone: none.</summary>
    Guid Selected { get; }

    /// <summary>Who is in the chosen one, "login: character" each, six at most. The same object as long as it is the same.</summary>
    IReadOnlyList<string> Members { get; }

    /// <summary>The list opens: they are read anew.</summary>
    void Refresh();

    /// <summary>Nothing for one that has gone, here and below.</summary>
    void Select(Guid id);

    /// <summary>The player was asked. The accounts and their passwords stay.</summary>
    void Delete(Guid id);

    /// <summary>It is put together anew in a window of its own; <see cref="Guid.Empty"/>: a new one. Null: not now.</summary>
    IEnbNextComposer? Compose(Guid id);

    /// <summary>The chosen group logs in.</summary>
    void Start();
}

// "Account" and "Group", the list of the groups in the place of that of the accounts, and the chosen group in the place of the two boxes.
public sealed unsafe partial class EnbNextLoginInterface
{
    /// <summary>What the groups do; <see cref="ActionForget"/> and <see cref="ActionEdit"/> with the number of a row, or with <see cref="ClosedRow"/>.</summary>
    public const int ActionAccountMode = 140, ActionGroupMode = 141, ActionCreate = 142, ActionEdit = 150;

    /// <summary>The chosen group in the place of the box of the name has a pencil and an X, too.</summary>
    public const int ClosedRow = Rows;

    /// <summary>How many members of a group are seen; the first of them this far below the name, each so far below the one before.</summary>
    public const int MostMembers = 6;
    private const float MembersBelow = 26.5f, MemberHeight = 12f;

    private IEnbNextGroups? _groups;
    private readonly Button[] _modes = new Button[2];
    private Button _create;
    private readonly EnbButtonGadget?[] _edits = new EnbButtonGadget?[Rows + 1];
    private readonly EnbRenderObjClass?[] _pencils = new EnbRenderObjClass?[Rows + 1];
    private EnbButtonGadget? _deleteChosen;
    private EnbInterfaceTextElementRenderObj? _groupName;
    private readonly EnbInterfaceTextElementRenderObj?[] _members = new EnbInterfaceTextElementRenderObj?[MostMembers];
    private string? _shownGroup;
    private IReadOnlyList<string>? _shownMembers;
    private (bool Open, bool Grouped, bool Chosen)? _shownMode;
    private bool _deletes;

    /// <summary>For the tests.</summary>
    public EnbButtonGadget? GetMode(int mode) => _modes[mode].Gadget;
    public EnbInterfaceTextElementRenderObj? GetModeText(int mode) => _modes[mode].Text;
    public EnbButtonGadget? GetEdit(int row) => _edits[row];
    public EnbRenderObjClass? GetPencil(int row) => _pencils[row];
    public EnbButtonGadget? DeleteChosen => _deleteChosen;
    public EnbButtonGadget? Create => _create.Gadget;
    public EnbInterfaceTextElementRenderObj? GroupName => _groupName;
    public EnbInterfaceTextElementRenderObj? GetMember(int place) => _members[place];

    private bool Grouped => _groups is { GroupMode: true };
    private int ListCount => Grouped ? _groups!.Count : _accounts!.Count;
    private Guid IdAt(int index) => Grouped ? _groups!.GetId(index) : _accounts!.GetId(index);
    private int SelectedAt => PlaceOf(_groups!.Selected, true);
    private string NameAt(int index) => Grouped ? _groups!.GetName(index) : _accounts!.GetName(index);

    private void MakeGroups(in EnbRenderLayer layer, IEnbSceneClass scene)
    {
        _groups = _own.Groups;
        if (_groups is null) return;
        var name = ButtonsB4[0]!.Object30!;
        ButtonsB4[0]!.GetBox(out var box);
        float height = box.Extent.Y * 2f, half = (_width - ArrowWidth) * 0.5f;
        for (int i = 0; i < 2; i++)
            _modes[i] = MakeButton(in layer, scene, name, new Vector2(-_width * 0.5f + half * (i + 0.5f), 0f), new Vector2(half - 1f, height), ActionAccountMode + i, i == 0 ? "Account" : "Group");
        _create = MakeButton(in layer, scene, name, new Vector2(-ArrowWidth * 0.5f, 0f), new Vector2(_width - ArrowWidth, height), ActionCreate, "Create group");
        for (int i = 0; i < _edits.Length; i++)
        {
            _edits[i] = MakePart(in layer, scene, "TSI14A.OPTIONS_BUT", ActionEdit + i, name);
            if (EnbW3DAssetManager.Instance!.CreateRenderObj("TSI14A.ICON06") is not { } pencil) continue;
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(pencil, true);
            EnbNextDrawOrder.LayOn(pencil, _edits[i]?.Object30);
            pencil.AddToScene(scene);
            _pencils[i] = pencil;
        }

        _deleteChosen = MakePart(in layer, scene, "TRADE00A.EXIT", ActionForget + ClosedRow, name);
        _groupName = MakeText(MiddleText, scene, "", name);
        for (int i = 0; i < MostMembers; i++) _members[i] = MakeText(LeftText, scene, "", View98.Models1B8[0]);
        for (int i = 0; i < Rows; i++) HideEdit(i, true);
        ShowMode();
    }

    private void HideEdit(int row, bool on)
    {
        _edits[row]?.SetHidden(on);
        _pencils[row]?.SetHidden(on);
    }

    // The pencil and the X of a row whose right end is here.
    private void PlaceEdit(int row, EnbButtonGadget? cross, float right, float y, float z)
    {
        if (cross?.Object30 is { } x) Fit(x, new Vector2(right - 9f, y), new Vector2(SmallPart), z);
        if (_edits[row]?.Object30 is { } edit) Fit(edit, new Vector2(right - 23f, y), new Vector2(SmallPart), z);
        if (_pencils[row] is { } pencil) Fit(pencil, new Vector2(right - 23f, y), new Vector2(SmallPart), z);
    }

    // What of the window is seen: the boxes, the list, or the chosen group.
    private void ShowMode()
    {
        bool open = ListOpen, grouped = Grouped, chosen = grouped && !open && SelectedAt >= 0;
        _shownMode = (open, grouped, chosen);
        bool two = _groups is not null && open;
        ButtonsB4[0]?.SetHidden(two);
        NameA4?.Text44?.SetHidden(two || grouped);
        ButtonsB4[1]?.SetHidden(open || grouped);
        PasswordA8?.Text44?.SetHidden(open || grouped);
        _remember?.SetHidden(open || grouped);
        _rememberText?.SetHidden(open || grouped);
        if (_groups is null) return;
        var texts = EnbAttachedTexts.Instance!;
        texts.Get(LeftText, View98.Models1B8[0]).SetHidden(grouped);
        texts.Get("P_fe01a\0"u8, View98.Models1B8[0]).SetHidden(grouped);
        for (int i = 0; i < 2; i++)
        {
            _modes[i].Gadget?.SetHidden(!open);
            _modes[i].Text!.SetHidden(!open);
        }
        _create.Gadget?.SetHidden(!(open && grouped));
        _create.Text!.SetHidden(!(open && grouped));
        _groupName!.SetHidden(open || !grouped);
        HideEdit(ClosedRow, !chosen);
        _deleteChosen?.SetHidden(!chosen);
        ShowMembers();
    }

    private void ShowMembers()
    {
        var there = _shownMode is { Chosen: true } ? _groups!.Members : [];
        _shownMembers = there;
        for (int i = 0; i < MostMembers; i++)
        {
            if (i < there.Count) Write(_members[i]!, there[i]);
            _members[i]!.SetHidden(i >= there.Count);
        }
    }

    private void PlaceGroups()
    {
        if (_groups is null) return;
        for (int i = 0; i < 2; i++) Place(in _modes[i]);
        var at = ButtonsB4[0]!.Object30!.Transform;
        ButtonsB4[0]!.GetBox(out var box);
        float left = at.M14 - box.Extent.X;
        _groupName!.SetPosition(new Vector3(at.M14 - (ArrowWidth + ForgetWidth + EditWidth) * 0.5f, at.M24, at.M34));
        for (int i = 0; i < MostMembers; i++) _members[i]!.SetPosition(new Vector3(left, at.M24 - MembersBelow - MemberHeight * i, at.M34));
        PlaceEdit(ClosedRow, _deleteChosen, at.M14 + box.Extent.X - ArrowWidth, at.M24, at.M34);
    }

    private void StepGroups(bool ready)
    {
        if (_groups is null) return;
        if (_shownMode != (ListOpen, Grouped, Grouped && !ListOpen && SelectedAt >= 0)) ShowMode();
        if (Grouped && !ListOpen)
        {
            string name = SelectedAt is >= 0 and var at ? _groups.GetName(at) : "Choose group";
            if (!ReferenceEquals(name, _shownGroup)) Write(_groupName!, CutTo(_groupName!, _shownGroup = name, _width - ArrowWidth - ForgetWidth - EditWidth - 2f * BesideName));
            if (_shownMode is { Chosen: true } && !ReferenceEquals(_shownMembers, _groups.Members)) ShowMembers();
        }

        if (_edits[ClosedRow] is { } edit && edit.IsEnabled() != ready)
        {
            edit.SetEnabled(ready);
            _deleteChosen?.SetEnabled(ready);
            See(_groupName!, ready);
        }
        if (!ListOpen) return;
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        for (int i = 0; i < 2; i++) LightRow(ref _modes[i], i == (Grouped ? 1 : 0) || _modes[i].Gadget?.HitTest(x, y) == true);
        if (Grouped) Light(ref _create, true, x, y, _green);
    }

    // The row under the last group.
    private void PlaceCreate(int rows)
    {
        if (_groups is null) return;
        ButtonsB4[0]!.GetBox(out var box);
        _create.Middle.Y = -box.Extent.Y * 2f * (rows + 1);
        Place(in _create);
    }

    private bool OnGroupAction(int action)
    {
        if (_groups is null) return false;
        if (ListOpen)
        {
            switch (action)
            {
                case ActionAccountMode:
                case ActionGroupMode:
                    _groups.GroupMode = action == ActionGroupMode;
                    if (Grouped) _groups.Refresh();
                    CloseList();
                    OpenList();
                    return true;
                case ActionCreate when Grouped:
                    CloseList();
                    Compose(Guid.Empty);
                    return true;
                case >= ActionEdit and < ActionEdit + Rows when Grouped:
                    var group = _shownIds[action - ActionEdit];
                    CloseList();
                    if (PlaceOf(group) < 0) return true;
                    _groups.Select(group);
                    Compose(group);
                    return true;
            }
            return false;
        }

        if (!Grouped) return false;
        switch (action)
        {
            case ActionLogIn:
                if (SelectedAt >= 0) _groups.Start();
                else (View98.Object34 as IEnbViewQuestion)?.Ask("OK_SMALL\0"u8, "Choose or create a group first.\0"u8, 0x140);
                return true;
            case ActionName:        // the name of the group stands there: a click on it is one on the arrow
                OpenList();
                return true;
            case ActionPassword or ActionNextBox or ActionBoxBefore:
                return true;        // there are no boxes
            case ActionEdit + ClosedRow when SelectedAt >= 0:
                Compose(_groups.Selected);
                return true;
            case ActionForget + ClosedRow when SelectedAt >= 0:
                AskToForget(_groups.Selected);
                return true;
        }
        return false;
    }

    private void DropGroups()
    {
        for (int i = 0; i < 2; i++) Drop(ref _modes[i]);
        Drop(ref _create);
        for (int i = 0; i < _edits.Length; i++)
        {
            Drop(ref _edits[i]);
            _pencils[i]?.RemoveFromScene();
            _pencils[i]?.ReleaseRef();
            _pencils[i] = null;
        }
        Drop(ref _deleteChosen);
        Drop(ref _groupName);
        for (int i = 0; i < MostMembers; i++) Drop(ref _members[i]);
    }
}
