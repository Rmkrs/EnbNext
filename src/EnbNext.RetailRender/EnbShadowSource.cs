namespace EnbNext.RetailRender;

/// <summary>The shadow definition the shadow source holds at +0x18 (0x1C, vtable 00AEA814, reference counted, +0x04): +0x0A
/// additive (else multiplicative), +0x0C the intensity, +0x18 the texture size; the game scene's 00495280 makes one with
/// +0x08 = 1, +0x09 / +0x0A = 0, 0.75f, +0x10 = 0, +0x14 = 3000.0f, 0x40.</summary>
public sealed class EnbShadowDefinition : EnbRefCountClass
{
    /// <summary>byte +0x08.</summary>
    public bool Byte08;
    /// <summary>byte +0x09.</summary>
    public bool Byte09;
    /// <summary>+0x10.</summary>
    public float Float10;
    /// <summary>+0x14.</summary>
    public float Float14;
    /// <summary>byte +0x0A.</summary>
    public bool Additive;
    /// <summary>+0x0C.</summary>
    public float Intensity;
    /// <summary>+0x18.</summary>
    public int TextureSize;
}

/// <summary>The shadow source (0x24; constructor 0045D9E0, vtable 00AE80B0 with the multi-list object's 00AE80AC at +8;
/// destructor body 0045DAE0, scalar deleting destructor 0045DAB0) 00462470 puts at the RSL render object's +0xC8: +0x04
/// the reference count, +0x08 the multi-list object (+0x0C its head), byte +0x11 bit 7 of the object's scene flags, +0x14
/// its TexProject, +0x18 the definition, +0x1C the projector manager, +0x20 the render object.</summary>
public sealed class EnbShadowSource : EnbRefCountClass, IEnbMultiListObject
{
    /// <summary>MultiListObjectClass +4: the head of this object's multi-list node chain.</summary>
    public EnbMultiListNode? MultiListHead { get; set; }

    /// <summary>byte +0x11.</summary>
    public bool SceneFlag80;
    /// <summary>+0x14 (counted at its +0xD0): the shadow TexProject 00493D80 makes, or the plain static one of
    /// 00493620.</summary>
    public EnbTexProjectClass? TexProject;
    /// <summary>+0x18.</summary>
    public EnbShadowDefinition? Definition;
    /// <summary>+0x1C.</summary>
    public EnbTextureProjectorManager? Manager;
    /// <summary>+0x20.</summary>
    public EnbRslRenderObjClass Owner;

    /// <summary>0045D9E0(object, definition, manager), in its order: +0x04 = 1, +0x0C = 0, byte +0x11 = object +0x8C
    /// &gt;&gt; 7, +0x1C = manager, +0x14 / +0x18 = 0; the definition referenced and stored; +0x20 = object; then
    /// 00493D80.</summary>
    public EnbShadowSource(EnbRslRenderObjClass owner, EnbShadowDefinition? definition, EnbTextureProjectorManager? manager)
    {
        SceneFlag80 = (owner.SceneFlags >> 7) != 0;
        Manager = manager;
        TexProject = null;
        Definition = null;
        definition?.AddRef();
        Definition = definition;
        Owner = owner;
        UpdateTexProject();
    }

    /// <summary>00493D80: with a definition: a new 0x144 shadow TexProject (0093CEE0, +0x13C = this, +0x140 = 0);
    /// 0093D1B0(definition +0x0C, true), 0093D230(true), 0093D280(false), 0093D120(definition +0x18); 0093D2E0 or, with
    /// definition +0x0A, 0093D4D0; then the render target 00498120(size, size): none -&gt; the manager's shadow blob
    /// (loaded on the first need) referenced, 0093D670 on it and released; one -&gt; its +0x5C = 2 and 0093E020(target,
    /// null). 0093D280(true); the old +0x14 released (its +0xD0), the new one referenced and stored and its construction
    /// reference released; the render target released.</summary>
    public void UpdateTexProject()
    {
        if (Definition is null) return;
        var project = new EnbShadowTexProjectClass(this);
        var size = Definition.TextureSize;
        project.SetIntensity(Definition.Intensity, true);
        project.SetPerspective(true);
        project.SetGradient(false);
        project.SetTextureSize(size);
        if (!Definition.Additive) project.ConfigureMultiplicative();
        else project.ConfigureAdditive();
        var target = CreateShadowRenderTarget(size, size);
        if (target is null)
        {
            var blob = Manager!.GetShadowBlobTexture();
            blob.AddRef();
            project.SetTexture(blob);
            blob.ReleaseRef();
        }
        else
        {
            target.MagFilter = 2;
            project.SetRenderTarget(target, null);
        }
        project.SetGradient(true);
        TexProject?.ReleaseRef();
        project.AddRef();
        TexProject = project;
        project.ReleaseRef();
        target?.ReleaseRef();
    }

    /// <summary>00498120(w, h): the format by the caps' render-target bytes: +0x103 -&gt; 8, else +0xFF -&gt; 4, else
    /// +0x102 -&gt; 7, else +0x100 ? 5 : 0; then 00926790(w, h, format).</summary>
    public static EnbTextureClass? CreateShadowRenderTarget(int width, int height)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        var caps = dx8.Caps!;
        int format;
        if (caps.RenderTargetFormats[8]) format = 8;
        else if (caps.RenderTargetFormats[4]) format = 4;
        else if (caps.RenderTargetFormats[7]) format = 7;
        else format = caps.RenderTargetFormats[5] ? 5 : 0;
        return CreateRenderTarget(dx8, width, height, format);
    }

    /// <summary>00926790(w, h, format) (cdecl): EnbDX8CallCount + 1; format 0: the device's display mode (vt+0x20 into a stack
    /// D3DDISPLAYMODE), EnbDX8CallCount + 1, format = 00995980(its Format). No render-target support for the format (caps
    /// DAT_00C006A0 +0xFB + format clear): null. Else the side n (<see cref="EnbDX8Wrapper.RenderTargetSide"/>);
    /// AllocateMemory(0x6C) and 0094B240(n, n, format, 1 level, pool 0, render target). Its texture (+0x34) set: returned; else
    /// released (+4 - 1, vt+0 at 0) and null.</summary>
    public static EnbTextureClass? CreateRenderTarget(EnbDX8Wrapper dx8, int width, int height, int format)
    {
        dx8.CountDeviceCall();
        if (format == 0)
        {
            uint displayFormat = dx8.Device.GetDisplayModeFormat();
            dx8.CountDeviceCall();
            format = EnbDX8Wrapper.FromD3DFormat(displayFormat);
        }
        if (!dx8.Caps!.RenderTargetFormats[format]) return null;
        int n = dx8.RenderTargetSide(width, height);
        var texture = EnbTextureClass.CreateBlank(dx8, n, n, format, 1, 0, true);
        if (texture.Surface is not null) return texture;
        texture.ReleaseRef();
        return null;
    }

    /// <summary>vt+8 0045DBB0 (thunk 0040727F): the render object's (+0x20) current state (+0xB4), null without one;
    /// else that state's vt+0x20 (a tail jump: no reference taken).</summary>
    public EnbRenderObjClass? GetRenderObject() => Owner.CurrentState?.GetRenderObj();

    /// <summary>vt+0xC 0045DBE0 (thunk 0040137F): the render object's (+0x20) vt+0x4C (Validate_Transform), then its
    /// transform (+0x1C..+0x48) copied out.</summary>
    public EnbMatrix3D GetTransform()
    {
        Owner.ValidateTransform();
        return Owner.Transform;
    }

    /// <summary>vt+0x10 0045DC60 (thunk 00417CFB): the render object (+0x20); 00493620 uses it as the static shadow
    /// cache's type id.</summary>
    public EnbRenderObjClass GetTypeId() => Owner;

    /// <summary>00493FE0 (thunk 0040CC11), from the object's Validate_Transform: the light direction read from the manager
    /// (+0x1C) +0x38..+0x40 (the "set_vector != NULL" assert on a stack address is never taken); the "ProjectionDef" (+0x18,
    /// line 0x30E) and "Projection" (+0x14, line 0x30F) asserts, reported; 0093DB90 on the TexProject with this source's vt+8
    /// object, that direction and -1.0f for znear and zfar (not given); then, when the TexProject's cullable is in a system
    /// (008C8E60), the system's vt+0x14 (re-cull) once more on it.</summary>
    public void UpdateProjection()
    {
        var manager = Manager!;
        var direction = new System.Numerics.Vector3(BitConverter.UInt32BitsToSingle(manager.Word38), BitConverter.UInt32BitsToSingle(manager.Word3C), manager.Float40);
        if (Definition is null) EnbRetailReport.ReportAssertionFailure(0x00B72408, 0x00B721EC, 0x30E);
        if (TexProject is null) EnbRetailReport.ReportAssertionFailure(0x00B723F8, 0x00B721EC, 0x30F);
        var project = TexProject!;
        project.ComputeOrthoProjection(GetRenderObject(), direction, -1f, -1f);
        project.CullLink?.System?.UpdateCulling(project);
    }

    /// <summary>vt+4 0045DAB0 over 0045DAE0: the TexProject (+0x14) released at its +0xD0, the definition (+0x18)
    /// released, the multi-list object unlinked (009D0F50).</summary>
    protected override void Destruct()
    {
        TexProject?.ReleaseRef();
        Definition?.ReleaseRef();
        EnbMultiListObject.UnlinkAll(this);
    }
}

/// <summary>The shadow source's TexProject (0x144, vtable 00AEA764, the cullable's 00AEA758 at +0xCC, the multi-list
/// object's 00AEA754 at +0xF4; scalar deleting destructor 00494150 over 0093D060): +0x13C the shadow source, byte
/// +0x140 (0).</summary>
public sealed class EnbShadowTexProjectClass : EnbTexProjectClass
{
    /// <summary>+0x13C.</summary>
    public EnbShadowSource Source;
    /// <summary>byte +0x140.</summary>
    public bool Byte140;

    /// <summary>vt+0x1C 00494410: the source's vt+0x10 0045DC60 (+0x20, the render object).</summary>
    public override EnbRenderObjClass? GetOwnerObject() => Source.Owner;

    /// <summary>vt+0x18 004941A0: without +0x140: with the source's byte +0x11 the blob path: the source's manager (+0x1C) loads its
    /// blob on the first need ("shadow.tga", +0x64 / +0x68 = 1, the "ShadowBlobTexture != NULL" assert at line 0x13B), the blob is
    /// referenced (+4) and 0093D670 runs on it. Retail keeps that reference for good, one more with every frame; it is released here.
    /// Without +0x11 the shadow render: the manager's shadow camera 00492290 (+0x20: a 900-byte CameraClass, clip planes 0.2 / 500,
    /// fields of view pi/2, viewport 0..1, +0xC4 = 0), a 0x130 render info (009310B0(camera, 1)), the cached shader (C0113C &amp;
    /// 0xFFFFC7F7 | 0x407), the manager's shadow material 00492380 (+0x24) as the cached material, the source's render object (vt+8
    /// 0045DBB0) rendered into the target by 0093DF00, the render info torn down (00931100, nothing), the material released, then the
    /// camera. Then 0093E1E0.</summary>
    public override void PreRender(in EnbMatrix3D cameraTransform)
    {
        if (!Byte140)
        {
            if (!Source.SceneFlag80)
            {
                RenderShadow();
                PreRenderBase(cameraTransform);
                return;
            }
            var manager = Source.Manager!;
            var blob = manager.GetShadowBlobTexture();
            blob.AddRef();
            SetTexture(blob);
            blob.ReleaseRef();
        }
        PreRenderBase(cameraTransform);
    }

    /// <summary>C0113C: the ShaderClass preset 0093B2F0 sets (0x8441B).</summary>
    private static uint ShadowShaderBase => EnbRenderStateEffectPass.ShaderPresets[0];

    /// <summary>004941A0's shadow render, in its order: the source's manager's (+0x1C) shadow camera 00492290 (the
    /// "shadow_cam != NULL" assert at line 0x325); the 0x130 special render info 009310B0(camera, 1) (a frame slot
    /// here); the shader (C0113C &amp; 0xFFFFC7F7) | 0x407 stored with dirty 0x8000 when 00BBB034 is set or it differs;
    /// the manager's shadow material 00492380 as the cached material (on a change: referenced, the old one released,
    /// dirty 0x4000); 0093DF00(the source's vt+8 render object, the info); the info's teardown 00931100 (nothing); the
    /// material released, then the camera.</summary>
    private void RenderShadow()
    {
        var manager = Source.Manager!;
        var camera = manager.GetShadowCamera();
        if (s_shadowDepth == s_shadowFrames.Length) Array.Resize(ref s_shadowFrames, s_shadowDepth + 1);
        var info = s_shadowFrames[s_shadowDepth++] ??= new EnbSpecialRenderInfoFrame();
        try
        {
            info.Construct(camera, 1);
            var dx8 = EnbWW3D.MeshRenderer!.Dx8;
            dx8.SetShader((ShadowShaderBase & 0xFFFFC7F7u) | 0x407u);
            var material = manager.GetShadowMaterial();
            dx8.SetCachedMaterial(material);
            RenderToTarget(Source.GetRenderObject(), ref info.Info);
            material.ReleaseRef();
            camera.ReleaseRef();
        }
        finally
        {
            s_shadowDepth--;
        }
    }

    // The special render info on 004941A0's stack: one slot a call depth, constructed at entry and given up when the call is
    // left, by its return or by unwinding.
    private static EnbSpecialRenderInfoFrame?[] s_shadowFrames = new EnbSpecialRenderInfoFrame?[1];
    private static int s_shadowDepth;

    /// <summary>The construction in 00493D80: 0093CEE0, +0x13C = the source, +0x140 = 0.</summary>
    public EnbShadowTexProjectClass(EnbShadowSource source)
    {
        Source = source;
        Byte140 = false;
    }
}
