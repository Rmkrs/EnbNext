using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Direct3D 8 fixed-function per-vertex lighting, as the adapter's GL program evaluates it from the device state
/// (render states LIGHTING 0x89, AMBIENT 0x8B, COLORVERTEX 0x8D, LOCALVIEWER 0x8E, NORMALIZENORMALS 0x8F, the material
/// sources DIFFUSE 0x91 / SPECULAR 0x92 / AMBIENT 0x93 / EMISSIVE 0x94 (D3DMCS: 0 material, 1 colour 1, 2 colour 2),
/// SPECULARENABLE 0x1D; the D3DMATERIAL8; up to four enabled D3DLIGHT8). This C# form is the reference the GLSL in
/// EnbOpenGlDX8Program mirrors line for line, and the uniform layout both read.</summary>
public static class EnbOpenGlDX8Lighting
{
    /// <summary>The lights the program evaluates.</summary>
    public const int MaxLights = 4;
    /// <summary>vec4s in uLighting: flags, sources, global ambient, Md, Ma, Ms, Me, (power, normalize, has colour 1, has
    /// colour 2), camera position, the direction to the far viewer.</summary>
    public const int GlobalVectors = 10;
    /// <summary>vec4s per light in uLights: diffuse, specular, ambient, (position, range), (direction, falloff), (att0,
    /// att1, att2, type), (cos theta/2, cos phi/2, enabled, 0).</summary>
    public const int LightVectors = 7;

    /// <summary>The enabled lights of one draw, at most MaxLights, held inline.</summary>
    public struct LightSet
    {
        [System.Runtime.CompilerServices.InlineArray(MaxLights)]
        private struct Slots { private EnbDX8Light _first; }

        private Slots _slots;
        /// <summary>The lights added.</summary>
        public int Count { get; private set; }
        public readonly EnbDX8Light this[int index] => _slots[index];
        public void Add(in EnbDX8Light light) => _slots[Count++] = light;
    }

    /// <summary>What one draw's lighting reads.</summary>
    public readonly record struct State(
        bool Lighting, bool ColorVertex, bool LocalViewer, bool NormalizeNormals, bool SpecularEnable,
        uint DiffuseSource, uint SpecularSource, uint AmbientSource, uint EmissiveSource,
        Vector4 GlobalAmbient, EnbDX8Material Material, LightSet Lights, Vector3 CameraPosition,
        bool HasColor1, bool HasColor2)
    {
        /// <summary>Without LOCALVIEWER the direction from every vertex to the viewer: camera-space (0, 0, -1) in world space, the
        /// third row of the view's inverse turned round. The SDK writes the half vector as norm((0, 0, 1) + Ldir) with Ldir the way
        /// the light travels, which is this one's opposite on both sides; the d3d9 test of Wine, made on Windows, has a light along
        /// +Z shine on a surface that faces the camera.</summary>
        public Vector3 FarViewer { get; init; } = -Vector3.UnitZ;
    }

    /// <summary>D3D8's normal transform, brought to world space: the normal through the inverse transpose of the world's
    /// 3x3 (with a rigid view this is World*View's, less the view's rotation). Not normalized: NORMALIZENORMALS decides.</summary>
    public static Vector3 TransformNormal(Vector3 normal, in Matrix4x4 world)
    {
        var w3 = new Matrix4x4(world.M11, world.M12, world.M13, 0, world.M21, world.M22, world.M23, 0, world.M31, world.M32, world.M33, 0, 0, 0, 0, 1);
        Matrix4x4.Invert(w3, out var inverse);
        return Vector3.TransformNormal(normal, Matrix4x4.Transpose(inverse));
    }

    /// <summary>A D3DCOLOR (A8R8G8B8) as a 0..1 colour.</summary>
    public static Vector4 FromD3DColor(uint color)
        => new(((color >> 16) & 0xFF) / 255f, ((color >> 8) & 0xFF) / 255f, (color & 0xFF) / 255f, (color >> 24) / 255f);

    /// <summary>The vertex's diffuse and specular colours for a world-space position and normal.</summary>
    public static (Vector4 Diffuse, Vector4 Specular) Evaluate(in State s, Vector3 position, Vector3 normal, Vector4 color1, Vector4 color2)
    {
        if (!s.Lighting)
            return (s.HasColor1 ? color1 : Vector4.One, s.HasColor2 ? color2 : Vector4.Zero);
        Vector4 md = Source(s, s.DiffuseSource, s.Material.Diffuse, color1, color2);
        Vector4 ms = Source(s, s.SpecularSource, s.Material.Specular, color1, color2);
        Vector4 ma = Source(s, s.AmbientSource, s.Material.Ambient, color1, color2);
        Vector4 me = Source(s, s.EmissiveSource, s.Material.Emissive, color1, color2);
        Vector3 n = s.NormalizeNormals ? Vector3.Normalize(normal) : normal;
        Vector3 ambient = Vector3.Zero, diffuse = Vector3.Zero, specular = Vector3.Zero;
        for (int i = 0; i < s.Lights.Count; i++)
        {
            var light = s.Lights[i];
            Vector3 toLight;
            float attenuation = 1f, spot = 1f;
            if (light.Type == 3)
            {
                toLight = Vector3.Normalize(-light.Direction);
            }
            else
            {
                Vector3 offset = light.Position - position;
                float d = offset.Length();
                if (d > light.Range) continue;
                toLight = offset / d;
                attenuation = 1f / (light.Attenuation0 + light.Attenuation1 * d + light.Attenuation2 * d * d);
                if (light.Type == 2)
                {
                    float rho = Vector3.Dot(-toLight, Vector3.Normalize(light.Direction));
                    float cosTheta = MathF.Cos(light.Theta * 0.5f), cosPhi = MathF.Cos(light.Phi * 0.5f);
                    spot = rho > cosTheta ? 1f : rho <= cosPhi ? 0f : MathF.Pow((rho - cosPhi) / (cosTheta - cosPhi), light.Falloff);
                }
            }
            float factor = attenuation * spot;
            ambient += Xyz(light.Ambient) * factor;
            float nDotL = MathF.Max(Vector3.Dot(n, toLight), 0f);
            diffuse += Xyz(light.Diffuse) * (nDotL * factor);
            if (s.SpecularEnable && nDotL > 0f)
            {
                Vector3 view = s.LocalViewer ? Vector3.Normalize(s.CameraPosition - position) : s.FarViewer;
                Vector3 half = Vector3.Normalize(view + toLight);
                // Only where the normal looks at the half vector: a power of 0 gives 1 there, and 0 to the 0 is open in GLSL.
                float nDotH = Vector3.Dot(n, half);
                if (nDotH > 0f) specular += Xyz(light.Specular) * (MathF.Pow(nDotH, s.Material.Power) * factor);
            }
        }
        Vector3 rgb = Xyz(me) + Xyz(ma) * (Xyz(s.GlobalAmbient) + ambient) + Xyz(md) * diffuse;
        Vector4 outDiffuse = new(Vector3.Clamp(rgb, Vector3.Zero, Vector3.One), md.W);
        Vector4 outSpecular = s.SpecularEnable ? new(Vector3.Clamp(Xyz(ms) * specular, Vector3.Zero, Vector3.One), ms.W) : Vector4.Zero;
        return (outDiffuse, outSpecular);
    }

    // D3DMCS: the material, or colour 1 / colour 2 when COLORVERTEX is on and the vertex has it.
    private static Vector4 Source(in State s, uint source, Vector4 material, Vector4 color1, Vector4 color2)
    {
        if (!s.ColorVertex) return material;
        if (source == 1 && s.HasColor1) return color1;
        if (source == 2 && s.HasColor2) return color2;
        return material;
    }

    private static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);

    /// <summary>The state as the program's uniforms: GlobalVectors vec4s, and MaxLights * LightVectors vec4s (0 for a light not
    /// there).</summary>
    public static void Pack(in State s, Span<Vector4> globals, Span<Vector4> lights)
    {
        globals[0] = new(B(s.Lighting), B(s.ColorVertex), B(s.LocalViewer), B(s.SpecularEnable));
        globals[1] = new(s.DiffuseSource, s.SpecularSource, s.AmbientSource, s.EmissiveSource);
        globals[2] = s.GlobalAmbient;
        globals[3] = s.Material.Diffuse;
        globals[4] = s.Material.Ambient;
        globals[5] = s.Material.Specular;
        globals[6] = s.Material.Emissive;
        globals[7] = new(s.Material.Power, B(s.NormalizeNormals), B(s.HasColor1), B(s.HasColor2));
        globals[8] = new(s.CameraPosition, 1f);
        globals[9] = new(s.FarViewer, 0f);
        lights.Clear();
        for (int i = 0; i < s.Lights.Count; i++)
        {
            var l = s.Lights[i];
            int at = i * LightVectors;
            lights[at] = l.Diffuse;
            lights[at + 1] = l.Specular;
            lights[at + 2] = l.Ambient;
            lights[at + 3] = new(l.Position, l.Range);
            lights[at + 4] = new(l.Direction, l.Falloff);
            lights[at + 5] = new(l.Attenuation0, l.Attenuation1, l.Attenuation2, l.Type);
            lights[at + 6] = new(MathF.Cos(l.Theta * 0.5f), MathF.Cos(l.Phi * 0.5f), 1f, 0f);
        }
    }

    private static float B(bool value) => value ? 1f : 0f;

    /// <summary>The GLSL of Evaluate (shared by both shader dialects; `attribute`/`in` and `varying`/`out` come from the
    /// caller).</summary>
    /// <remarks>uPixel is the caller's (EnbOpenGlDX8Program.PixelStateGlsl).</remarks>
    public const string Glsl = """
        uniform vec4 uLighting[10];
        uniform vec4 uLights[28];
        vec4 ffSource(float source, vec4 material, vec4 c1, vec4 c2){
            if (uLighting[0].y < 0.5) return material;
            if (source == 1.0 && uLighting[7].z > 0.5) return c1;
            if (source == 2.0 && uLighting[7].w > 0.5) return c2;
            return material;
        }
        void ffLight(vec3 p, vec3 n, vec4 c1, vec4 c2, out vec4 outDiffuse, out vec4 outSpecular){
            if (uLighting[0].x < 0.5){
                outDiffuse = uLighting[7].z > 0.5 ? c1 : vec4(1.0);
                outSpecular = uLighting[7].w > 0.5 ? c2 : vec4(0.0);
                return;
            }
            vec4 md = ffSource(uLighting[1].x, uLighting[3], c1, c2);
            vec4 ms = ffSource(uLighting[1].y, uLighting[5], c1, c2);
            vec4 ma = ffSource(uLighting[1].z, uLighting[4], c1, c2);
            vec4 me = ffSource(uLighting[1].w, uLighting[6], c1, c2);
            if (uLighting[7].y > 0.5) n = normalize(n);
            vec3 ambient = vec3(0.0), diffuse = vec3(0.0), specular = vec3(0.0);
            for (int i = 0; i < 4; i++){
                int at = i * 7;
                if (uLights[at + 6].z < 0.5) continue;
                vec3 toLight;
                float attenuation = 1.0, spot = 1.0;
                float type = uLights[at + 5].w;
                if (type == 3.0){
                    toLight = normalize(-uLights[at + 4].xyz);
                } else {
                    vec3 offset = uLights[at + 3].xyz - p;
                    float d = length(offset);
                    if (d > uLights[at + 3].w) continue;
                    toLight = offset / d;
                    attenuation = 1.0 / (uLights[at + 5].x + uLights[at + 5].y * d + uLights[at + 5].z * d * d);
                    if (type == 2.0){
                        float rho = dot(-toLight, normalize(uLights[at + 4].xyz));
                        float cosTheta = uLights[at + 6].x, cosPhi = uLights[at + 6].y;
                        spot = rho > cosTheta ? 1.0 : (rho <= cosPhi ? 0.0 : pow((rho - cosPhi) / (cosTheta - cosPhi), uLights[at + 4].w));
                    }
                }
                float factor = attenuation * spot;
                ambient += uLights[at + 2].xyz * factor;
                float nDotL = max(dot(n, toLight), 0.0);
                diffuse += uLights[at].xyz * (nDotL * factor);
                if (uLighting[0].w > 0.5 && nDotL > 0.0){
                    vec3 view = uLighting[0].z > 0.5 ? normalize(uLighting[8].xyz - p) : uLighting[9].xyz;
                    vec3 halfway = normalize(view + toLight);
                    float nDotH = dot(n, halfway);
                    if (nDotH > 0.0) specular += uLights[at + 1].xyz * (pow(nDotH, uLighting[7].x) * factor);
                }
            }
            vec3 rgb = me.xyz + ma.xyz * (uLighting[2].xyz + ambient) + md.xyz * diffuse;
            outDiffuse = vec4(clamp(rgb, 0.0, 1.0 + uPixel[0].w), md.w);
            outSpecular = uLighting[0].w > 0.5 ? vec4(clamp(ms.xyz * specular, 0.0, 1.0 + uPixel[0].w), ms.w) : vec4(0.0);
        }

        """;
}
