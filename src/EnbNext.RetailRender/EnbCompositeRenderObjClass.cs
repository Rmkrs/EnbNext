namespace EnbNext.RetailRender;

/// <summary>CompositeRenderObjClass (vtables 00B12F70 / 00B12F5C at +8 / 00B12F58 at +0x10): +0x8C the name and +0x90 the
/// base model name, both StringBuffers built empty.</summary>
public abstract class EnbCompositeRenderObjClass : EnbRenderObjClass
{
    /// <summary>+0x8C ("" when built).</summary>
    public string Name = "";
    /// <summary>+0x90 ("" when built).</summary>
    public string BaseModelName = "";
    /// <summary>+0x94..+0xA0: the object-space sphere an HLOD's Update_Obj_Space_Bounding_Volumes (0098F1D0) writes.</summary>
    public EnbSphereClass ObjSphere;
    /// <summary>+0xA4..+0xB8: the object-space box 0098F1D0 writes (centre, extent).</summary>
    public EnbAABoxClass ObjBox;

    /// <summary>00985DF0: base 00941880, the two names empty.</summary>
    protected EnbCompositeRenderObjClass() { }

    /// <summary>00985EF0: the DEFAULT base 00941880 (none of the source's base fields come across), the source's name
    /// (vt+0x10) when it has one, and its base model name (vt+0x18; none gives the shared empty string DAT_00BDA908).</summary>
    protected EnbCompositeRenderObjClass(EnbCompositeRenderObjClass source)
    {
        if (source.GetName() is { } name) Name = name;
        BaseModelName = source.BaseModelName ?? "";
    }

    /// <summary>vt+0x18 = 00986A50: +0x90, or null when it is empty (its first char is DAT_00C1DD7C).</summary>
    public override string? GetBaseModelName() => string.IsNullOrEmpty(BaseModelName) ? null : BaseModelName;

    /// <summary>vt+0x10 = Get_Name 00986140: +0x8C.</summary>
    public override string? GetName() => Name;

    /// <summary>vt+0xD0 Cast_Ray = 00986370: over i below vt+0x60 (read again each pass) the sub-object vt+0x64(i) casts
    /// (vt+0xD0) and is released; the results or-ed.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test)
    {
        bool hit = false;
        if (GetNumSubObjects() < 1) return false;
        int i = 0;
        do
        {
            var sub = GetSubObject(i)!;
            hit |= sub.CastRay(ref test);
            sub.ReleaseRef();
            i++;
        } while (i < GetNumSubObjects());
        return hit;
    }

    /// <summary>vt+0x140 Create_Decal = 00986550 (the slot of 00B12F70, the collection 00B134F8, DistLOD 00B1401C and
    /// Animatable3DObjClass 00B14560): with vt+0x60 above 0, over i below vt+0x60 (read again each pass) the sub-object
    /// vt+0x64(i) gets vt+0x140(generator) and is released (no null test).</summary>
    public override void CreateDecal(EnbDecalGeneratorClass generator, EnbMeshRenderer renderer)
    {
        if (GetNumSubObjects() <= 0) return;
        int i = 0;
        do
        {
            var sub = GetSubObject(i)!;
            sub.CreateDecal(generator, renderer);
            sub.ReleaseRef();
            i++;
        } while (i < GetNumSubObjects());
    }

    /// <summary>vt+0xD8 Cast_OBBox = 00986430: as Cast_Ray 00986370 with vt+0xD8 (also the slot of
    /// Animatable3DObjClass 00B14560).</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
    {
        bool hit = false;
        if (GetNumSubObjects() < 1) return false;
        int i = 0;
        do
        {
            var sub = GetSubObject(i)!;
            hit |= sub.CastOBBox(ref test);
            sub.ReleaseRef();
            i++;
        } while (i < GetNumSubObjects());
        return hit;
    }

    /// <summary>vt+0xD4 = 009863D0: over i below vt+0x60 (read again each pass) the sub-object vt+0x64(i) gets vt+0xD4 and is
    /// released; the results or-ed, false without any.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test)
    {
        bool hit = false;
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            hit |= sub.CastAABox(ref test);
            sub.ReleaseRef();
        }
        return hit;
    }

    /// <summary>vt+0xDC = 00986490: over i below vt+0x60 (read again each pass) the sub-object vt+0x64(i) gets vt+0xDC and is
    /// released; the results or-ed, false without any.</summary>
    public override bool IntersectAABox(in EnbAABoxIntersectionTest test)
    {
        bool hit = false;
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            hit |= sub.IntersectAABox(test);
            sub.ReleaseRef();
        }
        return hit;
    }

    /// <summary>vt+0xE0 = 009864F0: over i below vt+0x60 (read again each pass) the sub-object vt+0x64(i) gets vt+0xE0 and is
    /// released; the results or-ed, false without any.</summary>
    public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test)
    {
        bool hit = false;
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            hit |= sub.IntersectOBBox(test);
            sub.ReleaseRef();
        }
        return hit;
    }

    /// <summary>vt+0x144 = 009865A0: over i below vt+0x60 (read again each pass) the sub-object vt+0x64(i) gets vt+0x144 and is
    /// released.</summary>
    public override void DeleteDecal(uint decalId)
    {
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            sub.DeleteDecal(decalId);
            sub.ReleaseRef();
        }
    }

    /// <summary>vt+0x30 = 00986100: over i below vt+0x60 (read again each pass) the sub-object vt+0x64(i) gets vt+0x30 and is
    /// released.</summary>
    public override void Restart()
    {
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            sub.Restart();
            sub.ReleaseRef();
        }
    }

    /// <summary>vt+0x20 = 00986260: the sum of the sub-objects' vt+0x20 (each vt+0x64(i), released; vt+0x60 read again each
    /// pass), 0 without any.</summary>
    public override int GetNumPolys()
    {
        int sum = 0;
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            sum += sub.GetNumPolys();
            sub.ReleaseRef();
        }
        return sum;
    }

    /// <summary>vt+0x14C Set_User_Data = 009869F0: +0x84; with recursive every sub-object (vt+0x64(i), vt+0x60 read again each
    /// pass, released) gets vt+0x14C(data, recursive).</summary>
    public override void SetUserData(object? value, bool recursive)
    {
        UserData = value;
        if (!recursive) return;
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            sub.SetUserData(value, recursive);
            sub.ReleaseRef();
        }
    }

    /// <summary>vt+0xF8 = 0077BFA0: +0x94..+0xA0.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = ObjSphere;

    /// <summary>vt+0xFC = 0077BFE0: +0xA4..+0xB8.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box) => box = ObjBox;

    /// <summary>vt+0x58 = 009862B0(scene): the base 00942190, then over i below vt+0x60 (read again each pass) the
    /// sub-object vt+0x64(i) gets vt+0x58(scene) and is released (no null test).</summary>
    public override void SetSceneField(IEnbSceneClass? scene)
    {
        SetSceneFieldBase(scene);
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            sub.SetSceneField(scene);
            sub.ReleaseRef();
        }
    }

    /// <summary>vt+0x5C = 00986310(scene): first each sub-object (vt+0x60 read again each pass, vt+0x64(i)) gets vt+0x5C
    /// and is released, then the base 009421A0.</summary>
    public override void ClearSceneField(IEnbSceneClass? scene)
    {
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var sub = GetSubObject(i)!;
            sub.ClearSceneField(scene);
            sub.ReleaseRef();
        }
        ClearSceneFieldBase();
    }

    /// <summary>vt+0x14 = Set_Name 00986150: a null name keeps the old one.</summary>
    public override void SetName(string? name)
    {
        if (name is not null) Name = name;
    }

    /// <summary>vt+0x100 = Update_Obj_Space_Bounding_Volumes 009865F0. With sub-objects (vt+0x60): sub-object 0 (vt+0x64)
    /// writes its object sphere (vt+0xF8) straight into +0x94 and gives its object box (vt+0xFC), is released, and the
    /// box starts min = centre - extent, max = extent + centre. Each later one (the count read again each pass): its
    /// sphere and box; a sphere whose radius is not 0 (FCOM C3: equal or unordered skips) merges: d = sqrt((dz * dz + dy
    /// * dy) + dx * dx) (new - this); d 0: the larger radius; else t = ((r new + r this) + d) * 0.5, nothing when t is
    /// below r this, the new sphere when t is below r new, else centre += (new - this) * ((t - r this) / d) and r = t. A
    /// box with any extent not 0 widens min (below or unordered) and max (strictly above). It is released. Then
    /// +0xA4..+0xB8 = (max + min) * 0.5 and (max - min) * 0.5, Bits &amp;= ~0x2000 and the container's (vt+0x48)
    /// vt+0x100. No sub-objects: +0x94..+0xB8 = 0.</summary>
    public override void UpdateObjSpaceBoundingVolumes()
    {
        if (GetNumSubObjects() <= 0)
        {
            ObjSphere = default;
            ObjBox = default;
            return;
        }
        var first = GetSubObject(0)!;
        first.GetObjectSphere(ref ObjSphere);
        var b = default(EnbAABoxClass);
        first.GetObjectBox(ref b);
        first.ReleaseRef();
        float minX = b.Center.X - b.Extent.X, minY = b.Center.Y - b.Extent.Y, minZ = b.Center.Z - b.Extent.Z;
        float maxX = b.Extent.X + b.Center.X, maxY = b.Extent.Y + b.Center.Y, maxZ = b.Extent.Z + b.Center.Z;
        for (int i = 1; i < GetNumSubObjects(); i++)
        {
            var obj = GetSubObject(i)!;
            var s = default(EnbSphereClass);
            obj.GetObjectSphere(ref s);
            var ob = default(EnbAABoxClass);
            obj.GetObjectBox(ref ob);
            if (!IsZeroOrUnordered(s.Radius))
            {
                float dz = s.Center.Z - ObjSphere.Center.Z;
                float dy = s.Center.Y - ObjSphere.Center.Y;
                float dx = s.Center.X - ObjSphere.Center.X;
                float d = MathF.Sqrt(dz * dz + dy * dy + dx * dx);
                if (IsZeroOrUnordered(d))
                {
                    if (!(ObjSphere.Radius > s.Radius)) ObjSphere.Radius = s.Radius;
                }
                else
                {
                    float t = (s.Radius + ObjSphere.Radius + d) * 0.5f;
                    if (t >= ObjSphere.Radius)
                    {
                        if (t >= s.Radius)
                        {
                            float k = (t - ObjSphere.Radius) / d;
                            float ex = s.Center.X - ObjSphere.Center.X;
                            float ey = s.Center.Y - ObjSphere.Center.Y;
                            float ez = s.Center.Z - ObjSphere.Center.Z;
                            float ny = ey * k + ObjSphere.Center.Y;
                            float nx = ex * k + ObjSphere.Center.X;
                            float nz = k * ez + ObjSphere.Center.Z;
                            ObjSphere.Center = new System.Numerics.Vector3(nx, ny, nz);
                            ObjSphere.Radius = t;
                        }
                        else
                        {
                            ObjSphere = s;
                        }
                    }
                }
            }
            if (!IsZeroOrUnordered(ob.Extent.X) || !IsZeroOrUnordered(ob.Extent.Y) || !IsZeroOrUnordered(ob.Extent.Z))
            {
                float lx = ob.Center.X - ob.Extent.X;
                if (!(lx >= minX)) minX = lx;
                float ly = ob.Center.Y - ob.Extent.Y;
                if (!(ly >= minY)) minY = ly;
                float lz = ob.Center.Z - ob.Extent.Z;
                if (!(lz >= minZ)) minZ = lz;
                float hx = ob.Extent.X + ob.Center.X;
                if (hx > maxX) maxX = hx;
                float hy = ob.Extent.Y + ob.Center.Y;
                if (hy > maxY) maxY = hy;
                float hz = ob.Extent.Z + ob.Center.Z;
                if (hz > maxZ) maxZ = hz;
            }
            obj.ReleaseRef();
        }
        ObjBox = new EnbAABoxClass
        {
            Center = new System.Numerics.Vector3((maxX + minX) * 0.5f, (maxY + minY) * 0.5f, (maxZ + minZ) * 0.5f),
            Extent = new System.Numerics.Vector3((maxX - minX) * 0.5f, (maxY - minY) * 0.5f, (maxZ - minZ) * 0.5f),
        };
        Bits &= ~EnbRenderObjBits.BoundsValid;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
    }

    // FCOMP against 0.0 with TEST AH,0x40: C3 is set for equal and for unordered.
    private static bool IsZeroOrUnordered(float v) => v == 0f || float.IsNaN(v);

    /// <summary>vt+0x1C = Set_Base_Model_Name 009861B0: +0x90 the name, or the shared empty string DAT_00BDA908 for null.</summary>
    public override void SetBaseModelName(string? name) => BaseModelName = name ?? "";
}
