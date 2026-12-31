using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A line of text in a dynamic window (0x50 bytes, vtable 00AED9CC on 00AED85C; dynamic_window_text.cpp). Type: base +0x4C, +0x50.</summary>
public sealed unsafe class EnbDynamicText : EnbDynamicObject, IEnbFontUser
{
    /// <summary>00B76DB8: dynamic_window_text.cpp.</summary>
    private const uint File = 0x00B76DB8;

    /// <summary>+0x4C: the text, counted once more than as the object.</summary>
    private EnbInterfaceTextElementRenderObj? _text4C;

    /// <summary>+0x4C.</summary>
    public EnbInterfaceTextElementRenderObj? Text4C => _text4C;

    private EnbDynamicText(EnbInterfaceTextElementRenderObj text, uint flags) : base(flags)
    {
        _text4C = text;
        text.AddRef();
        SetObject(text);
        text.FontUser = this;
    }

    void IEnbFontUser.FontsChosenAgain() => Changed();

    /// <summary>0051D290(out, font, text, flags) (cdecl): a text in that style, both ending with a 0. No name of a style: reported ("font_name.empty()" 00B76C50, line 0x19), none.</summary>
    public static EnbDynamicText? Make(ReadOnlySpan<byte> font, ReadOnlySpan<byte> text, uint flags)
    {
        if (EnbStringClass.StrLen(font) == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76C50, File, 0x19);
            return null;
        }
        var element = new EnbInterfaceTextElementRenderObj(font, null, text);
        var made = new EnbDynamicText(element, flags);
        element.ReleaseRef();
        return made;
    }

    /// <summary>vt+4 0051D5D0 -&gt; 0051D600.</summary>
    protected override void Destruct()
    {
        if (_text4C is { } text) text.FontUser = null;
        _text4C?.ReleaseRef();
        _text4C = null;
        base.Destruct();
    }

    /// <summary>0051D690(text) (RET 4; raw): another text, which ends with a 0. ("!Font" 00B76DF8, line 0x2E, when there is none.)</summary>
    public void SetText(ReadOnlySpan<byte> text)
    {
        if (_text4C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76DF8, File, 0x2E);
            return;
        }
        _text4C.SetTextWidgetText(text, 0);
        Changed();
    }
}

/// <summary>A text of many lines, cut to the width of its room (0x84 bytes, vtables 00AED784 and 00AED774; dynamic_window_multi_line_text.cpp): a <see
/// cref="EnbDynamicText"/> for each line. It is as large as its least size says; when the lines need more height it asks for that itself. Type: +0x84.</summary>
public sealed unsafe class EnbDynamicLines : EnbDynamicElement, IEnbDynamicParent, IEnbFontUser
{
    /// <summary>00B76C68: dynamic_window_multi_line_text.cpp.</summary>
    private const uint File = 0x00B76C68;

    /// <summary>+0xC.</summary>
    private bool _changed0C;
    /// <summary>+0x10.</summary>
    private IEnbDynamicParent? _parent10;
    /// <summary>+0x14: the scene it is in, not counted.</summary>
    private IEnbSceneClass? _scene14;
    /// <summary>+0x18.</summary>
    private int _sort18;
    /// <summary>+0x1C: the style's name.</summary>
    private readonly byte[] _font1C;
    /// <summary>+0x2C: a "W" in that style, counted.</summary>
    private EnbInterfaceTextElementRenderObj? _sample2C;
    /// <summary>+0x30: the height of a line.</summary>
    private float _height30;
    /// <summary>+0x34: the least size.</summary>
    private Vector2 _least34;
    // Not in the original client: the one that was asked for; the lines can have made it higher.
    private Vector2 _asked;
    /// <summary>+0x3C: the size of its room.</summary>
    private Vector2 _given3C;
    /// <summary>+0x44: its place.</summary>
    private Vector2 _place44;
    /// <summary>+0x4C.</summary>
    private Vector2 _moved4C;
    /// <summary>+0x58.</summary>
    private EnbHeapString _text58;
    /// <summary>+0x68: the lines, counted.</summary>
    private readonly EnbStdVector<EnbDynamicText?> _lines68 = new();
    /// <summary>+0x80: how many of them are shown, from the first on. (+0x7C would be another first one, but what sets it, 0051BE60 and 0051BEE0, is dead: 0.)</summary>
    private int _count80;

    /// <summary>The lines there are.</summary>
    public int LineCount => _lines68.Count;
    /// <summary>One of them.</summary>
    public EnbDynamicText? Line(int index) => _lines68[index];

    private EnbDynamicLines(byte[] font, EnbInterfaceTextElementRenderObj sample, Vector2 least, uint flags)
    {
        Flags = flags;
        _font1C = font;
        _sample2C = sample;
        _least34 = _asked = least;
        sample.FontUser = this;
        _text58.Construct();
        _height30 = sample.GetCharacterSize().Y;
        if (!(_height30 > 0f)) EnbRetailReport.ReportAssertionFailure(0x00B76CB4, File, 0x40);
    }

    /// <summary>0051AFA0(out, font, least size, flags) (cdecl) and 0051B180: no text yet. No name of a style: reported (line 0x1E), none; a style without a height is asserted
    /// ("CharacterHeight &gt; 0" 00B76CB4, line 0x40).</summary>
    public static EnbDynamicLines? Make(ReadOnlySpan<byte> font, Vector2 least, uint flags)
    {
        if (EnbStringClass.StrLen(font) == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76C50, File, 0x1E);
            return null;
        }
        return new EnbDynamicLines(font.ToArray(), new EnbInterfaceTextElementRenderObj(font, null, "W\0"u8), least, flags);
    }

    /// <summary>vt+4 0051B340 -&gt; 0051B3A0.</summary>
    protected override void Destruct()
    {
        FreeLines();
        _lines68.Tidy();
        _text58.Destruct();
        _sample2C?.ReleaseRef();
        _sample2C = null;
        base.Destruct();
    }

    void IEnbFontUser.FontsChosenAgain()
    {
        _height30 = _sample2C!.GetCharacterSize().Y;
        _least34 = _asked;
        if (_given3C.X > 0f)
        {
            _given3C.Y = _asked.Y;
            Cut(_given3C.X);
        }

        Changed();
    }

    private void FreeLines()
    {
        for (int i = 0; i < _lines68.Count; i++)
        {
            _lines68[i]!.RemoveFromScene();
            _lines68[i]!.ClearParent();
        }
        foreach (ref var line in _lines68.AsWritableSpan())
        {
            line?.ReleaseRef();
            line = null;
        }
        _lines68.Erase(0, _lines68.Count);
        _count80 = 0;
    }

    /// <summary>0051B560(text) (RET 4; raw from 0051B66D): another text, which ends with a 0; cut at once when it has a room.</summary>
    public void SetText(ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) _text58.Assign(p);
        _changed0C = true;
        CutAgain();
    }

    private void CutAgain()
    {
        if (!(GetGivenSize().Y > 0f)) return;
        if (_given3C.X > 0f) Cut(_given3C.X);
        _changed0C = true;
        _parent10?.OnChildChanged(this);
    }

    /// <summary>0051BFB0(width) (RET 4; raw): the lines anew. When they need more height than the room has, that is the least size from now on. (That cuts them a second time inside this, as in retail,
    /// and this goes on behind it: until the next <see cref="Place"/> each line is there twice.) A style without a height is reported ("CharacterHeight &lt;= 0" 00B76CEC, line 0x147).</summary>
    private void Cut(float width)
    {
        FreeLines();
        if (!(_height30 > 0f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76CEC, File, 0x147);
            return;
        }
        // 004FA8F0 cuts it, and 004F9D90 the same once more.
        var wrap = new EnbTextWrap { Font28 = _sample2C!.Font };
        wrap.Wrap(_text58.CStr(), width, 0);
        int count = wrap.LineCount;
        _count80 = count;
        float height = (float)count * _height30;
        if (height > _given3C.Y)
        {
            _given3C.Y = height;
            TakeLeastSize(new Vector2(GetSize().X, height));
        }
        int shown = 0;
        for (int i = 0; i < count; i++)
        {
            byte* text = wrap.Line(i);
            var line = EnbDynamicText.Make(_font1C, new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text) + 1), Flags);
            if (line is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B76CDC, File, 0x16B);
                continue;
            }
            _lines68.PushBack(line);
            line.SetSortLevel(_sort18);
            if (shown < _count80)
            {
                line.AddToScene(_scene14);
                shown++;
            }
            line.SetParent(this);
        }
        wrap.Destruct();
    }

    // ---- the slots ----

    /// <summary>vt+8 0051B730(size) (RET 4; raw).</summary>
    public override void SetLeastSize(Vector2 size)
    {
        _asked = size;
        TakeLeastSize(size);
    }

    private void TakeLeastSize(Vector2 size)
    {
        _least34 = size;
        CutAgain();
        Changed();
    }

    /// <summary>vt+0x18 0051B860.</summary>
    public override void Changed()
    {
        _changed0C = true;
        _parent10?.OnChildChanged(this);
    }

    /// <summary>vt+0x1C 0051B890.</summary>
    public override bool IsChanged() => _changed0C;

    /// <summary>vt+0x20 0051B8B0.</summary>
    public override Vector2 GetSize() => _least34;

    /// <summary>vt+0x28 0051B910(place, size) (RET 8; raw): cut to that width, a line below the other. No height: reported ("height &lt;= 0" 00B76CCC, line 0x9B).</summary>
    public override void Place(Vector2 place, Vector2 size)
    {
        _given3C = size;
        _place44 = place;
        Cut(size.X);
        float height = _sample2C!.GetCharacterSize().Y;
        if (!(height > 0f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76CCC, File, 0x9B);
            return;
        }
        for (int i = 0; i < _lines68.Count; i++)
        {
            _lines68[i]!.Place(place, new Vector2(size.X, height));
            place.Y -= height;
        }
        _changed0C = false;
        MoveLines();
    }

    private void MoveLines()
    {
        for (int i = 0; i < _count80; i++) _lines68[i]!.MoveTo(_moved4C);
    }

    /// <summary>vt+0x2C 0051BA90.</summary>
    public override Vector2 GetGivenSize() => _given3C;

    /// <summary>vt+0x30 0051BAC0 (raw).</summary>
    public override void GetBox30(out EnbAABoxClass box)
    {
        box = default;
        box.Extent = new Vector3(_given3C.X * 0.5f, _given3C.Y * 0.5f, 0f);
        box.Center = new Vector3((float)(_place44.X + _moved4C.X) + box.Extent.X, (float)(_moved4C.Y + _place44.Y) - box.Extent.Y, 0f);
    }

    /// <summary>vt+0x34 0051BB30 (lines 0xBE and 0xBF).</summary>
    public override void SetParent(IEnbDynamicParent? parent) => SetParentHere(ref _parent10, parent, File, 0xBE);

    /// <summary>vt+0x38 0051BBB0 (line 0xC7).</summary>
    public override void ClearParent() => ClearParentHere(ref _parent10, File, 0xC7);

    /// <summary>vt+0x40 0051BC20: the lines that are shown.</summary>
    public override void AddToScene(IEnbSceneClass? scene)
    {
        if (_scene14 is not null) RemoveFromScene();
        _scene14 = scene;
        for (int i = 0; i < _count80; i++) _lines68[i]!.AddToScene(scene);
    }

    /// <summary>vt+0x44 0051BC90.</summary>
    public override void RemoveFromScene()
    {
        for (int i = 0; i < _lines68.Count; i++) _lines68[i]!.RemoveFromScene();
        _scene14 = null;
    }

    /// <summary>vt+0x48 0051BCD0.</summary>
    public override IEnbSceneClass? GetScene() => _scene14;

    /// <summary>vt+0x4C 0051BCF0.</summary>
    public override void SetSortLevel(int level)
    {
        _sort18 = level;
        for (int i = 0; i < _lines68.Count; i++) _lines68[i]!.SetSortLevel(level);
    }

    /// <summary>vt+0x50 0051BD30.</summary>
    public override int GetSortLevel() => _sort18;

    /// <summary>vt+0x54 0051BD50 (raw).</summary>
    public override void MoveTo(Vector2 way)
    {
        _moved4C = way;
        MoveLines();
    }

    // ---- the parent of its lines ----

    /// <summary>0051BDE0.</summary>
    public void OnChildChanged(EnbDynamicElement child) => Changed();

    /// <summary>0051BE00: asserted (line 0x112).</summary>
    public void Clear(bool deep) => EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x112);

    /// <summary>0051BE30: asserted (line 0x11B).</summary>
    public bool Remove(EnbDynamicElement? child)
    {
        EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x11B);
        return false;
    }
}
