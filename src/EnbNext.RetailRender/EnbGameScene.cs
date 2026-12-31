namespace EnbNext.RetailRender;

/// <summary>The game scene base (00494EE0 over SimpleSceneClass; vtable 00AEA790, Class_ID vt+8 00495F60 = 0x10002;
/// shared/projs): +0x98 the projector manager, +0x9C the shadow definition it hands to the shadow sources, +0xA0 the
/// static culling system (AABTree under the scene wrapper 00AEA820), +0xA4 the dynamic one (grid under 00AEA860); and
/// EnbGameScene (0075ECF0, vtable 00B03D3C, Client/enbscene): +0xA8 the "plt" list, +0xC0 the "clouds" list, +0xD8 the
/// land object, +0xDC the list of meshes (Class_ID 0 / 0x19, or an RSL object whose current model is one), each list a 0x18
/// list object (vtable 00B03DC0). The fog / ambient accessors 00495DE0..00495EF0 are the base layer's, unchanged.</summary>
public sealed class EnbGameScene : EnbSimpleSceneClass
{
    /// <summary>DAT_00B71EEC: the 3-byte name prefix 0075F180 compares (\"plt\").</summary>
    public const string PlanetPrefix = "plt";
    /// <summary>s_clouds_00B9B0D8: the 6-byte prefix 0075F180 compares.</summary>
    public const string CloudsPrefix = "clouds";

    /// <summary>+0x98.</summary>
    public EnbTextureProjectorManager? ProjectorManager;
    /// <summary>+0x9C (0x1C, vtable 00AEA814).</summary>
    public EnbShadowDefinition? ShadowDefinition;
    /// <summary>+0xA0.</summary>
    public EnbAABTreeCullSystem? StaticCullingSystem;
    /// <summary>+0xA4.</summary>
    public EnbGridCullSystem? DynamicCullingSystem;
    /// <summary>+0xA8 (sentinel +0xAC).</summary>
    public readonly EnbMultiListClass<EnbRenderObjClass> PlanetList = new();
    /// <summary>+0xC0 (sentinel +0xC4).</summary>
    public readonly EnbMultiListClass<EnbRenderObjClass> CloudList = new();
    /// <summary>+0xD8 (counted).</summary>
    public EnbRenderObjClass? Land;
    /// <summary>+0xDC (sentinel +0xE0).</summary>
    public readonly EnbMultiListClass<EnbRenderObjClass> MeshList = new();

    /// <summary>0075ECF0 over 00494EE0, in its order: +0x98..+0xA4 = 0; the three lists empty, +0xD8 = 0; then 00495280
    /// (unless the command line has -NOPROJECTORS: +0x98 = a new projector manager (00491DD0), +0x9C = a new shadow
    /// definition (count 1, byte +8 = 1, +9 / +0xA = 0, +0xC = 0.75f, +0x10 = 0, +0x14 = 3000.0f, +0x18 = 0x40), every
    /// object already in the render list registered by 00495430), 00495560 (+0xA0 = a new AABTree system, each object
    /// through 004957A0) and 00495680 (+0xA4 = a new grid system, each object through 00495870). The host passes the
    /// CommandLineIterator result (NextArgMatch(\"-NOPROJECTORS\")) as noProjectors.</summary>
    public EnbGameScene(bool noProjectors)
    {
        ProjectorManager = null;
        ShadowDefinition = null;
        StaticCullingSystem = null;
        DynamicCullingSystem = null;
        Land = null;
        if (!noProjectors && ProjectorManager is null)
        {
            ProjectorManager = new EnbTextureProjectorManager();
            ShadowDefinition = new EnbShadowDefinition
            {
                Byte08 = true, Byte09 = false, Additive = false, Intensity = 0.75f, Float10 = 0f, Float14 = 3000f, TextureSize = 0x40,
            };
            foreach (var obj in RenderList) RegisterProjection(obj);
        }
        if (StaticCullingSystem is null)
        {
            StaticCullingSystem = new EnbAABTreeCullSystem();
            foreach (var obj in RenderList) AddStaticCulling(obj);
        }
        if (DynamicCullingSystem is null)
        {
            DynamicCullingSystem = new EnbGridCullSystem();
            foreach (var obj in RenderList) AddDynamicCulling(obj);
        }
    }

    /// <summary>vt+8 00495F60.</summary>
    public int GetClassId() => 0x10002;

    /// <summary>vt+0xC Add 0075F180: the base add 00495070; the name (vt+0x10) lower-cased (00A27F25): starting with
    /// \"plt\" -&gt; +0xA8, with \"clouds\" -&gt; +0xC0; else Class_ID 0x23 (the land): +0xD8 = it (referenced, the old one
    /// released) and then +0xDC; Class_ID 0 / 0x19 -&gt; +0xDC; Class_ID 0x10001 whose current state (+0xB4) has a model (vt+0x20)
    /// of Class_ID 0 / 0x19 -&gt; +0xDC; anything else nothing more. A list insert (009D1040, unique) that links it anew
    /// counts it (+4).</summary>
    public override void AddRenderObject(EnbRenderObjClass obj)
    {
        BaseAdd(obj);
        string name = obj.GetName() ?? "";
        EnbMultiListClass<EnbRenderObjClass>? list = null;
        if (StartsLowered(name, PlanetPrefix)) list = PlanetList;
        else if (StartsLowered(name, CloudsPrefix)) list = CloudList;
        else
        {
            int id = obj.GetClassId();
            if (id == 0x23)
            {
                obj.AddRef();
                Land?.ReleaseRef();
                Land = obj;
                list = MeshList;
            }
            else if (id == 0 || id == 0x19) list = MeshList;
            else if (id == 0x10001)
            {
                var model = (obj as EnbRslRenderObjClass)?.CurrentState?.GetRenderObj();
                if (model is not null && (model.GetClassId() == 0 || model.GetClassId() == 0x19)) list = MeshList;
            }
        }
        if (list is not null && list.AddHead(obj)) obj.AddRef();
    }

    /// <summary>vt+0x10 Remove 0075F440: the base remove 00495160; out of +0xA8, +0xC0 and +0xDC (009D13A0), released for
    /// each list it was on; Class_ID 0x23: the \"Land_Peek() == (LandClass *)obj\" assert (enbscene line 0x6A), +0xD8 released
    /// and cleared.</summary>
    public override void RemoveRenderObject(EnbRenderObjClass obj)
    {
        BaseRemove(obj);
        if (PlanetList.Remove(obj)) obj.ReleaseRef();
        if (CloudList.Remove(obj)) obj.ReleaseRef();
        if (MeshList.Remove(obj)) obj.ReleaseRef();
        if (obj.GetClassId() == 0x23)
        {
            if (!ReferenceEquals(Land, obj)) EnbRetailReport.ReportAssertionFailure(0x00B9B0E0, 0x00B9B108, 0x6A);
            Land?.ReleaseRef();
            Land = null;
        }
    }

    /// <summary>vt+0x60 0075F560: the three lists (+0xA8, +0xC0, +0xDC) popped (009D1430) with a release each; then
    /// 00495230; +0xD8 released and cleared.</summary>
    public override void RemoveAllRenderObjects()
    {
        PopAll(PlanetList);
        PopAll(CloudList);
        PopAll(MeshList);
        RemoveAllBase();
        Land?.ReleaseRef();
        Land = null;
    }

    /// <summary>vt+0x68 0075F8B0(camera): only with a projector manager (+0x98): 00495990; with a land (+0xD8): its
    /// projector vector emptied (004788B0), the camera validated (vt+0x4C) and its transform (+0x1C..+0x48) copied; then
    /// every projector of the manager's +0x5C list, then of its +0x44 list (head first; node +0xC - 0xF4 is the
    /// TexProject): Pre_Render (vt+0x18) with that transform, a counted temporary (007602F0) pushed onto the land
    /// (004786A0) and released.</summary>
    public void PreRenderProjectors(EnbCameraClass camera)
    {
        if (ProjectorManager is null) return;
        ApplyProjectorsPrePass(camera);
        if (Land is null) return;
        var land = (EnbLandClass)Land;
        land.ClearProjectors();
        camera.ValidateTransform();
        var transform = camera.Transform;
        foreach (var projector in ProjectorManager.DynamicProjectors)
            PushProjector(land, projector, transform);
        foreach (var projector in ProjectorManager.StaticProjectors)
            PushProjector(land, projector, transform);
    }

    private static void PushProjector(EnbLandClass land, EnbTexProjectClass projector, in EnbMatrix3D transform)
    {
        projector.PreRender(transform);
        projector.AddRef();
        land.AddProjector(projector);
        projector.ReleaseRef();
    }

    /// <summary>00495990(camera) (with a manager): the dynamic system (when made) reset (008C8F10), the camera's
    /// projection updated, its frustum (+0xC8) collected (vt+4) and each collected cullable's projection target (+0x2C)
    /// put on a list (009D1040, counted when linked anew); the same for the static system; then Apply_Projectors 00492C70
    /// (camera, the dynamic list, the static list, +0xA0, +0xA4); both lists emptied with a release each. The two lists are on
    /// retail's stack and the pool nodes point at their sentinels: a frame slot per nesting depth, constructed at entry.</summary>
    public void ApplyProjectorsPrePass(EnbCameraClass camera)
    {
        if (ProjectorManager is null) return;
        int depth = s_prePassDepth++;
        try
        {
            if (depth == s_prePassFrames.Length) Array.Resize(ref s_prePassFrames, depth + 1);
            ref var frame = ref s_prePassFrames[depth];
            ApplyProjectorsPrePass(camera, frame.Dynamic ??= new(), frame.Static ??= new());
        }
        finally { s_prePassDepth = depth; }
    }

    private struct PrePassFrame { public EnbMultiListClass<EnbProjectionTarget>? Dynamic, Static; }
    private static PrePassFrame[] s_prePassFrames = new PrePassFrame[1];
    private static int s_prePassDepth;

    private void ApplyProjectorsPrePass(EnbCameraClass camera, EnbMultiListClass<EnbProjectionTarget> dynamicTargets,
        EnbMultiListClass<EnbProjectionTarget> staticTargets)
    {
        dynamicTargets.ResetAsConstructed();
        if (DynamicCullingSystem is { } dynamicSystem)
        {
            dynamicSystem.ResetCollection();
            camera.UpdateProjection();
            dynamicSystem.CollectObjects(camera.Frustum);
            Collect(dynamicSystem, dynamicTargets);
        }
        staticTargets.ResetAsConstructed();
        if (StaticCullingSystem is { } staticSystem)
        {
            staticSystem.ResetCollection();
            camera.UpdateProjection();
            staticSystem.CollectObjects(camera.Frustum);
            Collect(staticSystem, staticTargets);
        }
        ProjectorManager!.ApplyProjectors(camera, dynamicTargets, staticTargets, StaticCullingSystem, DynamicCullingSystem);
        while (staticTargets.PopFirst() is { } s) s.ReleaseRef();
        while (dynamicTargets.PopFirst() is { } d) d.ReleaseRef();
    }

    private static void Collect(EnbCullSystemClass system, EnbMultiListClass<EnbProjectionTarget> targets)
    {
        for (var c = system.GetFirstCollectedObject(); c is not null; c = EnbCullSystemClass.GetNextCollectedObject(c))
        {
            var target = (c as EnbRenderObjCullable)?.ProjectionTarget;
            if (target is not null && targets.AddHead(target)) target.AddRef();
        }
    }

    /// <summary>00495070 (the base add): 00495430; SimpleScene's add 00965D80; then a Class_ID-0x10001 object with byte +0x8C
    /// bit 0x08 while +0xA0 or +0xA4 exists: its cullable +0xD0 (00462690 when null; the assert at shared/projs line 0x56),
    /// bit 0x10 -&gt; +0xA0 vt+0x2C(cullable, -1), else +0xA4 vt+0x28(cullable), each only when that system exists.</summary>
    private void BaseAdd(EnbRenderObjClass obj)
    {
        RegisterProjection(obj);
        base.AddRenderObject(obj);
        if (obj.GetClassId() != 0x10001 || (StaticCullingSystem is null && DynamicCullingSystem is null)) return;
        var rsl = (EnbRslRenderObjClass)obj;
        if ((rsl.SceneFlags & 8) == 0) return;
        var cull = CullableOf(rsl, 0x56);
        if ((rsl.SceneFlags & 0x10) == 0x10)
        {
            StaticCullingSystem?.AddObject(cull, -1);
            return;
        }
        DynamicCullingSystem?.AddObject(cull);
    }

    /// <summary>00495160 (the base remove): SimpleScene's remove 00965DC0; a Class_ID-0x10001 object while +0xA0 or +0xA4
    /// exists: with a cullable, bit 0x10 -&gt; +0xA0 vt+0x30 (remove), else +0xA4 vt+0x2C (remove); then with a shadow source
    /// (+0xC8) whose TexProject (+0x14) exists: bit 0x10 -&gt; Remove_Static_Projector 00492780 on the source's manager, else
    /// Remove_Dynamic_Projector 00492900.</summary>
    private void BaseRemove(EnbRenderObjClass obj)
    {
        base.RemoveRenderObject(obj);
        if (obj.GetClassId() != 0x10001 || (StaticCullingSystem is null && DynamicCullingSystem is null)) return;
        var rsl = (EnbRslRenderObjClass)obj;
        if (rsl.CullObject is { } cull)
        {
            if ((rsl.SceneFlags & 0x10) == 0x10) StaticCullingSystem?.RemoveObject(cull);
            else DynamicCullingSystem?.RemoveObject(cull);
        }
        if (rsl.ShadowSource is { TexProject: { } project } source)
        {
            if ((rsl.SceneFlags & 0x10) != 0) source.Manager!.RemoveStaticProjector(project);
            else source.Manager!.RemoveDynamicProjector(project);
        }
    }

    /// <summary>00495430 (with a manager, Class_ID 0x10001): bit 0x20: the shadow source +0xC8 made when null (00462470(obj,
    /// +0x9C, +0x98); the \"shadowSource\" assert at line 0xDA) and its TexProject (+0x14), when there, added to the
    /// manager: bit 0x10 clear -&gt; Add_Dynamic_Projector 00492840, set -&gt; Add_Static_Projector 004926C0; bit 0x40 with no
    /// projection target (+0xCC): 00462690, 00462530(obj, manager) (the \"projectionTarget\" assert at line 0xF1).</summary>
    private void RegisterProjection(EnbRenderObjClass obj)
    {
        if (ProjectorManager is null || obj.GetClassId() != 0x10001) return;
        var rsl = (EnbRslRenderObjClass)obj;
        if ((rsl.SceneFlags & 0x20) != 0)
        {
            if (rsl.ShadowSource is null) rsl.CreateShadowSource(ShadowDefinition, ProjectorManager);
            var source = rsl.ShadowSource;
            if (source is null) EnbRetailReport.ReportAssertionFailure(0x00B72474, 0x00B72420, 0xDA);
            if (source!.TexProject is { } project)
            {
                if ((rsl.SceneFlags & 0x10) == 0) ProjectorManager.AddDynamicProjector(project);
                else ProjectorManager.AddStaticProjector(project);
            }
        }
        if ((rsl.SceneFlags & 0x40) != 0 && rsl.ProjectionTarget is null)
        {
            rsl.CreateCullObject();
            rsl.CreateProjectionTarget(ProjectorManager);
            if (rsl.ProjectionTarget is null) EnbRetailReport.ReportAssertionFailure(0x00B72460, 0x00B72420, 0xF1);
        }
    }

    /// <summary>004957A0: the \"StaticCullingSystem\" assert (line 0x127); a Class_ID-0x10001 object with bits 0x08 and
    /// 0x10: its cullable (00462690 when null; assert line 0x131) to +0xA0 vt+0x2C(cullable, -1).</summary>
    private void AddStaticCulling(EnbRenderObjClass obj)
    {
        var system = StaticCullingSystem;
        if (system is null) EnbRetailReport.ReportAssertionFailure(0x00B72484, 0x00B72420, 0x127);
        if (obj.GetClassId() != 0x10001) return;
        var rsl = (EnbRslRenderObjClass)obj;
        if ((rsl.SceneFlags & 8) == 0 || (rsl.SceneFlags & 0x10) != 0x10) return;
        system!.AddObject(CullableOf(rsl, 0x131), -1);
    }

    /// <summary>00495870: the \"DynamicCullingSystem\" assert (line 0x13A); a Class_ID-0x10001 object with bit 0x08 and
    /// without 0x10: its cullable (assert line 0x144) to +0xA4 vt+0x28(cullable).</summary>
    private void AddDynamicCulling(EnbRenderObjClass obj)
    {
        var system = DynamicCullingSystem;
        if (system is null) EnbRetailReport.ReportAssertionFailure(0x00B7249C, 0x00B72420, 0x13A);
        if (obj.GetClassId() != 0x10001) return;
        var rsl = (EnbRslRenderObjClass)obj;
        if ((rsl.SceneFlags & 8) == 0 || (rsl.SceneFlags & 0x10) != 0) return;
        system!.AddObject(CullableOf(rsl, 0x144));
    }

    private static EnbRenderObjCullable CullableOf(EnbRslRenderObjClass rsl, int line)
    {
        if (rsl.CullObject is null) rsl.CreateCullObject();
        if (rsl.CullObject is null) EnbRetailReport.ReportAssertionFailure(0x00B72418, 0x00B72420, line);
        return rsl.CullObject!;
    }

    /// <summary>00495230 (the base release-all): while the render list (+0x38) pops an object (009D1430): Remove
    /// (vt+0x10) and a release.</summary>
    private void RemoveAllBase()
    {
        while (RenderList.PopFirst() is { } obj)
        {
            RemoveRenderObject(obj);
            obj.ReleaseRef();
        }
    }

    /// <summary>0075F700(colour) (thiscall, RET 4): per node of the cloud list (+0xC4 sentinel, from +0xC8), its object
    /// (node +0xC - 0x10, or null) through 0075F750(obj, colour).</summary>
    public void SetCloudColors(System.Numerics.Vector3 colour)
    {
        foreach (var obj in CloudList) SetEmitterColors(obj, colour);
    }

    /// <summary>0075F750(obj, colour) (cdecl): Class_ID (vt+0xC) 0xF, a particle emitter: its buffer +0xF8's colour
    /// keys (00962AC0) with values[0..n - 1) set to the colour (unsigned n - 1; n = 0 runs past the null values, here
    /// a NullReferenceException) and values[n - 1] zeroed, put back (0095EF40) when +0xF8 is set (read again), the
    /// copies freed. Any other Class_ID: per sub-object (vt+0x60 count read once, vt+0x64 each) 0075F750 again, then
    /// the reference vt+0x64 added released when the sub-object is not null (asm 0075F806..0075F849).</summary>
    public static void SetEmitterColors(EnbRenderObjClass obj, System.Numerics.Vector3 colour)
    {
        if (obj.GetClassId() == 0xF)
        {
            var emitter = (EnbParticleEmitterClass)obj;
            var keys = emitter.Buffer!.GetColorKeyFrames();
            uint n = keys.NumKeyFrames;
            for (uint i = 0; i < n - 1; i++) keys.Values![i] = colour;
            keys.Values![n - 1] = System.Numerics.Vector3.Zero;
            emitter.Buffer?.SetColorKeyFrames(keys);
            return;
        }
        int count = obj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = obj.GetSubObject(i);
            SetEmitterColors(sub!, colour);
            sub?.ReleaseRef();
        }
    }

    private static void PopAll(EnbMultiListClass<EnbRenderObjClass> list)
    {
        while (list.PopFirst() is { } obj) obj.ReleaseRef();
    }

    /// <summary>vt+4 0075EE70 over 0075EED0, in its order: the three lists popped with a release each (and destroyed,
    /// 007601F0's body); +0xD8 released and cleared; then the base 00494F50: the render list popped with the base remove
    /// (00495160, the vtable already the base's) and a release each; the manager deleted (00491F50) and the definition
    /// released, the static system deleted (008D91B0) and the dynamic one (008D70A0); then SimpleScene's 00965BF0.</summary>
    protected override void Destruct()
    {
        PopAll(PlanetList);
        PopAll(CloudList);
        PopAll(MeshList);
        Land?.ReleaseRef();
        Land = null;
        while (RenderList.PopFirst() is { } obj)
        {
            BaseRemove(obj);
            obj.ReleaseRef();
        }
        if (ProjectorManager is not null)
        {
            ProjectorManager.Destroy();
            ProjectorManager = null;
            ShadowDefinition!.ReleaseRef();
            ShadowDefinition = null;
        }
        StaticCullingSystem?.Destroy();
        StaticCullingSystem = null;
        DynamicCullingSystem?.Destroy();
        DynamicCullingSystem = null;
        base.Destruct();
    }

    private static readonly float HalfSize = 0.5f; // 00AE7930

    /// <summary>0075FB00(box, endBox, move, result, exclude, castAll) (thiscall, RET 0x18, thunk 00419236): the swept box
    /// test over the mesh list. For i, j, l each -1 then +1 (FILD): k = box extent * (i, j, l), the box corner (((k.z*M13 +
    /// M12*k.y) + M11*k.x) + c.x, ((k.z*M23 + k.y*M22) + M21*k.x) + c.y, ((M32*k.y + k.z*M33) + k.x*M31) + c.z), then the end
    /// box's (((k.x*M11 + M12*k.y) + M13*k.z) + c.x, ((k.x*M21 + k.z*M23) + k.y*M22) + c.y, ((k.x*M31 + k.z*M33) + M32*k.y) +
    /// c.z), 16 corners on the stack. Their min (a corner below it, ordered) and max (a corner above it or unordered: TEST
    /// AH,0x01) from the first; the AABox centre (max + min) * 0.5f, extent (max - min) * 0.5f (00AE7930), copied by 007601B0
    /// into an AABoxIntersectionTest of type 0x10; the OBBoxCollisionTest 0092DF40(box, move, result, 0x10). The list +0xDC
    /// (sentinel +0xE0, from its +0xE4 next; the object is node +0xC minus 0x10). castAll: (the object is not exclude and
    /// Intersect_AABox vt+0xDC) or Class_ID (vt+0xC) 0x23 -> Cast_OBBox vt+0xD8. Else, not exclude and vt+0xDC:
    /// Validate_Transform (vt+0x4C); d = end centre - the translation (+0x28 / +0x38 / +0x48); local ((d.z*M31 + d.y*M21) +
    /// d.x*M11, (d.x*M12 + d.z*M32) + d.y*M22, (d.x*M13 + d.z*M33) + d.y*M23); r = FSQRT((e.x*e.x + e.y*e.y) + e.z*e.z) of
    /// the end extent; the object box (vt+0xFC) extent + r; each |local - centre| (AND 0x7FFFFFFF) above that extent (TEST
    /// AH,0x41: not when equal or unordered) skips, else vt+0xD8; when exclude or vt+0xDC false: Class_ID 0x23 -> vt+0xD8.
    /// The test's result is copied back into result (retail's test points at it). The object box is one stack slot of the
    /// call: a vt+0xFC that writes nothing (the base) leaves what an earlier object of this call wrote there, 0 before
    /// any.</summary>
    public void CollideSweptOBBox(in EnbOBBoxClass box, in EnbOBBoxClass endBox, System.Numerics.Vector3 move,
        ref EnbCastResultStruct result, EnbRenderObjClass? exclude, bool castAll)
    {
        System.Span<System.Numerics.Vector3> corners = stackalloc System.Numerics.Vector3[16];
        int n = 0;
        for (int i = -1; i < 2; i += 2)
        {
            for (int j = -1; j < 2; j += 2)
            {
                for (int l = -1; l < 2; l += 2)
                {
                    float kx = box.Extent.X * i;
                    float ky = box.Extent.Y * j;
                    float kz = box.Extent.Z * l;
                    float x = kz * box.M13 + box.M12 * ky; x = x + box.M11 * kx; x = x + box.Center.X;
                    float y = kz * box.M23 + ky * box.M22; y = y + box.M21 * kx; y = y + box.Center.Y;
                    float z = box.M32 * ky + kz * box.M33; z = z + kx * box.M31; z = z + box.Center.Z;
                    corners[n++] = new System.Numerics.Vector3(x, y, z);
                    kx = endBox.Extent.X * i;
                    ky = endBox.Extent.Y * j;
                    kz = endBox.Extent.Z * l;
                    x = kx * endBox.M11 + endBox.M12 * ky; x = x + endBox.M13 * kz; x = x + endBox.Center.X;
                    y = kx * endBox.M21 + kz * endBox.M23; y = y + ky * endBox.M22; y = y + endBox.Center.Y;
                    z = kx * endBox.M31 + kz * endBox.M33; z = z + endBox.M32 * ky; z = z + endBox.Center.Z;
                    corners[n++] = new System.Numerics.Vector3(x, y, z);
                }
            }
        }
        var min = corners[0];
        var max = corners[0];
        for (int k = 1; k < 16; k++)
        {
            var p = corners[k];
            if (p.X < min.X) min.X = p.X;
            if (p.Y < min.Y) min.Y = p.Y;
            if (p.Z < min.Z) min.Z = p.Z;
            if (!(max.X >= p.X)) max.X = p.X;
            if (!(max.Y >= p.Y)) max.Y = p.Y;
            if (!(max.Z >= p.Z)) max.Z = p.Z;
        }
        var aabox = new EnbAABoxClass();
        aabox.Center.Y = (max.Y + min.Y) * HalfSize;
        aabox.Center.Z = (max.Z + min.Z) * HalfSize;
        aabox.Center.X = (max.X + min.X) * HalfSize;
        aabox.Extent.X = (max.X - min.X) * HalfSize;
        aabox.Extent.Y = (max.Y - min.Y) * HalfSize;
        aabox.Extent.Z = (max.Z - min.Z) * HalfSize;
        var boxTest = new EnbAABoxIntersectionTest { CollisionType = 0x10, Box = aabox };
        var test = new EnbOBBoxCollisionTest(box, move, result, 0x10);
        var walk = MeshList.StartWalk();
        var ob = default(EnbAABoxClass); // the object box stack slot: kept across the objects of this call, 0 before any
        if (castAll)
        {
            while (walk.MoveNext())
            {
                var obj = walk.Current;
                if ((obj != exclude && obj.IntersectAABox(in boxTest)) || obj.GetClassId() == 0x23)
                    obj.CastOBBox(ref test);
            }
        }
        else
        {
            while (walk.MoveNext())
            {
                var obj = walk.Current;
                if (obj != exclude && obj.IntersectAABox(in boxTest))
                {
                    obj.ValidateTransform();
                    var m = obj.Transform;
                    var c = endBox.Center;
                    float dx = c.X - m.M14;
                    float dy = c.Y - m.M24;
                    float dz = c.Z - m.M34;
                    float lx = dz * m.M31 + dy * m.M21; lx = lx + dx * m.M11;
                    float ly = dx * m.M12 + dz * m.M32; ly = ly + dy * m.M22;
                    float lz = dx * m.M13 + dz * m.M33; lz = lz + dy * m.M23;
                    var e = endBox.Extent;
                    float r2 = e.X * e.X + e.Y * e.Y; r2 = r2 + e.Z * e.Z;
                    float r = System.MathF.Sqrt(r2);
                    obj.GetObjectBox(ref ob);
                    float ex = ob.Extent.X + r;
                    float ey = ob.Extent.Y + r;
                    float ez = ob.Extent.Z + r;
                    if (System.MathF.Abs(lx - ob.Center.X) > ex) continue;
                    if (System.MathF.Abs(ly - ob.Center.Y) > ey) continue;
                    if (System.MathF.Abs(lz - ob.Center.Z) > ez) continue;
                    obj.CastOBBox(ref test);
                }
                else if (obj.GetClassId() == 0x23)
                {
                    obj.CastOBBox(ref test);
                }
            }
        }
        result = test.Result;
    }

    // Whether the name begins with the prefix after 00A27F25 (_strlwr in the C locale: A..Z to a..z, every other byte kept), which retail does in a copy on its stack.
    private static bool StartsLowered(string name, string prefix)
    {
        if (name.Length < prefix.Length) return false;
        for (int i = 0; i < prefix.Length; i++)
            if ((name[i] is >= 'A' and <= 'Z' ? (char)(name[i] + 32) : name[i]) != prefix[i]) return false;
        return true;
    }
}
