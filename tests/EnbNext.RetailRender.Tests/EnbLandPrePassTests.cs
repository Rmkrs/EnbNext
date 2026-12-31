namespace EnbNext.RetailRender.Tests;

/// <summary>The game scene's land pre-pass 0075F8B0 with the land's projector vector (004788B0 / 004786A0).</summary>
public sealed class EnbLandPrePassTests
{
    private sealed class Spy(List<string> log, string name) : EnbTexProjectClass
    {
        public override void PreRender(in EnbMatrix3D cameraTransform)
        {
            log.Add($"{name} {cameraTransform.M14}");
        }
    }

    [Fact]
    public void TheVectorTakesAReferenceAndTheClearReleasesIt()
    {
        var land = new EnbLandClass();
        var a = new EnbTexProjectClass();
        var b = new EnbTexProjectClass();
        land.AddProjector(a);
        land.AddProjector(null);
        land.AddProjector(b);
        land.AddProjector(a);
        Assert.Equal([a, null, b, a], land.Projectors.AsSpan().ToArray());
        Assert.Equal((3, 2), (a.RefCount, b.RefCount));
        land.ClearProjectors();
        Assert.Empty(land.Projectors.AsSpan().ToArray());
        Assert.Equal((1, 1), (a.RefCount, b.RefCount));
    }

    [Fact]
    public void ThePrePassPushesTheDynamicThenTheStaticProjectorsOntoTheLand()
    {
        var log = new List<string>();
        var scene = new EnbGameScene(false);
        var land = new EnbLandClass();
        scene.AddRenderObject(land);
        var manager = scene.ProjectorManager!;
        var s1 = new Spy(log, "s1");
        var s2 = new Spy(log, "s2");
        var d1 = new Spy(log, "d1");
        manager.StaticProjectors.AddTail(s1);
        manager.StaticProjectors.AddTail(s2);
        manager.DynamicProjectors.AddTail(d1);
        var old = new EnbTexProjectClass();
        land.AddProjector(old);

        var camera = new EnbCameraClass();
        camera.SetPosition(new System.Numerics.Vector3(7f, 0f, 0f));
        scene.PreRenderProjectors(camera);

        // The old content released, the camera transform (+0x1C) handed to each Pre_Render, dynamic first.
        Assert.Equal(1, old.RefCount);
        Assert.Equal(["d1 7", "s1 7", "s2 7"], log);
        Assert.Equal<EnbTexProjectClass?>([d1, s1, s2], land.Projectors.AsSpan().ToArray());
        Assert.Equal((2, 2, 2), (d1.RefCount, s1.RefCount, s2.RefCount));

        // A second frame empties the vector before it fills it again.
        scene.PreRenderProjectors(camera);
        Assert.Equal<EnbTexProjectClass?>([d1, s1, s2], land.Projectors.AsSpan().ToArray());
        Assert.Equal((2, 2, 2), (d1.RefCount, s1.RefCount, s2.RefCount));
    }

    [Fact]
    public void WithoutALandOnlyTheProjectorPassRuns()
    {
        var log = new List<string>();
        var scene = new EnbGameScene(false);
        scene.ProjectorManager!.StaticProjectors.AddTail(new Spy(log, "s"));
        scene.PreRenderProjectors(new EnbCameraClass());
        Assert.Empty(log);
    }
}
