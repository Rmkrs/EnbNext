using System.Globalization;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The captain's log (0xCC bytes, vtable 00AF2A74, model log00a; 005AAE40..005ACB70): 999 pages of 1,024 letters that the player writes for himself. "Captain's Log" of the chat opens it (<see
/// cref="EnbChatPanel.MakePage"/>). A page is a file of the player, "player%d_log-%d.ini", with its lines one by one and each ';' as "/:,", for an ini takes what stands behind that sign for a comment. It is written each time the
/// page is left, closed or not. Next's log (EnbRetailCaptainLog) has the same files. Type: +0xCC.</summary>
public sealed unsafe class EnbCaptainsLogWindow : EnbChatPanelBase
{
    internal const int ExitId = 1, PreviousId = 2, NextId = 3, DateId = 4, NumberId = 5, LastPage = 999;
    private const int TextId = 7, PageId = 8, SliderId = 9, MostLetters = 0x400;
    // What 005AC0D0 has room for, a line with every ';' written as three letters.
    private const int LineRoom = 0x1000;

    /// <summary>00A29647 and 00A29BCC ask the clock of the PC; the tests give another one.</summary>
    internal static TimeProvider Clock = TimeProvider.System;

    /// <summary>+0xA4: close, a page back, a page on, the date, the number.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsA4 = new EnbUiButtonGadget?[5];
    internal ReadOnlySpan<EnbUiButtonGadget?> ButtonsA4 => _buttonsA4;
    /// <summary>+0xB8, +0xBC, +0xC0: the slider, the text, the number of the page. The window has them in its list, and they are its own.</summary>
    internal EnbSliderGadget? SliderB8 { get; private set; }
    internal EnbTextEditorGadget? TextBC { get; private set; }
    internal EnbTextGadget? PageC0 { get; private set; }
    /// <summary>+0xC4: the page that is shown.</summary>
    internal int ShownC4 { get; private set; }
    /// <summary>+0xC8: the date was put in, so the text is typed on from the next frame; +0xC9: a number is typed.</summary>
    private bool _datedC8, _numberC9;

    private static ReadOnlySpan<byte> Blank => "<blank>\0"u8; // 00B810C4
    private static ReadOnlySpan<byte> CurrentPage => "Current_Log_Page"u8; // 00B81008
    private EnbOptionsManager? Options => Client40?.GetSClient()?.OptionsManager;

    /// <summary>005AAE40(client) (RET 4).</summary>
    public EnbCaptainsLogWindow(IEnbInterfaceClient? client) : base(client, 0xCC) => ShownC4 = ReadCurrent();

    private int ReadCurrent() => Within(Options?.GetInteger(CurrentPage) ?? 0);
    private static int Within(int page) => Math.Clamp(page, 1, LastPage);

    /// <summary>vt+0 005AAF30 -&gt; 005AAF60: the page is written.</summary>
    protected override void Destruct()
    {
        KeepPage();
        EnbGadget.Destroy(TextBC);
        TextBC = null;
        EnbGadget.Destroy(PageC0);
        PageC0 = null;
        EnbGadget.Destroy(SliderB8);
        SliderB8 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 005AB030 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("log00a\0"u8, "fa_log00a.ini\0"u8)) return; // 00B8105C, 00B81064
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            for (int i = 0; i < _buttonsA4.Length; i++)
            {
                // 00B80F58 and, for the text on it, 00B80F74.
                var button = AddButton(i switch { 0 => "exit2", 1 => "previous", 2 => "next", 3 => "date_stamp", _ => "Entry_Field00" }, i + ExitId,
                    i switch { 1 => "PREV_log00a\0"u8, 2 => "NEXT_log00a\0"u8, 3 => "DATESTAMP_log00a\0"u8, _ => default });
                _buttonsA4[i] = button;
                button?.SetLocalizedTooltip("UI_LOG\0"u8, i switch { 0 => "exit2\0"u8, 1 => "previous\0"u8, 2 => "next\0"u8, 3 => "date_stamp\0"u8, _ => "Entry_Field00\0"u8 }); // 00B81054
            }
            AddBack(true, default);
            SliderB8 = new EnbSliderGadget(false);
            SliderB8.Attach(Model84, false, 0);
            SliderB8.SetRange(0f, 0f, true);
            var area = Model84!.GetSubObjectByName("message"); // 00B71310
            byte none = 0;
            fixed (byte* style = "UI_LOG_FONT\0"u8) TextBC = new EnbTextEditorGadget(this, area, style, SliderB8, MostLetters, &none); // 00B81044
            area?.ReleaseRef();
            TextBC.SetLocalizedTooltip("UI_LOG\0"u8, "DETAILS\0"u8); // 00B81038
            TextBC.Client_B8 = Client40?.GetSClient();
            var box = Model84.GetSubObjectByName("Entry_Field00"); // 00B80FCC
            PageC0 = new EnbTextGadget(this, 3, "PAGE_EDIT_log00a\0"u8, box, 0x40 | 4, null) { Width58 = 0.95f, Changed38 = true }; // 00B81024, 00B08CA8 | 00B08C98
            box?.ReleaseRef();
            PageC0.SetLocalizedTooltip("UI_LOG\0"u8, "PAGE\0"u8); // 00B8101C
            Gadgets64.Add(SliderB8, SliderId, View48, true, true);
            Gadgets64.Add(TextBC, TextId, View48, true, true);
            Gadgets64.Add(PageC0, PageId, View48, true, true);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x58 005AB3F0: the page that was open last.</summary>
    public override void Open()
    {
        // Retail reads through a model that is not there.
        if (TextBC is null) return;
        ShownC4 = ReadCurrent();
        ShowNumber();
        ReadPage();
        OpenPanel();
    }

    /// <summary>vt+0x60 005AB510 (raw).</summary>
    public override void Step()
    {
        if (TextBC is null || PageC0 is null) return;
        TextBC.LayoutSlider();
        PageC0.Update();
        if (_datedC8 && TextBC.TakeOver())
        {
            _buttonsA4[DateId - ExitId]?.Undim();
            TextBC.Refresh(true);
            TextBC.FollowSlider();
            _datedC8 = false;
        }
        _buttonsA4[PreviousId - ExitId]?.SetEnabled(ShownC4 >= 2);
        _buttonsA4[NextId - ExitId]?.SetEnabled(ShownC4 < LastPage);
        if (_numberC9 && !PageC0.Active3C) TurnToNumber();
    }

    /// <summary>For Next's own window: a number that is typed is done, and that page is shown.</summary>
    internal void EndNumber()
    {
        if (!_numberC9) return;
        PageC0!.SetActive(false);
        TurnToNumber();
    }

    private void TurnToNumber()
    {
        KeepPage();
        byte* number = PageC0!.CopyText();
        ShownC4 = Within(EnbCrtCType.Installed.Atoi(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(number), 0));
        EnbRetailHeap.FreeMemory(number); // retail lets it lie
        ShowNumber();
        ReadPage();
        _numberC9 = false;
    }

    /// <summary>vt+0x68 005AB720(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId:
                PlayClick();
                KeepPage();
                Close();
                Value98 = 1;
                if (Options is { } options && options.FindInteger(CurrentPage) is var option && option != null)
                {
                    option->Value = ShownC4;
                    if (EnbIniClass.WritingFiles is { } files) options.Save(EnbGameFiles.Factory, files);
                }
                return true;
            case PreviousId:
                PlayClick();
                Turn(-1);
                return true;
            case NextId:
                PlayClick();
                Turn(1);
                return true;
            case DateId:
                PlayClick();
                PutDate();
                return true;
            case NumberId:
                PageC0!.SetText(null, false);
                PageC0.SetActive(true);
                _numberC9 = true;
                return true;
            case TextId:
                if (PageC0!.Active3C) PageC0.SetActive(false);
                return true;
            case SliderId:
                TextBC!.FollowSlider();
                return false;
        }
        return false;
    }

    private static void PlayClick() => EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78

    // While a number is typed a button only ends that.
    private bool LeavesNumber()
    {
        if (!PageC0!.Active3C) return false;
        PageC0.SetActive(false);
        return true;
    }

    // 005AB9E0 and 005AB8B0
    private void Turn(int by)
    {
        if (LeavesNumber() || ShownC4 + by is < 1 or > LastPage) return;
        KeepPage();
        ShownC4 += by;
        ReadPage();
        ShowNumber();
    }

    // 005ABB10: "%B %d, %Y: " (00B81074) at the cursor, the names of the months in English.
    private void PutDate()
    {
        if (LeavesNumber()) return;
        Span<byte> date = stackalloc byte[100];
        Clock.GetLocalNow().TryFormat(date[..^1], out int length, "MMMM dd, yyyy: ", CultureInfo.InvariantCulture);
        date[length] = 0;
        EnbHeapString text = default;
        fixed (byte* start = date) text.Construct(start);
        TextBC!.InsertText(in text);
        TextBC.TakeOver();
        _datedC8 = true;
        text.Destruct();
    }

    /// <summary>For Next's own window, in which the text can be typed in while the button is pressed: the date, and nothing is left for the next frame.</summary>
    internal void WriteDate()
    {
        PlayClick();
        PutDate();
        _datedC8 = false;
    }

    private void ShowNumber()
    {
        Span<byte> number = stackalloc byte[0x10];
        var line = new EnbCrtSnprintf(number, "%d"u8); // 00B71A6C
        line.Int(ShownC4);
        line.End();
        fixed (byte* text = number) PageC0!.SetText(text, false);
    }

    // SnprintfToBuffer 00A26513("player%d_log-%d.ini" 00B810AC, +0x78 of the options, the page). The name of a file is a string, as everywhere at the files.
    private string FileName => string.Create(CultureInfo.InvariantCulture, $"player{Options?.Player78 ?? 0}_log-{ShownC4}.ini");

    private static ReadOnlySpan<byte> Section(Span<byte> room, int line)
    {
        var name = new EnbCrtSnprintf(room, "LINE-%04d"u8); // 00B8108C
        name.Int(line);
        name.End();
        return room;
    }

    // 005ABCC0 (raw): the page out of its file; one that has none is "<blank>", which goes when he begins to type.
    private void ReadPage()
    {
        EnbHeapString text = default;
        text.Construct();
        TextBC!.Untouched60 = true;
        {
            using var ini = new EnbIniClass();
            ini.LoadFile(EnbGameFiles.Factory, FileName);
            int lines = ini.GetInt("NUM_LINES\0"u8, "LINES\0"u8, 0); // 00B81098, 00B810A4
            if (lines <= 0) fixed (byte* blank = Blank) text.Assign(blank);
            Span<byte> room = stackalloc byte[LineRoom], name = stackalloc byte[0x40];
            // Not in retail, which believes the file whatever number stands there: no more lines than the box has letters.
            for (int i = 0; i < Math.Min(lines, MostLetters); i++)
            {
                TextBC.Untouched60 = false;
                int length = ini.GetString(Section(name, i), "TEXT\0"u8, "\0"u8, room); // 00B81084
                Append(ref text, room[..length], "/:,"u8, ";"u8); // 005AC750 (00B810D0, 00B810D4)
                if (i < lines - 1) text.Append(1, (byte)'\n'); // 00B70824
            }
        }
        TextBC.SetText(in text);
        TextBC.FollowSlider();
        text.Destruct();
    }

    // 005AC0D0 (raw): the page into its file, unless it is still "<blank>". What the file has beside it stays, lines that are no longer there too.
    private void KeepPage()
    {
        if (TextBC is null) return;
        TextBC.GetText(out var text);
        var rest = text.Span;
        if (!rest.SequenceEqual(Blank[..^1]) && EnbIniClass.WritingFiles is { } files)
        {
            using var ini = new EnbIniClass();
            ini.LoadFile(EnbGameFiles.Factory, FileName);
            int lines = rest.Count((byte)'\n') + 1;
            Span<byte> number = stackalloc byte[0x10], name = stackalloc byte[0x40];
            var count = new EnbCrtSnprintf(number, "%d"u8);
            count.Int(lines);
            count.End();
            ini.PutString("NUM_LINES\0"u8, "LINES\0"u8, number); // 009CA150
            EnbHeapString line = default;
            line.Construct();
            for (int i = 0; i < lines; i++)
            {
                int end = rest.IndexOf((byte)'\n');
                line.Erase(0, EnbHeapString.Npos);
                Append(ref line, end < 0 ? rest : rest[..end], ";"u8, "/:,"u8); // 005AC580
                ini.PutString(Section(name, i), "TEXT\0"u8, new ReadOnlySpan<byte>(line.CStr(), (int)line.Length + 1));
                if (end >= 0) rest = rest[(end + 1)..];
            }
            line.Destruct();
            ini.Save(files, FileName);
        }
        text.Destruct();
    }

    // The text with each of the one written as the other (005AC930).
    private static void Append(ref EnbHeapString to, ReadOnlySpan<byte> text, ReadOnlySpan<byte> each, ReadOnlySpan<byte> with)
    {
        while (text.Length > 0)
        {
            int at = text.IndexOf(each);
            var plain = at < 0 ? text : text[..at];
            if (plain.Length > 0) fixed (byte* p = plain) to.Append(p, (uint)plain.Length);
            if (at < 0) return;
            fixed (byte* p = with) to.Append(p, (uint)with.Length);
            text = text[(at + each.Length)..];
        }
    }
}
