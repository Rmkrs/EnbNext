using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>CameraClass (0x384; vtables 00B117D0 / 00B117BC at +8 / 00B117B8 at +0x10), a render object: 00944EB0
/// validates its transform through vt+0x4C. +0x8C projection type, +0x90 / +0x98 viewport min / max, +0xA0 / +0xA8
/// view-plane min / max, +0xB0 aspect, +0xB4 znear, +0xB8 zfar, +0xC4 projection valid, +0xC8 the world frustum.</summary>
public sealed class EnbCameraClass : EnbRenderObjClass
{
    /// <summary>DAT_00B117B0: a double, 0.4363323152065277 (25 degrees); the constructor takes its tangent for the view
    /// plane.</summary>
    public static double DefaultViewAngle = 0.4363323152065277;

    /// <summary>+0x8C: 0 perspective.</summary>
    public int ProjectionType;
    /// <summary>+0x90: the normalized viewport minimum (Get_Screen_Size 00941AF0 reads it).</summary>
    public Vector2 ViewportMin;
    /// <summary>+0x98.</summary>
    public Vector2 ViewportMax;
    /// <summary>+0xA0: the view-plane minimum, what 00944EB0 passes to 008DD7A0.</summary>
    public Vector2 ViewPlaneMin;
    /// <summary>+0xA8.</summary>
    public Vector2 ViewPlaneMax;
    /// <summary>+0xB0.</summary>
    public float AspectRatio;
    /// <summary>+0xB4.</summary>
    public float ZNear;
    /// <summary>+0xB8.</summary>
    public float ZFar;
    /// <summary>+0xBC: the viewport's MinZ (00945440); the constructor 00943B70 writes 0.</summary>
    public float DepthMin;
    /// <summary>+0xC0: the viewport's MaxZ (00945440); the constructor 00943B70 writes 1.0.</summary>
    public float DepthMax = 1f;
    /// <summary>+0xC4: 00944EB0 runs only while this is false.</summary>
    public bool ProjectionValid;

    /// <summary>CameraSetClipPlanes 00945930(znear, zfar) (thiscall, RET 8): +0xC4 = 0, +0xB4 = znear, +0xB8 =
    /// zfar.</summary>
    public void SetClipPlanes(float znear, float zfar)
    {
        ProjectionValid = false;
        ZNear = znear;
        ZFar = zfar;
    }

    /// <summary>CameraGetClipPlanes 00945950(&amp;znear, &amp;zfar): +0xB4 and +0xB8.</summary>
    public void GetClipPlanes(out float znear, out float zfar)
    {
        znear = ZNear;
        zfar = ZFar;
    }
    /// <summary>+0xC8.</summary>
    public EnbFrustumClass Frustum = new();
    /// <summary>+0x1D0: the camera-space frustum (008DD7A0 with the identity).</summary>
    public EnbFrustumClass CameraFrustum = new();
    /// <summary>+0x2D8: the transform's 3x3 rotation, row-major (008C3B20; not an inverse).</summary>
    public float[] Rotation = new float[9];
    /// <summary>+0x2FC..+0x304: the near-plane centre in world space.</summary>
    public Vector3 NearCenter;
    /// <summary>+0x308.</summary>
    public float NearHalfWidth;
    /// <summary>+0x30C.</summary>
    public float NearHalfHeight;
    /// <summary>+0x310: 0.01f.</summary>
    public float Near310;
    /// <summary>+0x314..+0x350: the projection, row-major as stored (M11 = m00, M12 = m01, ...).</summary>
    public Matrix4x4 Projection;
    /// <summary>+0x354: the view matrix, the transform's orthonormal inverse (008C2BD0).</summary>
    public EnbMatrix3D View;

    /// <summary>00943B70: identity transform (00941C20), perspective, viewport (0,0)-(1,1), aspect 4/3, view plane
    /// (-t, -t/a)..(t, t/a) with t = tan(DAT_00B117B0), znear 1, zfar 1000, projection not valid.</summary>
    public EnbCameraClass()
    {
        SetTransform(EnbMatrix3D.Identity);
        ViewportMin = Vector2.Zero;
        ViewportMax = Vector2.One;
        AspectRatio = 4f / 3f;
        // fptan in extended precision; fVar1 = (1.0f / aspect) * tan, both stored as floats.
        double t = Math.Tan(DefaultViewAngle);
        float v = (float)(1.0 / AspectRatio * t);
        ViewPlaneMin = new Vector2((float)-t, -v);
        ViewPlaneMax = new Vector2((float)t, v);
        ZNear = 1f;
        ZFar = 1000f;
        ProjectionValid = false;
    }

    /// <summary>00943E00: the base copy (00941970) and the camera's fields.</summary>
    public EnbCameraClass(EnbCameraClass source) : base(source)
    {
        ProjectionType = source.ProjectionType;
        ViewportMin = source.ViewportMin; ViewportMax = source.ViewportMax;
        ViewPlaneMin = source.ViewPlaneMin; ViewPlaneMax = source.ViewPlaneMax;
        AspectRatio = source.AspectRatio;
        ZNear = source.ZNear; ZFar = source.ZFar;
        DepthMin = source.DepthMin; DepthMax = source.DepthMax;
        ProjectionValid = source.ProjectionValid;
        Frustum = new EnbFrustumClass
        {
            Transform = source.Frustum.Transform,
            Planes = (Vector4[])source.Frustum.Planes.Clone(),
            Corners = (Vector3[])source.Frustum.Corners.Clone(),
            BoundsMin = source.Frustum.BoundsMin,
            BoundsMax = source.Frustum.BoundsMax,
        };
    }

    /// <summary>Camera apply 00945440, once per scene render: CameraUpdateProjection 00944EB0; the viewport from the
    /// render-target size (009178D0 -> 00923B80) and +0x90..+0x9C, truncated (__ftol 00A264EC), MinZ / MaxZ
    /// +0xBC / +0xC0, sent uncached (00924E00); the projection (00945A60); the view +0x354 transposed into the wrapper's
    /// view cache 00BFFE8C (dirty = (dirty &amp; ~0x80000) | 2; ApplyDirtyState sends it only when it differs from the last
    /// sent 00BFB038).</summary>
    public void Apply(EnbDX8Wrapper dx8)
    {
        UpdateProjection();
        dx8.GetRenderTargetResolution(out int targetWidth, out int targetHeight);
        dx8.Device.SetViewport(new EnbDX8Viewport
        {
            X = (uint)(int)(targetWidth * ViewportMin.X),
            Y = (uint)(int)(targetHeight * ViewportMin.Y),
            Width = (uint)(int)((ViewportMax.X - ViewportMin.X) * targetWidth),
            Height = (uint)(int)((ViewportMax.Y - ViewportMin.Y) * targetHeight),
            MinZ = DepthMin,
            MaxZ = DepthMax,
        });
        dx8.CountDeviceCall(); // 00924E00: SetViewport (vt+0xA0), then EnbDX8CallCount + 1 (00924E13)
        SendProjection(dx8);
        dx8.SetViewTransform(new Matrix4x4(
            View.M11, View.M21, View.M31, 0f,
            View.M12, View.M22, View.M32, 0f,
            View.M13, View.M23, View.M33, 0f,
            View.M14, View.M24, View.M34, 1f));
    }

    /// <summary>00945A60: CameraUpdateProjection again; the projection +0x314..+0x350 with D3D's 0..1 depth, in float at
    /// the 24-bit precision control (00945B01..00945B4D): d = zfar +0xB8 - znear +0xB4, k = 1.0 (00AE9AA0) / d, perspective
    /// m[2][2] = -(zfar * k), m[2][3] = -((zfar * znear) * k); orthographic m[2][2] = -k, m[2][3] = -(k * znear), each step
    /// rounded to float in that order; transposed into the D3D cache 00C00570 (_ij = m[j][i]). The z-bias
    /// copy (caps +0x11C == 0) subtracts DAT_00BFAF1C * 0.0625 * ... * _43, and DAT_00BFAF1C has no writer, so the same
    /// matrix goes out. SetTransform(D3DTS_PROJECTION) every time, uncached, and the call count + 1.</summary>
    public void SendProjection(EnbDX8Wrapper dx8)
    {
        UpdateProjection();
        var m = Projection;
        float d = ZFar - ZNear;
        float k = 1f / d;
        if (ProjectionType == 0)
        {
            float zk = ZFar * k;
            m.M33 = -zk;
            float zz = ZFar * ZNear;
            float zzk = zz * k;
            m.M34 = -zzk;
        }
        else
        {
            m.M33 = -k;
            float kn = k * ZNear;
            m.M34 = -kn;
        }
        dx8.Device.SetTransform(3, Matrix4x4.Transpose(m));
        dx8.CountDeviceCall(); // 009457B8 SetTransform (vt+0x94), then EnbDX8CallCount + 1 (009457BE)
    }

    /// <summary>Transform_To_View_Space 00944D20(out, point): 00944EB0, then the view matrix (+0x354)
    /// times the point, x = ((V12 * p.y + V13 * p.z) + V11 * p.x) + V14, y = ((V22 * p.y + V21 * p.x) + V23 * p.z) + V24,
    /// z = ((V32 * p.y + V31 * p.x) + V33 * p.z) + V34 (the point copied first when it is the output).</summary>
    public Vector3 TransformToViewSpace(Vector3 p)
    {
        UpdateProjection();
        var v = View;
        float x = v.M12 * p.Y + v.M13 * p.Z;
        x += v.M11 * p.X;
        x += v.M14;
        float y = v.M22 * p.Y + v.M21 * p.X;
        y += v.M23 * p.Z;
        y += v.M24;
        float z = v.M32 * p.Y + v.M31 * p.X;
        z += v.M33 * p.Z;
        z += v.M34;
        return new Vector3(x, y, z);
    }

    /// <summary>00944890(out, point) (thiscall, RET 8): CameraUpdateProjection 00944EB0; the world point into view space
    /// by the view matrix (+0x354) in the asm's order x = ((V12 * p.y + V13 * p.z) + p.x * V11) + V14, y = ((V22 * p.y +
    /// V21 * p.x) + V23 * p.z) + V24, z = ((V32 * p.y + V31 * p.x) + V33 * p.z) + V34, each stored; a view z above -znear
    /// (+0xB4; FCHS, FCOMP, TEST AH,0x1: unordered too) gives (0, 0, 0) and 2. Else the projection (+0x314) rows x = ((vy
    /// * M12 + vz * M13) + vx * M11) + M14, y = ((vy * M22 + vx * M21) + vz * M23) + M24, z and w as y with rows 3 and 4;
    /// inv = 1.0f / w stored; each row times inv; then the tail of Project 00944AC0: z above 1.0f gives 3, x or y below
    /// -1.0f (unordered included) or above 1.0f gives 1, else 0.</summary>
    public int ProjectWorld(out Vector3 dest, Vector3 p)
    {
        UpdateProjection();
        var v = View;
        float vx = v.M12 * p.Y + v.M13 * p.Z;
        vx += p.X * v.M11;
        vx += v.M14;
        float vy = v.M22 * p.Y + v.M21 * p.X;
        vy += v.M23 * p.Z;
        vy += v.M24;
        float vz = v.M32 * p.Y + v.M31 * p.X;
        vz += v.M33 * p.Z;
        vz += v.M34;
        float limit = -ZNear;
        if (!(limit >= vz))
        {
            dest = Vector3.Zero;
            return 2;
        }
        var m = Projection;
        float x = vy * m.M12 + vz * m.M13;
        x += vx * m.M11;
        x += m.M14;
        float y = vy * m.M22 + vx * m.M21;
        y += vz * m.M23;
        y += m.M24;
        float z = vy * m.M32 + vx * m.M31;
        z += vz * m.M33;
        z += m.M34;
        float w = vy * m.M42 + vx * m.M41;
        w += vz * m.M43;
        w += m.M44;
        float inv = 1f / w;
        float ox = x * inv;
        float oy = y * inv;
        float oz = z * inv;
        dest = new Vector3(ox, oy, oz);
        if (oz > 1f) return 3;
        if (!(ox >= -1f) || ox > 1f) return 1;
        if (!(oy >= -1f) || oy > 1f) return 1;
        return 0;
    }

    /// <summary>Get_View_Matrix 00945B60(out): CameraUpdateProjection 00944EB0, then the view matrix
    /// (+0x354..+0x380).</summary>
    public EnbMatrix3D GetViewMatrix()
    {
        UpdateProjection();
        return View;
    }

    /// <summary>Un_Project 00944C40(out, point) (thiscall, RET 8): the point of the view plane, -1 to 1 from its lower left, one in front of the camera, in the world. The transform is taken as
    /// it is.</summary>
    public Vector3 UnProject(Vector2 p)
    {
        float x = (ViewPlaneMax.X - ViewPlaneMin.X) * (p.X + 1f) * 0.5f + ViewPlaneMin.X;
        float y = (ViewPlaneMax.Y - ViewPlaneMin.Y) * (p.Y + 1f) * 0.5f + ViewPlaneMin.Y;
        const float Z = -1f;
        ref readonly var m = ref Transform;
        return new Vector3(
            m.M13 * Z + m.M12 * y + m.M11 * x + m.M14,
            m.M23 * Z + m.M21 * x + m.M22 * y + m.M24,
            m.M33 * Z + m.M31 * x + m.M32 * y + m.M34);
    }

    /// <summary>DAT_00AE7840: 0.0001f, the margin Project 00944AC0 keeps in front of the near plane.</summary>
    public const float ProjectNearMargin = 0.0001f;

    /// <summary>Project 00944AC0(out, point) (thiscall, RET 8): CameraUpdateProjection 00944EB0; a view-space point not in
    /// front of the near plane (FCOMP with TEST AH,0x1: (0.0001f - znear) below p.z, or unordered) gives (0, 0, 0) and 2.
    /// Else the projection (+0x314, row-major) rows in the asm's order x = ((M12 * p.y + M13 * p.z) + M11 * p.x) + M14, y =
    /// ((M22 * p.y + M21 * p.x) + M23 * p.z) + M24, z and w as y with rows 3 and 4; inv = 1.0f / w (00AE7240), each row
    /// times inv. A z above 1.0f (ordered; TEST AH,0x41) gives 3; then an x or a y below -1.0f (00AE784C, unordered
    /// included) or above 1.0f gives 1; else 0. The output holds the scaled point in every case but 2.</summary>
    public int Project(out Vector3 dest, Vector3 p)
    {
        UpdateProjection();
        float limit = ProjectNearMargin - ZNear;
        if (!(limit >= p.Z))
        {
            dest = Vector3.Zero;
            return 2;
        }
        var m = Projection;
        float x = m.M12 * p.Y + m.M13 * p.Z;
        x += m.M11 * p.X;
        x += m.M14;
        float y = m.M22 * p.Y + m.M21 * p.X;
        y += m.M23 * p.Z;
        y += m.M24;
        float z = m.M32 * p.Y + m.M31 * p.X;
        z += m.M33 * p.Z;
        z += m.M34;
        float w = m.M42 * p.Y + m.M41 * p.X;
        w += m.M43 * p.Z;
        w += m.M44;
        float inv = 1f / w;
        float ox = x * inv;
        float oy = y * inv;
        float oz = z * inv;
        dest = new Vector3(ox, oy, oz);
        if (oz > 1f) return 3;
        if (!(ox >= -1f) || ox > 1f) return 1;
        if (!(oy >= -1f) || oy > 1f) return 1;
        return 0;
    }

    /// <summary>Not in retail: the view plane by which it is judged what is out of sight, while <see cref="SetProjectionBounds"/> shows only a part of it; before that is called. Retail makes the frustum of a camera without a perspective as if it had one (008DD7A0): a plane
    /// that has the axis in its middle is far too large then and does no harm, and a piece of it leaves out what is to be seen. Null: as retail.</summary>
    internal (Vector2 Min, Vector2 Max)? WholePlane;

    /// <summary>CameraUpdateProjection 00944EB0: (1) validate the transform, the world frustum, projection valid; (2) the
    /// camera-space frustum (+0x1D0, identity); (3) the near-plane centre, half sizes and 0.01f (+0x2FC..+0x310); (4) the
    /// rotation (+0x2D8, 008C3B20) and the view matrix (+0x354, 008C2BD0); (5) the projection (+0x314) by type (+0x8C):
    /// perspective in retail's own form, otherwise orthographic. All in float.</summary>
    public void UpdateProjection()
    {
        if (ProjectionValid) return;
        ValidateTransform();
        var (from, to) = WholePlane ?? (ViewPlaneMin, ViewPlaneMax);
        Frustum.Build(Transform, from, to, -ZNear, -ZFar);
        ProjectionValid = true;
        CameraFrustum.Build(EnbMatrix3D.Identity, ViewPlaneMin, ViewPlaneMax, -ZNear, -ZFar);
        NearCenter = TransformPoint(Transform, new Vector3(0, 0, -ZNear));
        NearHalfWidth = (ViewPlaneMax.X - ViewPlaneMin.X) * ZNear * 0.5f;
        NearHalfHeight = (ViewPlaneMax.Y - ViewPlaneMin.Y) * ZNear * 0.5f;
        Near310 = 0.01f;
        var m = Transform;
        var r = Rotation;
        (r[0], r[1], r[2]) = (m.M11, m.M12, m.M13);
        (r[3], r[4], r[5]) = (m.M21, m.M22, m.M23);
        (r[6], r[7], r[8]) = (m.M31, m.M32, m.M33);
        View = m.OrthonormalInverse();
        float n = ZNear, f = ZFar;
        Vector2 min = ViewPlaneMin, max = ViewPlaneMax;
        var p = Matrix4x4.Identity;
        if (ProjectionType == 0)
        {
            float w = n * max.X - n * min.X, h = n * max.Y - n * min.Y;
            p.M11 = 2 * n / w;
            p.M13 = (n * min.X + n * max.X) / w;
            p.M22 = 2 * n / h;
            p.M23 = (n * min.Y + n * max.Y) / h;
            p.M33 = -(n + f) / (f - n);
            p.M34 = -2 * n * f / (f - n);
            p.M43 = -1;
            p.M44 = 0;
        }
        else
        {
            float w = max.X - min.X, h = max.Y - min.Y;
            p.M11 = 2 / w;
            p.M14 = -(min.X + max.X) / w;
            p.M22 = 2 / h;
            p.M24 = -(min.Y + max.Y) / h;
            p.M33 = -2 / (f - n);
            p.M34 = -(n + f) / (f - n);
        }
        Projection = p;
    }

    /// <summary>CameraGetHorizontalFieldOfView 00945970: FLD +0xA8, FSUB +0xA0 (a float span), FLD the double 2.0
    /// (00B11998), FPATAN, FADD ST0,ST0. FPATAN runs in extended precision (the precision control does not round it):
    /// Math.Atan2 is the double stand-in; the doubling FADD is rounded to 24 bits.</summary>
    public float GetHorizontalFieldOfView()
    {
        float span = ViewPlaneMax.X - ViewPlaneMin.X;
        double a = Math.Atan2(span, 2.0);
        return (float)(a + a);
    }

    /// <summary>CameraGetVerticalFieldOfView 00945990: as 00945970 with +0xAC - +0xA4.</summary>
    public float GetVerticalFieldOfView()
    {
        float span = ViewPlaneMax.Y - ViewPlaneMin.Y;
        double a = Math.Atan2(span, 2.0);
        return (float)(a + a);
    }

    /// <summary>CameraSetFieldOfView 009447A0(hfov, vfov) (thiscall, RET 8): t1 = FPTAN(hfov * 0.5 double, one rounding
    /// under the 24-bit precision; FPTAN itself is not narrowed, Math.Tan stands for its extended result); vfov equal to
    /// -1.0f (00AE784C; FCOMP / TEST AH,0x40, unordered included): t2 = (1.0f / aspect +0xB0) * t1 (FDIV, FMUL ST1: each
    /// rounded to float); else t2 = FPTAN(vfov * 0.5 double) and +0xB0 = t1 / t2 (FDIV ST0,ST1). Then +0xA0 = -t1, +0xA4
    /// = -t2, +0xA8 = t1, +0xAC = t2, +0xC4 = 0.</summary>
    public void SetFieldOfView(float hfov, float vfov)
    {
        double t1 = Math.Tan((float)(hfov * 0.5));
        double t2;
        if (vfov == -1f || float.IsNaN(vfov))
        {
            float inverse = 1f / AspectRatio;
            t2 = (float)(inverse * t1);
        }
        else
        {
            t2 = Math.Tan((float)(vfov * 0.5));
            AspectRatio = (float)(t1 / t2);
        }
        ViewPlaneMin = new Vector2((float)-t1, (float)-t2);
        ViewPlaneMax = new Vector2((float)t1, (float)t2);
        ProjectionValid = false;
    }

    /// <summary>CameraSetProjectionBounds 00944750(&amp;min, &amp;max) (thiscall, RET 8): +0xA0..+0xAC = min, max; +0xC4 =
    /// 0; +0xB0 = (max x - min x) / (max y - min y) (FLD, FSUB, FLD, FSUB, FDIVP: one float division of the two float
    /// differences).</summary>
    public void SetProjectionBounds(Vector2 min, Vector2 max)
    {
        ViewPlaneMin = min;
        ViewPlaneMax = max;
        float w = max.X - min.X;
        float h = max.Y - min.Y;
        ProjectionValid = false;
        AspectRatio = w / h;
    }

    /// <summary>CameraGetProjectionBounds 00944860: min = the view plane minimum (+0xA0, +0xA4), max = its maximum (+0xA8,
    /// +0xAC).</summary>
    public void GetProjectionBounds(out Vector2 min, out Vector2 max)
    {
        min = ViewPlaneMin;
        max = ViewPlaneMax;
    }

    /// <summary>vt+0x50 = 00944710: 00941C20, then +0xC4 = 0.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        ProjectionValid = false;
    }

    /// <summary>vt+0x54 = 00944730: 00941CF0, then +0xC4 = 0.</summary>
    public override void SetPosition(Vector3 p)
    {
        base.SetPosition(p);
        ProjectionValid = false;
    }

    /// <summary>vt+0x24 = 00943D80: nothing.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo) { }

    /// <summary>vt+0xF8 = 009446C0: centre 0, the radius zfar (+0xB8).</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = new EnbSphereClass { Radius = ZFar };

    /// <summary>vt+0xFC = 009446E0: centre 0, extent zfar (+0xB8) each.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box) => box = new EnbAABoxClass { Extent = new Vector3(ZFar, ZFar, ZFar) };

    /// <summary>vt+0x08 = 00944690: a new camera by the copy constructor.</summary>
    public override EnbRenderObjClass Clone() => new EnbCameraClass(this);

    /// <summary>vt+0x0C = 00943D70: 8.</summary>
    public override int GetClassId() => 8;
}
