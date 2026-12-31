using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbLightClassTests
{
    [Fact]
    public void APointLightHasTheConstructorDefaults()
    {
        var light = new EnbLightClass(0);
        Assert.Equal(0, light.Type);
        Assert.Equal(1f, light.Intensity);
        Assert.Equal((Vector3.One, Vector3.One, Vector3.One), (light.Ambient, light.Diffuse, light.Specular));
        Assert.Equal((50f, 100f), (light.AttenuationStart, light.AttenuationEnd));
        Assert.Equal((0.7853982f, 0.70710677f, 1f), (light.SpotAngle, light.SpotCosine, light.Falloff));
        Assert.Equal(new Vector3(0, 0, 1), light.Direction);
        Assert.Equal(1, light.RefCount);
        Assert.True((light.Bits & EnbRenderObjBits.ForceVisible) == 0);
        Assert.Equal(0xE, light.GetClassId());
    }

    [Fact]
    public void ADirectionalLightIsForceVisible()
        => Assert.True((new EnbLightClass(1).Bits & EnbRenderObjBits.ForceVisible) != 0);

    [Fact]
    public void AddAndRemoveFromAScene()
    {
        var scene = new EnbSimpleSceneClass();
        var light = new EnbLightClass(0);
        light.AddToScene(scene);
        Assert.Equal([light], scene.RenderList.Items().Cast<EnbLightClass>());
        Assert.Equal([light], scene.LightList.Items());
        Assert.Equal(3, light.RefCount);
        light.RemoveFromScene();
        Assert.Empty(scene.RenderList.Items());
        Assert.Empty(scene.LightList.Items());
        Assert.Equal(1, light.RefCount);
    }

    [Fact]
    public void APointLightInFrontIsVisibleAndLit()
    {
        EnbPredictiveLodOptimizer.Clear();
        try
        {
            var scene = new EnbSimpleSceneClass();
            var light = new EnbLightClass(0) { Bits = EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden };
            light.SetPosition(new Vector3(0, 0, -150));
            light.AddToScene(scene);
            var camera = new EnbCameraClass();
            scene.CheckVisibility(camera);
            Assert.True((light.Bits & EnbRenderObjBits.Visible) != 0);
            Assert.Equal(100f, light.GetBoundingSphere().Radius);
            Assert.Equal(new Vector3(0, 0, -150), light.GetBoundingSphere().Center);
            var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
            var ri58_40 = new EnbRenderInfoClass(camera);
            scene.CustomizedRender(ref ri58_40, dx8);
            Assert.True(dx8.LightEnabled(0));
            Assert.Equal(new Vector3(0, 0, -150), dx8.Light(0).Position);
        }
        finally { EnbPredictiveLodOptimizer.Clear(); }
    }

    [Fact]
    public void RenderDoesNothingAndCloneCopiesTheLight()
    {
        var light = new EnbLightClass(0);
        var ri69_26 = new EnbRenderInfoClass(new EnbCameraClass());
        light.Render(ref ri69_26);
        Assert.Equal(0, Assert.IsType<EnbLightClass>(light.Clone()).Type);
    }

    [Fact]
    public void TheObjectBox()
    {
        var light = new EnbLightClass(0);
        var box = new EnbAABoxClass();
        light.GetObjectBox(ref box);
        Assert.Equal((Vector3.Zero, new Vector3(100, 100, 100)), (box.Center, box.Extent));
    }
}
