using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The talk with somebody: six lines of what he says, page by page, up to five answers, and the way to what he sells (0x180 bytes, vtable 00AF8B4C; ui_talkt.cpp, 0064B6E0..0064F310; "raw" stands where it was read). In space it has the model
/// TLI00A and a picture of who speaks (<see cref="EnbSpaceTalkWindow"/>), in a station TLI02A. The window of the vendor takes its place while that is open. Type: base +0xAC, +0x180.</summary>
public unsafe class EnbTalkWindow : EnbMeshWindow, IEnbServerTalk, IEnbFontUser
{
    /// <summary>00B8BC9C: ui_talkt.cpp.</summary>
    private const uint File = 0x00B8BC9C;

    public const int Pages = 6, Answers = 5;
    internal const int ExitId = 6, MoreId = 7, SkillId = 8, TradeId = 9;
    private const int EscapeId = 11, BackId = 12;
    /// <summary>What the server is told: the player goes; +0x158: the window closes, because of the vendor or because nobody knows why.</summary>
    private const int PlayerGoes = -26, VendorGoes = -26, Quit = -30;
    /// <summary>00AEF8F0: so much of the width of a line is used.</summary>
    private const float Used = 0.95f;

    /// <summary>+0xAC: where it is, 0 in space and 1 in a station (00B8BBC4).</summary>
    private readonly bool _inStationAC;
    /// <summary>+0xB0: the answers there are.</summary>
    private EnbHeapVector<EnbTalkResponse> _responsesB0;
    /// <summary>+0xC4: the answers; +0xD8: exit, +0xDC: more, +0xE0: the skills, +0xE4: trade.</summary>
    private readonly EnbUiButtonGadget?[] _answersC4 = new EnbUiButtonGadget?[Answers];
    public EnbUiButtonGadget? ExitD8 { get; private set; }
    public EnbUiButtonGadget? MoreDC { get; private set; }
    public EnbUiButtonGadget? SkillE0 { get; private set; }
    public EnbUiButtonGadget? TradeE4 { get; private set; }
    /// <summary>+0xEC and +0xF0: the widths of a line of his and of an answer.</summary>
    private int _widthEC = 400, _answerWidthF0 = 400;
    public (int Line, int Answer) Widths => (_widthEC, _answerWidthF0);
    /// <summary>+0xF4: the next line that is shown.</summary>
    public int NextLineF4 { get; private set; }
    /// <summary>+0xF8: his lines; +0x110: his name; +0x114: "Reply". Counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _linesF8 = new EnbInterfaceTextElementRenderObj?[Pages];
    private EnbInterfaceTextElementRenderObj? _name110, _reply114;
    /// <summary>+0x118: what he says, in lines.</summary>
    private readonly EnbTextWrap _said118 = new();
    /// <summary>+0x11C: the speech to play; +0x12C: the one that plays, counted.</summary>
    private EnbHeapString _speech11C;
    private EnbAudibleSound* _sound12C;
    public EnbAudibleSound* Speech12C => _sound12C;
    /// <summary>+0x130: what he has said since somebody asked. (What the player has said, +0x140, is read by 0064CFC0 only, which nobody calls: it is not kept.)</summary>
    private EnbHeapString _his130;
    /// <summary>+0x150: the server is to be told +0x154.</summary>
    private bool _tells150;
    private int _action154;
    /// <summary>+0x158: below 0 it closes (asked by 0064D3E0).</summary>
    public int Ends158 { get; private set; }
    /// <summary>+0x15C: the vendor's window; +0x160: the window that is there in its place. Counted.</summary>
    public EnbVendorWindow? Vendor15C { get; private set; }
    public EnbInterfaceWindow? Other160 { get; private set; }
    /// <summary>+0x164: the talk is over with that window.</summary>
    private bool _endsWithOther164;
    /// <summary>+0x168: the whole answer beside the mouse; +0x16C: the answers that are cut; +0x174: the one that is shown, -1 none.</summary>
    private EnbDynamicWindow? _full168;
    private readonly bool[] _cut16C = new bool[Answers];
    public int Shown174 { get; private set; } = -1;

    public EnbUiButtonGadget? GetAnswer(int place) => _answersC4[place];
    public EnbDynamicWindow? Full168 => _full168;
    public int ResponseCount => _responsesB0.Count;
    // ---- for Next's own window over it: no field of retail's ----

    /// <summary>Another number whenever something else is said.</summary>
    internal int Changes { get; private set; }
    /// <summary>The last page is "Done".</summary>
    internal bool SaysDone { get; private set; }
    internal EnbTextWrap Said118 => _said118;
    internal ReadOnlySpan<byte> NameNow => _name110 is { } name ? TextOf(name.Text.Text) : default;
    internal ReadOnlySpan<byte> AnswerText(int place) => EnbGadget.TextOf(_responsesB0.First[place].Text.CStr());
    /// <summary>In a station: what was said in the room last, for the face in Next's window (<see cref="EnbOwnTalk"/>), which takes it.</summary>
    internal byte[]? Spoken { get; set; }
    /// <summary>The picture of who speaks, in space.</summary>
    internal virtual EnbAvatarPip? Picture => null;

    private static ReadOnlySpan<byte> TextOf(ReadOnlySpan<byte> text) => text.IndexOf((byte)0) is var end and >= 0 ? text[..end] : text;

    /// <summary>0064EEA0: what he sells is open.</summary>
    public bool IsVendorOpen => Other160 is not null && Other160 == Vendor15C;

    private static ReadOnlySpan<byte> EnbItemTexts(ref EnbHeapString text) => text.Length == 0 ? "\0"u8 : new ReadOnlySpan<byte>(text.CStr(), (int)text.Length + 1);

    private ReadOnlySpan<byte> Suffix => _inStationAC ? "TLI02A"u8 : "TLI00A"u8;
    private string LayoutFile => _inStationAC ? "fa_TLI02A.ini" : "fa_TLI00A.ini";

    /// <summary>0064B6E0(sclient, where) (RET 8; decompile).</summary>
    public EnbTalkWindow(IEnbInterfaceClient client, bool inStation, uint size = 0x180) : base(new EnbBridgeInterfaceMesh(inStation ? "TLI02A" : "TLI00A", 1), client, size)
    {
        _inStationAC = inStation;
        _responsesB0.Construct();
        _speech11C.Construct();
        _his130.Construct();
    }

    /// <summary>vt+0 0064B910 -> 0064B940 (decompile): closed first (which tells the server that the player goes, also when it is closed already).</summary>
    protected override void Destruct()
    {
        _styles?.FontUsers.Remove(this);
        CloseTalk();
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        if (_name110 is not null) EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, System.Text.Encoding.ASCII.GetBytes(LayoutFile + "\0"));
        LetOther();
        Vendor15C?.Release();
        Vendor15C = null;
        _said118.Destruct();
        _full168?.ReleaseRef();
        _full168 = null;
        _his130.Destruct();
        _speech11C.Destruct();
        _reply114?.ReleaseRef();
        _name110?.ReleaseRef();
        _reply114 = _name110 = null;
        for (int i = 0; i < Pages; i++)
        {
            _linesF8[i]?.ReleaseRef();
            _linesF8[i] = null;
        }
        _responsesB0.Destruct(&EnbTalkResponse.Destruct);
        base.Destruct();
    }

    // "Talk%02d_%s" and the like: the name before the number, the number (-1 none), and the model.
    private EnbInterfaceTextElementRenderObj Find(ReadOnlySpan<byte> name, int number = -1)
    {
        Span<byte> full = stackalloc byte[0x20];
        full.Clear();
        int at = name.Length;
        name.CopyTo(full);
        if (number >= 0)
        {
            full[at++] = (byte)('0' + number / 10);
            full[at++] = (byte)('0' + number % 10);
        }
        full[at++] = (byte)'_';
        Suffix.CopyTo(full[at..]);
        return EnbAttachedTexts.Instance!.Get(full, Mesh84.Model1C);
    }

    private EnbInterfaceTextElementRenderObj Hold(ReadOnlySpan<byte> name, int number = -1)
    {
        var text = Find(name, number);
        text.AddRef();
        return text;
    }

    /// <summary>vt+0x54 0064BCA0 (decompile, the widths and the names raw): the layout "fa_TLI00A.ini", the texts, the buttons "ANSWER00" to "ANSWER04", "MORE", "SKILL", "TRADE" with their texts and "EXIT", the back "frame01", Escape, and the window
    /// of the whole answer. The two buttons at the side are off. Without its model nothing, where retail reads through a null.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, System.Text.Encoding.ASCII.GetBytes(LayoutFile + "\0"));
        EnbAttachedTexts.Instance!.Add(model);
        for (int i = 0; i < Pages; i++) _linesF8[i] = Hold("Talk"u8, i);
        _said118.Font28 = _linesF8[0]!.Font;
        (_styles = EnbTextStyleManager.Instance)?.FontUsers.Add(this);
        for (int i = 0; i < Answers; i++) Gadgets64.Add(_answersC4[i] = new EnbUiButtonGadget(Mesh84, $"ANSWER{i:00}", 0x55, 4), i + 1, View48);
        MoreDC = AddButton("MORE", MoreId, "More"u8, "MORE\0"u8);
        SkillE0 = AddButton("SKILL", SkillId, "Skill"u8, "SKILLS\0"u8);
        TradeE4 = AddButton("TRADE", TradeId, "Trade"u8, "TRADE\0"u8);
        ExitD8 = new EnbUiButtonGadget(Mesh84, "EXIT", 0x55, 3);
        Gadgets64.Add(ExitD8, ExitId, View48);
        ExitD8.SetLocalizedTooltip("UI_TALKTREE\0"u8, "EXIT\0"u8);
        var back = Mesh84.FindSubObject("frame01");
        Gadgets64.Add(new EnbWindowBackGadget(back), BackId, View48);
        back?.ReleaseRef();
        var escape = new EnbInputEvent { Key = 0x1B };
        Keys4C.Add(in escape, EscapeId);
        _widthEC = MeasureLine("TALK00", 0x00B8BC28, 0xE2, 400);
        _answerWidthF0 = MeasureLine("ANSWER00", 0x00B8BC18, 0xEE, _widthEC);
        _reply114 = Hold("Reply"u8);
        _name110 = Hold("NAME"u8);
        SetName(" \0"u8);
        _full168 = new EnbDynamicWindow("TALK_TREE_WINDOW\0"u8);
        _full168.SetSortLevel(3);
        Do(2);
        Do(4);
    }

    private EnbUiButtonGadget AddButton(string part, int id, ReadOnlySpan<byte> text, ReadOnlySpan<byte> tooltip)
    {
        var button = new EnbUiButtonGadget(Mesh84, part, 0x55, 4);
        button.SetTextElement(Find(text));
        Gadgets64.Add(button, id, View48);
        button.SetLocalizedTooltip("UI_TALKTREE\0"u8, tooltip);
        return button;
    }

    private int MeasureLine(string part, uint name, int line, int without)
    {
        var found = Mesh84.FindSubObject(part);
        if (found is null)
        {
            EnbRetailReport.ReportAssertionFailure(name, File, line);
            return without;
        }
        float half = found.GetBoundingBox().Extent.X;
        found.ReleaseRef();
        return (int)EnbX87.Ftol((half + half) * Used);
    }

    /// <summary>0064C7B0(name) (RET 4; decompile): who speaks; none asserted ("!NPCName" 00B8BBF4, line 0x10B).</summary>
    public void SetName(ReadOnlySpan<byte> name)
    {
        Changes++;
        if (_name110 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8BBF4, File, 0x10B);
        else _name110.SetTextWidgetText(name, 0);
    }

    /// <summary>vt+0x7C 0064CC40(view, open) (RET 8; decompile): the vendor's window goes with it, closed.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 == view) return;
        Vendor15C?.SetView(view, false);
        base.SetView(view, open);
    }

    /// <summary>vt+0x58 0064C800 (decompile), on its own layer: a new talk with its sound, or, after a window in its place, the answers there were.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (Other160 is null)
            {
                EnbBridgeInterfaceMesh.PlaySound("message_1.wav"u8);
                SetMore(true);
            }
            else ShowAnswers(false);
            Ends158 = 0;
            OpenMesh();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0064C8D0 (decompile).</summary>
    public override void Close() => CloseTalk();

    // At the end of an object the slots are this class's.
    private void CloseTalk()
    {
        if (Other160 is null)
        {
            Mesh84.ClearOwnItems();
            Mesh84.DeleteItems(-1);
            Do(2);
            Do(4);
            SetName(" \0"u8);
            Client40!.GetSClient()!.SendTalkAction(unchecked((byte)PlayerGoes));
        }
        else if (!Open7C)
        {
            Other160.Close();
            LetOther();
        }
        else if (Other160.Open7C) EnbRetailReport.ReportAssertionFailure(0x00B8BCE8, File, 0x145);
        StopSpeech();
        Erase(ref _speech11C);
        LetAnswersGo();
        if (Open7C) CloseMesh();
    }

    private void LetOther()
    {
        Other160?.Release();
        Other160 = null;
    }

    private static void Erase(ref EnbHeapString text)
    {
        text.Destruct();
        text.Construct();
    }

    private static void Append(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) to.Append(p, (uint)text.Length);
    }

    private void StopSpeech()
    {
        if (_sound12C == null) return;
        _sound12C->Vt->Stop(_sound12C, true);
        EnbHeapRefCountClass.ReleaseRef(&_sound12C->Base.Counted);
        _sound12C = null;
    }

    // In line in 0064C8D0, 0064D100 and 0064D400.
    private void LetAnswersGo()
    {
        Changes++;
        foreach (var answer in _answersC4) answer?.SetEnabled(false);
        ShowAnswers(true);
        LetFullGo();
    }

    private void LetFullGo()
    {
        if (Shown174 == -1) return;
        Shown174 = -1;
        _full168?.Clear(true);
        _full168?.RemoveFromScene();
    }

    /// <summary>vt+0x90 0064CC90(packet) (RET 4; decompile): opened, but not while a window is in its place; the answers, what he says, and the speech of it. No packet: reported (line 0x18B).</summary>
    public virtual void Show(EnbTalkTreePacket* packet)
    {
        if (packet == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8BD04, File, 0x18B);
            return;
        }
        if (!Open7C && Other160 is null) Open();
        _responsesB0.Destruct(&EnbTalkResponse.Destruct);
        _responsesB0.Construct();
        for (var from = packet->Responses.First; from != packet->Responses.Last; from++) _responsesB0.Append(from, &EnbTalkResponse.Copy, &EnbTalkResponse.Destruct);
        _whole = [.. EnbGadget.TextOf(packet->NpcSay.CStr()), 0];
        _said118.Wrap(packet->NpcSay.CStr(), _widthEC, 0);
        StopSpeech();
        Erase(ref _speech11C);
        Append(ref _speech11C, EnbGadget.TextOf(packet->NpcSoundFileName.CStr()));
        ShowPage(true);
    }

    /// <summary>0064CF90 and 0064CFF0 (decompile): what he has said since the last time, with its 0, and from then on nothing; null for nothing.</summary>
    public byte[]? TakeHisWords()
    {
        if (_his130.Length == 0) return null;
        byte[] words = EnbItemTexts(ref _his130).ToArray();
        Erase(ref _his130);
        if (_inStationAC) Spoken = words;
        return words;
    }

    /// <summary>0064D230(action) (RET 4; raw): 1 and 2 the skills on and off, 3 and 4 the trade, 5 what he sells (the talk is over with it when it was closed), 6 and 7 the last page is "Done", and below 0 the window closes. 0 is asserted
    /// (line 0x1D6), a number above 7 reported (line 500), and it closes.</summary>
    public void Do(int action)
    {
        switch (action)
        {
            case 0: EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x1D6); break;
            case 1 or 2: SkillE0?.SetEnabled(action == 1); break;
            case 3 or 4: TradeE4?.SetEnabled(action == 3); break;
            case 5: OpenVendor(!Open7C); break;
            case 6 or 7: SetMore(false); break;
            default:
                if (action >= 0)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B8BD10, File, 500);
                    action = Quit;
                }
                Ends158 = action;
                break;
        }
    }

    /// <summary>0064D360(text) (cdecl; decompile), in its place: a "/" and what follows it up to a space is for the one who speaks and is not shown; the full stop of "?." goes.</summary>
    private static void CleanLine(Span<byte> text)
    {
        int to = 0;
        bool shown = true;
        for (int i = 0; text[i] != 0; i++)
        {
            if (!shown && text[i] == ' ') shown = true;
            else if (text[i] == '/') shown = false;
            else if (shown) text[to++] = text[i];
            if (text[i] == '?' && text[i + 1] == '.') i++;
        }
        text[to] = 0;
    }

    /// <summary>vt+0x68 0064D400(id) (RET 4; raw): 6 and Escape the player goes, 7 the next page, 9 what he sells, 12 (the back of the window) nothing, else an answer by its number; one there is not is reported (lines 0x25C, 0x260), as is the button of the skills, which has the number
    /// 8 and does nothing in retail. All of them are used up.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId or EscapeId:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                _action154 = PlayerGoes;
                _tells150 = true;
                return true;
            case MoreId:
                if (MoreDC is not { } more || !more.IsEnabled()) return true;
                EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
                more.SetEnabled(false);
                ShowPage(false);
                return true;
            case TradeId:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                OpenVendor(false);
                return true;
            case BackId:
                return true;
        }
        if (--id < 0) EnbRetailReport.ReportFailIfTriggered(0x00B8BD54, File, 0x25C);
        else if (id >= ResponseCount) EnbRetailReport.ReportFailIfTriggered(0x00B8BD2C, File, 0x260);
        else
        {
            ref var answer = ref _responsesB0.First[id];
            _action154 = answer.Action;
            LetAnswersGo();
            EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
            _tells150 = true;
        }
        return true;
    }

    /// <summary>vt+0x60 0064D770 (decompile): what the player chose is sent; it closes when it has to; the speech is played, once; the whole answer under the mouse.</summary>
    public override void Step()
    {
        base.Step();
        if (_tells150)
        {
            _tells150 = false;
            Client40!.GetSClient()!.SendTalkAction((byte)_action154);
        }
        if (Ends158 < 0) Close();
        if (_speech11C.Length != 0 && _sound12C == null)
        {
            _sound12C = EnbSoundLibrary.PlayDialog(null, 1, EnbItemTexts(ref _speech11C));
            if (_sound12C == null) Erase(ref _speech11C);
        }
        ShowFullAnswer();
    }

    /// <summary>vt+0x64 0064DA40 (decompile), while it is closed: the window in its place is closed when the talk ends; when that one was closed by the player the talk goes on, or is over.</summary>
    public override void StepClosed()
    {
        if (Other160 is not { } other) return;
        if (Ends158 == 0)
        {
            if (other.Open7C) return;
            if (!_endsWithOther164)
            {
                Open();
                LetOther();
                return;
            }
            Ends158 = VendorGoes;
        }
        else other.Close();
        LetOther();
        Close();
    }

    /// <summary>0064DB20(from the first) (RET 4; raw): the next six lines; what he is saying goes on over them. (With a first page retail reports a speech that still plays, line 0x2C4, and stops it: <see cref="Show"/>, the only one that asks for it, has done so.) When there are no more the answers are shown; without any the player can go on with "more", which is told as the answer 0 when there was nothing on this page.</summary>
    private void ShowPage(bool first)
    {
        Changes++;
        if (first) NextLineF4 = 0;
        Erase(ref _his130);
        bool any = ShowLines();
        bool more = NextLineF4 < _said118.LineCount;
        bool answers = ShowAnswers(more);
        if (!answers && !more && !any)
        {
            _action154 = 0;
            _tells150 = true;
        }
        MoreDC?.SetEnabled(more || !answers);
        _reply114?.SetHidden(more || !answers);
    }

    // Next's own (EnbFontsAgain.cs): what he says, before it is cut.
    private EnbTextStyleManager? _styles;
    private byte[]? _whole;

    /// <summary>The window has another size: what he says is cut anew, and the page begins with the line that has its first word now; the answers are too. Nobody is told anything.</summary>
    void IEnbFontUser.FontsChosenAgain()
    {
        if (_linesF8[0] is not { } line) return;
        _said118.Font28 = line.Font;
        if (_whole is null || !Open7C && Other160 is null) return;
        int first = Math.Min(NextLineF4 - Pages, _said118.LineCount), letters = 0;
        for (int i = 0; i < first; i++) letters += LettersOf(i);
        fixed (byte* text = _whole) _said118.Wrap(text, _widthEC, 0);
        int now = 0;
        if (letters > 0)
            for (; now < _said118.LineCount; now++)
            {
                int its = LettersOf(now);
                if (its > letters) break;
                letters -= its;
            }

        Changes++;
        NextLineF4 = now;
        ShowLines(false);
        LetFullGo();
        if (!Open7C) return;
        bool more = NextLineF4 < _said118.LineCount, answers = ShowAnswers(more, false);
        MoreDC?.SetEnabled(more || !answers);
        _reply114?.SetHidden(more || !answers);
    }

    // Without the blanks, for those at the end of a line go.
    private int LettersOf(int line)
    {
        int count = 0;
        foreach (byte letter in EnbGadget.TextOf(_said118.Line(line))) if (letter > ' ') count++;
        return count;
    }

    /// <summary>0064DD50 (decompile): true when there was a line.</summary>
    private bool ShowLines(bool says = true)
    {
        bool any = false;
        Span<byte> text = stackalloc byte[0x400];
        foreach (var element in _linesF8)
        {
            byte* line = _said118.Line(NextLineF4++);
            if (line == null)
            {
                element?.SetTextWidgetText("\0"u8, 0);
                continue;
            }
            var full = EnbGadget.TextOf(line);
            text.Clear();
            full[..Math.Min(full.Length, text.Length - 1)].CopyTo(text);
            CleanLine(text);
            element?.SetTextWidgetText(text, 0);
            any = true;
            if (!says) continue;
            Append(ref _his130, full);
            Append(ref _his130, " "u8);
        }
        return any;
    }

    /// <summary>0064DF80(none) (RET 4; decompile, raw 0064DFE7): the answers, each cut to its line, with "..." when there is more of it. True when there are any. What was pressed before them and nobody has looked at yet is thrown away (0042EB20), so it is no answer.</summary>
    private bool ShowAnswers(bool none, bool areNew = true)
    {
        int count = none ? 0 : ResponseCount;
        if (areNew) EnbInputHandlers.Flush();        // 0064DFE7: what was pressed before is not for the new answers
        Span<byte> line = stackalloc byte[0x400];
        for (int i = 0; i < Answers; i++)
        {
            var element = Find("Answer"u8, i);
            _cut16C[i] = false;
            if (i >= count)
            {
                element.SetHidden(true);
                _answersC4[i]?.SetEnabled(false);
                continue;
            }
            var wrap = new EnbTextWrap { Font28 = element.Font };
            wrap.Wrap(_responsesB0.First[i].Text.CStr(), _answerWidthF0, 0);
            var first = EnbGadget.TextOf(wrap.Line(0));
            line.Clear();
            int length = Math.Min(first.Length, line.Length - 4);
            first[..length].CopyTo(line);
            if (_cut16C[i] = wrap.LineCount > 1) "..."u8.CopyTo(line[length..]);
            element.SetTextWidgetText(line, 0);
            element.SetHidden(false);
            _answersC4[i]?.SetEnabled(true);
            wrap.Destruct();
        }
        return count > 0;
    }

    /// <summary>0064E430(it ends the talk) (RET 4), and 0064E370 (decompile): what he sells in the place of the talk; made the first time.</summary>
    private void OpenVendor(bool ends)
    {
        if (Vendor15C is null)
        {
            Vendor15C = new EnbVendorWindow(Client40!.GetSClient());
            Vendor15C.Load();
        }
        if (!Open7C) Open();
        if (Other160 is not null) EnbRetailReport.ReportAssertionFailure(0x00B8BD88, File, 0x32C);
        Vendor15C.Count3C++;
        LetOther();
        Other160 = Vendor15C;
        _endsWithOther164 = ends;
        Close();
        Other160.SetView(View48, true);
    }

    /// <summary>0064E7A0 (raw at both ends, else decompile): the first answer the mouse is on, when it is cut, whole beside its button. Retail makes the name of its style with the entry behind the two
    /// models (00B8BBCC), which is 0, so that it is "FULL_ANSWER__(null)".</summary>
    private void ShowFullAnswer()
    {
        int on = -1;
        for (int i = 0; i < Answers; i++)
        {
            if (_answersC4[i] is not { } answer || !answer.IsEnabled()) break;
            if ((answer.Flags2C & 0xC) != 0xC) continue;
            on = i;
            break;
        }
        if (on == Shown174) return;
        LetFullGo();
        Shown174 = on;
        if (on < 0 || !_cut16C[on] || _full168 is not { } window || _answersC4[on]!.Object30 is not { } part) return;
        var wrap = new EnbTextWrap();
        for (int i = 0; i == 0 || i < wrap.LineCount; i++)
        {
            var element = new EnbInterfaceTextElementRenderObj("FULL_ANSWER__(null)\0"u8, null, default);
            if (i == 0)
            {
                wrap.Font28 = element.Font;
                wrap.Wrap(_responsesB0.First[on].Text.CStr(), _answerWidthF0, 0);
            }
            var text = EnbGadget.TextOf(wrap.Line(i));
            element.SetTextWidgetText(text.IsEmpty ? "\0"u8 : new ReadOnlySpan<byte>(wrap.Line(i), text.Length + 1), 0);
            var row = new EnbDynamicObject(element, 0x10);
            window.Add(row, i);
            row.ReleaseRef();
            element.ReleaseRef();
        }
        wrap.Destruct();
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            var at = part.GetBoundingBox().Center;
            var middle = new Vector2(at.X, at.Y);
            window.CentreOn(ref middle);
            window.AddToScene(Scene44);
        }
        finally { sort.Close(); }
    }

    /// <summary>0064EDC0(more) (RET 4; decompile): the button of the next page is "More" or "Done".</summary>
    private void SetMore(bool more)
    {
        SaysDone = !more;
        Changes++;
        if (MoreDC is not { } button)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8BDD4, File, 0x396);
            return;
        }
        if (button.Text34 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8BDCC, File, 0x398);
            return;
        }
        button.Text34.SetTextWidgetText(more ? "More\0"u8 : "Done\0"u8, 0);
        button.SetLocalizedTooltip("UI_TALKTREE\0"u8, more ? "MORE\0"u8 : "DONE\0"u8);
    }

    /// <summary>0064EED0 (decompile; 00742643): closed with the window in its place.</summary>
    public void CloseAll()
    {
        if (Other160 is { } other)
        {
            other.Close();
            LetOther();
            Close();
        }
        else if (Open7C) Close();
    }
}

/// <summary>The talk with somebody in space, with his picture (0x184 bytes, vtable 00AF8CA0; ui_talkt_space.cpp, 0064F310..0064F790). The sclient has one from its start on (+0x129C). Type: +0x184.</summary>
public sealed unsafe class EnbSpaceTalkWindow : EnbTalkWindow
{
    /// <summary>00B8BDFC: ui_talkt_space.cpp.</summary>
    private const uint File = 0x00B8BDFC;

    /// <summary>+0x180: his picture.</summary>
    public EnbAvatarPip? Picture180 { get; private set; }
    internal override EnbAvatarPip? Picture => Picture180;

    /// <summary>ConstructPresentationController129C 0064F310(sclient) (RET 4).</summary>
    public EnbSpaceTalkWindow(IEnbInterfaceClient client) : base(client, false, 0x184) { }

    /// <summary>vt+0 0064F360 -> 0064F390.</summary>
    protected override void Destruct()
    {
        Picture180?.Release();
        Picture180 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 0064F430: a second time: reported ("AvatarPIP" 00B8BDF0, line 0x66).</summary>
    public override void Load()
    {
        base.Load();
        if (Picture180 is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8BDF0, File, 0x66);
            return;
        }
        Picture180 = new EnbAvatarPip();
    }

    /// <summary>vt+0x5C 0064F4F0.</summary>
    public override void Close()
    {
        base.Close();
        Picture180?.Leave();
    }

    /// <summary>vt+0x90 0064F520(packet) (RET 4): when it opens, the picture on the part "PICTURE".</summary>
    public override void Show(EnbTalkTreePacket* packet)
    {
        if (!Open7C)
        {
            PutPicture();
        }
        base.Show(packet);
    }

    private void PutPicture()
    {
        var place = Mesh84.FindSubObject("PICTURE");
        Picture180?.Init(Client40!.GetSClient(), place, false);
        place?.ReleaseRef();
    }

    /// <summary>vt+0x60 0064F600.</summary>
    public override void Step()
    {
        base.Step();
        if (Open7C) StepPicture();
    }

    /// <summary>0064F630 (decompile): the person says it, and his name is the window's when he comes in.</summary>
    private void StepPicture()
    {
        if (Picture180 is not { } picture) return;
        // Next's own window shows the picture itself: the view would draw it behind that one, or beside it.
        if (EnbOwnInterface.Replaces(Key) != picture.IsAlone)
        {
            if (picture.IsAlone) PutPicture();
            else picture.InitAlone(Client40!.GetSClient()!, false);
        }
        if (!picture.Show(TakeHisWords(), 0, null)) return;
        byte* name = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        int length = EnbClientAvatarData.FullName(picture.Person2C!.AvatarData, name);
        name[length] = 0;
        SetName(new ReadOnlySpan<byte>(name, length + 1));
    }
}
