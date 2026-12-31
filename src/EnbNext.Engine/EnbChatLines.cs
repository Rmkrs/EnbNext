using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The text element that shows one line of a chat (0x4EC bytes, vtable 00AFBF28 over the text element's, which differs in the destructor alone). The lines on the screen are few and are shared round: a line
/// that comes is given to the element of its number.</summary>
public sealed unsafe class EnbChatLineText : EnbInterfaceTextElementRenderObj
{
    /// <summary>+0x4E8: the line it shows, counted.</summary>
    private EnbChatLine* _line4E8;
    internal EnbChatLine* Line4E8 => _line4E8;

    /// <summary>In line in 0067E670 and 0067F7F0: the style of the window, the sort level 10, and the model without its bit 0x10.</summary>
    public EnbChatLineText(ReadOnlySpan<byte> style) : base(style, null, " \0"u8)
    {
        StaticSortLevel = 10;
        Model!.Bits &= ~(EnbMeshModelBits)0x10;
    }

    /// <summary>0067EFB0: the line, then the text element's (0067F230).</summary>
    protected override void Destruct()
    {
        if (_line4E8 != null) EnbChatLine.Release(_line4E8);
        _line4E8 = null;
        base.Destruct();
    }

    /// <summary>The number of its line, for the element's new place (0067F7F0); false without one.</summary>
    public bool TryGetNumber(out uint number)
    {
        number = _line4E8 != null ? _line4E8->Number08 : 0;
        return _line4E8 != null;
    }

    /// <summary>In line in 0067E250 and 0067FC60: another line, which has to be made, so the element leaves the scene.</summary>
    public void SetLine(EnbChatLine* line)
    {
        if (line == _line4E8) return;
        line->RefCount++;
        if (_line4E8 != null) EnbChatLine.Release(_line4E8);
        _line4E8 = line;
        line->Flags28 |= EnbChatLine.Changed;
        RemoveFromScene();
    }

    /// <summary>In line in 0067DF50, 0067F680, 0067F7F0 and 0067FC60: no line, and out of the scene if it had one.</summary>
    public void Clear()
    {
        if (_line4E8 == null) return;
        EnbChatLine.Release(_line4E8);
        _line4E8 = null;
        RemoveFromScene();
    }

    /// <summary>00680320(indent, scene) (RET 8; raw; retail takes a reference of the scene with it and gives it back): a line that was changed is made: its colour, without the spaces at its begin, a mark before it ('^' for
    /// one that has passed, else a space) and the indent when it does not begin its message. With a scene the element goes into it. True when it did either.</summary>
    public bool Build(ReadOnlySpan<byte> indent, IEnbSceneClass? scene)
    {
        bool did = false;
        if (_line4E8 == null || _line4E8->TooWide29) return false;
        if ((_line4E8->Flags28 & EnbChatLine.Changed) != 0)
        {
            _line4E8->Flags28 &= unchecked((byte)~EnbChatLine.Changed);
            Colour494 = new Vector4(_line4E8->Colour1C, Colour494.W);
            Colour4A4 = Colour494;
            byte* text = _line4E8->Text0C.CStr();
            while (*text == (byte)' ') text++;
            byte mark = (_line4E8->Flags28 & EnbChatLine.Passed) != 0 ? (byte)'^' : (byte)' ';
            // SetFormattedUiText 006CE420 with "%c%s" 00B8DB70 or "%c%s%s" 00B8DB68: at most 0x3FF characters.
            Span<byte> into = stackalloc byte[0x400];
            into[0] = mark;
            int at = 1;
            if ((_line4E8->Flags28 & EnbChatLine.First) == 0)
            {
                foreach (byte c in indent) into[at++] = c;
            }
            for (; *text != 0 && at < 0x3FF; text++) into[at++] = *text;
            into[at] = 0;
            SetTextWidgetText(into[..(at + 1)], 0);
            did = true;
        }
        if (scene is not null && PeekScene() is null)
        {
            AddToScene(scene);
            did = true;
        }
        return did;
    }
}

/// <summary>A chat on the screen: the lines of an <see cref="EnbChatHistory"/> in a rectangle of its window, with a slider beside them (0xC0 bytes, vtable 00AFBEF0; chat_window.cpp 0067DC80..006808D0). It has
/// elements for the lines that are seen and at least four more, and gives a line to the element of its number modulo their count: a line that comes in, scrolls and leaves makes no element. A frame makes the texts
/// of the lines that are seen, or else of one that is not seen yet, so that it is there when it scrolls in. Managed, made with its window. Not called: 006808D0, 00680BD0, 00680BF0, 00680C30 (what the commands
/// do, in line). Type: +0xC0.</summary>
public sealed unsafe class EnbChatLines : EnbChatHistory, IEnbFontUser
{
    /// <summary>00B8DAC8: chat_window.cpp.</summary>
    private const uint File = 0x00B8DAC8;
    /// <summary>The most lines "/chat extra" is taken for: the player types the number, and below 0 or far above it retail asks for more memory than there is.</summary>
    private const int MostExtra = 1000;

    /// <summary>+0x60: the scene of its window, counted; null while it has none.</summary>
    private IEnbSceneClass? _scene60;
    /// <summary>+0x64..+0x70: its rectangle on the 640 x 480 screen: left, top, right, bottom.</summary>
    public Vector4 Rectangle64 { get; private set; }
    /// <summary>+0x74: its slider, the window's.</summary>
    private EnbSliderGadget? _slider74;
    /// <summary>+0x78: the height of a line.</summary>
    public float LineHeight78 { get; private set; }
    /// <summary>+0x7C: the elements. Retail's std::vector of references; here an array of exactly their number, made when the room changes.</summary>
    private EnbChatLineText[] _texts7C = [];
    internal ReadOnlySpan<EnbChatLineText> Texts7C => _texts7C;
    /// <summary>+0x8C: the font of its style, counted.</summary>
    private EnbInterfaceFont? _font8C;
    /// <summary>+0x90: the number of the highest seen line.</summary>
    private uint _highest90;
    internal uint Highest90 => _highest90;
    /// <summary>+0x94: where the slider stood; +0x98: the lines it knows of, with a page more.</summary>
    private int _notch94, _range98;
    internal int Notch94 => _notch94;
    /// <summary>+0x9C: there may be something to make; +0x9D: the elements have to be given their lines anew.</summary>
    private bool _changed9C = true, _anew9D;
    /// <summary>+0x9E: nothing of it is seen.</summary>
    public bool Hidden9E { get; private set; }
    /// <summary>+0xA0: so many texts are made in a frame at most, 0 = a page; +0xA4: so many more lines above and below what is seen; +0xA8: so many that are not seen are made in a frame, 0 = all.</summary>
    private int _renderA0, _extraA4, _buildA8 = 1;
    /// <summary>+0xAC: "Chat_Line_00" and so on.</summary>
    private EnbHeapString _styleAC;
    /// <summary>+0xBC: the spaces before a line that does not begin its message.</summary>
    private readonly byte[] _indentBC = new byte[3];
    private int _indent;

    /// <summary>0067DC80(slider, most, style) (RET 0xC).</summary>
    public EnbChatLines(EnbSliderGadget slider, uint most, int style) : base(most)
    {
        _slider74 = slider;
        _styleAC.Allocator = 0;
        fixed (byte* name = "Chat_Line_\0"u8) _styleAC.Construct(name); // 00B8DAAC
        Span<byte> number = stackalloc byte[0x18];
        var format = new EnbCrtSnprintf(number, "%02d"u8);
        format.Int(style);
        int length = format.End();
        fixed (byte* text = number) _styleAC.Append(text, (uint)length);
        MakeFont();
        (_styles = EnbTextStyleManager.Instance!).FontUsers.Add(this);
    }

    private readonly EnbTextStyleManager _styles;

    /// <summary>The window has another size: as when the player chooses another font.</summary>
    void IEnbFontUser.FontsChosenAgain() => FontChanged();

    /// <summary>0067DF20 -> 0067DF50.</summary>
    public override void Destruct()
    {
        _styles.FontUsers.Remove(this);
        ClearTexts();
        _scene60?.ReleaseRef();
        _scene60 = null;
        _slider74 = null;
        _styleAC.Destruct();
        _font8C?.Release();
        _font8C = null;
        base.Destruct();
    }

    private ReadOnlySpan<byte> Style => new(_styleAC.CStr(), (int)_styleAC.Length + 1);

    /// <summary>0067E670: the font of the style, taken from an element that is made for it, and the indent: as many spaces as are 8 wide, 1 to 3. With another font the lines are cut anew.</summary>
    private void MakeFont()
    {
        var text = new EnbChatLineText(Style);
        text.Font!.AddRef();
        _font8C?.Release();
        _font8C = text.Font;
        float space = _font8C.ScreenCharWidth(' ', 640f);
        int count = 8 / (int)EnbX87.Ftol(space >= 1f ? space : 1f);
        _indent = Math.Clamp(count, 1, 3);
        _indentBC.AsSpan(0, _indent).Fill((byte)' ');
        SetWrapFont(_font8C);
        text.ReleaseRef();
    }

    /// <summary>0067E180(scene) (RET 4): another scene, or none; the texts leave the old one.</summary>
    public void SetScene(IEnbSceneClass? scene)
    {
        scene?.AddRef();
        _scene60?.ReleaseRef();
        _scene60 = scene;
        foreach (var text in _texts7C) text.RemoveFromScene();
        _changed9C = true;
    }

    /// <summary>vt+0xC 0067E220(colour, text) (RET 8): <see cref="EnbChatHistory.AddAtEnd"/>; the elements get their lines at the next step, all at once, and the slider hears of it with the next change.</summary>
    public override void AddAtEnd(in Vector3 colour, ref readonly EnbHeapString text)
    {
        _anew9D = true;
        base.AddAtEnd(in colour, in text);
    }

    /// <summary>vt+8 0067E250(colour, text) (RET 8): a message. Above the end the slider's lower arrow flashes for it; else its lines go to their elements.</summary>
    public override int Add(in Vector3 colour, ref readonly EnbHeapString text)
    {
        int count = base.Add(in colour, in text);
        if (count == 0 || _texts7C.Length == 0) return count;
        _changed9C = true;
        if (Back4C != 0)
        {
            _slider74!.FlashMaxArrow();
            UpdateSlider();
            return count;
        }
        for (int i = 0; i < count; i++)
        {
            var line = LineOfLast((uint)i);
            if ((line->Flags28 & EnbChatLine.None) != 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8DAFC, File, 0xC2);
                break;
            }
            TextOf(line->Number08)!.SetLine(line);
        }
        _highest90 = LineAt((uint)Highest)->Number08;
        Place();
        UpdateSlider();
        return count;
    }

    /// <summary>vt+0x10 0067E480(lines) (RET 4).</summary>
    public override int Scroll(int lines)
    {
        int moved = base.Scroll(lines);
        if (moved != 0)
        {
            GiveLines();
            UpdateSlider();
        }
        return moved;
    }

    /// <summary>vt+0x14 0067E4C0(command) (RET 4; raw): "/chat render 5", "/chat extra 5" and "/chat build 5"; false for any other. The number stands behind the one character after the word.</summary>
    public bool Command(ReadOnlySpan<byte> command)
    {
        if (TryNumber(command, "/chat render"u8, out int number)) _renderA0 = number; // 00B8DB4C
        else if (TryNumber(command, "/chat extra"u8, out number)) // 00B8DB3C
        {
            if (_extraA4 == number) return true;
            if ((uint)number > MostExtra)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8DB24, File, 0x256);
                return true;
            }
            _extraA4 = number;
            SetSize(Page48, Width54);
        }
        else if (TryNumber(command, "/chat build"u8, out number)) _buildA8 = number; // 00B8DB2C
        else return false;
        return true;
    }

    // Retail reads the number one character behind the word, also when the text ends there.
    private static bool TryNumber(ReadOnlySpan<byte> command, ReadOnlySpan<byte> word, out int number)
    {
        number = 0;
        if (!command.StartsWith(word)) return false;
        if (command.Length > word.Length + 1) number = EnbCrtCType.Installed.Atoi(command[(word.Length + 1)..], 0);
        return true;
    }

    /// <summary>vt+4 0067E620(page, width) (RET 8).</summary>
    public override bool SetSize(uint page, uint width)
    {
        bool other = base.SetSize(page, width);
        if (SetRoom(page)) other = true;
        if (!other) return false;
        GiveLines();
        UpdateSlider();
        return true;
    }

    /// <summary>0067F680: no elements any more.</summary>
    private void ClearTexts()
    {
        foreach (var text in _texts7C)
        {
            text.Clear();
            text.ReleaseRef();
        }
        _texts7C = [];
    }

    /// <summary>0067F7F0(page) (RET 4; raw): elements for a page and the extra lines above and below it, 4 at least. More are made when there are too few, and four over; some go when four or more are too many.
    /// An element whose line belongs to a place that is free keeps it.</summary>
    private bool SetRoom(uint page)
    {
        uint want = Math.Max(page + (uint)_extraA4 * 2, 4), have = (uint)_texts7C.Length;
        if (have == want) return false;
        if (have < want) want += 4;
        else if (have < want + 4) return false;
        var old = _texts7C;
        _texts7C = new EnbChatLineText[want];
        foreach (var text in old)
        {
            if (text.TryGetNumber(out uint number))
            {
                ref var place = ref _texts7C[number % want];
                if (place is null)
                {
                    text.AddRef();
                    place = text;
                }
                else text.Clear();
            }
            text.ReleaseRef();
        }
        foreach (ref var place in _texts7C.AsSpan()) place ??= new EnbChatLineText(Style);
        return true;
    }

    /// <summary>0067FC60 (raw): the elements get the lines from the highest seen one on (with the extra ones above it); those that are left get none.</summary>
    private void GiveLines()
    {
        int have = _texts7C.Length;
        if (have == 0) return;
        int highest = Highest, at = Math.Max(highest - _extraA4 - Math.Min(Back4C, _extraA4), 0), i = 0;
        uint number = 0;
        for (; i < have; i++, at++)
        {
            var line = LineAt((uint)at);
            if ((line->Flags28 & EnbChatLine.None) != 0) break;
            number = line->Number08;
            if (at == highest) _highest90 = number;
            TextOf(number)!.SetLine(line);
        }
        for (; i < have; i++) TextOf(++number)!.Clear();
        Place();
        _changed9C = true;
        _anew9D = false;
    }

    /// <summary>0067FFD0 (raw), each frame: the texts of the seen lines that were changed are made and go into the scene. When there was nothing to do, lines that are not seen yet are made, one in a frame.</summary>
    public void Step()
    {
        if (Hidden9E) return;
        if (_anew9D) GiveLines();
        if (!_changed9C) return;
        int most = _renderA0 != 0 ? _renderA0 : (int)Seen50, made = 0;
        uint number = _highest90, i = 0;
        var indent = new ReadOnlySpan<byte>(_indentBC, 0, _indent);
        for (; i < Seen50 && made < most; i++, number++)
        {
            if (TextOf(number) is not { } text) EnbRetailReport.ReportFailIfTriggered(0x00B8DABC, File, 0x1C9);
            else if (text.Build(indent, _scene60)) made++;
        }
        if (made != 0) return;
        uint have = (uint)_texts7C.Length;
        most = _buildA8 != 0 ? _buildA8 : (int)have;
        for (; i < have && made < most; i++, number++)
        {
            if (TextOf(number)!.Build(indent, null)) made++;
        }
        if (made == 0) _changed9C = false;
    }

    /// <summary>006804E0(rectangle) (RET 4; raw): where it is on the 640 x 480 screen. From it the lines that fit, their width, and the box in which the wheel works.</summary>
    public void SetRectangle(Vector4 rectangle)
    {
        Rectangle64 = rectangle;
        LineHeight78 = _font8C!.ScreenLineHeight(480f);
        float height = rectangle.Y - rectangle.W;
        uint page = 1;
        if (height > 0f && LineHeight78 > 1.0E-4f) // 00AE7840
        {
            float lines = height / LineHeight78;
            if (lines >= 1f) page = (uint)EnbX87.Ftol(lines);
        }
        float halfWidth = (rectangle.Z - rectangle.X) * 0.5f, halfHeight = height * 0.5f;
        _slider74!.SetWheelBox(new EnbAABoxClass { Center = new Vector3(halfWidth + rectangle.X, rectangle.Y - halfHeight, 0f), Extent = new Vector3(halfWidth, halfHeight, 0f) }, false);
        Span<byte> indent = stackalloc byte[4];
        _indentBC.AsSpan(0, _indent).CopyTo(indent);
        indent[_indent] = 0;
        int width = (int)EnbX87.Ftol(rectangle.Z - rectangle.X - _font8C.ScreenTextWidth(indent[..(_indent + 1)], 640f));
        SetSize(page, (uint)Math.Max(width, 1));
    }

    /// <summary>00680670: the slider was moved.</summary>
    public void SliderMoved()
    {
        int notch = _slider74!.Notch_D8;
        if (Scroll(_notch94 - notch) != 0) _changed9C = true;
        _notch94 = _slider74.Notch_D8;
    }

    /// <summary>006806C0: the player chose another font: new elements, and everything that depends on their size.</summary>
    public void FontChanged()
    {
        ClearTexts();
        MakeFont();
        SetRoom(Page48);
        SetRectangle(Rectangle64);
        _anew9D = true;
    }

    /// <summary>00680700(on) (RET 4): nothing of it is seen; off, the texts come back in the next frame.</summary>
    public void SetHidden(bool on)
    {
        Hidden9E = on;
        UpdateSlider();
        if (!on) _changed9C = true;
        else
        {
            foreach (var text in _texts7C) text.RemoveFromScene();
        }
    }

    /// <summary>00680790 (raw): the slider knows how many lines there are and where the highest seen one is. At its end it stays there when lines come.</summary>
    private void UpdateSlider()
    {
        if (_slider74 is not { } slider) return;
        int range = (int)Page48 + Count, highest = Highest;
        if (_range98 != range)
        {
            _range98 = range;
            bool atEnd = slider.Count_C0 - slider.Seen_C8 == slider.Notch_D8;
            slider.SetRange(range, Page48, true);
            if (atEnd) slider.SetValue((uint)(range - (int)Page48), true);
        }
        else if (highest != slider.Notch_D8) slider.SetValue(highest, false);
        _notch94 = slider.Notch_D8;
        slider.SetHidden(Hidden9E);
    }

    /// <summary>006809B0 (raw): the elements of the seen lines below each other, from 3 above the top; the others leave the scene.</summary>
    private void Place()
    {
        var place = new Vector3(Rectangle64.X, Rectangle64.Y + 3f, 0f); // 00AE7960
        uint number = _highest90, i = 0;
        for (; i < Seen50; i++, number++)
        {
            if (TextOf(number) is not { } text) EnbRetailReport.ReportFailIfTriggered(0x00B8DABC, File, 0x268);
            else
            {
                text.SetPosition(place);
                place.Y -= LineHeight78;
            }
        }
        for (; i < (uint)_texts7C.Length; i++, number++) TextOf(number)!.RemoveFromScene();
    }

    /// <summary>In line at each place (alone it is 006808D0): the element of a line's number; none, with its report, when there are no elements.</summary>
    private EnbChatLineText? TextOf(uint number)
    {
        if (_texts7C.Length != 0) return _texts7C[number % (uint)_texts7C.Length];
        EnbRetailReport.ReportFailIfTriggered(0x00B8DB24, File, 0x256);
        return null;
    }
}
