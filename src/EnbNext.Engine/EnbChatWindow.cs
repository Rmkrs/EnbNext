using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>ChatWindowInterfaceEvent (type descriptor 00B7D4B0): what the player did in the chat window; sent on <see cref="EnbSignalMap.Windows"/> with the window's key. Type: +0x4.</summary>
public struct EnbChatWindowEvent
{
    /// <summary>+0: 1 = the button that says where a line goes.</summary>
    public int What;
}

/// <summary>The window of the chat (0xE8 bytes, vtable 00AF0390; ui_chat_window.cpp 0056F420..00571F00): one or two rectangles of lines with a slider each, the line the player types in with its caret, and the button
/// that says where it goes. What was said and the typed line are the panel's. Only <see cref="EnbSplitChatWindow"/> is made. Not called: 00571810, 005719A0. Type: +0xE8.</summary>
public abstract unsafe class EnbChatWindow : EnbChatPanelBase
{
    /// <summary>00B7D76C: ui_chat_window.cpp.</summary>
    private const uint File = 0x00B7D76C;
    /// <summary>The numbers of its gadgets; the sliders have the ones from 8 on.</summary>
    private const int DestinationId = 1, PageUpId = 2, PageDownId = 3, UpId = 4, DownId = 5, ToggleId = 6, InputId = 7, SliderId = 8;
    /// <summary>The most messages a rectangle keeps.</summary>
    private const uint MostLines = 100;

    /// <summary>A rectangle with lines (0x1C bytes).</summary>
    internal sealed class Pane
    {
        /// <summary>+0x00: left, top, right, bottom.</summary>
        public Vector4 Rectangle00;
        /// <summary>+0x10 / +0x14: the bones at two of its corners.</summary>
        public int TopLeft10, BottomRight14;
        /// <summary>+0x18.</summary>
        public EnbChatLines Lines18 = null!;
        /// <summary>The slider, which the window's list has.</summary>
        public EnbSliderGadget Slider = null!;
    }

    /// <summary>+0xA0: what was said last, the panel's.</summary>
    private readonly EnbChatLog? _logA0;
    /// <summary>+0xA4: the line that is typed, the panel's.</summary>
    private EnbChatGadget? _inputA4;
    /// <summary>+0xA8: the rectangles.</summary>
    private Pane[] _panesA8 = [];
    internal ReadOnlySpan<Pane> PanesA8 => _panesA8;
    /// <summary>+0xB8: the text of the typed line, counted.</summary>
    internal EnbInterfaceTextElementRenderObj? TextB8 { get; private set; }
    /// <summary>+0xBC..+0xC8: its rectangle, and +0xCC / +0xD0 its bones "chat_vp_tl" and "chat_vp_br".</summary>
    private Vector4 _rectangleBC;
    /// <summary>+0xC8: the lines over the picture stand on it (<see cref="EnbLineDisplay"/>).</summary>
    internal float LowerEdgeC8 => _rectangleBC.W;
    private int _topLeftCC, _bottomRightD0;
    /// <summary>+0xD4: the part "TEXTBOX" behind it, counted.</summary>
    internal EnbRenderObjClass? BoxD4 { get; private set; }
    /// <summary>+0xD8: the caret, counted.</summary>
    internal EnbRect3DOwnedRenderObj? CaretD8 { get; private set; }
    /// <summary>+0xDC: the button on "DEST_BOX", the window's own; its list has it borrowed.</summary>
    internal EnbUiButtonGadget? DestinationDC { get; private set; }
    /// <summary>+0xE0: its text, counted.</summary>
    internal EnbInterfaceTextElementRenderObj? DestinationTextE0 { get; private set; }
    /// <summary>+0xE4: only the typed line is seen.</summary>
    public bool HiddenE4 { get; private set; }

    /// <summary>0056F420(client, what was said, the typed line) (RET 0xC).</summary>
    protected EnbChatWindow(IEnbInterfaceClient? client, EnbChatLog? log, EnbChatGadget? input, uint size) : base(client, size)
    {
        _logA0 = log;
        _inputA4 = input;
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_chat.ini\0"u8); // 00B7D738
    }

    /// <summary>vt+0 0056F530 -&gt; 0056F560.</summary>
    protected override void Destruct()
    {
        Gadgets64.Remove(_inputA4);
        _inputA4 = null;
        if (DestinationDC is not null) EnbGadget.Destroy(DestinationDC);
        DestinationDC = null;
        foreach (var pane in _panesA8) pane.Lines18.Destruct();
        _panesA8 = [];
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, "fc_chat.ini\0"u8);
        DestinationTextE0?.ReleaseRef();
        DestinationTextE0 = null;
        CaretD8?.ReleaseRef();
        CaretD8 = null;
        BoxD4?.ReleaseRef();
        BoxD4 = null;
        TextB8?.ReleaseRef();
        TextB8 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 0056F780: the text of the typed line and its caret; without a model reported ("!InterfaceMesh" 00B7D754, line 0x77).</summary>
    public override void Load()
    {
        if (Model84 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D754, File, 0x77);
            return;
        }
        TextB8 = new EnbInterfaceTextElementRenderObj("Chat_Line\0"u8, null, null); // 00B7D748
        TextB8.SetStaticSortLevel(10);
        CaretD8 = new EnbRect3DOwnedRenderObj(this);
        CaretD8.SetStaticSortLevel(9);
        Gadgets64.Add(_inputA4, InputId, View48, true, true);
        ShowInput(false, true);
    }

    /// <summary>vt+0x98 0056F9F0(name, layout file) (RET 8): the model, then its parts for the typed line and the button with its text. A part that is not there: no button, asserted (line 0xA3).</summary>
    protected override bool LoadModel(ReadOnlySpan<byte> name, ReadOnlySpan<byte> file)
    {
        if (!LoadPanelModel(name, file)) return false;
        DestinationTextE0 = new EnbInterfaceTextElementRenderObj("Chat_Dest_Bttn\0"u8, null, null); // 00B7D7DC
        _topLeftCC = Model84!.GetBoneIndex("chat_vp_tl");
        _bottomRightD0 = Model84.GetBoneIndex("chat_vp_br");
        BoxD4 = Model84.GetSubObjectByName("TEXTBOX");
        if (Model84.GetSubObjectByName("DEST_BOX") is not { } part)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0xA3);
            return true;
        }
        DestinationDC = new EnbUiButtonGadget(part, 0x55, 3);
        Gadgets64.Add(DestinationDC, DestinationId, View48, true, true);
        Model84.AddSubObjectToBone(DestinationTextE0, Model84.GetSubObjectBoneIndex(part));
        DestinationDC.SetTextElement(DestinationTextE0);
        part.ReleaseRef();
        return true;
    }

    /// <summary>vt+0xA0 0056FD30(count) (RET 4; raw): so many rectangles, each with its slider, its style and its bones "vp0_tl", "vp0_br" and so on; then what was said last, from the oldest, each in its own.</summary>
    protected void SetPanes(int count)
    {
        if (_panesA8.Length != 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D83C, File, 0xAD);
            return;
        }
        var panes = new Pane[count];
        for (int i = 0; i < count; i++)
        {
            var pane = panes[i] = new Pane { Slider = AddSlider(i + SliderId, false) };
            pane.Slider.Attach(Model84, false, i);
            pane.Lines18 = new EnbChatLines(pane.Slider, MostLines, Math.Min(i, 1));
            pane.TopLeft10 = Model84!.GetBoneIndex($"vp{i}_tl");
            if (pane.TopLeft10 == 0) EnbRetailReport.ReportAssertionFailure(0x00B7D81C, File, 0xC4);
            pane.BottomRight14 = Model84.GetBoneIndex($"vp{i}_br");
            if (pane.BottomRight14 == 0) EnbRetailReport.ReportAssertionFailure(0x00B7D7FC, File, 0xC8);
        }
        _panesA8 = panes;
        Layout();
        var log = _logA0!;
        log.SetWindows(count);
        for (uint i = 0; ; i++)
        {
            ref readonly var text = ref log.FromOldest(i, out int kind, out int window);
            if (text.Length == 0) break;
            if (window < 0) continue;
            if ((uint)window >= (uint)count) EnbRetailReport.ReportFailIfTriggered(0x00B7D7F0, File, 0xDC);
            else panes[window].Lines18.AddAtEnd(ColourOf(kind), in text);
        }
        ShowAll();
    }

    // In line at both places (alone it is 005719A0): the player's colour of a kind; white, with its report, without a client.
    private Vector3 ColourOf(int kind)
    {
        if (Client40 is null) EnbRetailReport.ReportFailIfTriggered(0x00B76408, File, 0x264);
        else if (Client40.GetSClient() is { } sclient) return sclient.GetChatColour(kind);
        else EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x267);
        return Vector3.One;
    }

    /// <summary>vt+0x58 005701C0.</summary>
    public override void Open()
    {
        _inputA4!.SetEnabled(true);
        if (DestinationDC!.IsEnabled())
        {
            ShowInput(true, true);
            StepInput(true);
        }
        OpenPanel();
    }

    /// <summary>vt+0x5C 00570210.</summary>
    public override void Close()
    {
        _inputA4!.SetEnabled(false);
        if (TextB8!.PeekScene() is not null) TextB8.RemoveFromScene();
        CaretD8!.Hide();
        CloseBase();
    }

    /// <summary>vt+0x7C 00570260(view, open) (RET 8): the lines go into its scene.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        SetViewBase(view, open);
        foreach (var pane in _panesA8) pane.Lines18.SetScene(Scene44);
    }

    /// <summary>vt+0x60 00570340.</summary>
    public override void Step() => StepLines();

    /// <summary>00570340.</summary>
    protected void StepLines()
    {
        StepInput(false);
        foreach (var pane in _panesA8) pane.Lines18.Step();
    }

    /// <summary>vt+0x68 00570390(id) (RET 4): the keys move the first rectangle, a slider its own.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case DestinationId:
                var pressed = new EnbChatWindowEvent { What = 1 };
                EnbSignalMap.Windows.Emit(Key, this, ref pressed);
                break; // retail goes on: a number below the sliders' is none of them
            case PageUpId or PageDownId when Client40?.GetSClient() is EnbSClient { OwnChatKeys: { } own }: own.ScrollPages(id == PageUpId ? 1 : -1); return true;
            case UpId or DownId when Client40?.GetSClient() is EnbSClient { OwnChatKeys: { } own }: own.ScrollLines(id == UpId ? 1 : -1); return true;
            case ToggleId when Client40?.GetSClient() is EnbSClient { OwnChatKeys: { } own }: own.ToggleHidden(); return true;
            case PageUpId: ScrollPages(1, 0); return true;
            case PageDownId: ScrollPages(-1, 0); return true;
            case UpId: Scroll(1, 0); return true;
            case DownId: Scroll(-1, 0); return true;
            case ToggleId: ToggleHidden(); return true;
        }
        uint pane = unchecked((uint)id - SliderId);
        if (pane > (uint)_panesA8.Length) return false;
        if (pane == (uint)_panesA8.Length) EnbRetailReport.ReportFailIfTriggered(0x00B7D7F0, File, 0x13D);
        else _panesA8[pane].Lines18.SliderMoved();
        return true;
    }

    private static ReadOnlySpan<byte> KeyName(int id) => id switch
    {
        PageUpId => "Chat Page Up"u8, // 00B7D8AC
        PageDownId => "Chat Page Down"u8, // 00B7D898
        UpId => "Scroll Chat Up"u8, // 00B7D884
        DownId => "Scroll Chat Down"u8, // 00B7D870
        _ => "Toggle Chat Window"u8, // 00B7D858
    };

    /// <summary>vt+0x70 00570510(keys) (RET 4); none: reported ("!manager" 00B7D218, line 0x14B).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x14B);
        else for (int id = PageUpId; id <= ToggleId; id++) keys.AddKeys(Keys4C, KeyName(id), id);
    }

    /// <summary>vt+0x74 005708F0(keys) (RET 4); none: line 0x157.</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x157);
        else for (int id = PageUpId; id <= ToggleId; id++) keys.RemoveKeys(Keys4C, KeyName(id));
    }

    // 00571A70, in line in 00570CD0 and 00570E40.
    private Vector4 RectangleOf(int topLeft, int bottomRight)
    {
        var from = Model84!.GetBoneTransform(topLeft);
        var to = Model84.GetBoneTransform(bottomRight);
        return new Vector4(from.M14, from.M24, to.M14, to.M24);
    }

    /// <summary>vt+0xA4 00570CD0 (raw): the rectangles where the bones are now.</summary>
    protected void Layout()
    {
        _rectangleBC = RectangleOf(_topLeftCC, _bottomRightD0);
        StepInput(true);
        foreach (var pane in _panesA8)
        {
            pane.Rectangle00 = RectangleOf(pane.TopLeft10, pane.BottomRight14);
            pane.Lines18.SetRectangle(pane.Rectangle00);
        }
    }

    /// <summary>vt+0xCC 00570E40: all lines are seen.</summary>
    private void ShowAll()
    {
        _rectangleBC = RectangleOf(_topLeftCC, _bottomRightD0);
        StepInput(true);
        foreach (var pane in _panesA8) pane.Lines18.SetHidden(false);
    }

    /// <summary>00570F20: the player types.</summary>
    public bool IsTyping => _inputA4 is { Active3C: true };

    /// <summary>vt+0xAC 00570F50(to the target) (RET 4): the player begins to type (<see cref="EnbChatGadget.Open"/>).</summary>
    public void OpenInput(bool toTarget)
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _inputA4!.Open(toTarget);
            if (TextB8!.PeekScene() is null) TextB8.AddToScene(Scene44!);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0xB0 00570FF0 (raw): the message that came last, in its rectangle.</summary>
    public void ShowNewest()
    {
        if (_logA0 is not { } log)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D8C0, File, 0x196);
            return;
        }
        ref readonly var text = ref log.FromNewest(0, out int kind, out int window);
        if (window < 0) return;
        if ((uint)window >= (uint)_panesA8.Length) EnbRetailReport.ReportFailIfTriggered(0x00B7D7F0, File, 0x19F);
        else _panesA8[window].Lines18.Add(ColourOf(kind), in text);
    }

    /// <summary>vt+0xB4 00571170(text) (RET 4): what stands on the button.</summary>
    public void SetDestination(ReadOnlySpan<byte> text)
    {
        if (DestinationTextE0 is null) EnbRetailReport.ReportFailIfTriggered(0x00B7D8D0, File, 0x1A9);
        else DestinationTextE0.SetTextWidgetText(text, 0);
    }

    /// <summary>vt+0xB8 005711C0(command) (RET 4): <see cref="EnbChatLines.Command"/> for every rectangle; false always.</summary>
    public bool Command(ReadOnlySpan<byte> command)
    {
        foreach (var pane in _panesA8) pane.Lines18.Command(command);
        return false;
    }

    /// <summary>vt+0xA8 00571210: only the typed line is seen, or all again.</summary>
    public virtual void ToggleHidden() => ToggleLines();

    /// <summary>00571210.</summary>
    protected void ToggleLines()
    {
        HiddenE4 = !HiddenE4;
        HidePart("NEW_FRAME01");
        HidePart("center bar");
        for (int i = 0; i < _panesA8.Length; i++)
        {
            _panesA8[i].Lines18.SetHidden(HiddenE4);
            HidePart($"bar_cargo{i:00}");
        }
    }

    private void HidePart(string name)
    {
        if (Model84!.GetSubObjectByName(name) is not { } part) return;
        part.SetHidden(HiddenE4);
        part.ReleaseRef();
    }

    /// <summary>00571430: the player chose another font.</summary>
    public void FontChanged()
    {
        foreach (var pane in _panesA8) pane.Lines18.FontChanged();
    }

    /// <summary>vt+0xBC 00571860 and vt+0xC0 005718B0(lines, rectangle) (RET 8): up, or down.</summary>
    public void Scroll(int lines, uint pane)
    {
        if (pane < (uint)_panesA8.Length) _panesA8[pane].Lines18.Scroll(lines);
    }

    /// <summary>vt+0xC4 00571900 and vt+0xC8 00571950(pages, rectangle) (RET 8).</summary>
    public void ScrollPages(int pages, uint pane)
    {
        if (pane < (uint)_panesA8.Length) _panesA8[pane].Lines18.Scroll((int)_panesA8[pane].Lines18.Page48 * pages);
    }

    /// <summary>00571470(always) (RET 4; raw): what is typed is seen while the player types: as much of it as fits, with the cursor in it, and the caret.</summary>
    private void StepInput(bool always)
    {
        if (_inputA4 is not { } input) return;
        ShowInput(input.Active3C, false);
        if (!input.Active3C) return;
        bool changed = input.Changed38;
        input.Changed38 = false;
        if (!changed && !always) return;
        byte* text = stackalloc byte[0x200];
        int cursor = 0;
        bool insert = false;
        input.GetText(text, 0x200, &cursor, &insert);
        int width = (int)EnbX87.Ftol(_rectangleBC.Z - _rectangleBC.X);
        byte* shown = Fit(text, width, TextB8!.Font!, ref cursor);
        TextB8.SetTextWidgetText(new ReadOnlySpan<byte>(shown, EnbStringEditor.StrLen(shown) + 1), 0);
        TextB8.SetPosition(new Vector3(_rectangleBC.X, (_rectangleBC.Y - _rectangleBC.W) * 0.5f + _rectangleBC.W, 0f));
        CaretD8!.Place(TextB8, cursor, insert, false);
    }

    /// <summary>006AB190(text, width, font, cursor) (cdecl; raw): the part of a text that fits: first the end goes, as far as the cursor, then the begin, and the cursor with it. A width of 0 or less is reported
    /// (00B918FC, line 0x21D) and is 1.</summary>
    internal static byte* Fit(byte* text, float width, EnbInterfaceFont font, ref int cursor)
    {
        if (!(width > 0f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B918FC, 0x00B91874, 0x21D);
            width = 1f;
        }
        int end = EnbStringEditor.StrLen(text);
        float wide = font.ScreenTextWidth(new ReadOnlySpan<byte>(text, end + 1), 640f);
        if (!(wide > width)) return text;
        for (end--; cursor < end;)
        {
            wide -= font.ScreenCharWidth(text[end--], 640f);
            if (!(wide > width)) break;
        }
        text[end + 1] = 0;
        // Retail does not look for the end of the text here; a width that nothing fits leaves the empty text.
        while (wide > width && *text != 0)
        {
            wide -= font.ScreenCharWidth(*text++, 640f);
            cursor--;
        }
        if (cursor < 0) EnbRetailReport.ReportAssertionFailure(0x00B918F0, 0x00B91874, 0x234);
        return text;
    }

    /// <summary>005715F0(on, always) (RET 8; raw): the button, the box, the text and the caret of the typed line.</summary>
    private void ShowInput(bool on, bool always)
    {
        if (DestinationDC is not { } button || (on == button.IsEnabled() && !always)) return;
        if (!on)
        {
            button.SetEnabled(false);
            button.SetHidden(true);
            if (TextB8!.PeekScene() is not null) TextB8.RemoveFromScene();
            BoxD4?.SetHidden(true);
            CaretD8!.SetCaretScene(null);
            return;
        }
        if (Scene44 is not { } scene) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            button.SetEnabled(true);
            button.SetHidden(false);
            if (TextB8!.PeekScene() is null) TextB8.AddToScene(scene);
            BoxD4?.SetHidden(false);
            CaretD8!.SetCaretScene(scene);
        }
        finally { sort.Close(); }
    }
}

/// <summary>The chat window as it is made (0x120 bytes, vtable 00AF052C; ui_chat_window_split.cpp 00571F00..005734D0): with one rectangle, or two beside or above each other. Its height and where it is parted are frames of
/// two animations of its model; the player drags them, a click with the right button takes the size of the default and back. The options keep both. Type: +0x120.</summary>
public sealed unsafe class EnbSplitChatWindow : EnbChatWindow
{
    /// <summary>00B7D9B0: ui_chat_window_split.cpp.</summary>
    private const uint File = 0x00B7D9B0;
    private const int SizeId = 0x65, SplitId = 0x66;

    /// <summary>+0xE8: 0 one, 1 two beside each other, 2 two above each other.</summary>
    public readonly int KindE8;
    /// <summary>+0xEC: the two animations as one, +0xF0 the height and +0x104 the place it is parted at.</summary>
    private EnbHAnimComboClass? _animationEC;
    private EnbHAnimComboEntry? _heightF0, _parting104;
    /// <summary>+0xF4 / +0x108: the corners the player drags, the window's own.</summary>
    internal EnbResizeGadget? HeightF4 { get; private set; }
    internal EnbResizeGadget? Parting108 { get; private set; }
    /// <summary>+0xF8 the height, +0xFC the one before the default, +0x100 the most.</summary>
    internal uint SizeF8 { get; private set; } = uint.MaxValue;
    private uint _sizeBeforeFC, _mostSize100;
    /// <summary>+0x10C where it is parted, +0x110 before the default, +0x114 the most.</summary>
    internal uint Split10C { get; private set; } = uint.MaxValue;
    private uint _splitBefore110, _mostSplit114;

    /// <summary>00571F00(client, what was said, the typed line, kind) (RET 0x10).</summary>
    public EnbSplitChatWindow(EnbSClient client, EnbChatLog? log, EnbChatGadget? input, int kind) : base(client, log, input, 0x120)
    {
        KindE8 = kind;
        Options = client.Options;
    }

    // 00B7D938: the models. +0x11C: the options, with "Size" (00B79044) and "Split" (00B7D9A8) behind them.
    private string ModelName => KindE8 switch { 1 => "tsi05d", 2 => "tsi05e", _ => "tsi05f" };
    private ReadOnlySpan<byte> SizeOption => KindE8 switch { 1 => "ChatWinSplit_VertSize"u8, 2 => "ChatWinSplit_HorzSize"u8, _ => "ChatWinSplit_NoneSize"u8 };
    private ReadOnlySpan<byte> SplitOption => KindE8 switch { 1 => "ChatWinSplit_VertSplit"u8, 2 => "ChatWinSplit_HorzSplit"u8, _ => "ChatWinSplit_NoneSplit"u8 };
    // g_OptionsManager.
    private EnbOptionsManager? Options { get; }

    /// <summary>vt+0 00572010 -&gt; 00572040: the sizes into the options, the animations, the corners.</summary>
    protected override void Destruct()
    {
        Keep(SizeOption, SizeF8, 0x58);
        Keep(SplitOption, Split10C, 0x61);
        _animationEC?.ClearEntries();
        _animationEC?.Destroy();
        _animationEC = null;
        Free(ref _parting104);
        EnbGadget.Destroy(Parting108);
        Parting108 = null;
        Free(ref _heightF0);
        EnbGadget.Destroy(HeightF4);
        HeightF4 = null;
        base.Destruct();
    }

    // 00931410, and back to the free entries.
    private static void Free(ref EnbHAnimComboEntry? entry)
    {
        if (entry is null) return;
        entry.Release();
        EnbHAnimComboEntryPool.Free(entry);
        entry = null;
    }

    private void Keep(ReadOnlySpan<byte> name, uint value, int line)
    {
        var option = Options != null ? Options.FindInteger(name) : null;
        if (option == null) EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, line);
        else option->Value = (int)value;
    }

    /// <summary>vt+0x54 005723B0 (raw from 0057283B): the model, its two animations, the corners with their bounds; then the sizes of the options and the rectangles.</summary>
    public override void Load()
    {
        string name = ModelName;
        if (!LoadModel(Encoding.Latin1.GetBytes(name + "\0"), default)) return;
        base.Load();
        _animationEC = new EnbHAnimComboClass();
        _parting104 = EnbHAnimComboEntryPool.Allocate(true);
        _heightF0 = EnbHAnimComboEntryPool.Allocate(true);
        _heightF0!.Anim = GetAnimation($"{name}.{name}-1", 0x81);
        _parting104!.Anim = GetAnimation($"{name}.{name}-2", 0x88);
        HeightF4 = MakeCorner("GIZMO_HORIZ01", SizeId, "Resize\0"u8);
        // With one rectangle the second corner has no part.
        Parting108 = MakeCorner(KindE8 == 0 ? null : "GIZMO_HORIZ", SplitId, KindE8 switch { 1 => "ChatWinSplit_Vert\0"u8, 2 => "ChatWinSplit_Horz\0"u8, _ => "ChatWinSplit_None\0"u8 });
        if (_heightF0.Anim is null || _parting104.Anim is null) return; // retail ends the client there
        _heightF0.BuildDefaultPivotMap();
        _parting104.BuildDefaultPivotMap();
        _mostSize100 = (uint)Math.Min(_heightF0.Anim.GetNumFrames(), 0x168);
        _mostSplit114 = (uint)_parting104.Anim.GetNumFrames();
        SetSizes(0, 0);
        HeightF4.StartHere();
        Parting108.StartHere();
        HeightF4.MostWidth78 = 0f;
        HeightF4.MostHeight7C = _mostSize100 - 1;
        if (KindE8 == 1)
        {
            Parting108.LeastHeight74 = 0f;
            Parting108.LeastWidth70 = (float)(_mostSplit114 * 0.1); // 00AF0638
            Parting108.MostHeight7C = 0f;
            Parting108.MostWidth78 = (float)(_mostSplit114 * 0.9); // 00AF0628
            _splitBefore110 = (uint)EnbX87.Ftol((float)(_mostSplit114 * 0.9));
        }
        else if (KindE8 == 2)
        {
            Parting108.MostWidth78 = 0f;
            Parting108.MostHeight7C = _mostSplit114 - 1;
        }
        SetSizes((uint)(Options?.GetInteger(SizeOption) ?? 0), (uint)(Options?.GetInteger(SplitOption) ?? 0));
        SetPanes(KindE8 != 0 ? 2 : 1);
    }

    private static EnbHAnimClass? GetAnimation(string name, int line)
    {
        var animation = EnbW3DAssetManager.Instance!.GetHAnim(name);
        if (animation is null) EnbRetailReport.ReportAssertionFailure(0x00B712E0, File, line);
        return animation;
    }

    private EnbResizeGadget MakeCorner(string? name, int id, ReadOnlySpan<byte> tooltip)
    {
        var part = name is null ? null : Model84!.GetSubObjectByName(name);
        if (part is not null) EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        var corner = new EnbResizeGadget(part);
        corner.SetLocalizedTooltip("UI_CHAT_WINDOW_SPLIT\0"u8, tooltip); // 00B7DA00
        Gadgets64.Add(corner, id, View48, true, true);
        part?.ReleaseRef();
        return corner;
    }

    /// <summary>vt+0x60 00572E20 (raw): what the player drags.</summary>
    public override void Step()
    {
        if (HeightF4!.Held88) SetSizes((uint)EnbX87.Ftol(HeightF4.Height6C), Split10C);
        if (Parting108!.Held88)
        {
            if (KindE8 == 1) SetSizes(SizeF8, (uint)EnbX87.Ftol(Parting108.Width68));
            else if (KindE8 == 2)
            {
                uint split = (uint)EnbX87.Ftol(Parting108.Height6C);
                SetSizes(SizeF8 - Split10C + split, split);
            }
        }
        StepLines();
    }

    /// <summary>vt+0x68 00572EE0(id) (RET 4): the right button on a corner: the default, and with the default the size before it.</summary>
    public override bool OnAction(int id)
    {
        if (id == SizeId)
        {
            if ((EnbGadget.EventFlags & 0x10) == 0) return true;
            uint size = DefaultOf(SizeOption);
            if (SizeF8 == size) size = _sizeBeforeFC;
            else _sizeBeforeFC = SizeF8;
            SetSizes(size, Split10C);
            return true;
        }
        if (id == SplitId)
        {
            if ((EnbGadget.EventFlags & 0x10) == 0) return true;
            uint split = DefaultOf(SplitOption);
            if (Split10C == split) split = _splitBefore110;
            else _splitBefore110 = Split10C;
            SetSizes(SizeF8, split);
            return true;
        }
        return base.OnAction(id);
    }

    // 007F98B0.
    private uint DefaultOf(ReadOnlySpan<byte> name)
    {
        var option = Options != null ? Options.FindInteger(name) : null;
        return option != null ? (uint)option->Default : 0;
    }

    /// <summary>vt+0xA8 00573220: the corners go with the lines.</summary>
    public override void ToggleHidden()
    {
        ToggleLines();
        HeightF4!.SetEnabled(!HiddenE4);
        if (KindE8 != 0) Parting108!.SetEnabled(!HiddenE4);
    }

    /// <summary>005732A0(size, split) (RET 8; raw): both within their bounds (with two above each other it is parted within its height); another one moves the model, and the rectangles with it. Before the model is there:
    /// reported ("!AnimCombo" 00B7DA38, line 0x14B).</summary>
    private void SetSizes(uint size, uint split)
    {
        if (_animationEC is not { } animation)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7DA38, File, 0x14B);
            return;
        }
        size = Math.Min(size, _mostSize100);
        split = Math.Min(split, KindE8 == 2 ? size : _mostSplit114);
        if (SizeF8 == size && Split10C == split) return;
        SizeF8 = size;
        Split10C = split;
        animation.ClearEntries();
        Add(animation, _heightF0!, size);
        if (KindE8 != 0) Add(animation, _parting104!, split);
        Model84!.SetAnimation(animation);
        Model84.UpdateSubObjectTransforms();
        Layout();
    }

    private static void Add(EnbHAnimComboClass animation, EnbHAnimComboEntry entry, uint frame)
    {
        entry.PrevFrame = entry.Frame;
        entry.Frame = frame;
        animation.Add(entry);
    }
}
