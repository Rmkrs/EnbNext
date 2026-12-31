using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A scene in a part of a window (pip_scene.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbPipSceneTests : IDisposable
{
    private sealed class View : EnbClientView;

    private sealed class Window(EnbUiView view) : EnbInterfaceWindow(view, view.GetScene(), 0x84);

    private sealed class Picture : EnbRenderObjClass
    {
        public Vector2 TopLeft, BottomRight;
        public EnbAABoxClass Room;
        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> name)
        {
            var m = EnbMatrix3D.Identity;
            (m.M14, m.M24) = name switch { "tl" => (TopLeft.X, TopLeft.Y), "br" => (BottomRight.X, BottomRight.Y), _ => (float.NaN, float.NaN) };
            return m;
        }
        public override ref readonly EnbAABoxClass GetBoundingBox() => ref Room;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly View _view = new();

    public EnbPipSceneTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        _view.InitializeClientViewRenderResources();
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _reportBefore;
        _view.ReleaseClientViewRenderResources();
        _view.Destroy();
    }

    private static EnbPipPlace PlaceOf(EnbPipScene pip) => pip.Place14;

    [Fact]
    public void ItLiesBetweenTheBonesOfTheWindow()
    {
        var pip = new EnbPipScene(null);
        Assert.Equal((false, Vector3.Zero, 1, 1), (pip.Scene08!.FogEnabled, pip.Scene08.Ambient, pip.Scene08.RefCount, pip.Camera0C!.RefCount));
        var picture = new Picture { TopLeft = new(-160f, 120f), BottomRight = new(40f, 20f) };
        Assert.True(pip.Configure(picture, true));
        var place = PlaceOf(pip);
        Assert.Equal((-160f, 20f, 40f, 120f, 200f, 100f), (place.Left14, place.Bottom18, place.Right1C, place.Top20, place.Width24, place.Height28));
        Assert.Equal(new Vector2(-60f, 70f), pip.Middle2C);
        // The camera: that part of the screen, 1 wide on the longer side.
        var camera = pip.Camera0C;
        float w = 1f / 640f, h = 1f / 480f;
        Assert.Equal(new Vector2(160f * w, 120f * h), camera.ViewportMin);
        Assert.Equal(new Vector2(200f * w + 160f * w, 100f * h + 120f * h), camera.ViewportMax);
        Assert.Equal((new Vector2(-0.5f, -(0.5f / 200f * 100f)), new Vector2(0.5f, 0.5f / 200f * 100f), false), (camera.ViewPlaneMin, camera.ViewPlaneMax, camera.ProjectionValid));

        picture.BottomRight = new(-160f, 20f);
        Assert.False(pip.Configure(picture, true));
        picture.BottomRight = new(40f, 120f);
        Assert.False(pip.Configure(picture, true));
        picture.BottomRight = new(float.NaN, 20f);
        Assert.False(pip.Configure(picture, true));
        Assert.False(pip.Configure(null, true));
        Assert.Equal([0x80, 0x83, 0x80, 0x71], _lines);
        Assert.Equal(new Vector2(160f * w, 120f * h), camera.ViewportMin);
        pip.Destroy();
    }

    [Fact]
    public void OrInTheBoxOfAnObject()
    {
        var pip = new EnbPipScene(null);
        var picture = new Picture { Room = new EnbAABoxClass { Center = new Vector3(10f, -20f, 5f), Extent = new Vector3(30f, 40f, 0f) } };
        Assert.True(pip.Configure(picture, false));
        var place = PlaceOf(pip);
        Assert.Equal((-20f, -60f, 40f, 20f, 60f, 80f), (place.Left14, place.Bottom18, place.Right1C, place.Top20, place.Width24, place.Height28));
        Assert.Equal(new Vector2(10f, -20f), pip.Middle2C);
        var camera = pip.Camera0C!;
        Assert.Equal(new Vector2(300f * (1f / 640f), 220f * (1f / 480f)), camera.ViewportMin);
        Assert.Equal((new Vector2(-(0.5f / 80f * 60f), -0.5f), new Vector2(0.5f / 80f * 60f, 0.5f)), (camera.ViewPlaneMin, camera.ViewPlaneMax));
        picture.Room.Extent = new Vector3(0f, 40f, 0f);
        Assert.False(pip.Configure(picture, false));
        picture.Room.Extent = new Vector3(30f, 0f, 0f);
        Assert.False(pip.Configure(picture, false));
        Assert.Equal([0x8E, 0x91], _lines);
        pip.Destroy();
        Assert.False(pip.Configure(new Picture { BottomRight = new(1f, -1f) }, true)); // gone
        Assert.Equal([0x8E, 0x91], _lines);
    }

    [Fact]
    public void AViewDrawsItInTheLayerOfAWindow()
    {
        var window = new Window(_view);
        var list = _view.GetSortList()!;
        int blocks = EnbMaterialBlocks.LiveOfThread;
        for (int i = 0; i < 100; i++)
        {
            var pip = new EnbPipScene(null);
            var (scene, camera) = (pip.Scene08!, pip.Camera0C!);
            Assert.False(pip.Hide());
            var sort = new EnbLocalInterfaceSort(window);
            Assert.True(pip.Show(_view, 100, 7));
            Assert.True(pip.Show(_view, 250, 9)); // once only
            sort.Close();
            var entry = list.PipScenes.Find(scene)!.Value!;
            Assert.Equal((window, camera, 250f, 9u, 250f, 1), (entry.SubList!.Interface, entry.Camera, entry.PolyBudget, entry.Level, list.PipPolyBudget, list.PipScenes.Count));
            Assert.Equal((2, 2, _view), (scene.RefCount, camera.RefCount, pip.View10));
            if (i % 2 == 0)
            {
                Assert.True(pip.Hide());
                Assert.Equal((1, 1, null), (scene.RefCount, camera.RefCount, pip.View10));
            }
            scene.AddRef();
            camera.AddRef();
            pip.Destroy();
            Assert.Equal((1, 1, 0, 0f), (scene.RefCount, camera.RefCount, list.PipScenes.Count, list.PipPolyBudget));
            scene.ReleaseRef();
            camera.ReleaseRef();
        }
        Assert.Equal(blocks, EnbMaterialBlocks.LiveOfThread);
        Assert.Empty(_lines);
        var last = new EnbPipScene(null);
        Assert.False(last.Show(null, 1, 1));
        Assert.Equal([0xC3], _lines);
        // No window's layer is the list's: it refuses, and retail says yes.
        Assert.True(last.Show(_view, 1, 1));
        Assert.Equal([0xC3, 0x224], _lines);
        last.Destroy();
        window.SetView(null, false);
        window.Release();
    }
}
