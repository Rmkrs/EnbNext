using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The friends (0x14C bytes, vtable 00AF1AD4, model TSI28A; ui_friends.cpp 0058F0F0..00592750): each with where he is, sorted by that or by the name; one to add, the target or the whole group to add, one to take off, a
/// word to one who is there, and whether the player himself is found by everybody. "Friends List" of the chat opens it (<see cref="EnbChatPanel.MakePage"/>). The list belongs to the server: the window asks for it (0x18) when it
/// opens and when it comes into a view, and what is added (8) or taken off (9) comes back as a packet. Not called: 00590480, 00590500, 00590DB0, 00592090, 00592150, which stand in line where they are used. Type:
/// +0x14C.</summary>
public sealed unsafe class EnbFriendsWindow : EnbListPanel, IEnbServerFriends
{
    /// <summary>A friend (0x20 bytes, 0058F0F0; its way back 00590780).</summary>
    internal struct Friend
    {
        /// <summary>+0x00, +0x10: the name, and where he is: "offline", or the name of a sector.</summary>
        public EnbHeapString Name00, Place10;
    }

    /// <summary>A pointer to one, as the lists of retail have it.</summary>
    private struct Entry
    {
        public Friend* Friend;
    }

    /// <summary>00B7F3D0: ui_friends.cpp.</summary>
    private const uint File = 0x00B7F3D0;
    internal const int Exit = 1, Add = 2, Remove = 3, AddTarget = 4, Write = 5, ByName = 6, ByPlace = 7, AddGroup = 8, EveryoneId = 10, FriendsOnlyId = 11;
    private const int FirstRowId = 0xD, SliderId = 0x15;
    private const int Befriend = 8, NoLonger = 9, AskList = 0x18, Restrict = 0x1C, Release1D = 0x1D;

    private readonly EnbSClient _sclient;
    /// <summary>+0xAC: sorted by the place, then by the name; else by the name alone.</summary>
    internal bool ByPlaceAC { get; private set; } = true;
    /// <summary>+0xAD: only friends see whether the player is there ("RestrictedStatus").</summary>
    internal bool RestrictedAD { get; private set; }
    /// <summary>+0xAE: the window came into another view, so the list is asked for again.</summary>
    private bool _askAE;
    /// <summary>+0xB0: the line for a name, counted.</summary>
    internal EnbTextEntryWindow? EntryB0 { get; private set; }
    /// <summary>+0xB4: as they are shown, copies; +0xC4: as they came.</summary>
    private EnbHeapVector<Entry> _shownB4;
    private EnbHeapList<Entry> _friendsC4;
    /// <summary>+0xD0: by their ids from 1.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsD0 = new EnbUiButtonGadget?[8];
    /// <summary>+0xF0: the rows, +0x114 their names and +0x130 their places, counted.</summary>
    private readonly EnbUiButtonGadget?[] _rowsF0 = new EnbUiButtonGadget?[Rows];
    private readonly EnbInterfaceTextElementRenderObj?[] _names114 = new EnbInterfaceTextElementRenderObj?[Rows], _places130 = new EnbInterfaceTextElementRenderObj?[Rows];
    /// <summary>+0x10C: everybody finds the player, and +0x110 only friends.</summary>
    private readonly EnbCheckGadget?[] _checks10C = new EnbCheckGadget?[2];

    internal override int Entries => _shownB4.Count;
    /// <summary>For Next's own window: counts the lists there were, sorted anew or told anew; and one of them.</summary>
    internal int Changes { get; private set; }
    internal Friend* FriendAt(int entry) => _shownB4.First[entry].Friend;
    internal EnbUiButtonGadget? Button(int id) => _buttonsD0[id - Exit];
    internal ReadOnlySpan<EnbUiButtonGadget?> RowsF0 => _rowsF0;
    internal ReadOnlySpan<EnbInterfaceTextElementRenderObj?> Names114 => _names114;
    internal ReadOnlySpan<EnbInterfaceTextElementRenderObj?> Places130 => _places130;
    internal ReadOnlySpan<EnbCheckGadget?> Checks10C => _checks10C;

    /// <summary>0058F210(client) (RET 4).</summary>
    public EnbFriendsWindow(EnbSClient sclient) : base(sclient, 0x14C)
    {
        _sclient = sclient;
        _shownB4.Construct();
        _friendsC4.Construct();
        if (sclient.Options is { } options) RestrictedAD = options.GetBoolean("RestrictedStatus"u8); // 00B7D204
    }

    /// <summary>vt+0 0058F420 -&gt; 0058F450: whether he is found is kept in the options, which are saved when it is another one.</summary>
    protected override void Destruct()
    {
        EntryB0?.Close();
        EntryB0?.Release();
        EntryB0 = null;
        if (Open7C)
        {
            EnableAll(false);
            ClearFriends();
            CloseBase();
        }
        LeaveSlider();
        if (_sclient.Options is { } options)
        {
            var option = options.FindBoolean("RestrictedStatus"u8);
            byte now = RestrictedAD ? (byte)1 : (byte)0;
            if (option != null && option->Value != now)
            {
                option->Value = now;
                if (EnbIniClass.WritingFiles is { } files) options.Save(EnbGameFiles.Factory, files);
            }
        }
        for (int i = 0; i < Rows; i++)
        {
            _names114[i]?.ReleaseRef();
            _places130[i]?.ReleaseRef();
            (_names114[i], _places130[i]) = (null, null);
        }
        // Retail frees the lists alone here; what is in them went when the window closed.
        _friendsC4.Destruct(&DestructEntry);
        _shownB4.Destruct(&DestructEntry);
        base.Destruct();
    }

    /// <summary>vt+0x54 0058F6B0 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("tsi28a\0"u8, "fa_tsi28a.ini\0"u8)) return; // 00B7F37C, 00B7F384
        for (int id = Exit; id <= AddGroup; id++)
        {
            // 00B7F268.
            var button = AddButton(id switch { Exit => "exit", Add => "add", Remove => "remove", AddTarget => "add_target", Write => "send_message", ByName => "name", ByPlace => "status", _ => "add_group" }, id, default);
            _buttonsD0[id - Exit] = button;
            // First each by its own name in "UI_FRIENDS" (00B7F36C), then five of them by another one in "UI_FRIEND" (00B7F308).
            button?.SetLocalizedTooltip("UI_FRIENDS\0"u8, id switch { Exit => "exit\0"u8, Add => "add\0"u8, Remove => "remove\0"u8, AddTarget => "add_target\0"u8, Write => "send_message\0"u8, ByName => "name\0"u8, ByPlace => "status\0"u8, _ => "add_group\0"u8 });
        }
        for (int i = 0; i < Rows; i++)
        {
            _rowsF0[i] = AddRow($"name{i:00}", FirstRowId + i); // 00B7E4FC
            _names114[i] = HoldText($"name{i:00}_TSI28A"); // 00B7F358
            _places130[i] = HoldText($"LOCATION{i:00}_TSI28A"); // 00B7F340
        }
        for (int i = 0; i < 2; i++) _checks10C[i] = AddCheck($"check{i:00}", EveryoneId + i, default); // 00B7F334
        ShowChecks();
        MakeSlider(SliderId);
        EntryB0 = MakeEntry("Friend Player\0"u8); // 00B7F324
        Button(Add)?.SetLocalizedTooltip("UI_FRIEND\0"u8, "ADD_PLAYER\0"u8); // 00B7F314
        Button(Remove)?.SetLocalizedTooltip("UI_FRIEND\0"u8, "REMOVE_PLAYER\0"u8); // 00B7F2F8
        Button(AddTarget)?.SetLocalizedTooltip("UI_FRIEND\0"u8, "ADD_TARGET\0"u8); // 00B7F2E8
        Button(Write)?.SetLocalizedTooltip("UI_FRIEND\0"u8, "CHAT_WITH\0"u8); // 00B7F2DC
        Button(AddGroup)?.SetLocalizedTooltip("UI_FRIEND\0"u8, "ADD_GROUP\0"u8); // 00B7F2D0
        AddBack(true, default);
    }

    private void ShowChecks()
    {
        _checks10C[0]?.SetOn(!RestrictedAD);
        _checks10C[1]?.SetOn(RestrictedAD);
    }

    /// <summary>vt+0x58 0058FBA0 (raw at its end): empty, until the server's list is there.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            ClearFriends();
            SetCount(0);
            SliderA0!.Layout(false);
            Ask(AskList);
            EnableAll(true);
            Button(Exit)?.Undim();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0058FDD0.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        EnableAll(false);
        ClearFriends();
        CloseBase();
    }

    /// <summary>vt+0x60 0058FF00 (raw).</summary>
    public override void Step()
    {
        if (_askAE)
        {
            _askAE = false;
            Ask(AskList); // 00591350
        }
        ReadSlider();
        SliderA0!.Layout(false);
        LightRows();
        StepEntry(EntryB0, Befriend);
        Enable(Button(AddTarget), FindPlayerTarget() is not null);
        Enable(Button(AddGroup), _sclient.IsInGroup());
    }

    /// <summary>vt+0x68 00590020(id) (RET 4; raw from the rows on).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Exit:
                PlayClick();
                Close();
                Value98 = 1;
                return true;
            case Add:
                PlayClick();
                EntryB0!.Open();
                EntryB0.SetText("\0"u8);
                return true;
            case Remove:
                PlayClick();
                TakeOff();
                return true;
            case AddTarget:
                PlayClick();
                AskForTarget(Befriend);
                return true;
            case Write:
                PlayClick();
                WriteToFriend();
                return true;
            case ByName or ByPlace:
                PlayRow();
                ByPlaceAC = id == ByPlace;
                Sort();
                ShowRows();
                return true;
            case AddGroup:
                PlayRow();
                AskForGroup();
                return true;
            case EveryoneId or FriendsOnlyId:
                PlayRow();
                bool restricted = id == FriendsOnlyId;
                _checks10C[0]?.SetOn(!restricted);
                _checks10C[1]?.SetOn(restricted);
                if (RestrictedAD == restricted) return true;
                RestrictedAD = restricted;
                Ask(restricted ? Restrict : Release1D);
                return true;
            case >= FirstRowId and < FirstRowId + Rows:
                int chosen = FirstA4 + id - FirstRowId;
                Choose(chosen, SelectedA8 == chosen && chosen < Entries && _rowsF0[id - FirstRowId]!.IsDoubleClick());
                return true;
            default: return false;
        }
    }

    /// <summary>The row of that one was pressed, or pressed twice.</summary>
    internal void Choose(int chosen, bool twice)
    {
        PlayRow();
        if (chosen >= Entries) return;
        if (twice)
        {
            WriteToFriend();
            return;
        }
        SelectedA8 = chosen;
        Enable(Button(Remove), true);
        Enable(Button(Write), true);
    }

    /// <summary>vt+0x7C 00590430(view, open) (RET 8).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 == view) return;
        EntryB0?.SetView(view, false);
        _askAE = true;
        SetViewBase(view, open);
    }

    // CompareStringsCaseInsensitive 00A2A9A0 with "offline" 00B7F394.
    internal static bool IsAway(ReadOnlySpan<byte> place) => Ascii.EqualsIgnoreCase(place, "offline"u8);

    /// <summary>00590550 (raw): who is not there is half as bright and has no line below him.</summary>
    protected override void ShowRows()
    {
        for (int i = 0; i < Rows; i++)
        {
            var (name, place) = (_names114[i]!, _places130[i]!);
            if ((uint)(FirstA4 + i) >= (uint)_shownB4.Count)
            {
                name.SetTextWidgetText(" \0"u8, 0); // 00B6E948
                place.SetTextWidgetText(" \0"u8, 0);
                Enable(_rowsF0[i], false);
                continue;
            }
            var friend = _shownB4.First[FirstA4 + i].Friend;
            name.SetTextWidgetText(TextOf(&friend->Name00), 0);
            place.SetTextWidgetText(TextOf(&friend->Place10), 0);
            Enable(_rowsF0[i], true);
            bool away = IsAway(friend->Place10.Span);
            name.SetUnderlined(!away);
            SetBright(name, away ? 0.5f : 1f);
            SetBright(place, away ? 0.5f : 1f);
        }
    }

    // In line: +0x2FC, and the text is drawn anew.
    private static void SetBright(EnbInterfaceTextElementRenderObj text, float bright)
    {
        text.Field2FC = bright;
        text.Byte4C5 = 0;
    }

    /// <summary>00590C70 (raw): the name is lit under the mouse, and with the place for the chosen one; who is not there is dark again after it.</summary>
    private void LightRows()
    {
        EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
        for (int i = 0; i < Rows; i++)
        {
            var (name, place) = (_names114[i]!, _places130[i]!);
            bool chosen = FirstA4 + i == SelectedA8;
            if (_rowsF0[i]?.HitTest(x, y) == true || chosen)
            {
                name.SetActiveColour(true);
                SetBright(name, 1f);
                if (!chosen) continue;
                place.SetActiveColour(true);
                SetBright(place, 1f);
                continue;
            }
            name.SetActiveColour(false);
            place.SetActiveColour(false);
            if (!IsAway(place.Text.Text)) continue;
            SetBright(name, 0.5f);
            SetBright(place, 0.5f);
        }
    }

    /// <summary>00591030.</summary>
    private void EnableAll(bool on)
    {
        foreach (var button in _buttonsD0) Enable(button, on);
        foreach (var row in _rowsF0) Enable(row, on);
        if (!on || SelectedA8 >= 0) return;
        Enable(Button(Remove), false);
        Enable(Button(Write), false);
    }

    private static Friend* Make(EnbHeapString* name, EnbHeapString* place)
    {
        var friend = EnbRetailHeap.AllocateMemory<Friend>();
        friend->Name00.ConstructCopy(in *name);
        friend->Place10.ConstructCopy(in *place);
        return friend;
    }

    private static void DestructEntry(Entry* entry)
    {
        entry->Friend->Place10.Destruct();
        entry->Friend->Name00.Destruct();
        EnbRetailHeap.FreeMemory(entry->Friend);
    }

    // 005906C0 and 00590810.
    private void ClearFriends()
    {
        _shownB4.Clear(&DestructEntry);
        _friendsC4.Clear(&DestructEntry);
    }

    /// <summary>005908B0 (raw): all of them sorted anew, each a copy; nobody is chosen any more. By the place, whoever is away comes behind everybody who is not; who is not away is held against the word "offline" like
    /// against any other place, so a place that comes after it in the alphabet (the capitals come first) stands behind them (retail).</summary>
    private void Sort()
    {
        Changes++;
        _shownB4.Clear(&DestructEntry);
        for (var node = _friendsC4.First; node != _friendsC4.Head; node = node->Next)
        {
            var friend = node->Value.Friend;
            int at = 0;
            while (at < _shownB4.Count && !ComesBefore(friend, _shownB4.First[at].Friend)) at++;
            var copy = new Entry { Friend = Make(&friend->Name00, &friend->Place10) };
            _shownB4.Insert(at, &copy);
        }
        SetCount(_shownB4.Count);
        SliderA0!.Layout(false);
        SelectedA8 = -1;
        Enable(Button(Remove), false);
        Enable(Button(Write), false);
    }

    private bool ComesBefore(Friend* friend, Friend* other)
    {
        if (ByPlaceAC)
        {
            if (IsAway(friend->Place10.Span) && !IsAway(other->Place10.Span)) return false;
            int place = Compare(friend->Place10.CStr(), other->Place10.CStr());
            if (place != 0) return place < 0;
        }
        return Compare(friend->Name00.CStr(), other->Name00.CStr()) < 0;
    }

    /// <summary>005910D0: the server is asked to take the chosen one off; nobody chosen: reported (00B7F3A0, line 0x24A).</summary>
    private void TakeOff()
    {
        if (SelectedA8 < 0 || SelectedA8 >= Entries) EnbRetailReport.ReportFailIfTriggered(0x00B7F3A0, File, 0x24A);
        else Ask(NoLonger, _shownB4.First[SelectedA8].Friend->Name00.CStr());
    }

    /// <summary>00591C30 (raw): each of the five members of the group who has a name.</summary>
    private void AskForGroup()
    {
        var group = _sclient.FindGroup();
        if (group == null) return;
        for (var member = group->Members.Begin; member < group->Members.End; member++)
        {
            byte* name = ((EnbGroupMemberAuxData*)*member)->Name.Value;
            if (name != null && *name != 0) Ask(Befriend, name);
        }
    }

    /// <summary>StartPrivateChatWithSelectedFriend 00591EE0 (raw): a word to the chosen one, when he is there; else a line says that he is not. Nobody chosen: reported (00B7F474, line 0x2C8); no chat: 0x2CE.</summary>
    private void WriteToFriend()
    {
        if (SelectedA8 < 0 || SelectedA8 >= Entries)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F474, File, 0x2C8);
            return;
        }
        if (_sclient.ChatPanel is not { } chat)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F468, File, 0x2CE);
            return;
        }
        var friend = _shownB4.First[SelectedA8].Friend;
        if (friend->Place10.Span.SequenceEqual("offline"u8))
        {
            _sclient.AddChatMessage(0x11, "Friend not online."u8, false); // 00B7F440
            return;
        }
        chat.SelectPlayer(friend->Name00.CStr());
        ((IEnbInterfaceClient)_sclient).OpenTell00744E70(true);
        (chat as EnbInterfaceWindow)?.BringToFront();
    }

    /// <summary>005913E0(names, places) (RET 0x20): another list. Not as many places as names: reported (00B7F404, line 0x262), and the old list stays. All rows can be pressed then, the empty ones too (retail).</summary>
    public void ShowList(EnbHeapVector<EnbHeapString>* names, EnbHeapVector<EnbHeapString>* texts)
    {
        if (names->Count != texts->Count)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F404, File, 0x262);
            return;
        }
        _friendsC4.Clear(&DestructEntry);
        for (int i = 0; i < names->Count; i++) _friendsC4.Append()->Friend = Make(names->First + i, texts->First + i);
        Sort();
        ShowRows();
        EnableAll(true);
    }

    /// <summary>005916B0(name, place) (RET 0x20).</summary>
    void IEnbServerFriends.Add(EnbHeapString* name, EnbHeapString* text)
    {
        _friendsC4.Append()->Friend = Make(name, text);
        Sort();
        ShowRows();
    }

    /// <summary>00591880(name) (RET 0x10; raw): the first that is called so, to the letter.</summary>
    void IEnbServerFriends.Remove(EnbHeapString* name)
    {
        for (var node = _friendsC4.First; node != _friendsC4.Head; node = node->Next)
        {
            if (Compare(node->Value.Friend->Name00.CStr(), name->CStr()) != 0) continue;
            _friendsC4.Erase(node, &DestructEntry);
            break;
        }
        Sort();
        ShowRows();
    }
}
