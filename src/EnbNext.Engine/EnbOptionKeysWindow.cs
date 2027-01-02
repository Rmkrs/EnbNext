using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The keys (0x1B0 bytes, vtable 00AF43EC, model TSI31A; ui_option_control_keys.cpp 005CA010..005CC340): six groups of what a key can do, eleven rows at once with two keys each. A press on a key waits for the next one (<see
/// cref="EnbKeyPressGadget"/>); Escape takes the key off, after a question; a key that something else has is only taken from it after a question. "OK" keeps them in keymap.ini, as the other ways out take them back. Left out: the width 005CC030 looks up in
/// the model and keeps (00BE5D1C), which nobody reads. Not called: 005CB8F0, 005CBCC0, 005CBD50, 005CC000, 005CC250, 005CC2C0. Type: +0x1B0.</summary>
public sealed unsafe class EnbOptionKeysWindow : EnbOptionPage
{
    /// <summary>00B82FFC: ui_option_control_keys.cpp.</summary>
    private const uint File = 0x00B82FFC;
    internal const int Cancel = 2, Ok = 3, PointAndClick = 4, Simulator = 5, FirstGroup = 6, SliderId = 0xD, KeyId = 0xE, FirstKey = 0xF, SecondKey = 0x1A, Rows = 11;

    /// <summary>00B82F58: the parts; the text of each but the first has the name with "_tsi31a" behind it.</summary>
    private static readonly string[] s_parts = ["exit", "BUTTON03", "BUTTON00", "BUTTON01", "BUTTON02", "TOP_BUTTON00", "TOP_BUTTON01", "TOP_BUTTON02", "TOP_BUTTON03", "TOP_BUTTON04", "TOP_BUTTON05"];

    /// <summary>The group (<see cref="EnbKeyDefinition.Context"/>) of each of the six buttons above (the jump table of 005CA9F0).</summary>
    internal static ReadOnlySpan<byte> Groups => [0, 3, 4, 1, 5, 2];

    /// <summary>+0xA0: the keys of the group +0xB0, pointers into <see cref="EnbClientKeys.Keys"/>.</summary>
    private EnbHeapVector<nint> _keysA0;
    private int _groupB0;
    /// <summary>+0xB4, and +0xB8: the first of the keys that is seen.</summary>
    internal EnbSliderGadget? SliderB4 { get; private set; }
    internal int FirstB8 { get; private set; }
    /// <summary>+0xBC what it does, +0xE8 a key that cannot be changed (the text of the button beneath, which hides it when it is off), +0x114 and +0x140 the two keys; the texts are counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _namesBC = new EnbInterfaceTextElementRenderObj?[Rows], _fixedE8 = new EnbInterfaceTextElementRenderObj?[Rows];
    private readonly EnbUiButtonGadget?[] _first114 = new EnbUiButtonGadget?[Rows], _second140 = new EnbUiButtonGadget?[Rows];
    /// <summary>+0x16C: it waits for a key, for +0x170, the first of its two (+0x174) or the second.</summary>
    internal EnbKeyPressGadget? KeyPress16C { get; private set; }
    private EnbKeyMapping* _waits170;
    private bool _isFirst174;
    /// <summary>+0x178: the question that stands there, counted, and +0x17C its kind.</summary>
    internal EnbQuestionWindow? Question178 { get; private set; }
    private bool _yesNo17C;
    /// <summary>+0x180.</summary>
    private readonly bool _fromChat180;

    internal bool Waits => _waits170 != null;
    internal int Count => (int)_keysA0.Count;
    internal EnbInterfaceTextElementRenderObj? NameOf(int row) => _namesBC[row];
    internal EnbInterfaceTextElementRenderObj? FixedOf(int row) => _fixedE8[row];
    internal EnbUiButtonGadget? KeyOf(int row, bool first) => (first ? _first114 : _second140)[row];

    /// <summary>005CA010(client, from the chat) (RET 8).</summary>
    public EnbOptionKeysWindow(EnbSClient sclient, bool fromChat) : base(sclient, 0x1B0, s_parts.Length)
    {
        _fromChat180 = fromChat;
        _keysA0.Construct();
    }

    /// <summary>vt+0 005CA180 -&gt; 005CA1B0.</summary>
    protected override void Destruct()
    {
        Close();
        SliderB4?.Detach();
        for (int i = 0; i < Rows; i++)
        {
            _namesBC[i]?.ReleaseRef();
            _fixedE8[i]?.ReleaseRef();
            _namesBC[i] = _fixedE8[i] = null;
        }

        _keysA0.Destruct();
        base.Destruct();
    }

    /// <summary>00719E80 of the client; none is reported (00B79438).</summary>
    private EnbClientKeys? FindKeys(int line)
    {
        var keys = EnbControlKeysManager.Find(Client40);
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(0x00B79438, File, line);
        return keys;
    }

    /// <summary>vt+0x54 005CA330 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("tsi31a\0"u8, "tsi31a.ini\0"u8)) return; // 00B830D4, 00B830DC
        AddKey(0x1B, 0, ExitId);
        for (int i = 0; i < s_parts.Length; i++) AddPageButton(i + 1, s_parts[i], i == 0 ? null : s_parts[i] + "_tsi31a", "UI_OPTION_CONTROL_KEYS\0"u8); // 00B830C8, 00B830AC
        for (int i = 0; i < Rows; i++)
        {
            _namesBC[i] = TextNamed("LABEL_TEXT", i); // 00B83090
            _first114[i] = AddKeyButton("Prime_Key", "PRIME_KEY", i, FirstKey);  // 00B83080, 00B83064
            _fixedE8[i] = TextNamed("PRIME_KEY", i);
            _second140[i] = AddKeyButton("Alt_Key", "ALT_KEY", i, SecondKey);    // 00B83054, 00B8303C
        }

        SliderB4 = AddSlider(SliderId, false);
        SliderB4.Attach(Model84, false, 0);
        KeyPress16C = new EnbKeyPressGadget();
        Gadgets64.Add(KeyPress16C, KeyId, View48);
        AddBack(false, default);
        ShowGroup(0);
    }

    private static string Numbered(string name, int i, string end) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name}{i:00}{end}");

    private EnbInterfaceTextElementRenderObj TextNamed(string name, int i)
    {
        Span<byte> room = stackalloc byte[0x40];
        var text = EnbAttachedTexts.Instance!.Get(Named(Numbered(name, i, "_tsi31a"), room), Model84);
        text.AddRef();
        return text;
    }

    private EnbUiButtonGadget? AddKeyButton(string part, string text, int i, int firstId)
    {
        Span<byte> room = stackalloc byte[0x40];
        var button = AddButton(Numbered(part, i, ""), i + firstId, Named(Numbered(text, i, "_tsi31a"), room));
        if (button is not null) button.Looks60 |= 5;
        return button;
    }

    /// <summary>In 005CA330 and four times in 005CA9F0 (line 0x1D5): the keys of a group from the beginning.</summary>
    private void ShowGroup(int group)
    {
        if (FindKeys(0x1D5) is not { } keys) return;
        _groupB0 = group;
        fixed (EnbHeapVector<nint>* list = &_keysA0) keys.GetKeysOf(group, list);
        SliderB4!.SetRange(Count, Rows, false);
        SliderB4.SetValue(0f, false);
        ShowRows();
    }

    /// <summary>005CB9D0 (raw).</summary>
    private void ShowRows()
    {
        FirstB8 = (int)SliderB4!.Value_D4;
        int at = Math.Max(FirstB8, 0);
        EnbHeapString text = default;
        text.Construct();
        for (int i = 0; i < Rows; i++)
        {
            if (Missing(_namesBC[i], 0x00B8325C, 0x200) || Missing(_first114[i], 0x00B8324C, 0x201) || Missing(_second140[i], 0x00B83238, 0x202) || Missing(_fixedE8[i], 0x00B83220, 0x203)) continue;
            if (at >= Count)
            {
                _first114[i]!.SetEnabled(false);
                _second140[i]!.SetEnabled(false);
                _fixedE8[i]!.SetHidden(true);
                Write(_namesBC[i]!, null);
                continue;
            }

            var mapping = (EnbKeyMapping*)_keysA0[at++];
            byte* always = mapping->GetFixedKey();
            _first114[i]!.SetEnabled(*always == 0);
            _second140[i]!.SetEnabled(*always == 0);
            if (*always == 0)
            {
                mapping->DescribeKey(0, ref text);
                WriteKey(_first114[i]!, in text);
                mapping->DescribeKey(1, ref text);
                WriteKey(_second140[i]!, in text);
            }
            else
            {
                Write(_fixedE8[i]!, always);
                _fixedE8[i]!.SetHidden(false);
                _fixedE8[i]!.SetActiveColour(false);
            }

            Write(_namesBC[i]!, mapping->GetText());
        }

        text.Destruct();

        static bool Missing(object? part, uint what, int line)
        {
            if (part is not null) return false;
            EnbRetailReport.ReportFailIfTriggered(what, File, line);
            return true;
        }
    }

    private static void Write(EnbInterfaceTextElementRenderObj element, byte* text)
        => element.SetTextWidgetText(text == null ? "\0"u8 : new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text) + 1), 0);

    /// <summary>005CC030(button, text) (RET 8; raw).</summary>
    private static void WriteKey(EnbUiButtonGadget button, ref readonly EnbHeapString text)
    {
        if (button.Text34 is not { } element)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76DB0, File, 0x261);
            return;
        }

        fixed (EnbHeapString* s = &text) Write(element, s->Length == 0 ? null : s->Ptr);
    }

    /// <summary>vt+0x58 005CA910.</summary>
    public override void Open()
    {
        if (!Open7C && FindKeys(0xA8) is not null) OpenPanel();
    }

    /// <summary>vt+0x5C 005CA980: with the question.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        LetQuestion();
        CloseBase();
    }

    private void LetQuestion()
    {
        if (Question178 is not { } question) return;
        question.Close();
        question.Release();
        Question178 = null;
    }

    /// <summary>005CBDE0(kind, text) (RET 8): asks; the question is that of the view that is shown. Without one nothing (retail reports which part is not there).</summary>
    private bool Ask(bool yesNo, string text)
    {
        if (Sclient.ShownQuestion is not { } question)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8326C, File, 0x254);
            return false;
        }

        question.Count3C++;
        Question178?.Release();
        Question178 = question;
        _yesNo17C = yesNo;
        question.Ask(KindOf(yesNo), false, System.Text.Encoding.Latin1.GetBytes(text + "\0"), 0x140, false, false);
        return true;
    }

    private static ReadOnlySpan<byte> KindOf(bool yesNo) => yesNo ? "YES_NO\0"u8 : "OK\0"u8; // 00B7BC00, 00B7BBD0

    internal static string TextOf(byte* text) => System.Text.Encoding.Latin1.GetString(text, EnbStringEditor.StrLen(text));

    internal static string TextOf(in EnbInputEvent e)
    {
        EnbHeapString text = default;
        text.Construct();
        EnbKeyPressGadget.DescribeKey(in e, ref text);
        string described = System.Text.Encoding.Latin1.GetString(text.Span);
        text.Destruct();
        return described;
    }

    /// <summary>In 005CB000 (raw): no key alone, not the picture of the screen (0x2C) and the two of Windows (0x5B, 0x5C), and with alt alone no letter and no digit.</summary>
    internal static bool IsAllowed(in EnbInputEvent key)
    {
        if (key.Key is 0 or 0x2C or 0x5B or 0x5C) return false;
        if (key.Flags != 0x400) return true;
        string name = TextOf(new EnbInputEvent { Key = key.Key });
        return name.Length != 1 || name[0] is not (>= 'A' and <= 'Z' or >= '0' and <= '9');
    }

    /// <summary>vt+0x60 005CB000 (raw): a key has come, or an answer.</summary>
    public override void Step()
    {
        if (_waits170 != null && Question178 is null && !KeyPress16C!.IsEnabled())
        {
            if (FindKeys(0x144) is not { } keys) return;
            TakeKey(keys);
        }

        if (Question178 is not { } question) return;
        question.Update();
        int answer = question.TakeAnswer(KindOf(_yesNo17C));
        if (answer == 0) return;
        if (answer == 1 && _waits170 != null)
        {
            if (FindKeys(0x1BB) is not { } keys) return;
            keys.SetKey(_waits170, _isFirst174 ? 0u : 1u, ChordOf(in KeyPress16C!.Key34), true);
        }

        LetQuestion();
        _waits170 = null;
        ShowRows();
    }

    private static EnbKeyChord ChordOf(in EnbInputEvent e) => new() { Key = e.Key, Flags = e.Flags };

    // What the page says, for that of the Modern UI too: 00B831A4, 00B8317C, 00B831F8; 00B83204, 00B831FC; 00B83110, 00B831C0.
    /// <summary>What the action is called: as retail says it, and in the Modern UI a window by its title.</summary>
    internal static string NameOf(EnbKeyMapping* its) => EnbControlKeysManager.WindowOf(its->Definition) is >= 0 and var window ? EnbNext.Assets.EnbNextControls.Windows[window].Title : TextOf(its->GetText());

    internal static string AsksToTake(in EnbInputEvent key, EnbKeyMapping* other, EnbKeyMapping* its) => $"{TextOf(in key)} is already tied to:\n{NameOf(other)}\nDo you want to change it to:\n{NameOf(its)}?";
    internal static string AsksToClear(EnbKeyChord now, EnbKeyMapping* its) => $"Do you wish to clear {TextOf(new EnbInputEvent { Key = now.Key, Flags = now.Flags })} from {NameOf(its)}?";
    internal static string Refuses(in EnbInputEvent key) => key.Key == 0 ? "Ctrl, Alt, and Shift cannot be used alone.  They can be used as modifiers to other keys." : TextOf(in key) + "\nis not allowed as a hot key!\n";

    private void TakeKey(EnbClientKeys keys)
    {
        ref var key = ref KeyPress16C!.Key34;
        int set = _isFirst174 ? 0 : 1;
        if (IsAllowed(in key))
        {
            if (key.Key != 0x1B || (key.Flags & 0x700) != 0)
            {
                var other = keys.SetKey(_waits170, (uint)set, ChordOf(in key), false);
                if (other == null) _waits170 = null;
                else if (Ask(true, AsksToTake(in key, other, _waits170))) return;
                ShowRows();
                return;
            }

            var now = (*_waits170)[set];
            if (now.Key != 0)
            {
                Ask(true, AsksToClear(now, _waits170));
                key = default; // which is what the answer sets
                ShowRows();
                return;
            }
        }

        Ask(false, Refuses(in key));
        _waits170 = null;
        ShowRows();
    }

    /// <summary>vt+0x68 005CA9F0(id) (RET 4; raw). While a question stands there nothing else works; the six groups say that the id is not theirs, as in retail.</summary>
    public override bool OnAction(int id)
    {
        if (Question178 is not null || id == KeyId) return true;
        if (_waits170 != null)
        {
            KeyPress16C!.SetEnabled(false);
            _waits170 = null;
            ShowRows();
        }

        if (FindKeys(0xD4) is not { } keys) return true;
        if (id != SliderId) PlayClick();
        switch (id)
        {
            case ExitId:
                keys.Restore();
                Finish();
                return true;
            case Cancel or Ok:
                if (id == Cancel) keys.Restore();
                else if (EnbIniClass.WritingFiles is { } files) keys.Save(EnbGameFiles.Factory, files);
                if (_fromChat180) Finish();
                else Finish(1);
                return true;
            case PointAndClick or Simulator:
                keys.SetToDefaults(id == Simulator);
                ShowGroup(_groupB0);
                return false;
            case >= FirstGroup and < FirstGroup + 6:
                ShowGroup(Groups[id - FirstGroup]);
                return false;
            case SliderId:
                if ((int)SliderB4!.Value_D4 != FirstB8) ShowRows();
                return false;
            case >= FirstKey and < FirstKey + Rows:
                return WaitFor(id - FirstKey, true);
            case >= SecondKey and < SecondKey + Rows:
                return WaitFor(id - SecondKey, false);
            default: return false;
        }
    }

    private bool WaitFor(int row, bool first)
    {
        _isFirst174 = first;
        if (KeyOf(row, first) is not { } button) return false;
        int at = (int)(SliderB4!.Value_D4 + row);
        if (at > Count) EnbRetailReport.ReportFailIfTriggered(0x00B830EC, File, 0x125);
        if (at >= Count) return true;
        _waits170 = (EnbKeyMapping*)_keysA0[at];
        KeyPress16C!.SetText(button.Text34);
        KeyPress16C.SetEnabled(true);
        return true;
    }
}
