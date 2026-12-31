using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>SimpleSceneClass (vtable 00B120FC, 0x98 bytes; vt+4 00965A90).</summary>
public class EnbSimpleSceneClass : EnbRefCountClass, IEnbSceneClass
{
    /// <summary>+0x08..+0x10: the scene ambient.</summary>
    public Vector3 Ambient;
    /// <summary>+0x14: WW3DRenderScene 00917C80 writes D3DRS_FILLMODE 1 / 2 / 3 for 0 / 1 / 2, nothing for other values.</summary>
    public int FillMode;
    /// <summary>+0x18: 0 = one walk, 1 / 2 = a second overlay walk.</summary>
    public int PolygonMode;
    /// <summary>byte +0x1C: the fog is on.</summary>
    public bool FogEnabled;
    /// <summary>+0x20 / +0x24 / +0x28: the fog colour.</summary>
    public Vector3 FogColor;
    /// <summary>+0x2C</summary>
    public float FogStart;
    /// <summary>+0x30</summary>
    public float FogEnd;
    /// <summary>byte +0x34: set by Visibility_Check, cleared by the walk.</summary>
    public bool VisibilityChecked;
    /// <summary>+0x38 (sentinel +0x3C, walk from +0x40): filled with 009D1040 at the head, so walked newest-first.</summary>
    public EnbMultiListClass<EnbRenderObjClass> RenderList = new();
    /// <summary>+0x50: the update list (type 0), filled with 009D1040, walked newest-first.</summary>
    public EnbMultiListClass<EnbRenderObjClass> UpdateList = new();
    /// <summary>+0x68: the light list (type 1), appended with 009D1160, walked oldest-first.</summary>
    public EnbMultiListClass<EnbLightClass> LightList = new();
    /// <summary>+0x80: the release list (type 2), filled with 009D1040, walked newest-first.</summary>
    public EnbMultiListClass<EnbRenderObjClass> ReleaseList = new();

    /// <summary>Not in retail: asked when an object of the render list throws in <see cref="CheckVisibility"/> or in <see cref="CustomizedRender"/>, or (the last argument) one of the static-sort list while this scene is drawn, before anything is
    /// unwound; true: the scene goes on without it. Without one the fault goes on.</summary>
    public Func<EnbSimpleSceneClass, EnbRenderObjClass, Exception, bool, bool>? TakesFault;
    /// <summary>Not in retail, and null until something has thrown: this object is left out; this one was drawn. The last argument as above: one that only went to the static-sort list was not drawn yet.</summary>
    public Func<EnbRenderObjClass, bool, bool>? RestsAfterFaults;
    public Action<EnbRenderObjClass, bool>? WasDrawn;

    /// <summary>009659B0: reference count 1, ambient (0.5, 0.5, 0.5), +0x14 = 2 (solid), +0x18 = 0, fog off, colour 0,
    /// range 0..1000, not checked, the four lists empty (list vtable 00B03DC0).</summary>
    public EnbSimpleSceneClass()
    {
        Ambient = new Vector3(0.5f, 0.5f, 0.5f);
        FillMode = 2;
        PolygonMode = 0;
        FogEnabled = false;
        FogColor = Vector3.Zero;
        FogStart = 0f;
        FogEnd = 1000f;
        VisibilityChecked = false;
    }

    /// <summary>vt+0x14 00966370(onlyVisible) (thiscall, RET 4): AllocateMemory(0x14); +0 the base iterator vtable
    /// 00B12178, +4 the render list (this + 0x38), +8 the list's +8 (this + 0x40, the first node), +0 the vtable 00B12164,
    /// byte +0x10 the flag.</summary>
    public virtual EnbSimpleSceneIterator CreateIterator(bool onlyVisible) => new(RenderList, onlyVisible);

    /// <summary>vt+0x18 009663D0(iterator) (RET 4): a non-null iterator's vt+0(1), the scalar deleting destructor 00966420
    /// (the base vtable 00B12178, then freed).</summary>
    public virtual void DestroyIterator(in EnbSimpleSceneIterator iterator) { }

    /// <summary>vt+0x1C 00495DE0: +0x08.</summary>
    public virtual void SetAmbient(Vector3 ambient) => Ambient = ambient;
    /// <summary>vt+0x20 00495E10: this + 8.</summary>
    public virtual Vector3 GetAmbient() => Ambient;
    /// <summary>vt+0x24 00495E30: byte +0x1C.</summary>
    public virtual void SetFogEnable(bool on) => FogEnabled = on;
    /// <summary>vt+0x28 00495E50.</summary>
    public virtual bool GetFogEnable() => FogEnabled;
    /// <summary>vt+0x2C 00495E70: +0x20..+0x28.</summary>
    public virtual void SetFogColor(Vector3 colour) => FogColor = colour;
    /// <summary>vt+0x30 00495EA0.</summary>
    public virtual Vector3 GetFogColor() => FogColor;
    /// <summary>vt+0x34 00495EC0: +0x2C / +0x30.</summary>
    public virtual void SetFogRange(float start, float end) { FogStart = start; FogEnd = end; }
    /// <summary>vt+0x38 00495EF0.</summary>
    public virtual void GetFogRange(out float start, out float end) { start = FogStart; end = FogEnd; }

    /// <summary>vt+0x0C Add_Render_Object 00965D80: obj vt+0x58 (the scene field; an HLOD recurses), the head insert 009D1040
    /// into the render list, and the added reference only when that linked it anew (CMP AL,1; JNZ over the INC): what is in the
    /// scene already is not counted again.</summary>
    public virtual void AddRenderObject(EnbRenderObjClass obj)
    {
        obj.SetSceneField(this);
        if (RenderList.AddHead(obj)) obj.RefCount++;
    }

    /// <summary>vt+0x3C Register 00965E00: type 0 into the update list (009D1040, head), 1 into the light list (009D1160,
    /// tail), 2 into the release list (head); when the insert links it anew, the object's reference count (+4) goes up.</summary>
    public virtual void Register(object obj, int type)
    {
        switch (type)
        {
            case 0: if (UpdateList.AddHead((EnbRenderObjClass)obj)) ((EnbRenderObjClass)obj).RefCount++; break;
            case 1: if (LightList.AddTail((EnbLightClass)obj)) ((EnbLightClass)obj).RefCount++; break;
            case 2: if (ReleaseList.AddHead((EnbRenderObjClass)obj)) ((EnbRenderObjClass)obj).RefCount++; break;
        }
    }

    /// <summary>vt+0x40 Unregister 00965E90(obj, type): type 0 update, 1 light, 2 release list: Remove 009D13A0, and when it
    /// was linked the reference -1 (vt+0 at 0, the scalar delete). Other types do
    /// nothing.</summary>
    public virtual void Unregister(object obj, int type)
    {
        switch (type)
        {
            case 0: if (UpdateList.Remove((EnbRenderObjClass)obj)) ((EnbRenderObjClass)obj).ReleaseRef(); break;
            case 1: if (LightList.Remove((EnbLightClass)obj)) ((EnbLightClass)obj).ReleaseRef(); break;
            case 2: if (ReleaseList.Remove((EnbRenderObjClass)obj)) ((EnbRenderObjClass)obj).ReleaseRef(); break;
        }
    }

    /// <summary>vt+0x64 EnbSimpleSceneCheckVisibility 00965F40(camera): per render-list object, a force-visible one
    /// (vt+0x190) is made visible (vt+0x17C); any other is sphere-culled (vt+0xF0, CameraUpdateProjection 00944EB0, 008E1FB0
    /// on the camera's frustum +0xC8) and made visible unless outside (overlap counts as visible); then a really visible one (vt+0x170) without flags bit 0x8000
    /// prepares its LOD (vt+0x104). Then the checked byte +0x34 = 1.</summary>
    public virtual void CheckVisibility(EnbCameraClass camera)
    {
        foreach (var obj in RenderList)
        {
            if (RestsAfterFaults?.Invoke(obj, false) == true) continue;
            try
            {
                if (!obj.IsForceVisible())
                {
                    var sphere = obj.GetBoundingSphere();
                    camera.UpdateProjection();
                    obj.SetVisible(camera.Frustum.TestSphere(sphere) != 1);
                }
                else obj.SetVisible(true);
                if (obj.IsReallyVisible() && (obj.Bits & EnbRenderObjBits.NoLodPrepare) == 0) obj.PrepareLod(camera);
            }
            catch (Exception fault) when (TakesFault?.Invoke(this, obj, fault, false) == true) { obj.SetVisible(false); }      // not drawn either
        }
        VisibilityChecked = true;
    }

    /// <summary>vt+0x50 EnbSimpleSceneRender 009661C0 (Customized_Render; retail reaches the DX8 wrapper as a global, the
    /// port passes it): Visibility_Check (vt+0x64) when the checked byte +0x34 is 0, then +0x34 = 0; On_Frame_Update
    /// (vt+0x2C) over the update list +0x50; the scene lights (the light list +0x68); then each really visible (vt+0x170)
    /// object of the render list, through its render hook +0x88 (vt+4 before, vt+8 after) when it has one, renders
    /// (vt+0x24).</summary>
    public virtual void CustomizedRender(ref EnbRenderInfoClass rinfo, EnbDX8Wrapper dx8)
    {
        if (!VisibilityChecked) CheckVisibility(rinfo.Camera);
        VisibilityChecked = false;
        foreach (var obj in UpdateList) obj.OnFrameUpdate();
        dx8.SetSceneLights(LightList);
        foreach (var obj in RenderList)
        {
            if (!obj.IsReallyVisible()) continue;
            if (RestsAfterFaults?.Invoke(obj, false) == true) continue;
            var (passes, overflow, depth) = (rinfo.PassCount, rinfo.PassOverflow, rinfo.OverrideDepth);
            try
            {
                if (obj.Hook is { } hook)
                {
                    if (hook.PreRender(obj, ref rinfo)) obj.Render(ref rinfo);
                    hook.PostRender(obj, ref rinfo);
                }
                else obj.Render(ref rinfo);
                WasDrawn?.Invoke(obj, false);
            }
            catch (Exception fault) when (TakesFault?.Invoke(this, obj, fault, false) == true) { rinfo.PopTo(passes, overflow, depth); }
        }
    }

    /// <summary>vt+0x54 Pre_Render 00495F20: nothing.</summary>
    public virtual void PreRender() { }

    /// <summary>vt+0x58 ProcessReleaseList 009662E0: each release-list object in walk order is removed by its container
    /// (vt+0x48, then container vt+0x6C) or, without one, from the scene (vt+0x38); then the list is popped (009D1430) and
    /// each popped object's reference count goes down (vt+0 at 0).</summary>
    public virtual void ProcessReleaseList()
    {
        foreach (var obj in ReleaseList)
        {
            if (obj.GetContainer() is { } container) container.RemoveSubObject(obj);
            else obj.RemoveFromScene();
        }
        while (ReleaseList.PopFirst() is { } popped) popped.ReleaseRef();
    }

    /// <summary>vt+0x60 Remove-all 00965D40: while the render list pops an object (009D1430), its scene field is cleared
    /// (vt+0x5C) and its reference count goes down.</summary>
    public virtual void RemoveAllRenderObjects()
    {
        while (RenderList.PopFirst() is { } obj)
        {
            obj.ClearSceneField(this);
            obj.ReleaseRef();
        }
    }

    /// <summary>00965460(scene, rinfo), once per view after WW3DRenderScene stored the camera (00C07634): Pre_Render
    /// (vt+0x54); the fog-on byte and colour (00C00654 / 00C00658) and the fog range (RS 0x24 / 0x25); polygon mode +0x18
    /// 0 walks once (vt+0x50). Any other mode: the textures-on flag 00BB9660 kept, RS 0x2F (z bias) 0 inline as 0047F300,
    /// the walk; mode 1 / 2 (read after the walk) then: mode 2 clears the target only (00924CC0(1, 0, black, 1.0, 0)),
    /// textures off (00918D70(0)), RS 8 (fill) 2 and RS 0x2F 7, the walk again; every non-zero mode ends with
    /// 00918D70(the kept flag). Then the release list (vt+0x58).</summary>
    public void Render(ref EnbRenderInfoClass rinfo, EnbDX8Wrapper dx8)
    {
        PreRender();
        dx8.SetSceneFogColor(FogEnabled, FogColor);
        dx8.SetSceneFog(FogStart, FogEnd);
        if (PolygonMode == 0)
        {
            CustomizedRender(ref rinfo, dx8);
            ProcessReleaseList();
            return;
        }
        bool textures = dx8.TexturesEnabled;
        dx8.SetRenderState(0x2F, 0);
        CustomizedRender(ref rinfo, dx8);
        if (PolygonMode == 1 || PolygonMode == 2)
        {
            if (PolygonMode == 2) dx8.Clear(true, false, System.Numerics.Vector3.Zero, 1.0f, 0);
            dx8.TexturesEnabled = false;
            dx8.SetRenderState(8, 2);
            dx8.SetRenderState(0x2F, 7);
            CustomizedRender(ref rinfo, dx8);
        }
        dx8.TexturesEnabled = textures;
        ProcessReleaseList();
    }

    /// <summary>vt+0x10 Remove_Render_Object 00965DC0: obj vt+0x5C (the scene field cleared); unlinked from the render
    /// list (009D13A0); when it was linked, its reference count goes down (vt+0 at 0).</summary>
    public virtual void RemoveRenderObject(EnbRenderObjClass obj)
    {
        obj.ClearSceneField(this);
        if (RenderList.Remove(obj)) obj.ReleaseRef();
    }

    /// <summary>vt+4 00965A90, in its order: while the render list (+0x38) pops an object (009D1430), its scene field is
    /// cleared (vt+0x5C) and it is released; then the release list (+0x80), the light list (+0x68) and the update list
    /// (+0x50) each pop and release every object and are destroyed (009D0FE0); last the render list is destroyed.</summary>
    protected override void Destruct()
    {
        while (RenderList.PopFirst() is { } obj)
        {
            obj.ClearSceneField(this);
            obj.ReleaseRef();
        }
        while (ReleaseList.PopFirst() is { } released) released.ReleaseRef();
        while (LightList.PopFirst() is { } light) light.ReleaseRef();
        while (UpdateList.PopFirst() is { } updated) updated.ReleaseRef();
    }

    /// <summary>vt+0x44 Compute_Point_Visibility = 00966010(rinfo, point) (vtable 00B120FC +0x44): a
    /// RayCollisionTestClass on the stack: the result StartBad 0, Fraction 1.0f, normal 0, surface type 0, no contact
    /// request; the mask 4, no collided object, byte +0x40 0; its LineSeg (00966160 copies the local one) from the
    /// camera's translation (00941E60 on rinfo +0: Validate_Transform, then the translation) P0 to the point P1, in the
    /// asm's x87 order: DP = P1 - P0 per axis (x, y, z), the direction DP normalised by 004481E0, the length
    /// FSQRT((dz*dz + dy*dy) + dx*dx) stored as float. Every object of the render list (+0x38, walked from +0x40) casts
    /// it (vt+0xD0, no early out). 1.0f when the fraction still equals 1.0f (FCOMP, TEST AH,0x40: unordered too), else
    /// 0.0f.</summary>
    public virtual float ComputePointVisibility(ref EnbRenderInfoClass rinfo, Vector3 point)
    {
        var camera = rinfo.Camera;
        camera.ValidateTransform();
        var p0 = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        float dx = point.X - p0.X;
        float dy = point.Y - p0.Y;
        float dz = point.Z - p0.Z;
        var direction = EnbFrustumClass.Normalize(new Vector3(dx, dy, dz));
        float sum = dz * dz + dy * dy;
        sum = sum + dx * dx;
        float length = MathF.Sqrt(sum);
        var test = new EnbRayCollisionTest
        {
            Result = new EnbCastResultStruct { Fraction = 1f },
            CollisionType = 4,
            Ray = new EnbLineSegClass { P0 = p0, P1 = point, Delta = new Vector3(dx, dy, dz), Direction = direction, Length = length },
        };
        foreach (var obj in RenderList) obj.CastRay(ref test);
        float fraction = test.Result.Fraction;
        return fraction == 1f || float.IsNaN(fraction) ? 1f : 0f;
    }
}
