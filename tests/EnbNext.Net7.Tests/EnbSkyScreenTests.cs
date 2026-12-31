using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sky screen 0053AA30 (vtable 00AEE924: vt+0x54 0053AB80, vt+0x58 0053AC00, vt+0x5C 0053AC40, vt+0x60 0053AE30, vt+0x88 0053AC80, vt+0x8C 0053AD40, destructor 0053AAB0 / 00540E90).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSkyScreenTests
{
    private sealed class View(EnbCameraClass? camera, bool list = true) : IEnbSkyScreenView
    {
        public EnbCameraClass? Camera = camera;
        public EnbCameraClass? GetSkyCamera() => Camera;
        public bool HasUiList() => list;
    }

    private static EnbRenderObjClass Marker(string name) => new EnbNullRenderObjClass(name);

    private static Vector3 At(EnbRenderObjClass obj) => new(obj.Transform.M14, obj.Transform.M24, obj.Transform.M34);

    [Fact]
    public void TheOverrideStandsInForTheSkyWhileSet()
    {
        var scene = new EnbSimpleSceneClass();
        var reports = new List<(uint, uint, int)>();
        var screen = new EnbSkyScreen(new View(null), scene, (m, f, l) => reports.Add((m, f, l)), (m, f, l) => reports.Add((m, f, l)));
        Assert.Equal(2, scene.RefCount);
        screen.Initialize();
        var nul = screen.Sky!;
        screen.Activate();
        Assert.True(scene.RenderList.Contains(nul));

        var sky = Marker("SKY");
        screen.SetSky(sky);
        // The screen's count and the scene's.
        Assert.Equal(3, sky.RefCount);
        Assert.False(scene.RenderList.Contains(nul));
        Assert.True(scene.RenderList.Contains(sky));

        var over = Marker("NEB");
        screen.SetOverride(over);
        Assert.Same(over, screen.Override);
        Assert.False(scene.RenderList.Contains(sky));
        Assert.True(scene.RenderList.Contains(over));
        // vt+0x88 while overridden: the new sky is held but stays out of the scene.
        var sky2 = Marker("SKY2");
        screen.SetSky(sky2);
        Assert.Equal(1, sky.RefCount);
        Assert.False(scene.RenderList.Contains(sky2));
        // 00513600(0): the override leaves, the sky comes back.
        screen.SetOverride(null);
        Assert.Null(screen.Override);
        Assert.Equal(1, over.RefCount);
        Assert.False(scene.RenderList.Contains(over));
        Assert.True(scene.RenderList.Contains(sky2));
        screen.SetOverride(null);

        screen.Deactivate();
        Assert.False(screen.Active);
        Assert.False(scene.RenderList.Contains(sky2));
        screen.SetSky(sky);
        Assert.False(scene.RenderList.Contains(sky));

        screen.View = null;
        screen.Destroy();
        Assert.Null(screen.Sky);
        Assert.Equal(1, sky.RefCount);
        Assert.Equal(1, scene.RefCount);
        Assert.Empty(reports);
    }

    [Fact]
    public void UpdateMovesTheShownObjectToTheCamera()
    {
        var scene = new EnbSimpleSceneClass();
        var reports = new List<(uint, uint, int)>();
        var camera = new EnbCameraClass();
        camera.SetPosition(new Vector3(10f, -20f, 30f));
        var view = new View(camera);
        var screen = new EnbSkyScreen(view, scene, (m, f, l) => reports.Add((m, f, l)), (m, f, l) => reports.Add((m, f, l)));
        screen.Initialize();
        screen.Activate();
        screen.Update();
        Assert.Equal(new Vector3(10f, -20f, 30f), At(screen.Sky!));
        var over = Marker("NEB");
        screen.SetOverride(over);
        camera.SetPosition(new Vector3(1f, 2f, 3f));
        screen.Update();
        Assert.Equal(new Vector3(1f, 2f, 3f), At(over));
        Assert.Equal(new Vector3(10f, -20f, 30f), At(screen.Sky!));

        view.Camera = null;
        screen.Update();
        screen.View = null;
        screen.Update();
        Assert.Equal([(0x00B78CB0u, 0x00B78C80u, 0x7F), (0x00B78CBCu, 0x00B78C80u, 0x7D)], reports);
    }

    [Fact]
    public void AScreenWithoutTheUiListReportsAndStaysInactive()
    {
        var scene = new EnbSimpleSceneClass();
        var asserts = new List<(uint, uint, int)>();
        var fails = new List<(uint, uint, int)>();
        var screen = new EnbSkyScreen(new View(null, list: false), scene, (m, f, l) => asserts.Add((m, f, l)), (m, f, l) => fails.Add((m, f, l)));
        Assert.Equal([(0x00B793A8u, 0x00B793ACu, 0x54)], asserts);
        screen.Initialize();
        screen.Activate();
        Assert.False(screen.Active);
        Assert.Equal([(0x00B793E4u, 0x00B793ACu, 0xBF)], fails);
        // 0053AC00 adds the object whatever the activation gave.
        Assert.True(scene.RenderList.Contains(screen.Sky!));
        // 0053AC80 with null: the report, then the fault.
        Assert.Throws<NullReferenceException>(() => screen.SetSky(null));
        Assert.Equal((0x00B78C78u, 0x00B78C80u, 0x51), asserts[^1]);
    }
}
