using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbSimpleSceneVisibilityTests
{
    private sealed class Polys(int count) : EnbRenderObjClass
    {
        public override int GetNumPolys() => count;
        public override EnbRenderObjClass Clone() => new Polys(count);
        public override int GetClassId() => -1;
    }

    private static Polys Visible(int polys)
    {
        var obj = new Polys(polys);
        obj.Bits |= EnbRenderObjBits.ForceVisible | EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden;
        return obj;
    }

    private static void Clean(Action body)
    {
        EnbPredictiveLodOptimizer.Clear();
        try { body(); }
        finally { EnbPredictiveLodOptimizer.Clear(); }
    }

    [Fact]
    public void AForceVisibleObjectIsVisibleAndPreparesItsLod()
        => Clean(() =>
        {
            var scene = new EnbSimpleSceneClass();
            var obj = Visible(7);
            scene.AddRenderObject(obj);
            scene.CheckVisibility(new EnbCameraClass());
            Assert.True((obj.Bits & EnbRenderObjBits.Visible) != 0);
            Assert.Equal(7f, EnbPredictiveLodOptimizer.TotalCost);
            Assert.True(scene.VisibilityChecked);
        });

    [Fact]
    public void NoLodPrepareSkipsPrepareLod()
        => Clean(() =>
        {
            var scene = new EnbSimpleSceneClass();
            var obj = Visible(7);
            obj.Bits |= EnbRenderObjBits.NoLodPrepare;
            scene.AddRenderObject(obj);
            scene.CheckVisibility(new EnbCameraClass());
            Assert.True((obj.Bits & EnbRenderObjBits.Visible) != 0);
            Assert.Equal(0f, EnbPredictiveLodOptimizer.TotalCost);
            Assert.Equal(0x8000u, (uint)EnbRenderObjBits.NoLodPrepare);
        });

    [Fact]
    public void AHiddenObjectIsVisibleButDoesNotPrepare()
        => Clean(() =>
        {
            var scene = new EnbSimpleSceneClass();
            var obj = Visible(7);
            obj.Bits &= ~EnbRenderObjBits.NotHidden;
            scene.AddRenderObject(obj);
            scene.CheckVisibility(new EnbCameraClass());
            Assert.True((obj.Bits & EnbRenderObjBits.Visible) != 0);
            Assert.Equal(0f, EnbPredictiveLodOptimizer.TotalCost);
        });

    [Fact]
    public void AForceVisibleHlodIsListedByTheOptimizer()
        => Clean(() =>
        {
            var assets = new EnbW3DAssetManager();
            foreach (var name in new[] { "L0", "L1", "L2" })
                assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
            var def = new EnbHLodDefinition
            {
                Name = "SHIP", HTreeName = "", LodCount = 3,
                Levels = [.. new[] { "L0", "L1", "L2" }.Select(n => new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = [n], SubObjectPivots = [0] })],
            };
            var hlod = new EnbHLodClass(def, assets);
            hlod.Bits |= EnbRenderObjBits.ForceVisible | EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden | EnbRenderObjBits.BoundsValid;
            hlod.Sphere = new EnbSphereClass { Center = new Vector3(10, 0, 0), Radius = 1 };
            var scene = new EnbSimpleSceneClass();
            scene.AddRenderObject(hlod);
            scene.CheckVisibility(new EnbCameraClass());
            Assert.Equal([hlod], EnbPredictiveLodOptimizer.Listed.ToArray());
        });

    [Fact]
    public void AnEmptySceneIsChecked()
    {
        var scene = new EnbSimpleSceneClass();
        scene.CheckVisibility(new EnbCameraClass());
        Assert.True(scene.VisibilityChecked);
    }

    private static Polys At(float z)
    {
        var obj = new Polys(5);
        obj.Bits |= EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden | EnbRenderObjBits.BoundsValid;
        obj.Sphere = new EnbSphereClass { Center = new Vector3(0, 0, z), Radius = 1 };
        return obj;
    }

    [Fact]
    public void ASphereInFrontIsVisibleAndPrepares()
        => Clean(() =>
        {
            var scene = new EnbSimpleSceneClass();
            var obj = At(-10);
            scene.AddRenderObject(obj);
            scene.CheckVisibility(new EnbCameraClass());
            Assert.True((obj.Bits & EnbRenderObjBits.Visible) != 0);
            Assert.Equal(5f, EnbPredictiveLodOptimizer.TotalCost);
        });

    [Fact]
    public void ASphereBehindIsCulled()
        => Clean(() =>
        {
            var scene = new EnbSimpleSceneClass();
            var obj = At(10);
            obj.Bits |= EnbRenderObjBits.Visible;
            scene.AddRenderObject(obj);
            scene.CheckVisibility(new EnbCameraClass());
            Assert.True((obj.Bits & EnbRenderObjBits.Visible) == 0);
            Assert.Equal(0f, EnbPredictiveLodOptimizer.TotalCost);
        });

    [Fact]
    public void AnOverlappingSphereIsVisible()
        => Clean(() =>
        {
            var scene = new EnbSimpleSceneClass();
            var obj = At(-1);
            scene.AddRenderObject(obj);
            scene.CheckVisibility(new EnbCameraClass());
            Assert.True((obj.Bits & EnbRenderObjBits.Visible) != 0);
        });
}
