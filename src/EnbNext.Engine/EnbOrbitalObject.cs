using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the orbital code reads from SClient: the spline database (+0x1148), and through
/// CreateClientBaseAssetRenderObject 006F5140 the base-asset inputs (basset.ini, the resource context, the overbright
/// byte).</summary>
public unsafe interface IEnbOrbitalClient : IEnbBaseAssetClient
{
    /// <summary>00485440 on +0x1148: the three curves of a colour (<see cref="EnbSplineCurve.LookupRgb"/>).</summary>
    bool FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue);
}

/// <summary>The orbital object (0x70 bytes; constructor 004F28A0, destructor 004F2930, load 004F2960; source
/// \"app\\shared\\orbit..\" 00B759A0).</summary>
public sealed class EnbOrbitalObject
{
    /// <summary>+0x00: the render object (from OBJECT through 006F5140).</summary>
    public EnbRenderObjClass? RenderObject;
    /// <summary>+0x04: STARTANGLE.</summary>
    public float StartAngle;
    /// <summary>+0x08: RX.</summary>
    public float Rx;
    /// <summary>+0x0C: RZ.</summary>
    public float Rz;
    /// <summary>+0x10: DISTANCE (100.0 from the constructor).</summary>
    public float Distance = 100f;
    /// <summary>+0x14: ORBITSPERHOUR.</summary>
    public float OrbitsPerHour;
    /// <summary>+0x18: PHASEPERHOUR.</summary>
    public float PhasePerHour;
    /// <summary>+0x1C: LIGHTRADIUS (0.05 0x3D4CCCCD from the constructor).</summary>
    public float LightRadius = 0.05f;
    /// <summary>byte +0x20: EMITS_LIGHT.</summary>
    public bool EmitsLight;
    /// <summary>+0x24 / +0x28 / +0x2C: the LIGHTINTENSITY curves (R, G, B).</summary>
    public EnbSplineCurve? LightIntensityR, LightIntensityG, LightIntensityB;
    /// <summary>+0x30 / +0x34 / +0x38: the SKYINTENSITY curves (R, G, B).</summary>
    public EnbSplineCurve? SkyIntensityR, SkyIntensityG, SkyIntensityB;
    /// <summary>+0x3C / +0x40 / +0x44: the direction from the camera, R * (0, 0, -1) (1, 0, 0 from the constructor);
    /// written by Update 004F2CB0.</summary>
    public float DirectionX = 1f, DirectionY, DirectionZ;
    /// <summary>+0x48: the elevation pi/2 - acos(direction z) (Update, emitters only).</summary>
    public float Elevation;
    /// <summary>+0x4C: the curve time, elevation * (1/pi) + 0.5 (Update, emitters only).</summary>
    public float SplineTime;
    /// <summary>+0x50 / +0x54 / +0x58: the LIGHTINTENSITY curves at the curve time.</summary>
    public float LightR, LightG, LightB;
    /// <summary>+0x5C / +0x60 / +0x64: the SKYINTENSITY curves at the curve time.</summary>
    public float SkyR, SkyG, SkyB;
    /// <summary>+0x68: the horizon factor (elevation + LIGHTRADIUS) / (LIGHTRADIUS + LIGHTRADIUS), at most 1.0 (Update); the
    /// manager update sets it to 1.0 when its horizon flag is clear.</summary>
    public float HorizonFactor;
    /// <summary>+0x6C: the unoccluded fraction of the 16 samples (1.0 from the constructor; the manager update 004F45A0;
    /// read by 004F5090).</summary>
    public float Unoccluded = 1f;

    private static readonly float Pi = BitConverter.UInt32BitsToSingle(0x40490FDB);        // 00AE78F8
    private static readonly float HalfPi = BitConverter.UInt32BitsToSingle(0x3FC90FDB);    // 00AEC884
    private static readonly float InvPi = BitConverter.UInt32BitsToSingle(0x3EA2F983);     // 00AEC880
    private static readonly float Half = BitConverter.UInt32BitsToSingle(0x3F000000);      // 00AE7930
    private static readonly float One = BitConverter.UInt32BitsToSingle(0x3F800000);       // 00AE7240

    /// <summary>OrbitalObject::Update 004F2CB0(camera, time), in its asm's float order (the profiler scope DAT_00C40488 is
    /// not modelled). A = ((time * ORBITSPERHOUR) + itself + STARTANGLE) * pi. Rz (RZ * pi; FCOS kept extended, FSIN
    /// stored): rows (cz + 0, 0 - sz, -), (sz + 0, cz - 0, -), (0 + 0, 0 - 0, -). Rx (RX * pi, sin / cos stored):
    /// m01 = m01 * cx + 0, m02 = 0 - m01 * sx, m11 = m11 * cx + 0, m12 = 0 - m11 * sx, m21 = m21 * cx + sx,
    /// m22 = cx - m21 * sx. Then by -A (sin stored, cos kept extended): column 0 = c * m0 - m2 * s, column 2 = c * m2 +
    /// m0 * s per row; the last row's column 2 is never stored. Direction +0x3C = R * (0, 0, -1), each (m2 * -1 + m1 *
    /// 0) + m0 * 0. The camera's vt+0x4C, then its translation (+0x28 / +0x38 / +0x48); position = DISTANCE * dir +
    /// camera. With n = -dir and a = column 0: rows (n.x, a.y * n.z - a.z * n.y, a.x, p.x), (n.y, a.z * n.x - a.x * n.z,
    /// a.y, p.y), (n.z, a.x * n.y - a.y * n.x, a.z, p.z) into the render object's vt+0x50. Emitters: +0x48 = pi/2 -
    /// acos(dir.z) (the CRT acos 00A26B20 on ST0, CALL at 004F3057: EnbX87.CrtAcos), +0x4C = +0x48 * (1/pi) + 0.5, the six curves
    /// (vt+0x14) at +0x4C into +0x50..+0x64, +0x68 = (+0x48 + +0x1C) / (+0x1C + +0x1C), set to 1.0 only when greater
    /// (FCOMP / TEST AH,0x41: unordered keeps the quotient).</summary>
    public void Update(EnbRenderObjClass camera, float time)
    {
        float angle = time * OrbitsPerHour;
        angle = angle + angle;
        angle = angle + StartAngle;
        angle = angle * Pi;
        float z = Rz * Pi;
        double cosZ = Math.Cos(z);
        float sinZ = (float)Math.Sin(z);
        float m00 = (float)cosZ + 0f;
        float m01 = 0f - sinZ;
        float m10 = sinZ + 0f;
        float m11 = (float)cosZ - 0f;
        float m20 = 0f + 0f;
        float m21 = 0f - 0f;
        float x = Rx * Pi;
        float sinX = (float)Math.Sin(x);
        float cosX = (float)Math.Cos(x);
        float m02 = 0f - m01 * sinX;
        m01 = m01 * cosX + 0f;
        float m12 = 0f - m11 * sinX;
        m11 = m11 * cosX + 0f;
        float m22 = cosX - m21 * sinX;
        m21 = m21 * cosX + sinX;
        float negative = -angle;
        float s = (float)Math.Sin(negative);
        double c = Math.Cos(negative);
        float n00 = EnbX87.MulToFloat(c, m00) - m02 * s;
        float n02 = EnbX87.MulToFloat(c, m02) + m00 * s;
        float n10 = EnbX87.MulToFloat(c, m10) - m12 * s;
        float n12 = EnbX87.MulToFloat(c, m12) + m10 * s;
        float n20 = EnbX87.MulToFloat(c, m20) - m22 * s;
        float n22 = EnbX87.MulToFloat(c, m22) + m20 * s;
        const float vx = 0f, vy = 0f, vz = -1f;
        float dx = n02 * vz + m01 * vy;
        DirectionX = dx + n00 * vx;
        float dy = n12 * vz + m11 * vy;
        DirectionY = dy + n10 * vx;
        float dz = n22 * vz + m21 * vy;
        DirectionZ = dz + n20 * vx;

        camera.ValidateTransform();
        float distance = Distance;
        float pz = camera.Transform.M34 + distance * DirectionZ;
        float py = distance * DirectionY + camera.Transform.M24;
        float px = distance * DirectionX + camera.Transform.M14;
        float nz = -DirectionZ, ny = -DirectionY, nx = -DirectionX;
        float c0 = n10 * nz - n20 * ny;
        float c1 = n20 * nx - n00 * nz;
        float c2 = n00 * ny - n10 * nx;
        var m = new EnbMatrix3D
        {
            M11 = nx, M12 = c0, M13 = n00, M14 = px,
            M21 = ny, M22 = c1, M23 = n10, M24 = py,
            M31 = nz, M32 = c2, M33 = n20, M34 = pz,
        };
        RenderObject!.SetTransform(m);

        if (!EmitsLight) return;
        float elevation = EnbX87.AddToFloat(HalfPi, -EnbX87.CrtAcos(DirectionZ));
        Elevation = elevation;
        float t = elevation * InvPi + Half;
        SplineTime = t;
        LightIntensityR!.Evaluate(t, out LightR);
        LightIntensityG!.Evaluate(SplineTime, out LightG);
        LightIntensityB!.Evaluate(SplineTime, out LightB);
        SkyIntensityR!.Evaluate(SplineTime, out SkyR);
        SkyIntensityG!.Evaluate(SplineTime, out SkyG);
        SkyIntensityB!.Evaluate(SplineTime, out SkyB);
        float h = (Elevation + LightRadius) / (LightRadius + LightRadius);
        HorizonFactor = h;
        if (h > One) HorizonFactor = One;
    }

    /// <summary>004F2930: the render object released, +0 = 0.</summary>
    public void Destruct()
    {
        RenderObject?.ReleaseRef();
        RenderObject = null;
    }

    /// <summary>004F2B67..004F2B71: FLD the sphere radius, FDIV +0x10 (the quotient rounded to 24 bits), FLD1, FPATAN
    /// (atan(q / 1) in extended precision, not cut by the precision control), FSTP float +0x1C: the arctangent rounded
    /// once to a float at the store.</summary>
    public static float DefaultLightRadius(float sphereRadius, float distance)
    {
        float q = sphereRadius / distance;
        return (float)Math.Atan2(q, 1.0);
    }

    /// <summary>004F2960(ini, section, client): FindIniSectionByName fails -> null. A new 0x70 object (004F28A0); OBJECT (00B70FA0,
    /// ConfigGetInteger 0), SCALE (00B759E4, 1.0), HUE / SAT / VAL (00B759E0 / DC / D8, 0.0) -> +0 =
    /// CreateClientBaseAssetRenderObject 006F5140(object, client, scale, hsv) (null asserts \"orb->Object\", line 0x83); STARTANGLE,
    /// RX, RZ (0.0), DISTANCE (100.0), ORBITSPERHOUR, PHASEPERHOUR (0.0) into +4..+0x18; EMITS_LIGHT (009CB860, false) into byte
    /// +0x20; when set: LIGHTINTENSITY (default \"LightIntensity.Sun\", 100 bytes) through 00485440 into +0x24..+0x2C, SKYINTENSITY
    /// (\"SkyIntensity.Sun\") into +0x30..+0x38, LIGHTRADIUS (0.0) stored to +0x1C and, when it equals 0.0 (00AE7244) or is
    /// unordered, +0x1C = FPATAN(sphere radius (vt+0xF0 +0xC) / +0x10 (FDIV), 1.0) (DefaultLightRadius). A null render object is
    /// reported right after the create (ReportAssertionFailure "orb-&gt;Object" 00B75990, 00B759A0, 0x83) and, after the light
    /// block, frees the object (pointer = 0); the code then reads FORCE_VISIBLE and faults reading the render object through the
    /// null pointer. FORCE_VISIBLE (false) -> vt+0x194(1); then RenderObjectMakeResourcesInstanceLocal 00496AE0(obj, 1),
    /// 00940FE0(obj, 0x200, 0) and 00940FE0(obj, 0x800, 0).</summary>
    public static EnbOrbitalObject? Load(EnbRetailIniDocument ini, string section, EnbRetailIniDocument basset, IEnbOrbitalClient client)
    {
        if (!ini.TryGetSection(section, out _)) return null;
        var orbital = new EnbOrbitalObject();
        int objectId = EnbRetailIni.GetInt(ini, section, "OBJECT", 0);
        float scale = EnbRetailIni.GetFloat(ini, section, "SCALE", 1f);
        float[] hsv =
        [
            EnbRetailIni.GetFloat(ini, section, "HUE", 0f),
            EnbRetailIni.GetFloat(ini, section, "SAT", 0f),
            EnbRetailIni.GetFloat(ini, section, "VAL", 0f),
        ];
        orbital.RenderObject = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(basset, objectId, client, scale, hsv);
        if (orbital.RenderObject is null) EnbRetailReport.ReportAssertionFailure(0x00B75990, 0x00B759A0, 0x83);
        orbital.StartAngle = EnbRetailIni.GetFloat(ini, section, "STARTANGLE", 0f);
        orbital.Rx = EnbRetailIni.GetFloat(ini, section, "RX", 0f);
        orbital.Rz = EnbRetailIni.GetFloat(ini, section, "RZ", 0f);
        orbital.Distance = EnbRetailIni.GetFloat(ini, section, "DISTANCE", 100f);
        orbital.OrbitsPerHour = EnbRetailIni.GetFloat(ini, section, "ORBITSPERHOUR", 0f);
        orbital.PhasePerHour = EnbRetailIni.GetFloat(ini, section, "PHASEPERHOUR", 0f);
        orbital.EmitsLight = EnbRetailIni.GetBool(ini, section, "EMITS_LIGHT", false);
        if (orbital.EmitsLight)
        {
            string light = EnbRetailIni.GetString(ini, section, "LIGHTINTENSITY", "LightIntensity.Sun", 100);
            client.FindColour(light, ref orbital.LightIntensityR, ref orbital.LightIntensityG, ref orbital.LightIntensityB);
            string sky = EnbRetailIni.GetString(ini, section, "SKYINTENSITY", "SkyIntensity.Sun", 100);
            client.FindColour(sky, ref orbital.SkyIntensityR, ref orbital.SkyIntensityG, ref orbital.SkyIntensityB);
            float radius = EnbRetailIni.GetFloat(ini, section, "LIGHTRADIUS", 0f);
            orbital.LightRadius = radius;
            // 004F2B4D FST +0x1C, FCOMP 0.0 (00AE7244), TEST AH,0x40: equal or unordered.
            if (radius == 0f || float.IsNaN(radius))
                orbital.LightRadius = DefaultLightRadius(orbital.RenderObject!.GetBoundingSphere().Radius, orbital.Distance);
        }
        EnbOrbitalObject? kept = orbital.RenderObject is null ? null : orbital;
        bool forceVisible = EnbRetailIni.GetBool(ini, section, "FORCE_VISIBLE", false);
        var obj = kept!.RenderObject!;
        if (forceVisible) obj.SetForceVisible(true);
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(obj, true);
        EnbRenderObjectInstanceLocal.SetModelBits(obj, 0x200, false);
        EnbRenderObjectInstanceLocal.SetModelBits(obj, 0x800, false);
        return kept;
    }
}
