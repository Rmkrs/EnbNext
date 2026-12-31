using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Somebody who asks the player one question, with his picture (0x1B4 bytes, vtable 00AEF844; ui_avatar_dialog.cpp, 00551FB0..00553A60; Open, Step, the answer, the person and the text ): what can be done for a ship that is out of order.
/// Six lines of text and up to five answers; to the answer the player gives there is a last word, and when that has been said the window closes. The model is TLI01A, that of the talk without its pages. The cockpit has one (+0xE0) and asks for the
/// answer when it is closed. Type: base +0xAC, +0x1B4.</summary>
public sealed unsafe class EnbAvatarDialog : EnbMeshWindow, IEnbRescueDialog
{
    /// <summary>00B7AEBC: ui_avatar_dialog.cpp.</summary>
    private const uint File = 0x00B7AEBC, NoFont = 0x00B76DB0;

    public const int Lines = 6, Answers = 5;
    private const int Parts = 9, More = 0, Exit = 3, FirstAnswer = 4;
    /// <summary>00AEF8F0: so much of the width of a line is used.</summary>
    private const float Used = 0.95f;

    /// <summary>00B7AD2C: the parts of the buttons, whose ids count from 1; 00B7AD54: their texts.</summary>
    private static readonly string[] s_parts = ["MORE", "SKILL", "TRADE", "EXIT", "ANSWER00", "ANSWER01", "ANSWER02", "ANSWER03", "ANSWER04"];
    private static readonly byte[]?[] s_texts = [.. "More,Skill,Trade,,WRAP_Answer00,WRAP_Answer01,WRAP_Answer02,WRAP_Answer03,WRAP_Answer04".Split(',')
        .Select(static s => s.Length == 0 ? null : System.Text.Encoding.ASCII.GetBytes(s + "_TLI01A_AV\0"))];

    private static ReadOnlySpan<byte> LayoutFile => "fc_TLI01A.ini\0"u8;
    private static ReadOnlySpan<byte> Reply => "Reply_TLI01A_AV\0"u8;

    /// <summary>+0xB0: the buttons.</summary>
    private readonly EnbUiButtonGadget[] _buttonsB0 = new EnbUiButtonGadget[Parts];
    /// <summary>+0xD4: his picture.</summary>
    public EnbAvatarPip? PictureD4 { get; private set; }
    /// <summary>+0xD8: open (2 in retail; 0 closed).</summary>
    private bool _openD8;
    /// <summary>+0xDC: the answer the player gave, -1 none.</summary>
    private int _answerDC = -1;
    /// <summary>+0xE0: the last word is being said.</summary>
    private bool _lastWordE0;
    /// <summary>+0xE4: who speaks, counted.</summary>
    public EnbClientAvatarObject? PersonE4 { get; private set; }
    /// <summary>+0xE8: what he says in lines; made when it is loaded.</summary>
    private readonly EnbTextWrap _wrapE8 = new();
    /// <summary>+0xEC: what he says.</summary>
    private EnbHeapString _textEC;
    /// <summary>+0xFC: the answers; +0x14C: the last word to each.</summary>
    private readonly EnbHeapString[] _answersFC = new EnbHeapString[Answers], _words14C = new EnbHeapString[Answers];
    /// <summary>+0x19C: the lines, counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _lines19C = new EnbInterfaceTextElementRenderObj?[Lines];

    // ---- for Next's own window over it: no field of retail's ----

    internal const int ExitId = Exit + 1, FirstAnswerId = FirstAnswer + 1;
    /// <summary>Another number whenever something else is said.</summary>
    internal int Changes { get; private set; }
    internal EnbTextWrap SaidE8 => _wrapE8;
    internal ReadOnlySpan<byte> AnswerText(int place) => EnbGadget.TextOf(_answersFC[place].CStr());

    /// <summary>Who speaks.</summary>
    internal string NameNow
    {
        get
        {
            if (PersonE4 is not { } person) return "";
            byte* text = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
            return System.Text.Encoding.Latin1.GetString(text, EnbClientAvatarData.FullName(person.AvatarData, text)).Trim();
        }
    }

    public EnbUiButtonGadget GetButton(int place) => _buttonsB0[place];
    /// <summary>00553A40.</summary>
    public int GetAnswer() => _answerDC;
    bool IEnbRescueDialog.IsOpen => Open7C;

    /// <summary>00551FB0(sclient) (RET 4): its layout "fc_TLI01A.ini" and the texts of the model.</summary>
    public EnbAvatarDialog(IEnbInterfaceClient client) : base(new EnbBridgeInterfaceMesh("TLI01A", 1), client, 0x1B4)
    {
        _textEC.Construct();
        for (int i = 0; i < Answers; i++)
        {
            _answersFC[i].Construct();
            _words14C[i].Construct();
        }
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
    }

    /// <summary>vt+0 005522B0 -> 00552310: while it is open asserted ("State == UI_CLOSED" 00B79954, line 0x55).</summary>
    protected override void Destruct()
    {
        if (_openD8) EnbRetailReport.ReportAssertionFailure(0x00B79954, File, 0x55);
        PictureD4?.Release();
        PictureD4 = null;
        _wrapE8.Destruct();
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        for (int i = 0; i < Lines; i++)
        {
            _lines19C[i]?.ReleaseRef();
            _lines19C[i] = null;
        }
        for (int i = 0; i < Answers; i++)
        {
            _words14C[i].Destruct();
            _answersFC[i].Destruct();
        }
        _textEC.Destruct();
        PersonE4?.ReleaseRef();
        PersonE4 = null;
        base.Destruct();
    }

    private EnbInterfaceTextElementRenderObj Find(ReadOnlySpan<byte> name) => EnbAttachedTexts.Instance!.Get(name, Mesh84.Model1C);

    /// <summary>vt+0x54 005524F0 (raw to 005526FC): the buttons with their texts, a layer before them; "MORE", "SKILL" and "TRADE" are off and not seen. The six lines "Talk00" to "Talk05", the back and the picture. Without its model nothing,
    /// where retail reads through a null.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        for (int i = 0; i < Parts; i++)
        {
            var part = model.GetSubObjectByName(s_parts[i]);
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = _buttonsB0[i] = new EnbUiButtonGadget(part, in Layer88, 0x55, 3);
            Gadgets64.Add(button, i + 1, View48);
            AddMeshGadget(button);
            if (s_texts[i] is { } name)
            {
                var text = Find(name);
                text.SetStaticSortLevel((part?.GetStaticSortLevel() ?? 0) - 1);
                button.SetTextElement(text);
            }
            if (i < Exit)
            {
                button.SetEnabled(false);
                button.SetHidden(true);
            }
            part?.ReleaseRef();
        }
        Span<byte> line = stackalloc byte[0x20];
        for (int i = 0; i < Lines; i++)
        {
            line.Clear();
            "Talk00_TLI01A_AV"u8.CopyTo(line);
            line[5] += (byte)i;
            _lines19C[i] = Find(line);
            _lines19C[i]!.AddRef();
        }
        _wrapE8.Font28 = _lines19C[0]!.Font;
        Gadgets64.Add(new EnbWindowBackGadget(model), 0xB, View48);
        PictureD4 = new EnbAvatarPip();
    }

    /// <summary>In 00584690, in its order: who speaks, what he says, the three answers and the three last words; then it opens.</summary>
    public void Show(EnbIncapacitanceDetailsPacket* packet)
    {
        if (packet == null) return;
        SetPerson(EnbClientAvatarData.From(&packet->Avatar));
        SetText(ref packet->Text128);
        SetTexts(_answersFC, ref packet->Text138, ref packet->Text148, ref packet->Text158);
        SetTexts(_words14C, ref packet->Text168, ref packet->Text178, ref packet->Text188);
        Open();
    }

    /// <summary>00552FC0(looks) (RET 4; raw): a person of his own, and his name. Without the text of the name or of "Reply" reported ("!font", lines 0x136 and 0x13F): both are always there.</summary>
    private void SetPerson(EnbClientAvatarData looks)
    {
        var person = new EnbClientAvatarObject(looks, 1, 0, (Client40!.GetSClient() as IEnbBridgeClient)?.EnvironmentMap1338);
        PersonE4?.ReleaseRef();
        PersonE4 = person;
        int before = (_buttonsB0[Exit].Object30?.GetStaticSortLevel() ?? 0) - 1;
        var name = Find("NAME_TLI01A_AV\0"u8);
        byte* text = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        int length = EnbClientAvatarData.FullName(person.AvatarData, text);
        name.SetStaticSortLevel(before);
        name.SetTextWidgetText(new ReadOnlySpan<byte>(text, length + 1), 0);
        Find(Reply).SetStaticSortLevel(before);
    }

    /// <summary>00553370(text) (RET 0x10; raw): what he says, in the lines of the part "TALK00"; without that part the lines stay.</summary>
    private void SetText(ref readonly EnbHeapString text)
    {
        Changes++;
        _textEC.Assign(in text);
        if (Mesh84.FindSubObject("TALK00") is { } part)
        {
            float half = part.GetBoundingBox().Extent.X;
            _wrapE8.Wrap(_textEC.CStr(), (float)((half + half) * Used), 0);
            part.ReleaseRef();
        }
        for (int i = 0; i < Lines; i++)
        {
            byte* line = _wrapE8.Line(i);
            _lines19C[i]?.SetTextWidgetText(line == null ? "\0"u8 : WithEnd(line), 0);
        }
    }

    private static ReadOnlySpan<byte> WithEnd(byte* text) => new(text, EnbGadget.TextOf(text).Length + 1);

    /// <summary>00553500(answers) and 005537A0(last words) (RET 0x10): the others are empty. (Both report more than <see cref="Answers"/>, lines 0x160 and 0x173; there are three.)</summary>
    private static void SetTexts(EnbHeapString[] to, ref readonly EnbHeapString first, ref readonly EnbHeapString second, ref readonly EnbHeapString third)
    {
        to[0].Assign(in first);
        to[1].Assign(in second);
        to[2].Assign(in third);
        for (int i = 3; i < to.Length; i++)
        {
            to[i].Destruct();
            to[i].Construct();
        }
    }

    /// <summary>vt+0x58 00552980 (raw), on its own layer: the answers there are, "Reply", the picture on the part "PICTURE", which begins to speak.</summary>
    public override void Open()
    {
        if (_openD8) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _openD8 = true;
            Changes++;
            for (int i = 0; i < Answers; i++)
            {
                ref var answer = ref _answersFC[i];
                bool any = answer.Length != 0;
                ShowAnswer(i, any ? WithEnd(answer.CStr()) : "\0"u8, any);
            }
            Find(Reply).SetHidden(false);
            PutPicture();
            PictureD4?.Show(Words(), 0, PersonE4);
            _lastWordE0 = false;
            _answerDC = -1;
            EnbBridgeInterfaceMesh.PlaySound("message_1.wav"u8);
            _buttonsB0[More].SetEnabled(false);
            _buttonsB0[More].SetHidden(true);
            OpenMesh();
        }
        finally { sort.Close(); }
    }

    private void PutPicture()
    {
        var place = Mesh84.FindSubObject("PICTURE");
        PictureD4?.Init(Client40!.GetSClient(), place, false);
        place?.ReleaseRef();
    }

    private byte[] Words() => WithEnd(_textEC.CStr()).ToArray();

    private void ShowAnswer(int place, ReadOnlySpan<byte> text, bool on)
    {
        var button = _buttonsB0[FirstAnswer + place];
        button.Text34?.SetTextWidgetText(text, 0);
        button.SetEnabled(on);
        button.Object30?.SetHidden(!on);
    }

    /// <summary>vt+0x5C 00552C20.</summary>
    public override void Close()
    {
        if (!_openD8) return;
        _openD8 = false;
        CloseMesh();
        PictureD4?.Leave();
    }

    /// <summary>vt+0x60 00552C60: he speaks and moves; it closes when the last word has been said (his +0x220).</summary>
    public override void Step()
    {
        // Next's own window shows the picture itself: the view would draw it behind that one, or beside it.
        if (Open7C && PictureD4 is { } picture && EnbOwnInterface.Replaces(Key) != picture.IsAlone)
        {
            if (picture.IsAlone) PutPicture();
            else picture.InitAlone(Client40!.GetSClient()!, false);
        }
        PictureD4?.Show(null, 0, PersonE4);
        if (_lastWordE0 && PictureD4?.Person2C is not { F220: 0 }) Close();
        base.Step();
    }

    /// <summary>vt+0x68 00552CD0(id) (RET 4): 1 ("MORE", after the last word) and 4 ("EXIT") close it, 5 to 9 are the answers; the others are not its own.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case More + 1 or Exit + 1:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                Close();
                return true;
            case >= FirstAnswer + 1 and <= Parts:
                EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
                Answer(id - (FirstAnswer + 1));
                return true;
            default:
                return false;
        }
    }

    /// <summary>00552D90(answer) (RET 4; raw): no answer is there any more; the last word to it, and "MORE" to close it before he has said it; without a last word it closes at once.</summary>
    private void Answer(int answer)
    {
        _answerDC = answer;
        Changes++;
        for (int i = 0; i < Answers; i++) ShowAnswer(i, "\0"u8, false);
        Find(Reply).SetHidden(true);
        ref var word = ref _words14C[answer];
        if (word.Length == 0)
        {
            Close();
            return;
        }
        SetText(ref word);
        PictureD4?.Show(Words(), 0, PersonE4);
        _lastWordE0 = true;
        _buttonsB0[More].SetEnabled(true);
        _buttonsB0[More].SetHidden(false);
    }
}
