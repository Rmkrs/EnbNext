namespace EnbNext.RetailRender;

/// <summary>ProxyRObj (0xC4; vtables 00AE9D88 / 00AE9D70 at +8 / 00AE9D6C at +0x10), a render object over the base
/// 00941880 that stands in for another one (+0x8C, referenced): RObj2Texture::Render_TextureMap 00497700 puts the model
/// it draws into a scene through one. +0x90..+0xBC the wrapped object's transform as last rendered, +0xC0 the static sort
/// level (a byte), +0xC1 the byte that makes Render also draw the wrapped object's sub-objects. The overriding slots
/// against RenderObjClass 00AE84F8 are ported below, every one of them (vt+0x70, vt+0x88, vt+0xE8, vt+0x134, vt+0x148 and
/// vt+0x1A8 on the base virtuals added from 00AE84F8's own bodies).</summary>
public sealed class EnbProxyRenderObj : EnbRenderObjClass
{
    /// <summary>+0x8C: the wrapped object (a reference held).</summary>
    public EnbRenderObjClass? Wrapped;
    /// <summary>+0x90..+0xBC: the wrapped object's transform Render copies before it places it (the constructor writes the
    /// identity rows).</summary>
    public EnbMatrix3D WrappedTransform = EnbMatrix3D.Identity;
    /// <summary>+0xC0: the static sort level (vt+0x168 / vt+0x16C).</summary>
    public byte SortLevel;
    /// <summary>+0xC1: Render also draws the wrapped object's sub-objects (00480A40).</summary>
    public bool RenderSubObjects;

    /// <summary>0047FA70(renderSubObjects) (thiscall, RET 4; thunk 004095AC): the base 00941880; +0x8C = 0; +0x90..+0xBC the
    /// identity rows; +0xC0 = 0; the vtables; +0xC1 = the argument.</summary>
    public EnbProxyRenderObj(bool renderSubObjects)
    {
        RenderSubObjects = renderSubObjects;
    }

    /// <summary>0047FF70(obj) (thiscall, RET 4; thunk 004100F0): the same object -> false. The old one released and +0x8C
    /// = 0; obj set and referenced -> true; none -> +0x8C = 0 and true.</summary>
    public bool SetWrapped(EnbRenderObjClass? obj)
    {
        if (ReferenceEquals(Wrapped, obj)) return false;
        if (Wrapped is { } old)
        {
            old.ReleaseRef();
            Wrapped = null;
        }
        if (obj is not null)
        {
            Wrapped = obj;
            obj.AddRef();
            return true;
        }
        Wrapped = null;
        return true;
    }

    /// <summary>vt+4 0047FB30 -> 0047FCD0: the vtables; the wrapped object released and +0x8C = 0; then the base render
    /// object's teardown.</summary>
    protected override void Destruct()
    {
        if (Wrapped is { } wrapped)
        {
            wrapped.ReleaseRef();
            Wrapped = null;
        }
        base.Destruct();
    }

    /// <summary>vt+8 Clone 0047FDE0: AllocateMemory(0xC4), the base 00941880 (not the copy constructor), +0x8C..+0xC1
    /// copied as dwords / bytes, the vtables, the wrapped object referenced when set.</summary>
    public override EnbRenderObjClass Clone()
    {
        var copy = new EnbProxyRenderObj(RenderSubObjects)
        {
            Wrapped = Wrapped,
            WrappedTransform = WrappedTransform,
            SortLevel = SortLevel,
        };
        copy.Wrapped?.AddRef();
        return copy;
    }

    /// <summary>vt+0xC 00480AF0: 0x10002.</summary>
    public override int GetClassId() => 0x10002;

    /// <summary>vt+0x10 0047FFF0: "Proxy of %s" (00B71B24) of the wrapped object's name (vt+0x10), or "Proxy" (00B71B1C),
    /// formatted into a 100-byte stack buffer and duplicated (009D05B0).</summary>
    public override string? GetName() => Wrapped is { } wrapped ? "Proxy of " + (wrapped.GetName() ?? "(null)") : "Proxy";

    /// <summary>vt+0x20 00480070: the wrapped object's, else 0.</summary>
    public override int GetNumPolys() => Wrapped is { } wrapped ? wrapped.GetNumPolys() : 0;

    /// <summary>vt+0x24 Render 004800A0(rinfo) (the profiler scope "ProxyRObj::Render" 00B71B34 is not ported, as everywhere
    /// else): with a wrapped object and Is_Not_Hidden_At_All (vt+0x174): static-sort admission (00BFAE50) with a level (+0xC0)
    /// -> 00919000(this, level); else the wrapped object's Validate_Transform (vt+0x4C), its +0x1C..+0x48 copied to
    /// +0x90..+0xBC, this one's Validate_Transform, the wrapped object's Set_Transform (vt+0x50) of this one's transform and
    /// its Render (vt+0x24); then with +0xC1: a particle emitter (Class_ID 0xF) renders its buffer (+0xF8 vt+0x24), any other
    /// object each sub-object (vt+0x60 / vt+0x64, released after) through 00480A40.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (Wrapped is null || !IsNotHiddenAtAll()) return;
        if (EnbWW3D.StaticSortAdmissionEnabled && SortLevel != 0)
        {
            EnbWW3D.StaticSortList!.Add(this, (uint)(sbyte)SortLevel);
            return;
        }
        var wrapped = Wrapped;
        wrapped.ValidateTransform();
        WrappedTransform = wrapped.Transform;
        ValidateTransform();
        Wrapped.SetTransform(Transform);
        Wrapped.Render(ref rinfo);
        if (!RenderSubObjects) return;
        wrapped = Wrapped;
        if (wrapped.GetClassId() == 0xF)
        {
            ((EnbParticleEmitterClass)wrapped).Buffer!.Render(ref rinfo);
            return;
        }
        int count = wrapped.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = wrapped.GetSubObject(i)!;
            RenderTree(sub, ref rinfo);
            sub.ReleaseRef();
        }
    }

    /// <summary>00480A40(obj, rinfo) (cdecl; thunk): a particle emitter (Class_ID 0xF) renders its buffer (+0xF8
    /// vt+0x24); any other object recurses into each sub-object (vt+0x60 / vt+0x64, released after). Nothing renders the
    /// object itself.</summary>
    public static void RenderTree(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo)
    {
        if (obj.GetClassId() != 0xF)
        {
            int count = obj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var sub = obj.GetSubObject(i)!;
                RenderTree(sub, ref rinfo);
                sub.ReleaseRef();
            }
            return;
        }
        ((EnbParticleEmitterClass)obj).Buffer!.Render(ref rinfo);
    }

    /// <summary>vt+0x60 00480840: the wrapped object's, else 0.</summary>
    public override int GetNumSubObjects() => Wrapped is { } wrapped ? wrapped.GetNumSubObjects() : 0;

    /// <summary>vt+0x64 00480870: the wrapped object's, else none.</summary>
    public override EnbRenderObjClass? GetSubObject(int index) => Wrapped is { } wrapped ? wrapped.GetSubObject(index) : null;

    /// <summary>vt+0x68 004808A0: the wrapped object's, else 0.</summary>
    public override int AddSubObject(EnbRenderObjClass obj) => Wrapped is { } wrapped ? wrapped.AddSubObject(obj) : 0;

    /// <summary>vt+0x6C 004808D0: the wrapped object's, else 0.</summary>
    public override int RemoveSubObject(EnbRenderObjClass obj) => Wrapped is { } wrapped ? wrapped.RemoveSubObject(obj) : 0;

    /// <summary>vt+0x74 00480930: the wrapped object's, else 0.</summary>
    public override int GetNumSubObjectsOnBone(int bone) => Wrapped is { } wrapped ? wrapped.GetNumSubObjectsOnBone(bone) : 0;

    /// <summary>vt+0x78 00480960: the wrapped object's, else none.</summary>
    public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone) =>
        Wrapped is { } wrapped ? wrapped.GetSubObjectOnBone(index, bone) : null;

    /// <summary>vt+0x7C 004809A0: the wrapped object's, else 0.</summary>
    public override int GetSubObjectBoneIndex(EnbRenderObjClass obj) => Wrapped is { } wrapped ? wrapped.GetSubObjectBoneIndex(obj) : 0;

    /// <summary>vt+0x70 00480900: the wrapped object's, else null.</summary>
    public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name) => Wrapped is { } wrapped ? wrapped.GetSubObjectByName(name) : null;

    /// <summary>vt+0x88 00480A10: the wrapped object's, else 0.</summary>
    public override int RemoveSubObjectsFromBone(string bone) => Wrapped is { } wrapped ? wrapped.RemoveSubObjectsFromBone(bone) : 0;

    /// <summary>vt+0x84 004809D0: the wrapped object's, else 0.</summary>
    public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone) => Wrapped is { } wrapped && wrapped.AddSubObjectToBone(obj, bone);

    // vt+0xD0..vt+0xE0, vt+0xE8 and vt+0xEC (004803B0, 004803E0, 00480410, 00480440, 00480470, 00480330, 00480370;
    // +0x8C is loaded into EAX only to be tested; EAX is then overwritten with [ECX] while ECX is still this
    // (004803B0: MOV EAX,[ECX+0x8C]; TEST; MOV EAX,[ECX]; CALL [EAX+0xD0]; 00480330 the same with [EAX+0xE8]). So with
    // a wrapped object retail calls the same slot of this object's own vtable again, which recurses until the stack
    // runs out; without one, 0. Ported as retail does it.

    /// <summary>vt+0xD0 004803B0.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test) => Wrapped is not null && CastRay(ref test);

    /// <summary>vt+0xD4 004803E0.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test) => Wrapped is not null && CastAABox(ref test);

    /// <summary>vt+0xD8 00480410.</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test) => Wrapped is not null && CastOBBox(ref test);

    /// <summary>vt+0xDC 00480440.</summary>
    public override bool IntersectAABox(in EnbAABoxIntersectionTest test) => Wrapped is not null && IntersectAABox(in test);

    /// <summary>vt+0xE0 00480470.</summary>
    public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test) => Wrapped is not null && IntersectOBBox(in test);

    /// <summary>vt+0xE8 00480330 (this object's own vt+0xE8 again, as vt+0xD0).</summary>
    public override bool IntersectSphere(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result) =>
        Wrapped is not null && IntersectSphere(ref intersection, ref result);

    /// <summary>vt+0xE4 004802F0: the wrapped object's (it forwards, unlike its neighbours), else false.</summary>
    public override bool Intersect(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result) =>
        Wrapped is { } wrapped && wrapped.Intersect(ref intersection, ref result);

    /// <summary>vt+0xEC 00480370 (this object's own vt+0xEC again, as vt+0xD0).</summary>
    public override bool IntersectSphereQuick(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result) =>
        Wrapped is not null && IntersectSphereQuick(ref intersection, ref result);

    /// <summary>vt+0xF8 004804A0: the wrapped object's, else centre (0, 0, 0) and radius 1.0f.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        if (Wrapped is { } wrapped)
        {
            wrapped.GetObjectSphere(ref sphere);
            return;
        }
        sphere.Center = System.Numerics.Vector3.Zero;
        sphere.Radius = 1.0f;
    }

    /// <summary>vt+0xFC 004804F0: the wrapped object's, else centre (0, 0, 0) and extent (1, 1, 1).</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        if (Wrapped is { } wrapped)
        {
            wrapped.GetObjectBox(ref box);
            return;
        }
        box.Center = System.Numerics.Vector3.Zero;
        box.Extent = System.Numerics.Vector3.One;
    }

    /// <summary>vt+0x104 00480540: the wrapped object's.</summary>
    public override void PrepareLod(EnbCameraClass camera) => Wrapped?.PrepareLod(camera);

    public override void ShowBest() => Wrapped?.ShowBest();

    /// <summary>vt+0x10C 00480570: the wrapped object's.</summary>
    public override void IncrementLod() => Wrapped?.IncrementLod();

    /// <summary>vt+0x110 004805A0: the wrapped object's.</summary>
    public override void DecrementLod() => Wrapped?.DecrementLod();

    /// <summary>vt+0x114 004805D0: the wrapped object's, else 1e-6f (00AE7928).</summary>
    public override float GetCost() => Wrapped is { } wrapped ? wrapped.GetCost() : 1e-6f;

    /// <summary>vt+0x118 00480600: the wrapped object's, else 3.4028235e38f (00B1155C).</summary>
    public override float GetValue() => Wrapped is { } wrapped ? wrapped.GetValue() : float.MaxValue;

    /// <summary>vt+0x11C 00480630: the wrapped object's, else -1.0f (00B11560).</summary>
    public override float GetPostIncrementValue() => Wrapped is { } wrapped ? wrapped.GetPostIncrementValue() : -1.0f;

    /// <summary>vt+0x120 00480660: the wrapped object's.</summary>
    public override void SetLodLevel(int level) => Wrapped?.SetLodLevel(level);

    /// <summary>vt+0x124 00480690: the wrapped object's, else 0.</summary>
    public override int GetLodLevel() => Wrapped is { } wrapped ? wrapped.GetLodLevel() : 0;

    /// <summary>vt+0x128 004806C0: the wrapped object's, else 1.</summary>
    public override int GetLodCount() => Wrapped is { } wrapped ? wrapped.GetLodCount() : 1;

    /// <summary>vt+0x12C 004806F0: the wrapped object's.</summary>
    public override void SetLodBias(float bias) => Wrapped?.SetLodBias(bias);

    /// <summary>vt+0x134 00480720: the wrapped object's vt+0x134 (a tail jump: its result); else this, its reference
    /// count + 1.</summary>
    public override EnbRenderObjClass? GetCurrentLod()
    {
        if (Wrapped is { } wrapped) return wrapped.GetCurrentLod();
        AddRef();
        return this;
    }

    /// <summary>vt+0x148 00480750: the wrapped object's, else null.</summary>
    public override EnbMaterialInfoClass GetMaterialInfo() => Wrapped is { } wrapped ? wrapped.GetMaterialInfo() : default;

    /// <summary>vt+0x1A8 004807E0: the wrapped object's, else false (AL cleared).</summary>
    public override bool IsComplete() => Wrapped is { } wrapped && wrapped.IsComplete();

    /// <summary>vt+0x168 0047F920: +0xC0 as a signed char.</summary>
    public override int GetStaticSortLevel() => (sbyte)SortLevel;

    /// <summary>vt+0x16C 0047F940: +0xC0 = the level's low byte.</summary>
    public override void SetStaticSortLevel(int level) => SortLevel = (byte)level;

    /// <summary>vt+0x198 00480780: the wrapped object's, else false.</summary>
    public override bool IsTranslucent() => Wrapped is { } wrapped && wrapped.IsTranslucent();

    /// <summary>vt+0x19C 004807B0: the wrapped object's.</summary>
    public override void SetTranslucent(bool translucent) => Wrapped?.SetTranslucent(translucent);
}
