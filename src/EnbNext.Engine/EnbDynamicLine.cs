using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Elements one after the other (0x64 bytes): a row (dynamic_window_horizontal.cpp, vtables 00AED490 and 00AED480) or a column (dynamic_window_vertical.cpp, 00AEDB84 and
/// 00AEDB74). Retail has the code twice, the same but for the axis A place in it may be empty. Type: +0x64.</summary>
public abstract class EnbDynamicLine : EnbDynamicElement, IEnbDynamicParent
{
    private readonly uint _file;

    /// <summary>+0x10..+0x18: the elements, counted.</summary>
    protected internal readonly EnbStdVector<EnbDynamicElement?> Elements = new();
    /// <summary>+0x1C: the least size.</summary>
    private Vector2 _least1C;
    /// <summary>+0x24: what the elements need together.</summary>
    protected Vector2 Sum24;
    /// <summary>+0x2C: that is not worked out yet.</summary>
    private bool _dirty2C;
    /// <summary>+0x30, +0x34: how many of them take the room that is left, across and down.</summary>
    protected int GrowAcross30, GrowDown34;
    /// <summary>+0x38: the size of its room.</summary>
    private Vector2 _given38;
    /// <summary>+0x40.</summary>
    private Vector2 _moved40;
    /// <summary>+0x48: its place.</summary>
    private Vector2 _place48;
    /// <summary>+0x54.</summary>
    private bool _changed54 = true;
    /// <summary>+0x5C.</summary>
    private int _sort5C;
    /// <summary>+0x60.</summary>
    private IEnbDynamicParent? _parent60;

    // +0x58 would be the scene it is in: nothing in retail writes it after the constructor's 0, so vt+0x48 answers none, and an element that comes later is not put into the
    // scene here.

    /// <summary>005186F0(flags) and 0051EAE0(flags) (RET 4).</summary>
    protected EnbDynamicLine(uint flags, uint file) => (Flags, _file) = (flags, file);

    /// <summary>005187B0 and 0051EBA0, the destructor: the elements let go.</summary>
    protected override void Destruct()
    {
        Clear(false);
        Elements.Tidy();
        base.Destruct();
    }

    /// <summary>The number of places.</summary>
    public int Count => Elements.Count;

    /// <summary>00518900 / 0051ECD0(element, place) (RET 8): the element at that place, the one there let go; empty places before it. None: reported ("!element" 00B76A70, line
    /// 0x34).</summary>
    public void Set(EnbDynamicElement? element, int place)
    {
        if (element is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76A70, _file, 0x34);
            return;
        }
        if (place < Elements.Count && Elements[place] is { } before)
        {
            before.RemoveFromScene();
            before.ClearParent();
        }
        if (place >= Elements.Count) Elements.Insert(Elements.Count, place + 1 - Elements.Count, null);
        element.AddRef();
        ref var slot = ref Elements.AsWritableSpan()[place];
        slot?.ReleaseRef();
        slot = element;
        element.SetSortLevel(_sort5C);
        element.SetParent(this);
        Changed();
    }

    /// <summary>00518B10 / 0051EEE0(element) (RET 4): at the end.</summary>
    public void Append(EnbDynamicElement? element) => Set(element, Elements.Count);

    // ---- the slots ----

    /// <summary>vt+8 00518B50 / 0051EF20.</summary>
    public override void SetLeastSize(Vector2 size)
    {
        _least1C = size;
        Changed();
    }

    /// <summary>vt+0x18 00518C20 / 0051EFF0.</summary>
    public override void Changed()
    {
        _changed54 = true;
        _dirty2C = true;
        _parent60?.OnChildChanged(this);
    }

    /// <summary>vt+0x1C 00518C50 / 0051F020.</summary>
    public override bool IsChanged() => _changed54;

    /// <summary>vt+0x20 00518C70 / 0051F040 (raw).</summary>
    public override Vector2 GetSize()
    {
        if (_dirty2C)
        {
            Sum24 = default;
            foreach (var element in Elements.AsSpan())
                if (element is not null) Add(element.GetSize());
            _dirty2C = false;
        }
        return Larger(Sum24, _least1C);
    }

    /// <summary>00519460 / 0051F850 (raw): one more element.</summary>
    protected abstract void Add(Vector2 size);

    /// <summary>vt+0x28 00518D20 / 0051F0F0 (raw): its room. Less than it needs is reported ("excess_size.X &lt; 0" 00B76B20, line 0xA3; "excess_size.Y &lt; 0" 00B76B08, line
    /// 0xA4). (Retail leaves +0x54 as it is: a line stays changed.)</summary>
    public override void Place(Vector2 place, Vector2 size)
    {
        _place48 = place;
        _given38 = size;
        var own = GetSize();
        float restX = size.X - own.X, restY = size.Y - own.Y;
        if (!(restX >= 0f)) EnbRetailReport.ReportFailIfTriggered(0x00B76B20, _file, 0xA3);
        if (!(restY >= 0f)) EnbRetailReport.ReportFailIfTriggered(0x00B76B08, _file, 0xA4);
        PlaceElements(place, size, restX, restY);
    }

    /// <summary>The walk over the elements; an empty place takes what the element before it needed.</summary>
    protected abstract void PlaceElements(Vector2 place, Vector2 size, float restX, float restY);

    /// <summary>vt+0x2C 00518F50 / 0051F310.</summary>
    public override Vector2 GetGivenSize() => _given38;

    /// <summary>vt+0x30 00518F80 / 0051F340 (raw).</summary>
    public override void GetBox30(out EnbAABoxClass box)
    {
        box = default;
        box.Extent = new Vector3(_given38.X * 0.5f, _given38.Y * 0.5f, 0f);
        box.Center = new Vector3((float)(_place48.X + _moved40.X) + box.Extent.X, (float)(_moved40.Y + _place48.Y) - box.Extent.Y, 0f);
    }

    /// <summary>vt+0x34 00518FF0 / 0051F3B0 (lines 0xE5 and 0xE6).</summary>
    public override void SetParent(IEnbDynamicParent? parent) => SetParentHere(ref _parent60, parent, _file, 0xE5);

    /// <summary>vt+0x38 00519070 / 0051F430 (line 0xEF).</summary>
    public override void ClearParent() => ClearParentHere(ref _parent60, _file, 0xEF);

    /// <summary>vt+0x3C 005190C0 / 0051F480.</summary>
    public override IEnbDynamicParent AsParent() => this;

    /// <summary>vt+0x40 005190E0 / 0051F4A0 (raw).</summary>
    public override void AddToScene(IEnbSceneClass? scene)
    {
        for (int i = 0; i < Elements.Count; i++)
        {
            Elements[i]?.RemoveFromScene();
            Elements[i]?.AddToScene(scene);
        }
    }

    /// <summary>vt+0x44 00519130 / 0051F4F0.</summary>
    public override void RemoveFromScene()
    {
        for (int i = 0; i < Elements.Count; i++) Elements[i]?.RemoveFromScene();
    }

    /// <summary>vt+0x48 00519170 / 0051F530: always none.</summary>
    public override IEnbSceneClass? GetScene() => null;

    /// <summary>vt+0x4C 00519190 / 0051F550.</summary>
    public override void SetSortLevel(int level)
    {
        _sort5C = level;
        for (int i = 0; i < Elements.Count; i++) Elements[i]?.SetSortLevel(level);
    }

    /// <summary>vt+0x50 005191D0 / 0051F590.</summary>
    public override int GetSortLevel() => _sort5C;

    /// <summary>vt+0x54 005191F0 / 0051F5B0.</summary>
    public override void MoveTo(Vector2 way)
    {
        _moved40 = way;
        for (int i = 0; i < Elements.Count; i++) Elements[i]?.MoveTo(way);
    }

    // ---- the parent ----

    /// <summary>00519240 / 0051F600: which of them grow; it grows when one of them does.</summary>
    public void OnChildChanged(EnbDynamicElement child)
    {
        GrowAcross30 = GrowDown34 = 0;
        Flags &= 0xFFFFFFF9;
        foreach (var element in Elements.AsSpan())
        {
            if (element is null) continue;
            if (element.Has(GrowX)) GrowAcross30++;
            if (element.Has(GrowY)) GrowDown34++;
        }
        if (GrowAcross30 != 0) Flags |= GrowX;
        if (GrowDown34 != 0) Flags |= GrowY;
        Changed();
    }

    /// <summary>005192E0 / 0051F6D0(deep) (RET 4).</summary>
    public void Clear(bool deep)
    {
        for (int i = 0; i < Elements.Count; i++)
        {
            if (Elements[i] is not { } element) continue;
            if (deep) element.AsParent()?.Clear(true);
            element.RemoveFromScene();
            element.ClearParent();
        }
        foreach (ref var element in Elements.AsWritableSpan())
        {
            var gone = element;
            element = null;
            gone?.ReleaseRef();
        }
        Elements.Erase(0, Elements.Count);
        Changed();
    }

    /// <summary>005193D0 / 0051F7C0(child) (RET 4): its place stays, empty.</summary>
    public bool Remove(EnbDynamicElement? child)
    {
        if (child is null) return false;
        int at = 0;
        while (at < Elements.Count && Elements[at] != child) at++;
        if (at == Elements.Count) return false;
        child.RemoveFromScene();
        child.ClearParent();
        Changed();
        Elements.AsWritableSpan()[at] = null;
        child.ReleaseRef();
        return true;
    }
}

/// <summary>Elements from the left to the right (005186F0, vtable 00AED490).</summary>
public class EnbDynamicRow(uint flags) : EnbDynamicLine(flags, 0x00B76AC4)
{
    protected override void Add(Vector2 size)
    {
        Sum24.X = size.X + Sum24.X;
        if (size.Y > Sum24.Y) Sum24.Y = size.Y;
    }

    protected override void PlaceElements(Vector2 place, Vector2 size, float restX, float restY)
    {
        if (!(restX >= 0f)) restX = 0f;
        if (GrowAcross30 != 0) restX = restX / GrowAcross30;
        float x = place.X, before = 0f;
        for (int i = 0; i < Elements.Count; i++)
        {
            if (Elements[i] is not { } element)
            {
                x += before;
                continue;
            }
            var at = new Vector2(x, place.Y);
            var room = element.GetSize();
            before = room.X;
            if (element.Has(GrowX)) room.X += restX;
            float over = size.Y - room.Y;
            if (element.Has(GrowY)) room.Y = size.Y;
            else if (element.Has(Bottom)) at.Y -= over;
            else if (!element.Has(Top)) at.Y -= (float)(over * 0.5f);
            element.Place(at, room);
            x = room.X + x;
        }
    }
}

/// <summary>Elements from the top down (0051EAE0, vtable 00AEDB84).</summary>
public class EnbDynamicColumn(uint flags) : EnbDynamicLine(flags, 0x00B77010)
{
    protected override void Add(Vector2 size)
    {
        Sum24.Y = size.Y + Sum24.Y;
        if (size.X > Sum24.X) Sum24.X = size.X;
    }

    protected override void PlaceElements(Vector2 place, Vector2 size, float restX, float restY)
    {
        if (!(restY >= 0f)) restY = 0f;
        if (GrowDown34 != 0) restY = restY / GrowDown34;
        float y = place.Y, before = 0f;
        for (int i = 0; i < Elements.Count; i++)
        {
            if (Elements[i] is not { } element)
            {
                y -= before;
                continue;
            }
            var at = new Vector2(place.X, y);
            var room = element.GetSize();
            before = room.Y;
            if (element.Has(GrowY)) room.Y += restY;
            float over = size.X - room.X;
            if (element.Has(GrowX)) room.X = size.X;
            else if (element.Has(Right)) at.X += over;
            else if (!element.Has(Left)) at.X += (float)(over * 0.5f);
            element.Place(at, room);
            y -= room.Y;
        }
    }
}
