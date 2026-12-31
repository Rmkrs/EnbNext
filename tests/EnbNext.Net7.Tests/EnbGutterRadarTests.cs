using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Placed = EnbNext.Net7.Tests.EnbTargetReticleTests.Placed;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using GutterWorld = EnbNext.Net7.Tests.EnbGutterDataTests.World;

namespace EnbNext.Net7.Tests;

/// <summary>Where each object is in the picture or at its edge (gutter_radar.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGutterRadarTests
{
    /// <summary>The camera at 0, 0, 0 looks along -z; what is 100 away and 100 wide is as wide as the picture.</summary>
    internal sealed class Seen : IDisposable
    {
        public readonly GutterWorld World;
        public readonly EnbCameraClass Camera = new();
        public readonly EnbGutterRadar Radar;
        public readonly EnbInterfaceMouse Mouse;

        public Seen(Rig rig, EnbSClient? client = null)
        {
            World = new GutterWorld(rig, client);
            Camera.SetProjectionBounds(new Vector2(-0.5f, -0.5f), new Vector2(0.5f, 0.5f));
            var view = new EnbMainView();
            view.SetCamera(Camera);
            World.Client.MainView1354 = view;
            World.Client.Mouse = Mouse = new EnbInterfaceMouse(World.Client);
            Radar = new EnbGutterRadar(World.Client, World.Scene);
            rig.Said.Clear();
        }

        public Placed Add(uint id, float x, float y, float z, float radius = 5f)
        {
            var obj = new Placed(World.Client, 0, id, new Vector3(x, y, z), radius);
            World.Client.AddGameObject(obj);
            EnbRadarData.FindOrCreate(obj, true);
            World.Rig.Said.Clear();
            return obj;
        }

        public void Show(EnbClientGameObject obj)
        {
            var cache = new EnbRadarSystemDataCache();
            cache.SetObject(obj);
            Radar.Show(in cache);
        }

        public void Dispose()
        {
            Radar.Destroy();
            World.Client.MainView1354!.SetCamera(null);
            World.Client.MainView1354 = null;
            World.Client.Mouse = null;
            Mouse.Destroy();
            World.Dispose();
            Camera.ReleaseRef();
        }
    }

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True((expected - actual).Length() < 1e-4f, expected + " " + actual);

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_outside_goes_to_the_edge() => Rig.With(rig =>
    {
        using var seen = new Seen(rig);
        var radar = seen.Radar;
        void At(float x, float y, float z, bool inside, float toX, float toY, float size, float far = 0f)
        {
            Assert.Equal(inside, radar.Find(new Vector3(x, y, z), 5f));
            Near(new Vector3(toX, toY, far == 0f ? z : far), radar.Place10);
            Assert.Equal(size, radar.Size1C, 4);
        }

        At(10f, 5f, -100f, true, 0.6f, 0.45f, 0.05f);
        At(-10f, -5f, -200f, true, 0.45f, 0.525f, 0.025f);
        At(49f, 48f, -100f, true, 0.99f, 0.02f, 0.05f);
        At(49.1f, 0f, -100f, false, 0.990625f, 0.5f, 0.05f); // the edge is a little before the picture's
        At(0f, 48.8f, -100f, false, 0.5f, 0.0125f, 0.0125f); // above the middle counts as outside, as to its left
        At(80f, 0f, -100f, false, 0.990625f, 0.5f, 0.05f);
        At(-80f, 40f, -100f, false, 0.009375f, 0.5f - 0.2453125f, 0.0125f); // 0.8 outside: no smaller than 0.0125
        At(40f, 80f, -100f, false, 0.74375f, 0.0125f, 0.0125f);
        At(-40f, -80f, -100f, false, 0.25625f, 0.9875f, 0.0125f);
        At(102f, 0f, -100f, false, 0.990625f, 0.5f, 0.03f);
        At(0f, -101f, -100f, false, 0.5f, 0.9875f, 0.04f);
        At(0f, 2f, -100f, true, 0.5f, 0.48f, 0.05f);
        // Behind the camera: to the side it is on.
        At(10f, 5f, 100f, false, 0.990625f, 0.5f - 0.2453125f, 0.0125f);
        At(-10f, 20f, 100f, false, 0.5f - 0.24375f, 0.0125f, 0.05f);
        foreach (float z in new[] { 0f, -0.00005f })
        {
            Assert.False(radar.Find(new Vector3(1f, 0f, z), 5f));
            Near(new Vector3(0.990625f, 0.5f, 0.0001f), radar.Place10);
            Assert.InRange(radar.Size1C, 39999f, 40001f); // 10000 outside of 50000
        }
        // Not the whole of it lies outside: only as much smaller.
        Assert.False(radar.Find(new Vector3(103f, -101f, -100f), 5f));
        Assert.Equal(0.02f, radar.Size1C, 4);
        Assert.False(radar.Find(new Vector3(101f, -103f, -100f), 5f));
        Assert.Equal(0.02f, radar.Size1C, 4);
        // A picture of another shape.
        seen.Camera.SetProjectionBounds(new Vector2(-1f, -0.5f), new Vector2(1f, 0.5f));
        At(10f, 5f, -100f, true, 0.55f, 0.45f, 0.025f);
        At(-40f, 80f, -100f, false, 0.5f - 0.24375f / 2f, 0.0125f, 0.0125f);
        At(-200f, 40f, -100f, false, 0.009375f, 0.5f - 0.490625f * 2f * 40f / 200f, 0.0125f);
        Assert.Empty(rig.Said);
    });

    private sealed class Options : IEnbMainViewOptions
    {
        public float Near = 100f, Far = 300f, Least = 0.5f;
        public bool GetBoolean(string name) => throw new InvalidOperationException();
        public float GetFloat(string name) => name switch
        {
            "Gutter_Icon_Min_Distance" => Near, "Gutter_Icon_Max_Distance" => Far, "Gutter_Icon_Min_Scale" => Least, _ => throw new InvalidOperationException(name),
        };
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void An_icon_far_away_is_smaller() => Rig.With(rig =>
    {
        using var seen = new Seen(rig);
        var ship = seen.Add(3, 0f, 0f, -206f);
        var options = new Options();
        float Scale()
        {
            seen.Show(ship);
            return EnbGutterData.FindOrCreate(ship, false)!.IconRenderObject!.Transform.M11;
        }

        Assert.Equal(1f, Scale());
        seen.Radar.Options = options;
        Assert.Equal(0.75f, Scale(), 5); // 200 from surface to surface
        ship.At.Z = -105f;
        Assert.Equal(1f, Scale());
        ship.At.Z = -400f;
        Assert.Equal(0.5f, Scale());
        seen.Camera.SetPosition(new Vector3(0f, 0f, -194f));
        Assert.Equal(0.75f, Scale(), 5);
        foreach (var wrong in new[] { new Options { Least = -0.1f }, new Options { Near = 0f }, new Options { Far = 0f }, new Options { Near = 300f }, new Options { Far = float.NaN } })
        {
            seen.Radar.Options = wrong;
            Assert.Equal(1f, Scale());
        }
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_object_is_shown_with_its_corners() => Rig.With(rig =>
    {
        using var seen = new Seen(rig);
        var radar = seen.Radar;
        Placed target = seen.Add(3, 10f, 5f, -100f), hover = seen.Add(4, -10f, -5f, -100f), other = seen.Add(5, 30f, 0f, -100f);
        var mouse = new EnbStarMapHoverResolver();
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.38f, 0.55f);
        seen.Mouse.Update();
        mouse.Reset(target);
        radar.Begin(target, hover, mouse);
        Assert.Equal((0.009375f, 0.0125f, seen.Mouse.Place14.X, seen.Mouse.Place14.Y), (mouse.HalfWidth, mouse.HalfHeight, mouse.X, mouse.Y));
        Assert.Same(seen.Camera, mouse.LayerCamera);
        Assert.Equal((target, hover), (radar.Target08.Object40, radar.Mouse0C.Object40));
        foreach (var obj in new[] { target, hover, other })
        {
            seen.Show(obj);
            var place = radar.Place10;
            var reticle = obj == target ? radar.Target08 : radar.Mouse0C;
            if (obj != other) Near(new Vector3(place.X * 640f - 320f, place.Y * -480f + 240f, 0f), EnbGalaxyLineRenderObj.PlaceOf(reticle.Model08!));
            var gutter = EnbGutterData.FindOrCreate(obj, false)!;
            Assert.Same(seen.World.Scene, gutter.IconScene());
            float away = 0.05f - 0.0176776684820652f, dx = place.X - 0.5f, dy = place.Y - 0.5f, length = MathF.Sqrt(dx * dx + dy * dy);
            Assert.Equal((place.X + dx / length * away, place.Y + dy / length * away), (gutter.MapPositionX, gutter.MapPositionY), new Close());
        }
        // Within the way of its icon round it: the one under the mouse, and not the one it was before.
        Assert.Equal((hover, 1, 0), (mouse.Best, mouse.BestKind, mouse.CurrentKind));
        radar.End();

        mouse.Reset(hover);
        radar.Begin(target, null, mouse);
        seen.Show(hover);
        Assert.Equal((null, 1), (mouse.Best, mouse.CurrentKind));
        Assert.Null(radar.Mouse0C.Model08!.PeekScene());
        rig.Said.Clear();
        radar.Begin(target, null, mouse); // without an end
        Assert.Equal([$"{0x68}"], rig.Said);
        radar.End();
        rig.Said.Clear();

        // The arrows go along.
        var ui = new EnbClientUiView(new EnbClientUiList());
        var sort = new EnbLocalInterfaceSort(ui, true);
        var data = EnbGutterData.FindOrCreate(target, false)!;
        data.ShowArrows(true, new Ui(ui));
        radar.Begin(target, null, null);
        seen.Show(target);
        Near(new Vector3(radar.Place10.X * 640f - 320f, radar.Place10.Y * -480f + 240f, 0f), EnbGalaxyLineRenderObj.PlaceOf(data.Arrows28!.Model00!));
        data.ShowArrows(false, null);
        sort.Close();
        radar.End();
        Assert.Empty(rig.Said);
        EnbAllocations.None(100, () =>
        {
            mouse.Reset(null);
            radar.Begin(target, hover, mouse);
            seen.Show(target);
            seen.Show(hover);
            seen.Show(other);
            radar.End();
        });

        var none = new EnbRadarSystemDataCache();
        radar.Show(in none);
        Assert.Equal([$"{0x64}", $"{0x89}"], rig.Said);
        rig.Said.Clear();
        seen.World.Client.Mouse = null;
        radar.Begin(null, null, null);
        var view = seen.World.Client.MainView1354;
        seen.World.Client.MainView1354 = null;
        radar.Begin(null, null, null);
        Assert.Equal([$"{0x66}", $"{0x65}"], rig.Said);
        Assert.Same(target, radar.Target08.Object40); // nothing changed
        seen.World.Client.MainView1354 = view;
        ui.ReleaseRef();
    });

    internal sealed class Ui(IEnbSceneClass scene) : IEnbGadgetView
    {
        public Vector2 Size40 => new(640f, 480f);
        public IEnbSceneClass? GetScene() => scene;
    }

    private sealed class Close : IEqualityComparer<(float X, float Y)>
    {
        public bool Equals((float X, float Y) a, (float X, float Y) b) => MathF.Abs(a.X - b.X) < 1e-4f && MathF.Abs(a.Y - b.Y) < 1e-4f;
        public int GetHashCode((float X, float Y) a) => 0;
    }
}
