using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client (MainView +0x4C) as MainView::Update 0050F1B0 reads it.</summary>
public interface IEnbMainViewFrameClient : IEnbMainViewClient
{
    /// <summary>byte +0x10: +0x1390 is added to the frame time.</summary>
    bool Byte10 { get; }
    /// <summary>+0x10BC: the dword 00514B00 widens to a qword (high 0).</summary>
    uint Time10BC { get; }
    /// <summary>+0x10C0: the qword 00514B00 adds.</summary>
    long Time10C0 { get; }
    /// <summary>+0x1390: the time offset.</summary>
    float Time1390 { get; }
    /// <summary>+0x10EC: the world fog start.</summary>
    float FogStart10EC { get; }
    /// <summary>+0x10F0: the world fog end.</summary>
    float FogEnd10F0 { get; }
    /// <summary>byte +0x10F8: scene +0x110 takes the orbital manager's +0x58 ambient (else 0.5, 0.5, 0.5).</summary>
    bool Byte10F8 { get; }
    /// <summary>byte +0x10F9: scene +0x110's fog switch.</summary>
    bool Byte10F9 { get; }
    /// <summary>+0x10FC: scene +0x110's fog start.</summary>
    float Fog10FC { get; }
    /// <summary>+0x1100: scene +0x110's fog end.</summary>
    float Fog1100 { get; }
    /// <summary>byte +0x10FA: the mode frames' pass order and clear (0050E090 / 0050E6E0) and SharedScenePass 0050D060's
    /// mode-1 depth range.</summary>
    bool Byte10FA { get; }
    /// <summary>byte +0x1155: 0050D520 draws the debug overlay.</summary>
    /// <summary>+0x1198: the client is initializing (0050CAE0 renders the initializing frame 0050DA00).</summary>
    bool Byte1198 { get; }
    bool Byte1155 { get; }
    /// <summary>+0x115C: the star budget (InitializeRenderResources' client115C), 0050D520's SB value.</summary>
    int Value115C { get; }
}

public sealed partial class EnbMainView
{
    /// <summary>DAT_00AED02C: the frame-time scale, 2.777778e-7f (bits 0x3495217D).</summary>
    public static readonly float TimeScale = BitConverter.Int32BitsToSingle(0x3495217D);

    /// <summary>byte +0x168: OrbitalManager::Update is skipped.</summary>
    public bool Byte168;
    /// <summary>+0x16C..+0x174: the planet fog colour 0050F1B0 keeps (the ambient, sea-scaled with the argument).</summary>
    public Vector3 FogColor16C;
    /// <summary>+0x178..+0x1A4: the 0x30-byte light block 0050F1B0 fills for the land relight.</summary>
    public EnbLandLightBlock LightBlock178;
    /// <summary>+0x1BC..+0x1C4: mode 5's rates (times the frame time into 0053E470).</summary>
    public Vector3 Rate1BC;
    /// <summary>DAT_00BE59E4: the sea byte of the last planet frame (0050F1B0 relights the land when it changes).</summary>
    public static bool LastSeaFlagBE59E4;
    /// <summary>0075F690(light, camera) on the game scene (thiscall, RET 8): per node of the planet list (+0xAC
    /// sentinel, from +0xB0), its object (node +0xC - 0x10, or null) through 0075B8F0(obj, light, camera).</summary>
    public static void FacePlanets(EnbGameScene scene, Vector3 light, Vector3 camera)
    {
        foreach (var obj in scene.PlanetList) EnbPlanetPhase.FaceLight(obj, light, camera);
    }

    private static Vector3 Translation(EnbRenderObjClass obj)
    {
        obj.ValidateTransform();
        return new Vector3(obj.Transform.M14, obj.Transform.M24, obj.Transform.M34);
    }

    /// <summary>MainView::Update 0050F1B0 (MainViewPrepareCameraForRender, thiscall(camera, seaFlag)), part 1: the client
    /// +0x4C null -> ReportFailIfTriggered(00B76408, 00B762D0, 0x388) and nothing else. The time: 00514B00 adds +0x10BC
    /// (high 0) and the qword +0x10C0; above INT_MAX the assert (00B73118, 00B7312C, 0xBE) and INT_MAX, below INT_MIN
    /// INT_MIN; FILD * DAT_00AED02C, plus +0x1390 when the byte +0x10 is set. Without +0x168: OrbitalManager::Update
    /// 004F45A0(camera, time, client mode == 1). The sun colour s (+0x140 +0x14..+0x1C) and the ambient a (+0x34..+0x3C).
    /// Mode 0 (AdjustDayNight): 0075F690(+0x140 +0x20, the camera translation 00941E60), game scene vt+0x1C(+0x140 +0x58),
    /// vt+0x24(0), scene +0x110 vt+0x1C(+0x10F8 ? +0x58: 0.5, 0.5, 0.5), +0x110 vt+0x2C(a); when (+0x10F0 - +0x10EC) &gt;
    /// 10.0 (00AEA8A8, ordered): game scene vt+0x24(1), vt+0x34(+0x10EC, +0x10F0), vt+0x2C(a). Mode 1: with seaFlag s and
    /// a times +0x1B0..+0x1B8; c = a + the +0x58..+0x60 (z, y, x in that order), each above 1.0 (00AE7240, ordered) 1.0;
    /// +0x110 and the game scene vt+0x1C(c); land 0046B3C0(camera, +0x74); +0x16C = a; the block +0x178: s, +0x140
    /// +0x20..+0x28, +0x2C, +0x30, c, byte +0x4C; 0075F700(s * 0.5 (00AE7930)); land +0xE8 clear, or DAT_00BE59E4 ==
    /// seaFlag: 0046DA70(block), else 0046D900(block), and with +0xE8 set DAT_00BE59E4 = seaFlag; game scene and +0x110
    /// vt+0x2C(+0x16C); game scene vt+0x24(1), vt+0x34(seaFlag ? (+0x1A8, +0x1AC): (+0x10EC, +0x10F0)). Mode 5: +0x110
    /// vt+0x2C(a), game scene vt+0x1C(+0x58), +0x110 vt+0x1C as mode 0, game scene vt+0x2C(a), vt+0x24(1),
    /// vt+0x34(+0x10EC, +0x10F0), 0053E470(+0x138, (time * +0x1BC, time * +0x1C0, time * +0x1C4)). Any other mode:
    /// ReportAssertionFailure(00B6E944, 00B762D0, 0x40A). Then +0x110 vt+0x24(+0x10F9), vt+0x34(+0x10FC, +0x1100); then
    /// part 2, the lights (UpdateLights). The profiler scopes (DAT_00C40488) are not ported.</summary>
    public void Update(EnbCameraClass camera, bool seaFlag)
    {
        if (Client is not IEnbMainViewFrameClient client)
        {
            if (Client is null)
            {
                ReportFailIfTriggered(0x00B76408, 0x00B762D0, 0x388);
                return;
            }
            client = (IEnbMainViewFrameClient)Client;
        }
        long sum = unchecked((long)client.Time10BC + client.Time10C0);
        int ticks;
        if (sum > int.MaxValue)
        {
            ReportFailIfTriggered(0x00B73118, 0x00B7312C, 0xBE);
            ticks = int.MaxValue;
        }
        else if (sum < int.MinValue) ticks = int.MinValue;
        else ticks = (int)sum;
        float time = EnbX87.MulI32(ticks, TimeScale);
        if (client.Byte10) time = client.Time1390 + time;
        var orbital = OrbitalManager!;
        if (!Byte168) orbital.Update(camera, time, client.Mode == 1);
        var sun = new Vector3(orbital.DominantLightR, orbital.DominantLightG, orbital.DominantLightB);
        var ambient = new Vector3(orbital.SkySumR, orbital.SkySumG, orbital.SkySumB);
        var half = new Vector3(0.5f, 0.5f, 0.5f);
        switch (client.Mode)
        {
            case 0:
            {
                FacePlanets(GameScene!, new Vector3(orbital.DominantDirectionX, orbital.DominantDirectionY, orbital.DominantDirectionZ), Translation(camera));
                GameScene!.SetAmbient(new Vector3(orbital.SkyEmissiveR, orbital.SkyEmissiveG, orbital.SkyEmissiveB));
                GameScene.SetFogEnable(false);
                Scene110!.SetAmbient(client.Byte10F8 ? new Vector3(orbital.SkyEmissiveR, orbital.SkyEmissiveG, orbital.SkyEmissiveB) : half);
                Scene110.SetFogColor(ambient);
                float end = client.FogEnd10F0, start = client.FogStart10EC;
                if (end - start > 10f)
                {
                    GameScene.SetFogEnable(true);
                    GameScene.SetFogRange(start, end);
                    GameScene.SetFogColor(ambient);
                }
                break;
            }
            case 1:
            {
                if (seaFlag)
                {
                    sun.X *= SeaColorR;
                    sun.Y *= SeaColorG;
                    sun.Z *= SeaColorB;
                    ambient.X *= SeaColorR;
                    ambient.Y *= SeaColorG;
                    ambient.Z *= SeaColorB;
                }
                float cz = ambient.Z + orbital.SkyEmissiveB;
                float cy = ambient.Y + orbital.SkyEmissiveG;
                float cx = ambient.X + orbital.SkyEmissiveR;
                if (cx > 1f) cx = 1f;
                if (cy > 1f) cy = 1f;
                if (cz > 1f) cz = 1f;
                var c = new Vector3(cx, cy, cz);
                Scene110!.SetAmbient(c);
                GameScene!.SetAmbient(c);
                var land = Land!;
                land.UpdatePatches(camera, AppliedLandDetail);
                FogColor16C = ambient;
                LightBlock178 = new EnbLandLightBlock
                {
                    Color0 = sun.X, Color1 = sun.Y, Color2 = sun.Z,
                    Direction0 = orbital.DominantDirectionX, Direction1 = orbital.DominantDirectionY, Direction2 = orbital.DominantDirectionZ,
                    Angle = orbital.DominantElevation, Spread = orbital.DominantLightRadius,
                    Ambient0 = c.X, Ambient1 = c.Y, Ambient2 = c.Z,
                    Lit = orbital.Flag4C,
                };
                GameScene.SetCloudColors(new Vector3(sun.X * 0.5f, sun.Y * 0.5f, sun.Z * 0.5f));
                if (!land.HasSea) land.UpdateLightmapManual(LightBlock178);
                else if (LastSeaFlagBE59E4 == seaFlag)
                {
                    land.UpdateLightmapManual(LightBlock178);
                    LastSeaFlagBE59E4 = seaFlag;
                }
                else
                {
                    land.Relight(LightBlock178);
                    LastSeaFlagBE59E4 = seaFlag;
                }
                GameScene.SetFogColor(FogColor16C);
                Scene110.SetFogColor(FogColor16C);
                GameScene.SetFogEnable(true);
                if (seaFlag) GameScene.SetFogRange(SeaFogNear, SeaFogFar);
                else GameScene.SetFogRange(client.FogStart10EC, client.FogEnd10F0);
                break;
            }
            case 5:
            {
                Scene110!.SetFogColor(ambient);
                GameScene!.SetAmbient(new Vector3(orbital.SkyEmissiveR, orbital.SkyEmissiveG, orbital.SkyEmissiveB));
                Scene110.SetAmbient(client.Byte10F8 ? new Vector3(orbital.SkyEmissiveR, orbital.SkyEmissiveG, orbital.SkyEmissiveB) : half);
                GameScene.SetFogColor(ambient);
                GameScene.SetFogEnable(true);
                GameScene.SetFogRange(client.FogStart10EC, client.FogEnd10F0);
                Interface138!.Move0053E470(new Vector3(time * Rate1BC.X, time * Rate1BC.Y, time * Rate1BC.Z));
                break;
            }
            default:
                client.ReportAssertionFailure(0x00B6E944, 0x00B762D0, 0x40A);
                break;
        }
        Scene110!.SetFogEnable(client.Byte10F9);
        Scene110.SetFogRange(client.Fog10FC, client.Fog1100);
        UpdateLights(client, camera, orbital, sun);
    }

    /// <summary>DAT_00AE7840: 1.0e-4f (bits 0x38D1B717), the threshold of the colour and direction square sums.</summary>
    public static readonly float LightEpsilon = BitConverter.Int32BitsToSingle(0x38D1B717);

    /// <summary>The zero test before 00447C40 (FCOMP 0.0 at 00AE7244, TEST AH,0x40): equal or unordered skips it.</summary>
    private static bool Scalable(float length2) => length2 != 0f && !float.IsNaN(length2);

    /// <summary>Each component times 00447C40(length2) (thunk 00405F1A, stdcall), stored as float.</summary>
    private static Vector3 Scaled(Vector3 v, float length2)
    {
        double scale = EnbCollisionMath.InvSqrt(length2);
        return new Vector3((float)(scale * v.X), (float)(scale * v.Y), (float)(scale * v.Z));
    }

    private static Vector3 Negated(Vector3 v) => new(-v.X, -v.Y, -v.Z);

    /// <summary>0050F1B0 part 2 (0050F843..0050FFF9). Light +0x144 +0xA8..+0xB0
    /// = the sun colour s of part 1; the four lights +0x144..+0x150 removed from the game scene (vt+0x10), +0x164 from
    /// +0x110 (vt+0x10). The sun direction p = orbital +0x20..+0x28, (x*x + z*z) + y*y, scaled by 00447C40 unless 0.
    /// Client mode (+0x136C) not 0: +0x144 +0xDC..+0xE4 = -p (FCHS). Mode 0: the camera's vt+0x4C, its axis (+0x24,
    /// +0x34, +0x44: M13, M23, M33); group 4's colour 004F50D0(4) (thunk 0040C987) c: when ((w*w + r*r) + g*g) + b*b is
    /// above 1.0e-4 (TEST AH,0x41) the game scene ambient (vt+0x1C) = (r*w, g*w, b*w). Per group i = 0..3: its colour
    /// (same test: light i +0xA8..+0xB0 = r, g, b, +0x98 = w, and i != 0 marks it for the add), its direction d =
    /// 004F5140(i) (thunk 004195CE); the base e by the switch 00510030 (0: p, 1: -p, 2: the axis, 3: -axis), (e.x*e.x +
    /// e.y*e.y) + e.z*e.z scaled unless 0. When (d.x*d.x + d.z*d.z) + d.y*d.y is above 1.0e-4: u = (0 - e.y, e.x - 0, 0),
    /// below 1.0e-4 by (u.x*u.x + u.z*u.z) + u.y*u.y (TEST AH,0x1) u = (e.z - e.y, e.x - 0, 0 - e.x); u scaled; v = (u.z*e.y
    /// - u.y*e.z, e.z*u.x - u.z*e.x, u.y*e.x - e.y*u.x) scaled; n = e + (e.x*d.x + v.x*d.z) + u.x*d.y, ((v.y*d.z + u.y*d.y)
    /// + e.y*d.x), ((e.z*d.x + d.z*v.z) + d.y*u.z) per component, (n.x*n.x + n.y*n.y) + n.z*n.z scaled, and e = n. Light i
    /// +0xDC..+0xE4 = -e; a marked light added to the game scene (vt+0xC). Then with orbital +0x4C: +0x144 added to the
    /// game scene (vt+0xC), 00493D00(game scene +0x98, -(orbital +0x20..+0x28)), game scene vt+0x68(+0x12C); and with the
    /// client's +0x10F8 light +0x164 takes +0x144's direction and colour and is added to +0x110 (vt+0xC).</summary>
    private void UpdateLights(IEnbMainViewFrameClient client, EnbCameraClass camera, EnbOrbitalManager orbital, Vector3 sun)
    {
        var game = GameScene!;
        var scene110 = Scene110!;
        Lights144[0]!.Diffuse = sun;
        var p = new Vector3(orbital.DominantDirectionX, orbital.DominantDirectionY, orbital.DominantDirectionZ);
        for (int i = 0; i < 4; i++) game.RemoveRenderObject(Lights144[i]!);
        scene110.RemoveRenderObject(Light164!);
        float p2 = p.X * p.X + p.Z * p.Z;
        p2 = p2 + p.Y * p.Y;
        if (Scalable(p2)) p = Scaled(p, p2);
        if (client.Mode != 0) Lights144[0]!.Direction = Negated(p);
        else
        {
            camera.ValidateTransform();
            var axis = new Vector3(camera.Transform.M13, camera.Transform.M23, camera.Transform.M33);
            var c4 = orbital.GetLightColor(4);
            float r4 = c4[0], g4 = c4[1], b4 = c4[2], w4 = c4[3];
            float sum4 = w4 * w4 + r4 * r4;
            sum4 = sum4 + g4 * g4;
            sum4 = sum4 + b4 * b4;
            if (sum4 > LightEpsilon) game.SetAmbient(new Vector3(r4 * w4, g4 * w4, b4 * w4));
            for (int i = 0; i < 4; i++)
            {
                var c = orbital.GetLightColor(i);
                float cr = c[0], cg = c[1], cb = c[2], cw = c[3];
                var dir = orbital.GetLightDirection(i);
                float d0 = dir[0], d1 = dir[1], d2 = dir[2];
                var e = i switch { 0 => p, 1 => Negated(p), 2 => axis, _ => Negated(axis) };
                var light = Lights144[i]!;
                bool add = false;
                float lit = cw * cw + cr * cr;
                lit = lit + cg * cg;
                lit = lit + cb * cb;
                if (lit > LightEpsilon)
                {
                    light.Diffuse = new Vector3(cr, cg, cb);
                    light.Intensity = cw;
                    add = i != 0;
                }
                float e2 = e.X * e.X + e.Y * e.Y;
                e2 = e2 + e.Z * e.Z;
                if (Scalable(e2)) e = Scaled(e, e2);
                float dd = d0 * d0 + d2 * d2;
                dd = dd + d1 * d1;
                if (dd > LightEpsilon)
                {
                    var u = new Vector3(0f - e.Y, e.X - 0f, 0f);
                    float uu = u.X * u.X + u.Z * u.Z;
                    uu = uu + u.Y * u.Y;
                    if (!(uu >= LightEpsilon)) u = new Vector3(e.Z - e.Y, u.Y, 0f - e.X);
                    uu = u.X * u.X + u.Z * u.Z;
                    uu = uu + u.Y * u.Y;
                    if (Scalable(uu)) u = Scaled(u, uu);
                    var v = new Vector3(u.Z * e.Y - u.Y * e.Z, e.Z * u.X - u.Z * e.X, u.Y * e.X - e.Y * u.X);
                    float vv = v.X * v.X + v.Z * v.Z;
                    vv = vv + v.Y * v.Y;
                    if (Scalable(vv)) v = Scaled(v, vv);
                    float r2 = e.Z * d0 + d2 * v.Z;
                    r2 = r2 + d1 * u.Z;
                    float r1 = v.Y * d2 + u.Y * d1;
                    r1 = r1 + e.Y * d0;
                    float r0 = e.X * d0 + v.X * d2;
                    r0 = r0 + u.X * d1;
                    var n = new Vector3(r0 + e.X, r1 + e.Y, r2 + e.Z);
                    float nn = n.X * n.X + n.Y * n.Y;
                    nn = nn + n.Z * n.Z;
                    if (Scalable(nn)) n = Scaled(n, nn);
                    e = n;
                }
                light.Direction = Negated(e);
                if (add) game.AddRenderObject(light);
            }
        }
        if (!orbital.Flag4C) return;
        var light144 = Lights144[0]!;
        game.AddRenderObject(light144);
        game.ProjectorManager!.SetLightDirection(new Vector3(-orbital.DominantDirectionX, -orbital.DominantDirectionY, -orbital.DominantDirectionZ));
        game.PreRenderProjectors(Camera!);
        if (!client.Byte10F8) return;
        var light164 = Light164!;
        light164.Direction = light144.Direction;
        light164.Diffuse = light144.Diffuse;
        scene110.AddRenderObject(light164);
    }
}
