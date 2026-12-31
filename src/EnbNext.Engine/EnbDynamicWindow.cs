using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What dynawin.ini says of a background (0x50 bytes, 00515AB0 and 00515F00): its model, and two animations that make it wide and high, a frame for each unit.</summary>
public sealed class EnbDynamicBackgroundData
{
    /// <summary>00B768D0: dynamic_window_background.cpp.</summary>
    private const uint File = 0x00B768D0;

    /// <summary>00BE59F8: dynawin.ini, read once.</summary>
    private static readonly EnbIniClass s_ini = new();

    /// <summary>+8 and +0xC: the size at the first frame.</summary>
    public int LeastX08, LeastY0C;
    /// <summary>+0x10 and +0x14: the size at the last one.</summary>
    public int MostX10, MostY14;
    /// <summary>+0x18: the room round what is in it.</summary>
    public Vector2 Border18;
    /// <summary>+0x20, +0x30, +0x40: the model and the animations across and down.</summary>
    public string Mesh20 = "", AnimX30 = "", AnimY40 = "";

    /// <summary>The next one reads the file again.</summary>
    internal static void Forget() => s_ini.Clear();

    /// <summary>00515AB0(name): the section of that name; its Use names another one that is read first.</summary>
    public static EnbDynamicBackgroundData Load(ReadOnlySpan<byte> name)
    {
        if (!s_ini.IsLoaded && EnbClientGameObject.Files is { } files) s_ini.LoadFile(files, "dynawin.ini");
        return Load(name, 0);
    }

    /// <summary>Sections that name each other in a ring end retail's stack; here the ring is cut and reported.</summary>
    private static EnbDynamicBackgroundData Load(ReadOnlySpan<byte> name, int depth)
    {
        Span<byte> use = stackalloc byte[0x100];
        int length = s_ini.GetString(name, "Use"u8, default, use);
        EnbDynamicBackgroundData data;
        if (length <= 0) data = new EnbDynamicBackgroundData();
        else if (depth < 32) data = Load(use[..length], depth + 1);
        else
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76978, File, 0x93);
            data = new EnbDynamicBackgroundData();
        }
        data.Read(name);
        return data;
    }

    /// <summary>00515F00(ini, section): what the section has takes the place of what is there; a number below 0 is asserted (lines 0x6E..0x71).</summary>
    private void Read(ReadOnlySpan<byte> section)
    {
        LeastX08 = s_ini.GetInt(section, "MinX"u8, LeastX08);
        LeastY0C = s_ini.GetInt(section, "MinY"u8, LeastY0C);
        MostX10 = s_ini.GetInt(section, "MaxX"u8, MostX10);
        MostY14 = s_ini.GetInt(section, "MaxY"u8, MostY14);
        Border18.X = s_ini.GetFloat(section, "BorderX"u8, Border18.X);
        Border18.Y = s_ini.GetFloat(section, "BorderY"u8, Border18.Y);
        Mesh20 = Text(section, "MeshFile"u8, Mesh20);
        AnimX30 = Text(section, "AnimX"u8, AnimX30);
        AnimY40 = Text(section, "AnimY"u8, AnimY40);
        if (LeastX08 < 0) EnbRetailReport.ReportAssertionFailure(0x00B768BC, File, 0x6E);
        if (LeastY0C < 0) EnbRetailReport.ReportAssertionFailure(0x00B768A8, File, 0x6F);
        if (MostX10 < 0) EnbRetailReport.ReportAssertionFailure(0x00B76894, File, 0x70);
        if (MostY14 < 0) EnbRetailReport.ReportAssertionFailure(0x00B76880, File, 0x71);
    }

    private static string Text(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, string before)
        => s_ini.FindEntry(section, key) is { } entry ? System.Text.Encoding.Latin1.GetString(entry.Value) : before;
}

/// <summary>An element with a frame of dynawin.ini round another one (0x64 bytes, vtables 00AED374 and 00AED364; dynamic_window_background.cpp): its model takes the size of its room by
/// two animations. Type: base +0x4C, +0x64.</summary>
public class EnbDynamicBackground : EnbDynamicObject, IEnbDynamicParent
{
    /// <summary>00B768D0: dynamic_window_background.cpp.</summary>
    private const uint File = 0x00B768D0;

    /// <summary>+0x50: what is in it, counted.</summary>
    private EnbDynamicElement? _contents50;
    /// <summary>+0x54, +0x58, +0x5C: the two animations.</summary>
    private EnbHAnimComboClass? _combo54;
    private EnbHAnimComboEntry? _animX58, _animY5C;
    /// <summary>+0x60: what the file says; none for one that has no section.</summary>
    private readonly EnbDynamicBackgroundData _data60;

    /// <summary>+0x50.</summary>
    public EnbDynamicElement? Contents50 => _contents50;
    /// <summary>+0x60.</summary>
    public EnbDynamicBackgroundData Data60 => _data60;

    /// <summary>00516250(name, flags) (RET 8): the model, its resources its own, and its animations. A section without a model is asserted (00B76978, line 0x93) and has an empty
    /// object, one without an animation only the empty object; an animation that is not found is asserted ("Anim" 00B712E0, lines 0x89 and 0x8D) and is none.</summary>
    public EnbDynamicBackground(ReadOnlySpan<byte> name, uint flags) : base(flags)
    {
        _data60 = EnbDynamicBackgroundData.Load(name);
        EnbRenderObjClass? robj;
        if (_data60.Mesh20.Length != 0 && _data60.AnimX30.Length != 0 && _data60.AnimY40.Length != 0)
        {
            var assets = EnbW3DAssetManager.Instance!;
            robj = assets.CreateRenderObj(_data60.Mesh20);
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
            SetObject(robj);
            _combo54 = new EnbHAnimComboClass();
            _animX58 = EnbHAnimComboEntryPool.Allocate(true);
            _animY5C = EnbHAnimComboEntryPool.Allocate(true);
            Take(_animX58, assets.GetHAnim(_data60.AnimX30), 0x89);
            Take(_animY5C, assets.GetHAnim(_data60.AnimY40), 0x8D);
            _animX58.BuildDefaultPivotMap();
            _animY5C.BuildDefaultPivotMap();
        }
        else
        {
            if (_data60.Mesh20.Length == 0) EnbRetailReport.ReportAssertionFailure(0x00B76978, File, 0x93);
            robj = new EnbNullRenderObjClass("DynaWinNull");
            SetObject(robj);
        }
        robj?.ReleaseRef();
    }

    private static void Take(EnbHAnimComboEntry entry, EnbHAnimClass? anim, int line)
    {
        if (anim is null) EnbRetailReport.ReportAssertionFailure(0x00B712E0, File, line);
        entry.Anim?.ReleaseRef();
        entry.Anim = anim;
    }

    /// <summary>00516680, the destructor: the animations given back, the contents, the base's.</summary>
    protected override void Destruct()
    {
        _combo54?.Delete(_animX58);
        _combo54?.Delete(_animY5C);
        Free(ref _animX58);
        Free(ref _animY5C);
        _combo54?.Destroy();
        _combo54 = null;
        _contents50?.ReleaseRef();
        _contents50 = null;
        base.Destruct();
    }

    private static void Free(ref EnbHAnimComboEntry? entry)
    {
        if (entry is null) return;
        entry.Release();
        EnbHAnimComboEntryPool.Free(entry);
        entry = null;
    }

    /// <summary>00516810(element) (RET 4): other contents, one level in front of it.</summary>
    public void SetContents(EnbDynamicElement? element)
    {
        _contents50?.RemoveFromScene();
        _contents50?.ClearParent();
        element?.AddRef();
        _contents50?.ReleaseRef();
        _contents50 = element;
        if (element is not null)
        {
            if (GetScene() is { } scene) element.AddToScene(scene);
            element.SetSortLevel(GetSortLevel() - 1);
            element.SetParent(this);
        }
        Changed();
    }

    // ---- the slots ----

    /// <summary>vt+8 005168F0 (raw): the contents less the border; nothing left is reported (00B769D8 and 00B769B4, lines 0xD6 and 0xD7).</summary>
    public override void SetLeastSize(Vector2 size)
    {
        base.SetLeastSize(size);
        if (_contents50 is null) return;
        var border = _data60.Border18;
        var inner = new Vector2(size.X - (border.X + border.X), size.Y - (border.Y + border.Y));
        if (!(inner.X > 0f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B769D8, File, 0xD6);
            inner.X = 0f;
        }
        if (!(inner.Y > 0f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B769B4, File, 0xD7);
            inner.Y = 0f;
        }
        _contents50.SetLeastSize(inner);
    }

    /// <summary>vt+0x20 00516A00 (raw): twice the border and what is in it and 2; empty: the border once.</summary>
    public override Vector2 GetSize()
    {
        var border = _data60.Border18;
        if (_contents50 is null) return border;
        float x = border.X + border.X, y = border.Y + border.Y;
        var size = _contents50.GetSize();
        return new Vector2((float)(x + size.X) + 2f, (float)(y + size.Y) + 2f);
    }

    /// <summary>vt+0x28 00516AE0(place, size) (RET 8; raw): the contents inside the border.</summary>
    public override void Place(Vector2 place, Vector2 size)
    {
        base.Place(place, size);
        if (_contents50 is null) return;
        var border = _data60.Border18;
        _contents50.Place(new Vector2(place.X + border.X, place.Y - border.Y), new Vector2(size.X - (border.X + border.X), size.Y - (border.Y + border.Y)));
    }

    /// <summary>vt+0x5C 00516E00(out, place, size) (RET 0xC; raw): the model as large as the room, to a whole unit and within what it can be; that is all the size it has.</summary>
    protected override Vector2 Align(Vector2 place, Vector2 size)
    {
        if (_combo54 is not { } combo) return place;
        combo.ClearEntries();
        int width = Within(unchecked((int)EnbX87.Ftol(size.X + 0.5f)), _data60.LeastX08, _data60.MostX10);
        int height = Within(unchecked((int)EnbX87.Ftol(size.Y + 0.5f)), _data60.LeastY0C, _data60.MostY14);
        Show(combo, _animX58!, width - _data60.LeastX08);
        Show(combo, _animY5C!, height - _data60.LeastY0C);
        RenderObject08?.SetAnimation(combo);
        return AlignIn(place, EnbX87.SubI32(size.X, width), EnbX87.SubI32(size.Y, height));
    }

    private static int Within(int value, int least, int most) => value < least ? least : value > most ? most : value;

    /// <summary>An animation that was not found (asserted by the constructor) is left out: retail's model would read through it.</summary>
    private static void Show(EnbHAnimComboClass combo, EnbHAnimComboEntry entry, int frame)
    {
        if (entry.Anim is null) return;
        entry.PrevFrame = entry.Frame;
        entry.Frame = frame;
        combo.Add(entry);
    }

    /// <summary>vt+0x3C 00516BB0.</summary>
    public override IEnbDynamicParent AsParent() => this;

    /// <summary>vt+0x40 00516BD0.</summary>
    public override void AddToScene(IEnbSceneClass? scene)
    {
        base.AddToScene(scene);
        _contents50?.AddToScene(scene);
    }

    /// <summary>vt+0x44 00516C00.</summary>
    public override void RemoveFromScene()
    {
        base.RemoveFromScene();
        _contents50?.RemoveFromScene();
    }

    /// <summary>vt+0x4C 00516C30.</summary>
    public override void SetSortLevel(int level)
    {
        base.SetSortLevel(level);
        _contents50?.SetSortLevel(level - 1);
    }

    /// <summary>vt+0x54 00516C70.</summary>
    public override void MoveTo(Vector2 way)
    {
        base.MoveTo(way);
        _contents50?.MoveTo(way);
    }

    // ---- the parent ----

    /// <summary>00516CA0(child): not the contents is asserted ("Contents.Peek() == child" 00B769FC, line 0x138).</summary>
    public void OnChildChanged(EnbDynamicElement child)
    {
        if (_contents50 != child) EnbRetailReport.ReportAssertionFailure(0x00B769FC, File, 0x138);
        Changed();
    }

    /// <summary>00516CF0(deep) (RET 4).</summary>
    public virtual void Clear(bool deep) => ClearContents(deep);

    protected void ClearContents(bool deep)
    {
        if (_contents50 is not { } contents) return;
        if (deep) contents.AsParent()?.Clear(true);
        contents.RemoveFromScene();
        contents.ClearParent();
        contents.ReleaseRef();
        _contents50 = null;
        Changed();
    }

    /// <summary>00516D70(child) (RET 4): none is reported ("!child" 00B76A1C, line 0x153).</summary>
    public virtual bool Remove(EnbDynamicElement? child)
    {
        if (child is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76A1C, File, 0x153);
            return false;
        }
        if (child != _contents50) return false;
        ClearContents(false);
        return true;
    }
}

/// <summary>A window that is as large as what is in it (0x80 bytes, vtables 00AED40C and 00AED3FC; dynamic_window_class.cpp 00517240): a frame of dynawin.ini with rows of elements.
/// The tooltip, the questions, the menus and the panels that examine something are one. Type: base +0x64, +0x80.</summary>
public sealed class EnbDynamicWindow : EnbDynamicBackground
{
    /// <summary>00B76A30: dynamic_window_class.cpp.</summary>
    private const uint File = 0x00B76A30;

    /// <summary>+0x64: the rows below each other, its contents, counted.</summary>
    private EnbDynamicColumn? _column64;
    /// <summary>+0x6C..+0x74: the rows, counted.</summary>
    private readonly EnbStdVector<EnbDynamicRow?> _rows6C = new();
    /// <summary>+0x78: where its top left corner is.</summary>
    private Vector2 _corner78;

    /// <summary>The rows there are.</summary>
    public int RowCount => _rows6C.Count;

    /// <summary>00517240(name) (RET 4): the section of dynawin.ini.</summary>
    public EnbDynamicWindow(ReadOnlySpan<byte> name) : base(name, GrowX | GrowY)
    {
        _column64 = new EnbDynamicColumn(GrowX | GrowY);
        SetContents(_column64);
        if ((_living = EnbTextStyleManager.Instance) is not { } living) return;
        LivingNext = living.Windows;
        if (LivingNext is { } next) next._livingPrevious = this;
        living.Windows = this;
    }

    // Not in the original client: all that live (EnbFontsAgain.cs).
    private readonly EnbTextStyleManager? _living;
    internal EnbDynamicWindow? LivingNext;
    private EnbDynamicWindow? _livingPrevious;

    private void Unlink()
    {
        if (_living is not { } living) return;
        if (_livingPrevious is { } previous) previous.LivingNext = LivingNext;
        else if (ReferenceEquals(living.Windows, this)) living.Windows = LivingNext;
        if (LivingNext is { } next) next._livingPrevious = _livingPrevious;
        LivingNext = _livingPrevious = null;
    }

    /// <summary>00517490, the destructor.</summary>
    protected override void Destruct()
    {
        Unlink();
        ClearContents(true);
        FreeRows();
        _rows6C.Tidy();
        _column64?.ReleaseRef();
        _column64 = null;
        base.Destruct();
    }

    private void FreeRows()
    {
        foreach (ref var row in _rows6C.AsWritableSpan())
        {
            row?.ReleaseRef();
            row = null;
        }
        _rows6C.Erase(0, _rows6C.Count);
    }

    /// <summary>005175B0(object, row) and 00517690, the same for another class (RET 8), 00517770: at the end of that row; -1 the last one, and so on, and one there is not yet is
    /// made, with those before it. None: reported ("!object" 00B76A24, line 0x30).</summary>
    public void Add(EnbDynamicElement? element, int row)
    {
        if (element is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76A24, File, 0x30);
            return;
        }
        if (row < 0) row = Math.Max(row + _rows6C.Count, 0);
        for (int i = _rows6C.Count; i <= row; i++)
        {
            var made = new EnbDynamicRow(GrowX);
            _column64!.Set(made, i);
            _rows6C.PushBack(made);
        }
        _rows6C[row]!.Append(element);
    }

    /// <summary>00517980(object, row) and 00517A60, the same for another class (RET 8), 00517B40: out of that row. None (line 0x5C), a row before the first (00B76AB4, line 0x73: the first is
    /// taken) and one behind the last (00B76A7C, line 0x76) are reported.</summary>
    public bool Remove(EnbDynamicElement? element, int row)
    {
        if (element is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76A24, File, 0x5C);
            return false;
        }
        if (row < 0)
        {
            row += _rows6C.Count;
            if (row < 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B76AB4, File, 0x73);
                row = 0;
            }
        }
        if (row < _rows6C.Count) return _rows6C[row]!.Remove(element);
        EnbRetailReport.ReportFailIfTriggered(0x00B76A7C, File, 0x76);
        return false;
    }

    /// <summary>00517C10(size) (RET 4): the parts laid out in that size.</summary>
    public void LayOut(Vector2 size) => Place(Vector2.Zero, size);

    /// <summary>00517C50(middle) (thunk 00408F5D, RET 4; raw): laid out anew when something changed, and put with its middle there, but 5 units inside the 640 x 480 of the screen, the left and
    /// the top side first. The place comes back as retail leaves it: half the size to the right and down.</summary>
    public void CentreOn(ref Vector2 middle)
    {
        if (IsChanged()) LayOut(GetSize());
        var size = GetGivenSize();
        const float left = 5f - 320f, right = 320f - 5f, top = 240f - 5f, bottom = 5f - 240f;
        float x = middle.X - (float)(size.X * 0.5f), y = (float)(size.Y * 0.5f) + middle.Y;
        if (!(x >= left)) x = left;
        else if ((float)(x + size.X) > right) x = right - size.X;
        if (y > top) y = top;
        else if (!((float)(y - size.Y) >= bottom)) y = bottom + size.Y;
        MoveTo(new Vector2(x, y));
        middle = new Vector2((float)(size.X * 0.5f) + middle.X, middle.Y - (float)(size.Y * 0.5f));
    }

    /// <summary>00517EE0(out) (RET 4): its middle.</summary>
    public Vector2 GetMiddle()
    {
        var size = GetGivenSize();
        return new Vector2((float)(size.X * 0.5f) + _corner78.X, _corner78.Y - (float)(size.Y * 0.5f));
    }

    /// <summary>vt+0x54 00517FD0.</summary>
    public override void MoveTo(Vector2 way)
    {
        _corner78 = way;
        base.MoveTo(way);
    }

    /// <summary>00517580 and 00518000(deep) (RET 4; raw): every row emptied and let go. The window stays.</summary>
    public override void Clear(bool deep)
    {
        for (int i = 0; i < _rows6C.Count; i++) _rows6C[i]!.Clear(deep);
        _column64!.Clear(true);
        FreeRows();
    }

    /// <summary>005180E0(child) (RET 4): out of the row that has it; none is reported ("!element" 00B76A70, line 0xE4).</summary>
    public override bool Remove(EnbDynamicElement? child)
    {
        if (child is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76A70, File, 0xE4);
            return false;
        }
        foreach (var row in _rows6C.AsSpan())
            if (row!.Remove(child)) return true;
        return false;
    }
}
