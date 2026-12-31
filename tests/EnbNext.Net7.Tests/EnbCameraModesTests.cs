using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The manager of the cameras with waiting and following, and the modes of the player.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCameraModesTests
{
    public static IEnumerable<object[]> Scripts => EnbCameraTestWorld.Names(EnbCameraTraceATests.Trace);

    [Theory]
    [MemberData(nameof(Scripts))]
    public void TheCameraIsWhereRetailHasIt(string script) => EnbCameraTestWorld.Replay(EnbCameraTraceATests.Trace, script);

    private static readonly string[] Ship = ["obj 9 1 30 0 0 0", "fixed 9 1000 -2000 300 0 0 0 1 0 0 0", "chase 0 4 0 0 1", "run 5 16"];

    [Fact]
    public void OnlyWhatIsNearCountsUnlessThePlayerWantsAll()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Ship);
        var free = world.Camera.Place;
        var ship = new Vector3(1000f, -2000f, 300f);
        Assert.Equal(300f, Vector3.Distance(free, ship), 0.01f);
        world.Play("hits 0.5", "run 1 60000");
        Assert.Equal(1, world.Wall!.Casts);
        Assert.True(Vector3.Distance((ship + free) / 2f, world.Camera.Place) < 0.05f);
        // The box is as large as the picture at the near plane.
        Assert.Equal((world.View.GetCamera()!.NearHalfWidth, world.View.GetCamera()!.NearHalfHeight), (world.Wall.Swept.Extent.X, world.Wall.Swept.Extent.Y));
        Assert.True(world.Wall.Swept.Extent.X > 1f && world.Wall.Swept.Extent.Y > 1f);
        world.Wall.IsBig = false;
        world.Play("run 1 60000");
        Assert.Equal(1, world.Wall.Casts);
        world.Client.Options!.FindBoolean("Camera_Ship"u8)->Value = 1;
        world.Play("run 1 60000");
        Assert.Equal(2, world.Wall.Casts);
    }

    [Fact]
    public void TheMainViewsCameraStandsThere()
    {
        using var world = new EnbCameraTestWorld();
        world.Camera.FieldOfView = 1.25f;
        world.Play(Ship);
        var camera = world.View.GetCamera()!;
        var m = EnbMatrix3D.FromQuaternion(world.Camera.Turn);
        Assert.Equal((world.Camera.Place.X, world.Camera.Place.Y, world.Camera.Place.Z), (camera.Transform.M14, camera.Transform.M24, camera.Transform.M34));
        Assert.Equal((m.M11, m.M23, m.M31), (camera.Transform.M11, camera.Transform.M23, camera.Transform.M31));
        Assert.Equal(1.25f, camera.GetHorizontalFieldOfView(), 0.0001f);
        // Behind the ship, which looks along x, and turned to it.
        Assert.True(camera.Transform.M14 < 1000f && camera.Transform.M13 < -0.9f);
        world.View.SetCamera(null);
        world.Reports.Clear();
        world.Camera.Process();
        Assert.Equal(["be", "217"], world.Reports);
        world.Client.MainView1354 = null;
        world.Reports.Clear();
        world.Camera.Process();
        Assert.Equal(["bc", "217"], world.Reports);
        world.Client.MainView1354 = world.View;
    }

    private sealed class Seen : EnbRenderObjClass
    {
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public bool Hidden;
        public override void SetHidden(bool hidden) => Hidden = hidden;
    }

    [Fact]
    public void FromTheBridgeTheShipIsNotSeen()
    {
        using var world = new EnbCameraTestWorld();
        world.Play("obj 9 1 30 0 0 0", "fixed 9 0 0 0 0 0 0 1 0 0 0", "obj 10 1 30 0 0 0", "fixed 10 0 0 0 0 0 0 1 0 0 0");
        Seen a = new(), b = new();
        using var jets = EnbTestJets.Make();
        world.Client.FindClientObjectByObjectId(9)!.SetRenderObj(a, 0, 1f);
        world.Client.FindClientObjectByObjectId(10)!.SetRenderObj(b, 0, 1f);
        var chase = world.Camera.Chase;
        chase.SetHides(true);
        Assert.False(a.Hidden);
        world.Play("run 3 16");
        Assert.True(chase.IsOn && a.Hidden);
        chase.SetHides(false);
        Assert.False(a.Hidden);
        chase.SetHides(true);
        chase.SetObject(10);
        Assert.Equal((false, true), (a.Hidden, b.Hidden));
        chase.SetObject(9);
        Assert.Equal((true, false), (a.Hidden, b.Hidden));
        world.Play("ev 1", "run 1 16");
        Assert.Equal((false, false), (chase.IsOn, a.Hidden));
        chase.SetObject(10);
        chase.SetHides(false);
        chase.SetHides(true);
        Assert.False(b.Hidden);
        chase.SetObject(9);
        world.Play("ev 22", "run 1 16");
        Assert.True(a.Hidden);
    }

    [Fact]
    public void WhatTheOthersAskOfTheCamera()
    {
        using var world = new EnbCameraTestWorld();
        IEnbInterfaceClient window = world.Client;
        IEnbMusicPlace music = world.Client;
        Assert.Equal(0, music.CameraState);
        world.Play(Ship);
        Assert.Equal((1, false), (music.CameraState, world.Client.CameraRunsEngine));
        window.SetLandingTarget13B8(5);
        Assert.Equal(5u, world.Client.LandingTargetId13B8);
        string[] names = ["", "", "Camera_Warp", "Camera_Gate", "", "Camera_Land", "Camera_Dock", "Camera_Land", "Camera_Loot", "Camera_Land"];
        for (int state = 0; state < 12; state++)
        {
            string name = state < names.Length ? names[state] : "";
            world.Play("set opt 255");
            Assert.Equal(state != 4, window.IsCameraOptionOn(state));
            if (name.Length == 0) continue;
            world.Client.Options!.FindBoolean(Encoding.ASCII.GetBytes(name))->Value = 0;
            Assert.False(window.IsCameraOptionOn(state));
            world.Play("set opt 0");
            world.Client.Options!.FindBoolean(Encoding.ASCII.GetBytes(name))->Value = 1;
            Assert.True(window.IsCameraOptionOn(state));
        }

        world.Reports.Clear();
        Assert.True(world.Camera.IsEnabled(12));
        Assert.Equal(["2a5"], world.Reports);
        world.Client.Camera = null;
        Assert.Equal((null, false), (music.CameraState, window.IsCameraOptionOn(3)));
        world.Client.Camera = world.Camera;
    }

    // ---- the modes ----

    private sealed class Files(params (string Name, string Text)[] files) : IEnbFileFactory
    {
        public readonly List<string> Asked = [];
        public IEnbFileClass? GetFile(string name)
        {
            Asked.Add(name);
            foreach (var (file, text) in files)
                if (file == name) return new EnbRetailStaticMeshesTests.Files(name, Encoding.Latin1.GetBytes(text.ReplaceLineEndings("\r\n"))).GetFile(name);
            return new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder")).GetFile(name);
        }
        public void ReturnFile(IEnbFileClass file) { }
    }

    private static string Ini(int count, float first = 10f)
    {
        var text = new StringBuilder();
        for (int i = 0; i < count; i++) text.Append(CultureInfo.InvariantCulture, $"[Mode{i:00}]\nHeading={first + i}\nDistance={i + 0.5f}\nTilt=-20\nFOV=80\nElevationOffset=4\n");
        return text.ToString();
    }

    private const double Radians = 0.017453293005625408;

    [Fact]
    public void TheModesComeFromTheFileOfThePlayer()
    {
        long used = (long)EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        var modes = new EnbCameraModes();
        var files = new Files(("cam-2147483641.ini", Ini(12)), ("spacecam.ini", Ini(3, 50f)));
        modes.Load(files, 0x1_8000_0007);
        Assert.Equal((12u, 1u, 1u), (modes.Count, modes.Current, modes.Last));
        Assert.Equal(((float)(21.0 * Radians), 11.5f), (modes[11].Heading, modes[11].Distance));
        Assert.Equal(((float)(-20.0 * Radians), (float)(80.0 * Radians), (float)(4.0 * Radians)), (modes[3].Tilt, modes[3].FieldOfView, modes[3].ElevationOffset));
        modes[2].Distance = 9f;
        Assert.Equal(9f, modes[2].Distance);
        Assert.Throws<ArgumentOutOfRangeException>(() => modes[12].Distance);
        modes.Destroy();
        Assert.Equal(["cam-2147483641.ini"], files.Asked);
        foreach (var (id, name) in new[] { (40000L, "cam40000.ini"), (0x1_0000_0007L, "cam7.ini"), (0xFFFF_FFFFL, "cam-1.ini") })
        {
            files = new Files();
            modes.Load(files, id);
            Assert.Equal([name, "spacecam.ini"], files.Asked);
            modes.Destroy();
        }

        modes.Load(new Files(("spacecam.ini", Ini(3, 50f))), 7);
        Assert.Equal((3u, (float)(50.0 * Radians)), (modes.Count, modes[0].Heading));
        modes.Destroy();
        modes.Load(new Files(("spacecam.ini", "[Mode00]\nDistance=2\n[Mode02]\nDistance=3\n")), 7);
        Assert.Equal((1u, 2f, (float)(90.0 * Radians)), (modes.Count, modes[0].Distance, modes[0].FieldOfView));
        modes.Destroy();
        Assert.Equal(used, (long)EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    }

    [Fact]
    public void TheKeysGoRoundTheModesOutside()
    {
        var saved = EnbRetailReport.DiagnosticManager;
        List<int> lines = [];
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        var modes = new EnbCameraModes();
        try
        {
            modes.Load(new Files(("spacecam.ini", Ini(4))), 7);
            modes.Set(0);
            modes.Restore();
            Assert.Equal((1u, 1u), (modes.Current, modes.Last));
            modes.Set(0);
            List<uint> way = [];
            for (int i = 0; i < 5; i++)
            {
                modes.Next();
                way.Add(modes.Current);
            }

            Assert.Equal([1u, 2, 3, 1, 2], way);
            modes.Previous();
            Assert.Equal(1u, modes.Current);
            modes.Previous();
            Assert.Equal((3u, 3u), (modes.Current, modes.Last));
            modes.Set(0);
            Assert.Equal((0u, 3u), (modes.Current, modes.Last));
            modes.Previous();
            Assert.Equal(3u, modes.Current);
            modes.Set(0);
            modes.Restore();
            Assert.Equal(3u, modes.Current);
            Assert.Empty(lines);
            modes.Set(4);
            Assert.Equal((0u, 3u), (modes.Current, modes.Last));
            Assert.Equal([0x35], lines);
        }
        finally
        {
            modes.Destroy();
            EnbRetailReport.DiagnosticManager = saved;
        }
    }

    [Fact]
    public void TheInstalledFileHasThem()
    {
        if (EnbInstalledAssetLocator.TryLocate() is not { } paths) return;
        var modes = new EnbCameraModes();
        modes.Load(new EnbRawFileFactory(Path.GetDirectoryName(paths.SpaceCameraIniPath)!), 0);
        // Read once more, line by line.
        var expected = new List<Dictionary<string, float>>();
        foreach (string line in Encoding.Latin1.GetString(File.ReadAllBytes(paths.SpaceCameraIniPath)).Split('\n').Select(l => l.Trim()))
        {
            if (line.StartsWith("[Mode", StringComparison.Ordinal)) expected.Add([]);
            else if (expected.Count > 0 && line.Split('=') is { Length: 2 } pair && float.TryParse(pair[1], CultureInfo.InvariantCulture, out float value)) expected[^1][pair[0].Trim()] = value;
        }

        Assert.True(expected.Count > 1 && expected.Any(m => m["Distance"] > 0f));
        Assert.Equal(expected.Count, (int)modes.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            float At(string key, float other) => expected[i].GetValueOrDefault(key, other);
            ref var mode = ref modes[(uint)i];
            Assert.Equal((At("Distance", 0f), (float)(At("Heading", 0f) * Radians), (float)(At("Tilt", 0f) * Radians)), (mode.Distance, mode.Heading, mode.Tilt));
            Assert.Equal(((float)(At("FOV", 90f) * Radians), (float)(At("ElevationOffset", 0f) * Radians)), (mode.FieldOfView, mode.ElevationOffset));
        }

        modes.Destroy();
    }
}
