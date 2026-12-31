using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The icon scene RObj2Texture 004973E0 / 004976B0, the preview scale 0079B6B0 and the engine-glow step
/// 007008B0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStarMapIconTests
{
    [Fact]
    public void TheConstructorBuildsTheCameraAndTheLight()
    {
        var scene = new EnbRObj2Texture();
        scene.Construct(64, 64, 0, 0, 0, 0);
        Assert.True(scene.Orthographic);
        Assert.Equal(2, scene.Format);
        Assert.Equal(64, scene.Width);
        Assert.Equal(64, scene.Height);
        var camera = scene.Camera!;
        Assert.Equal(1, camera.RefCount);
        Assert.Equal(0.2f, camera.ZNear);
        Assert.Equal(500f, camera.ZFar);
        Assert.Equal(Vector2.Zero, camera.ViewportMin);
        Assert.Equal(Vector2.One, camera.ViewportMax);
        Assert.False(camera.ProjectionValid);
        var fov = new EnbCameraClass();
        fov.SetFieldOfView(1.5707964f, 1.5707964f);
        Assert.Equal(fov.ViewPlaneMin, camera.ViewPlaneMin);
        Assert.Equal(fov.ViewPlaneMax, camera.ViewPlaneMax);
        var light = scene.Light!;
        Assert.Equal(1, light.RefCount);
        Assert.Equal(0, light.Type);
        Assert.Equal(1.0f, light.Intensity);
        Assert.True((light.Bits & EnbRenderObjBits.ForceVisible) != 0);
        Assert.Equal(1e6f, light.AttenuationStart);
        Assert.Equal(1e6f, light.AttenuationEnd);
        Assert.Equal(new Vector3(0.3f), light.Ambient);
        Assert.Equal(Vector3.One, light.Diffuse);
        Assert.Equal(Vector3.One, light.Specular);
        Assert.Equal(EnbMatrix3D.Identity, light.Transform);
    }

    [Fact]
    public void TheMarginsSetTheViewport()
    {
        var scene = new EnbRObj2Texture();
        scene.Construct(100, 50, 10, 20, 5, 15);
        Assert.Equal(10, scene.MarginLeft);
        Assert.Equal(20, scene.MarginRight);
        Assert.Equal(5, scene.MarginTop);
        Assert.Equal(15, scene.MarginBottom);
        Assert.Equal(new Vector2(0.1f, 0.1f), scene.Camera!.ViewportMin);
        Assert.Equal(new Vector2(0.8f, 0.7f), scene.Camera.ViewportMax);
    }

    [Fact]
    public void TheDestructorReleasesTheLightThenTheCamera()
    {
        var scene = new EnbRObj2Texture();
        scene.Construct(64, 64, 0, 0, 0, 0);
        var camera = scene.Camera!;
        var light = scene.Light!;
        camera.AddRef();
        light.AddRef();
        scene.Destruct();
        Assert.Null(scene.Camera);
        Assert.Null(scene.Light);
        Assert.Equal(1, camera.RefCount);
        Assert.Equal(1, light.RefCount);
    }

    [Fact]
    public void ThePreviewScaleIs75() => Assert.Equal(75.0f, EnbStarMapObjectPresentation.PreviewScale());

    private sealed class Model : EnbRenderObjClass
    {
        public int BoneWalks;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model();
        public override int GetNumBones()
        {
            BoneWalks++;
            return 0;
        }
    }

    private static (EnbClientGameObject Obj, Model? Model) Ship(byte type, EnbAuxDataEntry? organic, bool withModel)
    {
        var obj = new EnbClientGameObject { ObjectId = 1, ObjectType = type };
        if (organic is { } o) EnbTestShipTree.Organic(obj, (uint)o.State70, (byte)o.Value84);
        Model? model = null;
        if (withModel)
        {
            model = new Model();
            obj.SetRenderObj(model, -1, 1f);
            model.BoneWalks = 0;
        }
        obj.Byte0FC = true;
        return (obj, model);
    }

    [Fact]
    public void AnInorganicShipHidesItsEngineGlow()
    {
        foreach (var organic in new EnbAuxDataEntry?[] { null, new EnbAuxDataEntry(0, 1), new EnbAuxDataEntry(1, 0) })
        {
            var (obj, model) = Ship(1, organic, true);
            Assert.True(obj.HideEngineGlowUnlessOrganic());
            Assert.False(obj.Byte0FC);
            Assert.Equal(1, model!.BoneWalks);
        }
        var (station, stationModel) = Ship(0x19, null, true);
        Assert.True(station.HideEngineGlowUnlessOrganic());
        Assert.Equal(1, stationModel!.BoneWalks);
    }

    [Fact]
    public void OrganicShipsOtherTypesAndNoModelLeaveItAlone()
    {
        var (organic, organicModel) = Ship(0, new EnbAuxDataEntry(1, 1), true);
        Assert.False(organic.HideEngineGlowUnlessOrganic());
        Assert.True(organic.Byte0FC);
        Assert.Equal(0, organicModel!.BoneWalks);
        var (other, otherModel) = Ship(3, null, true);
        Assert.False(other.HideEngineGlowUnlessOrganic());
        Assert.Equal(0, otherModel!.BoneWalks);
        var (bare, _) = Ship(1, null, false);
        Assert.False(bare.HideEngineGlowUnlessOrganic());
        Assert.True(bare.Byte0FC);
    }

    [Fact]
    public void ObjectIsActivePlayerTypeIsTypeOne()
    {
        Assert.True(new EnbClientGameObject { ObjectType = 1 }.IsActivePlayerType());
        Assert.False(new EnbClientGameObject { ObjectType = 0 }.IsActivePlayerType());
    }
}
