using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbSimpleSceneAccessorTests
{
    [Fact]
    public void TheAmbient()
    {
        var scene = new EnbSimpleSceneClass();
        scene.SetAmbient(new Vector3(0.1f, 0.2f, 0.3f));
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), scene.Ambient);
        Assert.Equal(scene.Ambient, scene.GetAmbient());
    }

    [Fact]
    public void TheFog()
    {
        var scene = new EnbSimpleSceneClass();
        scene.SetFogEnable(true);
        Assert.True(scene.FogEnabled);
        Assert.True(scene.GetFogEnable());
        scene.SetFogColor(new Vector3(1f, 0.5f, 0.25f));
        Assert.Equal(new Vector3(1f, 0.5f, 0.25f), scene.FogColor);
        Assert.Equal(scene.FogColor, scene.GetFogColor());
        scene.SetFogRange(10f, 500f);
        Assert.Equal((10f, 500f), (scene.FogStart, scene.FogEnd));
        scene.GetFogRange(out float start, out float end);
        Assert.Equal((10f, 500f), (start, end));
    }
}
