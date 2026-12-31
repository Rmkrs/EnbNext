using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>HLodClass (vtables 00B1327C / 00B13268 at +8 / 00B13264 at +0x10).</summary>
public sealed unsafe class EnbHLodClass : EnbAnimatable3DObjClass
{
    /// <summary>+0xE4.</summary>
    public int LodCount;
    /// <summary>+0xE8.</summary>
    public int CurrentLod;
    /// <summary>+0xEC: the level array (retail's count dword at [-4] is Levels.Length).</summary>
    public EnbHLodLevel[] Levels = [];
    /// <summary>+0xF0: the bounding-box member index (0098D110), -1.</summary>
    public int BoundingBoxIndex = -1;
    // +0xF4 and +0xF8, two blocks in retail: one block of the retail heap here, the costs before the values; from ResetHlodFields to Destruct.
    private float* _costs;
    /// <summary>+0xF4: LodCount floats of cost scratch.</summary>
    public Span<float> CostArray => _costs == null ? default : new(_costs, LodCount);
    /// <summary>+0xF8: LodCount + 1 floats of value scratch.</summary>
    public Span<float> ValueArray => _costs == null ? default : new(_costs + LodCount, LodCount + 1);
    /// <summary>+0xFC..+0x120: the additional models as a level-type entry (00990180, vector 00B13490 at +0xFC,
    /// +0x114 max screen size FLT_MAX, +0x118 cost, +0x11C cost per size, +0x120 value).</summary>
    public EnbHLodLevel AdditionalModels = null!;      // made by ResetHlodFields, which every constructor calls first
    /// <summary>+0x124: the snap-point vector (vtable 00B13730; its reference-count part at +0x18, count +0x1C), read by
    /// 0098F030 / 0098F050 and released by 0098CDD0. The constructors 0098C420 / 0098BE70 write 0 and 0098CA20 does not
    /// copy it; no other writer is in the traced HLOD code (decompiled 0098C420, 0098BE70, 0098CA20, 0098CDD0).</summary>
    public EnbSnapPointsClass? SnapPoints;
    /// <summary>+0x128: the definition's +0x20, a reference-counted object the HLOD keeps (ref +0x14).</summary>
    public EnbRefCountClass? DefinitionObject128;
    /// <summary>+0x12C (1.0f).</summary>
    public float LodBias = 1f;

    /// <summary>HLodClass constructor 0098C420(def): the animatable part with the definition's tree, the field reset and
    /// the name; then per level its max screen size and per member the render object from the asset manager
    /// (DAT_00BFAEE0 vt+0x14 = Create_Render_Obj 0091D4B0), its container (vt+0x44), its pivot's transform (vt+0x50, pivot
    /// +0x48) and, for the current level of an HLOD already in a scene, the scene field (vt+0x58); then 0098EA70 (each
    /// level's cost and value); each additional model (definition +0x10) that Create_Render_Obj makes goes to its bone
    /// (0098E4B0); the definition's +0x20 referenced at +0x128; Calculate_Cost_Value_Arrays 0098EE30(1.0) and, when its
    /// level is above +0xE8, Set_LOD_Level 0098ED30; Bits |= 0x20000; 00942090 (the sub-object bits) and 0098F1D0 (the
    /// object-space bounds).</summary>
    public EnbHLodClass(EnbHLodDefinition def, EnbW3DAssetManager assets) : base(def.HTreeName)
    {
        try { Fill(def, assets); }
        catch // not in retail: nothing of a damaged one stays
        {
            ReleaseRef();
            throw;
        }
    }

    private void Fill(EnbHLodDefinition def, EnbW3DAssetManager assets)
    {
        ResetHlodFields(def.LodCount);
        SetName(def.Name);
        for (int i = 0; i < def.LodCount; i++)
        {
            var level = def.Levels[i];
            Levels[i].MaxScreenSize = level.MaxScreenSize;
            for (int j = 0; j < level.SubObjectCount; j++)
            {
                string name = level.SubObjectNames[j];
                int pivot = level.SubObjectPivots[j];
                // A member with no prototype is skipped (JZ 0098C68C).
                if (assets.CreateRenderObj(name) is not { } obj) continue;
                obj.AddRef();
                obj.SetContainer(this);
                obj.SetTransform(PivotAt(pivot).Transform);
                // vt+0x1AC (the in-scene test) is not traced; the scene field +0x7C stands for it.
                if (IsInScene() && i == CurrentLod) obj.SetSceneField(Scene);
                Levels[i].SubObjects.Add(new EnbHLodSubObject { RenderObj = obj, Pivot = pivot });
                obj.ReleaseRef();
            }
        }
        RecalculateStaticLodFactors();
        var extra = def.AdditionalModels;
        for (int i = 0; i < extra.SubObjectCount; i++)
        {
            // 0098C6FC: 0098E4B0, then the creator's reference released inline (0098C701..0098C70E).
            if (assets.CreateRenderObj(extra.SubObjectNames[i]) is not { } obj) continue;
            AddSubObjectToBone(obj, extra.SubObjectPivots[i]);
            obj.ReleaseRef();
        }
        var definitionObject = def.Object20;
        definitionObject?.AddRef();
        DefinitionObject128?.ReleaseRef();
        DefinitionObject128 = definitionObject;
        int min = CalculateCostValueArrays(1f, ValueArray, CostArray);
        if (CurrentLod < min) SetLodLevel(min);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
        UpdateSubObjectBits();
        UpdateObjSpaceBoundingVolumes();
    }

    /// <summary>HLodClass constructor 0098C7A0(hierarchy-model definition): the animatable part with the definition's tree
    /// (+0x30), the field reset, the name (+0), one level (+0xE4 = 1; the level array of one with max screen size FLT_MAX;
    /// cost scratch of 1, value scratch of 2); per node the render object from the asset manager (DAT_00BFAEE0 vt+0x14),
    /// its container (vt+0x44), its pivot's transform (vt+0x50, pivot +0x48) and, for an HLOD already in a scene at level
    /// 0, the scene field (vt+0x58), added to the level; then 0098EA70, Calculate_Cost_Value_Arrays 0098EE30(1.0) and, when
    /// its level is above +0xE8, Set_LOD_Level 0098ED30; Bits |= 0x20000; 00942090 and 0098F1D0. No additional models and
    /// no +0x128.</summary>
    public EnbHLodClass(EnbHModelDefinition def, EnbW3DAssetManager assets) : base(def.HTreeName)
    {
        try { Fill(def, assets); }
        catch // not in retail: nothing of a damaged one stays
        {
            ReleaseRef();
            throw;
        }
    }

    private void Fill(EnbHModelDefinition def, EnbW3DAssetManager assets)
    {
        ResetHlodFields(1);
        SetName(def.Name);
        Levels[0].MaxScreenSize = float.MaxValue;
        for (int j = 0; j < def.NodeCount; j++)
        {
            var node = def.Nodes[j];
            if (assets.CreateRenderObj(node.Name) is not { } obj) continue;
            obj.AddRef();
            obj.SetContainer(this);
            obj.SetTransform(PivotAt(node.Pivot).Transform);
            // vt+0x1AC (the in-scene test) is not traced; the scene field +0x7C stands for it.
            if (IsInScene() && CurrentLod == 0) obj.SetSceneField(Scene);
            Levels[0].SubObjects.Add(new EnbHLodSubObject { RenderObj = obj, Pivot = node.Pivot });
            obj.ReleaseRef();
        }
        RecalculateStaticLodFactors();
        int min = CalculateCostValueArrays(1f, ValueArray, CostArray);
        if (CurrentLod < min) SetLodLevel(min);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
        UpdateSubObjectBits();
        UpdateObjSpaceBoundingVolumes();
    }

    /// <summary>HLodClass constructor 0098BF30(name, objects, count): the animatable part without a tree
    /// (009C5210(null)), the field reset (count levels, each max screen size FLT_MAX), the name; the tree a copy (0x1C,
    /// 00988C60) of the last object's vt+0xCC, or the default tree (00988AD0 + 00988AF0) when it gives none. Per level i,
    /// objects[i]: with Class_ID (vt+0xC) 1 or 0x19, or more than one sub-object (vt+0x60), while it has sub-objects:
    /// sub-object 0 (vt+0x64), its bone (vt+0x7C), removed from it (vt+0x6C), a reference added, this as its container
    /// (vt+0x44), its bone's pivot transform (vt+0x50, pivot +0x48), the scene field (vt+0x58) when this is in a scene
    /// (vt+0x1AC) and i is +0xE8, added to level i with that bone, released; any other object itself with a reference
    /// added, the same steps at bone 0. Then 0098EA70, Calculate_Cost_Value_Arrays 0098EE30(1.0) and, when its level is
    /// above +0xE8, Set_LOD_Level 0098ED30; Bits |= 0x20000; 00942090 and 0098F1D0.</summary>
    public EnbHLodClass(string? name, EnbRenderObjClass[] objects, int count) : base((string?)null)
    {
        try
        {
            ResetHlodFields(count);
            SetName(name);
            var tree = objects[count - 1].GetHTree();
            HTree = tree is not null ? EnbHTreeClass.CopyFrom(tree) : new EnbHTreeClass();
            for (int i = 0; i < LodCount; i++)
            {
                var obj = objects[i];
                if (obj.GetClassId() == 1 || obj.GetClassId() == 0x19 || obj.GetNumSubObjects() > 1)
                {
                    while (obj.GetNumSubObjects() > 0)
                    {
                        var sub = obj.GetSubObject(0)!;
                        int bone = obj.GetSubObjectBoneIndex(sub);
                        obj.RemoveSubObject(sub);
                        sub.AddRef();
                        sub.SetContainer(this);
                        sub.SetTransform(PivotAt(bone).Transform);
                        if (IsInScene() && i == CurrentLod) sub.SetSceneField(Scene);
                        Levels[i].SubObjects.Add(new EnbHLodSubObject { RenderObj = sub, Pivot = bone });
                        sub.ReleaseRef();
                    }
                }
                else
                {
                    obj.AddRef();
                    obj.SetContainer(this);
                    obj.SetTransform(PivotAt(0).Transform);
                    if (IsInScene() && i == CurrentLod) obj.SetSceneField(Scene);
                    Levels[i].SubObjects.Add(new EnbHLodSubObject { RenderObj = obj, Pivot = 0 });
                }
            }
            RecalculateStaticLodFactors();
            int min = CalculateCostValueArrays(1f, ValueArray, CostArray);
            if (CurrentLod < min) SetLodLevel(min);
            Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
            UpdateSubObjectBits();
            UpdateObjSpaceBoundingVolumes();
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>vt+0x108 = 0098EA70: per level, +0x20 = 0; the polygons (vt+0x20) of its members that are not hidden at all
    /// (vt+0x174) summed; +0x1C = that sum as a float, DAT_00AE7928 (1e-6) when it is 0 or the level has no members;
    /// +0x24 = DAT_00AE7240 (1.0) - DAT_00AE7930 (0.5) / (float)(sum * sum) (FILD, FDIVR, FSUBR), DAT_00AE7244 (0) when
    /// the sum is 0.</summary>
    public override void RecalculateStaticLodFactors()
    {
        for (int i = 0; i < LodCount; i++)
        {
            var level = Levels[i];
            level.CostPerSize = 0f;
            int polys = 0;
            foreach (var entry in level.SubObjects)
                if (entry.RenderObj.IsNotHiddenAtAll()) polys += entry.RenderObj.GetNumPolys();
            level.Cost = polys != 0 ? polys : ZeroPolyCost;
            level.Value = polys != 0 ? 1f - 0.5f / unchecked(polys * polys) : 0f;
        }
    }

    /// <summary>The pivot record (tree +0x14 + index * 0xB0) the constructor, 0098F090 and 0098F1D0 read without a range
    /// check. Deviation: an index past the tree's pivots reads heap bytes past retail's pivot array; the installed
    /// BOGERIL_DOR01 names the tree BOGERIL_DOR01_A, which no installed file has, so it gets the one-pivot default tree
    /// while its members name pivot 7. Such an index gives a visible pivot with the identity transform here.</summary>
    private unsafe ref readonly EnbPivotClass PivotAt(int index)
    {
        if (index >= 0 && index < HTree!.PivotCount) return ref HTree.Pivots[index];
        return ref *s_outOfRange;
    }

    private static readonly unsafe EnbPivotClass* s_outOfRange = MakeOutOfRange();

    private static unsafe EnbPivotClass* MakeOutOfRange()
    {
        var pivot = EnbNext.RetailMath.EnbRetailHeap.StaticTable<EnbPivotClass>(typeof(EnbHLodClass));
        EnbPivotClass.Construct(pivot);
        return pivot;
    }

    /// <summary>vt+0x7C = 0098E3F0(obj): the pivot of the first entry holding obj, the levels in order, then the
    /// additional models (+0x100, count +0x10C); none -> 0.</summary>
    public override int GetSubObjectBoneIndex(EnbRenderObjClass obj)
    {
        for (int i = 0; i < LodCount; i++)
            foreach (var entry in Levels[i].SubObjects)
                if (ReferenceEquals(entry.RenderObj, obj)) return entry.Pivot;
        foreach (var entry in AdditionalModels.SubObjects)
            if (ReferenceEquals(entry.RenderObj, obj)) return entry.Pivot;
        return 0;
    }

    /// <summary>vt+0xF8 = 0098D0B0: the object box (vt+0xFC); centre = its centre, radius = sqrt((ey * ey + ez * ez) +
    /// ex * ex), the sum stored as a float before FSQRT.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        var box = default(EnbAABoxClass);
        GetObjectBox(ref box);
        sphere.Center = box.Center;
        var e = box.Extent;
        float sum = e.Y * e.Y + e.Z * e.Z + e.X * e.X;
        sphere.Radius = MathF.Sqrt(sum);
    }

    /// <summary>vt+0xFC = 0098CF90: with no bounding-box member (+0xF0 below 0 or not below the last level's count) the
    /// object box (+0xA4); else, when that member (not null) has Class_ID (vt+0xC) 0x1B (asm 0098CFE1..0098D058): its
    /// pivot's (entry +4) transform by vt+0x1CC (009C60E0), the transform validated (vt+0x4C), the orthonormal inverse of
    /// +0x1C (008C2BD0) times that (008C2CD0(inverse, bone, out)), and the member's object centre (+0xB8) and extent
    /// (+0xC4) through TransformBoundingBox 008C2F30 with it into the caller's box; otherwise nothing.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        int index = BoundingBoxIndex;
        if (index < 0 || index >= Levels[LodCount - 1].SubObjects.Count)
        {
            box = ObjBox;
            return;
        }
        var entry = Levels[LodCount - 1].SubObjects[index];
        var obj = entry.RenderObj;
        if (obj is null || obj.GetClassId() != 0x1B) return;
        // Retail reads +0xB8 / +0xC4 of any object whose Class_ID is 0x1B; in the wall only BoxRenderObjClass has them.
        var member = (EnbBoxRenderObjClass)obj;
        SimpleEvaluateBone(entry.Pivot, out var bone);
        ValidateTransform();
        var inverse = Transform.OrthonormalInverse();
        var m = EnbMatrix3D.MultiplyTransform(inverse, bone);
        box = EnbAABoxClass.TransformBoundingBox(m, new EnbAABoxClass { Center = member.ObjCenter, Extent = member.ObjExtent });
    }

    /// <summary>vt+0xF0 = 0098D110: with a bounding-box member (+0xF0 &gt;= 0) the object sphere (vt+0xF8) with the
    /// transform validated (vt+0x4C): +0x4C = M * centre (each row a*m0 + b*m1 + c*m2 + m3), +0x58 the radius; else the
    /// base refresh (vt+0x1BC when Bits lacks 0x2000).</summary>
    public override ref readonly EnbSphereClass GetBoundingSphere()
    {
        if (BoundingBoxIndex < 0) return ref base.GetBoundingSphere();
        var s = default(EnbSphereClass);
        GetObjectSphere(ref s);
        ValidateTransform();
        ref readonly var m = ref Transform;
        var c = s.Center;
        Sphere.Center = new System.Numerics.Vector3(
            c.X * m.M11 + c.Y * m.M12 + c.Z * m.M13 + m.M14,
            c.X * m.M21 + c.Y * m.M22 + c.Z * m.M23 + m.M24,
            c.X * m.M31 + c.Y * m.M32 + c.Z * m.M33 + m.M34);
        Sphere.Radius = s.Radius;
        return ref Sphere;
    }

    /// <summary>vt+0xF4 = 0098D1D0: with a bounding-box member the object box (vt+0xFC) with the transform validated
    /// (vt+0x4C) through TransformBoundingBox 008C2F30 into +0x5C; else the base refresh.</summary>
    public override ref readonly EnbAABoxClass GetBoundingBox()
    {
        if (BoundingBoxIndex < 0) return ref base.GetBoundingBox();
        var b = default(EnbAABoxClass);
        GetObjectBox(ref b);
        ValidateTransform();
        Box = EnbAABoxClass.TransformBoundingBox(Transform, b);
        return ref Box;
    }

    /// <summary>vt+0x100 = Update_Obj_Space_Bounding_Volumes 0098F1D0. The bounding-box member (+0xF0) is kept only when
    /// it is inside the last level and its Class_ID (vt+0xC) is 0x1B; else -1 and the last level is searched from its end
    /// for a 0x1B member whose name (vt+0x10), after its first '.', is "BOUNDINGBOX" (00BBB680, any case). Then with
    /// members (vt+0x60): the tree's base pose with the identity (009895B0); member 0 (vt+0x64) at its pivot (vt+0x7C)
    /// starts the sphere (vt+0xF8, the centre through the pivot transform) and the box (vt+0xFC: centre -/+ extent through
    /// 008C2E80); each later member's sphere is merged (when its radius is not 0) and its box (TransformBoundingBox
    /// 008C2F30, when any extent is not 0) widens the min / max; the sphere goes to +0x94..+0xA0, the box (centre (max +
    /// min) * 0.5, extent (max - min) * 0.5) to +0xA4..+0xB8; Bits &amp;= ~0x2000, +0xBC = 0, the container's vt+0x100.
    /// No members: +0x94..+0xB8 = 0. Every step float in the asm's order.</summary>
    public override void UpdateObjSpaceBoundingVolumes()
    {
        var top = LodCount > 0 ? Levels[LodCount - 1].SubObjects : new EnbDynamicVectorClass<EnbHLodSubObject>();
        int bb = BoundingBoxIndex;
        if (bb < 0 || top.Count <= bb || top[bb].RenderObj.GetClassId() != 0x1B) BoundingBoxIndex = -1;
        int k = top.Count;
        while (k != 0)
        {
            k--;
            if (BoundingBoxIndex != -1) break;
            var obj = top[k].RenderObj;
            if (obj.GetClassId() != 0x1B) continue;
            string name = obj.GetName() ?? "";
            int dot = name.IndexOf('.');
            if (dot >= 0) name = name.Substring(dot + 1);
            if (string.Equals(name, "BOUNDINGBOX", StringComparison.OrdinalIgnoreCase)) BoundingBoxIndex = k;
        }

        int n = GetNumSubObjects();
        if (n <= 0)
        {
            ObjSphere = default;
            ObjBox = default;
            return;
        }
        HTree!.UpdateBasePose(EnbMatrix3D.Identity);
        var first = GetSubObject(0)!;
        var m = PivotAt(GetSubObjectBoneIndex(first)).Transform;
        var s = default(EnbSphereClass);
        first.GetObjectSphere(ref s);
        float cx = s.Center.X, cy = s.Center.Y, cz = s.Center.Z, r = s.Radius;
        float tx = cz * m.M13 + cy * m.M12 + cx * m.M11 + m.M14;
        float ty = cz * m.M23 + cy * m.M22 + cx * m.M21 + m.M24;
        float tz = cz * m.M33 + cy * m.M32 + cx * m.M31 + m.M34;
        cx = tx; cy = ty; cz = tz;
        var b = default(EnbAABoxClass);
        first.GetObjectBox(ref b);
        first.ReleaseRef();
        var bmin = new System.Numerics.Vector3(b.Center.X - b.Extent.X, b.Center.Y - b.Extent.Y, b.Center.Z - b.Extent.Z);
        var bmax = new System.Numerics.Vector3(b.Extent.X + b.Center.X, b.Extent.Y + b.Center.Y, b.Extent.Z + b.Center.Z);
        EnbAABoxClass.TransformMinMaxAABox(m, bmin, bmax, out var lo, out var hi);
        for (int i = 1; i < GetNumSubObjects(); i++)
        {
            var obj = GetSubObject(i)!;
            m = PivotAt(GetSubObjectBoneIndex(obj)).Transform;
            var os = default(EnbSphereClass);
            obj.GetObjectSphere(ref os);
            float x = os.Center.X, y = os.Center.Y, z = os.Center.Z, rr = os.Radius;
            float nx = y * m.M12 + z * m.M13 + x * m.M11 + m.M14;
            float ny = y * m.M22 + z * m.M23 + x * m.M21 + m.M24;
            float nz = y * m.M32 + z * m.M33 + x * m.M31 + m.M34;
            if (rr != 0f)
            {
                float dx = nx - cx, dy = ny - cy, dz = nz - cz;
                float sq = dx * dx + dz * dz + dy * dy;
                float d = MathF.Sqrt(sq);
                if (d == 0f)
                {
                    if (r <= rr) r = rr;
                }
                else
                {
                    float t = (r + rr + d) * 0.5f;
                    if (r <= t)
                    {
                        if (rr <= t)
                        {
                            float f = (t - r) / d;
                            float ex = nx - cx, ey = ny - cy, ez = nz - cz;
                            float ax = ex * f, ay = ey * f, az = f * ez;
                            cx = ax + cx;
                            cy = cy + ay;
                            cz = cz + az;
                            r = t;
                        }
                        else
                        {
                            r = rr;
                            cx = nx; cy = ny; cz = nz;
                        }
                    }
                }
            }
            var ob = default(EnbAABoxClass);
            obj.GetObjectBox(ref ob);
            var tb = EnbAABoxClass.TransformBoundingBox(m, ob);
            if (tb.Extent.X != 0f || tb.Extent.Y != 0f || tb.Extent.Z != 0f)
            {
                float minX = tb.Center.X - tb.Extent.X, minY = tb.Center.Y - tb.Extent.Y, minZ = tb.Center.Z - tb.Extent.Z;
                if (minX < lo.X) lo.X = minX;
                if (minY < lo.Y) lo.Y = minY;
                if (minZ < lo.Z) lo.Z = minZ;
                float maxX = tb.Extent.X + tb.Center.X, maxY = tb.Extent.Y + tb.Center.Y, maxZ = tb.Extent.Z + tb.Center.Z;
                if (hi.X < maxX) hi.X = maxX;
                if (hi.Y < maxY) hi.Y = maxY;
                if (hi.Z < maxZ) hi.Z = maxZ;
            }
            obj.ReleaseRef();
        }
        ObjSphere = new EnbSphereClass { Center = new System.Numerics.Vector3(cx, cy, cz), Radius = r };
        ObjBox = new EnbAABoxClass
        {
            Center = new System.Numerics.Vector3((hi.X + lo.X) * 0.5f, (hi.Y + lo.Y) * 0.5f, (hi.Z + lo.Z) * 0.5f),
            Extent = new System.Numerics.Vector3((hi.X - lo.X) * 0.5f, (hi.Y - lo.Y) * 0.5f, (hi.Z - lo.Z) * 0.5f),
        };
        Bits &= ~EnbRenderObjBits.BoundsValid;
        TreeValid = false;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
    }

    /// <summary>The field reset every HLOD constructor and the copy 0098BE70 make.</summary>
    private void ResetHlodFields(int lodCount)
    {
        LodCount = lodCount;
        CurrentLod = 0;
        Levels = new EnbHLodLevel[lodCount];
        for (int i = 0; i < lodCount; i++) Levels[i] = new EnbHLodLevel();
        BoundingBoxIndex = -1;
        _costs = (float*)EnbRetailHeap.AllocateMemory((uint)((2 * lodCount + 1) * sizeof(float))); // not cleared: every constructor ends in 0098EE30, which writes them all
        AdditionalModels = new EnbHLodLevel();
        SnapPoints = null;
        LodBias = 1f;
    }

    /// <summary>Copy constructor 0098BE70: the animatable copy 009C53F0, the field reset, then 0098CA20 (the old members freed by 0098CDD0: a new object has none): +0xF0 and each level's max screen
    /// size copied; each level's vector sized to the source's count (vt+8; so is the additional models'), every member of every level cloned (vt+0x08) in order with its pivot and this as its
    /// container (vt+0x44), and given the scene field (vt+0x58) when the HLOD is in a scene; the same for the additional models; the LOD bias copied. Level cost and value are not copied. Then the
    /// tail 0098CA20 always runs (the slots vt+0x108 0098EA70 and vt+0x120 0098ED30 read from 00B13384 / 00B1339C): each level's cost and value (0098EA70), Calculate_Cost_Value_Arrays 0098EE30(1.0,
    /// +0xF8, +0xF4) and, when its level is above +0xE8, Set_LOD_Level 0098ED30; Bits |= 0x20000; 00942090 (the sub-object bits) and 0098F1D0 (the object-space bounds, so a copy's bounds are its own
    /// members').</summary>
    public EnbHLodClass(EnbHLodClass source) : base(source)
    {
        try
        {
            ResetHlodFields(source.LodCount);
            BoundingBoxIndex = source.BoundingBoxIndex;
            for (int i = 0; i < source.LodCount; i++)
            {
                Levels[i].SubObjects.Resize(source.Levels[i].SubObjects.Count);
                Levels[i].MaxScreenSize = source.Levels[i].MaxScreenSize;
                foreach (var entry in source.Levels[i].SubObjects)
                {
                    var clone = entry.RenderObj.Clone();
                    clone.SetContainer(this);
                    if (IsInScene()) clone.SetSceneField(Scene);
                    Levels[i].SubObjects.Add(new EnbHLodSubObject { RenderObj = clone, Pivot = entry.Pivot });
                }
            }
            AdditionalModels.SubObjects.Resize(source.AdditionalModels.SubObjects.Count);
            foreach (var entry in source.AdditionalModels.SubObjects)
            {
                var clone = entry.RenderObj.Clone();
                clone.SetContainer(this);
                if (IsInScene()) clone.SetSceneField(Scene);
                AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = clone, Pivot = entry.Pivot });
            }
            LodBias = source.LodBias;
            RecalculateStaticLodFactors();
            int min = CalculateCostValueArrays(1f, ValueArray, CostArray);
            if (CurrentLod < min) SetLodLevel(min);
            Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
            UpdateSubObjectBits();
            UpdateObjSpaceBoundingVolumes();
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>vt+0x60 = 0098E020: every level's members plus the additional models.</summary>
    public override int GetNumSubObjects()
    {
        int count = AdditionalModels.SubObjects.Count;
        foreach (var level in Levels) count += level.SubObjects.Count;
        return count;
    }

    /// <summary>vt+0x64 = 0098E050: the levels in order, then the additional models, the object returned with a reference
    /// added (+4 += 1); past the end retail reads the additional models' array past its count (null here).</summary>
    public override EnbRenderObjClass? GetSubObject(int index)
    {
        foreach (var level in Levels)
        {
            if (index < level.SubObjects.Count) return Referenced(level.SubObjects[index].RenderObj);
            index -= level.SubObjects.Count;
        }
        return index < AdditionalModels.SubObjects.Count ? Referenced(AdditionalModels.SubObjects[index].RenderObj) : null;
    }

    /// <summary>vt+0x140 Create_Decal = 0098F9E0: over every level (+0xE4; level +0x28 apart from +0xEC) each member
    /// (data +4, count +0x10 re-read each pass) gets vt+0x140(generator); then every additional model (+0x100, count
    /// +0x10C re-read each pass) the same. No reference taken, no null test.</summary>
    public override void CreateDecal(EnbDecalGeneratorClass generator, EnbMeshRenderer renderer)
    {
        for (int lod = 0; lod < LodCount; lod++)
        {
            var level = Levels[lod];
            for (int i = 0; i < level.SubObjects.Count; i++) level.SubObjects[i].RenderObj.CreateDecal(generator, renderer);
        }
        for (int i = 0; i < AdditionalModels.SubObjects.Count; i++) AdditionalModels.SubObjects[i].RenderObj.CreateDecal(generator, renderer);
    }

    private static EnbRenderObjClass Referenced(EnbRenderObjClass obj)
    {
        obj.AddRef();
        return obj;
    }

    /// <summary>vt+0x58 = 0098DF20: the base 00942190, then the current level's members and the additional models.</summary>
    public override void SetSceneField(IEnbSceneClass? scene)
    {
        SetSceneFieldBase(scene);
        foreach (var entry in Levels[CurrentLod].SubObjects) entry.RenderObj.SetSceneField(scene);
        foreach (var entry in AdditionalModels.SubObjects) entry.RenderObj.SetSceneField(scene);
    }

    /// <summary>vt+0x5C = 0098DFA0(scene): the same members, each with the scene, then the base 009421A0.</summary>
    public override void ClearSceneField(IEnbSceneClass? scene)
    {
        foreach (var entry in Levels[CurrentLod].SubObjects) entry.RenderObj.ClearSceneField(scene);
        foreach (var entry in AdditionalModels.SubObjects) entry.RenderObj.ClearSceneField(scene);
        ClearSceneFieldBase();
    }

    /// <summary>vt+0x84 = Add_Sub_Object_To_Bone 0098E4B0: a pivot outside the tree (+0xC0 +0x10) changes nothing and
    /// gives 0; otherwise the object takes the LOD bias (vt+0x12C(+0x12C)), a reference (+4 + 1), this container
    /// (vt+0x44) and the pivot's animation-hidden state (vt+0x18C(pivot +0x78 == 0)), joins the additional models (+0x100
    /// {obj, pivot}, count +0x10C); then this Update_Sub_Object_Bits (vt+0x1C0 = 00942090, slot 00B1343C) and
    /// Update_Obj_Space_Bounding_Volumes (vt+0x100 = 0098F1D0), +0xBC = 0, Bits |= 0x20000, and in a scene (vt+0x1AC,
    /// thunk 004182A0 -> 00463290) the object's vt+0x58(+0x7C). 1 when the entry was stored, 0 when the vector could not
    /// grow; every other step runs either way.</summary>
    public override bool AddSubObjectToBone(EnbRenderObjClass obj, int pivot)
    {
        if (HTree is null || pivot < 0 || pivot >= HTree.PivotCount) return false;
        obj.SetLodBias(LodBias);
        obj.AddRef();
        obj.SetContainer(this);
        obj.SetAnimationHidden(HTree.Pivots[pivot].Visible == 0);
        bool stored = AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = obj, Pivot = pivot });
        UpdateSubObjectBits();
        UpdateObjSpaceBoundingVolumes();
        TreeValid = false;
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
        if (IsInScene()) obj.SetSceneField(Scene);
        return stored;
    }

    /// <summary>vt+0xA0 = 0098E5D0: Clear_Animation 009C58E0, then Bits |= 0x20000.</summary>
    public override void SetAnimation()
    {
        ClearAnimation();
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x94 = 0098E660(combo): Set_Animation(combo) 009C5BB0, then Bits |= 0x20000.</summary>
    public override void SetAnimation(EnbHAnimComboClass? combo)
    {
        base.SetAnimation(combo);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x68 = Add_Sub_Object 0098E0D0: vt+0x84(obj, 0).</summary>
    public override int AddSubObject(EnbRenderObjClass obj)
    {
        AddSubObjectToBone(obj, 0);
        return 0;
    }

    /// <summary>vt+0x74 = 0098E290(bone): the sub-objects of every level, then the additional models, whose pivot is the
    /// bone, counted.</summary>
    public override int GetNumSubObjectsOnBone(int bone)
    {
        int count = 0;
        foreach (var level in Levels)
            foreach (var entry in level.SubObjects)
                if (entry.Pivot == bone) count++;
        foreach (var entry in AdditionalModels.SubObjects)
            if (entry.Pivot == bone) count++;
        return count;
    }

    /// <summary>vt+0x78 = 0098E300(index, bone): the index-th sub-object on the bone in the same order, with a reference
    /// (+4 + 1); 0 when there is none.</summary>
    public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone)
    {
        int seen = 0;
        for (int i = 0; i <= LodCount; i++)
        {
            foreach (var entry in (i < LodCount ? Levels[i] : AdditionalModels).SubObjects)
            {
                if (entry.Pivot != bone) continue;
                if (seen == index)
                {
                    entry.RenderObj.RefCount++;
                    return entry.RenderObj;
                }
                seen++;
            }
        }
        return null;
    }

    /// <summary>vt+0x6C = Remove_Sub_Object 0098E0F0: null gives 0. The levels in order (+0xEC, count +0xE4), then the
    /// additional models (+0x100, count +0x10C), searched for the first entry holding the object; found, it leaves its
    /// vector (the rest shift down). The flag [ESP+0x13] that gates the scene step is set only when the entry was in the
    /// current level (+0xE8) or in the additional models. Then the object's vt+0x44(0); with that flag and this in a
    /// scene (vt+0x1AC) the object's vt+0x5C(+0x7C); its reference released (+4 - 1, vt+0 at 0); this
    /// Update_Sub_Object_Bits (vt+0x1C0 = 00942090) and Update_Obj_Space_Bounding_Volumes (vt+0x100 = 0098F1D0); 1. Not
    /// found: 0.</summary>
    public override int RemoveSubObject(EnbRenderObjClass obj)
    {
        if (obj is null) return 0;
        bool found = false, sceneStep = false;
        for (int i = 0; i < LodCount && !found; i++)
        {
            int index = IndexOf(Levels[i].SubObjects, obj);
            if (index < 0) continue;
            Levels[i].SubObjects.DeleteAt(index);
            found = true;
            if (i == CurrentLod) sceneStep = true;
        }
        if (!found)
        {
            int index = IndexOf(AdditionalModels.SubObjects, obj);
            if (index < 0) return 0;
            AdditionalModels.SubObjects.DeleteAt(index);
            sceneStep = true;
        }
        obj.SetContainer(null);
        if (sceneStep && IsInScene()) obj.ClearSceneField(Scene);
        obj.ReleaseRef();
        UpdateSubObjectBits();
        UpdateObjSpaceBoundingVolumes();
        return 1;
    }

    // The walk of 0098E0F0: the first entry whose object is obj, -1 for none.
    private static int IndexOf(EnbDynamicVectorClass<EnbHLodSubObject> entries, EnbRenderObjClass obj)
    {
        for (int i = 0; i < entries.Count; i++)
            if (ReferenceEquals(entries[i].RenderObj, obj)) return i;
        return -1;
    }

    /// <summary>vt+0x50 = Set_Transform 0098DEE0: 009C5840 (the matrix, tree invalid), then Bits |= 0x20000.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x54 = Set_Position 0098DF00: 009C5860 (the translation, tree invalid), then Bits |= 0x20000.</summary>
    public override void SetPosition(System.Numerics.Vector3 p)
    {
        base.SetPosition(p);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x184 = Set_Hidden 0098FB10: every additional model (+0x100, the count +0x10C read once) of Class_ID 0xF gets
    /// vt+0x184(hidden); then this object's bit 0x200 as the base.</summary>
    public override void SetHidden(bool hidden)
    {
        var extra = AdditionalModels.SubObjects;
        int n = extra.Count;
        for (int i = 0; i < n; i++)
            if (extra[i].RenderObj.GetClassId() == 0xF) extra[i].RenderObj.SetHidden(hidden);
        base.SetHidden(hidden);
    }

    /// <summary>vt+0x90 = Update_Sub_Object_Transforms 0098F090: the hierarchy update 009C5DD0, then every member of every level and every additional model takes its pivot's transform (vt+0x50) and
    /// animation-hidden state (vt+0x18C) and updates its own sub-objects (vt+0x90); Bits &amp;= ~0x20000.</summary>
    public override void UpdateSubObjectTransforms()
    {
        UpdateHierarchy();
        for (int i = 0; i <= LodCount; i++)
            foreach (var entry in (i < LodCount ? Levels[i] : AdditionalModels).SubObjects)
            {
                ref readonly var pivot = ref PivotAt(entry.Pivot);
                entry.RenderObj.SetTransform(pivot.Transform);
                entry.RenderObj.SetAnimationHidden(pivot.Visible == 0);
                entry.RenderObj.UpdateSubObjectTransforms();
            }
        Bits &= ~EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x120 = Set_LOD_Level 0098ED30: the level clamped to [0, LodCount - 1]; a new level swaps the scene
    /// membership (vt+0x1AC): the old level's members leave (vt+0x5C), +0xE8 changes, the new level's members join
    /// (vt+0x58). The additional models stay.</summary>
    public override void SetLodLevel(int level)
    {
        level = Math.Clamp(level, 0, LodCount - 1);
        if (level == CurrentLod) return;
        if (IsInScene())
            foreach (var entry in Levels[CurrentLod].SubObjects) entry.RenderObj.ClearSceneField(Scene);
        CurrentLod = level;
        if (IsInScene())
            foreach (var entry in Levels[CurrentLod].SubObjects) entry.RenderObj.SetSceneField(Scene);
    }

    /// <summary>vt+0x10C = 0098EB60: one level up with 0098ED30's scene moves, only while +0xE8 &lt; +0xE4 - 1.</summary>
    public override void IncrementLod()
    {
        if (CurrentLod < LodCount - 1) SetLodLevel(CurrentLod + 1);
    }

    /// <summary>vt+0x110 = 0098EC30: one level down with 0098ED30's scene moves, only while +0xE8 &gt; 0.</summary>
    public override void DecrementLod()
    {
        if (CurrentLod > 0) SetLodLevel(CurrentLod - 1);
    }

    /// <summary>vt+0x114 = Get_Cost 0098ECF0: +0xF4[+0xE8].</summary>
    public override float GetCost() => CostArray[CurrentLod];

    /// <summary>vt+0x118 = Get_Value 0098ED00: +0xF8[+0xE8].</summary>
    public override float GetValue() => ValueArray[CurrentLod];

    /// <summary>vt+0x11C = Get_Post_Increment_Value 0098ED10: +0xF8[+0xE8 + 1].</summary>
    public override float GetPostIncrementValue() => ValueArray[CurrentLod + 1];

    /// <summary>vt+0x124 = 0098EE10: +0xE8.</summary>
    public override int GetLodLevel() => CurrentLod;

    /// <summary>vt+0x128 = 0098EE20: +0xE4.</summary>
    public override int GetLodCount() => LodCount;

    /// <summary>vt+0x1E0 = 0098D350(lod): the level's model count (level +0x10), 0 for a level outside 0..+0xE4.</summary>
    public int GetLodModelCount(int lod) => lod > -1 && lod < LodCount ? Levels[lod].SubObjects.Count : 0;

    /// <summary>vt+0x200 = 0098F920(lod, obj, bone) (thiscall RET 0xC): the object's reference + 1, this its container
    /// (vt+0x44), its transform (vt+0x50) the bone's pivot transform (+0xC0 +0x14, + 0x48 + bone * 0xB0), in a scene (vt+0x1AC)
    /// with lod the current level (+0xE8) its vt+0x58(+0x7C); then {obj, bone} appended to the level lod (count +0x10; a full
    /// vector that cannot grow leaves it out: the object keeps the reference and the container). vt+0x1DC = 0098D2E0 reads
    /// +0xE4 (<see cref="LodCount"/>).</summary>
    public void AddLodModel(int lod, EnbRenderObjClass obj, int bone)
    {
        obj.AddRef();
        obj.SetContainer(this);
        obj.SetTransform(PivotAt(bone).Transform);
        if (IsInScene() && lod == CurrentLod) obj.SetSceneField(Scene);
        Levels[lod].SubObjects.Add(new EnbHLodSubObject { RenderObj = obj, Pivot = bone });
    }

    /// <summary>vt+0x1E8 = Get_Lod_Model 0098D3C0(lod, i): as vt+0x1E4, the model found (not null) with its reference
    /// count + 1.</summary>
    public EnbRenderObjClass? GetLodModel(int lod, int index)
    {
        var model = PeekLodModel(lod, index);
        model?.AddRef();
        return model;
    }

    /// <summary>vt+0x134 Get_Current_LOD 0098EF30: vt+0x1E0(+0xE8) 0 -&gt; null (EAX left 0); else
    /// vt+0x1E8(+0xE8, 0), referenced.</summary>
    public override EnbRenderObjClass? GetCurrentLod()
    {
        if (GetLodModelCount(CurrentLod) == 0) return null;
        return GetLodModel(CurrentLod, 0);
    }

    /// <summary>vt+0x1E4 = 0098D380(lod, i): the level's model i (entry +0, no reference added); null for a level outside
    /// 0..+0xE4 or i not below the count (i is not tested against 0).</summary>
    public EnbRenderObjClass? PeekLodModel(int lod, int index)
        => lod > -1 && lod < LodCount && index < Levels[lod].SubObjects.Count ? Levels[lod].SubObjects[index].RenderObj : null;

    /// <summary>vt+0x1EC = 0098D400(lod, i): the bone of the level's model i (entry +4); 0 outside, as vt+0x1E4.</summary>
    public int GetLodModelBone(int lod, int index)
        => lod > -1 && lod < LodCount && index < Levels[lod].SubObjects.Count ? Levels[lod].SubObjects[index].Pivot : 0;

    /// <summary>vt+0x1F0 = 0098D440: the additional model count (+0x10C).</summary>
    public int GetAdditionalModelCount() => AdditionalModels.SubObjects.Count;

    /// <summary>vt+0x1F4 = 0098D450(i): additional model i (+0x100 entry +0, no reference added); null outside 0..+0x10C.</summary>
    public EnbRenderObjClass? PeekAdditionalModel(int index)
        => index > -1 && index < AdditionalModels.SubObjects.Count ? AdditionalModels.SubObjects[index].RenderObj : null;

    /// <summary>vt+0x1FC = 0098D4B0(i): the bone of additional model i (entry +4); 0 outside 0..+0x10C.</summary>
    public int GetAdditionalModelBone(int index)
        => index > -1 && index < AdditionalModels.SubObjects.Count ? AdditionalModels.SubObjects[index].Pivot : 0;

    /// <summary>vt+0xD0 Cast_Ray = 0098E680: Bits 0x20000 first updates the sub-object transforms (vt+0x90); then every
    /// sub-object of the top level (+0xEC, the last of +0xE4) and every additional model (+0x100, count +0x10C) casts
    /// (vt+0xD0), or-ed.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test)
    {
        if ((Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0) UpdateSubObjectTransforms();
        bool hit = false;
        var top = Levels[LodCount - 1].SubObjects;
        for (int i = 0; i < top.Count; i++) hit |= top[i].RenderObj.CastRay(ref test);
        var extra = AdditionalModels.SubObjects;
        for (int i = 0; i < extra.Count; i++) hit |= extra[i].RenderObj.CastRay(ref test);
        return hit;
    }

    /// <summary>vt+0xD8 Cast_OBBox = 0098E7C0: as Cast_Ray 0098E680 with vt+0xD8: Bits 0x20000 first (vt+0x90),
    /// then the top level's sub-objects (+0xEC + (+0xE4 - 1) * 0x28) and the additional models (+0x100, count
    /// +0x10C), each vt+0xD8, or-ed, no early out.</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
    {
        if ((Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0) UpdateSubObjectTransforms();
        bool hit = false;
        var top = Levels[LodCount - 1].SubObjects;
        for (int i = 0; i < top.Count; i++) hit |= top[i].RenderObj.CastOBBox(ref test);
        var extra = AdditionalModels.SubObjects;
        for (int i = 0; i < extra.Count; i++) hit |= extra[i].RenderObj.CastOBBox(ref test);
        return hit;
    }

    /// <summary>vt+0xD4 = 0098E720: as Cast_Ray 0098E680 with vt+0xD4.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test)
    {
        if ((Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0) UpdateSubObjectTransforms();
        bool hit = false;
        var top = Levels[LodCount - 1].SubObjects;
        for (int i = 0; i < top.Count; i++) hit |= top[i].RenderObj.CastAABox(ref test);
        var extra = AdditionalModels.SubObjects;
        for (int i = 0; i < extra.Count; i++) hit |= extra[i].RenderObj.CastAABox(ref test);
        return hit;
    }

    /// <summary>vt+0xDC = 0098E860: as Cast_Ray 0098E680 with vt+0xDC.</summary>
    public override bool IntersectAABox(in EnbAABoxIntersectionTest test)
    {
        if ((Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0) UpdateSubObjectTransforms();
        bool hit = false;
        var top = Levels[LodCount - 1].SubObjects;
        for (int i = 0; i < top.Count; i++) hit |= top[i].RenderObj.IntersectAABox(test);
        var extra = AdditionalModels.SubObjects;
        for (int i = 0; i < extra.Count; i++) hit |= extra[i].RenderObj.IntersectAABox(test);
        return hit;
    }

    /// <summary>vt+0xE0 = 0098E900: as Cast_Ray 0098E680 with vt+0xE0.</summary>
    public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test)
    {
        if ((Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0) UpdateSubObjectTransforms();
        bool hit = false;
        var top = Levels[LodCount - 1].SubObjects;
        for (int i = 0; i < top.Count; i++) hit |= top[i].RenderObj.IntersectOBBox(test);
        var extra = AdditionalModels.SubObjects;
        for (int i = 0; i < extra.Count; i++) hit |= extra[i].RenderObj.IntersectOBBox(test);
        return hit;
    }

    /// <summary>vt+0x144 Delete_Decal = 0098FA70: every member of every level and every additional model gets vt+0x144(id).</summary>
    public override void DeleteDecal(uint decalId)
    {
        for (int i = 0; i <= LodCount; i++)
        {
            var subs = (i < LodCount ? Levels[i] : AdditionalModels).SubObjects;
            for (int k = 0; k < subs.Count; k++) subs[k].RenderObj.DeleteDecal(decalId);
        }
    }

    /// <summary>vt+0x98 = 0098E620: Set_Animation(anim0, frame0, anim1, frame1, ratio) 009C5A80, then Bits |= 0x20000.</summary>
    public override void SetAnimation(EnbHAnimClass? anim0, float frame0, EnbHAnimClass? anim1, float frame1, float ratio)
    {
        base.SetAnimation(anim0, frame0, anim1, frame1, ratio);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x9C = 0098E5F0: Set_Animation(anim, frame, play mode) 009C5980, then Bits |= 0x20000.</summary>
    public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode)
    {
        base.SetAnimation(anim, frame, playMode);
        Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x154 = 0098F030: +0x124's count (+0x10), 0 without it.</summary>
    public override int GetNumSnapPoints() => SnapPoints?.Points.Count ?? 0;

    /// <summary>vt+0x158 = 0098F050(i, out): +0x124's point i (data +4, no bounds test); without it (0, 0, 0).</summary>
    public override void GetSnapPoint(int index, ref System.Numerics.Vector3 point)
        => point = SnapPoints is { } s ? s.Points[index] : System.Numerics.Vector3.Zero;

    /// <summary>vt+0x160 = 0098BDE0: Scale(x, y, z) does nothing.</summary>
    public override void Scale(float x, float y, float z) { }

    /// <summary>vt+0x164 Scale = 0098EF60: nothing when the scale equals 1.0f (00AE7240; FCOMP, TEST AH,0x40: unordered
    /// too). Otherwise every sub-object of every level (+0xE4) and every additional model scaled (vt+0x164), the tree
    /// (+0xC0) scaled (0098A0A0), +0xBC = 0, and the container's (vt+0x48) vt+0x100.</summary>
    public override void Scale(float scale)
    {
        if (scale == 1f || float.IsNaN(scale)) return;
        for (int l = 0; l < LodCount; l++)
        {
            var subs = Levels[l].SubObjects;
            for (int i = 0; i < subs.Count; i++) subs[i].RenderObj.Scale(scale);
        }
        var extra = AdditionalModels.SubObjects;
        for (int i = 0; i < extra.Count; i++) extra[i].RenderObj.Scale(scale);
        HTree!.Scale(scale);
        TreeValid = false;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
    }

    /// <summary>vt+0x24 = Render 0098DD50, for a visible HLOD (vt+0x174): 009C5700 (the frame advance and the sub-object
    /// update when the tree is invalid or Bits has 0x20000, vt+0x90), the current
    /// level's members (vt+0x24), then the additional models, each first given this LOD level (vt+0x120 with vt+0x124)
    /// when Bits has 0x10000. No cull here: each mesh culls in 0093F390.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (!IsNotHiddenAtAll()) return;
        UpdateForRender();
        foreach (var entry in Levels[CurrentLod].SubObjects) entry.RenderObj.Render(ref rinfo);
        foreach (var entry in AdditionalModels.SubObjects)
        {
            if ((Bits & EnbRenderObjBits.SyncAdditionalLod) != 0) entry.RenderObj.SetLodLevel(GetLodLevel());
            entry.RenderObj.Render(ref rinfo);
        }
    }

    /// <summary>vt+0x20 = Get_Num_Polys 0098DCA0: the visible members of the current level and the visible additional models.</summary>
    public override int GetNumPolys()
    {
        int polys = 0;
        foreach (var entry in Levels[CurrentLod].SubObjects)
            if (entry.RenderObj.IsNotHiddenAtAll()) polys += entry.RenderObj.GetNumPolys();
        foreach (var entry in AdditionalModels.SubObjects)
            if (entry.RenderObj.IsNotHiddenAtAll()) polys += entry.RenderObj.GetNumPolys();
        return polys;
    }

    /// <summary>vt+0x104 = Prepare_LOD 0098E9A0, only when not hidden at all (vt+0x174): f = Get_Screen_Size (vt+0x15C);
    /// fewer than 2 levels (+0xE4) add Get_Cost (vt+0x114) to the optimizer's total; otherwise the cost / value arrays
    /// (+0xF4 / +0xF8, vt+0x130) are filled, a current level (+0xE8) below their minimum is raised to it (vt+0x120) and the
    /// HLOD is listed (0096F0C0); then each visible additional model (+0x100, count +0x10C) prepares its own LOD
    /// (vt+0x104).</summary>
    public override void PrepareLod(EnbCameraClass camera)
    {
        if (!IsNotHiddenAtAll()) return;
        float f = GetScreenSize(camera);
        if (LodCount < 2)
        {
            EnbPredictiveLodOptimizer.TotalCost += GetCost();
        }
        else
        {
            int min = CalculateCostValueArrays(f, ValueArray, CostArray);
            if (CurrentLod < min) SetLodLevel(min);
            EnbPredictiveLodOptimizer.Add(this);
        }
        foreach (var entry in AdditionalModels.SubObjects)
        {
            if (!entry.RenderObj.IsNotHiddenAtAll()) continue;
            if (entry.RenderObj.IsOutsideBudget) entry.RenderObj.ShowBest();        // not in retail
            else entry.RenderObj.PrepareLod(camera);
        }
    }

    public override void ShowBest()
    {
        base.ShowBest();
        foreach (var entry in AdditionalModels.SubObjects)
            if (entry.RenderObj.IsNotHiddenAtAll()) entry.RenderObj.ShowBest();
    }

    /// <summary>vt+0x130 = Calculate_Cost_Value_Arrays 0098EE30(f, values, costs): costs[i] = f * level +0x20 + level
    /// +0x1C; the levels whose max screen size (+0x18) is below f, and the first one that is not, value DAT_00B1155C
    /// (FLT_MAX); each later level level +0x24 * bias (+0x12C) * f / its cost; values[count] = DAT_00B11560 (-1); returns
    /// that first level (the last one when every max screen size is below f). CurrentLod is not changed.</summary>
    public override int CalculateCostValueArrays(float screenSize, Span<float> values, Span<float> costs)
    {
        float f = screenSize;
        int n = LodCount;
        for (int i = 0; i < n; i++) costs[i] = f * Levels[i].CostPerSize + Levels[i].Cost;
        int min = 0;
        while (min < n && !(f <= Levels[min].MaxScreenSize))
        {
            values[min] = EnbPredictiveLodOptimizer.AtMinLod;
            min++;
        }
        if (min < n) values[min] = EnbPredictiveLodOptimizer.AtMinLod;
        else min = n - 1;
        for (int j = min + 1; j < n; j++) values[j] = Levels[j].Value * LodBias * f / costs[j];
        values[n] = EnbPredictiveLodOptimizer.AtMaxLod;
        return min;
    }

    /// <summary>vt+0x12C = 0098D2F0: +0x12C = bias (whether it reaches the members is not traced).</summary>
    public override void SetLodBias(float bias) => LodBias = bias;

    /// <summary>vt+0x08 = Clone 0098CF60: a new HLOD by the copy constructor 0098BE70.</summary>
    public override EnbRenderObjClass Clone() => new EnbHLodClass(this);
    /// <summary>vt+0x0C = 0098BDD0: 0x19.</summary>
    public override int GetClassId() => 0x19;

    /// <summary>vt+4 0098BDF0: 0098CDD0, then the additional-model vector's storage freed (+0xFC), then 009C5490. 0098CDD0:
    /// per level each member's slot cleared, its container cleared (vt+0x44(0)) and it released, the level's vector
    /// cleared (vt+0xC) and given its old size again (vt+8); the level array deleted (vt+0(3)), +0xEC = 0, +0xE4 = 0; +0xF4 / +0xF8 freed; each additional model the
    /// same, and so its vector; +0x124 released through its +0x18 part (+0x1C the count) when set and cleared;
    /// +0x128 released through its +0x10 part (+0x14 the count) and cleared.</summary>
    protected override void Destruct()
    {
        for (int i = 0; i < LodCount; i++)
        {
            var level = Levels[i];
            for (int j = 0; j < level.SubObjects.Count; j++)
            {
                var obj = level.SubObjects[j].RenderObj;
                level.SubObjects[j].RenderObj = null!;
                obj.SetContainer(null);
                obj.ReleaseRef();
            }
            level.SubObjects.Clear();       // retail gives it its old size again (vt+8) and frees that with the vector, a line later
        }
        Levels = [];
        LodCount = 0;
        EnbRetailHeap.FreeMemory(_costs);
        _costs = null;
        for (int j = 0; j < (AdditionalModels?.SubObjects.Count ?? 0); j++)
        {
            var obj = AdditionalModels!.SubObjects[j].RenderObj;
            AdditionalModels.SubObjects[j].RenderObj = null!;
            obj.SetContainer(null);
            obj.ReleaseRef();
        }
        AdditionalModels?.SubObjects.Clear();
        SnapPoints?.ReleaseRef();
        SnapPoints = null;
        DefinitionObject128?.ReleaseRef();
        DefinitionObject128 = null;
        base.Destruct();
    }
}
