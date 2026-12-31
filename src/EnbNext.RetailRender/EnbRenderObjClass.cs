using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>RenderObjClass (0x8C; vtables 00AE84F8 / 00AE84E0 at +8 / 00AE84DC at +0x10). The multi-list node at +0x10
/// (MultiListObjectClass) is <see cref="EnbMultiListObject"/>'s chain for this object. +0x04 the reference count (1
/// after either constructor).</summary>
public abstract unsafe class EnbRenderObjClass : EnbRefCountClass, IEnbMultiListObject
{
    /// <summary>+0x18..+0x78, which holds no reference: one block of the retail heap from the constructor to the destructor. The names below lead there; after the destructor there is none, and a
    /// look at one is a fault.</summary>
    private struct Fields
    {
        /// <summary>+0x18.</summary>
        public EnbRenderObjBits Bits;
        /// <summary>+0x1C..+0x48.</summary>
        public EnbMatrix3D Transform;
        /// <summary>+0x4C.</summary>
        public EnbSphereClass Sphere;
        /// <summary>+0x5C.</summary>
        public EnbAABoxClass Box;
        /// <summary>+0x74 (default DAT_00BB964C = 1.0f).</summary>
        public float NativeScreenSize;
        /// <summary>+0x78: the transform-is-identity byte.</summary>
        public bool TransformIsIdentity;
        /// <summary>Next's own, in what retail leaves empty behind that byte.</summary>
        public bool IsOutsideBudget;
    }

    private Fields* _fields;

    /// <summary>The numbers of a derived class: behind the object's own in the same block, as in retail; as many bytes as it asked for in the constructor.</summary>
    protected void* Behind => _fields == null ? throw new NullReferenceException() : _fields + 1;

    /// <summary>Not in retail: for a constructor that ends in a fault, whose object nobody has.</summary>
    protected void FreeFields()
    {
        EnbRetailHeap.FreeMemory(_fields);
        _fields = null;
    }

    public ref EnbRenderObjBits Bits => ref _fields->Bits;
    public ref EnbMatrix3D Transform => ref _fields->Transform;
    public ref EnbSphereClass Sphere => ref _fields->Sphere;
    public ref EnbAABoxClass Box => ref _fields->Box;
    public ref float NativeScreenSize => ref _fields->NativeScreenSize;
    public ref bool TransformIsIdentity => ref _fields->TransformIsIdentity;

    /// <summary>MultiListObjectClass +4: the head of this object's multi-list node chain.</summary>
    public EnbMultiListNode? MultiListHead { get; set; }

    /// <summary>+0x7C.</summary>
    public IEnbSceneClass? Scene;
    /// <summary>+0x80.</summary>
    public EnbRenderObjClass? Container;
    /// <summary>+0x84.</summary>
    public object? UserData;
    /// <summary>+0x88: the render hook, owned by the object (deleted by its destructor 00941390).</summary>
    public IEnbRenderHook? Hook;

    /// <summary>00941880. TransformIsIdentity stays false although the matrix is the identity, as retail writes it.</summary>
    protected EnbRenderObjClass(int behind = 0)
    {
        _fields = (Fields*)EnbRetailHeap.AllocateMemory((uint)(sizeof(Fields) + behind));
        Bits = EnbRenderObjBits.Collision | EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden;
        Transform = EnbMatrix3D.Identity;
        TransformIsIdentity = false;
        IsOutsideBudget = false;
        Sphere = new EnbSphereClass { Radius = 1f };
        Box = new EnbAABoxClass { Extent = System.Numerics.Vector3.One };
        NativeScreenSize = 1f;
    }

    /// <summary>00941970: bits, transform, bounds, +0x74 and +0x78 copied; the scene, container, user data and hook are not.</summary>
    protected EnbRenderObjClass(EnbRenderObjClass source, int behind = 0)
    {
        _fields = (Fields*)EnbRetailHeap.AllocateMemory((uint)(sizeof(Fields) + behind));
        Bits = source.Bits;
        Transform = source.Transform;
        Sphere = source.Sphere;
        Box = source.Box;
        NativeScreenSize = source.NativeScreenSize;
        TransformIsIdentity = source.TransformIsIdentity;
        IsOutsideBudget = false;
    }

    /// <summary>00941A60 (the base assignment LightClass's 00953890 calls first): nothing when the source is this object;
    /// else Set_Hidden(the source's Is_Hidden) (vt+0x184 / vt+0x180), Set_Animation_Hidden (vt+0x18C / vt+0x188),
    /// Set_Force_Visible (vt+0x194 / vt+0x190), Set_Collision_Type (vt+0x1A4 / vt+0x1A0) and the native screen size
    /// (vt+0x1B4 004632D0 / vt+0x1B0 004632B0: +0x74), then the identity byte +0x78 = 0. The transform, bounds, scene,
    /// container, user data and hook stay.</summary>
    protected void AssignBase(EnbRenderObjClass source)
    {
        if (ReferenceEquals(this, source)) return;
        SetHidden(source.IsHidden());
        SetAnimationHidden(source.IsAnimationHidden());
        SetForceVisible(source.IsForceVisible());
        SetCollisionType(source.GetCollisionType());
        NativeScreenSize = source.NativeScreenSize;
        TransformIsIdentity = false;
    }

    /// <summary>The RenderObjClass destructor body 00941390 (every render object's destructor ends in it): the hook +0x88
    /// deleted through its vt+0(1) when set, then 009D0F50 unlinks the +0x10 node from every multi-list it is on.</summary>
    protected override void Destruct()
    {
        Hook?.Delete();
        EnbMultiListObject.UnlinkAll(this);
        FreeFields();
    }

    /// <summary>vt+0x34 = 00942140: stores the scene (+0x7C), then the scene's Add_Render_Object (vt+0x0C).</summary>
    public virtual void AddToScene(IEnbSceneClass scene)
    {
        Scene = scene;
        scene.AddRenderObject(this);
    }

    /// <summary>vt+0x38 = 00942160: a contained object is removed by its container (vt+0x6C), otherwise by its scene
    /// (scene vt+0x10). It writes no field itself.</summary>
    public virtual void RemoveFromScene()
    {
        if (Container is { } container) container.RemoveSubObject(this);
        else Scene?.RemoveRenderObject(this);
    }

    /// <summary>vt+0x1AC = 00463290: in a scene when +0x7C is set.</summary>
    public virtual bool IsInScene() => Scene is not null;

    /// <summary>vt+0x3C = 00941BF0 (fastcall): with +0x7C set, its +4 + 1 (INC [EAX+4]); returns +0x7C. The caller owns the
    /// reference and releases it.</summary>
    public virtual IEnbSceneClass? GetScene()
    {
        Scene?.AddRef();
        return Scene;
    }

    /// <summary>vt+0x40 = 004629D0 (fastcall; the null object's slot 00B113C8 -> thunk 004079BE): +0x7C, no reference
    /// added.</summary>
    public virtual IEnbSceneClass? PeekScene() => Scene;

    /// <summary>vt+0x44 = 00941C00: +0x80 only.</summary>
    public virtual void SetContainer(EnbRenderObjClass? container) => Container = container;

    /// <summary>vt+0x48 = 00941C10: +0x80.</summary>
    public virtual EnbRenderObjClass? GetContainer() => Container;

    /// <summary>vt+0x58 = 00942190: the scene's own writer of +0x7C.</summary>
    public virtual void SetSceneField(IEnbSceneClass? scene) => SetSceneFieldBase(scene);

    /// <summary>00942190 itself, for the overrides that call it directly (not through their parent class's slot).</summary>
    protected void SetSceneFieldBase(IEnbSceneClass? scene) => Scene = scene;

    /// <summary>vt+0x5C = 009421A0(scene): clears +0x7C. The argument is the scene the object leaves (00965DC0, 00965D40 and 00965A90 pass themselves,
    /// 0098ED30 and 00460260 the object's +0x7C): an override takes itself out of that one, as +0x7C can be null by then.</summary>
    public virtual void ClearSceneField(IEnbSceneClass? scene) => ClearSceneFieldBase();

    /// <summary>009421A0 itself, for the overrides that call it directly.</summary>
    protected void ClearSceneFieldBase() => Scene = null;

    /// <summary>vt+0x68 = Add_Sub_Object 00462A30: the base returns 0.</summary>
    public virtual int AddSubObject(EnbRenderObjClass obj) => 0;

    /// <summary>vt+0x74 = Get_Num_Sub_Objects_On_Bone 00462A70: the base returns 0.</summary>
    public virtual int GetNumSubObjectsOnBone(int bone) => 0;

    /// <summary>vt+0x78 = Get_Sub_Object_On_Bone(index, bone) 00462A90: the base returns 0. A found object comes with a
    /// reference.</summary>
    public virtual EnbRenderObjClass? GetSubObjectOnBone(int index, int bone) => null;

    /// <summary>vt+0x80 = Add_Sub_Object_To_Bone(obj, name) 00941F60: vt+0x84(obj, vt+0xB0(name)).</summary>
    public virtual void AddSubObjectToBone(EnbRenderObjClass obj, ReadOnlySpan<char> bone) => AddSubObjectToBone(obj, GetBoneIndex(bone));

    /// <summary>vt+0x84 = Add_Sub_Object_To_Bone(obj, index) 00462AD0 (thunk 004136FB, XOR EAX, EAX; RET 8): the base adds
    /// nothing and returns false.</summary>
    public virtual bool AddSubObjectToBone(EnbRenderObjClass obj, int bone) => false;

    /// <summary>vt+0x88 = Remove_Sub_Objects_From_Bone(name) 00942000: vt+0x8C(vt+0xB0(name)); EAX is left from
    /// vt+0x8C, so its count is returned.</summary>
    public virtual int RemoveSubObjectsFromBone(string bone) => RemoveSubObjectsFromBone(GetBoneIndex(bone));

    /// <summary>vt+0x8C = Remove_Sub_Objects_From_Bone(index) 00941F90: n = vt+0x74(bone); for i from n - 1 down to 0
    /// the object vt+0x78(i, bone), when not null, is removed (vt+0x6C, its result summed) and released (reference - 1,
    /// vt+0 at zero); the sum (0 when n is not above 0).</summary>
    public virtual int RemoveSubObjectsFromBone(int bone)
    {
        int total = 0;
        for (int i = GetNumSubObjectsOnBone(bone) - 1; i >= 0; i--)
        {
            var sub = GetSubObjectOnBone(i, bone);
            if (sub is null) continue;
            total += RemoveSubObject(sub);
            sub.ReleaseRef();
        }
        return total;
    }

    /// <summary>vt+0xB0 = Get_Bone_Index 00462BD0: the base returns 0.</summary>
    public virtual int GetBoneIndex(ReadOnlySpan<char> name) => 0;

    /// <summary>A model and the name of a bone it does not have.</summary>
    public delegate void MissingBone(EnbRenderObjClass model, ReadOnlySpan<char> bone);

    /// <summary>For the tests: somebody asked where a bone is that the model does not have. Retail gives the root and says nothing, as here; so a wrong name is not seen.</summary>
    public static MissingBone? BoneIsMissing;

    /// <summary>vt+0x150 = 00462F50: Get_User_Data, +0x84.</summary>
    public virtual object? GetUserData() => UserData;

    /// <summary>vt+0x7C = Get_Sub_Object_Bone_Index 00462AB0 (thunk 00407ACC): the base returns 0.</summary>
    public virtual int GetSubObjectBoneIndex(EnbRenderObjClass obj) => 0;

    /// <summary>vt+0x6C = Remove_Sub_Object 00462A50: the base returns 0 and changes nothing.</summary>
    public virtual int RemoveSubObject(EnbRenderObjClass obj) => 0;

    /// <summary>vt+0x50 = 00941C20 TransformSetMatrix3x4: the matrix, its identity byte (bit test) and Bits &amp;= ~0x2000.</summary>
    public virtual void SetTransform(in EnbMatrix3D m)
    {
        Transform = m;
        TransformIsIdentity = m.IsIdentityBits();
        Bits &= ~EnbRenderObjBits.BoundsValid;
    }

    /// <summary>vt+0x54 = 00941CF0: the translation, the identity byte from the whole matrix and Bits &amp;= ~0x2000.</summary>
    public virtual void SetPosition(System.Numerics.Vector3 p)
    {
        Transform.M14 = p.X; Transform.M24 = p.Y; Transform.M34 = p.Z;
        TransformIsIdentity = Transform.IsIdentityBits();
        Bits &= ~EnbRenderObjBits.BoundsValid;
    }

    /// <summary>vt+0x90 = 00942130: empty in the base.</summary>
    public virtual void UpdateSubObjectTransforms() { }

    /// <summary>vt+0x4C = 00941D90: walks the containers through vt+0x48; when any of them has 0x20000, the top one
    /// updates its sub-object transforms (vt+0x90). Then, on every call (also with no container or nothing dirty),
    /// this object's identity byte +0x78 is recomputed. This object's own 0x20000 is not read.</summary>
    public virtual void ValidateTransform()
    {
        var container = GetContainer();
        if (container is not null)
        {
            bool dirty = (container.Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0;
            while (container.GetContainer() is { } outer)
            {
                container = outer;
                dirty |= (container.Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0;
            }
            if (dirty) container.UpdateSubObjectTransforms();
        }
        TransformIsIdentity = Transform.IsIdentityBits();
    }

    /// <summary>vt+0x10 = Get_Name 004628D0: the base's "UNNAMED" (00B715D0).</summary>
    public virtual string? GetName() => "UNNAMED";

    /// <summary>vt+0x60 = Get_Num_Sub_Objects 004629F0: 0 in the base.</summary>
    public virtual int GetNumSubObjects() => 0;

    /// <summary>vt+0x14 Set_Name: the base slot (00AE84F8 +0x14 = thunk 0040EA57 -> 004628F0) is RET 4, nothing set.
    /// MeshClass, the boxes and CompositeRenderObjClass override it; the dazzle keeps the base slot.</summary>
    public virtual void SetName(string? name) { }

    /// <summary>vt+0x18 Get_Base_Model_Name: the base 00462910 (thunk 00417FC1) returns null.</summary>
    public virtual string? GetBaseModelName() => null;

    /// <summary>vt+0x140 Create_Decal(generator): the base slot (00AE84F8 +0x140 = thunk 004078DD -> 00462ED0) returns,
    /// nothing made (the boxes keep it). Overrides: MeshClass 0093F020, CompositeRenderObjClass 00986550 (the collection,
    /// DistLOD and Animatable3DObj vtables) and HLodClass 0098F9E0. The renderer argument carries the decal switch
    /// 00BB9645 and the device MeshClass reads.</summary>
    public virtual void CreateDecal(EnbDecalGeneratorClass generator, EnbMeshRenderer renderer) { }

    /// <summary>vt+0x144 Delete_Decal(id) 00462EF0: nothing in the base.</summary>
    public virtual void DeleteDecal(uint decalId) { }

    /// <summary>vt+0x30 Restart 004629B0: nothing in the base.</summary>
    public virtual void Restart() { }

    /// <summary>vt+0x1C Set_Base_Model_Name: the base slot (00AE84F8 +0x1C = thunk 0040507E -> 00462930) is RET 4, nothing
    /// set. Only CompositeRenderObjClass (009861B0) overrides it; MeshClass, the boxes and the dazzle keep the base slot.</summary>
    public virtual void SetBaseModelName(string? name) { }

    /// <summary>vt+0x64 = Get_Sub_Object 00462A10: null in the base.</summary>
    public virtual EnbRenderObjClass? GetSubObject(int index) => null;

    /// <summary>vt+0x70 = Get_Sub_Object_By_Name 00941E90: a case-insensitive match on the whole name first, then on the
    /// part after the first '.' (strchr 00A26EA0; none: the whole name); the count is re-read each step. A match is
    /// returned with the reference vt+0x64 added; every other non-null sub-object is released (asm 00941E90..00941F5A).</summary>
    public virtual EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name)
    {
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            if (GetSubObject(i) is not { } sub) continue;
            if (sub.GetName() is { } whole && name.Equals(whole, StringComparison.OrdinalIgnoreCase)) return sub;
            sub.ReleaseRef();
        }
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            if (GetSubObject(i) is not { } sub) continue;
            string? subName = sub.GetName();
            int dot = subName is null ? -1 : subName.IndexOf('.');
            if (subName is not null && subName.AsSpan(dot + 1).Equals(name, StringComparison.OrdinalIgnoreCase)) return sub;
            sub.ReleaseRef();
        }
        return null;
    }

    /// <summary>vt+0x170 = Is_Really_Visible 00463030: (Bits &amp; 0x700) == 0x700.</summary>
    public virtual bool IsReallyVisible()
        => (Bits & (EnbRenderObjBits.Visible | EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden))
           == (EnbRenderObjBits.Visible | EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden);

    /// <summary>vt+0x17C = Set_Visible 004630B0: sets 0x100 when visible, clears it otherwise; no other bit.</summary>
    public virtual void SetVisible(bool visible)
    {
        if (visible) Bits |= EnbRenderObjBits.Visible; else Bits &= ~EnbRenderObjBits.Visible;
    }

    /// <summary>vt+0x190 = Is_Force_Visible 00463180: Bits &amp; 0x800.</summary>
    public virtual bool IsForceVisible() => (Bits & EnbRenderObjBits.ForceVisible) != 0;

    /// <summary>vt+0x194 = Set_Force_Visible 004631A0: sets 0x800 when non-zero, clears it otherwise.</summary>
    public virtual void SetForceVisible(bool forceVisible)
    {
        if (forceVisible) Bits |= EnbRenderObjBits.ForceVisible; else Bits &= ~EnbRenderObjBits.ForceVisible;
    }

    /// <summary>vt+0x178 = Is_Visible 00463090 (thunk 00410D2A): Bits &amp; 0x100 (the bit the scene's visibility check
    /// sets).</summary>
    public virtual bool IsVisible() => ((uint)Bits & 0x100u) != 0;

    /// <summary>vt+0x168 = 00462FF0: the static sort level, 0 in the base.</summary>
    public virtual int GetStaticSortLevel() => 0;

    /// <summary>vt+0x16C = 00463010(level): nothing in the base.</summary>
    public virtual void SetStaticSortLevel(int level) { }

    /// <summary>vt+0x174 = Is_Not_Hidden_At_All 00463060: (Bits &amp; 0x600) == 0x600 (Render 0093F390's first test).</summary>
    public virtual bool IsNotHiddenAtAll()
        => (Bits & (EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden)) == (EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden);

    /// <summary>vt+0x184 = Set_Hidden 00463100: hidden clears 0x200, not hidden sets it.</summary>
    public virtual void SetHidden(bool hidden)
    {
        if (hidden) Bits &= ~EnbRenderObjBits.NotHidden; else Bits |= EnbRenderObjBits.NotHidden;
    }

    /// <summary>vt+0x18C = Set_Animation_Hidden 00463150: the same on 0x400.</summary>
    public virtual void SetAnimationHidden(bool hidden)
    {
        if (hidden) Bits &= ~EnbRenderObjBits.NotAnimationHidden; else Bits |= EnbRenderObjBits.NotAnimationHidden;
    }

    /// <summary>vt+0x198 = Is_Translucent 004631D0: Bits &amp; 0x4000.</summary>
    public virtual bool IsTranslucent() => (Bits & EnbRenderObjBits.Translucent) != 0;

    /// <summary>vt+0x19C = Set_Translucent 004631F0: sets or clears 0x4000.</summary>
    public virtual void SetTranslucent(bool translucent)
    {
        if (translucent) Bits |= EnbRenderObjBits.Translucent; else Bits &= ~EnbRenderObjBits.Translucent;
    }

    /// <summary>vt+0x1A0 = Get_Collision_Type 00463220 (thunk 00404890): Bits &amp; 0xFF.</summary>
    public virtual int GetCollisionType() => (int)((uint)Bits & 0xFF);

    /// <summary>vt+0x1C0 = Update_Sub_Object_Bits 00942090: with sub-objects (vt+0x60), the collision types (vt+0x1A0)
    /// and the translucent bits (vt+0x198) of every sub-object (vt+0x64, its reference released) are or-ed (both start at
    /// 0), then Set_Collision_Type (vt+0x1A4) and Set_Translucent (vt+0x19C) take them and the container (+0x80) does
    /// the same (its vt+0x1C0). No sub-objects: nothing.</summary>
    public virtual void UpdateSubObjectBits()
    {
        if (GetNumSubObjects() == 0) return;
        int collision = 0;
        bool translucent = false;
        for (int i = 0; i < GetNumSubObjects(); i++)
        {
            var obj = GetSubObject(i)!;
            collision |= obj.GetCollisionType();
            translucent |= obj.IsTranslucent();
            obj.ReleaseRef();
        }
        SetCollisionType(collision);
        SetTranslucent(translucent);
        Container?.UpdateSubObjectBits();
    }

    /// <summary>vt+0x100 Update_Obj_Space_Bounding_Volumes: the base body (vtable 00AE84F8, set by 00941880; slot thunk
    /// 0040D55D -> 00462D70, decompile) is a bare RET.</summary>
    public virtual void UpdateObjSpaceBoundingVolumes() { }

    /// <summary>vt+0x1A4 = Set_Collision_Type 00463240: the low byte becomes (type &amp; 0xFE) | 1; the bits above 0xFF stay.</summary>
    public virtual void SetCollisionType(int type)
        => Bits = (EnbRenderObjBits)(((uint)Bits & ~0xFFu) | ((uint)type & 0xFE) | 1);

    /// <summary>vt+0xF8: the object-space sphere into the caller's sphere; the base's 004628F0 is empty.</summary>
    public virtual void GetObjectSphere(ref EnbSphereClass sphere) { }

    /// <summary>vt+0xFC: the object-space box into the caller's box; the base's 00462910 returns 0 and writes nothing.</summary>
    public virtual void GetObjectBox(ref EnbAABoxClass box) { }

    /// <summary>vt+0xF0 = 00463340: the sphere +0x4C, refreshed through vt+0x1BC when Bits lacks 0x2000.</summary>
    public virtual ref readonly EnbSphereClass GetBoundingSphere()
    {
        if ((Bits & EnbRenderObjBits.BoundsValid) == 0) UpdateCachedBoundingVolumes();
        return ref Sphere;
    }

    /// <summary>vt+0xF4 = Get_Bounding_Box 00463370: the box +0x5C, refreshed through vt+0x1BC when Bits lacks 0x2000.</summary>
    public virtual ref readonly EnbAABoxClass GetBoundingBox()
    {
        if ((Bits & EnbRenderObjBits.BoundsValid) == 0) UpdateCachedBoundingVolumes();
        return ref Box;
    }

    /// <summary>vt+0x1BC = 009421B0: the object box (vt+0xFC) and sphere (vt+0xF8), the transform validated, the sphere
    /// centre transformed (the radius is not scaled), the box through TransformBoundingBox 008C2F30, Bits |= 0x2000.</summary>
    public virtual void UpdateCachedBoundingVolumes()
    {
        GetObjectBox(ref Box);
        GetObjectSphere(ref Sphere);
        ValidateTransform();
        Sphere.Center = TransformPoint(Transform, Sphere.Center);
        Box = EnbAABoxClass.TransformBoundingBox(Transform, Box);
        Bits |= EnbRenderObjBits.BoundsValid;
    }

    /// <summary>A point through the 3x4 transform (rotation and translation), in the order of 009421B0 and 00940EB0.</summary>
    protected static System.Numerics.Vector3 TransformPoint(in EnbMatrix3D m, System.Numerics.Vector3 p)
        => new(((m.M13 * p.Z + m.M12 * p.Y) + m.M11 * p.X) + m.M14,
               ((m.M21 * p.X + m.M23 * p.Z) + m.M22 * p.Y) + m.M24,
               ((m.M31 * p.X + m.M33 * p.Z) + m.M32 * p.Y) + m.M34);

    /// <summary>vt+0x24 Render 009CCD10: the base renders nothing.</summary>
    public virtual void Render(ref EnbRenderInfoClass rinfo) { }
    /// <summary>vt+0x2C On_Frame_Update 00462990 (thunk 0041262F; what the scene walk calls on its update list): empty. The
    /// camera's slot 00B117FC is the same thunk.</summary>
    public virtual void OnFrameUpdate() { }
    /// <summary>vt+0xCC: the object's HTree (the skin deform 0093EF80 asks the mesh's container); the base 00462CB0
    /// (thunk 0040B8ED) returns null.</summary>
    public virtual EnbHTreeClass? GetHTree() => null;
    /// <summary>vt+0x20 Get_Num_Polys 00462950 (thunk 0040DB7F): 0.</summary>
    public virtual int GetNumPolys() => 0;

    /// <summary>vt+0xA0 = 00462AF0 (thunk 00403EAE): Set_Animation() with no animation; empty in the base.</summary>
    public virtual void SetAnimation() { }

    /// <summary>vt+0x94 = 00462B50 (thunk 004126F7): Set_Animation(combo); empty in the base.</summary>
    public virtual void SetAnimation(EnbHAnimComboClass? combo) { }

    /// <summary>vt+0x180 = Is_Hidden 004630E0 (thunk 00417085): (~Bits &gt;&gt; 9) &amp; 1, the 0x200 (not hidden) bit clear.</summary>
    public virtual bool IsHidden() => (Bits & EnbRenderObjBits.NotHidden) == 0;

    /// <summary>vt+0x188 = Is_Animation_Hidden 00463130 (thunk 0040E2E6): (~Bits &gt;&gt; 10) &amp; 1, the 0x400 bit clear.</summary>
    public virtual bool IsAnimationHidden() => (Bits & EnbRenderObjBits.NotAnimationHidden) == 0;

    /// <summary>vt+0xD0 Cast_Ray = 00462CD0 (thunk 0040B924): false.</summary>
    public virtual bool CastRay(ref EnbRayCollisionTest test) => false;

    /// <summary>vt+0xD4 Cast_AABox = 00462CF0 (thunk 0040ABCD): false.</summary>
    public virtual bool CastAABox(ref EnbAABoxCollisionTest test) => false;

    /// <summary>vt+0xD8 Cast_OBBox = 00462D10 (thunk 0040F87B): false.</summary>
    public virtual bool CastOBBox(ref EnbOBBoxCollisionTest test) => false;

    /// <summary>vt+0xE4 Intersect = 009422E0(intersection, result) (every walled vtable but the RSL object's): the
    /// quick sphere test vt+0xEC first (false: result byte +0x5C = 0, false). Then, in the asm's x87 order, k =
    /// MaxDistance * direction per axis, P1 = k + origin, P0 = origin, Delta = P1 - P0, Dir = Delta normalised
    /// (004481E0), Length = FSQRT((dz*dz + dy*dy) + dx*dx) stored as float, into a ray test (collision type 1, no
    /// object, byte +0x40 0) over a fresh cast result (StartBad 0, Fraction 1.0, the rest 0); Cast_Ray (vt+0xD0). A
    /// miss: byte +0x5C = 0, false. A hit: the point Delta * Fraction + P0 to +0x44, +0x5C = 1, +0x60 = 1, the normal
    /// copied when +0x0C is set, +0x00 = this, +0x08..+0x34 = the transform; true.</summary>
    public virtual bool Intersect(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result)
    {
        if (!IntersectSphereQuick(ref intersection, ref result))
        {
            result.Intersects = false;
            return false;
        }
        float maxDistance = intersection.MaxDistance;
        Vector3 dir = intersection.RayDirection;
        Vector3 origin = intersection.RayLocation;
        float kx = maxDistance * dir.X;
        float ky = maxDistance * dir.Y;
        float kz = maxDistance * dir.Z;
        var p1 = new Vector3(kx + origin.X, ky + origin.Y, kz + origin.Z);
        var delta = new Vector3(p1.X - origin.X, p1.Y - origin.Y, p1.Z - origin.Z);
        float length2 = delta.Z * delta.Z + delta.Y * delta.Y;
        length2 = length2 + delta.X * delta.X;
        var test = new EnbRayCollisionTest
        {
            Result = new EnbCastResultStruct { Fraction = 1.0f },
            CollisionType = 1,
            Ray = new EnbLineSegClass
            {
                P0 = origin,
                P1 = p1,
                Delta = delta,
                Direction = EnbFrustumClass.Normalize(delta),
                Length = (float)Math.Sqrt(length2),
            },
        };
        if (!CastRay(ref test))
        {
            result.Intersects = false;
            return false;
        }
        float fraction = test.Result.Fraction;
        float px = delta.X * fraction;
        float py = delta.Y * fraction;
        float pz = fraction * delta.Z;
        result.Intersection = new Vector3(px + origin.X, py + origin.Y, pz + origin.Z);
        result.Intersects = true;
        result.IntersectionType = 1;
        if (intersection.IntersectionNormal.HasValue) intersection.IntersectionNormal = test.Result.Normal;
        result.IntersectedRenderObject = this;
        result.ModelMatrix = Transform;
        return true;
    }

    /// <summary>vt+0xEC Intersect_Sphere_Quick = 009426A0(intersection, result), in the asm's x87 order: the bounding
    /// sphere (vt+0xF0); d = centre - origin per axis; t = (dz*Dz + dy*Dy) + dx*Dx to +0x54; q = r*r - (((dz*dz +
    /// dy*dy) + dx*dx) - t*t) to +0x58; byte +0x5C = !(q &lt; 0.0f) (FCOMP, TEST AH,0x01: unordered gives 0); that byte
    /// is returned.</summary>
    public virtual bool IntersectSphereQuick(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result)
    {
        ref readonly EnbSphereClass sphere = ref GetBoundingSphere();
        float r = sphere.Radius;
        Vector3 origin = intersection.RayLocation;
        float dx = sphere.Center.X - origin.X;
        float dy = sphere.Center.Y - origin.Y;
        float dz = sphere.Center.Z - origin.Z;
        Vector3 dir = intersection.RayDirection;
        float t = dz * dir.Z + dy * dir.Y;
        t = t + dx * dir.X;
        result.Range = t;
        float rr = r * r;
        float l = dz * dz + dy * dy;
        l = l + dx * dx;
        float q = rr - (l - t * t);
        result.SphereDiscriminant = q;
        bool hit = !(q < 0f) && !float.IsNaN(q);
        result.Intersects = hit;
        return hit;
    }

    /// <summary>vt+0xE8 Intersect_Sphere = 00942560(intersection, result), in the asm's x87 order: the bounding sphere
    /// (vt+0xF0); d = centre - origin per axis; t = (dz*Dz + dy*Dy) + dx*Dx to +0x54; q = r*r - (((dz*dz + dy*dy) +
    /// dx*dx) - t*t) to +0x58; q below 0.0f (FCOMP, TEST AH,0x01; unordered too): byte +0x5C = 0, false. Else +0x5C = 1;
    /// f = +0x54 - FSQRT(+0x58) to +0x50; f above the maximum distance (+0x1C; FCOM, TEST AH,0x41 clear) -&gt; false.
    /// Else the hit point +0x44..+0x4C = (f * D) + origin per axis (each product stored as a float first, z's kept on
    /// the stack); with a normal pointer (+0x0C) the point minus the centre per axis is stored there; true.</summary>
    public virtual bool IntersectSphere(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result)
    {
        ref readonly EnbSphereClass sphere = ref GetBoundingSphere();
        float r = sphere.Radius;
        float cx = sphere.Center.X, cy = sphere.Center.Y, cz = sphere.Center.Z;
        Vector3 origin = intersection.RayLocation;
        float dx = cx - origin.X;
        float dy = cy - origin.Y;
        float dz = cz - origin.Z;
        Vector3 dir = intersection.RayDirection;
        float t = dz * dir.Z + dy * dir.Y;
        t = t + dx * dir.X;
        result.Range = t;
        float rr = r * r;
        float l = dz * dz + dy * dy;
        l = l + dx * dx;
        float q = rr - (l - t * t);
        result.SphereDiscriminant = q;
        if (q < 0f || float.IsNaN(q))
        {
            result.Intersects = false;
            return false;
        }
        result.Intersects = true;
        float f = result.Range - MathF.Sqrt(result.SphereDiscriminant);
        result.IntersectionDistance = f;
        if (f > intersection.MaxDistance) return false;
        float px = f * dir.X;
        float py = f * dir.Y;
        float pz = f * dir.Z;
        py = py + origin.Y;
        pz = pz + origin.Z;
        px = px + origin.X;
        result.Intersection = new Vector3(px, py, pz);
        if (intersection.IntersectionNormal is not null)
            intersection.IntersectionNormal = new Vector3(result.Intersection.X - cx, result.Intersection.Y - cy, result.Intersection.Z - cz);
        return true;
    }

    /// <summary>vt+0xDC Intersect_AABox = 00462D30 (thunk 00406375): false.</summary>
    public virtual bool IntersectAABox(in EnbAABoxIntersectionTest test) => false;

    /// <summary>vt+0xE0 Intersect_OBBox = 00462D50 (thunk 004179EA): false.</summary>
    public virtual bool IntersectOBBox(in EnbOBBoxIntersectionTest test) => false;

    /// <summary>vt+0x164 Scale = 00462FB0: nothing (CompositeRenderObjClass keeps it too).</summary>
    public virtual void Scale(float scale) { }

    /// <summary>vt+0x160 = 00462FD0 (thunk 004148E4, RET 0xC): Scale(x, y, z); nothing in the base.</summary>
    public virtual void Scale(float x, float y, float z) { }

    /// <summary>vt+0x158 = 00462F90 (thunk 004183D1, RET 8): Get_Snap_Point(index, out point); nothing written in the base.</summary>
    public virtual void GetSnapPoint(int index, ref System.Numerics.Vector3 point) { }

    /// <summary>vt+0x154 = 00462F70 (thunk 0040B938): Get_Num_Snap_Points, 0 in the base.</summary>
    public virtual int GetNumSnapPoints() => 0;

    /// <summary>vt+0x98 = 00462B30 (thunk 00405FF1): Set_Animation(anim0, frame0, anim1, frame1, ratio); empty in the base.</summary>
    public virtual void SetAnimation(EnbHAnimClass? anim0, float frame0, EnbHAnimClass? anim1, float frame1, float ratio) { }

    /// <summary>vt+0x9C = 00462B10 (thunk 004053C6): Set_Animation(anim, frame, play mode); empty in the base.</summary>
    public virtual void SetAnimation(EnbHAnimClass? anim, float frame, int playMode) { }

    /// <summary>vt+0xA4 = 00462B70 (thunk 0040BE42): Peek_Animation, null in the base.</summary>
    public virtual EnbHAnimClass? PeekAnimation() => null;

    /// <summary>vt+0xA8 = 00462B90 (thunk 00416969): Get_Num_Bones, 0 in the base.</summary>
    public virtual int GetNumBones() => 0;

    /// <summary>vt+0xAC = 00462BB0 (thunk 004017B2): Get_Bone_Name(i), null in the base.</summary>
    public virtual string? GetBoneName(int index) => null;

    /// <summary>vt+0xB4 = 00462C10 (thunk 0040DA30): Get_Bone_Transform(i): Validate_Transform (vt+0x4C), then +0x1C.</summary>
    public virtual EnbMatrix3D GetBoneTransform(int index)
    {
        ValidateTransform();
        return Transform;
    }

    /// <summary>vt+0xB8 = 00462BF0 (thunk 00412210): Get_Bone_Transform(name): Validate_Transform (vt+0x4C), then +0x1C.</summary>
    public virtual EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> name)
    {
        BoneIsMissing?.Invoke(this, name);
        ValidateTransform();
        return Transform;
    }

    /// <summary>vt+0xBC = 00462C30 (thunk 004153F7): Capture_Bone(i); empty in the base.</summary>
    public virtual void CaptureBone(int index) { }

    /// <summary>vt+0xC0 = 00462C50 (thunk 0040DE04): Release_Bone(i); empty in the base.</summary>
    public virtual void ReleaseBone(int index) { }

    /// <summary>vt+0xC4 = 00462C70 (thunk 00408A03): Is_Bone_Captured(i), false in the base.</summary>
    public virtual bool IsBoneCaptured(int index) => false;

    /// <summary>vt+0xC8 = 00462C90 (thunk 0040819D): Control_Bone(i, m, world translation); empty in the base.</summary>
    public virtual void ControlBone(int index, in EnbMatrix3D transform, bool worldTranslation) { }

    /// <summary>vt+0x14C = 00462F30 (thunk 004154BA): Set_User_Data(value, recursive): +0x84 = value.</summary>
    public virtual void SetUserData(object? value, bool recursive) => UserData = value;

    /// <summary>vt+0x108 00462D90: nothing in the base (HLodClass 0098EA70 sums its levels' polygons there).</summary>
    public virtual void RecalculateStaticLodFactors() { }

    /// <summary>vt+0x10C Increment_LOD 00462DB0: nothing.</summary>
    public virtual void IncrementLod() { }
    /// <summary>vt+0x110 Decrement_LOD 00462DD0: nothing.</summary>
    public virtual void DecrementLod() { }
    /// <summary>DAT_00AE7928: the cost of an object with no polygons.</summary>
    public const float ZeroPolyCost = 1.0e-6f;

    /// <summary>vt+0x104 Prepare_LOD 00942020: the optimizer's total cost (00C0754C) += vt+0x114; the object is not added
    /// to the optimizer's list.</summary>
    public virtual void PrepareLod(EnbCameraClass camera) => EnbPredictiveLodOptimizer.TotalCost += GetCost();

    /// <summary>Not in the original client: this and all that hangs on it is drawn at its best step and takes nothing of the budget (<see cref="EnbPredictiveLodOptimizer"/>). Whoever hangs it says so: the engines of the
    /// players' ships, which are better ones than the server sends (EnbClientGameObject) and must not make a station or a ship coarser.</summary>
    public ref bool IsOutsideBudget => ref _fields->IsOutsideBudget;

    /// <summary>Its best step, instead of <see cref="PrepareLod"/>.</summary>
    public virtual void ShowBest()
    {
        int best = GetLodCount() - 1;
        if (best > 0 && GetLodLevel() != best) SetLodLevel(best);
    }

    /// <summary>vt+0x114 Get_Cost 00942040: vt+0x20's polygon count as a float, or DAT_00AE7928 (1e-6) when it is 0.</summary>
    public virtual float GetCost()
    {
        int polys = GetNumPolys();
        return polys != 0 ? polys : ZeroPolyCost;
    }

    /// <summary>vt+0x130 Calculate_Cost_Value_Arrays 00942060: values[0] = DAT_00B1155C (FLT_MAX), values[1] = DAT_00B11560
    /// (-1), costs[0] = vt+0x114; returns 0 (the screen size is not used).</summary>
    public virtual int CalculateCostValueArrays(float screenSize, Span<float> values, Span<float> costs)
    {
        values[0] = EnbPredictiveLodOptimizer.AtMinLod;
        values[1] = EnbPredictiveLodOptimizer.AtMaxLod;
        costs[0] = GetCost();
        return 0;
    }

    /// <summary>vt+0x15C Get_Screen_Size 00941AF0: the camera's Validate_Transform (vt+0x4C); its position (+0x28 / +0x38
    /// / +0x48), viewport (+0x90..+0x9C) and projection bounds (00944860) give sx and sy; d is the distance from the camera
    /// to this object's bounding sphere centre (vt+0xF0); (radius / d)^2 * sy * sx * DAT_00AE78F8 (3.1415927), 0 when d is
    /// 0 (DAT_00AE7244). Every step is float (x87 at 24-bit precision).</summary>
    public virtual float GetScreenSize(EnbCameraClass camera)
    {
        camera.ValidateTransform();
        var p = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        var vpMin = camera.ViewportMin;
        var vpMax = camera.ViewportMax;
        camera.GetProjectionBounds(out var min, out var max);
        float sx = (vpMax.X - vpMin.X) / (max.X - min.X);
        float sy = (vpMax.Y - vpMin.Y) / (max.Y - min.Y);
        ref readonly var sphere = ref GetBoundingSphere();
        float dx = sphere.Center.X - p.X, dy = sphere.Center.Y - p.Y, dz = sphere.Center.Z - p.Z;
        float d = MathF.Sqrt((dz * dz + dy * dy) + dx * dx);     // 00941B88..00941B96
        float s = d == 0f ? 0f : sphere.Radius / d;
        return s * s * sy * sx * 3.1415927f;
    }
    /// <summary>vt+0x118 Get_Value 00462DF0: DAT_00B1155C (FLT_MAX, at min LOD).</summary>
    public virtual float GetValue() => EnbPredictiveLodOptimizer.AtMinLod;
    /// <summary>vt+0x11C Get_Post_Increment_Value 00462E10: DAT_00B11560 (-1, at max LOD).</summary>
    public virtual float GetPostIncrementValue() => EnbPredictiveLodOptimizer.AtMaxLod;
    /// <summary>vt+0x120 Set_LOD_Level 00462E30: nothing.</summary>
    public virtual void SetLodLevel(int level) { }
    /// <summary>vt+0x124 Get_LOD_Level 00462E50: 0.</summary>
    public virtual int GetLodLevel() => 0;
    /// <summary>vt+0x128 Get_LOD_Count 00462E70: 1.</summary>
    public virtual int GetLodCount() => 1;
    /// <summary>vt+0x12C Set_LOD_Bias 00462E90: nothing.</summary>
    public virtual void SetLodBias(float bias) { }
    /// <summary>vt+0x134 Get_Current_LOD 00462EB0 (MOV EAX,ECX; INC [EAX+4]): this, its reference count + 1.</summary>
    public virtual EnbRenderObjClass? GetCurrentLod()
    {
        AddRef();
        return this;
    }
    /// <summary>vt+0x148 Get_Material_Info 00462F10: null in the base.</summary>
    public virtual EnbMaterialInfoClass GetMaterialInfo() => default;
    /// <summary>vt+0x1A8 Is_Complete 00463270 (XOR AL,AL): false in the base.</summary>
    public virtual bool IsComplete() => false;

    /// <summary>vt+0x08.</summary>
    public abstract EnbRenderObjClass Clone();
    /// <summary>vt+0x0C: Class_ID.</summary>
    public abstract int GetClassId();
}
