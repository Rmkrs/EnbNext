using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 0x114 line effect object (vtable 00AFFF4C, eff_line.cpp 00B92DDC; constructor 006E5040 over 006E7D70)
/// effect class 3 LineEffect (006EAC50) makes: +0xE0 / +0xE4 the start / end offsets (radius fractions), +0xE8 / +0xEC
/// the grow / shrink times in ms (0xFFFFFFFF for none), +0xF0 / +0xF8 the grow curve, +0xF4 / +0xFC the shrink curve,
/// +0x100 TilingMinLength, +0x104 its inverse, +0x108 the line's tile factor, +0x10C its subdivision level, +0x110 the
/// segmented line. +0x7C bit 14 InvertGrow, 15 InvertShrink, 16 the source is the local player's object, 17 the target
/// is. Its vtable (/ b / c): vt+0 006E54E0, vt+8 006E5720, vt+0x18 006E5960, vt+0x1C 006E59B0, vt+0x20 006E5B70,
/// vt+0x28 006E5860, vt+0x34 006E58E0; the rest are 006E7D70's.</summary>
public sealed class EnbLineEffectObject : EnbEffectObjectBase
{
    private static readonly float Half = BitConverter.UInt32BitsToSingle(0x3F000000);        // 00AE7930 0.5
    private static readonly float Thousandth = BitConverter.UInt32BitsToSingle(0x3A83126F);  // 00AFFF98 (double of 0.001f)

    /// <summary>+0xE0: StartOffset * scale (times the source's radius in 006E5BB0).</summary>
    public float StartOffset;
    /// <summary>+0xE4: EndOffset * scale (times the target's radius).</summary>
    public float EndOffset;
    /// <summary>+0xE8: the grow time in ms, 0xFFFFFFFF for none.</summary>
    public uint GrowTime;
    /// <summary>+0xEC: the shrink time in ms, 0xFFFFFFFF for none.</summary>
    public uint ShrinkTime;
    /// <summary>+0xF0 / +0xF8: the grow curve f(t) = (t * A + B) * t.</summary>
    public float GrowA, GrowB;
    /// <summary>+0xF4 / +0xFC: the shrink curve.</summary>
    public float ShrinkA, ShrinkB;
    /// <summary>+0x100: TilingMinLength (0 unless above 0).</summary>
    public float TilingMinLength;
    /// <summary>+0x104: 1 / TilingMinLength (0 unless above 0).</summary>
    public float InverseTilingMinLength;
    /// <summary>+0x108: the line's tile factor at construction (009691F0).</summary>
    public float TileFactor;
    /// <summary>+0x10C: the line's subdivision level at construction (009691D0).</summary>
    public int SubdivisionLevel;
    /// <summary>+0x110: the segmented line (a reference held).</summary>
    public EnbSegmentedLineClass? Line { get; private set; }
    protected override EnbRenderObjClass? Shown => Line;

    /// <summary>The destructor 006E5600 (fastcall; vt+0 006E54E0 over it), in its order: the vtable 00AFFF4C; +0x110
    /// released (+4 - 1, vt+0 at 0) and 0; the object part (the +0xCC chain, the +0x98 / +0x88 listeners);
    /// 006E6930.</summary>
    protected internal override void Destruct()
    {
        Line?.ReleaseRef();
        Line = null;
        DestructObjectPart();
        DestructBase();
    }

    /// <summary>006E5040(client, id, start, duration, cycle, line, startOffset, endOffset, grow, shrink, growAccel,
    /// shrinkAccel, tilingMinLength) (thiscall), in its order: 006E7D70; +0xE4 = endOffset, +0xE0 = startOffset; +0xE8 =
    /// grow (0 -&gt; -1), +0xEC = shrink (0 -&gt; -1); +0xF0..+0xFC = 0; +0x100 = tiling when above 0.0 (00AE7244) else 0;
    /// +0x104 = 1.0 / tiling when above 0 else 0; +0x108 / +0x10C = 0; the vtable 00AFFF4C; +0x110 = line; none -&gt;
    /// ReportFailIfTriggered("!SegLineRObj" 00B92DCC, 00B92DDC, 0x33). Else its +4 + 1, vt+0x50 (Set_Transform) with the
    /// identity built on the stack, 00968EF0(2, two zero points); grow set: a = growAccel clamped to 0..1 (below 0 or
    /// unordered 0), i = 1.0 / grow (the unsigned ms), +0xF0 = i * i * a, +0xF8 = (1.0 - a) * i; shrink the same into +0xF4
    /// / +0xFC; +0x108 = 009691F0, +0x10C = 009691D0; +0x7C |= 0x180.</summary>
    public EnbLineEffectObject(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbSegmentedLineClass? line, float startOffset, float endOffset, int growTime, int shrinkTime, float growAccel,
        float shrinkAccel, float tilingMinLength)
        : base(client, id, startTime, duration, cycleTime)
    {
        EndOffset = endOffset;
        StartOffset = startOffset;
        GrowTime = growTime == 0 ? 0xFFFFFFFFu : (uint)growTime;
        ShrinkTime = shrinkTime == 0 ? 0xFFFFFFFFu : (uint)shrinkTime;
        TilingMinLength = 0f < tilingMinLength ? tilingMinLength : 0f;
        InverseTilingMinLength = 0f < tilingMinLength ? 1f / tilingMinLength : 0f;
        Line = line;
        if (line is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B92DCC, 0x00B92DDC, 0x33);
            return;
        }
        line.AddRef();
        EnbMatrix3D identity = EnbMatrix3D.Identity;
        line.SetTransform(identity);
        ReadOnlySpan<Vector3> zeros = stackalloc Vector3[2];
        line.SetPoints(2, zeros);
        if (GrowTime != 0xFFFFFFFFu)
        {
            float a = Clamp01(growAccel);
            float i = Reciprocal(GrowTime);
            GrowA = i * i * a;
            GrowB = (1f - a) * i;
        }
        if (ShrinkTime != 0xFFFFFFFFu)
        {
            float a = Clamp01(shrinkAccel);
            float i = Reciprocal(ShrinkTime);
            ShrinkA = i * i * a;
            ShrinkB = (1f - a) * i;
        }
        TileFactor = line.GetTextureTileFactor();
        SubdivisionLevel = (int)line.GetSubdivisionLevels();
        Flags |= 0x180;
    }

    /// <summary>006E5040's clamp: 0.0 unless 0 &lt;= v (ordered); above 1.0 -&gt; 1.0.</summary>
    private static float Clamp01(float v)
    {
        float r = 0f;
        if (0f <= v)
        {
            r = v;
            if (1f < v) r = 1f;
        }
        return r;
    }

    /// <summary>1.0f / the unsigned ms (an exact FILD qword, one rounded FDIVR at 24 bits: EnbX87.DivByU32).</summary>
    private static float Reciprocal(uint ms) => EnbX87.DivByU32(1f, ms);

    /// <summary>An unsigned ms loaded exact (FILD qword) times a float, rounded once at 24 bits (EnbX87.MulU32).</summary>
    private static float MulMs(uint ms, float a) => EnbX87.MulU32(ms, a);

    /// <summary>The stack LineSegClass 006E5720 / 006E8890 build inline from p0 to p1, in the asm order: d = p1 - p0
    /// stored as the delta and the direction; l = (dz*dz + dy*dy) + dx*dx (006E8890) or (dz*dz + dx*dx) + dy*dy
    /// (006E5720: <paramref name="dxFirst"/>); l not 0.0f (equal or unordered skips) -&gt; the direction times
    /// 00447C40(l); the length FSQRT((dz*dz + dy*dy) + dx*dx) stored as float (both).</summary>
    internal static EnbLineSegClass MakeLineSeg(float x0, float y0, float z0, float x1, float y1, float z1, bool dxFirst = false)
    {
        float dx = x1 - x0;
        float dy = y1 - y0;
        float dz = z1 - z0;
        float l = dxFirst ? dz * dz + dx * dx + dy * dy : dz * dz + dy * dy + dx * dx;
        float ux = dx, uy = dy, uz = dz;
        if (l != 0f && !float.IsNaN(l))
        {
            float k = EnbCollisionMath.InvSqrt(l);
            ux = ux * k;
            uy = uy * k;
            uz = uz * k;
        }
        float l2 = dz * dz + dy * dy + dx * dx;
        return new EnbLineSegClass
        {
            P0 = new Vector3(x0, y0, z0),
            P1 = new Vector3(x1, y1, z1),
            Delta = new Vector3(dx, dy, dz),
            Direction = new Vector3(ux, uy, uz),
            Length = MathF.Sqrt(l2),
        };
    }

    /// <summary>LineSegClass 008DE5C0(out, p) (thiscall): t = ((pz - P0z)*Dz + (py - P0y)*Dy) + (px - P0x)*Dx stored
    /// as float; t not above 0.0 (C0|C3: below, equal or unordered) -&gt; P0; not below the length (or unordered)
    /// -&gt; P1; else t*D + P0 per axis.</summary>
    internal static Vector3 FindPointClosestTo(in EnbLineSegClass seg, Vector3 p)
    {
        float dx = p.X - seg.P0.X;
        float dy = p.Y - seg.P0.Y;
        float dz = p.Z - seg.P0.Z;
        float t = dz * seg.Direction.Z + dy * seg.Direction.Y + dx * seg.Direction.X;
        if (!(t > 0f)) return seg.P0;
        if (!(t < seg.Length)) return seg.P1;
        float y = t * seg.Direction.Y;
        float z = t * seg.Direction.Z;
        float x = t * seg.Direction.X + seg.P0.X;
        return new Vector3(x, y + seg.P0.Y, z + seg.P0.Z);
    }

    /// <summary>vt+8 006E5720(out, p) (thiscall, RET 8): the line from the source point to the target point (<see
    /// cref="MakeLineSeg"/>), 008DE5C0(out, p).</summary>
    public Vector3 FindClosestPoint(Vector3 p)
    {
        var seg = MakeLineSeg(SourceX, SourceY, SourceZ, TargetX, TargetY, TargetZ, dxFirst: true);
        return FindPointClosestTo(seg, p);
    }

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => FindClosestPoint(p);

    /// <summary>vt+0x18 006E5960 (fastcall): no line -&gt; ReportFailIfTriggered("!SegLineRObj", 00B92DDC, 0x8A); else
    /// 006E8800, then the line's vt+0x34 (Add) with the scene +0x4C.</summary>
    protected internal override void Activate()
    {
        if (Line is not { } line)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B92DCC, 0x00B92DDC, 0x8A);
            return;
        }
        base.Activate();
        line.AddToScene(Scene!);
    }

    /// <summary>vt+0x20 006E5B70 (fastcall): no line -&gt; ReportFailIfTriggered("!SegLineRObj", 00B92DDC, 0xB4); else the
    /// line's vt+0x38 (Remove).</summary>
    protected internal override void Deactivate()
    {
        if (Line is not { } line)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B92DCC, 0x00B92DDC, 0xB4);
            return;
        }
        line.RemoveFromScene();
    }

    /// <summary>vt+0x1C 006E59B0 (fastcall), in the asm order: no line -&gt; ReportFailIfTriggered ("!SegLineRObj",
    /// 00B92DDC, 0x92). Else 006E8890; s = the source point, e = the target point (stack copies); 006E5BB0(s, e);
    /// 006E5E00(s, e); l = FSQRT((dz*dz + dy*dy) + dx*dx) of e - s, stored as float; 006E6030(s, e); 00968FD0(0, s),
    /// 00968FD0(1, e). l below +0x100 (C0: unordered too) -&gt; l *= +0x104 (stored), 009693C0(l * +0x108); n = +0x10C;
    /// while n &gt; 0 and l below 0.5 (00AE7930; unordered too): n - 1, l + l; 00969380(n).</summary>
    protected internal override void Update()
    {
        if (Line is not { } line)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B92DCC, 0x00B92DDC, 0x92);
            return;
        }
        base.Update();
        var s = new Vector3(SourceX, SourceY, SourceZ);
        var e = new Vector3(TargetX, TargetY, TargetZ);
        ApplyEndOffsets(ref s, ref e);
        ApplyGrowShrink(ref s, ref e);
        float dx = e.X - s.X;
        float dy = e.Y - s.Y;
        float dz = e.Z - s.Z;
        float l = MathF.Sqrt(dz * dz + dy * dy + dx * dx);
        ClipToCamera(ref s, ref e);
        line.SetPoint(0, s);
        line.SetPoint(1, e);
        if (l >= TilingMinLength) return;
        l = l * InverseTilingMinLength;
        line.SetTextureTileFactor(l * TileFactor);
        int n = SubdivisionLevel;
        if (n > 0)
        {
            float x = l;
            while (!(x >= Half))
            {
                n--;
                x = x + x;
                if (n <= 0) break;
            }
        }
        line.SetSubdivisionLevels((uint)n);
    }

    private static bool NonZeroOrdered(float v) => v != 0f && !float.IsNaN(v);

    /// <summary>006E5BB0(s, e) (thiscall, RET 8): +0xE0 and +0xE4 both 0.0 (equal or unordered) -&gt; nothing. d = e
    /// - s; (dy*dy + dz*dz) + dx*dx not 0.0 (equal or unordered skips) -&gt; d *= 00447C40 of it. +0xE0 not 0 with a source:
    /// f = its vt+0x30 * +0xE0; s.y = dy*f + s.y, s.x = dx*f + s.x, s.z = f*dz + s.z. +0xE4 not 0 with a target: f = its
    /// vt+0x30 * +0xE4; e.y = e.y - dy*f, e.x = e.x - dx*f, e.z = e.z - f*dz.</summary>
    internal void ApplyEndOffsets(ref Vector3 s, ref Vector3 e)
    {
        if (!NonZeroOrdered(StartOffset) && !NonZeroOrdered(EndOffset)) return;
        float dx = e.X - s.X;
        float dy = e.Y - s.Y;
        float dz = e.Z - s.Z;
        float l = dy * dy + dz * dz + dx * dx;
        if (NonZeroOrdered(l))
        {
            float k = EnbCollisionMath.InvSqrt(l);
            dx = dx * k;
            dy = dy * k;
            dz = dz * k;
        }
        if (NonZeroOrdered(StartOffset) && SourceObject is { } source)
        {
            float f = source.GetDistanceRadius() * StartOffset;
            s.Y = dy * f + s.Y;
            s.X = dx * f + s.X;
            s.Z = f * dz + s.Z;
        }
        if (NonZeroOrdered(EndOffset) && TargetObject is { } target)
        {
            float f = target.GetDistanceRadius() * EndOffset;
            e.Y = e.Y - dy * f;
            e.X = e.X - dx * f;
            e.Z = e.Z - f * dz;
        }
    }

    /// <summary>006E5E00(s, e) (thiscall, RET 8): time = client +0x10BC; below +0x24 (unsigned)
    /// -&gt; nothing. t = time - start (an exact FILD). Growing (+0xE8 not -1, t below it): f = (t * +0xF0 + +0xF8) * t;
    /// bit 14 (InvertGrow) -&gt; s = (s - e)*f + e, else e = (e - s)*f + s, per axis. Else shrinking (+0xEC below the
    /// duration +0x28, neither -1, and t above duration - shrink): t' = t - (duration - shrink), f = (t' * +0xF4 + +0xFC)
    /// * t'; bit 15 (InvertShrink) -&gt; e = (s - e)*f + e, else s = (e - s)*f + s.</summary>
    internal void ApplyGrowShrink(ref Vector3 s, ref Vector3 e)
    {
        var client = Client!;
        uint time = client.Time10BC;
        if (time < StartTime) return;
        uint t = time - StartTime;
        if (GrowTime != 0xFFFFFFFFu && t < GrowTime)
        {
            float f = MulMs(t, MulMs(t, GrowA) + GrowB);
            if (((Flags >> 14) & 1) != 0) s = Lerp(s, e, f);
            else e = Lerp(e, s, f);
            return;
        }
        uint duration = Duration;
        uint shrink = ShrinkTime;
        if (shrink < duration && duration != 0xFFFFFFFFu && shrink != 0xFFFFFFFFu && duration - shrink < t)
        {
            uint u = t - (duration - shrink);
            float f = MulMs(u, MulMs(u, ShrinkA) + ShrinkB);
            if (((Flags >> 15) & 1) != 0) e = Lerp(s, e, f);
            else s = Lerp(e, s, f);
        }
    }

    /// <summary>a = (a - b)*f + b per axis.</summary>
    private static Vector3 Lerp(Vector3 a, Vector3 b, float f) =>
        new((a.X - b.X) * f + b.X, (a.Y - b.Y) * f + b.Y, (a.Z - b.Z) * f + b.Z);

    /// <summary>006E6030(s, e) (thiscall, RET 8), in the asm order: no camera (+0x50) -&gt; ReportFailIfTriggered("!Camera" 00B92E20, 00B92DDC, 0x106).
    /// Neither bit 16 nor 17 -&gt; nothing. V = the camera's 00945BF0 (the view matrix after CameraUpdateProjection); vs = V*s as ((V12*y + V13*z) +
    /// V11*x) + V14 per row; V again; ve = ((V13*z + V12*y) + x*V11) + V14, ((V23*z + V21*x) + V22*y) + V24, ((V33*z + V31*x) + V32*y) + V34.
    /// CameraGetClipPlanes (znear, zfar); vs.z += znear, ve.z += znear; ve.z * vs.z above 0.0 -&gt; nothing. CameraGetProjectionBounds: hx = max.x *
    /// znear, hy = max.y * znear; w = the line's width (009692B0) + its noise (009691B0). d = ve - vs; a = dz, (dx*dx + dz*dz) not 0 -&gt; a = 00447C40 of
    /// it * dz; b likewise of dy*dy + dz*dz; hx += w / |a|, hy += w / |b|; ix = 1/hx, iy = 1/hy; ps = (vs.x*ix, vs.y*iy), pe = (ve.x*ix, ve.y*iy). q =
    /// vs.z - ve.z; |q| not below 0.001 (00AFFF98, a double of 0.001f; unordered counts below): t = (1/q) * vs.z, X = (pe.x - ps.x)*t + ps.x, Y = (pe.y -
    /// ps.y)*t + ps.y; else X, Y = ps. |X| or |Y| not below 1.0 (ordered) -&gt; nothing. m = 1 / (|X| below |Y| or unordered ? |Y|: |X|); X' = m*X - X, Y'
    /// = m*Y - Y. Bit 16: k = |q / ve.z|, the start moved; else k = |q / vs.z|, the end moved: u = (X'*k)*hx, v = (k*Y')*hy; the camera's
    /// Validate_Transform (vt+0x4C); the point += (v*C12 + u*C11, u*C21 + v*C22, u*C31 + v*C32) of the camera's transform.</summary>
    internal void ClipToCamera(ref Vector3 s, ref Vector3 e)
    {
        if (Camera is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B92E20, 0x00B92DDC, 0x106);
            return;
        }
        if (((Flags >> 16) & 1) == 0 && ((Flags >> 17) & 1) == 0) return;
        var camera = (EnbCameraClass)Camera!;
        var line = Line!;
        var v = camera.GetViewMatrix();
        float sx = v.M12 * s.Y + v.M13 * s.Z + v.M11 * s.X + v.M14;
        float sy = v.M22 * s.Y + v.M23 * s.Z + v.M21 * s.X + v.M24;
        float sz = v.M32 * s.Y + v.M33 * s.Z + v.M31 * s.X + v.M34;
        v = camera.GetViewMatrix();
        float ex = v.M13 * e.Z + v.M12 * e.Y + e.X * v.M11 + v.M14;
        float ey = v.M23 * e.Z + v.M21 * e.X + v.M22 * e.Y + v.M24;
        float ez = v.M33 * e.Z + v.M31 * e.X + v.M32 * e.Y + v.M34;
        camera.GetClipPlanes(out float znear, out _);
        sz = sz + znear;
        ez = ez + znear;
        if (ez * sz > 0f) return;
        camera.GetProjectionBounds(out _, out Vector2 max);
        float hx = max.X * znear;
        float hy = max.Y * znear;
        float noise = line.GetNoiseAmplitude();
        float w = line.GetWidth() + noise;
        float dx = ex - sx;
        float dy = ey - sy;
        float dz = ez - sz;
        float a = dz;
        float l1 = dx * dx + dz * dz;
        if (NonZeroOrdered(l1)) a = EnbCollisionMath.InvSqrt(l1) * dz;
        float l2 = dy * dy + dz * dz;
        float b = NonZeroOrdered(l2) ? EnbCollisionMath.InvSqrt(l2) * dz : dz;
        hx = w / MathF.Abs(a) + hx;
        hy = w / MathF.Abs(b) + hy;
        float ix = 1f / hx;
        float iy = 1f / hy;
        float psx = sx * ix;
        float psy = sy * iy;
        float pex = ex * ix;
        float pey = ey * iy;
        float q = sz - ez;
        float X, Y;
        if (MathF.Abs(q) >= Thousandth)
        {
            float t = 1f / q * sz;
            X = (pex - psx) * t + psx;
            Y = (pey - psy) * t + psy;
        }
        else
        {
            X = psx;
            Y = psy;
        }
        float ax = MathF.Abs(X);
        float ay = MathF.Abs(Y);
        // FCOMP 1.0 with TEST AH,0x1 / JZ: below 1.0 or unordered goes on (C0 is set for both).
        if (ax >= 1f || ay >= 1f) return;
        // FCOMP |Y| with TEST AH,0x1: |X| below |Y| or unordered -> 1 / |Y| (006E63E8), else 1 / |X| (006E6414).
        float m = 1f / (ax >= ay ? ax : ay);
        float mx = m * X;
        float nY = m * Y - Y;
        float nX = mx - X;
        bool start = ((Flags >> 16) & 1) != 0;
        float k = MathF.Abs(q / (start ? ez : sz));
        float kx = nX * k;
        float ky = k * nY;
        float u = kx * hx;
        float vv = ky * hy;
        camera.ValidateTransform();
        ref readonly var c = ref camera.Transform;
        float rx = vv * c.M12 + u * c.M11;
        float ry = u * c.M21 + vv * c.M22;
        float rz = u * c.M31 + vv * c.M32;
        if (start)
        {
            s.X = rx + s.X;
            s.Y = ry + s.Y;
            s.Z = rz + s.Z;
        }
        else
        {
            e.X = rx + e.X;
            e.Y = ry + e.Y;
            e.Z = rz + e.Z;
        }
    }

    /// <summary>vt+0x28 006E5860(id) (thiscall, RET 4): 006E80D0(id); i = the client's +0x112C (read without a test);
    /// +0x7C bit 16 = (i == id); bit 17 = a target whose +0x90 is i.</summary>
    public override void SetSourceObjectId(uint id)
    {
        base.SetSourceObjectId(id);
        uint player = (Client!).Id112C;
        Flags = player == id ? Flags | 0x10000u : Flags & 0xFFFEFFFFu;
        Flags = TargetObject is { } t && t.ObjectId == player ? Flags | 0x20000u : Flags & 0xFFFDFFFFu;
    }

    /// <summary>vt+0x34 006E58E0(id) (thiscall, RET 4): 006E81B0(id); i = the client's +0x112C; bit 17 = (i == id); bit 16
    /// = a source whose +0x90 is i.</summary>
    public override void SetTargetObjectId(uint id)
    {
        base.SetTargetObjectId(id);
        uint player = (Client!).Id112C;
        Flags = player == id ? Flags | 0x20000u : Flags & 0xFFFDFFFFu;
        Flags = SourceObject is { } s && s.ObjectId == player ? Flags | 0x10000u : Flags & 0xFFFEFFFFu;
    }

    /// <summary>Effect class 3 006EAC50(ini, section, id, start, duration, cycle, client, scale, hsv, speedup) (cdecl), in
    /// its order: BaseAssetID (ConfigGetInteger, -1) -&gt; CreateClientBaseAssetRenderObject 006F5140; none -&gt;
    /// ReportFailIfTriggered("!robj" 00B7200C, 00B92F90, 0x529) and null. Its vt+0xC (Class_ID) not 0x1C -&gt;
    /// LogErrorMessage(line 0x546, "Base asset for line effect %d isn't a line" 00B934AC, with the section pointer for %d)
    /// and null (retail leaves its creation reference; released here). Else InvertGrow, InvertShrink (009CB860, false);
    /// StartOffset, EndOffset (009CA770, 0.0) each * scale (one FMUL stored as float); GrowTime, ShrinkTime (0.0): not
    /// above 0.0 (C0|C3, unordered too) -&gt; 0.0, * 1000.0 (00AE73B4), __ftol; GrowAccelFactor, ShrinkAccelFactor,
    /// TilingMinLength (0.0); r = 00969200 (the UV rate * 1000.0), 009693E0(speedup * r.x, speedup * r.y). The 0x114
    /// object 006E5040; +0x7C bit 14 / 15 set or cleared by InvertGrow / InvertShrink; the creation reference
    /// released.</summary>
    public static EnbLineEffectObject? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv,
        float speedup)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x529);
            return null;
        }
        if (robj.GetClassId() != 0x1C)
        {
            EnbEffectFactory.LogErrorMessage(0x546, 0x00B934AC, 0);        // "Base asset for line effect %d isn't a line"
            robj.ReleaseRef();
            return null;
        }
        var line = (EnbSegmentedLineClass)robj;
        bool invertGrow = ini.GetBool(section, "InvertGrow"u8, false);
        bool invertShrink = ini.GetBool(section, "InvertShrink"u8, false);
        float startOffset = ini.GetFloat(section, "StartOffset"u8, 0f) * scale;
        float endOffset = ini.GetFloat(section, "EndOffset"u8, 0f) * scale;
        int growTime = Milliseconds(ini.GetFloat(section, "GrowTime"u8, 0f));
        int shrinkTime = Milliseconds(ini.GetFloat(section, "ShrinkTime"u8, 0f));
        float growAccel = ini.GetFloat(section, "GrowAccelFactor"u8, 0f);
        float shrinkAccel = ini.GetFloat(section, "ShrinkAccelFactor"u8, 0f);
        float tiling = ini.GetFloat(section, "TilingMinLength"u8, 0f);
        var rate = line.GetUVOffsetRate();
        float ry = speedup * rate.Y;
        float rx = speedup * rate.X;
        line.SetUVOffsetRate(new Vector2(rx, ry));
        var effect = new EnbLineEffectObject(client, id, startTime, duration, cycleTime, line, startOffset, endOffset,
            growTime, shrinkTime, growAccel, shrinkAccel, tiling);
        effect.Flags = invertGrow ? effect.Flags | 0x4000u : effect.Flags & 0xFFFFBFFFu;
        effect.Flags = invertShrink ? effect.Flags | 0x8000u : effect.Flags & 0xFFFF7FFFu;
        robj.ReleaseRef();
        return effect;
    }

    /// <summary>006EAC50's time read: not above 0.0 -&gt; 0.0; * 1000.0f; __ftol (truncation; the low 32 bits).</summary>
    private static int Milliseconds(float seconds)
    {
        if (!(seconds > 0f)) seconds = 0f;
        float ms = seconds * 1000f;
        return unchecked((int)(long)ms);
    }
}
