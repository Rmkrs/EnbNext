using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The guild (0x190 bytes, vtable 00B081A4, model tsi35a; 00819420..0081DF60): its members sorted, those who are not there at the end, and what the player may do with them by his rank. Each button sends a line of the chat ("/gc ...");
/// who comes and goes the server tells. The chat opens it (<see cref="EnbChatPanel.MakePage"/>). One who is in no guild gets the line for the name of a new one instead. Type: +0x190.</summary>
public sealed unsafe class EnbGuildWindow : EnbListPanel, IEnbServerGuild
{
    internal const int Exit = 1, Recruit = 2, Kick = 3, Promote = 4, Demote = 5, Disband = 6, Tag = 7, Message = 8, Public = 9, Private = 10, Leave = 11, Contributions = 12, ShowStats = 13;
    private const int FirstRowId = 0xF, SliderId = 0x17;
    /// <summary>What <see cref="_askedC8"/> is while a new guild gets its name.</summary>
    private const int Create = 0x18;
    /// <summary>The packet 0x33 with a line of the chat.</summary>
    private const byte ChatLine = 3;

    /// <summary>One of the guild (0x20 bytes): his name, and what else the server says of him: his rank between two ", where he is or "(offline)".</summary>
    private struct Member
    {
        public EnbHeapString Name00, Text10;

        public static void Destruct(Member* member)
        {
            member->Text10.Destruct();
            member->Name00.Destruct();
        }
    }

    private readonly EnbSClient _sclient;
    /// <summary>+0xAC: the name of the one who is chosen; he stays chosen when the list comes anew.</summary>
    private EnbHeapString _chosenAC;
    /// <summary>+0xBC: the texts the server sends, in a window of their own.</summary>
    internal EnbGuildTextsWindow? TextsBC { get; private set; }
    /// <summary>+0xC0, +0xC4: the line for a text or the name of a guild, and the one for a player's name or his tag.</summary>
    internal EnbTextEntryWindow? LongC0 { get; private set; }
    internal EnbTextEntryWindow? ShortC4 { get; private set; }
    /// <summary>+0xC8: which button opened the line.</summary>
    private int _askedC8;
    internal int Asked => _askedC8;
    /// <summary>For Next's own window: one is chosen whose rank is among those the server named.</summary>
    internal bool KnowsRank => Selected != null && _ranks180.Count != 0 && RankOf(Selected) >= 0;
    /// <summary>For Next's own window: counts the lists there were; and one of the members, his name and what the server says of him.</summary>
    internal int Changes { get; private set; }
    internal void MemberAt(int entry, out ReadOnlySpan<byte> name, out ReadOnlySpan<byte> text) 
    {
        name = _shownCC.First[entry].Name00.Span;
        text = _shownCC.First[entry].Text10.Span;
    }
    /// <summary>+0xD0 (+0xCC): the members as they are shown; +0xE0 (+0xDC): as they came. (Retail has pointers to them.)</summary>
    private EnbHeapVector<Member> _shownCC;
    private EnbHeapList<Member> _membersDC;
    /// <summary>+0xE8: by their ids from 1.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsE8 = new EnbUiButtonGadget?[13];
    /// <summary>+0x11C, +0x138, +0x154: the rows, the names and the texts, counted.</summary>
    private readonly EnbUiButtonGadget?[] _rows11C = new EnbUiButtonGadget?[Rows];
    private readonly EnbInterfaceTextElementRenderObj?[] _names138 = new EnbInterfaceTextElementRenderObj?[Rows], _texts154 = new EnbInterfaceTextElementRenderObj?[Rows];
    /// <summary>+0x170: a bit for each thing the player may do; +0x174, +0x178, +0x17C: whom he may promote (ranks below), remove (up to), and demote (above).</summary>
    private uint _may170;
    private int _promotes174 = -1, _removes178 = -1, _demotes17C = -1;
    /// <summary>+0x184 (+0x180): the names of the ranks.</summary>
    private EnbHeapVector<EnbGuildRankName> _ranks180;

    internal EnbUiButtonGadget? Button(int id) => _buttonsE8[id - Exit];
    internal ReadOnlySpan<EnbUiButtonGadget?> Rows11C => _rows11C;
    internal ReadOnlySpan<EnbInterfaceTextElementRenderObj?> Names138 => _names138;
    internal ReadOnlySpan<EnbInterfaceTextElementRenderObj?> Texts154 => _texts154;
    internal override int Entries => _shownCC.Count;

    bool IEnbServerGuild.Open7C => Open7C;

    /// <summary>00819420(client) (RET 4).</summary>
    public EnbGuildWindow(EnbSClient sclient) : base(sclient, 0x190)
    {
        _sclient = sclient;
        _chosenAC.Construct();
        _shownCC.Construct();
        _membersDC.Construct();
        _ranks180.Construct();
    }

    /// <summary>vt+0 008196A0 -> 008196D0.</summary>
    protected override void Destruct()
    {
        TextsBC?.Release();
        TextsBC = null;
        LongC0?.Release();
        LongC0 = null;
        ShortC4?.Release();
        ShortC4 = null;
        if (Open7C)
        {
            Refresh(false);
            ClearMembers();
            CloseBase();
        }
        LeaveSlider();
        _ranks180.Destruct(&EnbGuildRankName.Destruct);
        for (int i = 0; i < Rows; i++)
        {
            _names138[i]?.ReleaseRef();
            _texts154[i]?.ReleaseRef();
            (_names138[i], _texts154[i]) = (null, null);
        }
        _membersDC.Destruct(&Member.Destruct);
        _shownCC.Destruct(&Member.Destruct);
        _chosenAC.Destruct();
        base.Destruct();
    }

    private void ClearMembers()
    {
        Changes++;
        _shownCC.Clear(&Member.Destruct);
        _membersDC.Clear(&Member.Destruct);
    }

    /// <summary>vt+0x54 008199F0.</summary>
    public override void Load()
    {
        if (!LoadModel("tsi35a\0"u8, "fa_tsi35a.ini\0"u8)) return; // 00BA8064, 00BA806C
        for (int id = Exit; id <= ShowStats; id++)
        {
            // 00BA7ED8
            _buttonsE8[id - Exit] = AddButton(id switch
            {
                Exit => "EXIT", Recruit => "Recruit", Kick => "Remove", Promote => "Promote", Demote => "Demote", Disband => "Disband", Tag => "Tag", Message => "Message", Public => "Public", Private => "Private", Leave => "Leave",
                Contributions => "Contributions", _ => "ShowStats",
            }, id, default);
            SetTooltip(id);
        }
        for (int i = 0; i < Rows; i++)
        {
            _rows11C[i] = AddRow($"NAME{i:00}", FirstRowId + i); // 00B85398
            _names138[i] = HoldText($"name{i:00}_TSI35a"); // 00BA8044
            _texts154[i] = HoldText($"LOCATION{i:00}_TSI35a"); // 00BA802C
        }
        TextsBC = new EnbGuildTextsWindow(Client40!.GetSClient());
        TextsBC.Load();
        LongC0 = new EnbTextEntryWindow(Client40.GetSClient(), Anything, 0xFE);
        LongC0.Load();
        LongC0.AsNameCD = false;
        ShortC4 = new EnbTextEntryWindow(Client40.GetSClient(), EnbTextEntryWindow.Name, 0x14);
        ShortC4.Load();
        ShortC4.AsNameCD = true;
        MakeSlider(SliderId);
        AddBack(true, default);
    }

    /// <summary>The kind of a line that takes every letter.</summary>
    private const int Anything = 2;

    // 0065EFB0 with "UI_GUILD" 00BA8058 and the names 00BA7F10.
    private void SetTooltip(int id) => Button(id)?.SetLocalizedTooltip("UI_GUILD\0"u8, id switch
    {
        Exit => "EXIT\0"u8, Recruit => "RECRUIT\0"u8, Kick => "REMOVE\0"u8, Promote => "PROMOTE\0"u8, Demote => "DEMOTE\0"u8, Disband => "DISBAND\0"u8, Tag => "TAG\0"u8, Message => "MESSAGE\0"u8, Public => "MAKE_PUBLIC\0"u8,
        Private => "MAKE_PRIVATE\0"u8, Leave => "LEAVE\0"u8, Contributions => "CONTRIBUTION\0"u8, _ => "STATS\0"u8,
    });

    /// <summary>vt+0x58 00819FB0 (raw): empty, until the server's list is there. Without a guild: the line for the name of a new one, and the window is not seen.</summary>
    public override void Open()
    {
        if (Open7C) return;
        OpenPanel();
        ClearMembers();
        SelectedA8 = -1;
        SetCount(0);
        SliderA0!.Layout(false);
        ClearChosen();
        Button(Exit)?.Undim();
        if (!_sclient.IsInGuild())
        {
            LongC0!.SetTitle("Create a new Guild\0"u8); // 00BA807C
            LongC0.Open();
            LongC0.SetText("\0"u8);
            _askedC8 = Create;
            Refresh(false);
            Model84!.SetHidden(true);
            return;
        }
        Client40!.SendGuildRanksRequest(); // 0081BFD0
        AskForList();
        Refresh(true);
    }

    /// <summary>0081BF40: the members, please.</summary>
    public void AskForList() => Send("/gc list all\0"u8); // 00BA8190

    /// <summary>vt+0x5C 0081A200.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        Refresh(false);
        ClearMembers();
        CloseBase();
    }

    /// <summary>vt+0x60 0081A330 (raw). One who is in no guild any more has no such window.</summary>
    public override void Step()
    {
        ReadSlider();
        SliderA0!.Layout(false);
        LightRows();
        StepLine();
        if (_sclient.IsInGuild() && TextsBC is { Open7C: true, ResultA8: 1 or 2 } texts) texts.Close();
        if (Model84!.IsHidden() || _sclient.IsInGuild()) return;
        Close();
        Value98 = 1;
    }

    /// <summary>vt+0x68 0081A420(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Exit:
                PlayClick();
                Close();
                Value98 = 1;
                return true;
            case Recruit: AskFor(id, ShortC4!, "Recruit Member\0"u8); return true; // 00BA8120
            case Tag: AskFor(id, ShortC4!, "Set Member Tag\0"u8); return true; // 00BA80E0
            case Message: AskFor(id, LongC0!, "Enter Guild Message\0"u8); return true; // 00BA8108
            case ShowStats: AskFor(id, LongC0!, "Enter Guild Name\0"u8); return true; // 00BA80F4
            case Kick or Promote or Demote or Contributions:
                PlayClick();
                TellAbout(id);
                return true;
            case Disband: Say("/gc disband\0"u8); return true; // 00BA80C4
            case Public: Say("/gc publicstats on\0"u8); return true; // 00BA80AC
            case Private: Say("/gc publicstats off\0"u8); return true; // 00BA8094
            case Leave: Say("/gc leave\0"u8); return true; // 00BA80D4
            case >= FirstRowId and < FirstRowId + Rows:
                Choose(FirstA4 + id - FirstRowId);
                return true;
            default: return false;
        }
    }

    /// <summary>The row of that one was pressed.</summary>
    internal void Choose(int entry)
    {
        PlayRow();
        SelectedA8 = entry;
        if (Selected == null) return;
        _chosenAC.Assign(in Selected->Name00);
        Refresh(true);
    }

    private void AskFor(int id, EnbTextEntryWindow line, ReadOnlySpan<byte> title)
    {
        _askedC8 = id;
        PlayClick();
        line.SetTitle(title);
        line.Open();
        line.SetText("\0"u8);
        Refresh(false);
    }

    private void Say(ReadOnlySpan<byte> line)
    {
        PlayClick();
        Send(line);
    }

    // The packet 0x33 008785D0(player, line, 3, 0).
    private void Send(ReadOnlySpan<byte> line)
    {
        fixed (byte* text = line) Client40!.SendLine(text, ChatLine, null);
    }

    // 008192C0(format, ..).
    private void Send(ReadOnlySpan<byte> format, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second = default)
    {
        Span<byte> line = stackalloc byte[0x200];
        var text = new EnbCrtSnprintf(line, format);
        text.Str(first);
        if (!second.IsEmpty || format.Count((byte)'%') > 1) text.Str(second);
        int end = Math.Min(text.End(), line.Length - 1);
        line[end] = 0;
        Send(line[..(end + 1)]);
    }

    /// <summary>The one who is chosen; none, or one behind the last: null (retail reads on behind the list).</summary>
    private Member* Selected => (uint)SelectedA8 < (uint)_shownCC.Count ? _shownCC.First + SelectedA8 : null;

    /// <summary>0081B610(id) (RET 4).</summary>
    private void TellAbout(int id)
    {
        if (Selected == null) return;
        var name = Selected->Name00.Span;
        switch (id)
        {
            case Kick: Send("/gc remove %s"u8, name); break; // 00BA8180
            case Promote: Send("/gc promote %s"u8, name); break; // 00BA816C
            case Demote: Send("/gc demote %s"u8, name); break; // 00BA815C
            default:
                Send("/gc contributions %s"u8, name); // 00BA8140
                TextsBC!.Close(); // they come into it from the first line on
                break;
        }
    }

    /// <summary>0081CB90 (raw): what was typed goes to the server, and the line goes with a yes and with a no. After the name of a new guild the window goes too. (Not as in retail: a tag for one who has left the guild meanwhile is not sent; retail
    /// reads before the list.)</summary>
    private void StepLine()
    {
        var line = ShortC4 is { Open7C: true } ? ShortC4 : LongC0;
        if (line is not { Open7C: true } || line.ResultC0 == 0) return;
        if (line.ResultC0 == 2)
        {
            byte* typed = line.CopyText();
            var text = EnbGadget.TextOf(typed);
            switch (_askedC8)
            {
                case Recruit: Send("/gc recruit %s"u8, text); break; // 00BA81EC
                case Tag:
                    if (Selected != null) Send("/gc tag %s \"%s\""u8, Selected->Name00.Span, text); // 00BA81B4
                    break;
                case Message: Send("/gc message %s"u8, text); break; // 00BA81C8
                case ShowStats:
                    Send("/gc stats %s"u8, text); // 00BA81DC
                    TextsBC!.Close();
                    break;
                case Create: Send("/gc create %s"u8, text); break; // 00BA81A4
            }
            EnbRetailHeap.FreeMemory(typed);
        }
        line.Close();
        if (_askedC8 != Create)
        {
            Refresh(true);
            return;
        }
        Close();
        Value98 = 1;
    }

    /// <summary>vt+0x7C 0081AA50(view, open) (RET 8).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 == view) return;
        TextsBC?.SetView(view, false);
        LongC0?.SetView(view, false);
        ShortC4?.SetView(view, false);
        SetViewBase(view, open);
    }

    /// <summary>0081ABA0.</summary>
    protected override void ShowRows()
    {
        for (int i = 0; i < Rows; i++)
        {
            bool there = (uint)(FirstA4 + i) < (uint)_shownCC.Count;
            var member = _shownCC.First + FirstA4 + i;
            _names138[i]!.SetTextWidgetText(there ? TextOf(&member->Name00) : " \0"u8, 0); // 00B6E948
            _texts154[i]!.SetTextWidgetText(there ? TextOf(&member->Text10) : " \0"u8, 0);
            Enable(_rows11C[i], there);
        }
    }

    /// <summary>0081B350: lit are the row under the mouse and the chosen one.</summary>
    private void LightRows()
    {
        EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
        for (int i = 0; i < Rows; i++)
        {
            bool lit = _rows11C[i]?.HitTest(x, y) == true || FirstA4 + i == SelectedA8;
            _names138[i]!.SetActiveColour(lit);
            _texts154[i]!.SetActiveColour(lit);
        }
    }

    // strstr 00A26870 with "(offline)" 00BA8134.
    private static bool IsAway(Member* member) => member->Text10.Span.IndexOf("(offline)"u8) >= 0;

    /// <summary>0081AEB0: all of them sorted by the name, those who are not there behind the others. Who was chosen stays it, when he is still there.</summary>
    private void Sort()
    {
        Changes++;
        _shownCC.Clear(&Member.Destruct);
        for (var node = _membersDC.First; node != _membersDC.Head; node = node->Next)
        {
            var member = &node->Value;
            bool away = IsAway(member);
            int at = 0;
            for (; at < _shownCC.Count; at++)
            {
                var other = _shownCC.First + at;
                bool otherAway = IsAway(other);
                if (away ? otherAway && Compare(member->Name00.CStr(), other->Name00.CStr()) < 0 : otherAway || Compare(member->Name00.CStr(), other->Name00.CStr()) < 0) break;
            }
            Member copy = default;
            copy.Name00.ConstructCopy(in member->Name00);
            copy.Text10.ConstructCopy(in member->Text10);
            _shownCC.Insert(at, &copy);
        }
        SelectedA8 = -1;
        if (_chosenAC.Length != 0)
        {
            for (int i = 0; i < _shownCC.Count && SelectedA8 < 0; i++)
                if (_chosenAC.Compare(in _shownCC.First[i].Name00) == 0) SelectedA8 = i;
        }
        if (SelectedA8 < 0) ClearChosen();
        FirstA4 = Math.Min(FirstA4, _shownCC.Count - 1);
        SliderA0!.SetRange(_shownCC.Count, Rows, true);
        ReadSlider();
        SliderA0.Layout(false);
        Enable(Button(Promote), false);
        Enable(Button(Demote), false);
        Enable(Button(Kick), false);
        Enable(Button(Tag), false);
        Enable(Button(Contributions), false);
    }

    // 0042A970 with 00BDA908.
    private void ClearChosen()
    {
        fixed (byte* empty = "\0"u8) _chosenAC.Assign(empty);
    }

    /// <summary>0081BA60(on) (RET 4; raw): what the player may do, by the bits the server sent, and with the one who is chosen by both ranks.</summary>
    private void Refresh(bool on)
    {
        for (int id = Exit; id <= ShowStats; id++)
        {
            Enable(Button(id), on);
            if (on) SetTooltip(id);
            else Button(id)?.SetTooltip(null);
        }
        foreach (var row in _rows11C) Enable(row, on);
        if (on && _sclient.IsInGuild())
        {
            Enable(Button(ShowStats), May(0));
            Enable(Button(Leave), May(2));
            Enable(Button(Recruit), May(3));
            Enable(Button(Kick), May(4));
            Enable(Button(Message), May(5));
            Enable(Button(Disband), May(8));
            Enable(Button(Public), May(10));
            Enable(Button(Private), May(11));
        }
        if (Selected == null)
        {
            Enable(Button(Kick), false);
            Enable(Button(Promote), false);
            Enable(Button(Demote), false);
            Enable(Button(Tag), false);
            Enable(Button(Contributions), false);
        }
        else
        {
            int rank = RankOf(Selected), own = _sclient.GetOwnGuildRank();
            Enable(Button(Promote), rank < _promotes174 && rank < own);
            Enable(Button(Kick), rank <= _removes178 && rank <= own);
            Enable(Button(Demote), rank > _demotes17C && rank < own);
            Enable(Button(Tag), May(9));
            Enable(Button(Contributions), May(1));
        }
        ShowRows();
    }

    private bool May(int bit) => (_may170 >> bit & 1) != 0;

    /// <summary>0081C930(text) (RET 0x10; raw): the number of the rank that stands in the text between its first letter, a ", and the next one; -1 for one that is not known, 0 while none is.</summary>
    private int RankOf(Member* member)
    {
        if (_ranks180.Count == 0) return 0;
        var name = member->Text10.Span;
        name = name.IsEmpty ? name : name[1..];
        int end = name.IndexOf((byte)'"');
        if (end >= 0) name = name[..end];
        for (int i = 0; i < _ranks180.Count; i++)
            if (_ranks180.First[i].Name.Span.SequenceEqual(name)) return (int)_ranks180.First[i].Rank;
        return -1;
    }

    /// <summary>0081C380(lines) (RET 0x10): the whole guild.</summary>
    public void ShowMembers(EnbHeapVector<EnbHeapString>* lines)
    {
        _membersDC.Clear(&Member.Destruct);
        for (var line = lines->First; line != lines->Last; line++)
        {
            var member = _membersDC.Append();
            member->Name00.Construct();
            member->Text10.Construct();
            Read(line->Span, member);
        }
        Sort();
        Refresh(true);
        ShowRows();
    }

    /// <summary>0081D290(line, name, text) with 004FB810 (raw): the first word, or what stands between two ", is the name, and what comes behind the room after it the text. An empty line, and one whose " has no second, is one without a name.</summary>
    private static void Read(ReadOnlySpan<byte> line, Member* member)
    {
        int at = 0, end;
        while (at < line.Length && IsRoom(line[at])) at++;
        if (at == line.Length) return;
        int rest;
        if (line[at] == '"')
        {
            int length = line[++at..].IndexOf((byte)'"');
            if (length < 0) return;
            end = at + length;
            rest = end + 1;
        }
        else
        {
            for (end = at; end < line.Length && !IsRoom(line[end]);) end++;
            rest = end;
        }
        while (rest < line.Length && IsRoom(line[rest])) rest++;
        fixed (byte* text = line)
        {
            member->Name00.Assign(text + at, (uint)(end - at));
            member->Text10.Assign(text + rest, (uint)(line.Length - rest));
        }
    }

    // isspace 00A26358.
    private static bool IsRoom(byte letter) => letter is (byte)' ' or >= 9 and <= 13;

    /// <summary>0081C1F0(lines) (RET 0x10), or 0081C060 while the window for texts is open: then they come behind the others.</summary>
    public void ShowTexts(EnbHeapVector<EnbHeapString>* lines)
    {
        if (TextsBC!.Open7C)
        {
            TextsBC.Add(lines);
            return;
        }
        TextsBC.Open();
        TextsBC.Show(lines);
    }

    /// <summary>0081C5E0(what he may, whom he promotes, removes, demotes) (RET 0x10).</summary>
    public void SetPermissions(uint may, uint promotes, uint removes, uint demotes)
    {
        (_may170, _promotes174, _removes178, _demotes17C) = (may, (int)promotes, (int)removes, (int)demotes);
        Refresh(true);
    }

    /// <summary>0081C630(ranks) (RET 4).</summary>
    public void SetRankNames(EnbHeapVector<EnbGuildRankName>* ranks)
    {
        _ranks180.Clear(&EnbGuildRankName.Destruct);
        for (var rank = ranks->First; rank != ranks->Last; rank++)
        {
            EnbGuildRankName copy = default;
            EnbGuildRankName.Copy(&copy, rank);
            _ranks180.Append(&copy);
        }
        Refresh(true);
    }
}

/// <summary>The texts the server sends about a guild, nine lines of them at once (0xE8 bytes, vtable 00B08304, model tsi36a; 0081E030..0081FC70). <see cref="EnbGuildWindow"/> has one and closes it when a button was pressed. Type: +0xE8.</summary>
public sealed unsafe class EnbGuildTextsWindow : EnbChatPanelBase
{
    private const int Lines = 9, Exit = 1, Done = 2, SliderId = 0xE;

    /// <summary>+0xA0.</summary>
    internal EnbSliderGadget? SliderA0 { get; private set; }
    /// <summary>+0xA4: the line that is shown first.</summary>
    internal int FirstA4 { get; private set; }
    /// <summary>+0xA8: a button was pressed.</summary>
    internal int ResultA8 { get; private set; }
    /// <summary>+0xB0 (+0xAC): the lines.</summary>
    private EnbHeapVector<EnbHeapString> _linesAC;
    /// <summary>+0xBC.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsBC = new EnbUiButtonGadget?[2];
    /// <summary>+0xC4: counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _textsC4 = new EnbInterfaceTextElementRenderObj?[Lines];

    internal EnbUiButtonGadget? Button(int id) => _buttonsBC[id - Exit];
    internal ReadOnlySpan<EnbInterfaceTextElementRenderObj?> TextsC4 => _textsC4;
    internal int Count => _linesAC.Count;
    /// <summary>For Next's own window: counts what was told; and a line.</summary>
    internal int Changes { get; private set; }
    internal ReadOnlySpan<byte> TextAt(int line) => _linesAC.First[line].Span;

    /// <summary>0081E030(client) (RET 4).</summary>
    public EnbGuildTextsWindow(IEnbInterfaceClient? client) : base(client, 0xE8) => _linesAC.Construct();

    /// <summary>vt+0 0081E1B0 -> 0081E1D0.</summary>
    protected override void Destruct()
    {
        if (Open7C)
        {
            foreach (var button in _buttonsBC) button?.SetEnabled(false);
            _linesAC.Clear(&DestructText);
            CloseBase();
        }
        SliderA0?.Attach(null, false, 0);
        SliderA0 = null;
        for (int i = 0; i < Lines; i++)
        {
            _textsC4[i]?.ReleaseRef();
            _textsC4[i] = null;
        }
        _linesAC.Destruct(&DestructText);
        base.Destruct();
    }

    private static void DestructText(EnbHeapString* text) => text->Destruct();

    /// <summary>vt+0x54 0081E3E0.</summary>
    public override void Load()
    {
        if (!LoadModel("tsi36a\0"u8, "fa_tsi36a.ini\0"u8)) return; // 00BA8250, 00BA8258
        for (int id = Exit; id <= Done; id++)
        {
            _buttonsBC[id - Exit] = AddButton(id == Exit ? "exit" : "button01", id, default); // 00BA8204
            Button(id)?.SetLocalizedTooltip("UI_GUILD_LIST\0"u8, id == Exit ? "EXIT\0"u8 : "CLOSE\0"u8); // 00BA8240, 00BA8210
        }
        for (int i = 0; i < Lines; i++) _textsC4[i] = EnbAttachedTexts.Instance!.Hold(Encoding.ASCII.GetBytes($"name{i:00}_TSI36a\0"), Model84); // 00BA822C
        SliderA0 = AddSlider(SliderId, false);
        SliderA0.Attach(Model84, false, 0);
        AddBack(true, default);
    }

    /// <summary>vt+0x58 0081E5C0: empty.</summary>
    public override void Open()
    {
        if (Open7C) return;
        OpenPanel();
        _linesAC.Clear(&DestructText);
        SetCount(-1);
        SliderA0!.SetValue(0f, false);
        foreach (var button in _buttonsBC) button?.SetEnabled(true);
        Button(Exit)?.Undim();
        ResultA8 = 0;
    }

    /// <summary>vt+0x5C 0081E770.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        ResultA8 = 0;
        foreach (var button in _buttonsBC) button?.SetEnabled(false);
        _linesAC.Clear(&DestructText);
        CloseBase();
    }

    /// <summary>vt+0x60 0081E860.</summary>
    public override void Step()
    {
        ReadSlider();
        SliderA0!.Layout(false);
    }

    /// <summary>vt+0x68 0081E920(id) (RET 4): its owner closes it. The answer is no, whatever was pressed (retail).</summary>
    public override bool OnAction(int id)
    {
        if (id is not (Exit or Done)) return false;
        EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
        ResultA8 = 1;
        return false;
    }

    // The lines there are, from first on until the slider says another one.
    private void SetCount(int first)
    {
        FirstA4 = first;
        SliderA0!.SetRange(_linesAC.Count, Lines, true);
        ReadSlider();
    }

    private void ReadSlider()
    {
        int first = (int)SliderA0!.Value_D4; // __ftol 00A264EC
        if (FirstA4 == first) return;
        FirstA4 = first;
        ShowLines();
    }

    /// <summary>0081EB10.</summary>
    private void ShowLines()
    {
        for (int i = 0; i < Lines; i++)
        {
            bool there = (uint)(FirstA4 + i) < (uint)_linesAC.Count;
            var line = _linesAC.First + FirstA4 + i;
            _textsC4[i]!.SetTextWidgetText(there ? new ReadOnlySpan<byte>(line->CStr(), (int)line->Length + 1) : "\0"u8, 0); // 00BDA908
        }
    }

    private void Append(EnbHeapVector<EnbHeapString>* lines)
    {
        Changes++;
        for (var line = lines->First; line != lines->Last; line++)
        {
            EnbHeapString copy = default;
            copy.ConstructCopy(in *line);
            _linesAC.Append(&copy);
        }
    }

    /// <summary>0081EC90(lines) (RET 0x10): these behind the others.</summary>
    public void Add(EnbHeapVector<EnbHeapString>* lines)
    {
        Append(lines);
        ShowLines();
        SetCount(FirstA4);
    }

    /// <summary>0081EEA0(lines) (RET 0x10): these alone, from the first on.</summary>
    public void Show(EnbHeapVector<EnbHeapString>* lines)
    {
        _linesAC.Clear(&DestructText);
        Append(lines);
        SetCount(-1);
        ShowLines();
        foreach (var button in _buttonsBC) button?.SetEnabled(true);
    }
}
