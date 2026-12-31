using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client's planet steps the OrbitalManager update 004F45A0 drives (game code): 0075B7B0 (spin by the
/// PHASEPERHOUR angle), 0075B8F0 (turn the day / night terminator toward the dominant light) and 0075BB50 (write the
/// phase into the "plt_dn" texture's LinearOffset mapper).</summary>
public static class EnbPlanetPhase
{
    /// <summary>DAT_00B71EEC: the planet name prefix (3 bytes compared).</summary>
    public const string PlanetPrefix = "plt";
    /// <summary>DAT_00B9AE70 s_plt_dn: the day / night texture prefix (6 bytes compared).</summary>
    public const string DayNightPrefix = "plt_dn";

    private static readonly float Zero = BitConverter.UInt32BitsToSingle(0);                 // 00AE7244
    private static readonly float One = BitConverter.UInt32BitsToSingle(0x3F800000);        // 00AE7240
    private static readonly float TwoPi = BitConverter.UInt32BitsToSingle(0x40C90FDB);      // 00AE9B28
    private static readonly float InvTwoPi = BitConverter.UInt32BitsToSingle(0x3E22F983);   // 00B03CA8
    private static readonly float RateScale = BitConverter.UInt32BitsToSingle(0xBA83126F);  // 00AEAA1C -0.001

    /// <summary>The copy, _strlwr (00A27F25: A..Z only) and strncmp(text, prefix, prefix length) the three functions do:
    /// a null text compares as the empty string; a shorter text differs at its terminator.</summary>
    public static bool StartsWithLowered(string? text, string prefix)
    {
        text ??= string.Empty;
        if (text.Length < prefix.Length) return false;
        for (int i = 0; i < prefix.Length; i++)
        {
            char ch = text[i];
            if (ch >= 'A' && ch <= 'Z') ch = (char)(ch + 32);
            if (ch != prefix[i]) return false;
        }
        return true;
    }

    /// <summary>0075B7B0(obj, angle): null does nothing; the name (vt+0x10) lowercased starting with \"plt\" -&gt;
    /// 0075BB50(obj, angle).</summary>
    public static void Spin(EnbRenderObjClass? obj, float angle)
    {
        if (obj is null) return;
        if (StartsWithLowered(obj.GetName(), PlanetPrefix)) SetPhase(obj, angle);
    }

    /// <summary>0075B8F0(obj, light, camera), in its asm's float order: null does nothing; not a \"plt\" name nothing.
    /// v = camera - translation (00941E60), squared length (x*x + y*y) + z*z; unless it is 0 (or unordered, TEST AH,0x40)
    /// each component times 00447C40's factor. c = (v.y*L.z - v.z*L.y, v.z*L.x - v.x*L.z, v.x*L.y - v.y*L.x); n =
    /// FSQRT((c.z*c.z + c.y*c.y) + c.x*c.x) stored as float, negated when c.z &lt; 0 (or unordered); a = FPATAN(n,
    /// (v.y*L.y + v.x*L.x) + v.z*L.z), plus 2pi when below 0 (or unordered); phase = 1.0 - a * (1/2pi) -&gt; 0075BB50.</summary>
    public static void FaceLight(EnbRenderObjClass? obj, Vector3 light, Vector3 camera)
    {
        if (obj is null) return;
        if (!StartsWithLowered(obj.GetName(), PlanetPrefix)) return;
        obj.ValidateTransform();
        var p = new Vector3(obj.Transform.M14, obj.Transform.M24, obj.Transform.M34);
        float vz = camera.Z - p.Z;
        float vy = camera.Y - p.Y;
        float vx = camera.X - p.X;
        float length2 = vx * vx + vy * vy;
        length2 = length2 + vz * vz;
        if (length2 != Zero && !float.IsNaN(length2))
        {
            double scale = EnbCollisionMath.InvSqrt(length2);
            vx = (float)(scale * vx);
            vy = (float)(scale * vy);
            vz = (float)(scale * vz);
        }
        float c0 = vy * light.Z - vz * light.Y;
        float c1 = vz * light.X - vx * light.Z;
        float c2 = vx * light.Y - vy * light.X;
        float n2 = c2 * c2 + c1 * c1;
        n2 = n2 + c0 * c0;
        float n = (float)Math.Sqrt(n2);
        float dot = vy * light.Y + vx * light.X;
        dot = dot + vz * light.Z;
        double sine = n;
        if (!(c2 >= Zero)) sine = -sine;
        double angle = Math.Atan2(sine, dot);
        float scaled = !(angle >= Zero)
            ? EnbX87.AddToFloat(angle, TwoPi) * InvTwoPi
            : EnbX87.MulToFloat(angle, InvTwoPi);
        SetPhase(obj, One - scaled);
    }

    /// <summary>0075BB50(obj, phase): Class_ID (vt+0xC) 0 (a mesh): its model (0093EDB0, referenced); for each pass of the
    /// current description (+0x7C, count +0x00 read per pass) and stage 0..1: a whole-pass texture (+0x74 + (p*2+s)*4)
    /// whose name (+0x38) lowercased starts with \"plt_dn\" (strncmp 6), the pass's vertex material (+0xA4 + p*4) mapper
    /// of the stage (+0x20 + s*4) non-null with Mapper_ID (vt+8) 1: its +0x1C / +0x20 = 0, then each times -0.001
    /// (00AEAA1C), +0x14 = phase, +0x18 = 0; the model released. Any other class: each sub-object (vt+0x60 / vt+0x64,
    /// referenced) recursively, then released.</summary>
    public static void SetPhase(EnbRenderObjClass obj, float phase)
    {
        if (obj.GetClassId() == 0)
        {
            var model = ((EnbMeshClass)obj).Model!;
            model.AddRef();
            var description = model.CurrentMaterial;
            for (int pass = 0; pass < description.PassCount; pass++)
            {
                for (int stage = 0; stage < 2; stage++)
                {
                    var texture = description.Textures[pass * 2 + stage];
                    if (texture is null) continue;
                    if (!StartsWithLowered(texture.Name, DayNightPrefix)) continue;
                    var material = description.VertexMaterials[pass]!;
                    var mapper = material.Mappers[stage];
                    if (mapper is null || mapper.GetMapperId() != 1) continue;
                    var linear = (EnbLinearOffsetMapperClass)mapper;
                    linear.UPerMs = 0f;
                    linear.VPerMs = 0f;
                    linear.UPerMs = linear.UPerMs * RateScale;
                    linear.VPerMs = linear.VPerMs * RateScale;
                    linear.UCurrent = phase;
                    linear.VCurrent = 0f;
                }
            }
            model.ReleaseRef();
            return;
        }
        int count = obj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = obj.GetSubObject(i);
            SetPhase(sub!, phase);
            sub?.ReleaseRef();
        }
    }
}
