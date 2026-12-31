using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>DazzleRenderObjClass (0xFC bytes; Class_ID 0x20; vtables 00B123BC / 00B123A8 at +8 / 00B123A4 at +0x10;
/// constructor 0096B9D0 over a dazzle type index, made by the prototype's create 0096ED00, copy constructor 0096BCE0,
/// destructor 0096BAD0). Its Render (vt+0x24 0096BFC0) works out the screen position, the intensity and the size and
/// queues the object on the active dazzle layer C0752C, which 0096EB60 draws later.</summary>
public sealed class EnbDazzleRenderObjClass : EnbRenderObjClass
{
    /// <summary>BBB34C: dazzles are rendered (1 at start).</summary>
    public static bool RenderingEnabled = true;
    /// <summary>PTR 00BBB348: the visibility handler; SetGlobalProviderOrDefault 0096B9B0 installs one or the default
    /// C074F0 (vtable 00B12394).</summary>
    public static IEnbDazzleVisibilityHandler VisibilityHandler = EnbDazzleVisibilityClass.Default;

    /// <summary>+0x8C: the next dazzle on the layer list of this type.</summary>
    public EnbDazzleRenderObjClass? NextOnLayer;
    /// <summary>+0x90: the dazzle type index (C07504).</summary>
    public uint Type;
    /// <summary>+0x94: the dazzle intensity (smoothed by HistoryWeight while not visible).</summary>
    public float Intensity;
    /// <summary>+0x98: the dazzle size.</summary>
    public float Size;
    /// <summary>+0x9C: the halo intensity (not written by the constructors; 1.0 then the type's vt+4 each Render).</summary>
    public float HaloIntensity;
    /// <summary>+0xA0: the squared distance from the camera.</summary>
    public float DistanceSquared;
    /// <summary>+0xA4..+0xB0: the position through the view and then the projection, divided by w (w = 1).</summary>
    public Vector4 ProjectedPosition;
    /// <summary>+0xB4..+0xBC: the projected x, y, z again (what 0096C890 draws at).</summary>
    public Vector3 ScreenPosition;
    /// <summary>+0xC0..+0xC8: the type's DazzleDirection through the transform's 3x3 (Set_Transform 0096E270).</summary>
    public Vector3 WorldDirection;
    /// <summary>+0xCC..+0xD4: the dazzle colour scale (1, 1, 1).</summary>
    public Vector3 DazzleColorScale = new(1f, 1f, 1f);
    /// <summary>+0xD8..+0xE0: the halo colour scale (1, 1, 1).</summary>
    public Vector3 HaloColorScale = new(1f, 1f, 1f);
    /// <summary>+0xE4: the lens-flare intensity scale (1.0).</summary>
    public float LensflareIntensity = 1f;
    /// <summary>+0xE8: the size scale (1.0).</summary>
    public float DazzleScale = 1f;
    /// <summary>+0xEC: the visibility the handler returned (0 when culled).</summary>
    public float Visibility;
    /// <summary>+0xF0: queued on the layer this frame.</summary>
    public bool OnLayer;
    /// <summary>+0xF4: the type's radius (+0xB8), or 0 without a type.</summary>
    public float Radius;
    /// <summary>+0xF8: the sync time (BFAE3C) at construction.</summary>
    public uint CreationTime;

    /// <summary>0096B9D0(type): base 00941880; +0x8C null, +0x90 = type, +0x94 / +0x98 = 0, the colour and intensity
    /// scales 1.0, +0xEC = 0, +0xF0 = 0; +0xF4 = the type's +0xB8 when the table and its entry exist, else 0; +0xF8 =
    /// BFAE3C.</summary>
    public EnbDazzleRenderObjClass(uint type)
    {
        Type = type;
        var types = EnbDazzleTables.Types;
        Radius = types.Length != 0 && types[type] is { } t ? t.RadiusCopy : 0f;
        CreationTime = Now();
    }

    // 0096BCE0: +0x90..+0x98 and +0xC0..+0xEC copied, +0xF0 = 0, +0xF4 copied, +0xF8 = BFAE3C. Retail leaves +0x9C..+0xBC
    // as the allocation had them; here they start at 0.
    private EnbDazzleRenderObjClass(EnbDazzleRenderObjClass source)
    {
        Type = source.Type;
        Intensity = source.Intensity;
        Size = source.Size;
        WorldDirection = source.WorldDirection;
        DazzleColorScale = source.DazzleColorScale;
        HaloColorScale = source.HaloColorScale;
        LensflareIntensity = source.LensflareIntensity;
        DazzleScale = source.DazzleScale;
        Visibility = source.Visibility;
        OnLayer = false;
        Radius = source.Radius;
        CreationTime = Now();
    }

    private static uint Now() => EnbW3DAssetManager.Instance?.Dx8?.TextureClock ?? 0;
    private static uint Previous() => EnbW3DAssetManager.Instance?.Dx8?.PreviousTextureClock ?? 0;

    /// <summary>vt+0xC = 0096BAA0: 0x20.</summary>
    public override int GetClassId() => 0x20;

    /// <summary>vt+8 = 0096BF90: a new 0xFC object by 0096BCE0.</summary>
    public override EnbRenderObjClass Clone() => new EnbDazzleRenderObjClass(this);

    /// <summary>vt+0x164 Scale = 0096BAB0 (00B123BC +0x164): +0xE8 = scale * +0xE8 (FLD the argument, FMUL, FSTP).</summary>
    public override void Scale(float scale) => DazzleScale = scale * DazzleScale;

    /// <summary>vt+0xF8 = 0096BEC0: centre 0, radius +0xF4 * +0xE8.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        sphere.Center = Vector3.Zero;
        sphere.Radius = Radius * DazzleScale;
    }

    /// <summary>vt+0xFC = 0096BEE0: centre 0, extent +0xE8 * +0xF4 on each axis.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        float e = DazzleScale * Radius;
        box.Center = Vector3.Zero;
        box.Extent = new Vector3(e, e, e);
    }

    /// <summary>vt+0x50 = 0096E270: the base 00941C20, then with a type in range, +0xC0.. = the 3x3 times the type's
    /// DazzleDirection, each row as (m[2] * d.z + m[1] * d.y) + m[0] * d.x.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        if (Type >= EnbDazzleTables.TypeCount) return;
        var d = EnbDazzleTables.Types[Type]!.DazzleDirection;
        WorldDirection = new Vector3(
            m.M13 * d.Z + m.M12 * d.Y + m.M11 * d.X,
            m.M23 * d.Z + m.M22 * d.Y + m.M21 * d.X,
            m.M33 * d.Z + m.M32 * d.Y + m.M31 * d.X);
    }

    /// <summary>vt+0x24 = Render 0096BFC0 (asm 0096BFC0..0096C87E).</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (!IsNotHiddenAtAll() || !RenderingEnabled || (EnbW3DAssetManager.Instance?.Dx8?.RenderTargetSet ?? false))
        {
            Visibility = 0f;
            return;
        }
        var type = EnbDazzleTables.Types[Type]!;
        bool visible = true;
        float sizeOut = 0f; // [ESP+0xBC]: the elapsed time's low dword when the blink test ran (see below)
        if (type.BlinkPeriod > 0f)
        {
            uint elapsed = Now() - CreationTime;
            sizeOut = BitConverter.UInt32BitsToSingle(elapsed);
            // FILD qword (zero extended) * 0.001f (00AEDC40), rounded once; fmod (_CIfmod 00A26E5A) by BlinkPeriod.
            float t = EnbX87.MulU32(elapsed, 0.001f);
            double phase = EnbX87.CrtFmod(t, type.BlinkPeriod); // 0096C06C CALL 00A26E5A, FCOMP BlinkOnTime
            if (phase > type.BlinkOnTime) visible = false;
        }
        Visibility = 1f;
        if (visible)
            RenderVisible(ref rinfo, type, ref sizeOut);
        else
            Visibility = 0f;
        // asm 0096C7ED: queue once on the active layer.
        if ((Intensity > 0f || HaloIntensity > 0f) && !OnLayer && EnbDazzleLayer.Active is { } layer
            && Type < EnbDazzleTables.TypeCount)
        {
            NextOnLayer = layer.Lists[Type];
            layer.Lists[Type] = this;
            OnLayer = true;
            RefCount++;
        }
    }

    private void RenderVisible(ref EnbRenderInfoClass rinfo, EnbDazzleTypeClass type, ref float sizeOut)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        // The view as a Matrix4 (the D3D cache 00BFFE8C transposed), identity while dirty 0x80000.
        Matrix4x4 v = (dx8.Dirty & (EnbDX8DirtyMask)0x80000) != 0 ? Matrix4x4.Identity : Matrix4x4.Transpose(dx8.View);
        // The projection from the device (vt+0x98, EnbDX8CallCount + 1), transposed likewise.
        Matrix4x4 p = Matrix4x4.Transpose(dx8.GetDeviceTransform(3));
        // 00941E60 on the camera: Validate_Transform, then the translation.
        var camera = rinfo.Camera;
        camera.ValidateTransform();
        var c = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        // The camera's view direction: the view row 2 negated.
        var cameraDir = new Vector3(-v.M31, -v.M32, -v.M33);
        ValidateTransform();
        var d = new Vector3(Transform.M14, Transform.M24, Transform.M34);
        // The view: each row ((x * m0 + m2 * z) + m1 * y) + m3.
        float vx = d.X * v.M11 + v.M13 * d.Z + v.M12 * d.Y + v.M14;
        float vy = d.X * v.M21 + v.M23 * d.Z + v.M22 * d.Y + v.M24;
        float vz = d.X * v.M31 + v.M33 * d.Z + v.M32 * d.Y + v.M34;
        float vw = d.X * v.M41 + v.M43 * d.Z + v.M42 * d.Y + v.M44;
        // The projection: each row ((m1 * y + m0 * x) + m3 * w) + m2 * z.
        float px = p.M12 * vy + p.M11 * vx + p.M14 * vw + p.M13 * vz;
        float py = p.M22 * vy + p.M21 * vx + p.M24 * vw + p.M23 * vz;
        float pz = p.M32 * vy + p.M31 * vx + p.M34 * vw + p.M33 * vz;
        float pw = p.M42 * vy + p.M41 * vx + p.M44 * vw + p.M43 * vz;
        px /= pw;
        py /= pw;
        pz /= pw;
        ProjectedPosition = new Vector4(px, py, pz, 1f);
        ScreenPosition = new Vector3(px, py, pz);
        // The direction to the camera, its squared length ((x^2 + z^2) + y^2), normalized by 00447C40 when non-zero.
        float dx = c.X - d.X, dy = c.Y - d.Y, dz = c.Z - d.Z;
        float dist2 = dx * dx + dz * dz + dy * dy;
        DistanceSquared = dist2;
        var dir = new Vector3(dx, dy, dz);
        if (dist2 != 0f)
        {
            float r = EnbCollisionMath.InvSqrt(dist2);
            dir = new Vector3(r * dx, r * dy, r * dz);
        }
        HaloIntensity = 1f;
        float intensity = 0f;
        type.ComputeIntensities(ref intensity, ref sizeOut, ref HaloIntensity, cameraDir, WorldDirection, dir, dist2);
        // pow(HistoryWeight, frames since the last sync, at least 1): 0096C71E FLD +0x88, FILD qword (the count zero
        // extended), CALL _CIpow 00A27C90, FSTP float.
        uint frames = Now() - Previous();
        if (frames == 0) frames = 1;
        float weight = EnbX87.CrtPow(type.HistoryWeight, frames);
        if (intensity > 0f)
        {
            Visibility = VisibilityHandler.ComputeDazzleVisibility(ref rinfo, this, d);
            intensity = Visibility * intensity;
        }
        else
        {
            Visibility = 0f;
        }
        if (Visibility == 0f || float.IsNaN(Visibility))
        {
            float keep = 1f - weight;
            float i = weight * Intensity + keep * intensity;
            Intensity = i;
            if (!(i >= 0.05f)) Intensity = 0f; // 00AE9AE4
            Size = weight * Size + keep * sizeOut;
        }
        else
        {
            Intensity = intensity;
            Size = sizeOut;
        }
    }
}

/// <summary>The dazzle visibility handler (PTR 00BBB348): vt+0 gives the visibility of a dazzle at a point.</summary>
public interface IEnbDazzleVisibilityHandler
{
    float ComputeDazzleVisibility(ref EnbRenderInfoClass rinfo, EnbDazzleRenderObjClass dazzle, Vector3 point);
}

/// <summary>The default handler C074F0 (vtable 00B12394, set by the static initializer 00969FF0).</summary>
public sealed class EnbDazzleVisibilityClass : IEnbDazzleVisibilityHandler
{
    public static readonly EnbDazzleVisibilityClass Default = new();

    /// <summary>0096EC80: the dazzle's scene (vt+0x3C), else up the containers (vt+0x48) to the first with a scene; with
    /// one, the scene's Compute_Point_Visibility (vt+0x44) FSTP float, then that scene's reference from vt+0x3C released
    /// (0096ECCD); with none, 1.0. A null scene takes no reference, so only the scene used is released.</summary>
    public float ComputeDazzleVisibility(ref EnbRenderInfoClass rinfo, EnbDazzleRenderObjClass dazzle, Vector3 point)
    {
        IEnbSceneClass? scene = dazzle.GetScene();
        EnbRenderObjClass? container = dazzle.GetContainer();
        while (true)
        {
            if (scene is not null)
            {
                float visibility = scene.ComputePointVisibility(ref rinfo, point);
                scene.ReleaseRef();
                return visibility;
            }
            if (container is null) break;
            scene = container.GetScene();
            container = container.GetContainer();
        }
        return 1f;
    }

    /// <summary>SetGlobalProviderOrDefault 0096B9B0: the handler, or the default for null.</summary>
    public static void SetGlobalProviderOrDefault(IEnbDazzleVisibilityHandler? handler)
        => EnbDazzleRenderObjClass.VisibilityHandler = handler ?? Default;
}

/// <summary>DazzleLayerClass (8 bytes: vtable 00B12590, +4 the per-type list heads; constructor 0096EAA0), the MainView
/// +0x124 layer; RendererSetActiveScene 0096BF80 makes one the active layer C0752C that dazzles queue on.</summary>
public sealed class EnbDazzleLayer
{
    /// <summary>C0752C: the active layer (0096BF80).</summary>
    public static EnbDazzleLayer? Active;

    /// <summary>+4: one list head per dazzle type (C07510 entries at construction; null with no type).</summary>
    public readonly EnbDazzleRenderObjClass?[] Lists;

    /// <summary>0096EAA0: +4 null, then with C07510 != 0 an array of C07510 null heads.</summary>
    public EnbDazzleLayer() => Lists = new EnbDazzleRenderObjClass?[EnbDazzleTables.TypeCount];

    /// <summary>RendererSetActiveScene 0096BF80.</summary>
    public static void SetActive(EnbDazzleLayer? layer) => Active = layer;

    /// <summary>0096EAF0: every type's list as vt+4 clears it (the array then freed).</summary>
    public void Destruct()
    {
        for (uint type = 0; type < EnbDazzleTables.TypeCount; type++) ClearVisible(type);
    }

    /// <summary>vt+0 = 0096EC00: the number of dazzles queued for the type (0 for a type out of range).</summary>
    public int GetVisibleCount(uint type)
    {
        if (type >= EnbDazzleTables.TypeCount) return 0;
        int count = 0;
        for (var d = Lists[type]; d is not null; d = d.NextOnLayer) count++;
        return count;
    }

    /// <summary>vt+4 = 0096EC30: for a type in range, each queued dazzle's reference released and its +0xF0 cleared,
    /// then the head cleared.</summary>
    public void ClearVisible(uint type)
    {
        if (type >= EnbDazzleTables.TypeCount) return;
        for (var d = Lists[type]; d is not null; d = d.NextOnLayer)
        {
            d.ReleaseRef();
            d.OnLayer = false;
        }
        Lists[type] = null;
    }
}
