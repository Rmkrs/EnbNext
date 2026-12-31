using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>IntersectionResultClass, as Intersect 009422E0 and the quick sphere test 009426A0 write it: +0x00 the hit
/// render object, +0x08..+0x34 its transform (+0x1C..+0x48 of the object), +0x44 the hit point, +0x54 the ray distance
/// to the sphere centre's foot, +0x58 the sphere discriminant, byte +0x5C the hit flag, +0x60 the intersection type
/// (1 on a hit). The other dwords are not written by these paths. Retail builds it on the caller's stack (007B7880:
/// a local; 00966500 / 009671B0 with no result: the intersection's own), so the port is a value type passed by ref.</summary>
public struct EnbIntersectionResultClass
{
    /// <summary>+0x00.</summary>
    public EnbRenderObjClass? IntersectedRenderObject;
    /// <summary>+0x08..+0x34.</summary>
    public EnbMatrix3D ModelMatrix;
    /// <summary>+0x44.</summary>
    public Vector3 Intersection;
    /// <summary>+0x50: Range - sqrt(SphereDiscriminant), the distance to the near sphere hit (00942560).</summary>
    public float IntersectionDistance;
    /// <summary>+0x54: (c - origin) . direction (009426A0).</summary>
    public float Range;
    /// <summary>+0x58: r*r - (|c - origin|^2 - Range^2) (009426A0).</summary>
    public float SphereDiscriminant;
    /// <summary>Byte +0x5C.</summary>
    public bool Intersects;
    /// <summary>+0x60.</summary>
    public int IntersectionType;
}

/// <summary>IntersectionClass: +0x04 / +0x08 point at the ray origin and the unit ray direction (the port keeps the
/// pointed-to vectors), +0x0C an optional pointer the hit normal is copied to (null: none; the port's nullable),
/// +0x10 / +0x14 the screen point, +0x1C the maximum distance, +0x20 its own result. Retail builds the 0x24 bytes on
/// the stack (007B7880) or inside its owner (MainView +0x88), never on the heap per call, so the port is a value type:
/// a local, or a field of its owner, passed by ref.</summary>
public struct EnbIntersectionClass
{
    private static readonly float Half = 0.5f;      // 00AE8728 (double 0.5)
    private static readonly float MinusOne = -1.0f; // 00AED070 (double -1.0)
    private static readonly float One = 1.0f;       // 00AE7240
    private static readonly float Zero = 0.0f;      // 00AE7244

    /// <summary>What +0x04 points at.</summary>
    public Vector3 RayLocation;
    /// <summary>What +0x08 points at.</summary>
    public Vector3 RayDirection;
    /// <summary>+0x0C: null, or the vector the hit normal is copied into.</summary>
    public Vector3? IntersectionNormal;
    /// <summary>+0x10.</summary>
    public float ScreenX;
    /// <summary>+0x14.</summary>
    public float ScreenY;
    /// <summary>+0x1C.</summary>
    public float MaxDistance;
    /// <summary>+0x20: the result used when the caller passes none (kept inline: no allocation).</summary>
    public EnbIntersectionResultClass Result;

    /// <summary>00966500(x, y, layer, obj, result) (thiscall, RET 0x14): +0x10 / +0x14 = x / y; the layer's camera
    /// (+0x20, passed here as the camera) gets vt+0x4C and its transform copied; the origin = its translation
    /// (00941E60: vt+0x4C again, then +0x28 / +0x38 / +0x48); then the projection bounds (00944860) and, in the
    /// asm's x87 order, a = ((vmin.x (+0x90) - x) + 0.5) * (max.x - min.x) * -1.0, b = ((y - 0.5) - vmin.y (+0x94))
    /// * (max.y - min.y) * -1.0 (stored), the direction row by row (M.r1*b + M.r0*a) - M.r2 * 1.0 per axis,
    /// normalised by 00447C40 of ((x*x + y*y) + z*z) unless that is 0.0f (or unordered: TEST AH,0x40); +0x1C = the
    /// camera's zfar (+0xB8); then obj vt+0xE4(this, result). This overload is the caller's result.</summary>
    public bool IntersectScreenPointRenderObject(float x, float y, EnbCameraClass camera, EnbRenderObjClass obj,
        ref EnbIntersectionResultClass result)
    {
        SetScreenRay(x, y, camera);
        return obj.Intersect(ref this, ref result);
    }

    /// <summary>00966500 with a null result: obj vt+0xE4(this, +0x20).</summary>
    public bool IntersectScreenPointRenderObject(float x, float y, EnbCameraClass camera, EnbRenderObjClass obj)
    {
        SetScreenRay(x, y, camera);
        return obj.Intersect(ref this, ref Result);
    }

    /// <summary>009671B0(x, y, layer, obj, result) (thiscall, RET 0x14): when obj has sub-objects (vt+0x60, read
    /// again each pass), each sub-object (vt+0x64(i)) is tried first by this same function with the same arguments,
    /// then released; the first non-null answer is returned at once. Then the ray as 00966500 builds it and obj
    /// vt+0xE4(this, result): obj on a hit, else null. This overload is the caller's result.</summary>
    public EnbRenderObjClass? IntersectScreenPointHierarchy(float x, float y, EnbCameraClass camera, EnbRenderObjClass obj,
        ref EnbIntersectionResultClass result)
    {
        if (obj.GetNumSubObjects() != 0)
        {
            int i = 0;
            if (obj.GetNumSubObjects() > 0)
            {
                do
                {
                    var sub = obj.GetSubObject(i)!;
                    var found = IntersectScreenPointHierarchy(x, y, camera, sub, ref result);
                    sub.ReleaseRef();
                    if (found is not null) return found;
                    i++;
                }
                while (i < obj.GetNumSubObjects());
            }
        }
        SetScreenRay(x, y, camera);
        return obj.Intersect(ref this, ref result) ? obj : null;
    }

    /// <summary>009671B0 with a null result: every level passes null on, so each vt+0xE4 gets +0x20.</summary>
    public EnbRenderObjClass? IntersectScreenPointHierarchy(float x, float y, EnbCameraClass camera, EnbRenderObjClass obj)
        => IntersectScreenPointHierarchy(x, y, camera, obj, ref Result);

    // The shared body of 00966500 / 009671B0 between the screen point and the vt+0xE4 call.
    private void SetScreenRay(float x, float y, EnbCameraClass camera)
    {
        ScreenX = x;
        ScreenY = y;
        camera.ValidateTransform();
        EnbMatrix3D m = camera.Transform;
        camera.ValidateTransform(); // 00941E60
        RayLocation = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        camera.GetProjectionBounds(out Vector2 min, out Vector2 max);
        float a = camera.ViewportMin.X - ScreenX;
        a = a + Half;
        a = a * (max.X - min.X);
        a = a * MinusOne;
        float b = ScreenY - Half;
        b = b - camera.ViewportMin.Y;
        b = b * (max.Y - min.Y);
        b = b * MinusOne;
        float dy = m.M22 * b + m.M21 * a;
        dy = dy - m.M23 * One;
        float dz = m.M32 * b + m.M31 * a;
        dz = dz - m.M33 * One;
        float dx = m.M12 * b + m.M11 * a;
        dx = dx - m.M13 * One;
        float s = dx * dx + dy * dy;
        s = s + dz * dz;
        if (s != Zero && !float.IsNaN(s))
        {
            // CALL 00405F1A (00447C40) at 009666A1 / 009673C0: the one port of it.
            float k = EnbCollisionMath.InvSqrt(s);
            dx = k * dx;
            dy = k * dy;
            dz = k * dz;
        }
        RayDirection = new Vector3(dx, dy, dz);
        MaxDistance = camera.ZFar;
    }
}
