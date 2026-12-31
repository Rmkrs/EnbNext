using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The question that stands in front of a view (+0x34; 0x1F8 bytes, vtable 00AF1180; 005875C0..00589D30): what it says and its answers come from a section of dialogbox.ini, the lines of what it
/// says from who asks when he gives a text. The answer (1 is the first one) waits until who asked takes it, and he closes it. One more question while it is open waits for its turn. Its look:
/// DIALOG_BOX_WINDOW, DIALOG_BOX_INFO and DIALOG_BOX_OPTION of dynawin.ini. <para>A name of more than 31 letters and more than 5 answers write past their room in retail; here they are cut.</para> Type:
/// base +0x84, +0x1F8.</summary>
public sealed unsafe class EnbQuestionWindow : EnbInterfaceWindow, IEnbViewQuestion, IEnbQuestion, Packets.IEnbServerQuestion, IEnbFontUser
{
    private const int MostAnswers = 5, NameSize = 0x20;
    internal const int MostLines = 0x10;
    /// <summary>The number of its page in the browser.</summary>
    internal const int Page = 7;

    /// <summary>A question that waits (0x10 bytes on the retail heap, its texts too).</summary>
    private struct Waiting
    {
        public byte* Name00, Text04;
        public bool AtMouse08, Closes09;
        public int Width0C;
    }

    /// <summary>+0x84: it has an answer, so it can be opened.</summary>
    private bool _hasAnswers84;
    /// <summary>+0x85: it opens where the mouse is, not in the middle.</summary>
    private bool _atMouse85;
    /// <summary>+0x86: an answer only closes it.</summary>
    private bool _closes86;
    /// <summary>+0x88: the scene and the camera of the interface.</summary>
    private EnbRenderLayer _layer88 = new();
    /// <summary>+0xAC: how many answers there are.</summary>
    public int AnswerCountAC { get; private set; }
    /// <summary>+0xB0: the one that was chosen, from 1 on; 0 none yet.</summary>
    private int _answerB0;
    /// <summary>+0xB4: the whole window, counted.</summary>
    private EnbDynamicWindow? _windowB4;
    /// <summary>+0xB8: what it says, in its first row, counted.</summary>
    private EnbDynamicWindow? _infoB8;
    /// <summary>+0xBC: the gadget behind the answers.</summary>
    private EnbDynamicObjectGadget? _backBC;
    /// <summary>+0xC0: the lines, counted.</summary>
    private readonly EnbDynamicObject?[] _linesC0 = new EnbDynamicObject?[MostLines];
    /// <summary>+0x100: the frame of each answer, counted; +0x114: its text, counted; +0x128: its gadget.</summary>
    private readonly EnbDynamicWindow?[] _frames100 = new EnbDynamicWindow?[MostAnswers];
    private readonly EnbDynamicObject?[] _texts114 = new EnbDynamicObject?[MostAnswers];
    private readonly EnbDynamicObjectGadget?[] _gadgets128 = new EnbDynamicObjectGadget?[MostAnswers];
    /// <summary>+0x13C: its key.</summary>
    private readonly EnbInputEvent[] _keys13C = new EnbInputEvent[MostAnswers];
    /// <summary>+0x18C: which question it is, a C text; empty while there is none.</summary>
    private readonly byte[] _name18C = new byte[NameSize];
    /// <summary>+0x1AC: the questions that wait (a std::deque in retail).</summary>
    private EnbHeapVector<Waiting> _waiting1AC;
    /// <summary>+0x1DC: what it says is a page of the browser, +0x1E0.</summary>
    private bool _isPage1DC;
    private EnbHeapString _page1E0;
    /// <summary>+0x1F0: the frames until the page is opened.</summary>
    private int _frames1F0;
    /// <summary>+0x1F4: how many lines it can have, 10, or 16 of the small letters.</summary>
    private int _mostLines1F4 = 10;

    bool IEnbViewQuestion.Open7C => Open7C;
    bool IEnbQuestion.Open7C => Open7C;
    /// <summary>+0x18C.</summary>
    public ReadOnlySpan<byte> Name18C => TextOf(_name18C);
    /// <summary>How many wait.</summary>
    public int WaitingCount => _waiting1AC.Count;
    /// <summary>For Next's own windows: counts the questions that were asked.</summary>
    internal int Changes { get; private set; }
    /// <summary>For Next's own window (EnbOwnQuestion): what a page of the browser says there, as it came; null: it is no page.</summary>
    internal string? PageWords { get => _isPage1DC ? field : null; private set; }
    // It could not be opened: Next's own window has its words.
    private bool _pageFailed;
    /// <summary>For Next's own window: the page itself is shown there, by the browser; else its words.</summary>
    internal bool HasPage => _isPage1DC && !_pageFailed && IEnbBrowserLinks.Instance is not null;
    /// <summary>The answer a key gives, from 1 on; 0 none. The client's own window has these keys only while it is seen.</summary>
    internal int AnswerOf(in EnbInputEvent e)
    {
        for (int i = 0; i < KeyCount; i++)
            if (_keys13C[i].Key != 0 && _keys13C[i].Key == e.Key && _keys13C[i].Flags == (e.Flags & 0x1700)) return i + 1;
        return 0;
    }
    /// <summary>A question of Next's own: its words are not in dialogbox.ini. Escape is the answer behind the last one.</summary>
    internal sealed record Own(string Name, string Title, string Words, string[] Answers)
    {
        /// <summary>It is written as retail's own are: the title in the large letters of "Are you sure you want to quit?", the words below it in the small ones. Enter is the first answer, Escape the only one, or with <see cref="EscapeIsNone"/> none of them; without an answer it stands until who asked closes it.</summary>
        public bool IsRetails { get; init; }
        public bool EscapeIsNone { get; init; }
    }
    private Own? _own;
    internal Own? Nexts => Open7C ? _own : null;
    // Escape has the key behind those of the answers.
    private int KeyCount => _own is null ? AnswerCountAC : AnswerCountAC + 1;

    /// <summary>The open question of Next's own says this now, about the same middle.</summary>
    internal void Say(Own own)
    {
        if (!Open7C || _own is not { } before) return;
        _own = own;
        if (own.IsRetails && before.IsRetails && own.Answers == before.Answers && FillOwn(own, true))
        {
            var middle = Vector2.Zero;
            _windowB4!.CentreOn(ref middle);
            Changes++;
        }
        else MakeAgain(Vector2.Zero);
    }

    // The lines of one that is written as retail's. In place: only when there are as many as before; else false, and nothing has changed.
    private bool FillOwn(Own own, bool inPlace)
    {
        List<(bool IsTitle, byte[] Text)> lines = [];
        Wrap(own.Title, true);
        foreach (string words in own.Words.Split('\n', StringSplitOptions.RemoveEmptyEntries)) Wrap(words, false);
        int count = Math.Min(lines.Count, MostLines);
        if (inPlace && (_linesC0[count - 1] is null || count < MostLines && _linesC0[count] is not null)) return false;
        for (int i = 0; i < count; i++)
        {
            if (!inPlace)
            {
                AddLine(i, StyleOf(lines[i].IsTitle), lines[i].Text);
                continue;
            }

            var shown = (EnbInterfaceTextElementRenderObj)_linesC0[i]!.RenderObject08!;
            if (shown.Text.Text.SequenceEqual(lines[i].Text.AsSpan(..^1))) continue;
            shown.SetTextWidgetText(lines[i].Text, 0);
            _linesC0[i]!.Changed();
        }

        return true;

        static ReadOnlySpan<byte> StyleOf(bool isTitle) => isTitle ? "DIALOG_INFO\0"u8 : "DIALOG_INFO_SMALL\0"u8;

        void Wrap(string text, bool isTitle)
        {
            var like = new EnbInterfaceTextElementRenderObj(StyleOf(isTitle), null, "\0"u8);
            var wrap = new EnbTextWrap { Font28 = like.Font };
            byte* whole = Copy(Encoding.Latin1.GetBytes(text));
            wrap.Wrap(whole, OwnWidth, 0);
            EnbRuntimeHeap.Free(whole);
            for (int i = 0; i < wrap.LineCount; i++) lines.Add((isTitle, new ReadOnlySpan<byte>(wrap.Line(i), EnbStringEditor.StrLen(wrap.Line(i)) + 1).ToArray()));
            wrap.Destruct();
            like.ReleaseRef();
        }
    }

    private const int OwnWidth = 0x140;

    /// <summary>Asks that one of Next's own, in the middle of the screen; false: another one is open.</summary>
    internal bool Ask(Own own)
    {
        if (Open7C) return false;
        ClearParts();
        (_own, _isPage1DC, _atMouse85, _answerB0) = (own, false, false, 0);
        int length = Encoding.ASCII.GetBytes(own.Name, _name18C);
        _name18C[length] = 0;
        MakeParts();
        (_given, _givenWidth) = own.IsRetails ? (null, 0) : (Encoding.Latin1.GetBytes(own.Title + "\n\n" + own.Words), OwnWidth);
        if (_given is not null) FillLines(_given, _givenWidth);
        Open();
        EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav\0"u8);
        return Open7C;
    }

    private void MakeOwnParts(Own own)
    {
        _mostLines1F4 = MostLines;
        if (own.IsRetails) FillOwn(own, false);
        else AddLine(0, "DIALOG_INFO_SMALL\0"u8, "\0"u8);
        for (int i = 0; i < own.Answers.Length; i++) AddAnswer(i, EnbOwnParts.Named(own.Answers[i]));
        AnswerCountAC = own.Answers.Length;
        if (!own.IsRetails || own.EscapeIsNone || AnswerCountAC == 1) _keys13C[AnswerCountAC] = new EnbInputEvent { Key = 0x1B };
        if (own.IsRetails && AnswerCountAC > 0) _keys13C[0] = new EnbInputEvent { Key = 0xD };
        _hasAnswers84 = true;
    }

    internal EnbDynamicWindow Window => _windowB4!;
    internal EnbDynamicWindow Info => _infoB8!;
    internal EnbDynamicObjectGadget Back => _backBC!;
    internal EnbDynamicObject? Line(int line) => _linesC0[line];
    internal EnbDynamicObject? AnswerText(int answer) => _texts114[answer];
    internal EnbDynamicObjectGadget? AnswerGadget(int answer) => _gadgets128[answer];

    private static ReadOnlySpan<byte> TextOf(ReadOnlySpan<byte> text) => text.IndexOf((byte)0) is var end && end < 0 ? text : text[..end];

    /// <summary>005875C0(view, layer) (RET 8; raw).</summary>
    public EnbQuestionWindow(EnbUiView view, in EnbRenderLayer layer) : base(view, layer.Scene1C, 0x1F8)
    {
        (_styles = EnbTextStyleManager.Instance)?.FontUsers.Add(this);
        _layer88.Assign(in layer);
        _waiting1AC.Construct();
        _page1E0.Construct();
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_dialogbox.ini\0"u8);
        _windowB4 = new EnbDynamicWindow("DIALOG_BOX_WINDOW"u8);
        _windowB4.SetSortLevel(3);
        SetNoFade(_windowB4);
        _infoB8 = new EnbDynamicWindow("DIALOG_BOX_INFO"u8);
        SetNoFade(_infoB8);
        _windowB4.Add(_infoB8, 0);
        _backBC = new EnbDynamicObjectGadget(_windowB4, 0x55, 3, false);
        _backBC.SetFirstSortGroup(true);
        Gadgets64.Add(_backBC, 0, View48, true, true);
    }

    // 00497240(object, false)
    private static void SetNoFade(EnbDynamicWindow window)
    {
        if (window.RenderObject08 is { } robj) EnbRenderObjectInstanceLocal.SetModelBits(robj, 0x10000, false);
    }

    /// <summary>vt+0 00587900 -&gt; 00587A10: the questions that wait, itself, its parts, the two windows, the ini file, the page, the layer, the base's.</summary>
    protected override void Destruct()
    {
        _styles?.FontUsers.Remove(this);
        ForgetWaiting();
        CloseHere();
        ClearParts();
        if (_backBC is not null)
        {
            Gadgets64.Remove(_backBC);
            EnbGadget.Destroy(_backBC);
            _backBC = null;
        }
        _infoB8!.Clear(false);
        _infoB8.ReleaseRef();
        _infoB8 = null;
        _windowB4!.Clear(false);
        _windowB4.ReleaseRef();
        _windowB4 = null;
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, "fc_dialogbox.ini\0"u8);
        _page1E0.Destruct();
        _waiting1AC.Destruct();
        _layer88.Release();
        base.Destruct();
    }

    private void ForgetWaiting()
    {
        foreach (ref var question in _waiting1AC.Entries) Free(ref question);
        _waiting1AC.Clear();
    }

    private static void Free(ref Waiting question)
    {
        EnbRuntimeHeap.Free(question.Name00);
        EnbRuntimeHeap.Free(question.Text04);
        question = default;
    }

    /// <summary>00588340: the answers with their frames, texts, gadgets and keys, and the lines.</summary>
    private void ClearParts()
    {
        for (int i = 0; i < AnswerCountAC; i++)
        {
            if (_frames100[i] is { } frame)
            {
                _windowB4!.Remove(frame, -1);
                frame.Clear(false);
                frame.ReleaseRef();
                _frames100[i] = null;
            }
            _texts114[i]?.ReleaseRef();
            _texts114[i] = null;
            if (_gadgets128[i] is { } gadget)
            {
                Gadgets64.Remove(gadget);
                EnbGadget.Destroy(gadget);
                _gadgets128[i] = null;
            }
            _keys13C[i].Key = 0;
        }
        _infoB8?.Clear(false);
        foreach (ref var line in _linesC0.AsSpan())
        {
            line?.ReleaseRef();
            line = null;
        }
        if (_own is not null) _keys13C[AnswerCountAC].Key = 0;
        AnswerCountAC = 0;
        _hasAnswers84 = false;
    }

    /// <summary>vt+0x58 00588480 (raw): one without an answer does not open. Laid out with its middle at the mouse or in the middle of the screen; its keys; a page is opened 3 frames later.</summary>
    public override void Open()
    {
        if (Open7C || !_hasAnswers84) return;
        Changes++;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            Vector2 middle = default;
            if (_atMouse85)
            {
                EnbInputHandlers.Mouse!.GetPosition(out float x, out float y);
                middle = new Vector2(x * 640f - 320f, 240f - y * 480f);
            }
            _windowB4!.CentreOn(ref middle);
            _windowB4.AddToScene(_layer88.Scene1C);
            for (int i = 0; i < KeyCount; i++)
                if (_keys13C[i].Key != 0) Keys4C.Add(in _keys13C[i], i + 1);
            if (_isPage1DC) _frames1F0 = 3;
            OpenBase();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 00588640 (raw): and the next one that waits is asked.</summary>
    public override void Close() => CloseHere();

    private void CloseHere()
    {
        if (!Open7C) return;
        CloseBase();
        if (_isPage1DC) IEnbBrowserLinks.Instance?.Close(Page);
        for (int i = 0; i < KeyCount; i++)
            if (_keys13C[i].Key != 0) Keys4C.Remove(in _keys13C[i]);
        _windowB4!.RemoveFromScene();
        _closes86 = false;
        if (_waiting1AC.Count == 0)
        {
            _name18C[0] = 0;
            return;
        }
        var next = _waiting1AC[0];
        _waiting1AC.Entries[1..].CopyTo(_waiting1AC.Entries);
        _waiting1AC.Last--;
        Ask(EnbGadget.TextOf(next.Name00), next.AtMouse08, next.Text04 == null ? default : EnbGadget.TextOf(next.Text04), next.Width0C, next.Closes09, false);
        Free(ref next);
    }

    /// <summary>UiTooltipUpdate 00588870 (raw), once a frame from the view: a page is opened over what it says, a little smaller; when it is gone, that is the first answer.</summary>
    public void Update()
    {
        if (!Open7C || !_isPage1DC) return;
        bool own = EnbOwnInterface.Replaces(Key);
        if (own && !HasPage) return; // Next's window says it without the browser
        if (_frames1F0 == 0 && own)
        {
            if (IEnbBrowserLinks.Instance!.Keep(Page, out bool failed)) return;
            if (!failed) OnAction(1); // he left it with Escape
            else
            {
                IEnbBrowserLinks.Instance.Close(Page);
                _pageFailed = true;
                Changes++;
            }
            return;
        }
        if (_frames1F0 == 0)
        {
            if (IEnbBrowserLinks.Instance?.IsActive(Page) != true) OnAction(1);
            return;
        }
        if (--_frames1F0 != 0) return;
        _infoB8!.GetBox30(out var box);
        var scale = new Vector3(0.93f, 0.9f, 1f);
        box.Center *= scale;
        box.Extent *= scale;
        IEnbBrowserLinks.Instance?.Open(Page, in box, _page1E0.Span);
    }

    /// <summary>vt+0x68 00588A20(answer) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        if (id == 0) return false;
        if (_closes86) Close();
        else _answerB0 = id;
        EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav\0"u8);
        return true;
    }

    /// <summary>00588A70(name, at the mouse, text, width, closes, first) (RET 0x18; raw): asks that one. A text in place of the ini's is cut to that width. <paramref name="closes"/>: its answer only
    /// closes it, and nobody is told. <paramref name="first"/>: what is open and what waits goes. The name "HTML", whatever its case: the text is what a page of the browser says. (One that had to wait
    /// has lost it: retail ends there, here the page is empty.)</summary>
    public void Ask(ReadOnlySpan<byte> name, bool atMouse, ReadOnlySpan<byte> text, int width, bool closes, bool first)
    {
        name = TextOf(name);
        bool given = IsGiven(text);
        text = TextOf(text);
        _isPage1DC = Ascii.EqualsIgnoreCase(name, "HTML"u8);
        if (_isPage1DC)
        {
            fixed (byte* start = "about:<html><body onload=\"window.external.EnableNavigation=false;\" onselectstart=\"return false;\" style=\"color:#FFFFFF;background-color:#1b2546\"><table width=\"100%\" height=\"100%\"><td align=\"middle\" style=\"font-family:Arial;font-size:12pt\">\0"u8)
            fixed (byte* end = "</td></table></body><html>\0"u8)
            fixed (byte* middle = text)
            {
                _page1E0.Assign(start);
                if (!text.IsEmpty) _page1E0.Append(middle, (uint)text.Length);
                _page1E0.Append(end);
            }
            PageWords = Encoding.Latin1.GetString(text);
            _pageFailed = false;
            given = false;
            width = 0;
        }
        if (first)
        {
            ForgetWaiting();
            Close();
        }
        if (Open7C)
        {
            Wait(name, atMouse, given && width != 0, text, width, closes);
            return;
        }
        ClearParts();
        _own = null;
        if (name.Length > NameSize - 1) name = name[..(NameSize - 1)];
        name.CopyTo(_name18C);
        _name18C[name.Length] = 0;
        MakeParts();
        (_given, _givenWidth) = given && width != 0 ? (text.ToArray(), width) : (null, 0);
        if (_given is not null) FillLines(text, width);
        _atMouse85 = atMouse;
        Open();
        EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav\0"u8);
        if (Open7C) _closes86 = closes;
    }

    // Next's own (EnbFontsAgain.cs): the text that is cut, as it was given.
    private readonly EnbTextStyleManager? _styles;
    private byte[]? _given;
    private int _givenWidth;

    /// <summary>The window has another size: all of it is made anew, as when it was asked, about the middle it had. Its answer waits on.</summary>
    void IEnbFontUser.FontsChosenAgain()
    {
        if (Open7C) MakeAgain(_windowB4!.GetMiddle());
    }

    private void MakeAgain(Vector2 middle)
    {
        Changes++;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            CloseBase(); // its answers are made anew too, and only a window that opens gives its gadgets to the view
            _windowB4!.RemoveFromScene();
            for (int i = 0; i < KeyCount; i++)
                if (_keys13C[i].Key != 0) Keys4C.Remove(in _keys13C[i]);
            ClearParts();
            MakeParts();
            if (_given is { } text) FillLines(text, _givenWidth);
            _windowB4.CentreOn(ref middle);
            _windowB4.AddToScene(_layer88.Scene1C);
            for (int i = 0; i < KeyCount; i++)
                if (_keys13C[i].Key != 0) Keys4C.Add(in _keys13C[i], i + 1);
            OpenBase();
        }
        finally { sort.Close(); }
    }

    // Not a null: an empty text is one too, a line with nothing in it.
    private static bool IsGiven(ReadOnlySpan<byte> text) => !System.Runtime.CompilerServices.Unsafe.IsNullRef(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(text));

    void IEnbViewQuestion.Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width) => Ask(kind, false, text, width, false, false);
    void IEnbQuestion.Ask(ReadOnlySpan<byte> name) => Ask(name, true, default, 0, false, false);

    /// <summary>00589140 (RET 0x14; the end of it raw): <paramref name="closes"/> is kept only with a text.</summary>
    private void Wait(ReadOnlySpan<byte> name, bool atMouse, bool given, ReadOnlySpan<byte> text, int width, bool closes)
    {
        var question = new Waiting { Name00 = Copy(name), AtMouse08 = atMouse };
        if (given)
        {
            question.Text04 = Copy(text);
            question.Width0C = width;
            question.Closes09 = closes;
        }
        _waiting1AC.Append(question);
    }

    private static byte* Copy(ReadOnlySpan<byte> text)
    {
        EnbHeapString copy = default;
        copy.Construct();
        fixed (byte* p = text) copy.Assign(p, (uint)text.Length);
        byte* made = EnbRuntimeHeap.StrDup(copy.CStr());
        copy.Destruct();
        return made;
    }

    /// <summary>00587D50 (raw): the lines "Header0" and on, and an answer for each "Option0" and on, with its key "Key0"; a key other than Escape and Enter is pressed with Alt.</summary>
    private void MakeParts()
    {
        if (_own is { } own)
        {
            MakeOwnParts(own);
            return;
        }

        using var ini = new EnbIniClass();
        if (!ini.LoadFile(EnbGameFiles.Factory, "dialogbox.ini") || ini.FindSection(Name18C) is null) return;
        var style = StyleOf(ini);
        Span<byte> entry = stackalloc byte[0x20], text = stackalloc byte[0x400];
        for (int i = 0; i < _mostLines1F4; i++)
        {
            var header = Numbered(entry, "Header"u8, i);
            if (ini.FindEntry(Name18C, header) is null) continue;
            ini.GetString(Name18C, header, ""u8, text);
            AddLine(i, style, text);
            if (_isPage1DC) _linesC0[i]!.RenderObject08!.SetHidden(true);
        }
        for (AnswerCountAC = 0; AnswerCountAC < MostAnswers; AnswerCountAC++)
        {
            int i = AnswerCountAC;
            var option = Numbered(entry, "Option"u8, i);
            if (ini.FindEntry(Name18C, option) is null) break;
            ini.GetString(Name18C, option, ""u8, text);
            AddAnswer(i, text);
            _keys13C[i] = EnbControlKeysManager.ReadKey(ini, Name18C, Numbered(entry, "Key"u8, i)).ToEvent(0);
            if (_keys13C[i].Key is not (0x1B or 0xD)) _keys13C[i].Flags = 0x400;
        }
        if (AnswerCountAC != 0) _hasAnswers84 = true;
    }

    // An answer with its frame, its text and its gadget.
    private void AddAnswer(int i, ReadOnlySpan<byte> text)
    {
        Span<byte> font = stackalloc byte[0x20];
        var frame = _frames100[i] = new EnbDynamicWindow("DIALOG_BOX_OPTION"u8);
        _windowB4!.Add(frame, 1);
        var shown = new EnbInterfaceTextElementRenderObj(Numbered(font, "OPTION_INFO_"u8, i), null, null);
        shown.SetTextWidgetText(text, 0);
        _texts114[i] = new EnbDynamicObject(shown, EnbDynamicElement.GrowX | EnbDynamicElement.GrowY);
        frame.Add(_texts114[i], 0);
        shown.ReleaseRef();
        var gadget = _gadgets128[i] = new EnbDynamicObjectGadget(frame, 0x55, 3, true);
        gadget.SetSort(-1002);
        gadget.SetFirstSortGroup(true);
        Gadgets64.Add(gadget, i + 1, View48, true, true);
    }

    private void AddLine(int line, ReadOnlySpan<byte> style, ReadOnlySpan<byte> text)
    {
        var shown = new EnbInterfaceTextElementRenderObj(style, null, text);
        _linesC0[line] = new EnbDynamicObject(shown, EnbDynamicElement.GrowX | EnbDynamicElement.GrowY);
        _infoB8!.Add(_linesC0[line], line);
        shown.ReleaseRef();
    }

    // "%s%d", a C text.
    private static ReadOnlySpan<byte> Numbered(Span<byte> room, ReadOnlySpan<byte> name, int number)
    {
        name.CopyTo(room);
        number.TryFormat(room[name.Length..], out int digits, default, CultureInfo.InvariantCulture);
        room[name.Length + digits] = 0;
        return room[..(name.Length + digits + 1)];
    }

    /// <summary>00589740(ini) (RET 4; raw): the style of the lines, and how many there can be: "FontSize" FONT_SMALL is smaller, all else is not.</summary>
    private ReadOnlySpan<byte> StyleOf(EnbIniClass ini)
    {
        _mostLines1F4 = 10;
        Span<byte> size = stackalloc byte[0x40];
        ini.GetString(Name18C, "FontSize"u8, ""u8, size);
        if (_own is null && !TextOf(size).SequenceEqual("FONT_SMALL"u8)) return "DIALOG_INFO\0"u8;
        _mostLines1F4 = MostLines;
        return "DIALOG_INFO_SMALL\0"u8;
    }

    /// <summary>00588DC0(text, width) (RET 8; raw): the lines of that text, cut in the letters of the first line there is, in place of the ini's. A line too many is taken out of the last row only, as in retail, so one that
    /// is not in it stays. A question without a first line ends retail; here the text is left out, which is reported (without a line of retail's: 0).</summary>
    private void FillLines(ReadOnlySpan<byte> text, int width)
    {
        if (_linesC0[0]?.RenderObject08 is not EnbInterfaceTextElementRenderObj first)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76D58, 0x00B7ED50, 0);
            return;
        }
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, "dialogbox.ini");
        var style = StyleOf(ini);
        var wrap = new EnbTextWrap { Font28 = first.Font };
        byte* whole = Copy(text);
        wrap.Wrap(whole, width, 0);
        EnbRuntimeHeap.Free(whole);
        int count = Math.Min(wrap.LineCount, _mostLines1F4);
        for (int i = 0; i < count; i++)
        {
            byte* line = wrap.Line(i);
            var shown = new ReadOnlySpan<byte>(line, EnbStringEditor.StrLen(line) + 1);
            if (_linesC0[i] is not { } element)
            {
                AddLine(i, style, shown);
                continue;
            }
            ((EnbInterfaceTextElementRenderObj)element.RenderObject08!).SetTextWidgetText(shown, 0);
            element.Changed();
        }
        for (int i = count; i < MostLines; i++)
        {
            if (_linesC0[i] is not { } element) continue;
            _infoB8!.Remove(element, -1);
            element.ReleaseRef();
            _linesC0[i] = null;
        }
        wrap.Destruct();
    }

    /// <summary>DialogConsumeResultIfTypeMatches 005890B0(name) (RET 4; raw): the answer, when it is that question's (without a name: of any), and none any more; 0: none yet.</summary>
    public int TakeAnswer(ReadOnlySpan<byte> name)
    {
        name = TextOf(name);
        if (!name.IsEmpty && !name.SequenceEqual(Name18C)) return 0;
        int answer = _answerB0;
        _answerB0 = 0;
        return answer;
    }

    /// <summary>005896C0(name) (RET 4; raw): closed when it is that question.</summary>
    public void Close(ReadOnlySpan<byte> name)
    {
        if (TextOf(name).SequenceEqual(Name18C)) Close();
    }

    void IEnbViewQuestion.Cancel(ReadOnlySpan<byte> kind) => Close(kind);

    /// <summary>005898F0(x, y) (RET 8): the point is on an answer.</summary>
    public bool IsAnswerAt(float x, float y)
    {
        if (!Open7C) return false;
        for (int i = 0; i < AnswerCountAC; i++)
            if (_gadgets128[i]!.HitTest(x, y)) return true;
        return false;
    }
}
