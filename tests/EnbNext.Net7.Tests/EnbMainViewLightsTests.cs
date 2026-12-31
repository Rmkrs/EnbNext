using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>MainView::Update 0050F1B0, part 2: the light writes after the +0x110 fog range. Expected values are
/// worked from the asm 0050F843..0050FFF9, in its float order; the scale factors are 00447C40's
/// (EnbCollisionMath.InvSqrt).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewLightsTests
{
    private sealed class Client(int mode) : IEnbMainViewFrameClient
    {
        public bool Byte1198 => false;
        public bool Byte1155 => false;
        public int Value115C => 0;
        public int DefaultLandPoly => 0;
        public int DefaultLandDetail => 0;
        public int DefaultSpacePoly => 0;
        public int DefaultTextureReduction => 0;
        public IEnbMainViewSClient? GetSClient() => null;
        public int Mode => mode;
        public void RebuildAvatarCache() { }
        public void FlushAudioCache() { }
        public void ReportAssertionFailure(uint message, uint file, int line) { }
        public bool Byte10 => false;
        public uint Time10BC => 0;
        public long Time10C0 => 0;
        public float Time1390 => 0f;
        public float FogStart10EC => 100f;
        public float FogEnd10F0 => 2000f;
        public bool Byte10F8 { get; init; }
        public bool Byte10F9 => false;
        public float Fog10FC => 0f;
        public float Fog1100 => 0f;
        public bool Byte10FA => false;
    }

    private sealed class Ui : IEnbMainViewInterface
    {
        public void Vt60() { }
        public void Vt64() { }
        public int Count3C { get; set; }
        public void Vt88(EnbRenderObjClass? obj) { }
        public bool Byte7C => false;
        public void Vt58() { }
        public void Vt5C() { }
    }

    private sealed class OClient : IEnbOrbitalClient
    {
        public bool FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue) => false;
        public EnbRenderStateListStore? Definitions => null;
        public bool OverbrightOnCreate => false;
    }

    private sealed class OView : IEnbOrbitalViewInterface
    {
        public IEnbSceneClass? GetScene() => null;
        public int GetSectorNumber() => 1060;
    }

    private static EnbMainView View(int mode, bool lit, bool byte10F8, Vector3 sunDirection)
    {
        var manager = new EnbOrbitalManager(new OClient(), new OView(), EnbRetailIniDocument.Parse(""))
        {
            DominantLightR = 0.5f, DominantLightG = 0.25f, DominantLightB = 1f,
            DominantDirectionX = sunDirection.X, DominantDirectionY = sunDirection.Y, DominantDirectionZ = sunDirection.Z,
            Flag4C = lit,
        };
        var camera = new EnbCameraClass();
        camera.SetPosition(new Vector3(1f, 2f, 3f));
        var view = new EnbMainView
        {
            GameScene = new EnbGameScene(false),
            Scene110 = new EnbSimpleSceneClass(),
            Camera = camera,
            OrbitalManager = manager,
            Client = new Client(mode) { Byte10F8 = byte10F8 },
            Interface138 = new Ui(),
            Byte168 = true,
        };
        for (int i = 0; i < 4; i++) view.Lights144[i] = new EnbLightClass(1);
        view.Light164 = new EnbLightClass(1);
        return view;
    }

    private static EnbCameraClass Camera()
    {
        var camera = new EnbCameraClass();
        camera.SetPosition(new Vector3(1f, 2f, 3f));
        return camera;
    }

    private static Vector3 Scale(Vector3 v, float length2)
    {
        double k = EnbCollisionMath.InvSqrt(length2);
        return new Vector3((float)(k * v.X), (float)(k * v.Y), (float)(k * v.Z));
    }

    [Fact]
    public void OtherModes_TheSunLightPointsAgainstTheNormalisedSunAndGoesToTheScenes()
    {
        var view = View(5, lit: true, byte10F8: true, new Vector3(0f, 3f, 4f));
        view.GameScene!.AddRenderObject(view.Lights144[2]!);
        view.Update(Camera(), false);
        // (x*x + z*z) + y*y = 0 + 16 + 9 = 25.
        var p = Scale(new Vector3(0f, 3f, 4f), 25f);
        var light = view.Lights144[0]!;
        Assert.Equal(new Vector3(0.5f, 0.25f, 1f), light.Diffuse);
        Assert.Equal(new Vector3(-p.X, -p.Y, -p.Z), light.Direction);
        // The four lights left the game scene; +0x144 came back through orbital +0x4C.
        Assert.Contains(light, view.GameScene.RenderList.Items());
        Assert.DoesNotContain(view.Lights144[2]!, view.GameScene.RenderList.Items());
        // 00493D00: the unnormalised sun negated, as dwords.
        var pm = view.GameScene.ProjectorManager!;
        Assert.Equal((BitConverter.SingleToUInt32Bits(-0f), BitConverter.SingleToUInt32Bits(-3f), -4f), (pm.Word38, pm.Word3C, pm.Float40));
        // +0x10F8: +0x164 copies +0x144 and joins +0x110.
        var l164 = view.Light164!;
        Assert.Equal(light.Direction, l164.Direction);
        Assert.Equal(light.Diffuse, l164.Diffuse);
        Assert.Contains(l164, view.Scene110!.RenderList.Items());
    }

    [Fact]
    public void WithoutOrbitalFlagNoLightIsAddedBack()
    {
        var view = View(5, lit: false, byte10F8: true, new Vector3(0f, 0f, 0f));
        view.GameScene!.AddRenderObject(view.Lights144[0]!);
        view.Scene110!.AddRenderObject(view.Light164!);
        view.Update(Camera(), false);
        // A zero square sum is not scaled; FCHS gives -0.
        Assert.Equal(BitConverter.SingleToUInt32Bits(-0f), BitConverter.SingleToUInt32Bits(view.Lights144[0]!.Direction.X));
        Assert.DoesNotContain(view.Lights144[0]!, view.GameScene.RenderList.Items());
        Assert.DoesNotContain(view.Light164!, view.Scene110.RenderList.Items());
        Assert.Equal(0u, view.GameScene.ProjectorManager!.Word38);
    }

    [Fact]
    public void ModeZero_GroupColoursAndDirectionsFillTheLights()
    {
        var view = View(0, lit: false, byte10F8: false, new Vector3(0f, 0f, 2f));
        var m = view.OrbitalManager!;
        // Group 4: (r, g, b, w) = (0.5, 0.25, 1, 2): ambient (r*w, g*w, b*w).
        m.SetLightColor(4, [0.5f, 0.25f, 1f, 2f]);
        // Group 0 lit, no direction: -p. Group 1 lit, no direction: p, added. Group 2 unlit (the sum 1.0e-4 or less).
        m.SetLightColor(0, [1f, 0.5f, 0.25f, 0.75f]);
        m.SetLightColor(1, [0.25f, 0.25f, 0.25f, 1f]);
        m.SetLightColor(2, [0f, 0f, 0f, 0.01f]);
        m.SetLightColor(3, [1f, 1f, 1f, 1f]);
        float[] d3 = [1f, 0f, 0f];
        d3.CopyTo(m.GetLightDirection(3));
        view.Update(Camera(), false);

        Assert.Equal(new Vector3(1f, 0.5f, 2f), view.GameScene!.Ambient);
        var p = Scale(new Vector3(0f, 0f, 2f), 4f);
        var l = view.Lights144;
        Assert.Equal(new Vector3(1f, 0.5f, 0.25f), l[0]!.Diffuse);
        Assert.Equal(0.75f, l[0]!.Intensity);
        // Group 0's base p is scaled again ((x*x + y*y) + z*z of p).
        var e0 = Scale(p, p.Z * p.Z);
        Assert.Equal(new Vector3(-e0.X, -e0.Y, -e0.Z), l[0]!.Direction);
        var e1 = Scale(new Vector3(-p.X, -p.Y, -p.Z), p.Z * p.Z);
        Assert.Equal(new Vector3(-e1.X, -e1.Y, -e1.Z), l[1]!.Direction);
        Assert.Equal(1f, l[1]!.Intensity);
        // Group 2: 0.01 * 0.01 = 1.0e-4 rounded is not above DAT_00AE7840: the colour stays, the light is not added.
        Assert.Equal(Vector3.One, l[2]!.Diffuse);
        // Its base, the camera axis (0, 0, 1), scaled by 00447C40(1), negated.
        Assert.Equal(new Vector3(-0f, -0f, -ScaleOne()), l[2]!.Direction);
        Assert.Contains(l[1]!, view.GameScene.RenderList.Items());
        Assert.Contains(l[3]!, view.GameScene.RenderList.Items());
        Assert.DoesNotContain(l[0]!, view.GameScene.RenderList.Items());
        Assert.DoesNotContain(l[2]!, view.GameScene.RenderList.Items());

        // Group 3: e = -axis = (-0, -0, -1), scaled by k = 00447C40(1). d = (1, 0, 0) is above 1.0e-4.
        float k = (float)EnbCollisionMath.InvSqrt(1f);
        var e = new Vector3(-0f, -0f, -1f);
        e = Scale(e, 1f);
        // u = (0 - e.y, e.x - 0, 0) = (0, -0, 0): its sum is below 1.0e-4, so u = (e.z - e.y, e.x - 0, 0 - e.x).
        var u = new Vector3(e.Z - e.Y, e.X - 0f, 0f - e.X);
        float uu = u.X * u.X + u.Z * u.Z;
        uu = uu + u.Y * u.Y;
        u = Scale(u, uu);
        // v = (u.z*e.y - u.y*e.z, e.z*u.x - u.z*e.x, u.y*e.x - e.y*u.x).
        var v = new Vector3(u.Z * e.Y - u.Y * e.Z, e.Z * u.X - u.Z * e.X, u.Y * e.X - e.Y * u.X);
        float vv = v.X * v.X + v.Z * v.Z;
        vv = vv + v.Y * v.Y;
        v = Scale(v, vv);
        // With d = (1, 0, 0): n = (e.x*1 + v.x*0 + u.x*0, v.y*0 + u.y*0 + e.y*1, e.z*1 + 0*v.z + 0*u.z) + e.
        float r0 = e.X * 1f + v.X * 0f;
        r0 = r0 + u.X * 0f;
        float r1 = v.Y * 0f + u.Y * 0f;
        r1 = r1 + e.Y * 1f;
        float r2 = e.Z * 1f + 0f * v.Z;
        r2 = r2 + 0f * u.Z;
        var n = new Vector3(r0 + e.X, r1 + e.Y, r2 + e.Z);
        float nn = n.X * n.X + n.Y * n.Y;
        nn = nn + n.Z * n.Z;
        n = Scale(n, nn);
        Assert.Equal(new Vector3(-n.X, -n.Y, -n.Z), l[3]!.Direction);
        // d along the base keeps the base: the light points along the camera axis (0, 0, 1).
        Assert.Equal(1f, l[3]!.Direction.Z, 5);
        Assert.True(k > 0.99f);
    }

    private static float ScaleOne() => (float)EnbCollisionMath.InvSqrt(1f);

    [Fact]
    public void ModeZero_ALowAmbientGroupLeavesTheSceneAmbient()
    {
        var view = View(0, lit: false, byte10F8: false, new Vector3(0f, 0f, 1f));
        view.OrbitalManager!.SetLightColor(4, [0f, 0f, 0f, 0.01f]);
        view.Update(Camera(), false);
        // Part 1's mode 0 ambient (+0x58, zero here) stays.
        Assert.Equal(Vector3.Zero, view.GameScene!.Ambient);
    }
}
