using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The texture projector manager (0x74, vtable 00AEA74C; constructor 00491DD0, scalar deleting destructor
/// 00491F50 over 00492020): byte +0x04 the static projectors on, byte +0x05 the dynamic ones on, +0x14 0.75, +0x18 the
/// shadow blob texture, +0x1C / +0x20 / +0x24 counted objects, +0x28 a render info, byte +0x2C, +0x30 its own AABTree
/// system (0x28, vtable 00AEA70C over 008D9000) for the static projectors, +0x34 its own grid system (0x68, vtable
/// 00AEA6D0 over 008D6FA0) for the dynamic ones, +0x38 / +0x3C, +0x40 1.0, +0x44 the static projector list and +0x5C the
/// dynamic one (each vtable 00AE8104).</summary>
public sealed class EnbTextureProjectorManager
{
    /// <summary>byte +0x04.</summary>
    public bool StaticProjectorsEnabled;
    /// <summary>byte +0x05.</summary>
    public bool DynamicProjectorsEnabled;
    /// <summary>+0x14.</summary>
    public float Float14;
    /// <summary>+0x18.</summary>
    public EnbTextureClass? ShadowBlobTexture;
    /// <summary>+0x1C: the static shadow texture cache 00493620 / 00493340 make on the first need (0 from the constructor;
    /// counted, released by 00492020).</summary>
    public EnbStaticShadowTexMgr? Object1C;
    /// <summary>+0x20: the shadow camera 00492290 makes on the first need.</summary>
    public EnbCameraClass? Object20;
    /// <summary>+0x24: the shadow material 00492380 makes on the first need.</summary>
    public EnbVertexMaterialClass? Object24;

    /// <summary>00492290 (fastcall): without +0x20 a new 900-byte camera (CameraCtor) stored there,
    /// CameraSetClipPlanes(0.2f (0x3E4CCCCD), 500.0f (0x43FA0000)), CameraSetFieldOfView(pi/2, pi/2) (1.5707964f), the
    /// viewport +0x90 / +0x94 = 0 and +0x98 / +0x9C = 1.0f, +0xC4 = 0. Then +0x20 referenced (+4) and returned.</summary>
    public EnbCameraClass GetShadowCamera()
    {
        if (Object20 is null)
        {
            var camera = new EnbCameraClass();
            Object20 = camera;
            camera.SetClipPlanes(BitConverter.UInt32BitsToSingle(0x3E4CCCCDu), BitConverter.UInt32BitsToSingle(0x43FA0000u));
            Object20.SetFieldOfView(1.5707964f, 1.5707964f);
            Object20.ViewportMin = new Vector2(0f, 0f);
            Object20.ViewportMax = new Vector2(1f, 1f);
            Object20.ProjectionValid = false;
        }
        Object20.AddRef();
        return Object20;
    }

    /// <summary>00492380 (fastcall, setters): without +0x24 a new 0x70 vertex material (0092E8D0) stored there,
    /// ambient 0 (0092EDF0), diffuse 0 (0092EE80), specular 0 (0092EF10), emissive 0 (0092EFA0), opacity 1.0f
    /// (0092F010), shininess 0 (0092EFE0). Then +0x24 referenced (+4) and returned.</summary>
    public EnbVertexMaterialClass GetShadowMaterial()
    {
        if (Object24 is null)
        {
            var material = new EnbVertexMaterialClass();
            Object24 = material;
            material.SetAmbient(Vector3.Zero);
            Object24.SetDiffuse(Vector3.Zero);
            Object24.SetSpecular(Vector3.Zero);
            Object24.SetEmissive(Vector3.Zero);
            Object24.SetOpacity(1f);
            Object24.SetShininess(0f);
        }
        Object24.AddRef();
        return Object24;
    }
    /// <summary>+0x28 (0 from the constructor; a render info 00492020 destroys through 00931100): the value, held in the
    /// manager as retail holds it on the heap, and whether the pointer is set.</summary>
    public EnbRenderInfoClass RenderInfo28;
    /// <summary>+0x28 not 0.</summary>
    public bool HasRenderInfo28;
    /// <summary>byte +0x2C.</summary>
    public bool Byte2C;
    /// <summary>+0x30.</summary>
    public EnbAABTreeCullSystem? StaticSystem;
    /// <summary>+0x34.</summary>
    public EnbGridCullSystem? DynamicSystem;
    /// <summary>+0x38 / +0x3C.</summary>
    public uint Word38, Word3C;
    /// <summary>00493D00(v) (thiscall, RET 4): the three dwords of v into +0x38, +0x3C and +0x40.</summary>
    public void SetLightDirection(System.Numerics.Vector3 v)
    {
        Word38 = BitConverter.SingleToUInt32Bits(v.X);
        Word3C = BitConverter.SingleToUInt32Bits(v.Y);
        Float40 = v.Z;
    }
    /// <summary>+0x40.</summary>
    public float Float40;
    /// <summary>+0x44 (sentinel +0x48).</summary>
    public readonly EnbMultiListClass<EnbTexProjectClass> StaticProjectors = new();
    /// <summary>+0x5C (sentinel +0x60).</summary>
    public readonly EnbMultiListClass<EnbTexProjectClass> DynamicProjectors = new();

    /// <summary>00491DD0, in its order: +0x14 = 0.75; +0x18..+0x28 = 0; +0x2C = 0; +0x30..+0x3C = 0; +0x40 = 1.0; the two
    /// lists empty; +0x30 = a new AABTree system (008D9000; its typed slots 004944E0 / 00494520 pass the TexProject's
    /// cullable +0xCC to 008D9360 / 008D9430), +0x34 = a new grid system (008D6FA0; 00494560 / 004945A0 to 008D8820 /
    /// 008D8950).</summary>
    public EnbTextureProjectorManager()
    {
        Float14 = 0.75f;
        ShadowBlobTexture = null;
        Object1C = null;
        Object20 = null;
        Object24 = null;
        RenderInfo28 = default;
        HasRenderInfo28 = false;
        Byte2C = false;
        Word38 = 0;
        Word3C = 0;
        Float40 = 1f;
        StaticSystem = new EnbAABTreeCullSystem();
        DynamicSystem = new EnbGridCullSystem();
    }

    /// <summary>The block 00493D80 and 004941A0 both inline: with +0x18 empty, Get_Texture("shadow.tga", 0, 0, 1) (vt+0x30)
    /// is stored, its +0x64 / +0x68 = 1 (the "ShadowBlobTexture != NULL" assert at line 0x13B after, reported); +0x18 returned
    /// (not referenced here: the callers add).</summary>
    public EnbTextureClass GetShadowBlobTexture()
    {
        if (ShadowBlobTexture is null)
        {
            var texture = EnbTexProjectClass.GetTexture("shadow.tga");
            ShadowBlobTexture = texture!;
            texture!.AddressU = 1; // +0x64 is written before the assert: a null texture faults here, as retail
            texture.AddressV = 1;
            if (ShadowBlobTexture is null) EnbRetailReport.ReportAssertionFailure(0x00B7221C, 0x00B721EC, 0x13B);
        }
        return ShadowBlobTexture!;
    }

    /// <summary>The block 00493620 and 00493340 both inline: with +0x1C empty, a new 0x20 StaticShadowTexMgr (+4 = 1,
    /// the vector 004949D0(0, null) with its step 10, vtable 00AEA68C) stored there (the "StaticShadowTexMgr != NULL"
    /// assert at line 0x233 after); then +0x1C referenced (+4) and returned (the "texmgr != NULL" assert, line 0x28E in
    /// 00493620).</summary>
    public EnbStaticShadowTexMgr GetStaticShadowTexMgr()
    {
        if (Object1C is null) Object1C = new EnbStaticShadowTexMgr();
        Object1C.AddRef();
        return Object1C;
    }

    /// <summary>C0113C: the ShaderClass preset 0093B2F0 sets (0x8441B).</summary>
    private static uint ShadowShaderBase => EnbRenderStateEffectPass.ShaderPresets[0];

    /// <summary>00493620(source, light direction) (thiscall, RET 8), the static shadow of one shadow source; its caller is 00493340 (thunk 0040CFFE), which passes the
    /// copy of +0x38..+0x40. Without the source's definition (+0x18) nothing. Else, in its order: the type id = source vt+0x10 (0045DC60); the orientation (0, 0, 0, 1),
    /// or with the definition's byte +9 clear the source's transform (vt+0xC 0045DBE0) through ExtractOrientationQuaternionFromTransform 008D2710; a new 0x13C
    /// TexProject (0093CEE0); 0093D120(0x80); 0093D2E0, or 0093D4D0 with byte +0xA; 0093D1B0(+0xC, true); 0093DB90(source vt+8, direction, +0x10, +0x14);
    /// 0093D230(true); 0093D280(true). The cache (<see cref="GetStaticShadowTexMgr"/>): the first slot below the count with the type id and a dot above 00BE34D4 (<see
    /// cref="EnbStaticShadowTexMgr.Matches"/>) with a texture -&gt; 0093D670 on it, done; a matching slot without one ends the walk. Otherwise the render target
    /// 00498120(0x80, 0x80) (thunk 00415BC7): none -&gt; the shadow blob (loaded on the first need, line 0x13B) referenced, 0093D670 on it and released; one -&gt; its
    /// +0x5C = 2 and 0093E020(target, null) (retail never releases the creation reference; it is released at the end here). The shadow camera 00492290 (the "shadow_cam
    /// != NULL" assert, line 0x2A4); a 0x130 special render info 009310B0(camera, 1) on the heap that nothing reads or frees (here a value no one reads); the shader
    /// (C0113C &amp; 0xFFFFC7F7) | 0x407; the shadow material 00492380 as the cached material; 0093DF00(source vt+8, the render info +0x28: a null info returns false
    /// with nothing done); t = 0093D6B0; 004919B0(type id, orientation) not null reports the "Peek_Shadow_Texture(...) == NULL" assert (line 0x8A) and goes on; a stack
    /// slot {type id, orientation, t referenced} added by 00494B40 and destroyed (00491830); the material released, then the camera. Then the source's old TexProject
    /// (+0x14) released at its +0xD0, the new one referenced and stored and its construction reference released; the cache released.</summary>
    public void RenderStaticShadow(EnbShadowSource source, in Vector3 lightDirection)
    {
        var definition = source.Definition;
        if (definition is null) return;
        var typeId = source.GetTypeId();
        var orientation = new Quaternion(0f, 0f, 0f, 1f);
        if (!definition.Byte09) orientation = EnbParticleEmitterClass.ExtractOrientation(source.GetTransform());
        var project = new EnbTexProjectClass();
        project.SetTextureSize(0x80);
        if (!definition.Additive) project.ConfigureMultiplicative();
        else project.ConfigureAdditive();
        project.SetIntensity(definition.Intensity, true);
        float znear = definition.Float10, zfar = definition.Float14;
        project.ComputeOrthoProjection(source.GetRenderObject(), lightDirection, znear, zfar);
        project.SetPerspective(true);
        project.SetGradient(true);
        var texmgr = GetStaticShadowTexMgr();
        var shadows = texmgr.Shadows;
        bool cached = false;
        for (int i = 0; i < shadows.ActiveCount; i++)
        {
            if (!EnbStaticShadowTexMgr.Matches(shadows.Data![i], typeId, orientation)) continue;
            var hit = shadows.Data[i].Texture;
            if (hit is not null)
            {
                project.SetTexture(hit);
                cached = true;
            }
            break;
        }
        if (!cached) RenderStaticShadowTexture(source, project, texmgr, typeId, orientation);
        source.TexProject?.ReleaseRef();
        project.AddRef();
        source.TexProject = project;
        project.ReleaseRef();
        texmgr.ReleaseRef();
    }

    // The frame slot of 00493340's stack multi-list (vtable 00AEA750 over 00AEA78C, sentinel inline at its +4): the pool
    // nodes the call links (009D1040) point at its sentinel, so it is one static list for this function, reset at entry as
    // 00494E10 constructs it and given up at exit as 009D0FE0 runs (the unwind runs it too).
    private static EnbMultiListClass<EnbShadowSource>?[] s_rebuildFrameLists = new EnbMultiListClass<EnbShadowSource>?[1];
    private static int s_rebuildDepth;

    /// <summary>Whether a 00493340 call is running (a frame slot is live).</summary>
    public static bool RebuildStaticShadowsFrameLive => s_rebuildDepth != 0;

    /// <summary>The nesting depth of 00493340 calls (0 outside any).</summary>
    public static int RebuildStaticShadowsDepth => s_rebuildDepth;

    /// <summary>00493340(sources) (thiscall, RET 4; thunk 0040CFFE, which no call, jump or absolute operand
    /// of client.exe names it), in its order: the local list built (00494E10, vtable 00AEA750); every node of the argument
    /// list (walked from its sentinel's +4) whose object is a shadow source (node +0xC minus 8, not null) with a definition
    /// (+0x18) whose byte +8 is set: the source's TexProject (+0x14) released at its +0xD0 and cleared, then
    /// 009D1040(source, once) on the local list and, when linked, the source referenced (+4). The cache +0x1C made on the
    /// first need (line 0x233 assert) and referenced (the "texmgr != NULL" assert, line 0x250), its vector's capacity
    /// (+0x10) read, vt+0xC (Clear), vt+8(that capacity, 0) (Resize), the cache released. Then every node of the local list
    /// from its sentinel's +4: the source (node +0xC minus 8, null for a null object), the "set_vector != NULL" assert on a
    /// stack address (line 0x2BF, never taken), a stack copy of +0x38 / +0x40 / +0x3C, 00493620(source, the copy). Then
    /// while the list is not empty: 009D1430 pops a source, which is released (+4; deleted at 0); last 009D0FE0. The local
    /// list is a frame slot per nesting depth (the brief's frame-slot rule): a nested call takes the next slot, made the
    /// first time that depth is reached, as retail's stack gives it its own frame.</summary>
    public void RebuildStaticShadows(EnbMultiListClass<EnbShadowSource> sources)
    {
        int depth = s_rebuildDepth;
        if (depth == s_rebuildFrameLists.Length) Array.Resize(ref s_rebuildFrameLists, depth + 1);
        var list = s_rebuildFrameLists[depth] ??= new EnbMultiListClass<EnbShadowSource>();
        list.ResetAsConstructed();
        s_rebuildDepth = depth + 1;
        try
        {
            foreach (var source in sources)
            {
                if (source is null) continue;
                var definition = source.Definition;
                if (definition is null || !definition.Byte08) continue;
                source.TexProject?.ReleaseRef();
                source.TexProject = null;
                if (list.AddHead(source, true)) source.AddRef();
            }
            var texmgr = GetStaticShadowTexMgr();
            var shadows = texmgr.Shadows;
            int capacity = shadows.Capacity;
            shadows.Clear();
            shadows.Resize(capacity);
            texmgr.ReleaseRef();
            foreach (var source in list)
            {
                var lightDirection = new Vector3(BitConverter.UInt32BitsToSingle(Word38), BitConverter.UInt32BitsToSingle(Word3C), Float40);
                RenderStaticShadow(source, lightDirection);
            }
            while (!list.IsEmpty)
            {
                var source = list.PopFirst();
                source?.ReleaseRef();
            }
        }
        finally
        {
            s_rebuildDepth = depth;
        }
    }

    // The miss path of 00493620 (asm 0049386F..00493ADE).
    private void RenderStaticShadowTexture(EnbShadowSource source, EnbTexProjectClass project, EnbStaticShadowTexMgr texmgr,
        EnbRenderObjClass typeId, Quaternion orientation)
    {
        var target = EnbShadowSource.CreateShadowRenderTarget(0x80, 0x80);
        if (target is null)
        {
            var blob = GetShadowBlobTexture();
            blob.AddRef();
            project.SetTexture(blob);
            blob.ReleaseRef();
        }
        else
        {
            target.MagFilter = 2;
            project.SetRenderTarget(target, null);
        }
        var camera = GetShadowCamera();
        var unread = new EnbSpecialRenderInfoClass(camera, 1);
        _ = unread.RenderType;
        var dx8 = EnbWW3D.MeshRenderer!.Dx8;
        dx8.SetShader((ShadowShaderBase & 0xFFFFC7F7u) | 0x407u);
        var material = GetShadowMaterial();
        dx8.SetCachedMaterial(material);
        var obj = source.GetRenderObject();
        if (HasRenderInfo28) project.RenderToTarget(obj, ref RenderInfo28);
        var texture = project.PeekTexture();
        _ = texmgr.PeekShadowTexture(typeId, orientation); // not null: the line 0x8A assert, reported only
        var slot = new EnbStaticShadowTexEntry { TypeId = typeId, Orientation = orientation, Texture = texture };
        texture?.AddRef();
        texmgr.Shadows.Add(slot);
        slot.Destroy();
        material.ReleaseRef();
        camera.ReleaseRef();
        target?.ReleaseRef();
    }

    /// <summary>00491F50 over 00492020, in its order: 00492AD0 (every dynamic projector (+0x5C, head to tail) removed from
    /// the grid +0x34 (vt+0x2C) and then from the list (009D13A0), its count (+0xD0) down when it was there; then the
    /// static ones (+0x44) from the AABTree +0x30 (vt+0x30) the same); the AABTree deleted (vt+0 00491F80: 008D91B0, freed)
    /// and the grid (00491FB0: 008D70A0, freed); +0x20, +0x24 and +0x1C released and cleared in that order; the render info
    /// +0x28 (00931100, nothing) freed and cleared; the lists +0x5C then +0x44 popped (009D1430) with each projector's
    /// count down. Retail does not release the blob +0x18; it is released here.</summary>
    public void Destroy()
    {
        foreach (var projector in DynamicProjectors) // an unlinked node keeps its next link: the walk goes on
        {
            DynamicSystem!.RemoveObject(projector);
            if (DynamicProjectors.Remove(projector!)) projector.ReleaseRef();
        }
        foreach (var projector in StaticProjectors)
        {
            StaticSystem!.RemoveObject(projector);
            if (StaticProjectors.Remove(projector!)) projector.ReleaseRef();
        }
        StaticSystem?.Destroy();
        DynamicSystem?.Destroy();
        Object20?.ReleaseRef();
        Object20 = null;
        Object24?.ReleaseRef();
        Object24 = null;
        Object1C?.ReleaseRef();
        Object1C = null;
        RenderInfo28 = default;
        HasRenderInfo28 = false;
        while (DynamicProjectors.PopFirst() is { } d) d.ReleaseRef();
        while (StaticProjectors.PopFirst() is { } s) s.ReleaseRef();
        ShadowBlobTexture?.ReleaseRef();
        ShadowBlobTexture = null;
    }

    /// <summary>004926C0 Add_Static_Projector: the "newprojector" assert (line 0x142), the "!StaticProjectorList.Is_In_List"
    /// assert (0x143; 009D0FF0); both reported and on; 009D1040 on +0x44 with the once flag, when linked the count (+0xD0) + 1; then +0x30
    /// vt+0x2C(projector, -1).</summary>
    public void AddStaticProjector(EnbTexProjectClass projector)
    {
        if (projector is null) EnbRetailReport.ReportAssertionFailure(0x00B72284, 0x00B721EC, 0x142);
        if (StaticProjectors.Contains(projector!)) EnbRetailReport.ReportAssertionFailure(0x00B7224C, 0x00B721EC, 0x143);
        if (StaticProjectors.AddHead(projector!)) projector!.AddRef();
        StaticSystem!.AddObject(projector!, -1);
    }

    /// <summary>00492840 Add_Dynamic_Projector: as 004926C0 on +0x5C (asserts at 0x154 / 0x155), then +0x34
    /// vt+0x28(projector).</summary>
    public void AddDynamicProjector(EnbTexProjectClass projector)
    {
        if (projector is null) EnbRetailReport.ReportAssertionFailure(0x00B72284, 0x00B721EC, 0x154);
        if (DynamicProjectors.Contains(projector!)) EnbRetailReport.ReportAssertionFailure(0x00B722EC, 0x00B721EC, 0x155);
        if (DynamicProjectors.AddHead(projector!)) projector!.AddRef();
        DynamicSystem!.AddObject(projector!);
    }

    /// <summary>00492780 Remove_Static_Projector: the "projector" assert (0x14B), "projector-&gt;Get_Culling_System() ==
    /// StaticCullingSystem" (0x14C 00B72294, reported and on: 008C8E60 reads the cullable's link +0x08 and its system +0x04, 0
    /// without a link; a null projector faults in that read, as retail's LEA ESI+0xCC read does); 009D13A0 on +0x44, when unlinked the count (+0xD0) - 1 (at
    /// 0 deleted); then +0x30 vt+0x30(projector).</summary>
    public void RemoveStaticProjector(EnbTexProjectClass projector)
    {
        if (projector is null) EnbRetailReport.ReportAssertionFailure(0x00B722E0, 0x00B721EC, 0x14B);
        if (projector!.CullLink?.System != StaticSystem) EnbRetailReport.ReportAssertionFailure(0x00B72294, 0x00B721EC, 0x14C);
        if (StaticProjectors.Remove(projector!)) projector!.ReleaseRef();
        StaticSystem!.RemoveObject(projector!);
    }

    /// <summary>00492900 Remove_Dynamic_Projector: as 00492780 on +0x5C (asserts 0x15D / 0x15E 00B72324, the culling system compared with +0x34), then +0x34
    /// vt+0x2C(projector).</summary>
    public void RemoveDynamicProjector(EnbTexProjectClass projector)
    {
        if (projector is null) EnbRetailReport.ReportAssertionFailure(0x00B722E0, 0x00B721EC, 0x15D);
        if (projector!.CullLink?.System != DynamicSystem) EnbRetailReport.ReportAssertionFailure(0x00B72324, 0x00B721EC, 0x15E);
        if (DynamicProjectors.Remove(projector!)) projector!.ReleaseRef();
        DynamicSystem!.RemoveObject(projector!);
    }

    /// <summary>00492C70 Apply_Projectors(camera, dynamic targets, static targets, static system, dynamic system) (the
    /// profiler scope DAT_00C40488 is not modelled): with either system: camera vt+0x4C twice; with +0x04 the static
    /// projectors, then with +0x05 the dynamic ones, each: the own system's collection reset (008C8F10), 00944EB0 on the
    /// camera, the own system vt+4(camera frustum +0xC8); every collected TexProject (008C8EB0 / 008C8EC0, ending at the
    /// first cullable that is none) with a non-zero intensity (0093D1E0): with the static system and flags 0x40 its
    /// collection is reset and filled by vt+8(the projector's box +0x8C), each collected cullable's target (+0x2C) that
    /// is on the static target list (009D0FF0 on its +8) and intersects the box (target vt+0xC) and whose object (target
    /// vt+0x10) is not the projector's (vt+0x1C) gets the projector (target vt+8); with the dynamic system and flags 0x20
    /// the same over the dynamic list without the box test. The first target a projector gets in a pass runs camera
    /// vt+0x4C and the projector's vt+0x18(camera +0x1C).</summary>
    public void ApplyProjectors(EnbCameraClass camera, EnbMultiListClass<EnbProjectionTarget>? dynamicTargets,
        EnbMultiListClass<EnbProjectionTarget>? staticTargets, EnbAABTreeCullSystem? staticSystem, EnbGridCullSystem? dynamicSystem)
    {
        if (staticSystem is null && dynamicSystem is null) return;
        camera.ValidateTransform();
        camera.ValidateTransform();
        if (StaticProjectorsEnabled)
        {
            StaticSystem!.ResetCollection();
            camera.UpdateProjection();
            StaticSystem.CollectObjects(camera.Frustum);
            ApplyCollected(StaticSystem, false, camera, dynamicTargets, staticTargets, staticSystem, dynamicSystem);
        }
        if (DynamicProjectorsEnabled)
        {
            DynamicSystem!.ResetCollection();
            camera.UpdateProjection();
            DynamicSystem.CollectObjects(camera.Frustum);
            ApplyCollected(DynamicSystem, true, camera, dynamicTargets, staticTargets, staticSystem, dynamicSystem);
        }
    }

    // The loop both halves of 00492C70 run (the dynamic half compares the objects in the other operand order and, for the
    // dynamic targets, twice; both are plain reads).
    private static void ApplyCollected(EnbCullSystemClass own, bool dynamicHalf, EnbCameraClass camera,
        EnbMultiListClass<EnbProjectionTarget>? dynamicTargets, EnbMultiListClass<EnbProjectionTarget>? staticTargets,
        EnbAABTreeCullSystem? staticSystem, EnbGridCullSystem? dynamicSystem)
    {
        for (var c = own.GetFirstCollectedObject(); c is EnbTexProjectClass projector; c = EnbCullSystemClass.GetNextCollectedObject(c))
        {
            if (projector.IsZeroIntensity()) continue;
            var first = true;
            if (staticSystem is not null && projector.HasFlags(0x40))
            {
                staticSystem.ResetCollection();
                staticSystem.CollectObjects(projector.WorldBox);
                for (var o = staticSystem.GetFirstCollectedObject(); o is not null; o = EnbCullSystemClass.GetNextCollectedObject(o))
                {
                    var target = (o as EnbRenderObjCullable)?.ProjectionTarget;
                    if (target is null || staticTargets is null || !staticTargets.Contains(target)) continue;
                    if (!target.Intersects(projector.WorldBox)) continue;
                    if (ReferenceEquals(projector.GetOwnerObject(), target.PeekRenderObject())) continue;
                    target.AddProjector(projector);
                    if (first)
                    {
                        camera.ValidateTransform();
                        projector.PreRender(camera.Transform);
                        first = false;
                    }
                }
            }
            if (dynamicSystem is not null && projector.HasFlags(0x20))
            {
                dynamicSystem.ResetCollection();
                dynamicSystem.CollectObjects(projector.WorldBox);
                for (var o = dynamicSystem.GetFirstCollectedObject(); o is not null; o = EnbCullSystemClass.GetNextCollectedObject(o))
                {
                    var target = (o as EnbRenderObjCullable)?.ProjectionTarget;
                    if (target is null || dynamicTargets is null || !dynamicTargets.Contains(target)) continue;
                    if (ReferenceEquals(projector.GetOwnerObject(), target.PeekRenderObject())) continue;
                    if (dynamicHalf && ReferenceEquals(projector.GetOwnerObject(), target.PeekRenderObject())) continue;
                    target.AddProjector(projector);
                    if (first)
                    {
                        camera.ValidateTransform();
                        projector.PreRender(camera.Transform);
                        first = false;
                    }
                }
            }
        }
    }
}
