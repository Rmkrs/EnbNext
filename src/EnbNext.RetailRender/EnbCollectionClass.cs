using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>CollectionClass (0x118 bytes; vtables 00B134F8 / 00B134E4 at +8 / 00B134E0 at +0x10), made by the collection
/// prototype's Create 00992070. Its vtable runs from vt+0 to vt+0x1CC: the base table 00AE84F8 ends at +0x1C0 (the next
/// dword is 0) and the composite table 00B12F70 adds nothing past it, CollectionClass adds +0x1C4 / +0x1C8 / +0x1CC, and the
/// dwords from 00B134F8 + 0x1D0 on are the vtables of its two vectors (00B136C8 the sub-object vector, 00B136E0 the
/// placeholder vector), not slots. Fields: +0xBC the placeholder vector (data +0xC0, capacity +0xC4, count +0xCC, growth
/// +0xD0), +0xD4 the sub-object vector (data +0xD8, capacity +0xDC, count +0xE4, growth +0xE8), +0xEC the snap points, +0xF0
/// the object sphere, +0x100 the object box. Functions: 00992070, 00990450 and its raw, 009912B0, 00991880, 00990650, the
/// tables 00B134F8 / 00B135F8 (the slots), 00990680, raw 009912B0, raw 00990E50, 00990740 and its raw, 00462F90, 00462FD0,
/// 009860D0.</summary>
public sealed class EnbCollectionClass : EnbCompositeRenderObjClass
{
    /// <summary>+0xBC: the placeholders (vector 00B136E0 of 0x34-byte slots; count +0xCC).</summary>
    public readonly EnbDynamicVectorClass<EnbCollectionPlaceholder> Placeholders = new();
    /// <summary>+0xD4: the sub-objects (vector 00B136C8; count +0xE4).</summary>
    public readonly EnbDynamicVectorClass<EnbRenderObjClass?> SubObjects = new();
    /// <summary>+0xEC: the snap points, shared with the definition (count +0x1C of the reference part).</summary>
    public EnbSnapPointsClass? SnapPoints;
    /// <summary>+0xF0..+0xFC: the object sphere 009912B0 writes.</summary>
    public EnbSphereClass BoundSphere;
    /// <summary>+0x100..+0x114: the object box 009912B0 writes (centre, extent).</summary>
    public EnbAABoxClass BoundBox;

    /// <summary>00990450(def): the composite base 00985DF0, the two vectors (growth 10), +0xEC = 0, the vtables, Set_Name
    /// 00986150(def +0), the sub-object vector sized to def +0x20; per name (def +0x14[i]) the asset manager's
    /// Create_Render_Obj (DAT_00BFAEE0 vt+0x14) added (no null test) and the sub-object at i given this as its container
    /// (vt+0x44); the definition's placeholders copied (each built by 00990650, then 00991880), +0xCC / +0xD0 = def +0x3C
    /// / +0x40; +0xEC = def +0x28 with its count + 1; then Update_Sub_Object_Bits 00942090 and 009912B0 (called directly).
    /// Retail dereferences a null Create_Render_Obj (vt+0x44 on it).</summary>
    public EnbCollectionClass(EnbCollectionDefinition def, EnbW3DAssetManager assets)
    {
        try
        {
            SetName(def.Name);
            SubObjects.Resize(def.ObjectNames.Count);
            for (int i = 0; i < def.ObjectNames.Count; i++)
            {
                // Retail does not test the created object: a name with no prototype ends it there. Here that part is left out.
                if (assets.CreateRenderObj(def.ObjectNames[i]) is not { } obj) continue;
                SubObjects.Add(obj);
                obj.SetContainer(this);
            }
            Placeholders.Assign(def.Placeholders);
            SnapPoints = def.SnapPoints;
            SnapPoints?.AddRef();
            UpdateSubObjectBits();
            UpdateBounds();
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>00990240: the composite base 00985DF0, the two vectors empty (growth 10), +0xEC = 0, the vtables, then
    /// 009912B0 (no sub-objects: +0xF0..+0x114 = 0). Used by the influence rooms (004061A4).</summary>
    public EnbCollectionClass() => UpdateBounds();

    /// <summary>00990680(source): the composite copy 00985EF0, the placeholder vector empty, the sub-object vector with
    /// the source's count as its capacity, +0xEC = 0, the vtables, then the assignment 00990740.</summary>
    public EnbCollectionClass(EnbCollectionClass source) : base(source)
    {
        try
        {
            SubObjects.Resize(source.SubObjects.Count);
            Assign(source);
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>00990740(source) (operator=): nothing for itself. Each own sub-object: container null (vt+0x44(0)),
    /// released, slot 0; both vectors cleared (vt+0xC) and resized (vt+8); the snap points released and +0xEC = 0;
    /// 009860D0 (Set_Name (vt+0x14) of the source's vt+0x10, Set_Base_Model_Name (vt+0x1C) of its vt+0x18); the
    /// sub-object vector sized to the source's count; per source sub-object its clone (vt+8) added and the sub-object at i given this as its container; the source's placeholders
    /// copied (00991880), its count and growth; the source's snap points with their count + 1; then vt+0x1C0 and
    /// vt+0x100.</summary>
    public EnbCollectionClass Assign(EnbCollectionClass source)
    {
        if (ReferenceEquals(this, source)) return this;
        ReleaseSubObjects();
        SubObjects.ClearToSize();
        Placeholders.ClearToSize();
        SnapPoints?.ReleaseRef();
        SnapPoints = null;
        SetName(source.GetName());
        SetBaseModelName(source.BaseModelName);
        SubObjects.Resize(source.SubObjects.Count);
        for (int i = 0; i < source.SubObjects.Count; i++)
        {
            SubObjects.Add(source.SubObjects[i]!.Clone());
            SubObjects[i]!.SetContainer(this);
        }
        Placeholders.Assign(source.Placeholders);
        SnapPoints = source.SnapPoints;
        SnapPoints?.AddRef();
        UpdateSubObjectBits();
        UpdateObjSpaceBoundingVolumes();
        return this;
    }

    private void ReleaseSubObjects()
    {
        for (int i = 0; i < SubObjects.Count; i++)
        {
            SubObjects[i]!.SetContainer(null);
            SubObjects[i]!.ReleaseRef();
            SubObjects[i] = null;
        }
    }

    /// <summary>vt+8 = 00990B00: a new 0x118 object by 00990680.</summary>
    public override EnbRenderObjClass Clone() => new EnbCollectionClass(this);

    /// <summary>vt+0xC = 00990BF0: 0x17.</summary>
    public override int GetClassId() => 0x17;

    /// <summary>vt+4 = 009902E0: each sub-object's container null (vt+0x44(0)), released, slot 0; both vectors cleared and
    /// resized; the snap points released (their reference part's vt+0 at 0), +0xEC = 0; the vectors' storage freed (the
    /// placeholder names by 009CF4B0); the composite destructor 00986050.</summary>
    protected override void Destruct()
    {
        ReleaseSubObjects();
        SubObjects.ClearToSize();
        Placeholders.ClearToSize();
        SnapPoints?.ReleaseRef();
        SnapPoints = null;
        SubObjects.VectorDestruct();
        Placeholders.VectorDestruct();
        base.Destruct();
    }

    /// <summary>vt+0x20 = 00990C00: the sum of the sub-objects' vt+0x20.</summary>
    public override int GetNumPolys()
    {
        int sum = 0;
        for (int i = 0; i < SubObjects.Count; i++) sum += SubObjects[i]!.GetNumPolys();
        return sum;
    }

    /// <summary>vt+0x24 = 00990C40(rinfo): only when vt+0x174 is not 0: Bits 0x20000 first updates the sub-object
    /// transforms (vt+0x90), then each sub-object's vt+0x24(rinfo).</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (!IsNotHiddenAtAll()) return;
        if ((Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0) UpdateSubObjectTransforms();
        for (int i = 0; i < SubObjects.Count; i++) SubObjects[i]!.Render(ref rinfo);
    }

    /// <summary>vt+0x50 = 00990D00: TransformSetMatrix3x4, then Bits |= 0x20000.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x54 = 00990D20: 00941CF0, then Bits |= 0x20000.</summary>
    public override void SetPosition(Vector3 p)
    {
        base.SetPosition(p);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x60 = 00990D40: +0xE4.</summary>
    public override int GetNumSubObjects() => SubObjects.Count;

    /// <summary>vt+0x64 = 00990D50(i): +0xD8[i] (no bounds test) with a reference added when not null.</summary>
    public override EnbRenderObjClass? GetSubObject(int index)
    {
        var obj = SubObjects[index];
        obj?.AddRef();
        return obj;
    }

    /// <summary>vt+0x68 = Add_Sub_Object 00990D90(obj): a reference added, its container (vt+0x44) this, its transform
    /// (vt+0x50) this +0x1C; added to the vector (1; 0 when the vector cannot grow, the other steps run
    /// either way); vt+0x1C0, vt+0x100; in a scene
    /// (vt+0x1AC) the object's vt+0x58(+0x7C).</summary>
    public override int AddSubObject(EnbRenderObjClass obj)
    {
        obj.AddRef();
        obj.SetContainer(this);
        obj.SetTransform(Transform);
        bool stored = SubObjects.Add(obj);
        UpdateSubObjectBits();
        UpdateObjSpaceBoundingVolumes();
        if (IsInScene()) obj.SetSceneField(Scene);
        return stored ? 1 : 0;
    }

    /// <summary>vt+0x6C = Remove_Sub_Object 00990E50(obj): null gives 0. Validate_Transform (vt+0x4C) and a copy of
    /// +0x1C..+0x48; the first slot holding obj (none: 0); in a scene (vt+0x1AC) its vt+0x5C(+0x7C); its container null
    /// (vt+0x44(0)); its transform (vt+0x50) the copy; released; the later slots moved down, the count - 1; vt+0x1C0,
    /// vt+0x100; 1.</summary>
    public override int RemoveSubObject(EnbRenderObjClass obj)
    {
        if (obj is null) return 0;
        ValidateTransform();
        var saved = Transform;
        int i = 0;
        while (i < SubObjects.Count && !ReferenceEquals(SubObjects[i], obj)) i++;
        if (i >= SubObjects.Count) return 0;
        if (IsInScene()) SubObjects[i]!.ClearSceneField(Scene);
        SubObjects[i]!.SetContainer(null);
        SubObjects[i]!.SetTransform(saved);
        SubObjects[i]!.ReleaseRef();
        SubObjects.DeleteAt(i);
        UpdateSubObjectBits();
        UpdateObjSpaceBoundingVolumes();
        return 1;
    }

    /// <summary>vt+0x90 = 00991730: the base 00942130 (empty), then per sub-object its transform (vt+0x50) this +0x1C and
    /// its own vt+0x90; Bits &amp;= ~0x20000.</summary>
    public override void UpdateSubObjectTransforms()
    {
        base.UpdateSubObjectTransforms();
        for (int i = 0; i < SubObjects.Count; i++)
        {
            SubObjects[i]!.SetTransform(Transform);
            SubObjects[i]!.UpdateSubObjectTransforms();
        }
        Bits &= ~EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0xD0 Cast_Ray = 00990FC0: no sub-objects false; else the or of every sub-object's vt+0xD0 (no early
    /// out, no reference taken).</summary>
    public override bool CastRay(ref EnbRayCollisionTest test)
    {
        bool hit = false;
        for (int i = 0; i < SubObjects.Count; i++) hit |= SubObjects[i]!.CastRay(ref test);
        return hit;
    }

    /// <summary>vt+0xD4 Cast_AABox = 00991010: the same over vt+0xD4.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test)
    {
        bool hit = false;
        for (int i = 0; i < SubObjects.Count; i++) hit |= SubObjects[i]!.CastAABox(ref test);
        return hit;
    }

    /// <summary>vt+0xD8 Cast_OBBox = 00991060: the same over vt+0xD8.</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
    {
        bool hit = false;
        for (int i = 0; i < SubObjects.Count; i++) hit |= SubObjects[i]!.CastOBBox(ref test);
        return hit;
    }

    /// <summary>vt+0xDC Intersect_AABox = 009910B0: the same over vt+0xDC.</summary>
    public override bool IntersectAABox(in EnbAABoxIntersectionTest test)
    {
        bool hit = false;
        for (int i = 0; i < SubObjects.Count; i++) hit |= SubObjects[i]!.IntersectAABox(in test);
        return hit;
    }

    /// <summary>vt+0xE0 Intersect_OBBox = 00991100: the same over vt+0xE0.</summary>
    public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test)
    {
        bool hit = false;
        for (int i = 0; i < SubObjects.Count; i++) hit |= SubObjects[i]!.IntersectOBBox(in test);
        return hit;
    }

    /// <summary>vt+0xF8 = 00991150: +0xF0..+0xFC.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = BoundSphere;

    /// <summary>vt+0xFC = 00991180: +0x100..+0x114.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box) => box = BoundBox;

    /// <summary>vt+0x100 = 009912B0.</summary>
    public override void UpdateObjSpaceBoundingVolumes() => UpdateBounds();

    /// <summary>009912B0. No sub-objects: +0xF0..+0x114 = 0. Else Validate_Transform (vt+0x4C), a copy of +0x1C..+0x48, the
    /// identity set (vt+0x50); sub-object 0's bounding sphere (vt+0xF0) into +0xF0; each later one's (count read each
    /// pass): a radius 0 (FCOMP C3: unordered too) skips; d = sqrt((dz * dz + dy * dy) + dx * dx) (new - this, the sum and
    /// the root each stored as a float); d 0 (or unordered): the larger radius (this kept when strictly above); else t =
    /// ((r this + r new) + d) * 0.5 (00AE7930): below r this (or unordered) nothing, below r new the new sphere, else
    /// 006FD290 the centre (ex * k + x, ey * k + y, k * ez + z), k = (t - r this) / d, radius t. Then the box from FLT_MAX
    /// / -FLT_MAX over each sub-object's bounding box (vt+0xF4) with any extent not 0 (or unordered): min where (c - e) is
    /// below (or unordered), max where (c + e) (as e + c for y and z, c + e for x) is strictly above; +0x100 = (max + min)
    /// * 0.5, +0x10C = (max - min) * 0.5; Bits &amp;= ~0x2000; the container's (vt+0x48) vt+0x100; the copied transform set
    /// back (vt+0x50).</summary>
    private void UpdateBounds()
    {
        if (SubObjects.Count <= 0)
        {
            BoundSphere = default;
            BoundBox = default;
            return;
        }
        ValidateTransform();
        var saved = Transform;
        SetTransform(EnbMatrix3D.Identity);
        BoundSphere = SubObjects[0]!.GetBoundingSphere();
        for (int i = 1; i < SubObjects.Count; i++)
        {
            var s = SubObjects[i]!.GetBoundingSphere();
            if (IsZeroOrUnordered(s.Radius)) continue;
            float dx = s.Center.X - BoundSphere.Center.X;
            float dy = s.Center.Y - BoundSphere.Center.Y;
            float dz = s.Center.Z - BoundSphere.Center.Z;
            float sum = dz * dz + dy * dy + dx * dx;
            float d = MathF.Sqrt(sum);
            if (IsZeroOrUnordered(d))
            {
                if (!(BoundSphere.Radius > s.Radius)) BoundSphere.Radius = s.Radius;
                continue;
            }
            float t = (BoundSphere.Radius + s.Radius + d) * 0.5f;
            if (!(t >= BoundSphere.Radius)) continue;
            if (!(t >= s.Radius))
            {
                BoundSphere = s;
                continue;
            }
            float k = (t - BoundSphere.Radius) / d;
            float ex = s.Center.X - BoundSphere.Center.X;
            float ey = s.Center.Y - BoundSphere.Center.Y;
            float ez = s.Center.Z - BoundSphere.Center.Z;
            float kx = ex * k;
            float ky = ey * k;
            float kz = k * ez;
            BoundSphere.Center = new Vector3(kx + BoundSphere.Center.X, ky + BoundSphere.Center.Y, kz + BoundSphere.Center.Z);
            BoundSphere.Radius = t;
        }
        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
        float maxX = -float.MaxValue, maxY = -float.MaxValue, maxZ = -float.MaxValue;
        for (int i = 0; i < SubObjects.Count; i++)
        {
            var b = SubObjects[i]!.GetBoundingBox();
            if (IsZeroOrUnordered(b.Extent.X) && IsZeroOrUnordered(b.Extent.Y) && IsZeroOrUnordered(b.Extent.Z)) continue;
            float lx = b.Center.X - b.Extent.X;
            float ly = b.Center.Y - b.Extent.Y;
            float lz = b.Center.Z - b.Extent.Z;
            if (!(lx >= minX)) minX = lx;
            if (!(ly >= minY)) minY = ly;
            if (!(lz >= minZ)) minZ = lz;
            float hx = b.Center.X + b.Extent.X;
            float hy = b.Extent.Y + b.Center.Y;
            float hz = b.Extent.Z + b.Center.Z;
            if (hx > maxX) maxX = hx;
            if (hy > maxY) maxY = hy;
            if (hz > maxZ) maxZ = hz;
        }
        BoundBox = new EnbAABoxClass
        {
            Center = new Vector3((maxX + minX) * 0.5f, (maxY + minY) * 0.5f, (maxZ + minZ) * 0.5f),
            Extent = new Vector3((maxX - minX) * 0.5f, (maxY - minY) * 0.5f, (maxZ - minZ) * 0.5f),
        };
        Bits &= ~EnbRenderObjBits.BoundsValid;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
        SetTransform(saved);
    }

    // FCOMP against 0.0 with TEST AH,0x40: C3 is set for equal and for unordered.
    private static bool IsZeroOrUnordered(float v) => v == 0f || float.IsNaN(v);

    /// <summary>vt+0x158 Get_Snap_Point = 009911E0(i, out): the snap point i (+0xEC +4 data, no bounds test); no snap
    /// points: (0, 0, 0).</summary>
    public override void GetSnapPoint(int index, ref Vector3 point)
        => point = SnapPoints is null ? Vector3.Zero : SnapPoints.Points[index];

    /// <summary>vt+0x160 = 00991260(x, y, z): each sub-object's vt+0x160(x, y, z).</summary>
    public override void Scale(float x, float y, float z)
    {
        for (int i = 0; i < SubObjects.Count; i++) SubObjects[i]!.Scale(x, y, z);
    }

    /// <summary>vt+0x164 = 00991220(scale): each sub-object's vt+0x164(scale).</summary>
    public override void Scale(float scale)
    {
        for (int i = 0; i < SubObjects.Count; i++) SubObjects[i]!.Scale(scale);
    }

    /// <summary>vt+0x1C4 = 00991930: +0xCC, the placeholder count.</summary>
    public int GetPlaceholderCount() => Placeholders.Count;

    /// <summary>vt+0x1C8 = 009917A0(i, out): for 0 &lt;= i &lt; +0xCC the placeholder's name and its 12 matrix floats
    /// copied into the caller's (as 00991880), 1; else 0 and nothing written.</summary>
    public bool GetPlaceholder(int index, ref EnbCollectionPlaceholder into)
    {
        if (index < 0 || index >= Placeholders.Count) return false;
        into = Placeholders[index];
        return true;
    }

    /// <summary>vt+0x1CC = 009911C0: the snap points' count (+0xEC +0x10), 0 without them.</summary>
    public int GetSnapPointCount() => SnapPoints is null ? 0 : SnapPoints.Points.Count;
}
