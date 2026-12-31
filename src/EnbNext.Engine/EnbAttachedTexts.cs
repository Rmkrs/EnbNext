using System.Buffers.Text;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The texts of one model (0x24 bytes; fontdatabase.cpp 006CE990..006D0A70): one element for each style of the text styles whose +0xC names the model, on the bone the style names. A
/// style whose name begins with W is a text of many lines: an element for each, "name_0", "name_1" and so on. Managed: made by <see cref="EnbAttachedTexts"/> when a window makes its model.
/// Type: +0x24.</summary>
public sealed unsafe class EnbAttachedTextSet
{
    /// <summary>+4: the model, not counted.</summary>
    public readonly EnbRenderObjClass Model04;
    /// <summary>+8: it has a text of many lines. (+0, the model's name, is only used while this is made.)</summary>
    public bool Lines08 { get; private set; }
    /// <summary>+0xC: the elements by the style's +4, or by its name when it has none there; counted.</summary>
    private readonly EnbLegoHashMap<EnbInterfaceTextElementRenderObj> _elements0C = new(100);

    /// <summary>How many elements there are.</summary>
    public int Count => _elements0C.Count;

    /// <summary>006CE990(model) (RET 4; raw). The names are compared whatever the case (_stricmp 00A2A9A0): 97 of the installed styles write the model's in another one.</summary>
    public EnbAttachedTextSet(EnbRenderObjClass model)
    {
        Model04 = model;
        var name = Encoding.Latin1.GetBytes((model.GetName() ?? "") + "\0");
        foreach (var (_, style) in EnbTextStyleManager.Instance!.Styles.Entries())
        {
            if (!EnbIniClass.Stricmp(style.String0C.Bytes, name)) continue;
            if (style.Name.Bytes[0] == (byte)'W') AddLines(style);
            else Add(new EnbInterfaceTextElementRenderObj(CopyOf(style), model, null));
        }
    }

    // 006CECC0, for a parameter by value: the element frees it.
    private static EnbTextStyle CopyOf(EnbTextStyle style)
    {
        var copy = new EnbTextStyle();
        copy.CopyFrom(style);
        return copy;
    }

    /// <summary>006CF730, the destructor: the elements out of the scene and let go.</summary>
    public void Destroy()
    {
        _elements0C.Clear(s_free);
        if (_cut is null) return;
        foreach (var style in _cut) style.Destroy();
        _cut = null;
    }

    // Not in the original client: the texts that were cut into lines, whole; most models have none.
    private List<EnbTextStyle>? _cut;

    private void KeepWhole(EnbTextStyle style)
    {
        _cut ??= [];
        for (int i = 0; i < _cut.Count; i++)
        {
            if (EnbTextStyleManager.StrCmp(_cut[i].Name.Bytes, style.Name.Bytes) != 0) continue;
            _cut[i].Destroy();
            _cut[i] = CopyOf(style);
            return;
        }

        _cut.Add(CopyOf(style));
    }

    /// <summary>The window has another size: these texts are cut anew, from their first line on, and seen or not as before.</summary>
    internal void FontsChosenAgain()
    {
        if (_cut is null) return;
        foreach (var style in _cut)
        {
            bool hidden = false;
            int level = 0;
            foreach (var (_, element) in _elements0C.Entries())
            {
                if (EnbTextStyleManager.StrCmp(element.Style.Name.Bytes, style.Name.Bytes) != 0) continue;
                (hidden, level) = (element.IsHidden(), element.GetStaticSortLevel());
                string key = KeyOf(element);
                Free(element);
                _elements0C.EraseKey(key);
            }

            CutLines(style);
            foreach (var (_, element) in _elements0C.Entries())
            {
                if (EnbTextStyleManager.StrCmp(element.Style.Name.Bytes, style.Name.Bytes) != 0) continue;
                element.SetHidden(hidden);
                if (level != 0) element.SetStaticSortLevel(level);
            }
        }
    }

    private static readonly Action<EnbInterfaceTextElementRenderObj> s_free = Free;

    private static ReadOnlySpan<byte> Cut(ReadOnlySpan<byte> text) => text.IndexOf((byte)0) is var end and >= 0 ? text[..end] : text;

    // 006D5140. The model has let go of it first: retail's Remove (vt+0x38) takes it off its container.
    private static void Free(EnbInterfaceTextElementRenderObj element)
    {
        element.RemoveFromScene();
        element.ReleaseRef();
    }

    private static string KeyOf(EnbInterfaceTextElementRenderObj element)
    {
        var style = element.Style;
        return Encoding.Latin1.GetString(style.String04.Bytes[0] == EnbStringClass.NullCharacter ? style.Name.Text : style.String04.Text);
    }

    /// <summary>006D1220(element) (thunk 0040C42D, RET 4; raw), which takes the count over: one of that name already is asserted ("0" 00B6E944, line 0x168); retail loses the element then, which stays on
    /// the model; here it does so too, and its count is given back.</summary>
    private void Add(EnbInterfaceTextElementRenderObj element)
    {
        string key = KeyOf(element);
        if (Find(Encoding.Latin1.GetBytes(key)) is not null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6E944, EnbAttachedTexts.File, 0x168);
            element.ReleaseRef();
            return;
        }
        _elements0C.Set(key, element);
    }

    /// <summary>006D1600(name) (thunk 00410DBB, by value) with 006D1480 (raw): the element of that name, or the first line of that name ("_0" 00B927A4). Not allocating.</summary>
    public EnbInterfaceTextElementRenderObj? Find(ReadOnlySpan<byte> name)
    {
        name = Cut(name);
        if (_elements0C.Find(name) is { } found) return found;
        if (name.Length > 0x100) return null;
        Span<byte> first = stackalloc byte[name.Length + 2];
        name.CopyTo(first);
        "_0"u8.CopyTo(first[name.Length..]);
        return _elements0C.Find(first);
    }

    /// <summary>006D0A20(name, text, mode) (RET 0xC; raw): the text of that element. None: retail ends there; here nothing, reported as in 006D25D0 (line 0x215).</summary>
    public void SetText(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text, int mode)
    {
        if (Find(name) is { } element) element.SetTextWidgetText(text, mode);
        else EnbRetailReport.ReportAssertionFailure(0x00B6E944, EnbAttachedTexts.File, 0x215);
    }

    /// <summary>006D0A70(name, text) (RET 8): another text for the lines of the style of that name: its elements go, and new ones are made from the style that the last of them had. Without
    /// one retail takes a new style ("NewStringInfo"), as here.</summary>
    public void SetLines(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text)
    {
        var style = new EnbTextStyle();
        foreach (var (_, element) in _elements0C.Entries())
        {
            if (EnbTextStyleManager.StrCmp(element.Style.Name.Bytes, name) != 0) continue;
            style.CopyFrom(element.Style);
            string key = KeyOf(element);
            Free(element);
            _elements0C.EraseKey(key);
        }
        style.String08.AssignCString(text);
        AddLines(style);
        style.Destroy();
    }

    /// <summary>006D01C0(level, name) (RET 8; raw) without a name: all its elements in that level.</summary>
    public void SetSortLevel(int level)
    {
        foreach (var (_, element) in _elements0C.Entries()) element.SetStaticSortLevel(level);
    }

    /// <summary>006D0390(name) shows and 006D0550(name) hides (RET 4; decompile): the elements of the style of that name.</summary>
    public void SetHidden(ReadOnlySpan<byte> name, bool hidden)
    {
        foreach (var (_, element) in _elements0C.Entries())
        {
            if (EnbTextStyleManager.StrCmp(element.Style.Name.Bytes, name) == 0) element.SetHidden(hidden);
        }
    }

    /// <summary>006CF930(style, model) (RET 8; raw): the style's text, cut to the width the style says (+0x4C), or to that of the bone's object less twice the style's +0x44; else 640. Each line is an
    /// element of its own, +0x5C lines of the font below the one before and +0x54 seconds later; what does not fit into the bone's height is how far the lines can be moved.</summary>
    private void AddLines(EnbTextStyle style)
    {
        KeepWhole(style);
        CutLines(style);
    }

    private void CutLines(EnbTextStyle style)
    {
        if (style.String08.Bytes[0] == EnbStringClass.NullCharacter) style.String08.AssignCString(" \0"u8);
        var font = EnbTextStyleManager.Instance!.FindFont(in style.FontNames[0], out _).Font!;
        Lines08 = true;
        float line = font.ScreenHeight(480f), width = 640f;
        int height = 0;
        if (style.F4C > 0f) width = style.F4C;
        else if (Model04.GetSubObjectByName(Encoding.Latin1.GetString(style.String10.Text)) is { } bone)
        {
            ref readonly var box = ref bone.GetBoundingBox();
            int left = (int)EnbX87.Ftol(box.Center.X - box.Extent.X), right = (int)EnbX87.Ftol(box.Extent.X + box.Center.X);
            width = (float)(right - left) - (float)(style.F44 + style.F44);
            height = (int)EnbX87.Ftol((float)(box.Extent.Y + box.Extent.Y) - (float)(style.F48 + style.F48));
            bone.ReleaseRef();
        }
        width -= font.ScreenTextWidth("...\0"u8, 640f);
        var wrap = new EnbTextWrap { Font28 = font };
        wrap.Wrap(style.String08.Ptr, width, 0);
        int count = wrap.LineCount;
        float over = (float)(MathF.Abs((float)(line * style.F5C)) * count) - height;
        Span<byte> name = stackalloc byte[0x10];
        for (int i = 0; i < count; i++)
        {
            var copy = CopyOf(style);
            name.Clear();
            name[0] = (byte)'_';
            Utf8Formatter.TryFormat(i, name[1..], out _);
            copy.String04.AssignCString(Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(style.Name.Text) + Encoding.Latin1.GetString(Cut(name)) + "\0"));
            byte* text = wrap.Line(i);
            if (text != null) copy.String08.AssignCString(new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text) + 1));
            var element = new EnbInterfaceTextElementRenderObj(copy, Model04, null);
            element.Field26C = (int)EnbX87.Ftol((float)((float)(i * style.F54) + style.F50) * 1000f);
            element.Position47C.Y = (float)((float)(i * style.F5C) * line) + element.Position47C.Y;
            element.Position470 = element.Position47C;
            float y = element.Position47C.Y, limit = over + y;
            element.Field454 = y > limit ? y : limit;
            element.Field45C = count;
            element.Field460 = i + 1;
            Add(element);
        }
        wrap.Destruct();
    }
}

/// <summary>The texts of the windows' models (0x1C bytes, 00BE67C4; fontmanager.cpp 006D16E0..006D2B50): nearly every window gives it the model it makes and asks it for the elements by name.
/// One, made with the text styles when the client starts (00526DE0). Type: +0x1C.</summary>
public sealed class EnbAttachedTexts
{
    /// <summary>00B92770: fontmanager.cpp.</summary>
    internal const uint File = 0x00B92770;

    /// <summary>00BE67C4.</summary>
    public static EnbAttachedTexts? Instance;

    /// <summary>+0: the texts by the model.</summary>
    private readonly EnbStlHashMap<EnbRenderObjClass, EnbAttachedTextSet> _sets00 = new(100);
    /// <summary>+0x18: what is given for a name that is not there, counted: an element of the style DebugFont.</summary>
    private EnbInterfaceTextElementRenderObj? _none18 = new("DebugFont\0"u8, null, null);

    /// <summary>+0x18.</summary>
    public EnbInterfaceTextElementRenderObj None18 => _none18!;
    /// <summary>How many models have texts.</summary>
    public int Count => _sets00.Count;

    /// <summary>006D1920, the destructor.</summary>
    public void Destroy()
    {
        _none18?.ReleaseRef();
        _none18 = null;
        _sets00.Clear(static set => set!.Destroy());
    }

    /// <summary>006D1D80(model) (thunk 00411801, RET 4) and 006D1FB0(pointer): the texts of a model that was made. None is no model (null: nothing; retail ends there). One that has its texts already gets
    /// new ones; retail loses the old, which stay on the model, here they go.</summary>
    public void Add(EnbRenderObjClass? model)
    {
        if (model is null) return;
        Remove(model);
        var set = new EnbAttachedTextSet(model);
        _sets00.FindOrAdd(model).Value = set;
        _all.Add(set);
    }

    /// <summary>The window has another size (EnbFontsAgain.cs).</summary>
    internal void FontsChosenAgain()
    {
        foreach (var set in _all) set.FontsChosenAgain();
    }

    private readonly List<EnbAttachedTextSet> _all = [];

    /// <summary>006D2220(model) (RET 4) and 006D2310(pointer): its texts go. A window calls it before it lets the model go.</summary>
    public void Remove(EnbRenderObjClass? model)
    {
        if (model is null || _sets00.Find(model) is not { } node) return;
        _all.Remove(node.Value!);
        node.Value!.Destroy();
        _sets00.Erase(node, null);
    }

    /// <summary>006D2A70(model) (RET 4; raw): its texts; none: null.</summary>
    public EnbAttachedTextSet? Peek(EnbRenderObjClass? model) => model is null ? null : _sets00.Find(model)?.Value;

    /// <summary>ResolveFontAttributeByName 006D25D0(name, model) (thunk 0040269E, RET 8; raw): the element of that name on that model, not counted. A model without texts (line 0x20C) and a name it does
    /// not have (line 0x215) are asserted ("0" 00B6E944), and the answer is <see cref="None18"/>. 006D2700(out, name, model) (RET 0xC) is the same with a count, and asserts line 0x226.</summary>
    public EnbInterfaceTextElementRenderObj Get(ReadOnlySpan<byte> name, EnbRenderObjClass? model, int line = 0x215)
    {
        if (Peek(model) is not { } set) EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, line == 0x215 ? 0x20C : line);
        else if (set.Find(name) is { } element) return element;
        else EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, line);
        return None18;
    }

    /// <summary>006D2700(out, name, model) (RET 0xC): <see cref="Get"/> with a count for the caller.</summary>
    public EnbInterfaceTextElementRenderObj Hold(ReadOnlySpan<byte> name, EnbRenderObjClass? model)
    {
        var element = Get(name, model, 0x226);
        element.AddRef();
        return element;
    }

    /// <summary>006D2500(name, text, model, mode) (RET 0x10): that element's text. A model without texts: retail ends there; here nothing, reported (line 0x20C).</summary>
    public void SetText(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text, EnbRenderObjClass? model, int mode)
    {
        if (Peek(model) is { } set) set.SetText(name, text, mode);
        else EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x20C);
    }
}
