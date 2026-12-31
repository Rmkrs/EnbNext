using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What an element of a dynamic window hangs on (three slots, the second base of the rows, the columns, the backgrounds and the window).</summary>
public interface IEnbDynamicParent
{
    /// <summary>vt+0(child): it has another size now.</summary>
    void OnChildChanged(EnbDynamicElement child);
    /// <summary>vt+4(the parts of the parts too): it lets go of everything.</summary>
    void Clear(bool deep);
}

/// <summary>A part of a window that lays itself out (dynamic_window files; the slots every class of them has, counted): it knows the least room it needs, is given a place and a
/// size, and puts what it shows there. x goes to the right and y up; a place is the top left corner. <para>Managed: the parts hold counted render objects.</para></summary>
public abstract class EnbDynamicElement : EnbRefCountClass
{
    /// <summary>It takes the room that is left, across and down.</summary>
    public const uint GrowX = 2, GrowY = 4;
    /// <summary>Where it stands in more room than it needs: left, right (neither: in the middle), top, bottom (neither: in the middle).</summary>
    public const uint Left = 0x10, Right = 0x20, Top = 0x40, Bottom = 0x80;

    /// <summary>+0x3C or +0x50: what it does with room.</summary>
    protected uint Flags;

    /// <summary>vt+8(size) (RET 4): the least size it has.</summary>
    public abstract void SetLeastSize(Vector2 size);

    /// <summary>vt+0xC(flags) (RET 4).</summary>
    public void AddFlags(uint flags) => SetFlags(Flags | flags);
    /// <summary>vt+0x10(flags) (RET 4).</summary>
    public void RemoveFlags(uint flags) => SetFlags(Flags & ~flags);
    /// <summary>vt+0x14(flags) (RET 4): only where it stands.</summary>
    public void SetAlignment(uint flags) => SetFlags(Flags & 0xFFFFFF0F | flags & 0xF0);

    private void SetFlags(uint flags)
    {
        uint before = Flags;
        Flags = flags;
        if (flags != before) Changed();
    }

    /// <summary>vt+0x18: it may have another size now; its parent hears of it.</summary>
    public abstract void Changed();
    /// <summary>vt+0x1C: it changed since it got its place.</summary>
    public abstract bool IsChanged();
    /// <summary>vt+0x20(out) (RET 4): the room it needs.</summary>
    public abstract Vector2 GetSize();
    /// <summary>vt+0x24(flags) (RET 4): it has all of them.</summary>
    public bool Has(uint flags) => (Flags & flags) == flags;
    /// <summary>vt+0x28(place, size) (RET 8): this is its room.</summary>
    public abstract void Place(Vector2 place, Vector2 size);
    /// <summary>vt+0x2C(out) (RET 4): the size of its room.</summary>
    public abstract Vector2 GetGivenSize();
    /// <summary>vt+0x30(out) (RET 4): its room where it is now.</summary>
    public abstract void GetBox30(out EnbAABoxClass box);
    /// <summary>vt+0x34(parent) (RET 4).</summary>
    public abstract void SetParent(IEnbDynamicParent? parent);
    /// <summary>vt+0x38.</summary>
    public abstract void ClearParent();
    /// <summary>vt+0x3C: this as a parent, or none.</summary>
    public virtual IEnbDynamicParent? AsParent() => null;
    /// <summary>vt+0x40(scene) (RET 4).</summary>
    public abstract void AddToScene(IEnbSceneClass? scene);
    /// <summary>vt+0x44.</summary>
    public abstract void RemoveFromScene();
    /// <summary>vt+0x48.</summary>
    public abstract IEnbSceneClass? GetScene();
    /// <summary>vt+0x4C(level) (RET 4).</summary>
    public abstract void SetSortLevel(int level);
    /// <summary>vt+0x50.</summary>
    public abstract int GetSortLevel();
    /// <summary>vt+0x54(way) (RET 4): everything stands so far from the place it was given.</summary>
    public abstract void MoveTo(Vector2 way);

    /// <summary>The larger of what it needs and its least size, as the compares of retail go.</summary>
    protected static Vector2 Larger(Vector2 size, Vector2 least) => new(least.X > size.X ? least.X : size.X, least.Y > size.Y ? least.Y : size.Y);

    protected void SetParentHere(ref IEnbDynamicParent? field, IEnbDynamicParent? parent, uint file, int line)
    {
        if (field is not null) EnbRetailReport.ReportAssertionFailure(0x00B76B44, file, line);
        if (parent is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76B38, file, line + 1);
            return;
        }
        field = parent;
        Changed();
    }

    protected void ClearParentHere(ref IEnbDynamicParent? field, uint file, int line)
    {
        if (field is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76B44, file, line);
            return;
        }
        Changed();
        field = null;
    }
}

/// <summary>An element that shows a render object (0x4C bytes, vtable 00AED85C; the base of others with 00AED8D0; dynamic_window_render_object.cpp). Type: +0x4C.</summary>
public class EnbDynamicObject : EnbDynamicElement, IEnbDynamicObject
{
    /// <summary>00B76D68: dynamic_window_render_object.cpp.</summary>
    private const uint File = 0x00B76D68;

    /// <summary>+8: the object, counted.</summary>
    private EnbRenderObjClass? _object08;
    /// <summary>+0xC: the least size.</summary>
    private Vector2 _least0C;
    /// <summary>+0x14: the object's.</summary>
    private Vector2 _size14;
    /// <summary>+0x1C: the size of its room.</summary>
    private Vector2 _given1C;
    /// <summary>+0x24: from the top left corner of the object's box to its middle point.</summary>
    private Vector3 _offset24;
    /// <summary>+0x30: its place.</summary>
    private Vector3 _place30;
    /// <summary>+0x40.</summary>
    private bool _changed40 = true;
    /// <summary>+0x44.</summary>
    private int _sort44;
    /// <summary>+0x48.</summary>
    private IEnbDynamicParent? _parent48;
    internal bool HasParent => _parent48 is not null;

    /// <summary>+8.</summary>
    public EnbRenderObjClass? RenderObject08 => _object08;

    /// <summary>0051C930(flags) (RET 4): no object yet.</summary>
    protected EnbDynamicObject(uint flags) => Flags = flags;

    /// <summary>0051C800(object, flags) (thunk 00401B63, RET 8).</summary>
    public EnbDynamicObject(EnbRenderObjClass? robj, uint flags) : this(flags) => SetObject(robj);

    /// <summary>0051C9D0, the destructor: the object released.</summary>
    protected override void Destruct()
    {
        _object08?.ReleaseRef();
        _object08 = null;
        base.Destruct();
    }

    /// <summary>vt+0x58 0051CFD0(object) (RET 4): another object, in the scene when the one before was.</summary>
    public virtual void SetObject(EnbRenderObjClass? robj)
    {
        var scene = GetScene();
        RemoveFromScene();
        robj?.AddRef();
        _object08?.ReleaseRef();
        _object08 = robj;
        if (scene is not null) AddToScene(scene);
        SetSortLevel(_sort44);
        Measure();
        Changed();
    }

    /// <summary>0051D060(object) (RET 4; raw): the same, but the new object stands where the one before stood.</summary>
    public void ReplaceObject(EnbRenderObjClass? robj)
    {
        Vector3 at = default;
        if (_object08 is { } before) at = TranslationOf(before);
        SetObject(robj);
        _object08?.SetPosition(at);
    }

    private static Vector3 TranslationOf(EnbRenderObjClass robj)
    {
        robj.ValidateTransform();
        return new Vector3(robj.Transform.M14, robj.Transform.M24, robj.Transform.M34);
    }

    /// <summary>0051D0D0 (raw): the size and the corner of the object's own box (vt+0xFC); all 0 without one.</summary>
    private void Measure()
    {
        if (_object08 is null)
        {
            _size14 = default;
            _offset24 = default;
            return;
        }
        var box = default(EnbAABoxClass);
        _object08.GetObjectBox(ref box);
        _size14 = new Vector2(box.Extent.X + box.Extent.X, box.Extent.Y + box.Extent.Y);
        _offset24.X = -(box.Center.X - box.Extent.X);
        _offset24.Y = -(box.Center.Y + box.Extent.Y);
    }

    /// <summary>vt+8 0051CA50.</summary>
    public override void SetLeastSize(Vector2 size)
    {
        _least0C = size;
        Changed();
    }

    /// <summary>vt+0x18 0051CB20.</summary>
    public override void Changed()
    {
        _changed40 = true;
        Measure();
        _parent48?.OnChildChanged(this);
    }

    /// <summary>vt+0x1C 0051CB50.</summary>
    public override bool IsChanged() => _changed40;

    /// <summary>vt+0x20 0051CB70 (raw).</summary>
    public override Vector2 GetSize() => Larger(_size14, _least0C);

    /// <summary>vt+0x28 0051CC10 (raw).</summary>
    public override void Place(Vector2 place, Vector2 size)
    {
        _given1C = size;
        var at = Align(place, size);
        _place30 = new Vector3(at, 0f);
        _changed40 = false;
    }

    /// <summary>vt+0x5C 0051D160(out, place, size) (RET 0xC; raw): where in its room it stands.</summary>
    protected virtual Vector2 Align(Vector2 place, Vector2 size)
    {
        var own = GetSize();
        return AlignIn(place, _given1C.X - own.X, _given1C.Y - own.Y);
    }

    /// <summary>The room that is left, on the sides the flags name.</summary>
    protected Vector2 AlignIn(Vector2 place, float restX, float restY)
    {
        if (!Has(Left)) place.X = Has(Right) ? place.X + restX : (float)(restX * 0.5f) + place.X;
        if (!Has(Top)) place.Y = Has(Bottom) ? place.Y - restY : place.Y - (float)(restY * 0.5f);
        return place;
    }

    /// <summary>vt+0x2C 0051CC80.</summary>
    public override Vector2 GetGivenSize() => _given1C;

    /// <summary>vt+0x30 0051CCB0 (raw): no object: reported ("!RenderObject" 00B76D58, line 0x81). The middle's z is not written in retail; 0 here.</summary>
    public override void GetBox30(out EnbAABoxClass box)
    {
        box = default;
        if (_object08 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76D58, File, 0x81);
            return;
        }
        var at = TranslationOf(_object08);
        box.Extent = new Vector3(_given1C.X * 0.5f, _given1C.Y * 0.5f, 0f);
        box.Center = new Vector3((float)(at.X - _offset24.X) + box.Extent.X, (float)(at.Y - _offset24.Y) - box.Extent.Y, 0f);
    }

    /// <summary>vt+0x34 0051CD50: one already is asserted ("!Parent" 00B76B44, line 0x90), none reported ("!parent" 00B76B38, line 0x91).</summary>
    public override void SetParent(IEnbDynamicParent? parent) => SetParentHere(ref _parent48, parent, File, 0x90);

    /// <summary>vt+0x38 0051CDD0: none is reported (line 0x9A).</summary>
    public override void ClearParent() => ClearParentHere(ref _parent48, File, 0x9A);

    /// <summary>vt+0x40 0051CE40 (raw).</summary>
    public override void AddToScene(IEnbSceneClass? scene) => AddObjectToScene(scene);

    private void AddObjectToScene(IEnbSceneClass? scene)
    {
        if (_object08 is null || _object08.PeekScene() == scene) return;
        RemoveFromScene();
        if (_object08 is not null && scene is not null) _object08.AddToScene(scene);
    }

    /// <summary>vt+0x44 0051CE90.</summary>
    public override void RemoveFromScene()
    {
        if (_object08?.PeekScene() is not null) _object08.RemoveFromScene();
    }

    /// <summary>vt+0x48 0051CEC0.</summary>
    public override IEnbSceneClass? GetScene() => _object08?.PeekScene();

    /// <summary>vt+0x4C 0051CEE0 (00496730).</summary>
    public override void SetSortLevel(int level)
    {
        _sort44 = level;
        if (_object08 is not null) EnbRenderObjFunctions.SetSortLevel(_object08, level, false);
    }

    /// <summary>vt+0x50 0051CF10.</summary>
    public override int GetSortLevel() => _sort44;

    /// <summary>vt+0x54 0051CF30 (raw): the object goes there; none: reported (line 0xD7).</summary>
    public override void MoveTo(Vector2 way)
    {
        if (_object08 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76D58, File, 0xD7);
            return;
        }
        _object08.SetPosition(new Vector3((float)(way.X + _place30.X) + _offset24.X, (float)(way.Y + _place30.Y) + _offset24.Y, _place30.Z + _offset24.Z));
    }
}
