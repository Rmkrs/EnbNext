using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>MainView::Update 0050F1B0, part 1: the frame time, the orbital update and the three modes up to scene
/// +0x110's fog; 0075F690 / 0075F700 / 0075F750 and 0053E470 / 006BB640. Expected values are worked / /.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewUpdateTests
{
    private sealed class Client(List<string> log, int mode) : IEnbMainViewFrameClient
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
        public void ReportAssertionFailure(uint message, uint file, int line) => log.Add($"assert {message:X8} {file:X8} {line:X}");
        public bool Byte10 { get; set; }
        public uint Time10BC { get; set; }
        public long Time10C0 { get; set; }
        public float Time1390 { get; set; }
        public float FogStart10EC { get; set; } = 100f;
        public float FogEnd10F0 { get; set; } = 2000f;
        public bool Byte10F8 { get; set; }
        public bool Byte10F9 { get; set; } = true;
        public float Fog10FC { get; set; } = 7f;
        public float Fog1100 { get; set; } = 70f;
        public bool Byte10FA { get; set; }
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
        public Vector3 Wind;
        public void Move0053E470(Vector3 wind) => Wind = wind;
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

    private sealed class Probe(string? name, int classId, params EnbRenderObjClass[] subs) : EnbRenderObjClass
    {
        public int Visits;
        public override int GetNumPolys() => 0;
        public override EnbRenderObjClass Clone() => this;
        public override int GetClassId() => classId;
        public override string? GetName() => name;
        public override int GetNumSubObjects() { Visits++; return subs.Length; }
        public override EnbRenderObjClass? GetSubObject(int index) => subs[index];
    }

    private readonly List<string> _log = [];
    private readonly Ui _debris = new();

    private EnbMainView View(int mode, Client? client = null)
    {
        var manager = new EnbOrbitalManager(new OClient(), new OView(), EnbRetailIniDocument.Parse(""))
        {
            DominantLightR = 0.5f, DominantLightG = 0.25f, DominantLightB = 1f,
            DominantDirectionX = 0.6f, DominantDirectionY = 0f, DominantDirectionZ = 0.8f,
            DominantElevation = 0.75f, DominantLightRadius = 0.125f,
            SkySumR = 0.25f, SkySumG = 0.5f, SkySumB = 0.75f,
            Flag4C = true,
            SkyEmissiveR = 0.125f, SkyEmissiveG = 0.75f, SkyEmissiveB = 0.5f,
        };
        var view = new EnbMainView
        {
            GameScene = new EnbGameScene(false),
            Scene110 = new EnbSimpleSceneClass(),
            Camera = Camera(),
            OrbitalManager = manager,
            Client = client ?? new Client(_log, mode),
            Interface138 = _debris,
            Byte168 = true,
            SeaFogNear = 100f, SeaFogFar = 3000f,
            SeaColorR = 0.5f, SeaColorG = 2f, SeaColorB = 1f,
        };
        view.ReportFailIfTriggered = (m, f, l) => _log.Add($"fail {m:X8} {f:X8} {l:X}");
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

    private static void Run(EnbMainView view, bool seaFlag = false)
    {
        view.Update(Camera(), seaFlag);
    }

    private static float Scale(long ticks) => (float)(ticks * (double)EnbMainView.TimeScale);

    [Fact]
    public void WithoutAClientOnlyTheAssertRuns()
    {
        var view = View(0);
        view.Client = null;
        view.Update(Camera(), false);
        Assert.Equal(["fail 00B76408 00B762D0 388"], _log);
        Assert.False(view.Scene110!.FogEnabled);
    }

    [Fact]
    public void ModeFive_MovesTheInterfacePointByTheTimeAndSetsTheFog()
    {
        var client = new Client(_log, 5) { Time10BC = 1_000_000, Time10C0 = 2_600_000, Byte10 = true, Time1390 = 0.5f, Byte10F8 = true };
        var view = View(5, client);
        view.Rate1BC = new Vector3(1f, 2f, 3f);
        Run(view);
        // 3600000 * 2.777778e-7f: the exact product (46 bits) rounded once; then 0.5 + it.
        float time = 0.5f + Scale(3_600_000);
        Assert.Equal(new Vector3(time, time * 2f, time * 3f), _debris.Wind);
        var game = view.GameScene!;
        Assert.Equal(new Vector3(0.125f, 0.75f, 0.5f), game.Ambient);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), game.FogColor);
        Assert.True(game.FogEnabled);
        Assert.Equal((100f, 2000f), (game.FogStart, game.FogEnd));
        var s110 = view.Scene110!;
        Assert.Equal(new Vector3(0.125f, 0.75f, 0.5f), s110.Ambient);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), s110.FogColor);
        // The tail: +0x110's fog from the client.
        Assert.True(s110.FogEnabled);
        Assert.Equal((7f, 70f), (s110.FogStart, s110.FogEnd));
        Assert.Empty(_log);
    }

    [Fact]
    public void TheTimeIsClampedToAnInt()
    {
        var view = View(5, new Client(_log, 5) { Time10BC = 0xFFFFFFFF, Time10C0 = 1 });
        view.Rate1BC = new Vector3(1f, 0f, 0f);
        Run(view);
        Assert.Equal(["fail 00B73118 00B7312C BE"], _log);
        Assert.Equal(EnbX87.MulI32(int.MaxValue, EnbMainView.TimeScale), _debris.Wind.X);

        _log.Clear();
        var low = View(5, new Client(_log, 5) { Time10BC = 0, Time10C0 = (long)int.MinValue - 5 });
        low.Rate1BC = new Vector3(1f, 0f, 0f);
        Run(low);
        Assert.Empty(_log);
        Assert.Equal(EnbX87.MulI32(int.MinValue, EnbMainView.TimeScale), _debris.Wind.X);
    }

    [Fact]
    public void ModeZero_AdjustsTheDayAndNightAndFogsOnlyAWideRange()
    {
        var view = View(0);
        Run(view);
        var game = view.GameScene!;
        Assert.Equal(new Vector3(0.125f, 0.75f, 0.5f), game.Ambient);
        Assert.True(game.FogEnabled);
        Assert.Equal((100f, 2000f), (game.FogStart, game.FogEnd));
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), game.FogColor);
        // +0x10F8 clear: scene +0x110 takes 0.5, 0.5, 0.5.
        Assert.Equal(new Vector3(0.5f), view.Scene110!.Ambient);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), view.Scene110.FogColor);

        // A range of 10 or less leaves the world fog off.
        var narrow = View(0, new Client(_log, 0) { FogStart10EC = 100f, FogEnd10F0 = 110f, Byte10F8 = true });
        Run(narrow);
        Assert.False(narrow.GameScene!.FogEnabled);
        Assert.Equal(Vector3.Zero, narrow.GameScene.FogColor);
        Assert.Equal(new Vector3(0.125f, 0.75f, 0.5f), narrow.Scene110!.Ambient);
    }

    [Fact]
    public void TheOrbitalManagerUpdatesUnlessTheByteIsSet()
    {
        var view = View(0);
        view.Byte168 = false;
        Run(view);
        // 004F45A0 with no orbitals: +0x14..+0x48 cleared, the direction (0, 0, 1); the sums read after it.
        var manager = view.OrbitalManager!;
        Assert.Equal((0f, 0f, 1f), (manager.DominantDirectionX, manager.DominantDirectionY, manager.DominantDirectionZ));
        Assert.Equal(0f, manager.DominantLightR);
        Assert.Equal(Vector3.Zero, view.Scene110!.FogColor);
    }

    [Fact]
    public void AnUnknownModeAsserts()
    {
        var view = View(3);
        Run(view);
        Assert.Equal(["assert 00B6E944 00B762D0 40A"], _log);
        Assert.True(view.Scene110!.FogEnabled);
    }

    private static EnbLandClass Land(RecordingDX8Device device, uint size, int chunk)
    {
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        device.CapsSource = () => dx8.Caps.DeviceCaps;
        int n = (int)(size * size);
        var land = new EnbLandClass
        {
            HeightField = new EnbLandHeightField { Size = size, Count = n, ScaleX = 1f, ScaleY = 1f, ScaleZ = 1f },
            LightmapChunk = chunk,
            Field120C = new byte[n * 4],
            Field1E4 = new byte[n], Field1E8 = new byte[n * 2], Field1EC = new byte[n * 2],
            Field1F0 = new byte[n], Field1F4 = new byte[n], Field1F8 = new byte[n],
            ColorMapRgb = new byte[n * 3],
            PatchSpan = 1,
            PatchGridWidth = 1,
            PatchCount = 1,
            PatchSlots = [new EnbLandPatchSlot()],
        };
        land.Patches = [new EnbLandPatch(land)];
        land.Textures118[0] = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 0, false);
        land.Textures118[1] = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 0, false);
        land.Texture120 = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 2, false);
        land.Textures118[0]!.RecoveryRegistered = false;
        return land;
    }

    [Fact]
    public void ModeOne_ScalesBySeaColourClampsTheAmbientAndRelightsTheLand()
    {
        var saved = EnbMainView.LastSeaFlagBE59E4;
        try
        {
            var device = new RecordingDX8Device();
            var view = View(1);
            view.Land = Land(device, 4, 2);
            view.Land.HasSea = true;
            var cloudPart = new Probe("part", 0);
            var cloud = new Probe("clouds01", 0, cloudPart);
            view.GameScene!.AddRenderObject(cloud);
            EnbMainView.LastSeaFlagBE59E4 = false;
            Run(view, seaFlag: true);

            // s = (0.5 * 0.5, 0.25 * 2, 1 * 1); a = (0.25 * 0.5, 0.5 * 2, 0.75 * 1); c = a + (0.125, 0.75, 0.5) with
            // (1.75, 1.25) clamped to 1.0.
            var c = new Vector3(0.25f, 1f, 1f);
            Assert.Equal(c, view.Scene110!.Ambient);
            Assert.Equal(c, view.GameScene.Ambient);
            Assert.Equal(new Vector3(0.125f, 1f, 0.75f), view.FogColor16C);
            var block = view.LightBlock178;
            Assert.Equal((0.25f, 0.5f, 1f), (block.Color0, block.Color1, block.Color2));
            Assert.Equal((0.6f, 0f, 0.8f), (block.Direction0, block.Direction1, block.Direction2));
            Assert.Equal((0.75f, 0.125f), (block.Angle, block.Spread));
            Assert.Equal((0.25f, 1f, 1f), (block.Ambient0, block.Ambient1, block.Ambient2));
            Assert.True(block.Lit);
            // The clouds walked through their sub-objects (0075F700 / 0075F750).
            Assert.Equal(1, cloud.Visits);
            Assert.Equal(1, cloudPart.Visits);
            // The sea byte changed: 0046D900 relights the whole field.
            Assert.Equal(new uint[] { 0, 0, 4, 4 }, view.Land.Field1C8[..4]);
            Assert.Equal(0.25f, view.Land.Field1B8);
            Assert.True(EnbMainView.LastSeaFlagBE59E4);
            Assert.Equal(new Vector3(0.125f, 1f, 0.75f), view.GameScene.FogColor);
            Assert.Equal(new Vector3(0.125f, 1f, 0.75f), view.Scene110.FogColor);
            Assert.True(view.GameScene.FogEnabled);
            Assert.Equal((100f, 3000f), (view.GameScene.FogStart, view.GameScene.FogEnd));

            // The same byte again: 0046DA70 takes one chunk; without the sea flag the client's fog range.
            var again = View(1);
            again.Land = view.Land;
            again.Land.Textures118[0]!.RecoveryRegistered = false;
            again.Land.Textures118[1]!.RecoveryRegistered = false;
            EnbMainView.LastSeaFlagBE59E4 = false;
            Run(again, seaFlag: false);
            Assert.Equal(new uint[] { 0, 0, 2, 2 }, again.Land.Field1C8[..4]);
            Assert.False(EnbMainView.LastSeaFlagBE59E4);
            Assert.Equal((100f, 2000f), (again.GameScene!.FogStart, again.GameScene.FogEnd));
            // Unscaled: c = (0.375, 1.25 -> 1.0, 1.25 -> 1.0).
            Assert.Equal(new Vector3(0.375f, 1f, 1f), again.GameScene.Ambient);
        }
        finally { EnbMainView.LastSeaFlagBE59E4 = saved; }
    }

    [Fact]
    public void AnEmitterAmongTheCloudsTakesTheColour()
    {
        var scene = new EnbGameScene(true);
        var emitter = new EnbParticleEmitterClass(4f, 1, null, Vector3.Zero, new EnbSolidSphereRandomizer(1f), 0f, 0f,
            new EnbParticleProperty<Vector3> { Start = Vector3.One, NumKeyFrames = 2, KeyTimes = [0.5f, 1f], Values = [Vector3.One, Vector3.One] },
            new EnbParticleProperty<float> { Start = 1f }, new EnbParticleProperty<float> { Start = 1f },
            new EnbParticleProperty<float>(), 0f, new EnbParticleProperty<float>(), new EnbParticleProperty<float>(),
            Vector3.Zero, 2f, 0f, null, 0, 0, 0, false, 0, 0, null, false);
        emitter.SetName("clouds02");
        scene.AddRenderObject(emitter);
        var c = new Vector3(0.25f, 0.5f, 0.75f);
        scene.SetCloudColors(c);
        var keys = emitter.Buffer!.GetColorKeyFrames();
        Assert.Equal(c, keys.Values![0]);
    }
}
