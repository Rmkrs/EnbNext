using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A call for help to a game master: its subject and what it is about (0xB4 bytes, vtable 00AF50D4, 44 slots, model HSI02A; ui_petition_entry.cpp 005D46E0..005D5720). It lies on the window that opened it (<see cref="EnbHelpPanel"/>),
/// which looks at <see cref="EnbChatPanelBase.Value98"/>: 1 back to it, 2 everything goes. What the player writes goes nowhere but into the packet 0x88. Type: +0xB4.</summary>
public abstract unsafe class EnbPetitionWindow : EnbChatPanelBase
{
    /// <summary>00B840AC: ui_petition_entry.cpp.</summary>
    private const uint File = 0x00B840AC;
    internal const int Exit = 1, Back = 2, Submit = 3, SubjectButton = 4, EditorId = 6, SliderId = 7, SubjectId = 8;

    protected readonly EnbSClient Sclient;
    /// <summary>+0xA0, +0xA4 and +0xA8: the slider, the subject and the text; its own, not the list's.</summary>
    internal EnbSliderGadget? SliderA0 { get; private set; }
    internal EnbTextGadget? SubjectA4 { get; private set; }
    internal EnbTextEditorGadget? EditorA8 { get; private set; }
    /// <summary>+0xAC: the question that stands in front of it, counted.</summary>
    internal EnbQuestionWindow? QuestionAC { get; private set; }
    /// <summary>+0xB0: what <see cref="EnbChatPanelBase.Value98"/> becomes when the player says yes to it.</summary>
    private int _leavesB0;
    private readonly EnbUiButtonGadget?[] _buttons = new EnbUiButtonGadget?[4]; // for the tests; retail keeps none
    internal EnbUiButtonGadget? Button(int id) => _buttons[id - Exit];

    /// <summary>005D46E0(client) (RET 4).</summary>
    protected EnbPetitionWindow(EnbSClient sclient, uint size) : base(sclient, size) => Sclient = sclient;

    /// <summary>vt+0 005D47A0. Not as in retail: a question that still stands there leaves the view with it; retail only gives its own count back, so the view keeps a question whose answer nobody takes.</summary>
    protected override void Destruct()
    {
        EnbGadget.Destroy(SubjectA4);
        SubjectA4 = null;
        EnbGadget.Destroy(EditorA8);
        EditorA8 = null;
        EnbGadget.Destroy(SliderA0);
        SliderA0 = null;
        QuestionAC?.SetView(null, false);
        QuestionAC?.Release();
        QuestionAC = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 005D4890 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("hsi02a\0"u8, "fa_hsi02a.ini\0"u8)) return; // 00B84010, 00B84018
        for (int id = Exit; id <= SubjectButton; id++)
        {
            // 00B83EC8, and the texts 00B83ED8. Retail reads them from 00B83EDC, one further, so that each button lights the text of the next one and "Submit" none; repaired: each lights its own.
            var button = _buttons[id - Exit] = AddButton(id switch { Exit => "EXIT_BUTTON", Back => "BACK", Submit => "SUBMIT", _ => "Entry_Field00" }, id,
                id switch { Exit => "EXIT_BUTTON_hsi02a\0"u8, Back => "BACK_hsi02a\0"u8, Submit => "SUBMIT_hsi02a\0"u8, _ => default });
            button?.SetLocalizedTooltip("UI_PETITION_ENTRY\0"u8, id switch { Exit => "EXIT_BUTTON\0"u8, Back => "BACK\0"u8, Submit => "SUBMIT\0"u8, _ => "Entry_Field00\0"u8 }); // 00B83FF8
        }
        AddBack(true, default);
        SliderA0 = new EnbSliderGadget(false);
        SliderA0.Attach(Model84, false, 0);
        SliderA0.SetRange(0f, 0f, true);
        var area = Model84!.GetSubObjectByName("message"); // 00B71310
        fixed (byte* style = "UI_PETITION_STUCK_EDIT_FONT\0"u8)                                                     // 00B83F7C
        fixed (byte* text = "Click here and enter description of problem, then press Submit to send...\0"u8) // 00B83FA0
            EditorA8 = new EnbTextEditorGadget(this, area, style, SliderA0, 0x400, text);
        EditorA8.SetLocalizedTooltip("UI_PETITION_ENTRY\0"u8, "DETAILS\0"u8); // 00B81038
        EditorA8.Client_B8 = Client40!.GetSClient();
        SubjectA4 = MakeLine("Entry_Field00", "SUBJECT_EDIT_hsi02a\0"u8, EnbTextGadget.FromTheLeft, "Enter Subject Here\0"u8, 0.95f); // 00B80FCC, 00B83F64, 00B08CB0, 00B83F4C
        Gadgets64.Add(SliderA0, SliderId, View48, true, true);
        Gadgets64.Add(EditorA8, EditorId, View48, true, true);
        Gadgets64.Add(SubjectA4, SubjectId, View48, true, true);
        area?.ReleaseRef();
    }

    private EnbTextGadget MakeLine(string part, ReadOnlySpan<byte> style, uint flags, ReadOnlySpan<byte> prompt, float width) => MakeLine(this, Model84!, part, style, flags, prompt, width);

    /// <summary>In 005D4890 and 005D6BC0: a line of 0xFA letters; what stands in it goes with the first letter that is typed.</summary>
    internal static EnbTextGadget MakeLine(EnbInterfaceWindow window, EnbRenderObjClass model, string part, ReadOnlySpan<byte> style, uint flags, ReadOnlySpan<byte> prompt, float width)
    {
        var place = model.GetSubObjectByName(part);
        var line = new EnbTextGadget(window, 0xFA, style, place, flags, null);
        fixed (byte* text = prompt) line.SetText(text, false);
        line.Typed3B = false;
        line.Width58 = width;
        line.Changed38 = true;
        place?.ReleaseRef();
        return line;
    }

    /// <summary>vt+0x58 005D4C20.</summary>
    public override void Open() => OpenPetition();

    /// <summary>005D4C20.</summary>
    protected void OpenPetition()
    {
        _leavesB0 = 0;
        OpenPanel();
    }

    /// <summary>vt+0x60 005D4C60 (raw): Tab goes from the subject to the text; and what the player says to the question. No subject: reported (00B84098, line 0x9C).</summary>
    public override void Step() => StepPetition();

    /// <summary>005D4C60.</summary>
    protected void StepPetition()
    {
        if (SubjectA4 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B84098, File, 0x9C);
            return;
        }
        EditorA8!.LayoutSlider();
        SubjectA4.Update();
        if (SubjectA4.Tab39)
        {
            SubjectA4.Tab39 = false;
            EditorA8.Activate();
        }
        if (QuestionAC is null) return;
        int answer = QuestionAC.TakeAnswer("PETITION_ENTRY_CANCEL\0"u8); // 00B8407C
        if (answer == 1)
        {
            Sclient.AddChatMessage(0x13, "Petition canceled."u8, false); // 00B84044
            Close();
            Value98 = _leavesB0;
        }
        else if (answer != 0)
        {
            _leavesB0 = 0;
            if (answer != 2) EnbRetailReport.ReportAssertionFailure(0x00B8405C, File, 0xBB);
        }
        else if (QuestionAC.TakeAnswer("PETITION_ENTRY_NO_DATA\0"u8) != 1) return; // 00B84028
        EndQuestion();
    }

    /// <summary>vt+0x64 005D4DC0: nothing.</summary>
    public override void StepClosed() { }

    /// <summary>vt+0x68 005D4DE0(id) (RET 4; raw). Nothing works while a question stands there.</summary>
    public override bool OnAction(int id)
    {
        if (QuestionAC is not null) return true;
        switch (id)
        {
            case Exit:
                EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
                AskToLeave();
                return true;
            case Back:
                if (IsComplete(false) && Ask("PETITION_ENTRY_CANCEL\0"u8))
                {
                    _leavesB0 = 1;
                    return true;
                }
                Close();
                Value98 = 1;
                return true;
            case Submit:
                EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2);
                if (IsComplete(true) && Send())
                {
                    Close();
                    Value98 = 2;
                }
                return true;
            case SubjectButton:
                SubjectA4!.SetActive(true);
                return true;
            case EditorId:
                if (SubjectA4!.Active3C) SubjectA4.SetActive(false);
                return true;
            case SliderId:
                EditorA8!.FollowSlider();
                return false;
            default: return false;
        }
    }

    /// <summary>vt+0x94 005D4F60 (raw): what is written is not thrown away without a question.</summary>
    public override void AskToLeave()
    {
        if (IsComplete(false))
        {
            if (Ask("PETITION_ENTRY_CANCEL\0"u8)) _leavesB0 = 2;
        }
        else if (QuestionAC is null)
        {
            Close();
            Value98 = 2;
        }
    }

    /// <summary>vt+0xA0 005D4750: it is sent; true: it can go.</summary>
    protected virtual bool Send() => true;

    /// <summary>vt+0xA4 005D53E0(name) (RET 4; raw), and 005D6840, which calls it: a question of dialogbox.ini in front of it; the text can not be written in and the subject is left. One is there already: false.</summary>
    protected bool Ask(ReadOnlySpan<byte> name)
    {
        if (QuestionAC is not null) return false;
        var layer = new EnbRenderLayer();
        layer.SetScene(View48!.GetScene());
        layer.SetCamera(View48.GetUiCamera());
        QuestionAC = new EnbQuestionWindow(View48, in layer);
        QuestionAC.Load();
        View48.Attach(QuestionAC);
        QuestionAC.Ask(name, false, default, 0, false, false);
        EditorA8!.SetEnabled(false);
        SubjectA4!.SetActive(false);
        layer.Release();
        return true;
    }

    /// <summary>vt+0xA8 005D55E0 (raw): the question goes; none: reported (00B840E8, line 0x14C).</summary>
    protected void EndQuestion()
    {
        if (QuestionAC is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B840E8, File, 0x14C);
            return;
        }
        QuestionAC.SetView(null, false);
        QuestionAC.Release();
        QuestionAC = null;
        EditorA8!.SetEnabled(true);
    }

    /// <summary>vt+0xAC 005D4FD0(says so) (RET 4): subject and text were written, with four letters at least in each. Else, when it is to say so, a question that says what is missing.</summary>
    protected virtual bool IsComplete(bool says) => IsWritten(says);

    /// <summary>005D4FD0.</summary>
    protected bool IsWritten(bool says)
    {
        if (!EditorA8!.Untouched60 && SubjectA4!.Typed3B)
        {
            EditorA8.GetText(out var text);
            bool written = HasLetters(text.CStr(), 3);
            text.Destruct();
            if (written)
            {
                byte* subject = SubjectA4.CopyText();
                written = HasLetters(subject, 3);
                EnbRetailHeap.FreeMemory(subject);
                if (written) return true;
            }
        }
        if (says) Ask("PETITION_ENTRY_NO_DATA\0"u8);
        return false;
    }

    /// <summary>005D5670(text, count) (cdecl), in line in 005D4FD0: it has more letters than that. A blank is none, and none above 0x7F is one: the signed characters of the client.</summary>
    protected static bool HasLetters(byte* text, int count)
    {
        for (int letters = 0; *text != 0; text++)
            if ((sbyte)*text > ' ' && ++letters > count) return true;
        return false;
    }

    /// <summary>005D5200(subject, text) (RET 8), and the packet 0x88 of 005D6550 and 005D7420.</summary>
    protected void SendPetition(int kind, byte* players)
    {
        byte* subject = SubjectA4!.CopyText();
        EditorA8!.GetText(out var text);
        Client40!.SendPetition(kind, subject, text.CStr(), players);
        text.Destruct();
        EnbRetailHeap.FreeMemory(subject);
    }
}

/// <summary>A question about the game (1) or a player who is stuck (2) (0xB8 bytes, vtable 00AF55F4; ui_petition_stuck.cpp 005D7370..005D7610). Type: +0xB8.</summary>
public sealed unsafe class EnbStuckPetitionWindow : EnbPetitionWindow
{
    /// <summary>00B843D0: ui_petition_stuck.cpp.</summary>
    private const uint File = 0x00B843D0;
    /// <summary>+0xB4.</summary>
    private readonly int _kindB4;

    /// <summary>005D7370(client, kind) (RET 8).</summary>
    public EnbStuckPetitionWindow(EnbSClient sclient, int kind) : base(sclient, 0xB8) => _kindB4 = kind;

    /// <summary>vt+0xA0 005D7420 (raw). No client: reported (00B7DB1C, line 0x2E), and it stays.</summary>
    protected override bool Send()
    {
        if (Client40 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7DB1C, File, 0x2E);
            return false;
        }
        SendPetition(_kindB4, null);
        return true;
    }
}

/// <summary>A complaint about other players, 3 to 7 (0xBC bytes, vtable 00AF53A8; ui_petition_player_entry.cpp 005D6080..005D7330): their names stand in a window of their own above it, on which it hangs. Not called: 005D6469, 005D64A9.
/// Type: +0xBC.</summary>
public sealed unsafe class EnbPlayerPetitionWindow : EnbPetitionWindow
{
    /// <summary>00B84284: ui_petition_player_entry.cpp.</summary>
    internal const uint File = 0x00B84284;
    /// <summary>+0xB4: the line for the names, counted.</summary>
    internal EnbPetitionNamesWindow? NamesB4 { get; private set; }
    /// <summary>+0xB8.</summary>
    private readonly int _kindB8;

    /// <summary>005D6080(client, kind) (RET 8).</summary>
    public EnbPlayerPetitionWindow(EnbSClient sclient, int kind) : base(sclient, 0xBC) => _kindB8 = kind;

    /// <summary>vt+0 005D60D0 -&gt; 005D6100.</summary>
    protected override void Destruct()
    {
        NamesB4?.Release();
        NamesB4 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 005D61E0: Tab goes from the names to the subject.</summary>
    public override void Load()
    {
        base.Load();
        NamesB4?.Release();
        NamesB4 = null;
        NamesB4 = new EnbPetitionNamesWindow(Sclient);
        NamesB4.JoinWindow(this);
        NamesB4.Load();
        NamesB4.LineA0!.Next40 = SubjectA4;
        View48?.Attach(NamesB4);
    }

    /// <summary>vt+0x88 005D6370(object, bone) (RET 8): the names hang on it, and this on the names.</summary>
    public override void AttachTo(EnbRenderObjClass? robj, string bone)
    {
        NamesB4!.AttachTo(robj, bone);
        base.AttachTo(NamesB4.Model84, "TRANS_BONE"); // 00B83E20
    }

    /// <summary>vt+0x8C 005D63C0(object) (RET 4).</summary>
    public override void DetachFrom(EnbRenderObjClass? robj)
    {
        NamesB4!.DetachFrom(robj);
        base.DetachFrom(NamesB4.Model84);
    }

    /// <summary>vt+0x7C 005D6400(view, open) (RET 8; raw).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        NamesB4!.SetView(view, false);
        SetViewBase(view, open);
    }

    /// <summary>vt+0x58 005D6440.</summary>
    public override void Open()
    {
        if (Open7C) return;
        OpenPetition();
        if (Open7C) NamesB4!.Open();
    }

    /// <summary>vt+0x5C 005D6480.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        CloseBase();
        if (!Open7C) NamesB4!.Close();
    }

    /// <summary>vt+0x60 005D64C0: and what the player says to the question for a name; anything but the one answer it has is asserted (00B84264, line 0xB5).</summary>
    public override void Step()
    {
        if (QuestionAC?.TakeAnswer("PETITION_PLAYER_ENTRY_NO_DATA\0"u8) is { } answer and not 0) // 00B842C8
        {
            if (answer != 1) EnbRetailReport.ReportAssertionFailure(0x00B84264, File, 0xB5);
            EndQuestion();
        }
        StepPetition();
    }

    // In 005D6550 and 005D6890: the names, when they were typed and have three letters; the caller frees it.
    private byte* CopyNames()
    {
        var line = NamesB4!.LineA0!;
        if (!line.Typed3B) return null;
        byte* names = line.CopyText();
        if (HasLetters(names, 2)) return names;
        EnbRetailHeap.FreeMemory(names);
        return null;
    }

    /// <summary>vt+0xAC 005D6890(says so) (RET 4).</summary>
    protected override bool IsComplete(bool says)
    {
        byte* names = CopyNames();
        if (names != null)
        {
            EnbRetailHeap.FreeMemory(names);
            return IsWritten(says);
        }
        if (says) Ask("PETITION_PLAYER_ENTRY_NO_DATA\0"u8);
        return false;
    }

    /// <summary>vt+0xA0 005D6550 (raw). No client: reported (00B7DB1C, line 200), and it stays.</summary>
    protected override bool Send()
    {
        if (Client40 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7DB1C, File, 200);
            return false;
        }
        byte* names = CopyNames();
        if (names == null)
        {
            Ask("PETITION_PLAYER_ENTRY_NO_DATA\0"u8);
            return false;
        }
        SendPetition(_kindB8, names);
        EnbRetailHeap.FreeMemory(names);
        return true;
    }
}

/// <summary>Whom a complaint is about (0xA4 bytes, vtable 00AF5494, model HSI03A; 005D6B20..005D7290, made in line in 005D61E0): a line to type into, and a button for the player who is the target. Not called: 005D6AA0, 005D7150,
/// 005D72C0. Type: +0xA4.</summary>
public sealed unsafe class EnbPetitionNamesWindow : EnbChatPanelBase
{
    internal const int Import = 1, Field = 2, LineId = 8;

    private readonly EnbSClient _sclient;
    /// <summary>+0xA0: its own, not the list's.</summary>
    internal EnbTextGadget? LineA0 { get; private set; }
    internal EnbUiButtonGadget? ImportButton { get; private set; } // for the tests; retail keeps none

    public EnbPetitionNamesWindow(EnbSClient sclient) : base(sclient, 0xA4) => _sclient = sclient;

    /// <summary>vt+0 005D6AF0 -&gt; 005D6B20.</summary>
    protected override void Destruct()
    {
        EnbGadget.Destroy(LineA0);
        LineA0 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 005D6BC0 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("hsi03a\0"u8, "fa_hsi03a.ini\0"u8)) return; // 00B8437C, 00B84384
        ImportButton = AddButton("exit_Import", Import, default);  // 00B8436C
        ImportButton?.SetLocalizedTooltip("UI_PETITION_PLAYER_ENTRY\0"u8, "IMPORT\0"u8);                                           // 00B84344, 00B84364
        AddButton("Entry_Field01", Field, default)?.SetLocalizedTooltip("UI_PETITION_PLAYER_ENTRY\0"u8, "EDIT\0"u8); // 00B84334, 00B8432C
        AddBack(true, default);
        LineA0 = EnbPetitionWindow.MakeLine(this, Model84!, "Entry_Field01", "PLAYER_NAME_hsi03a\0"u8, EnbTextGadget.FromTheLeft | 8, "Enter name or click Import Name\0"u8, 0.9f); // 00B84314, 00B08CB0 | 00B08C9C, 00B842EC
        Gadgets64.Add(LineA0, LineId, View48, true, true);
    }

    /// <summary>vt+0x60 005D6DC0 (raw): while it is typed into it is written as a name is, 16 letters at most (004BE9D0). No line: reported (00B84394, line 0x12A).</summary>
    public override void Step()
    {
        if (LineA0 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B84394, EnbPlayerPetitionWindow.File, 0x12A);
            return;
        }
        if (LineA0.Active3C)
        {
            byte* typed = LineA0.CopyText();
            byte* name = stackalloc byte[0x11];
            EnbShardInterface.Normalize(EnbGadget.TextOf(typed), new Span<byte>(name, 0x11));
            LineA0.SetText(name, false);
            EnbRetailHeap.FreeMemory(typed);
        }
        LineA0.Update();
    }

    /// <summary>vt+0x64 005156B0.</summary>
    public override void StepClosed() { }

    /// <summary>vt+0x68 005D6EE0(id) (RET 4; raw): the target's name behind what was typed, after "; "; a target that is no player, or none, is told. No line: reported (line 0x133).</summary>
    public override bool OnAction(int id)
    {
        if (LineA0 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B84394, EnbPlayerPetitionWindow.File, 0x133);
            return false;
        }
        if (id == Field)
        {
            LineA0.SetActive(true);
            return true;
        }
        if (id != Import) return false;
        if (((IEnbInterfaceClient)_sclient).GetCurrentTarget00744FE0() is not { } target || !target.IsActivePlayerType())
        {
            _sclient.AddChatMessage(0x13, "Player target must be selected!"u8, false);  // 00B843A4
            EnbRslSoundSystem.LoadAudioResource("failure_1.wav"u8, 2);                          // 00B79A3C
            return true;
        }
        EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2); // 00B7A2D8
        EnbHeapString name = default;
        name.Construct();
        target.GetPlainName(ref name); // its "Owner", else its "Name", else "Unknown" 00B74C2C
        bool typed = LineA0.Typed3B;
        if (typed) fixed (byte* between = "; \0"u8) LineA0.SetText(between, true); // 00B843CC
        LineA0.SetText(name.CStr(), typed);
        LineA0.Typed3B = true;
        name.Destruct();
        return true;
    }
}
