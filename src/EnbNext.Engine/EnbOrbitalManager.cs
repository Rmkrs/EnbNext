using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The OrbitalManager's view interface (+0x1D0, freed by 004F4FD0): vt+0 the scene the orbitals live in, vt+4 the
/// sector number light_sector%04d.ini is named after.</summary>
public interface IEnbOrbitalViewInterface
{
    /// <summary>vt+0</summary>
    IEnbSceneClass? GetScene();
    /// <summary>vt+4</summary>
    int GetSectorNumber();
}

/// <summary>The OrbitalManager (0x1D4 bytes; MainView +0x140; constructor 004F3250, reset 004F3310, release 004F4FD0,
/// load 004F34C0, light_sector 004F37C0 / 004F38E0). Its loader is MainViewLoadOrbitalIni 00513700 (the only caller of
/// 004F34C0, through thunk 00401FBE; the other reference is 00804CA0), which resets the manager and loads
/// orbital%04d.ini.</summary>
public sealed class EnbOrbitalManager
{
    /// <summary>+0x04 / +0x08 / +0x0C: the orbital vector (inserts 004F5260, erase 004F5500, storage freed by 004F5200).</summary>
    public readonly List<EnbOrbitalObject> Orbitals = [];
    /// <summary>+0x10: the client (MainView +0x4C as 0050BA60 passes it; null when that is no orbital client).</summary>
    public readonly IEnbOrbitalClient? Client;
    /// <summary>+0x14 / +0x18 / +0x1C: the dominant emitter's LIGHTCOLOR x its light intensity, clamped to 0..1.</summary>
    public float DominantLightR, DominantLightG, DominantLightB;
    /// <summary>+0x20 / +0x24 / +0x28: the dominant emitter's direction (0, 0, 1 after a reset or an update start).</summary>
    public float DominantDirectionX, DominantDirectionY, DominantDirectionZ = 1f;
    /// <summary>+0x2C: the dominant emitter's elevation (its +0x48).</summary>
    public float DominantElevation;
    /// <summary>+0x30: the dominant emitter's LIGHTRADIUS (its +0x1C).</summary>
    public float DominantLightRadius;
    /// <summary>+0x34 / +0x38 / +0x3C: the emitters' SKYCOLOR x sky intensity x horizon x unoccluded, summed, clamped.</summary>
    public float SkySumR, SkySumG, SkySumB;
    /// <summary>+0x40 / +0x44 / +0x48: the emitters' LIGHTCOLOR x light intensity x horizon x unoccluded, summed, clamped.</summary>
    public float LightSumR, LightSumG, LightSumB;
    /// <summary>byte +0x4C: a dominant emitter was chosen in the last update.</summary>
    public bool Flag4C;
    /// <summary>+0x50: the nearest orbital edge (distance - radius), at least 1.0.</summary>
    public float MinDistance;
    /// <summary>+0x54: the farthest orbital edge (distance + radius).</summary>
    public float MaxDistance;
    /// <summary>+0x58 / +0x5C / +0x60: the SKYEMISSIVE curves at time 0.</summary>
    public float SkyEmissiveR, SkyEmissiveG, SkyEmissiveB;
    /// <summary>+0x64 / +0x68 / +0x6C: the SKYCOLOR curves.</summary>
    public EnbSplineCurve? SkyColorR, SkyColorG, SkyColorB;
    /// <summary>+0x70 / +0x74 / +0x78: the LIGHTCOLOR curves.</summary>
    public EnbSplineCurve? LightColorR, LightColorG, LightColorB;
    /// <summary>+0x7C / +0x80 / +0x84: the SKYEMISSIVE curves.</summary>
    public EnbSplineCurve? SkyEmissiveCurveR, SkyEmissiveCurveG, SkyEmissiveCurveB;
    /// <summary>+0x88..+0xD4 (5 x 4 floats): [LIGHTS] KEYR/G/B/I, RKEYR/G/B/I, CAMERAR/G/B/I, RCAMERAR/G/B/I,
    /// AMBIENTR/G/B/I.</summary>
    public readonly float[] LightColors = new float[20];
    /// <summary>+0xD8..+0x110 (5 x 3 floats): [LIGHTS] KEYX/Y/Z, RKEYX/Y/Z, CAMERAX/Y/Z, RCAMERAX/Y/Z; the fifth not read.</summary>
    public readonly float[] LightDirections = new float[15];
    /// <summary>+0x114..+0x14C (5 x 3 floats): [PICKER] PKX/Y/Z, PRKX/Y/Z, PCX/Y/Z, PRCX/Y/Z, PAX/Y/Z (reset 0.5, 0.5, 0).</summary>
    public readonly float[] Picker = new float[15];
    /// <summary>+0x150..+0x1CC: 16 (u, v) pairs from a 2-dimensional Halton sequence (009D3CF0(2, 0), 009D3D40 each).</summary>
    public readonly float[] Samples = new float[32];
    /// <summary>+0x1D0: the view interface.</summary>
    public IEnbOrbitalViewInterface? View;
    /// <summary>The basset.ini 006F51D0 reads (its global BE6CE0, loaded on its first use: null until the owner loads it).</summary>
    public EnbRetailIniDocument? Basset;

    /// <summary>004F3250(client, view): byte +0 (the vector's allocator), the empty vector, +0x10 = client, +0x1D0 = view,
    /// 004F3310, then the 16 sample pairs.</summary>
    public EnbOrbitalManager(IEnbOrbitalClient? client, IEnbOrbitalViewInterface? view, EnbRetailIniDocument? basset)
    {
        Client = client;
        View = view;
        Basset = basset;
        Reset();
        var sequence = new EnbHaltonSequence(2);
        for (int i = 0; i < 16; i++) sequence.Next(Samples.AsSpan(i * 2, 2));
    }

    /// <summary>004F3310 (asserts \"ViewInterface\", line 0x126): scene = view vt+0; per orbital: scene vt+0x10(its render
    /// object) when there is a scene, 004F2930, freed; the vector erased; +0x14..+0x48 = 0 with +0x28 = 1.0; byte +0x4C =
    /// 0; +0x64..+0x84 = 0; per i &lt; 5: +0x88 + 16i..+0x94 + 16i = 0, +0xD8 + 12i..+0xE0 + 12i = 0, +0x114 + 12i = 0.5,
    /// +0x118 + 12i = 0.5, +0x11C + 12i = 0; then +0x50 = +0x54 = 1.0, +0x58..+0x60 = 0.</summary>
    public void Reset()
    {
        if (View is null) EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B75A08, 0x00B759A0, 0x126);
        var view = View!;
        var scene = view.GetScene();
        foreach (var orbital in Orbitals)
        {
            if (scene is not null) scene.RemoveRenderObject(orbital.RenderObject!);
            orbital.Destruct();
        }
        Orbitals.Clear();
        ClearState14();
        Flag4C = false;
        SkyColorR = SkyColorG = SkyColorB = null;
        LightColorR = LightColorG = LightColorB = null;
        SkyEmissiveCurveR = SkyEmissiveCurveG = SkyEmissiveCurveB = null;
        for (int i = 0; i < 5; i++)
        {
            LightColors[i * 4] = 0f; LightColors[i * 4 + 1] = 0f; LightColors[i * 4 + 2] = 0f; LightColors[i * 4 + 3] = 0f;
            LightDirections[i * 3] = 0f; LightDirections[i * 3 + 1] = 0f; LightDirections[i * 3 + 2] = 0f;
            Picker[i * 3] = 0.5f; Picker[i * 3 + 1] = 0.5f; Picker[i * 3 + 2] = 0f;
        }
        MinDistance = 1f;
        MaxDistance = 1f;
        SkyEmissiveR = 0f;
        SkyEmissiveG = 0f;
        SkyEmissiveB = 0f;
    }

    /// <summary>+0x14..+0x48 = 0 with +0x28 = 1.0 (004F3310 and 004F45A0 alike).</summary>
    private void ClearState14()
    {
        DominantLightR = 0f; DominantLightG = 0f; DominantLightB = 0f;
        DominantDirectionX = 0f; DominantDirectionY = 0f; DominantDirectionZ = 1f;
        DominantElevation = 0f; DominantLightRadius = 0f;
        SkySumR = 0f; SkySumG = 0f; SkySumB = 0f;
        LightSumR = 0f; LightSumG = 0f; LightSumB = 0f;
    }

    private static readonly float Zero = BitConverter.UInt32BitsToSingle(0);                // 00AE7244
    private static readonly float One = BitConverter.UInt32BitsToSingle(0x3F800000);       // 00AE7240
    private static readonly float SphereScale = BitConverter.UInt32BitsToSingle(0x3F19999A); // 00AEC88C 0.6
    private static readonly float Sixteenth = BitConverter.UInt32BitsToSingle(0x3D800000);  // 00AEC888 0.0625
    private static readonly float TwoPi = BitConverter.UInt32BitsToSingle(0x40C90FDB);      // 00AE9B28

    /// <summary>00941E60 RenderTransformGetTranslation: Validate_Transform (vt+0x4C), then the translation.</summary>
    private static System.Numerics.Vector3 Translation(EnbRenderObjClass obj)
    {
        obj.ValidateTransform();
        return new System.Numerics.Vector3(obj.Transform.M14, obj.Transform.M24, obj.Transform.M34);
    }

    /// <summary>OrbitalManager::Update 004F45A0(camera, time, horizon), in its asm's order (the profiler scope is not
    /// modelled). Each orbital's 004F2CB0(camera, time); +0x14..+0x48 cleared (+0x28 = 1.0), byte +0x4C = 0, best =
    /// -1.0. Pass 1, per emitter: with the horizon flag and +0x68 &lt; 0 (or unordered) +0x6C = 0; else its sphere
    /// (vt+0xF0) with r = radius * 0.6, and per Halton pair (u, v) (+0x150 + 8i): a = u * 2pi, q = FSQRT((1.0 - v) * v),
    /// w = q * r + itself, the sample (cos a * w + cx, sin a * w + cy, cz + (1.0 - (v + v)) * r); the ray from the camera
    /// translation (00941E60) to it (delta, its 004481E0 direction, length FSQRT((dz*dz + dy*dy) + dx*dx)) and a fresh
    /// cast result (fraction 1.0); the first other orbital whose sphere 008C9370 hits counts the sample blocked. +0x6C =
    /// (16 - blocked) FILD * 0.0625. Pass 2, per emitter: no horizon flag -> +0x68 = 1.0; +0x68 &gt; 0 only: strength =
    /// ((r*r + g*g) + b*b) * +0x6C * +0x68 of its light intensity; the first, or one the best is not &gt;= (FCOMP / TEST
    /// AH,0x01), becomes the best. SKYCOLOR (+0x64..+0x6C) at its +0x4C times its sky intensity, then (+0x68 * x) *
    /// +0x6C added into +0x34..+0x3C; LIGHTCOLOR (+0x70..+0x78) times its light intensity likewise into +0x40..+0x48; the
    /// best's light colour into +0x14..+0x1C, its +0x3C..+0x48 into +0x20..+0x2C, its +0x1C into +0x30. Then +0x14..+0x1C
    /// and +0x34..+0x48 clamped: below 0 (or unordered) 0, above 1.0 1.0. Pass 3, per orbital: PHASEPERHOUR equal to 0 (or
    /// unordered) and no horizon flag: unless it is the best, the unit vector from its translation to the best's
    /// (normalised by 00447C40 unless the squared length (x*x + y*y) + z*z is 0 or unordered) and the camera translation
    /// into 0075B8F0; otherwise 0075B7B0(render object, time * PHASEPERHOUR).</summary>
    public void Update(EnbRenderObjClass camera, float time, bool horizon)
    {
        foreach (var orbital in Orbitals) orbital.Update(camera, time);
        ClearState14();
        Flag4C = false;
        float best = -1f;
        foreach (var orbital in Orbitals)
        {
            if (!orbital.EmitsLight) continue;
            if (horizon && !(orbital.HorizonFactor >= Zero))
            {
                orbital.Unoccluded = 0f;
                continue;
            }
            EnbSphereClass sphere = orbital.RenderObject!.GetBoundingSphere();
            float radius = sphere.Radius * SphereScale;
            int blocked = 0;
            for (int i = 0; i < 16; i++)
            {
                float u = Samples[i * 2], v = Samples[i * 2 + 1];
                float a = u * TwoPi;
                var result = new EnbCastResultStruct { Fraction = 1f };
                float q = One - v;
                q = q * v;
                q = (float)Math.Sqrt(q);
                float w = q * radius;
                w = w + w;
                float sinA = (float)Math.Sin(a);
                float cosA = (float)Math.Cos(a);
                float hz = v + v;
                hz = One - hz;
                hz = hz * radius;
                float cw = cosA * w;
                float sw = sinA * w;
                float sz = sphere.Center.Z + hz;
                float sy = sw + sphere.Center.Y;
                float sx = cw + sphere.Center.X;
                var start = Translation(camera);
                float ddz = sz - start.Z;
                float ddy = sy - start.Y;
                float ddx = sx - start.X;
                var ray = new EnbLineSegClass
                {
                    P0 = start,
                    P1 = new System.Numerics.Vector3(sx, sy, sz),
                    Delta = new System.Numerics.Vector3(ddx, ddy, ddz),
                };
                ray.Direction = EnbFrustumClass.Normalize(ray.Delta);
                float length2 = ddz * ddz + ddy * ddy;
                length2 = length2 + ddx * ddx;
                ray.Length = (float)Math.Sqrt(length2);
                foreach (var other in Orbitals)
                {
                    if (ReferenceEquals(other, orbital)) continue;
                    EnbSphereClass target = other.RenderObject!.GetBoundingSphere();
                    if (EnbCollisionMath.CastLineSphere(ray, target, ref result))
                    {
                        blocked++;
                        break;
                    }
                }
            }
            orbital.Unoccluded = EnbX87.MulI32(16 - blocked, Sixteenth);
        }

        EnbOrbitalObject? dominant = null;
        foreach (var orbital in Orbitals)
        {
            if (!orbital.EmitsLight) continue;
            if (!horizon) orbital.HorizonFactor = One;
            if (!(orbital.HorizonFactor > Zero)) continue;
            bool take = false;
            float strength = orbital.LightR * orbital.LightR + orbital.LightG * orbital.LightG;
            strength = strength + orbital.LightB * orbital.LightB;
            strength = strength * orbital.Unoccluded;
            strength = strength * orbital.HorizonFactor;
            if (!Flag4C)
            {
                best = strength;
                Flag4C = true;
                take = true;
            }
            else if (!(best >= strength))
            {
                best = strength;
                take = true;
            }
            SkyColorR!.Evaluate(orbital.SplineTime, out float sr);
            SkyColorG!.Evaluate(orbital.SplineTime, out float sg);
            SkyColorB!.Evaluate(orbital.SplineTime, out float sb);
            sr = sr * orbital.SkyR;
            sg = sg * orbital.SkyG;
            sb = sb * orbital.SkyB;
            float horizonFactor = orbital.HorizonFactor, unoccluded = orbital.Unoccluded;
            float tb = horizonFactor * sb;
            float tg = horizonFactor * sg;
            float tr = horizonFactor * sr;
            tb = tb * unoccluded;
            tg = tg * unoccluded;
            tr = tr * unoccluded;
            SkySumR = tr + SkySumR;
            SkySumG = tg + SkySumG;
            SkySumB = tb + SkySumB;
            LightColorR!.Evaluate(orbital.SplineTime, out float lr);
            LightColorG!.Evaluate(orbital.SplineTime, out float lg);
            LightColorB!.Evaluate(orbital.SplineTime, out float lb);
            lr = lr * orbital.LightR;
            lg = lg * orbital.LightG;
            lb = lb * orbital.LightB;
            horizonFactor = orbital.HorizonFactor;
            unoccluded = orbital.Unoccluded;
            tb = horizonFactor * lb;
            tg = horizonFactor * lg;
            tr = horizonFactor * lr;
            tb = tb * unoccluded;
            tg = tg * unoccluded;
            tr = tr * unoccluded;
            LightSumR = tr + LightSumR;
            LightSumG = tg + LightSumG;
            LightSumB = tb + LightSumB;
            if (take)
            {
                DominantLightR = lr;
                DominantLightG = lg;
                DominantLightB = lb;
                DominantDirectionX = orbital.DirectionX;
                DominantDirectionY = orbital.DirectionY;
                DominantDirectionZ = orbital.DirectionZ;
                DominantElevation = orbital.Elevation;
                DominantLightRadius = orbital.LightRadius;
                dominant = orbital;
            }
        }
        DominantLightR = Clamp(DominantLightR);
        DominantLightG = Clamp(DominantLightG);
        DominantLightB = Clamp(DominantLightB);
        SkySumR = Clamp(SkySumR);
        SkySumG = Clamp(SkySumG);
        SkySumB = Clamp(SkySumB);
        LightSumR = Clamp(LightSumR);
        LightSumG = Clamp(LightSumG);
        LightSumB = Clamp(LightSumB);

        foreach (var orbital in Orbitals)
        {
            float phase = orbital.PhasePerHour;
            if ((phase == Zero || float.IsNaN(phase)) && !horizon)
            {
                if (ReferenceEquals(orbital, dominant)) continue;
                var from = Translation(orbital.RenderObject!);
                var to = Translation(dominant!.RenderObject!);
                float dz = to.Z - from.Z;
                float dy = to.Y - from.Y;
                float dx = to.X - from.X;
                float length2 = dx * dx + dy * dy;
                length2 = length2 + dz * dz;
                if (length2 != Zero && !float.IsNaN(length2))
                {
                    double scale = EnbCollisionMath.InvSqrt(length2);
                    dx = (float)(scale * dx);
                    dy = (float)(scale * dy);
                    dz = (float)(scale * dz);
                }
                var cameraPosition = Translation(camera);
                EnbPlanetPhase.FaceLight(orbital.RenderObject, new System.Numerics.Vector3(dx, dy, dz), cameraPosition);
            }
            else
            {
                float t = time * phase;
                EnbPlanetPhase.Spin(orbital.RenderObject, t);
            }
        }
    }

    /// <summary>The clamps after pass 2: FCOM 0 with TEST AH,0x01 (below or unordered) -> 0; FCOM 1.0 with TEST AH,0x41
    /// clear (above) -> 1.0.</summary>
    private static float Clamp(float x) => !(x >= Zero) ? Zero : (x > One ? One : x);

    /// <summary>004F5090(render object): the unoccluded fraction (+0x6C) of the first orbital holding it, else 1.0.</summary>
    public float GetUnoccluded(EnbRenderObjClass? obj)
    {
        foreach (var orbital in Orbitals)
            if (ReferenceEquals(orbital.RenderObject, obj)) return orbital.Unoccluded;
        return One;
    }

    /// <summary>004F4FD0: 004F3310; (asserts \"ViewInterface\", line 0x2D8) the view freed, +0x1D0 = 0; the vector's
    /// storage freed.</summary>
    public void Release()
    {
        Reset();
        if (View is null) EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B75A08, 0x00B759A0, 0x2D8);
        View = null;
        Orbitals.Clear();
    }

    /// <summary>004F34C0(ini) (asserts \"ViewInterface\" line 0x150 and \"OrbitalScene\" line 0x152): scene = view vt+0;
    /// [ORBITALS] (00B75A80) LIGHTCOLOR (\"LightColor.Earth\") through 00485440 on client +0x1148 into +0x70..+0x78,
    /// SKYCOLOR (\"SkyColor.Earth\") into +0x64..+0x6C, SKYEMISSIVE (\"SkyEmissive.Default\") into +0x7C..+0x84 (100-byte
    /// strings); 004F37C0(ini); NUM_ORBITALS (0); for i &lt; it: \"ORBITAL%3.3d\" through 004F2960(ini, name, +0x10); a
    /// loaded one is appended (004F5260), added to the scene (vt+0xC), and with r = its render object's sphere radius
    /// (vt+0xF0 +0xC): the first sets +0x50 = distance - r and +0x54 = r + distance, later ones keep +0x50 the smaller of
    /// itself and distance - r and +0x54 the larger of itself and r + distance (the asm's FCOM order). Then +0x50 &lt; 1.0
    /// (00AE7240) -> 1.0; +0x54 &lt; +0x50 -> +0x50 + 1.0; the SKYEMISSIVE curves at 0 (vt+0x14) into +0x58..+0x60.</summary>
    public void LoadIni(IEnbFileFactory files, EnbRetailIniDocument ini)
    {
        if (View is null) EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B75A08, 0x00B759A0, 0x150);
        var view = View!;
        var scene = view.GetScene();
        if (scene is null) EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B75AB0, 0x00B759A0, 0x152);
        var client = Client!;
        string name = EnbRetailIni.GetString(ini, "ORBITALS", "LIGHTCOLOR", "LightColor.Earth", 100);
        client.FindColour(name, ref LightColorR, ref LightColorG, ref LightColorB);
        name = EnbRetailIni.GetString(ini, "ORBITALS", "SKYCOLOR", "SkyColor.Earth", 100);
        client.FindColour(name, ref SkyColorR, ref SkyColorG, ref SkyColorB);
        name = EnbRetailIni.GetString(ini, "ORBITALS", "SKYEMISSIVE", "SkyEmissive.Default", 100);
        client.FindColour(name, ref SkyEmissiveCurveR, ref SkyEmissiveCurveG, ref SkyEmissiveCurveB);
        LoadLightSector(files, ini);
        int count = EnbRetailIni.GetInt(ini, "ORBITALS", "NUM_ORBITALS", 0);
        bool first = true;
        for (int i = 0; i < count; i++)
        {
            string section = "ORBITAL" + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture);
            var orbital = EnbOrbitalObject.Load(ini, section,
                Basset!, client);
            if (orbital is null) continue;
            Orbitals.Add(orbital);
            scene!.AddRenderObject(orbital.RenderObject!);
            float r = orbital.RenderObject!.GetBoundingSphere().Radius;
            if (first)
            {
                first = false;
                MinDistance = orbital.Distance - r;
                MaxDistance = r + orbital.Distance;
            }
            else
            {
                float near = orbital.Distance - r;
                float old = MinDistance;
                MinDistance = !(old >= near) ? old : near;
                float far = r + orbital.Distance;
                old = MaxDistance;
                MaxDistance = old > far ? old : far;
            }
        }
        if (MinDistance < 1f) MinDistance = 1f;
        if (MaxDistance < MinDistance) MaxDistance = MinDistance + 1f;
        SkyEmissiveCurveR!.Evaluate(0f, out SkyEmissiveR);
        SkyEmissiveCurveG!.Evaluate(0f, out SkyEmissiveG);
        SkyEmissiveCurveB!.Evaluate(0f, out SkyEmissiveB);
    }

    /// <summary>004F37C0(fallback) (asserts \"ViewInterface\", line 0x186): \"light_sector%04d.ini\" (00B75AC0) of view vt+4
    /// loaded from file; not loaded: without a fallback return false, else the fallback document is read; 004F38E0 on the
    /// document; true.</summary>
    public bool LoadLightSector(IEnbFileFactory files, EnbRetailIniDocument? fallback)
    {
        if (View is null) EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B75A08, 0x00B759A0, 0x186);
        var view = View!;
        string file = "light_sector" + view.GetSectorNumber().ToString("0000", System.Globalization.CultureInfo.InvariantCulture) + ".ini";
        var doc = EnbRenderStateListStore.ReadIni(files, file);
        if (doc is null)
        {
            if (fallback is null) return false;
            doc = fallback;
        }
        ReadLights(doc);
        return true;
    }

    /// <summary>004F3EF0 (the only reference is thunk 00403599): a new document (009C7C60); 009CA8F0 ("%f" 00B71A44 of the
    /// float, then 009CAAF0) per key in 004F38E0's order from the same fields; the name "light_sector%04d.ini" of view
    /// vt+4; 009C8BD0 saves it: here it is given to <paramref name="save"/> with its entries in the order they were set; the document destroyed.</summary>
    public void SaveLights(Action<string, IReadOnlyList<(string Section, string Key, string Value)>> save)
    {
        var entries = new List<(string Section, string Key, string Value)>();
        void Set(string section, string key, float value)
            => entries.Add((section, key, ((double)value).ToString("F6", System.Globalization.CultureInfo.InvariantCulture)));
        for (int group = 0; group < 5; group++)
        {
            for (int c = 0; c < 4; c++) Set("LIGHTS", ColorKeys[group * 4 + c], LightColors[group * 4 + c]);
            if (group == 4) break;
            for (int c = 0; c < 3; c++) Set("LIGHTS", DirectionKeys[group * 3 + c], LightDirections[group * 3 + c]);
        }
        for (int i = 0; i < 15; i++) Set("PICKER", PickerKeys[i], Picker[i]);
        string file = "light_sector" + View!.GetSectorNumber().ToString("0000", System.Globalization.CultureInfo.InvariantCulture) + ".ini";
        save(file, entries);
    }

    /// <summary>004F50D0(i): +0x88 + 16i, light group i's colour and intensity (R, G, B, I).</summary>
    public Span<float> GetLightColor(int i) => LightColors.AsSpan(i * 4, 4);

    /// <summary>004F5100(i, src): the four floats of src into +0x88 + 16i.</summary>
    public void SetLightColor(int i, ReadOnlySpan<float> src) => src[..4].CopyTo(LightColors.AsSpan(i * 4, 4));

    /// <summary>004F5140(i): +0xD8 + 12i (this + (3i + 0x36) * 4), light group i's direction.</summary>
    public Span<float> GetLightDirection(int i) => LightDirections.AsSpan(i * 3, 3);

    /// <summary>004F5160(i, src): the three floats of src into +0xD8 + 12i.</summary>
    public void SetLightDirection(int i, ReadOnlySpan<float> src) => src[..3].CopyTo(LightDirections.AsSpan(i * 3, 3));

    /// <summary>004F51A0(i): +0x114 + 12i (this + (3i + 0x45) * 4), picker group i.</summary>
    public Span<float> GetPicker(int i) => Picker.AsSpan(i * 3, 3);

    /// <summary>004F51C0(i, src): the three floats of src into +0x114 + 12i.</summary>
    public void SetPicker(int i, ReadOnlySpan<float> src) => src[..3].CopyTo(Picker.AsSpan(i * 3, 3));

    private static readonly string[] ColorKeys =
    [
        "KEYR", "KEYG", "KEYB", "KEYI", "RKEYR", "RKEYG", "RKEYB", "RKEYI", "CAMERAR", "CAMERAG", "CAMERAB", "CAMERAI",
        "RCAMERAR", "RCAMERAG", "RCAMERAB", "RCAMERAI", "AMBIENTR", "AMBIENTG", "AMBIENTB", "AMBIENTI",
    ];

    private static readonly string[] DirectionKeys =
        ["KEYX", "KEYY", "KEYZ", "RKEYX", "RKEYY", "RKEYZ", "CAMERAX", "CAMERAY", "CAMERAZ", "RCAMERAX", "RCAMERAY", "RCAMERAZ"];

    private static readonly string[] PickerKeys =
        ["PKX", "PKY", "PKZ", "PRKX", "PRKY", "PRKZ", "PCX", "PCY", "PCZ", "PRCX", "PRCY", "PRCZ", "PAX", "PAY", "PAZ"];

    /// <summary>004F38E0(ini): [LIGHTS] (00B75C78) through 009CA770 with 0.0, in the code's order: KEYR/G/B/I (+0x88..+0x94),
    /// KEYX/Y/Z (+0xD8..+0xE0), RKEYR/G/B/I (+0x98..), RKEYX/Y/Z (+0xE4..), CAMERAR/G/B/I (+0xA8..), CAMERAX/Y/Z (+0xF0..),
    /// RCAMERAR/G/B/I (+0xB8..), RCAMERAX/Y/Z (+0xFC..), AMBIENTR/G/B/I (+0xC8..); then [PICKER] (00B75B2C) X / Y with
    /// 0.5 and Z with 0.0: PK, PRK, PC, PRC, PA (+0x114..+0x14C).</summary>
    public void ReadLights(EnbRetailIniDocument ini)
    {
        for (int group = 0; group < 5; group++)
        {
            for (int c = 0; c < 4; c++)
                LightColors[group * 4 + c] = EnbRetailIni.GetFloat(ini, "LIGHTS", ColorKeys[group * 4 + c], 0f);
            if (group == 4) break;
            for (int c = 0; c < 3; c++)
                LightDirections[group * 3 + c] = EnbRetailIni.GetFloat(ini, "LIGHTS", DirectionKeys[group * 3 + c], 0f);
        }
        for (int i = 0; i < 15; i++)
            Picker[i] = EnbRetailIni.GetFloat(ini, "PICKER", PickerKeys[i], i % 3 == 2 ? 0f : 0.5f);
    }
}
