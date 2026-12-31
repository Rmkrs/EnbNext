using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A field of several lines the player writes in (0xBC bytes, vtable 00AFB3D4; gd_text_editor.cpp): a petition's text (005AB030, 005D4890). Its lines are text elements on the
/// window's object, as many as its box holds; a slider goes over the rest. While it is active it holds the left button. Managed: the lines and the caret are counted render objects. Type:
/// +0xBC.</summary>
public unsafe class EnbTextEditorGadget : EnbRenderObjectGadget
{
    /// <summary>00B8D6FC: gd_text_editor.cpp.</summary>
    private const uint File = 0x00B8D6FC;
    /// <summary>00B08CC4: the edited text's flags.</summary>
    private const uint EditorFlags = 0x2C0;

    /// <summary>+0x60: it still shows what it was made with; the first time the player goes into it, that goes away.</summary>
    public bool Untouched60 = true;
    /// <summary>+0x64: the text, on the retail heap.</summary>
    public EnbStringEditor* Editor64;
    /// <summary>+0x68: the name of the lines' style.</summary>
    public EnbHeapString Style68;
    /// <summary>+0x78: the lines, each counted.</summary>
    public readonly EnbStdVector<EnbInterfaceTextElementRenderObj> Lines78 = new();
    /// <summary>+0x88: the text in lines.</summary>
    public EnbTextWrap? Wrap88;
    /// <summary>+0x8C: the caret.</summary>
    public EnbRect3DOwnedRenderObj? Caret8C;
    /// <summary>+0x90: the text's line that the first one shows, +0x94 how many it has.</summary>
    public int First90, Count94;
    /// <summary>+0x98 / +0x9C: the cursor.</summary>
    public int CursorLine98, CursorColumn9C;
    /// <summary>+0xA0: the lines' width, in whole pixels of the 640 x 480 screen.</summary>
    public int Width_A0;
    /// <summary>+0xA4: the slider, or none; the window's.</summary>
    public EnbSliderGadget? Slider_A4;
    /// <summary>+0xA8: the key repeat before it was active.</summary>
    public bool Repeat_A8;
    /// <summary>+0xA9: the slider is or was held since the last event.</summary>
    public bool SliderHeld_A9;
    /// <summary>+0xAC / +0xB0: a line's height, and the width of a line without a text.</summary>
    public float LineHeight_AC, EmptyWidth_B0;
    /// <summary>+0xB8: the client, whose question stands in front of it (set by the window).</summary>
    public IEnbInterfaceClient? Client_B8;

    /// <summary>00671790(window, object, style name, slider, max length, text) (RET 0x18): the events 0x105, no flash, in the first sort group far in front, the slider one before it.</summary>
    public EnbTextEditorGadget(IEnbLocalInterfaceOwner? window, EnbRenderObjClass? area, byte* styleName, EnbSliderGadget? slider, int maxLength, byte* text) : base(null, 0x105)
    {
        Style68.Construct();
        Style68.Assign(styleName);
        Slider_A4 = slider;
        Flags5C &= 0xF7;
        SetSort(-1001);
        SetFirstSortGroup(true);
        slider?.SetSortFrom(-1, this);
        Caret8C = new EnbRect3DOwnedRenderObj(window);
        Editor64 = EnbStringEditor.Construct(EnbRetailHeap.AllocateMemory<EnbStringEditor>(), maxLength, text, EditorFlags, null);
        Wrap88 = new EnbTextWrap { Backslash24 = false, TrimsLast25 = false, Trims26 = false };
        SetArea(area);
    }

    /// <summary>vt+0 00671B00 -&gt; 00671B30: no object, the text, the lines of it, the slider forgotten, the caret, the style's name, the base's.</summary>
    protected override void Destruct()
    {
        SetArea(null);
        Editor64->Destruct();
        EnbRetailHeap.FreeMemory(Editor64);
        Editor64 = null;
        Wrap88!.Destruct();
        Wrap88 = null;
        Slider_A4 = null;
        Caret8C?.ReleaseRef();
        Caret8C = null;
        Style68.Destruct();
        base.Destruct();
    }

    /// <summary>vt+0x94 00671CB0(object) (RET 4; raw).</summary>
    public override void SetObject(EnbRenderObjClass? robj) => SetArea(robj);

    // The old lines out of their scene and released. For an object: a line on the outermost one that holds it gives the height (rounded up by floor(h + 1)); as many as the
    // box is high, at least the one, each a line further down (a 480th of the height, times 480).
    private void SetArea(EnbRenderObjClass? robj)
    {
        for (int i = 0; i < Lines78.Count; i++)
        {
            Lines78[i].RemoveFromScene();
            Lines78[i].ReleaseRef();
        }
        Lines78.Erase(0, Lines78.Count);
        base.SetObject(robj);
        if (Object30 is null) return;
        var top = Object30.GetContainer() ?? Object30;
        var line = NewLine(top);
        Lines78.PushBack(line);
        Wrap88!.Font28 = line.Font;
        line.ClipSize(out float width, out float height);
        height = (float)Math.Floor((double)(height + 1f));
        LineHeight_AC = height;
        EmptyWidth_B0 = width;
        ref readonly var box = ref Object30.GetBoundingBox();
        int rows = (int)EnbX87.Ftol((box.Extent.Y + box.Extent.Y) / height);
        Width_A0 = (int)EnbX87.Ftol(box.Extent.X + box.Extent.X);
        height *= 0.0020833334f;
        float down = 0f;
        line.Position47C.X = 0f;
        line.Position47C.Y = 0f;
        for (int i = 1; i < rows; i++)
        {
            line = NewLine(top);
            Lines78.PushBack(line);
            down -= height;
            line.Position47C.X = 0f;
            line.Position47C.Y = down * 480f;
        }
        Refresh(true);
    }

    private EnbInterfaceTextElementRenderObj NewLine(EnbRenderObjClass? top)
        => new(new ReadOnlySpan<byte>(Style68.CStr(), (int)Style68.Length + 1), top, null);

    /// <summary>vt+0x30 006720A0(x, y) (RET 8; raw): not while the slider is held; after that the lines are shown anew.</summary>
    public override bool HitTest(float x, float y)
    {
        if (Slider_A4 is { } slider)
        {
            if (StickyLeft == slider || StickyRight == slider)
            {
                SliderHeld_A9 = true;
                return false;
            }
            if (SliderHeld_A9) Refresh(false);
        }
        return base.HitTest(x, y);
    }

    /// <summary>vt+0x2C 00672120(event, x, y, events) (RET 0x10; raw). Not active: a press puts the cursor there and makes it active. Active: the first event after the slider was held is
    /// dropped. A press on it moves the cursor; a press or a release beside it, or on a button of the client's question, ends it. A key: Escape ends it, the arrows up
    /// and down, the pages, Home and End move the cursor, any other goes to the text.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (StickyLeft != this)
        {
            if ((events & 1) == 0) return false;
            base.OnEvent(ref e, x, y, events);
            Click();
            SetCursorByMouse(x, y);
            Activate();
            return true;
        }
        if (SliderHeld_A9)
        {
            SliderHeld_A9 = false;
            return true;
        }
        bool released = (e.Flags & 0x1000) != 0;
        if (!released) Click();
        if ((events & 0x100) == 0)
        {
            if ((events & 5) == 0) return true;
            base.OnEvent(ref e, x, y, events);
            if (!base.HitTest(x, y) || (Client_B8 is { } client && client.IsQuestionUnderMouse(x, y))) Deactivate();
            else if ((events & 1) != 0) SetCursorByMouse(x, y);
            return true;
        }
        if (!released)
        {
            switch (e.Key)
            {
                case 0x1B: Deactivate(); break;
                case 0x21: PageUp(); break;
                case 0x22: PageDown(); break;
                case 0x23: End(); break;
                case 0x24: Home(); break;
                case 0x26: Up(true); break;
                case 0x28: Down(true); break;
                default:
                    if (Editor64->Key(in e, lines: true)) Refresh(true);
                    break;
            }
        }
        base.OnEvent(ref e, x, y, events);
        return true;
    }

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);

    /// <summary>vt+0x68 006725B0: the button held, and the lines in their active colour.</summary>
    public override bool Capture()
    {
        if (!base.Capture()) return false;
        ShowActive(true);
        return true;
    }

    /// <summary>vt+0x6C 00672680: let go, the lines plain, no caret.</summary>
    public override void ReleaseCapture()
    {
        base.ReleaseCapture();
        ShowActive(false);
        Caret8C!.Hide();
    }

    private void ShowActive(bool on)
    {
        for (int i = 0; i < Lines78.Count; i++) Lines78[i].SetActiveColour(on);
    }

    /// <summary>vt+0x74 00672740: the layer's scene for the caret; the object is the window's.</summary>
    public override void AddToLayer() => Caret8C!.SetCaretScene(Layer38.Scene1C);
    /// <summary>vt+0x78 006727E0.</summary>
    public override void RemoveFromLayer() => Caret8C!.SetCaretScene(null);

    /// <summary>00672870(out): the text; the caller destructs it.</summary>
    public void GetText(out EnbHeapString text)
    {
        byte* copy = Editor64->CopyText(0xFFFFFFFF, null);
        text = default;
        text.Construct();
        text.Assign(copy);
        EnbRetailHeap.FreeMemory(copy);
    }

    /// <summary>006729B0(text) (RET 4; raw): another text, the slider at the beginning. Without a slider retail reads through a null: refused, reported ("!Slider" 00B8D6F0, without a line
    /// of retail's: 0).</summary>
    public void SetText(ref readonly EnbHeapString text)
    {
        Editor64->SetText(in text);
        Refresh(true);
        if (Slider_A4 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D6F0, File, 0);
        else Slider_A4.SetValue(0f, false);
    }

    /// <summary>006729F0(text) (RET 4): at the cursor.</summary>
    public void InsertText(ref readonly EnbHeapString text)
    {
        Touch();
        Editor64->InsertText(in text);
        Refresh(true);
    }

    /// <summary>The text it was made with goes.</summary>
    internal void Touch()
    {
        if (!Untouched60) return;
        Editor64->Clear();
        Untouched60 = false;
    }

    /// <summary>00672A60 (raw): the line the slider stands at is the first one shown. No slider: reported ("!Slider", line 0x169).</summary>
    public void FollowSlider()
    {
        if (Slider_A4 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D6F0, File, 0x169);
            return;
        }
        First90 = (int)EnbX87.Ftol(Slider_A4.Value_D4);
        Refresh(false);
    }

    /// <summary>00672AD0: the slider's place from its bones.</summary>
    public void LayoutSlider() => Slider_A4?.Layout(false);

    /// <summary>00672B00(text changed) (thunk 0040D017, RET 4; raw): after a change the text is cut into lines again, the cursor's line brought into sight and the slider told. Then every
    /// line gets its text, and the caret stands in the cursor's, when that is in sight and this is active.</summary>
    public void Refresh(bool changed)
    {
        int rows = Lines78.Count;
        if (changed)
        {
            byte* text = Editor64->CopyText(0xFFFFFFFF, null);
            Wrap88!.Wrap(text, Width_A0, (uint)(Editor64->Cursor18 - Editor64->Text00));
            EnbRetailHeap.FreeMemory(text);
            (CursorLine98, CursorColumn9C) = (Wrap88.CursorLine18, Wrap88.CursorColumn1C);
            Count94 = Wrap88.LineCount;
            if (Count94 - rows <= 0)
            {
                First90 = 0;
                Slider_A4?.SetRange(0f, 0f, true);
            }
            else
            {
                if (CursorLine98 < First90) First90 = CursorLine98;
                if (CursorLine98 >= First90 + rows) First90 = CursorLine98 - rows + 1;
                if (Slider_A4 is not null)
                {
                    Slider_A4.SetRange(Count94, rows, true);
                    Slider_A4.SetValue(First90, false);
                }
            }
        }
        bool shown = false;
        for (int i = 0, n = First90; i < rows; i++, n++)
        {
            byte* text = Wrap88!.Line(n);
            Lines78[i].SetTextWidgetText(text == null ? default : new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text) + 1), 0);
            if (n != CursorLine98) continue;
            Caret8C!.Place(Lines78[i], CursorColumn9C, Editor64->Insert1C, false);
            shown = true;
        }
        if (!shown || StickyLeft != this) Caret8C!.Hide();
    }

    // strlen of a line; retail reads through a null where the text has no such line, here it is 0 long.
    private int LengthOf(int line)
    {
        byte* text = Wrap88!.Line(line);
        return text == null ? 0 : EnbStringEditor.StrLen(text);
    }

    /// <summary>00672DC0(show) (thunk 00411D56, RET 4; raw): the line above, at the same column or at its end; false in the first line. The line and the column are only read again when it
    /// is shown, so of several steps without that each goes by the same line.</summary>
    public bool Up(bool show)
    {
        bool moves = CursorLine98 != 0;
        if (moves)
        {
            int by = LengthOf(CursorLine98 - 1);
            if (by < CursorColumn9C) by = CursorColumn9C + 1;
            Editor64->MoveCursor(-by);
        }
        if (show) Refresh(true);
        return moves;
    }

    /// <summary>00672E40(show) (thunk 004186C4, RET 4; raw): the line below; false in the last one.</summary>
    public bool Down(bool show)
    {
        bool moves = CursorLine98 + 1 < Count94;
        if (moves)
        {
            int rest = LengthOf(CursorLine98) - CursorColumn9C, next = LengthOf(CursorLine98 + 1);
            Editor64->MoveCursor(CursorColumn9C >= next ? next + rest : CursorColumn9C + rest);
        }
        if (show) Refresh(true);
        return moves;
    }

    /// <summary>00672F00 (raw): a line up for each that is shown. (Without any retail counts from -1 down; here that is none.)</summary>
    public bool PageUp()
    {
        for (int i = Lines78.Count - 1; i > 0; i--) Up(false);
        return Up(true);
    }

    /// <summary>00672FF0.</summary>
    public void PageDown()
    {
        for (int i = Lines78.Count - 1; i > 0; i--) Down(false);
        Down(true);
    }

    /// <summary>00673040 (raw): the beginning of the line, from there the beginning of the text; false when the cursor stands there.</summary>
    public bool Home()
    {
        bool moved;
        if (CursorColumn9C == 0)
        {
            moved = Editor64->SetCursor(0);
            CursorLine98 = 0;
        }
        else
        {
            moved = Editor64->MoveCursor(-CursorColumn9C);
            CursorColumn9C = 0;
        }
        if (moved) Refresh(false);
        return moved;
    }

    /// <summary>006730B0 (raw): before the last character of the line (its space or break), from there the end of the text; false when it does not move.</summary>
    public bool End()
    {
        if (Wrap88!.Line(CursorLine98) == null) return false;
        int by = LengthOf(CursorLine98) - CursorColumn9C - 1;
        if (by == 0)
        {
            if (!Editor64->SetCursor((uint)Editor64->MaxLength08)) return false;
            Refresh(true);
            return true;
        }
        if (!Editor64->MoveCursor(by)) return false;
        CursorColumn9C += by;
        Refresh(false);
        return true;
    }

    /// <summary>00673150 (raw), and the end of 00672120's first press: active when nothing holds the left button: it holds it, keys repeat, the text it was made with goes, and the lines are
    /// those of the slider.</summary>
    public void Activate()
    {
        if (StickyLeft is not null) return;
        if ((EventFlags & 0xF) == 0) EventFlags = 1;
        Capture();
        Repeat_A8 = EnbInputHandlers.SetKeyRepeat(true);
        Touch();
        Refresh(true);
        FollowSlider();
    }

    /// <summary>00673240: active no more.</summary>
    public void Deactivate()
    {
        if (StickyLeft != this) return;
        ReleaseCapture();
        EnbInputHandlers.SetKeyRepeat(Repeat_A8);
    }

    /// <summary>00673280.</summary>
    public bool IsActive => StickyLeft == this;

    /// <summary>006732A0 (raw): active, whoever holds the buttons; false when it was already.</summary>
    public bool TakeOver()
    {
        if (StickyLeft == this) return false;
        EventFlags = 1;
        ReleaseAllCaptures();
        Capture();
        Repeat_A8 = EnbInputHandlers.SetKeyRepeat(true);
        return true;
    }

    /// <summary>006732F0(x, y) (thunk 0040A673, RET 8; raw): the line under the mouse and the column whose text reaches it: a text element made for it is filled with one character more
    /// each time. The last character of a line is not passed. (Retail's buffer holds 0x400 bytes; a longer line is measured so far.)</summary>
    public void SetCursorByMouse(float x, float y)
    {
        var place = GetTransform();
        float right = (x * 640f - 320f) - place.M14;
        float down = place.M24 - (240f - y * 480f);
        down /= LineHeight_AC;
        int lines = Wrap88!.LineCount;
        int row = unchecked((int)EnbX87.Ftol((float)((double)down + First90)));
        if (lines == 0) row = 0;
        else if (row >= lines - 1) row = lines - 1;
        byte* text = Wrap88.Line(row);
        int length = Math.Min(LengthOf(row), 0x400);
        var measure = NewLine(null);
        byte* start = stackalloc byte[0x400];
        int column = 0;
        for (int n = 1; n < length; n++)
        {
            column = n;
            new ReadOnlySpan<byte>(text, n).CopyTo(new Span<byte>(start, n));
            start[n] = 0;
            measure.SetTextWidgetText(new ReadOnlySpan<byte>(start, n + 1), 0);
            measure.ClipSize(out float width, out _);
            if (!(right - EmptyWidth_B0 > width)) break;
        }
        (CursorLine98, CursorColumn9C) = (row, column);
        int position = column;
        for (int i = 0; i < row; i++) position += LengthOf(i);
        Editor64->SetCursor((uint)position);
        Refresh(false);
        measure.ReleaseRef();
    }
}
