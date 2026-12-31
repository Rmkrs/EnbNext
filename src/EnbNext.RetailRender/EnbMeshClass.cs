using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>MeshClass (0xA8; vtables 00B111A4 / 00B11190 / 00B1118C). +0x94 (the light environment Render writes) comes with Render.</summary>
public sealed unsafe class EnbMeshClass : EnbRenderObjClass
{
    /// <summary>+0x94, +0x98, +0xA0, +0xA4: what holds no managed reference lies in the object's block on the retail heap.</summary>
    private struct Numbers
    {
        public EnbLightEnvironmentClass LightEnvironment;
        public int BaseVertex;
        public int UniqueId;
        public bool SkipWhenFlagged;
    }

    private Numbers* Own => (Numbers*)Behind;

    /// <summary>DAT_00C011D8: the next unique id, one per process as in retail.</summary>
    public static int NextUniqueId;

    /// <summary>+0x8C: the model, shared by clones (written by MeshClass::Load_W3D 00940380).</summary>
    public EnbMeshModelClass? Model;
    /// <summary>+0x90: the decal manager (reference counted; null by default). Only Create_Decal 0093F020 (vt+0x140) makes
    /// one (009B6A70 rigid / 009B8180 skin); Delete_Decal 0093F350 forwards to its vt+0x10. 0093EA50 does not copy it;
    /// Load_W3D 00940380 and the destructor 0093E990 release it. Render 0093F390 queues it on the mesh renderer's
    /// visible-decal list.</summary>
    public EnbDecalMeshClass? DecalMesh;

    /// <summary>00C011C0: the one vector (DynamicVectorClass of points, vtable 00AE9AEC) that 0093F020 deforms a skin model's positions
    /// into.</summary>
    public static EnbHeapDynamicVector<System.Numerics.Vector3> DecalSkinPositions = EnbHeapDynamicVector<System.Numerics.Vector3>.Empty;

    /// <summary>vt+0x140 Create_Decal 0093F020(generator), in its order: nothing unless the decal switch 00BB9645 is set, and nothing
    /// for a translucent mesh (vt+0x198) unless the generator's +0xD8 is set. A skin model (Bits 0x400) takes the skin path: the vector 00C011C0
    /// resized (0047E770) to the model's vertex count when its active count is below it (and a successful resize cuts the active count to the
    /// capacity); the model's positions deformed into it through the container's (+0x80) vt+0xCC HTree (00958AB0); the face list C011B0 emptied;
    /// the generator's world box (+0x8C) copied as is; 0092AC40 collects the faces against the deformed positions; with any face a skin decal
    /// mesh (009B8180(this, the generator's +0xCC)) made when +0x90 is empty, then its vt+0x0C(generator, the box, C011B0, 00C011C0). Otherwise:
    /// vt+0x4C; the transform's orthonormal inverse (008C2BD0); the generator's world box (+0x8C) in model space (<see
    /// cref="DecalBoxInModelSpace"/>); the face list C011B0 emptied and filled by 0092A9B0; with any face a rigid decal mesh (009B6A70(this, the
    /// generator's +0xCC)) made when +0x90 is empty, then its vt+0x0C(generator, the box, C011B0, 0).</summary>
    public override void CreateDecal(EnbDecalGeneratorClass generator, EnbMeshRenderer renderer)
    {
        if (!renderer.DecalsEnabled) return;
        if (IsTranslucent() && !generator.ApplyToTranslucentMeshes) return;
        var model = Model!;
        if ((model.Bits & EnbMeshModelBits.Skin) != 0)
        {
            int n = model.VertexCount;
            if (DecalSkinPositions.ActiveCount < n) DecalSkinPositions.Resize(n);
            var data = DecalSkinPositions.All;
            var htree = Container!.GetHTree()!;
            model.DeformSkinPositions(data, htree);
            var faces = EnbProjectedFaceList.Shared;
            faces.Count = 0;
            var box = generator.WorldBox;
            model.CollectSkinBoxFaces(box, faces, data);
            if (faces.Count <= 0) return;
            DecalMesh ??= new EnbSkinDecalMeshClass(this, generator.DecalSystem);
            DecalMesh.AddDecal(generator, box, faces, renderer.Dx8, data);
            return;
        }
        ValidateTransform();
        var inv = Transform.OrthonormalInverse();
        var local = DecalBoxInModelSpace(inv, generator.WorldBox);
        var list = EnbProjectedFaceList.Shared;
        list.Count = 0;
        model.CollectBoxFaces(local, list);
        if (list.Count <= 0) return;
        DecalMesh ??= new EnbRigidDecalMeshClass(this, generator.DecalSystem);
        DecalMesh.AddDecal(generator, local, list, renderer.Dx8);
    }

    /// <summary>0093F020's model-space box (0093F0DE..0093F14F): the centre row by row as ((inv[r,0] *
    /// c.x + inv[r,2] * c.z) + inv[r,1] * c.y) + inv[r,3] (not the order of 0093F620's <see
    /// cref="ProjectorBoxInModelSpace"/>); the basis 008C3CF0(inv, box basis); the extent copied.</summary>
    public static EnbOBBoxClass DecalBoxInModelSpace(in EnbMatrix3D inv, in EnbOBBoxClass box)
    {
        var c = box.Center;
        var r = new EnbOBBoxClass { Extent = box.Extent };
        float x = inv.M11 * c.X + inv.M13 * c.Z; x += inv.M12 * c.Y; x += inv.M14;
        float y = inv.M21 * c.X + inv.M23 * c.Z; y += inv.M22 * c.Y; y += inv.M24;
        float z = inv.M31 * c.X + inv.M33 * c.Z; z += inv.M32 * c.Y; z += inv.M34;
        r.Center = new System.Numerics.Vector3(x, y, z);
        MultiplyBasis(inv, box, ref r);
        return r;
    }

    /// <summary>vt+0x144 Delete_Decal 0093F350(id): with a decal manager (+0x90), its vt+0x10(id) (the result dropped).</summary>
    public override void DeleteDecal(uint decalId)
    {
        DecalMesh?.DeleteDecal(decalId);
    }
    /// <summary>+0x9C: the next mesh on its skin container's visible list (00979B10; 009797A0 walks it).</summary>
    public EnbMeshClass? NextVisibleSkin;
    /// <summary>+0xA0.</summary>
    public ref int UniqueId => ref Own->UniqueId;
    /// <summary>+0x94: the light environment Render copies from the render info (null on the scene path).</summary>
    public ref EnbLightEnvironmentClass LightEnvironment => ref Own->LightEnvironment;
    /// <summary>+0x98: the base vertex 0097A230 puts in 00BFFEEC's low word before the mesh's draw; 0 from 0093E920, copied
    /// by 0093EA50 (its other writers are not traced).</summary>
    public ref int BaseVertex => ref Own->BaseVertex;
    /// <summary>+0xA4 (byte): with 00C0CBE8 set, 0097A230 draws nothing for the mesh; 0 from 0093E920 and 0093EA50 (its other
    /// writers are not traced).</summary>
    public ref bool SkipWhenFlagged => ref Own->SkipWhenFlagged;

    /// <summary>0093E920 (the construction the mesh load 0093E690 makes): base 00941880, no model, the next unique id.</summary>
    public EnbMeshClass() : base(sizeof(Numbers))
    {
        *Own = default;
        UniqueId = NextUniqueId++;
    }

    /// <summary>0093EA50 EnbMeshCopyConstructSharedModel: base copy 00941970, the same model referenced (+4 + 1), +0x98 copied, a new unique id,
    /// +0xA4 = 0.</summary>
    public EnbMeshClass(EnbMeshClass source) : base(source, sizeof(Numbers))
    {
        *Own = default;
        source.Model?.AddRef();
        Model?.ReleaseRef();
        Model = source.Model;
        BaseVertex = source.BaseVertex;
        UniqueId = NextUniqueId++;
    }

    /// <summary>EnbMeshDeformUsingParentHierarchy 0093EF80(positionsOut, normalsOut): the container's (+0x80) HTree
    /// (vt+0xCC), then 00958B90 on the model (+0x8C).</summary>
    public void DeformUsingParentHierarchy(Span<System.Numerics.Vector3> positionsOut, Span<System.Numerics.Vector3> normalsOut)
    {
        var htree = Container!.GetHTree()!;
        EnbMeshDeform.DeformRigid(Model!, positionsOut, normalsOut, htree);
    }

    /// <summary>vt+0xF8 = 00940CE0: the model sphere (geometry +0x60.., radius +0x6C); no model: centre 0, radius 1.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
        => sphere = Model is { } model
            ? new EnbSphereClass { Center = model.SphereCenter, Radius = model.SphereRadius }
            : new EnbSphereClass { Radius = 1f };

    /// <summary>vt+0xFC = 00940D10: the model box (centre (min+max)/2, extent (max-min)/2 from geometry +0x48 / +0x54);
    /// no model: centre 0, extent 1.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
        => box = Model is { } model
            ? new EnbAABoxClass { Center = (model.BoxMin + model.BoxMax) / 2f, Extent = (model.BoxMax - model.BoxMin) / 2f }
            : new EnbAABoxClass { Extent = System.Numerics.Vector3.One };

    /// <summary>vt+0x1BC = 00940EB0: the sphere (vt+0xF8), validated and its centre transformed; the box from the model
    /// box through TransformBoundingBox unless the model has bits 0xA00, then from the sphere; Bits |= 0x2000.</summary>
    public override void UpdateCachedBoundingVolumes()
    {
        GetObjectSphere(ref Sphere);
        ValidateTransform();
        Sphere.Center = TransformPoint(Transform, Sphere.Center);
        if (((uint)Model!.Bits & 0xA00) == 0)
        {
            GetObjectBox(ref Box);
            ValidateTransform();
            Box = EnbAABoxClass.TransformBoundingBox(Transform, Box);
        }
        else
        {
            Box = new EnbAABoxClass { Center = Sphere.Center, Extent = new System.Numerics.Vector3(Sphere.Radius) };
        }
        Bits |= EnbRenderObjBits.BoundsValid;
    }

    /// <summary>The pass draw 0093F620(pass, ib) the container walks (00977C20, 009789F0,
    /// 009797A0) run for each queued task. The light environment (+0x94, when set) through 00926460(env, 1). A skinned
    /// model (Bits 0x400): the pass state (0092E720), 00924EC0(ib, 0), the identity world unless already (0x40001), each
    /// range entry of the model's +0x84 list drawn with the mesh's base vertex (+0x98). Otherwise without a projector box
    /// (pass +0x34) or with 00BBAEE0 clear: the pass state, 00924EC0(ib, 0), the world = the mesh transform as stored
    /// (rows into columns, dirty &amp; ~0x40000 | 1; no vt+0x4C first) and the records drawn the same way. Else the
    /// projected path: C011BC = 0; vt+0x4C; the mesh transform's orthonormal inverse (008C2BD0); the box in model space
    /// (its centre ((m02 * z + m01 * y) + m00 * x) + m03 per row, its basis the inverse's rotation times the box basis by
    /// 008C3CF0, the extent copied); the direction = minus that basis's third column; the faces collected by 0092A900 (no
    /// AABTree, +0x70) or 0092AAE0. With any: a dynamic IB (type 3 for a sorted model (Bits 0x10) with triangle sorting,
    /// else 2) of 3 * count indices, each collected face's three indices (model +0x2C) copied in order while the lowest
    /// (from the vertex count +0x28) and highest (from 0) are tracked (exact in the x87 FCOM / __ftol sequence, since
    /// they are 16-bit); unlocked; the first range record's +0x14 as base; the pass state; vt+0x4C; the world = the
    /// mesh transform; 00924FF0(access, base); DrawTriangleList(0, count, lowest, highest - lowest + 1); retired.</summary>
    public void RenderMaterialPass(EnbMaterialPassClass pass, EnbIndexBufferClass? indexBuffer, EnbDX8Wrapper dx8, bool triangleSorting)
    {
        if (!LightEnvironment.IsNull) dx8.ApplyLightEnvironment(LightEnvironment, true);
        var model = Model!;
        if ((model.Bits & EnbMeshModelBits.Skin) != 0)
        {
            pass.ApplyCachedState(dx8);
            dx8.SetIndexBuffer(indexBuffer, 0);
            dx8.SetWorldIdentity();
            DrawPassRanges(model, dx8);
            return;
        }
        if (pass.Projector is null || !EnbWW3D.MaterialPassProjection)
        {
            pass.ApplyCachedState(dx8);
            dx8.SetIndexBuffer(indexBuffer, 0);
            dx8.SetWorldTransform(EnbTextureCategory.ToD3D(Transform));
            DrawPassRanges(model, dx8);
            return;
        }
        var list = EnbProjectedFaceList.Shared;
        list.Count = 0;
        ValidateTransform();
        var inv = Transform.OrthonormalInverse();
        var local = ProjectorBoxInModelSpace(inv, pass.Projector.Box);
        var dir = new System.Numerics.Vector3(-local.M13, -local.M23, -local.M33);
        if (model.AABTree is null) model.CollectFacingFaces(dir, list);
        else model.CollectProjectedFaces(local, dir, list);
        int count = list.Count;
        if (count <= 0) return;
        int type = (model.Bits & EnbMeshModelBits.Sort) != 0 && triangleSorting ? 3 : 2;
        int lowest = model.VertexCount;
        int highest = 0;
        var access = new EnbDynamicIBAccess(dx8, type, unchecked((ushort)(count * 3)));
        var dst = access.Lock();
        var src = model.PolygonIndices!;
        for (int i = 0; i < count; i++)
        {
            int face = list.Data[i] * 3;
            ushort a = src[face], b = src[face + 1], c = src[face + 2];
            dst[i * 3] = a;
            dst[i * 3 + 1] = b;
            dst[i * 3 + 2] = c;
            if (a < lowest) lowest = a;
            if (b < lowest) lowest = b;
            if (c < lowest) lowest = c;
            if (highest < a) highest = a;
            if (highest < b) highest = b;
            if (highest < c) highest = c;
        }
        access.Unlock();
        int vertexBase = model.FirstRange->VertexBase;
        pass.ApplyCachedState(dx8);
        ValidateTransform();
        dx8.SetWorldTransform(EnbTextureCategory.ToD3D(Transform));
        dx8.SetDynamicIndexBuffer(access, unchecked((ushort)vertexBase));
        dx8.DrawTriangleList(0, count, lowest, highest - lowest + 1);
        access.Retire();
    }

    /// <summary>0093F620's model-space box (0093F85F..0093F944): the centre row by row as
    /// ((inv[r,2] * c.z + inv[r,1] * c.y) + inv[r,0] * c.x) + inv[r,3]; the basis 008C3CF0(inv, box basis) in its asm
    /// order; the extent copied.</summary>
    public static EnbOBBoxClass ProjectorBoxInModelSpace(in EnbMatrix3D inv, in EnbOBBoxClass box)
    {
        var c = box.Center;
        var r = new EnbOBBoxClass { Extent = box.Extent };
        float x = inv.M13 * c.Z + inv.M12 * c.Y; x += inv.M11 * c.X; x += inv.M14;
        float y = inv.M23 * c.Z + inv.M22 * c.Y; y += inv.M21 * c.X; y += inv.M24;
        float z = inv.M33 * c.Z + inv.M32 * c.Y; z += inv.M31 * c.X; z += inv.M34;
        r.Center = new System.Numerics.Vector3(x, y, z);
        MultiplyBasis(inv, box, ref r);
        return r;
    }

    /// <summary>008C3CF0(a, b, out): a's rotation rows times b's basis into out's basis, each sum in the asm order
    /// (also 00965270's call with an identity b).</summary>
    public static void MultiplyBasis(in EnbMatrix3D inv, in EnbOBBoxClass box, ref EnbOBBoxClass r)
    {
        float t;
        t = inv.M11 * box.M11 + inv.M12 * box.M21; t += box.M31 * inv.M13; r.M11 = t;
        t = inv.M12 * box.M22 + box.M32 * inv.M13; t += box.M12 * inv.M11; r.M12 = t;
        t = inv.M12 * box.M23 + box.M33 * inv.M13; t += box.M13 * inv.M11; r.M13 = t;
        t = inv.M22 * box.M21 + inv.M21 * box.M11; t += inv.M23 * box.M31; r.M21 = t;
        t = inv.M23 * box.M32 + inv.M22 * box.M22; t += inv.M21 * box.M12; r.M22 = t;
        t = inv.M23 * box.M33 + inv.M22 * box.M23; t += inv.M21 * box.M13; r.M23 = t;
        t = inv.M31 * box.M11 + box.M31 * inv.M33; t += inv.M32 * box.M21; r.M31 = t;
        t = box.M32 * inv.M33 + box.M22 * inv.M32; t += box.M12 * inv.M31; r.M32 = t;
        t = box.M33 * inv.M33 + box.M23 * inv.M32; t += box.M13 * inv.M31; r.M33 = t;
    }

    private void DrawPassRanges(EnbMeshModelClass model, EnbDX8Wrapper dx8)
    {
        if (!model.HasRangeRecords) return;
        EnbHeapMultiListNode* end = &model.RangeRecords->Sentinel;
        for (var node = end->Next; node != end; node = node->Next) DrawPassRange(EnbRangeRecord.Of(node), dx8);
    }

    /// <summary>One range entry of 0093F620's plain and skinned loops: 00BFFEEC's low word = +0x98 when it differs
    /// (dirty 0x20000), then the strip 00925480(+0x10, +0x18 - 2, +0x1C, +0x20) for a strip record (+0x24) or the list
    /// 00925460(+0x10, +0x18 / 3, +0x1C, +0x20).</summary>
    private void DrawPassRange(EnbRangeRecord* record, EnbDX8Wrapper dx8)
    {
        if (dx8.IndexBaseVertex != (ushort)BaseVertex) dx8.SetBaseVertex((ushort)BaseVertex);
        if (record->Strip) dx8.DrawTriangleStrip(record->IndexStart, (ushort)(record->IndexCount - 2), record->MinVertex, record->VertexSpan);
        else dx8.DrawTriangleList(record->IndexStart, (int)((uint)record->IndexCount / 3), record->MinVertex, record->VertexSpan);
    }

    /// <summary>vt+0x24 = 0093F390: the admission below with WW3D's mesh renderer 00C07630 and the static-sort byte
    /// 00BFAE50.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
        => Render(ref rinfo, EnbWW3D.MeshRenderer!,
            EnbWW3D.StaticSortAdmissionEnabled);

    /// <summary>EnbMeshRenderAdmission 0093F390 (a sorted model takes the same path; 0097A230 sorts its triangles): hidden
    /// meshes and meshes the camera frustum rejects (unless skinned) are skipped; an unregistered model is registered
    /// (00958750); then, unless the override flags hold it back, one task per range record (009776F0); a skinned model
    /// (Bits 0x400) that queued tasks goes on the visible list (00979B10) of the container of its first range record's
    /// category (record +0xC, category +0x34). staticSortAdmission is EnbStaticSortAdmissionEnabled
    /// 00BFAE50, which the caller passes: with it set and a non-zero model sort-level byte (+0x1C, sign-extended), the mesh
    /// goes to the static-sort list (00919000 -> DAT_00BFAE6C vt+4) with that level, +0x94 takes the render info's light
    /// environment and nothing is drawn. Last the decal step (0093F5A3..0093F5F5): with a decal mesh (+0x90) and override
    /// flag 4 clear, the bounding sphere (vt+0xF0) centre goes to view space (00944D20) and, when -z - radius is below
    /// <see cref="DecalRejectionDistance"/>, 0097B0E0 puts the decal mesh on the renderer's visible-decal list.</summary>
    public void Render(ref EnbRenderInfoClass rinfo, EnbMeshRenderer renderer, bool staticSortAdmission)
    {
        if (!IsNotHiddenAtAll()) return;
        var model = Model!;
        if (staticSortAdmission)
        {
            if (model.SortLevel != 0)
            {
                EnbWW3D.StaticSortList!
                    .Add(this, (uint)(int)(sbyte)model.SortLevel);
                LightEnvironment = rinfo.LightEnvironment;
                return;
            }
            LightEnvironment = rinfo.LightEnvironment;
        }
        rinfo.Camera.UpdateProjection();
        if ((model.Bits & EnbMeshModelBits.Skin) == 0 && rinfo.Camera.Frustum.TestBox(GetBoundingBox()) == 1) return;
        if (!model.HasRangeRecords) model.RegisterForRendering(renderer);
        var container = model.FirstRange->Category->Container;
        uint flags = rinfo.CurrentOverrideFlags();
        uint shader = model.CurrentMaterial.Shaders[0];
        bool translucent = (shader & 0x40000) != 0 || (shader & 0xC000) == 0x8000;
        bool queued = false;
        if (((flags & 8) != 0 && translucent) || (flags & 4) == 0)
        {
            EnbHeapMultiListNode* end = &model.RangeRecords->Sentinel;
            for (var node = end->Next; node != end; node = node->Next)
            {
                var range = EnbRangeRecord.Of(node);
                EnbTextureCategory.EnqueueTask(range->Category, range, this, container); // all of a model lie in one container
            }
            queued = true;
        }
        for (int i = 0; i < rinfo.PassCount; i++)
        {
            var pass = (EnbMaterialPassClass)rinfo.Passes[i]!;
            if (!IsTranslucent() || pass.Byte30)
            {
                if ((rinfo.CurrentOverrideFlags() & 4) == 0) container.EnqueueMaterialPass(pass, this);
                else container.EnqueueDelayedPass(pass, this);
                queued = true;
            }
        }
        if (queued && (model.Bits & EnbMeshModelBits.Skin) != 0)
            ((EnbSkinContainer)container).AddVisibleMesh(this);
        // 0093F5A3..0093F5F5: the decal step.
        if (DecalMesh is { } decals && (rinfo.CurrentOverrideFlags() & 4) == 0)
        {
            ref readonly var sphere = ref GetBoundingSphere();
            var view = rinfo.Camera.TransformToViewSpace(sphere.Center);
            float d = -view.Z;
            d -= sphere.Radius;
            if (!(d >= DecalRejectionDistance)) renderer.AddDecalToRenderList(decals);
        }
    }

    /// <summary>DAT_00BB9648 (1000000.0f, 0x49742400; no writer): the decal rejection distance. Mesh Render 0093F390 queues
    /// the decal mesh when -viewZ - radius compares below it (FCOMP, TEST AH,0x01: unordered counts as below).</summary>
    public const float DecalRejectionDistance = 1000000.0f;

    /// <summary>MeshClass::Load_W3D 00940380: the old model (+0x8C) and decal manager (+0x90) released; a new model (0xA4,
    /// 00958360) loads (model vt+0x08 009BAA00; its exceptions propagate); non-zero -> no model and 2. Then the collision
    /// type ((attributes &gt;&gt; 4) &amp; 0xFF) &lt;&lt; 1 (vt+0x1A4), hidden from attributes 0x1000 (vt+0x184), and translucent
    /// (vt+0x19C) when the model is sorted (+0x18 &amp; 0x10) or any pass-0 shader of the current material (per polygon via
    /// 00946FD0 when it has them, else +0x94) has a dest blend (0xE0) or alpha test (0x40000); 0.</summary>
    public int LoadW3D(EnbChunkLoadClass loader)
    {
        Model?.ReleaseRef();
        Model = null;
        DecalMesh?.ReleaseRef();
        DecalMesh = null;
        var model = new EnbMeshModelClass();
        Model = model;
        if (model.LoadW3D(loader) != 0)
        {
            model.ReleaseRef();
            Model = null;
            return 2;
        }
        SetCollisionType((int)(((model.Attributes >> 4) & 0xFF) << 1));
        SetHidden((model.Attributes & 0x1000) != 0);
        bool translucent = (model.Bits & EnbMeshModelBits.Sort) != 0;
        var material = model.CurrentMaterial;
        if (material.PolygonShaders[0].IsNull)
        {
            translucent |= BlendsOrTests(material.Shaders[0]);
        }
        else
        {
            for (int i = 0; i < model.PolygonCount; i++) translucent |= BlendsOrTests(material.GetShader(i, 0));
        }
        SetTranslucent(translucent);
        return 0;
    }

    private static bool BlendsOrTests(uint shader) => (shader & 0xE0) != 0 || (shader & 0x40000) != 0;

    /// <summary>vt+0x08 = 0093ED00 EnbMeshClone.</summary>
    public override EnbRenderObjClass Clone() => new EnbMeshClass(this);

    /// <summary>vt+0x20 = Get_Num_Polys 0093F370: the model's (+0x8C) current description (+0x7C) pass count times its
    /// polygon count (+0x24); 0 without a model.</summary>
    public override int GetNumPolys() => Model is null ? 0 : Model.CurrentMaterial.PassCount * Model.PolygonCount;

    /// <summary>vt+0x168 = 00941090: the model's sort level (+0x1C, a signed byte), 0 without a model.</summary>
    public override int GetStaticSortLevel() => Model is { } model ? (sbyte)model.SortLevel : 0;

    /// <summary>vt+0x16C = 009410B0: the low byte into the model's +0x1C (the model is shared), nothing without a model.</summary>
    public override void SetStaticSortLevel(int level)
    {
        if (Model is { } model) model.SortLevel = unchecked((byte)level);
    }

    /// <summary>vt+0x0C = 0093E980: 0 (mesh).</summary>
    public override int GetClassId() => 0;

    /// <summary>vt+0xD0 Cast_Ray = 00940530 (asm 00940530..009407CF). False when the test's type (+4) and Get_Collision_Type
    /// (vt+0x1A0) share no bit, when Is_Animation_Hidden (vt+0x188), or when the result's StartBad is set. vt+0x4C; M =
    /// the transform. Model bits 0x200: M = BuildTransformBetweenPoints(its translation, its translation - the test's unit
    /// direction (+0x30), 0); else 0x800: (its translation, the test's P0 (+0xC), 0). The ray goes into model space
    /// through M's inverse (008C2BD0, 008DE2E0) and the model casts it (0092AE10). On a hit the collided object (+8) is
    /// this, the normal goes back through M's rotation ((m[r,2]*n.z + m[r,1]*n.y) + m[r,0]*n.x), and with
    /// ComputeContactPoint the contact through M: ((m00*x + m02*z) + m01*y) + m03, then ((m[r,2]*z + m[r,1]*y) +
    /// m[r,0]*x) + m[r,3] for rows 1 and 2.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (IsAnimationHidden()) return false;
        if (test.Result.StartBad) return false;
        ValidateTransform();
        var m = Transform;
        var position = new System.Numerics.Vector3(m.M14, m.M24, m.M34);
        if ((Model!.Bits & EnbMeshModelBits.CameraFacing) != 0)
        {
            float x = m.M14 - test.Ray.Direction.X;
            float y = m.M24 - test.Ray.Direction.Y;
            float z = m.M34 - test.Ray.Direction.Z;
            m = EnbMatrix3D.BuildTransformBetweenPoints(position, new System.Numerics.Vector3(x, y, z), 0f);
        }
        else if (((uint)Model.Bits & 0x800) != 0)
        {
            m = EnbMatrix3D.BuildTransformBetweenPoints(position, test.Ray.P0, 0f);
        }
        var inverse = m.OrthonormalInverse();
        var ray = EnbCollisionMath.TransformLineSeg(test.Ray, inverse);
        bool hit = Model.CastRay(ray, ref test.Result);
        if (!hit) return false;
        test.CollidedRenderObj = this;
        var n = test.Result.Normal;
        float nx = m.M13 * n.Z + m.M12 * n.Y; nx = nx + m.M11 * n.X;
        float ny = m.M23 * n.Z + m.M22 * n.Y; ny = ny + m.M21 * n.X;
        float nz = m.M33 * n.Z + m.M32 * n.Y; nz = nz + m.M31 * n.X;
        test.Result.Normal = new System.Numerics.Vector3(nx, ny, nz);
        if (test.Result.ComputeContactPoint)
        {
            var c = test.Result.ContactPoint;
            float cx = m.M11 * c.X + m.M13 * c.Z; cx = cx + m.M12 * c.Y; cx = cx + m.M14;
            float cy = m.M23 * c.Z + m.M22 * c.Y; cy = cy + m.M21 * c.X; cy = cy + m.M24;
            float cz = m.M33 * c.Z + m.M32 * c.Y; cz = cz + m.M31 * c.X; cz = cz + m.M34;
            test.Result.ContactPoint = new System.Numerics.Vector3(cx, cy, cz);
        }
        return true;
    }

    /// <summary>vt+0xD8 Cast_OBBox = 00940830: false when the test's type (+4) and Get_Collision_Type (vt+0x1A0) share
    /// no bit or the result's StartBad is set (no hidden or camera-facing test here). vt+0x4C; the transform's
    /// orthonormal inverse (008C2BD0); the model-space copy 0092E2F0 (<see cref="EnbOBBoxCollisionTest.ToSpace"/>); the
    /// model cast 0092AE70. On a hit the collided object (+8) is this, the normal back through the transform's rotation
    /// ((n.z*m[r,2] + m[r,1]*n.y) + m[r,0]*n.x for rows 0 and 1, (m21*n.y + n.z*m22) + n.x*m20 for row 2) and with
    /// ComputeContactPoint the contact ((m01*c.y + c.x*m00) + c.z*m02) + m03, ((c.z*m12 + c.y*m11) + c.x*m10) + m13,
    /// ((c.x*m20 + m22*c.z) + m21*c.y) + m23.</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (test.Result.StartBad) return false;
        ValidateTransform();
        var m = Transform;
        var inverse = m.OrthonormalInverse();
        test.ToSpace(inverse, out var box, out var move, out var sweepMin, out var sweepMax);
        bool hit = Model!.CastOBBox(box, move, sweepMin, sweepMax, ref test.Result);
        if (!hit) return false;
        test.CollidedRenderObj = this;
        var n = test.Result.Normal;
        float nx = n.Z * m.M13 + m.M12 * n.Y; nx = nx + m.M11 * n.X;
        float ny = n.Z * m.M23 + n.Y * m.M22; ny = ny + m.M21 * n.X;
        float nz = m.M32 * n.Y + n.Z * m.M33; nz = nz + n.X * m.M31;
        test.Result.Normal = new System.Numerics.Vector3(nx, ny, nz);
        if (test.Result.ComputeContactPoint)
        {
            var c = test.Result.ContactPoint;
            float cx = m.M12 * c.Y + c.X * m.M11; cx = cx + c.Z * m.M13; cx = cx + m.M14;
            float cy = c.Z * m.M23 + c.Y * m.M22; cy = cy + c.X * m.M21; cy = cy + m.M24;
            float cz = c.X * m.M31 + m.M33 * c.Z; cz = cz + m.M32 * c.Y; cz = cz + m.M34;
            test.Result.ContactPoint = new System.Numerics.Vector3(cx, cy, cz);
        }
        return true;
    }

    /// <summary>vt+0xD4 Cast_AABox 009407E0: false when the types share no bit or StartBad is set; vt+0x4C; the model casts it
    /// with the transform (0092AED0); on a hit the collided object (+8) is this.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        if (test.Result.StartBad) return false;
        ValidateTransform();
        if (!Model!.CastAABoxInSpace(ref test, Transform)) return false;
        test.CollidedRenderObj = this;
        return true;
    }

    /// <summary>vt+0xDC Intersect_AABox 009409B0: false when the types share no bit; vt+0x4C; the box as an oriented
    /// one in the inverse's space (008C2BD0): the centre ((m00*x + m01*y) + m02*z) + m03, then ((m[r,2]*z + m[r,1]*y) +
    /// m[r,0]*x) + m[r,3] for rows 1 and 2; the extent copied; the inverse's rotation (008C3C70); with its bounds against the
    /// model (0092AEA0).</summary>
    public override bool IntersectAABox(in EnbAABoxIntersectionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        ValidateTransform();
        var inv = Transform.OrthonormalInverse();
        var c = test.Box.Center;
        float x = inv.M11 * c.X + inv.M12 * c.Y; x = x + inv.M13 * c.Z; x = x + inv.M14;
        float y = inv.M23 * c.Z + inv.M22 * c.Y; y = y + inv.M21 * c.X; y = y + inv.M24;
        float z = inv.M33 * c.Z + inv.M32 * c.Y; z = z + inv.M31 * c.X; z = z + inv.M34;
        var box = new EnbOBBoxClass
        {
            M11 = inv.M11, M12 = inv.M12, M13 = inv.M13, M21 = inv.M21, M22 = inv.M22, M23 = inv.M23, M31 = inv.M31, M32 = inv.M32, M33 = inv.M33,
            Center = new System.Numerics.Vector3(x, y, z), Extent = test.Box.Extent,
        };
        return Model!.IntersectOBBox(box, box.ColumnBounds());
    }

    /// <summary>vt+0xE0 Intersect_OBBox 00940B40: as vt+0xDC with the test's own box: the centre ((m01*y + m00*x) +
    /// m02*z) + m03, then ((m[r,0]*x + m[r,2]*z) + m[r,1]*y) + m[r,3] for rows 1 and 2; the basis the inverse's rotation times
    /// the box's (008C3CF0).</summary>
    public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        ValidateTransform();
        var inv = Transform.OrthonormalInverse();
        var c = test.Box.Center;
        float x = inv.M12 * c.Y + inv.M11 * c.X; x = x + inv.M13 * c.Z; x = x + inv.M14;
        float y = inv.M21 * c.X + inv.M23 * c.Z; y = y + inv.M22 * c.Y; y = y + inv.M24;
        float z = inv.M31 * c.X + inv.M33 * c.Z; z = z + inv.M32 * c.Y; z = z + inv.M34;
        var box = new EnbOBBoxClass { Center = new System.Numerics.Vector3(x, y, z), Extent = test.Box.Extent };
        MultiplyBasis(inv, test.Box, ref box);
        return Model!.IntersectOBBox(box, box.ColumnBounds());
    }

    /// <summary>vt+0x164 Scale = 0093EDD0 (asm 0093EDD0..0093EEAB): nothing when the scale equals 1.0f (00AE7240; FCOMP,
    /// TEST AH,0x40). A shared model (count not 1) is replaced by a copy (00958440, the counts in the asm's order); its
    /// vector arrays cloned (009596E0); 0092D460(model, (s, s, s)); Bits lose 0x2000; the container's (vt+0x48)
    /// vt+0x100.</summary>
    public override void Scale(float scale)
    {
        if (scale == 1f || float.IsNaN(scale)) return;
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(this, false);
        EnbRenderObjectInstanceLocal.CloneVectorArrays(Model!);
        Model!.Scale(new System.Numerics.Vector3(scale, scale, scale));
        Bits &= ~EnbRenderObjBits.BoundsValid;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
    }

    /// <summary>vt+0x160 Scale(x, y, z) = 0093EEB0 (no test against 1.0): a shared model (count not 1) replaced by a
    /// copy (00958440), its vector arrays cloned (009596E0), 0092D460(model, (x, y, z)), Bits lose 0x2000, the container's
    /// (vt+0x48) vt+0x100.</summary>
    public override void Scale(float x, float y, float z)
    {
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(this, false);
        EnbRenderObjectInstanceLocal.CloneVectorArrays(Model!);
        Model!.Scale(new System.Numerics.Vector3(x, y, z));
        Bits &= ~EnbRenderObjBits.BoundsValid;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
    }

    /// <summary>0093EC20(point): the point into the mesh's space, d = p - the translation (+0x28 / +0x38 / +0x48), x = (d.z
    /// * M31 + d.y * M21) + d.x * M11, y = (d.z * M32 + d.x * M12) + d.y * M22, z = (d.z * M33 + d.x * M13) + d.y * M23 (the
    /// asm's order), then 0092AD70 on the model (+0x8C; <see cref="EnbMeshModelClass.IsPointInside"/>; a null model faults
    /// in retail).</summary>
    public bool ContainsPoint(System.Numerics.Vector3 point)
    {
        var m = Transform;
        float dx = point.X - m.M14, dy = point.Y - m.M24, dz = point.Z - m.M34;
        float x = dz * m.M31 + dy * m.M21;
        x = x + dx * m.M11;
        float y = dz * m.M32 + dx * m.M12;
        y = y + dy * m.M22;
        float z = dz * m.M33 + dx * m.M13;
        z = z + dy * m.M23;
        return Model!.IsPointInside(new System.Numerics.Vector3(x, y, z));
    }

    /// <summary>vt+0x10 = 0093ED30: the model's name (0092A700 on +0x8C; a null model faults in retail).</summary>
    public override string? GetName() => Model!.GetName();

    /// <summary>vt+0x148 = 0093ED80: the model's (+0x8C) material info (+0x80) with a reference added; null without
    /// either.</summary>
    public override EnbMaterialInfoClass GetMaterialInfo()
    {
        if (Model is null) return default;
        var info = Model.MaterialInfo;
        if (info.IsNull) return default;
        info.AddRef();
        return info;
    }

    /// <summary>vt+0x14 = 0093ED40: the model's Set_Name 0092A710 on +0x8C (a null model faults in retail).</summary>
    public override void SetName(string? name) => Model!.SetName(name);

    /// <summary>vt+4 0093E990: the model (+0x8C) released and cleared, the decal manager (+0x90) the same; then the render
    /// object's 00941390 (the hook +0x88 deleted through vt+0(1), the node +0x10 unlinked 009D0F50).</summary>
    protected override void Destruct()
    {
        Model?.ReleaseRef();
        Model = null;
        DecalMesh?.ReleaseRef();
        DecalMesh = null;
        base.Destruct();
    }
}
