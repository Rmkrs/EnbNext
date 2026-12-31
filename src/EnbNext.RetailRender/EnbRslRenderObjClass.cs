namespace EnbNext.RetailRender;

/// <summary>The game's RSL render object (0x100; Class_ID 0x10001; vtables 00AE8294 / 00AE827C at +8 / 00AE8278 at
/// +0x10; constructors 0045FDA0 / 0045FFB0, destructor 00460CB0). It runs the states of its RSL definition through its
/// own state list (+0x90, 0045C1B0, whose +0x24 = this object's +0xB4 is the state holding the current model) and carries
/// the scene's shadow, projection and cull objects.</summary>
public sealed class EnbRslRenderObjClass : EnbRenderObjClass
{
    /// <summary>+0x8C: the scene flags, from the list's byte (+0xBC) at construction. 0x02: the states were updated this
    /// frame (cleared by a model change and the anim states), 0x08: culled through the scene's culling system (00495070),
    /// 0x10: static (else dynamic), 0x20: casts a shadow, 0x40: receives projections; bit 7 is copied to the shadow
    /// source's +0x11 (0045D9E0).</summary>
    public byte SceneFlags;
    /// <summary>+0x90..+0xBF: the state list (0045C1B0 over the definition).</summary>
    public readonly EnbRenderStateListClass States;
    /// <summary>+0xBC: the list's flags byte (its +0x2C, the definition's).</summary>
    public byte DefinitionFlags => States.Flags;
    /// <summary>+0xB4 (the list's +0x24): the state whose render object (vt+0x20) is the current model.</summary>
    public EnbRenderStateClass? CurrentState { get => States.CurrentState; set => States.CurrentState = value; }
    /// <summary>+0xC0: set when 004604D0 switches a state on.</summary>
    public bool StateShown;
    /// <summary>+0xC4: the animation combo 00462180 makes on the first need (null until then).</summary>
    public EnbHAnimComboClass? AnimCombo;
    /// <summary>+0xC8: the shadow source 00462470 makes (released by 00460CB0).</summary>
    public EnbShadowSource? ShadowSource;
    /// <summary>+0xCC: the projection target 00462530 makes (released by 00460CB0).</summary>
    public EnbProjectionTarget? ProjectionTarget;
    /// <summary>+0xD0: the cullable 00462690 makes (null until then; released by 00460CB0).</summary>
    public EnbRenderObjCullable? CullObject;
    /// <summary>+0xD4: 1 from the constructors; set by 00460BC0 when a state hands over a new render object.</summary>
    public bool ModelChanged;
    /// <summary>+0xD8..+0xE4: the object-space bounding sphere vt+0xF8 (00461740) returns; zero from the constructor.</summary>
    public EnbSphereClass ObjectSphere;
    /// <summary>+0xE8..+0xFC: the object-space bounding box vt+0xFC (00461780) returns; zero from the constructor.</summary>
    public EnbAABoxClass ObjectBox;

    /// <summary>0045FDA0(definition): base 00941880; +0x8C = 0; the state list 0045C1B0(definition); +0xC0 / +0xC4 / +0xC8
    /// / +0xCC / +0xD0 = 0, +0xD4 = 1, +0xD8..+0xFC = 0; +0x8C = +0xBC; +0xB4 = 0; then <see cref="ShowStartingStates"/>.</summary>
    public EnbRslRenderObjClass(EnbRenderStateListClass definition)
    {
        try
        {
            SceneFlags = 0;
            States = new EnbRenderStateListClass(definition);
            Init();
            ShowStartingStates(definition);
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            if (States is null) FreeFields();
            else ReleaseRef();
            throw;
        }
    }

    /// <summary>0045FFB0(definition, scale, hsv): as 0045FDA0, with the list's vt+4 (0045C990: every state of the
    /// definition cloned and handed (scale, hsv) through vt+0x40) before +0x8C = +0xBC.</summary>
    public EnbRslRenderObjClass(EnbRenderStateListClass definition, float scale, ReadOnlySpan<float> hsv)
    {
        try
        {
            SceneFlags = 0;
            States = new EnbRenderStateListClass(definition);
            StateShown = false;
            AnimCombo = null;
            ShadowSource = null;
            ProjectionTarget = null;
            CullObject = null;
            ModelChanged = true;
            ObjectSphere = default;
            ObjectBox = default;
            States.CloneDefinitionStates(scale, hsv);
            SceneFlags = DefinitionFlags;
            CurrentState = null;
            ShowStartingStates(definition);
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            if (States is null) FreeFields();
            else ReleaseRef();
            throw;
        }
    }

    /// <summary>0045FDA0 over a definition with no states (what 0045BE40 builds for a section without STATE sections).</summary>
    public EnbRslRenderObjClass(byte definitionFlags) : this(new EnbRenderStateListClass(definitionFlags)) { }

    private void Init()
    {
        StateShown = false;
        AnimCombo = null;
        ShadowSource = null;
        ProjectionTarget = null;
        CullObject = null;
        ModelChanged = true;
        ObjectSphere = default;
        ObjectBox = default;
        SceneFlags = DefinitionFlags;
        CurrentState = null;
    }

    /// <summary>The constructors' loop: each definition state (+4 through +0xC) with RS_STARTS_ENABLED (0x10000) and an id
    /// other than -1 goes through the body of <see cref="ShowState"/>.</summary>
    private void ShowStartingStates(EnbRenderStateListClass definition)
    {
        for (var state = definition.StateHead; state is not null; state = state.NextState)
            if ((state.Flags & EnbRenderStateClass.RsStartsEnabled) != 0 && state.Id != -1) ShowState(state.Id);
    }

    /// <summary>vt+0xC = 004633C0 (thunk 0041018B): 0x10001.</summary>
    public override int GetClassId() => 0x10001;

    /// <summary>vt+0xD0 Cast_Ray = 00461B00 (thunk 0041199B): with a current state (+0xB4) whose render object (vt+0x20)
    /// is not null: the transform validated (vt+0x4C), then that object's vt+0xD0; otherwise false.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test)
    {
        if (CurrentState is null) return false;
        var model = CurrentState.GetRenderObj();
        if (model is null) return false;
        ValidateTransform();
        return model.CastRay(ref test);
    }

    /// <summary>vt+0xD8 Cast_OBBox = 00461BA0: as Cast_Ray, with that object's vt+0xD8.</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
    {
        if (CurrentState is null) return false;
        var model = CurrentState.GetRenderObj();
        if (model is null) return false;
        ValidateTransform();
        return model.CastOBBox(ref test);
    }

    /// <summary>vt+0xE4 Intersect = 00461C90: as Cast_Ray, with that object's vt+0xE4.</summary>
    public override bool Intersect(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result)
    {
        if (CurrentState is null) return false;
        var model = CurrentState.GetRenderObj();
        if (model is null) return false;
        ValidateTransform();
        return model.Intersect(ref intersection, ref result);
    }

    /// <summary>vt+0xEC Intersect_Sphere_Quick = 00461D20: the current state's render object's vt+0xEC, without
    /// validating this transform; false without a state or an object.</summary>
    public override bool IntersectSphereQuick(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result)
    {
        if (CurrentState is null) return false;
        var model = CurrentState.GetRenderObj();
        if (model is null) return false;
        return model.IntersectSphereQuick(ref intersection, ref result);
    }

    /// <summary>vt+0xE8 Intersect_Sphere = 00461CE0: the current state's render object's vt+0xE8, without validating
    /// this transform; false without a state or an object.</summary>
    public override bool IntersectSphere(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result)
    {
        if (CurrentState is null) return false;
        var model = CurrentState.GetRenderObj();
        if (model is null) return false;
        return model.IntersectSphere(ref intersection, ref result);
    }

    /// <summary>vt+0x70 Get_Sub_Object_By_Name = 00461F30: the current state's (+0xB4) render object (vt+0x20)'s
    /// vt+0x70(name); null without a state or an object.</summary>
    public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name) => CurrentModel is { } model ? model.GetSubObjectByName(name) : null;

    /// <summary>vt+0x88 Remove_Sub_Objects_From_Bone(name) = 00462030: the current model's vt+0x88(name); 0 without a
    /// state or an object.</summary>
    public override int RemoveSubObjectsFromBone(string bone) => CurrentModel is { } model ? model.RemoveSubObjectsFromBone(bone) : 0;

    /// <summary>vt+0x18 = 00461510 (thunk 0040F6B4): the current model's vt+0x18, null without one.</summary>
    public override string? GetBaseModelName() => CurrentModel?.GetBaseModelName();

    // The current model: the current state's (+0xB4) render object (vt+0x20), null when either is missing.
    private EnbRenderObjClass? CurrentModel => CurrentState?.GetRenderObj();

    /// <summary>vt+0x4C Validate_Transform = 00460BF0 (thunk 00411E19), instead of the base's walk up the containers: 00A27617
    /// on M11 (its answer is not read); when byte +0xD4 is set or the current state (+0xB4, read without a null test then) has
    /// RS_INSTANCE_DATA (+0x28 bit 10), and there is a current model: the model gets this transform (vt+0x50), +0xD4 = 0, the
    /// cullable (+0xD0) the bounding box (vt+0xF4, 008C8DD0(box, 0)), and the shadow source (+0xC8) its projection (00493FE0).
    /// The identity byte +0x78 is not touched.</summary>
    public override void ValidateTransform()
    {
        if (!ModelChanged && (CurrentState!.Flags & EnbRenderStateClass.RsInstanceData) == 0) return;
        if (CurrentModel is not { } model) return;
        model.SetTransform(Transform);
        ModelChanged = false;
        CullObject?.SetCullBox(GetBoundingBox(), false);
        ShadowSource?.UpdateProjection();
    }

    /// <summary>vt+0x50 Set_Transform = 00461580 (thunk 0040CCD9): 00941C20, Bits &amp;= ~0x2000, +0xD4 = 1,
    /// vt+0x4C.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        ModelChanged = true;
        ValidateTransform();
    }

    /// <summary>vt+0x54 Set_Position = 004615C0 (thunk 00405123): 00941CF0, Bits &amp;= ~0x2000, +0xD4 = 1,
    /// vt+0x4C.</summary>
    public override void SetPosition(System.Numerics.Vector3 p)
    {
        base.SetPosition(p);
        ModelChanged = true;
        ValidateTransform();
    }

    /// <summary>vt+0x90 Update_Sub_Object_Transforms = 00461A90: the base 00942130 (nothing); the current model gets this
    /// transform (vt+0x50) and updates its own (vt+0x90); Bits &amp;= ~0x20000.</summary>
    public override void UpdateSubObjectTransforms()
    {
        if (CurrentModel is { } model)
        {
            model.SetTransform(Transform);
            model.UpdateSubObjectTransforms();
        }
        Bits &= ~EnbRenderObjBits.SubObjectTransformsDirty;
    }

    /// <summary>vt+0x100 Update_Obj_Space_Bounding_Volumes = 00461800: the object sphere +0xD8 and box +0xE8 from the current
    /// model (vt+0xF8, vt+0xFC), 0 without one; Bits &amp;= ~0x2000; the container's (vt+0x48) vt+0x100.</summary>
    public override void UpdateObjSpaceBoundingVolumes()
    {
        if (CurrentModel is { } model)
        {
            var sphere = default(EnbSphereClass);
            model.GetObjectSphere(ref sphere);
            ObjectSphere = sphere;
            model.GetObjectBox(ref ObjectBox);
        }
        else
        {
            ObjectSphere = default;
            ObjectBox = default;
        }
        Bits &= ~EnbRenderObjBits.BoundsValid;
        GetContainer()?.UpdateObjSpaceBoundingVolumes();
    }

    // 00BDC0A8: the sphere 004616A0 answers with when there is no model (zero in the image; nothing writes it).
    private static readonly EnbSphereClass NoModelSphere;

    /// <summary>vt+0xF0 Get_Bounding_Sphere = 004616A0: the current model's vt+0xF0; without one the "primary" report (line 0x36C) and
    /// the empty sphere 00BDC0A8.</summary>
    public override ref readonly EnbSphereClass GetBoundingSphere()
    {
        if (CurrentModel is { } model) return ref model.GetBoundingSphere();
        EnbRetailReport.ReportFailIfTriggered(0x00B715DC, 0x00B7152C, 0x36C);
        return ref NoModelSphere;
    }

    /// <summary>vt+0x10 Get_Name = 004614E0: the current model's, "UNNAMED" (00B715D0) without one.</summary>
    public override string? GetName() => CurrentModel is { } m ? m.GetName() : "UNNAMED";

    /// <summary>vt+0x20 Get_Num_Polys = 004617D0: the current model's, 0 without one.</summary>
    public override int GetNumPolys() => CurrentModel?.GetNumPolys() ?? 0;

    /// <summary>vt+0x60 Get_Num_Sub_Objects = 00462090: the current model's, 0 without one.</summary>
    public override int GetNumSubObjects() => CurrentModel?.GetNumSubObjects() ?? 0;

    /// <summary>vt+0x64 Get_Sub_Object = 004620C0: the current model's, null without one.</summary>
    public override EnbRenderObjClass? GetSubObject(int index) => CurrentModel?.GetSubObject(index);

    /// <summary>vt+0x68 Add_Sub_Object = 00462100: the current model's, 0 without one.</summary>
    public override int AddSubObject(EnbRenderObjClass obj) => CurrentModel?.AddSubObject(obj) ?? 0;

    /// <summary>vt+0x6C Remove_Sub_Object = 00461EF0: the current model's, 0 without one.</summary>
    public override int RemoveSubObject(EnbRenderObjClass obj) => CurrentModel?.RemoveSubObject(obj) ?? 0;

    /// <summary>vt+0x74 = 00461F70: the current model's, 0 without one.</summary>
    public override int GetNumSubObjectsOnBone(int bone) => CurrentModel?.GetNumSubObjectsOnBone(bone) ?? 0;

    /// <summary>vt+0x78 = 00461FB0: the current model's, null without one.</summary>
    public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone) => CurrentModel?.GetSubObjectOnBone(index, bone);

    /// <summary>vt+0x7C = 00461FF0: the current model's, 0 without one.</summary>
    public override int GetSubObjectBoneIndex(EnbRenderObjClass obj) => CurrentModel?.GetSubObjectBoneIndex(obj) ?? 0;

    /// <summary>vt+0xB0 Get_Bone_Index = 00462290: the current model's, 0 without one.</summary>
    public override int GetBoneIndex(ReadOnlySpan<char> name) => CurrentModel?.GetBoneIndex(name) ?? 0;

    /// <summary>vt+0xD4 Cast_AABox = 00461B50: as Cast_Ray, with the model's vt+0xD4.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test)
    {
        if (CurrentModel is not { } model) return false;
        ValidateTransform();
        return model.CastAABox(ref test);
    }

    /// <summary>vt+0xDC Intersect_AABox = 00461BF0: as Cast_Ray, with the model's vt+0xDC.</summary>
    public override bool IntersectAABox(in EnbAABoxIntersectionTest test)
    {
        if (CurrentModel is not { } model) return false;
        ValidateTransform();
        return model.IntersectAABox(test);
    }

    /// <summary>vt+0xE0 Intersect_OBBox = 00461C40: as Cast_Ray, with the model's vt+0xE0.</summary>
    public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test)
    {
        if (CurrentModel is not { } model) return false;
        ValidateTransform();
        return model.IntersectOBBox(test);
    }

    /// <summary>vt+0x104 Prepare_LOD = 00461090: the current model's vt+0x104 unless it is hidden (vt+0x180).</summary>
    public override void PrepareLod(EnbCameraClass camera)
    {
        if (CurrentModel is { } model && !model.IsHidden()) model.PrepareLod(camera);
    }

    public override void ShowBest()
    {
        if (CurrentModel is { } model && !model.IsHidden()) model.ShowBest();
    }

    /// <summary>vt+0x108 = 004610E0: the current model's.</summary>
    public override void RecalculateStaticLodFactors() => CurrentModel?.RecalculateStaticLodFactors();

    /// <summary>vt+0x10C Increment_LOD = 00461110: the current model's.</summary>
    public override void IncrementLod() => CurrentModel?.IncrementLod();

    /// <summary>vt+0x110 Decrement_LOD = 00461140: the current model's.</summary>
    public override void DecrementLod() => CurrentModel?.DecrementLod();

    /// <summary>vt+0x114 Get_Cost = 00461170: the current model's, 00AE8718 without one.</summary>
    public override float GetCost() => CurrentModel?.GetCost() ?? NoModelCost;
    /// <summary>DAT_00AE8718.</summary>
    private const float NoModelCost = 1.0e-7f;

    /// <summary>vt+0x118 Get_Value = 004611B0: the current model's, 0 (00AE7244) without one.</summary>
    public override float GetValue() => CurrentModel?.GetValue() ?? 0f;

    /// <summary>vt+0x11C Get_Post_Increment_Value = 004611F0: the current model's, 0 (00AE7244) without one.</summary>
    public override float GetPostIncrementValue() => CurrentModel?.GetPostIncrementValue() ?? 0f;

    /// <summary>vt+0x120 Set_LOD_Level = 00461230: the current model's.</summary>
    public override void SetLodLevel(int level) => CurrentModel?.SetLodLevel(level);

    /// <summary>vt+0x124 Get_LOD_Level = 00461270: the current model's, 0 without one.</summary>
    public override int GetLodLevel() => CurrentModel?.GetLodLevel() ?? 0;

    /// <summary>vt+0x128 Get_LOD_Count = 004612A0: the current model's, 0 without one.</summary>
    public override int GetLodCount() => CurrentModel?.GetLodCount() ?? 0;

    /// <summary>vt+0x12C Set_LOD_Bias = 004612D0: the current model's.</summary>
    public override void SetLodBias(float bias) => CurrentModel?.SetLodBias(bias);

    /// <summary>vt+0x130 Calculate_Cost_Value_Arrays = 00461310: the current model's; 0 and nothing written without one.</summary>
    public override int CalculateCostValueArrays(float screenSize, Span<float> values, Span<float> costs)
        => CurrentModel?.CalculateCostValueArrays(screenSize, values, costs) ?? 0;

    /// <summary>vt+0x140 Create_Decal = 00461360: the current model's.</summary>
    public override void CreateDecal(EnbDecalGeneratorClass generator, EnbMeshRenderer renderer) => CurrentModel?.CreateDecal(generator, renderer);

    /// <summary>vt+0x144 Delete_Decal = 004613A0: the current model's.</summary>
    public override void DeleteDecal(uint decalId) => CurrentModel?.DeleteDecal(decalId);

    /// <summary>vt+0x14C Set_User_Data = 004614A0: +0x84; with recursive 0045AA40 on the list: every state (+0x94, through state
    /// +0xC) gets vt+0x24(data, 1).</summary>
    public override void SetUserData(object? value, bool recursive)
    {
        UserData = value;
        if (!recursive) return;
        for (var state = States.StateHead; state is not null; state = state.NextState) state.SetUserData(value, true);
    }

    /// <summary>vt+0x58 = 00461600 (thunk 0040EBDD)(scene): the base 00942190, scene vt+0x3C Register(this, 0), then the
    /// current model's vt+0x58(scene).</summary>
    public override void SetSceneField(IEnbSceneClass? scene)
    {
        SetSceneFieldBase(scene);
        scene!.Register(this, 0);
        CurrentModel?.SetSceneField(scene);
    }

    /// <summary>vt+0x5C = 00461650 (thunk 004124A9)(scene): the current model's vt+0x5C, scene vt+0x40 Unregister(this,
    /// 0), then the base 009421A0.</summary>
    public override void ClearSceneField(IEnbSceneClass? scene)
    {
        CurrentModel?.ClearSceneField(scene);
        scene!.Unregister(this, 0);
        ClearSceneFieldBase();
    }

    /// <summary>vt+0x9C = 00461540 (thunk 00407B12): the current model's vt+0x9C.</summary>
    public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode) => CurrentModel?.SetAnimation(anim, frame, playMode);

    /// <summary>vt+0xA8 = 00462220 (thunk 004051BE): the current model's vt+0xA8, 0 without one.</summary>
    public override int GetNumBones() => CurrentModel?.GetNumBones() ?? 0;

    /// <summary>vt+0xAC = 00462250 (thunk 00408274)(i): the current model's vt+0xAC, null without one.</summary>
    public override string? GetBoneName(int index) => CurrentModel is { } m ? m.GetBoneName(index) : null;

    /// <summary>vt+0xB4 = 00462320 (thunk 0040582B)(i): the current model's vt+0xB4; without one Validate_Transform
    /// (vt+0x4C) and +0x1C.</summary>
    public override EnbMatrix3D GetBoneTransform(int index)
    {
        if (CurrentModel is { } m) return m.GetBoneTransform(index);
        ValidateTransform();
        return Transform;
    }

    /// <summary>vt+0xB8 = 004622D0 (thunk 00413D22)(name): as vt+0xB4 with the model's vt+0xB8.</summary>
    public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> name)
    {
        if (CurrentModel is { } m) return m.GetBoneTransform(name);
        ValidateTransform();
        return Transform;
    }

    /// <summary>vt+0xBC = 00462370 (thunk 0040C07C)(i): the current model's vt+0xBC.</summary>
    public override void CaptureBone(int index) => CurrentModel?.CaptureBone(index);

    /// <summary>vt+0xC0 = 004623B0 (thunk 0040FDA3)(i): the current model's vt+0xC0.</summary>
    public override void ReleaseBone(int index) => CurrentModel?.ReleaseBone(index);

    /// <summary>vt+0xC4 = 004623F0 (thunk 0041445C)(i): the current model's vt+0xC4, false without one.</summary>
    public override bool IsBoneCaptured(int index) => CurrentModel?.IsBoneCaptured(index) ?? false;

    /// <summary>vt+0xC8 = 00462430 (thunk 0041022B, RET 0xC)(i, m, world translation): the current model's vt+0xC8(i, m,
    /// 0): the world-translation argument is not passed on.</summary>
    public override void ControlBone(int index, in EnbMatrix3D transform, bool worldTranslation) => CurrentModel?.ControlBone(index, transform, false);

    /// <summary>vt+0x160 = 00461420 (thunk 0040DA9E)(x, y, z): the current model's vt+0x160.</summary>
    public override void Scale(float x, float y, float z) => CurrentModel?.Scale(x, y, z);

    /// <summary>vt+0x164 Scale = 004613E0: the current state's (+0xB4) render object (vt+0x20), when both are set, scaled
    /// (vt+0x164).</summary>
    public override void Scale(float scale)
    {
        if (CurrentState is null) return;
        CurrentState.GetRenderObj()?.Scale(scale);
    }

    /// <summary>vt+8 = 004601D0 (thunk 0040CD60): a new 0x100 object built by 0045FDA0 over this object's definition
    /// (+0xB8).</summary>
    public override EnbRenderObjClass Clone() => new EnbRslRenderObjClass(States.Definition!);

    /// <summary>vt+0xF8 = 00461740 (thunk 004044DA): the object sphere +0xD8..+0xE4.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = ObjectSphere;

    /// <summary>vt+0xFC = 00461780 (thunk 00408468): the object box +0xE8..+0xFC.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box) => box = ObjectBox;

    /// <summary>vt+0x1BC = 00461910 (thunk 00409750): the transform validated (vt+0x4C); the sphere centre is the object
    /// sphere's centre through the 3x4 (x as (M12*y + M13*z) + M11*x + M14, y and z in column order, as the FPU sums
    /// them), its radius copied unscaled; the box is the object box through TransformBoundingBox 008C2F30 after a second
    /// validation; Bits |= 0x2000.</summary>
    public override void UpdateCachedBoundingVolumes()
    {
        ValidateTransform();
        var m = Transform;
        var c = ObjectSphere.Center;
        float x = m.M12 * c.Y + m.M13 * c.Z + m.M11 * c.X + m.M14;
        float y = m.M21 * c.X + m.M22 * c.Y + m.M23 * c.Z + m.M24;
        float z = m.M31 * c.X + m.M32 * c.Y + m.M33 * c.Z + m.M34;
        Sphere.Center = new System.Numerics.Vector3(x, y, z);
        Sphere.Radius = ObjectSphere.Radius;
        Box = ObjectBox;
        ValidateTransform();
        Box = EnbAABoxClass.TransformBoundingBox(Transform, Box);
        Bits |= EnbRenderObjBits.BoundsValid;
    }

    /// <summary>004604D0(id): -1 nothing. The current state (+0xB4) of that id: its render object (vt+0x20, asserted)
    /// shown (vt+0x184(0)). Else 0045A750(+0x90, id), and a found state that is not RS_ENABLED (0x10) goes through
    /// 00460440(state, 0x32) and +0xC0 = 1.</summary>
    public void ShowState(int id)
    {
        if (id == -1) return;
        if (CurrentState is { } current && current.Id == id)
        {
            current.GetRenderObj()!.SetHidden(false);
            return;
        }
        var state = EnbRenderStateLists.FindState(States, id);
        if (state is not null && (state.Flags & EnbRenderStateClass.RsEnabled) == 0)
        {
            ActivateState(state, 0x32);
            StateShown = true;
        }
    }

    /// <summary>00460880(id, link): 0045A750(+0x90, id); found: when RS_ENABLED, its vt+0x18(this) and, with a linked state
    /// (+0x20), 00460710(linked, 0x32); then its vt+8(this, link); then, when it was enabled, 00460440(state, 0x32).</summary>
    public void SetStateLink(int id, int link)
    {
        var state = EnbRenderStateLists.FindState(States, id);
        if (state is null) return;
        bool enabled = false;
        if ((state.Flags & EnbRenderStateClass.RsEnabled) != 0)
        {
            state.Deactivate(this);
            if (state.Linked is not null) DeactivateState(state.Linked, 0x32);
            enabled = true;
        }
        state.SetLink(this, link);
        if (enabled) ActivateState(state, 0x32);
    }

    /// <summary>00460440(state, depth): while depth &gt;= 0: the state's vt+0x14(this) (its list asserted to be +0x90); no
    /// LINK (+0x1C -1) ends; the linked state (+0x20, resolved by 00458010 when 0; still 0 ends) is next, depth - 1.</summary>
    public void ActivateState(EnbRenderStateClass state, int depth)
    {
        while (depth >= 0)
        {
            state.Activate(this);
            if (state.LinkId == -1) break;
            if (state.Linked is null)
            {
                state.ResolveLink();
                if (state.Linked is null) return;
            }
            depth--;
            state = state.Linked;
        }
    }

    /// <summary>00460710(state, depth): depth &gt;= 0: each state of the chain through +0x20 gets vt+0x18(this) (its list
    /// asserted to be +0x90); the depth is not counted down.</summary>
    public void DeactivateState(EnbRenderStateClass state, int depth)
    {
        if (depth < 0) return;
        for (EnbRenderStateClass? s = state; s is not null; s = s.Linked) s.Deactivate(this);
    }

    /// <summary>00460810(id) (thiscall, RET 4): -1 -&gt; false; 0045A720(+0x90, id) (the list's own states only); found
    /// -&gt; its RS_ENABLED bit (+0x28 bit 4); else false.</summary>
    public bool IsStateEnabled(int id)
    {
        if (id == -1) return false;
        var state = EnbRenderStateLists.FindOwnState(States, id);
        return state is not null && (state.Flags & EnbRenderStateClass.RsEnabled) != 0;
    }

    /// <summary>00460780(id) (thiscall, RET 4): -1 nothing. 0045A720(+0x90, id); found: its list asserted to be +0x90
    /// (line 0x122, the assertion continues), its vt+0x18(this), with a linked state (+0x20) 00460710(linked, 0x32),
    /// +0xC0 = 1.</summary>
    public void DeactivateStateById(int id)
    {
        if (id == -1) return;
        var state = EnbRenderStateLists.FindOwnState(States, id);
        if (state is null) return;
        state.Deactivate(this);
        if (state.Linked is not null) DeactivateState(state.Linked, 0x32);
        StateShown = true;
    }

    /// <summary>004605A0(id, time) (thiscall, RET 8): -1 nothing; 0045A720(+0x90, id); found: its vt+0x44(time)
    /// (FadeOut).</summary>
    public void FadeOutState(int id, float time)
    {
        if (id == -1) return;
        EnbRenderStateLists.FindOwnState(States, id)?.FadeOut(time);
    }

    /// <summary>004605E0(id, time) (thiscall, RET 8): -1 nothing; s = 0045A720(+0x90, id), none -&gt; nothing. The
    /// current state (+0xB4) of that id: its vt+0x20 (none: the "Peek_Render_Object" assertion, line 0xEC, which
    /// continues), then +0xB4's vt+0x20 again shown (vt+0x184(0)) and s's vt+0x48(time). Else 0045A750(+0x90, id), and a
    /// found state that is not RS_ENABLED goes through 00460440(state, 0x32) and +0xC0 = 1; then s's vt+0x48(time)
    /// (FadeIn). Both branches push the time (ESP+0x18 after the four saved registers).</summary>
    public void FadeInState(int id, float time)
    {
        if (id == -1) return;
        var own = EnbRenderStateLists.FindOwnState(States, id);
        if (own is null) return;
        if (CurrentState is { } current && current.Id == id)
        {
            CurrentState.GetRenderObj()!.SetHidden(false);
            own.FadeIn(time);
            return;
        }
        var state = EnbRenderStateLists.FindState(States, id);
        if (state is not null && (state.Flags & EnbRenderStateClass.RsEnabled) == 0)
        {
            ActivateState(state, 0x32);
            StateShown = true;
        }
        own.FadeIn(time);
    }

    /// <summary>00460850(id) (thiscall, RET 4): 0045A750(+0x90, id) (finding or cloning); found: its vt+0x3C
    /// (TriggerNext).</summary>
    public void TriggerNextState(int id) => EnbRenderStateLists.FindState(States, id)?.TriggerNext();

    /// <summary>vt+0x1C4 = 004633A0 (thunk 00413C41): empty.</summary>
    public void SetInitString(string? text) { }

    /// <summary>vt+0x1CC = 00460940 (thunk 0040B424)(state, render object): 00460260(object); the current state's (+0xB4)
    /// vt+0x18(this); +0xB4 = state; each list state (+0x94 through +0xC) with RS_ENABLED gets vt+0x1C(this).</summary>
    public void SetStateObject(EnbRenderStateClass state, EnbRenderObjClass? obj)
    {
        SetModel(obj);
        CurrentState?.Deactivate(this);
        CurrentState = state;
        for (var s = States.StateHead; s is not null; s = s.NextState)
            if ((s.Flags & EnbRenderStateClass.RsEnabled) != 0) s.Slot1C(this);
    }

    // The object 00460260 holds a reference to.
    private EnbRenderObjClass? _countedModel;

    /// <summary>00460260(render object): the new one referenced (+4 + 1). The current model (the +0xB4 state's vt+0x20): in a scene
    /// (vt+0x1AC) it loses the scene field (vt+0x5C), its container is cleared (vt+0x44(0)) and it is released. No new one: +0xD8..+0xFC =
    /// 0. Else its container cleared then this (vt+0x44(0), vt+0x44(this)), in a scene its scene field set (vt+0x58),
    /// Set_User_Data(Get_User_Data, 1) (vt+0x14C / vt+0x150), its sphere (vt+0xF8) to +0xD8 and box (vt+0xFC) to +0xE8. Then +0x8C &amp;=
    /// ~2. <para>Retail releases what the state answers now. After a Stop that is a new clone every time (0045EF80), so the state's own
    /// reference would go and the one taken here stay: what is released is the object this function counted.</para></summary>
    public void SetModel(EnbRenderObjClass? obj)
    {
        if (obj is not null) obj.RefCount++;
        var old = CurrentState?.GetRenderObj();
        if (old is not null && !ReferenceEquals(old, _countedModel))
        {
            if (IsInScene()) old.ClearSceneField(Scene);
            old.SetContainer(null);
        }
        if (_countedModel is { } counted)
        {
            if (IsInScene()) counted.ClearSceneField(Scene);
            counted.SetContainer(null);
            counted.ReleaseRef();
        }
        _countedModel = obj;
        if (obj is null)
        {
            ObjectSphere = default;
            ObjectBox = default;
        }
        else
        {
            obj.SetContainer(null);
            obj.SetContainer(this);
            if (IsInScene()) obj.SetSceneField(Scene);
            obj.SetUserData(GetUserData(), true);
            obj.GetObjectSphere(ref ObjectSphere);
            obj.GetObjectBox(ref ObjectBox);
        }
        SceneFlags &= unchecked((byte)~2);
    }

    /// <summary>vt+0x1D0 = 004609C0 (thunk 00411A9F, RET 0x10)(state, bone, render object, message): no object, or one in a
    /// container (vt+0x48), or no current model (the +0xB4 state's vt+0x20): false. No bone (or empty): the model's
    /// Add_Sub_Object (vt+0x68). Else the bone split at '\' (strtok, 00B6E914): for every part but the last, the model's
    /// Get_Bone_Index (vt+0xB0; 0 -> false), Get_Sub_Object_On_Bone(0, it) (vt+0x78, asserted the only one; none ->
    /// false) becomes the model (its reference released); the last part: Get_Bone_Index 0 -> false, else
    /// Add_Sub_Object_To_Bone(object, part) (vt+0x80). Attached: the object's Set_User_Data(Get_User_Data(), 1); true.</summary>
    public bool AttachStateToBone(EnbRenderStateClass state, string? bone, EnbRenderObjClass? obj, int message)
    {
        if (obj is null || obj.GetContainer() is not null) return false;
        var model = CurrentState?.GetRenderObj();
        if (model is null) return false;
        if (string.IsNullOrEmpty(bone))
        {
            model.AddSubObject(obj);
        }
        else
        {
            var path = new BonePath(bone);
            var part = path.Next();
            if (part.IsEmpty) return false;
            for (var next = path.Next(); !next.IsEmpty; next = path.Next())
            {
                int index = model.GetBoneIndex(part);
                if (index == 0) return false;
                var sub = model.GetSubObjectOnBone(0, index);
                if (sub is null) return false;
                sub.ReleaseRef();
                model = sub;
                part = next;
            }
            if (model.GetBoneIndex(part) == 0) return false;
            model.AddSubObjectToBone(obj, part);
        }
        obj.SetUserData(GetUserData(), true);
        return true;
    }

    /// <summary>00461D60(render object, bone): an object in a container (vt+0x48) with a current model: no bone (or empty)
    /// -> the model's Remove_Sub_Object (vt+0x6C), 0. Else the bone split at '\': while another part follows, the model's
    /// Get_Bone_Index (vt+0xB0; -1 -> 0), Get_Sub_Object_On_Bone(0, it) (vt+0x78, asserted the only one; none -> 0)
    /// becomes the model (its reference released); at the last part Remove_Sub_Object (vt+0x6C) and 1.</summary>
    public int DetachFromBone(EnbRenderObjClass? obj, string? bone)
    {
        if (obj is null || obj.GetContainer() is null) return 0;
        var model = CurrentState?.GetRenderObj();
        if (model is null) return 0;
        if (string.IsNullOrEmpty(bone))
        {
            model.RemoveSubObject(obj);
            return 0;
        }
        var path = new BonePath(bone);
        var part = path.Next();
        if (part.IsEmpty) return 0;
        for (var next = path.Next(); !next.IsEmpty; next = path.Next())
        {
            int index = model.GetBoneIndex(part);
            if (index == -1) return 0;
            var sub = model.GetSubObjectOnBone(0, index);
            if (sub is null) return 0;
            sub.ReleaseRef();
            model = sub;
            part = next;
        }
        model.RemoveSubObject(obj);
        return 1;
    }

    // strtok 00A27187 with "\\" (00B6E914) over the path, which retail copies to 0x100 bytes of its stack first. Empty: no part is left.
    private ref struct BonePath(ReadOnlySpan<char> path)
    {
        private readonly ReadOnlySpan<char> _path = path;
        private int _at;

        public ReadOnlySpan<char> Next()
        {
            while (_at < _path.Length && _path[_at] == '\\') _at++;
            int start = _at;
            while (_at < _path.Length && _path[_at] != '\\') _at++;
            return _path[start.._at];
        }
    }

    /// <summary>vt+0x1D4 = 00462070 (thunk 0041538E): empty.</summary>
    public void PostStateSound(EnbRenderStateClass state, int message, IEnbRslSound? sound) { }

    /// <summary>vt+0x1D8 = 00460BA0 (thunk 00405565): empty.</summary>
    public void PostStateMessage(EnbRenderStateClass state, int message) { }

    /// <summary>00460BC0: +0xD4 = 1, Bits &amp;= ~0x2000 (the bounds are recomputed).</summary>
    public void InvalidateModelBounds()
    {
        ModelChanged = true;
        Bits &= ~EnbRenderObjBits.BoundsValid;
    }

    /// <summary>vt+0x1C8 = 00460E80 (asm 00460E80..00460F95), the per-frame update: no current model (the +0xB4 state's
    /// vt+0x20) or a hidden one (vt+0x180) -> false. time = (float)(BFAE3C - BFAE40) (an unsigned FILD) * 0.001f
    /// (00AE7E14), one FMUL stored as a float; 0045A870(+0x90, this, time). Unless +0x8C has 2: the combo (+0xC4) cleared
    /// (009318E0), 0045A9F0(+0x90, this) gathers the anim states' data, +0x8C |= 2; a combo with no entries and +0x8C
    /// without 4 is destroyed (009317C0, freed) and +0xC4 = 0; a combo with entries is normalized (00931970) and handed
    /// to the model's vt+0x94 and the update returns; otherwise the model's vt+0xA0. True.</summary>
    public bool UpdateStates()
    {
        var model = CurrentState?.GetRenderObj();
        if (model is null) return false;
        if (model.IsHidden()) return false;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        uint elapsed = dx8.TextureClock - dx8.PreviousTextureClock;
        float time = (float)elapsed * 0.001f;
        States.UpdateActive(this, time);
        if ((SceneFlags & 2) != 0) return true;
        AnimCombo?.ClearEntries();
        States.GatherAnimations(this);
        byte flags = (byte)(SceneFlags | 2);
        SceneFlags = flags;
        var combo = AnimCombo;
        if (combo is not null)
        {
            if (combo.Count == 0 && (flags & 4) == 0)
            {
                combo.Destroy();
                AnimCombo = null;
            }
            else if (combo.Count > 0)
            {
                combo.Normalize();
                model.SetAnimation(AnimCombo);
                return true;
            }
        }
        model.SetAnimation();
        return true;
    }

    /// <summary>vt+0x2C On_Frame_Update = 00461460 (thunk 00406C26; the scene walk 009661C0 calls it over its update list,
    /// where vt+0x58 registered this object with type 0): the per-frame update vt+0x1C8 (00460E80); when it returns true
    /// and there is a current state (+0xB4) whose render object (vt+0x20) is not null, the transform validated (vt+0x4C).</summary>
    public override void OnFrameUpdate()
    {
        if (!UpdateStates()) return;
        if (CurrentState is null) return;
        if (CurrentState.GetRenderObj() is null) return;
        ValidateTransform();
    }

    /// <summary>vt+0x84 = 00462140 (thunk 004131BF, RET 8): the current model's (the +0xB4 state's vt+0x20)
    /// Add_Sub_Object_To_Bone(obj, bone) (vt+0x84) and its result; no model -> false.</summary>
    public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
    {
        var model = CurrentState?.GetRenderObj();
        if (model is null) return false;
        return model.AddSubObjectToBone(obj, bone);
    }

    /// <summary>00462180(combo data): +0xC4 null -> a new 0x18 combo (00931630); then its 00931D10(data).</summary>
    public void AddAnimationCombo(EnbHAnimComboEntry data)
    {
        AnimCombo ??= new EnbHAnimComboClass();
        AnimCombo.Add(data);
    }

    /// <summary>00462690: once (+0xD0 null), a new cullable (0x30, 008C8D70, +0x28 = this, +0x2C = null, vtable 00AE871C)
    /// to +0xD0, its cull box from this object's bounding box (vt+0xF4) through 008C8DD0(box, false).</summary>
    public void CreateCullObject()
    {
        if (CullObject is not null) return;
        CullObject = new EnbRenderObjCullable(this);
        CullObject.SetCullBox(GetBoundingBox(), false);
    }

    /// <summary>00462470(definition, manager): the old +0xC8 released and cleared; +0xC8 = a new shadow source
    /// (0x24, 0045D9E0(this, definition, manager)).</summary>
    public void CreateShadowSource(EnbShadowDefinition? definition, EnbTextureProjectorManager? manager)
    {
        if (ShadowSource is { } old)
        {
            old.ReleaseRef();
            ShadowSource = null;
        }
        ShadowSource = new EnbShadowSource(this, definition, manager);
    }

    /// <summary>00462530(context): the old +0xCC released and cleared; the "CullingObject != 0" assert (line 0x506) on
    /// +0xD0; +0xCC = a new projection target (0x34, 0045DC80(this, +0xD0, context)).</summary>
    public void CreateProjectionTarget(object? context)
    {
        if (ProjectionTarget is { } old)
        {
            old.ReleaseRef();
            ProjectionTarget = null;
        }
        if (CullObject is null) EnbRetailReport.ReportAssertionFailure(0x00B715E8, 0x00B7152C, 0x506);
        ProjectionTarget = new EnbProjectionTarget(this, CullObject!, context);
    }

    /// <summary>vt+0x24 Render 00460FF0: with a current state (+0xB4) whose render object (vt+0x20) is not hidden
    /// (vt+0x180): vt+0x4C; the active states push their passes (0045A8F0: each, asserted enabled at line 0xD7, vt+0x28(this,
    /// rinfo)); the projection target's projectors pushed (0045DFC0); the model's vt+0x24(rinfo); the projectors popped
    /// (0045E030); the states pop theirs (0045A970, vt+0x2C, line 0xE2).</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (CurrentState is null) return;
        var model = CurrentState.GetRenderObj();
        if (model is null || model.IsHidden()) return;
        ValidateTransform();
        States.PushPasses(this, ref rinfo);
        ProjectionTarget?.PushProjectors(ref rinfo);
        model.Render(ref rinfo);
        ProjectionTarget?.PopProjectors(ref rinfo);
        States.PopPasses(this, ref rinfo);
    }

    /// <summary>vt+4 004633E0 (thunk 00412EDB) over 00460CB0: every state of the list (+0x94, through state +0xC) but the
    /// current one (+0xB4) is deactivated (vt+0x18(this)); with a current state, 00460260(null) then its vt+0x18(this);
    /// the combo (+0xC4) destroyed (009317C0) and freed; the shadow source (+0xC8), projection target (+0xCC) and cullable
    /// (+0xD0) released and cleared; the state list destroyed (0045C310: its head state deleted through vt+0(1), the
    /// active list's sentinels unlinked); then the render object's (hook +0x88 vt+0(1), node unlink 009D0F50).</summary>
    protected override void Destruct()
    {
        var current = CurrentState;
        for (var state = States.StateHead; state is not null; state = state.NextState)
            if (!ReferenceEquals(state, current)) state.Deactivate(this);
        if (current is not null)
        {
            SetModel(null);
            current.Deactivate(this);
        }
        if (AnimCombo is { } combo)
        {
            combo.Destroy();
            AnimCombo = null;
        }
        ShadowSource?.ReleaseRef();
        ShadowSource = null;
        ProjectionTarget?.ReleaseRef();
        ProjectionTarget = null;
        CullObject?.ReleaseRef();
        CullObject = null;
        States.Destroy();
        base.Destruct();
    }
}
