using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbHLodPrepareLodTests
{
    private static EnbHLodClass Hlod(int levels = 3)
    {
        var assets = new EnbW3DAssetManager();
        var names = Enumerable.Range(0, levels).Select(i => $"L{i}").ToArray();
        foreach (var name in names) assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = levels,
            Levels = [.. names.Select(n => new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = [n], SubObjectPivots = [0] })],
        };
        var hlod = new EnbHLodClass(def, assets);
        hlod.Bits |= EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden;
        hlod.Sphere = new EnbSphereClass { Center = new Vector3(10, 0, 0), Radius = 1 };
        hlod.Bits |= EnbRenderObjBits.BoundsValid;
        float[] cost = [100, 50, 10], perSize = [10, 5, 1], value = [1, 2, 4];
        for (int i = 0; i < levels; i++)
        {
            hlod.Levels[i].Cost = cost[i];
            hlod.Levels[i].CostPerSize = perSize[i];
            hlod.Levels[i].Value = value[i];
        }
        return hlod;
    }

    private static void WithCleanOptimizer(Action body)
    {
        EnbPredictiveLodOptimizer.Clear();
        try { body(); }
        finally { EnbPredictiveLodOptimizer.Clear(); }
    }

    [Fact]
    public void AHiddenHlodDoesNothing()
        => WithCleanOptimizer(() =>
        {
            var hlod = Hlod();
            hlod.Bits &= ~EnbRenderObjBits.NotHidden;
            var costs = hlod.CostArray.ToArray();
            hlod.PrepareLod(new EnbCameraClass());
            Assert.Empty(EnbPredictiveLodOptimizer.Listed.ToArray());
            Assert.Equal(0f, EnbPredictiveLodOptimizer.TotalCost);
            Assert.Equal(costs, hlod.CostArray);
        });

    [Fact]
    public void OneLevelAddsItsCostAndIsNotListed()
        => WithCleanOptimizer(() =>
        {
            var hlod = Hlod(1);
            hlod.CostArray[0] = 42f;
            hlod.PrepareLod(new EnbCameraClass());
            Assert.Empty(EnbPredictiveLodOptimizer.Listed.ToArray());
            Assert.Equal(42f, EnbPredictiveLodOptimizer.TotalCost);
        });

    [Fact]
    public void ThreeLevelsFillTheArraysRaiseToTheMinimumAndList()
        => WithCleanOptimizer(() =>
        {
            var hlod = Hlod();
            var camera = new EnbCameraClass();
            float f = hlod.GetScreenSize(camera);
            hlod.Levels[0].MaxScreenSize = f / 2;
            hlod.Levels[1].MaxScreenSize = f * 2;
            hlod.PrepareLod(camera);
            Assert.Equal(1, hlod.CurrentLod);
            Assert.Equal([f * 10 + 100, f * 5 + 50, f * 1 + 10], hlod.CostArray);
            Assert.Equal(float.MaxValue, hlod.ValueArray[1]);
            Assert.Equal(-1f, hlod.ValueArray[3]);
            Assert.Equal([hlod], EnbPredictiveLodOptimizer.Listed.ToArray());
            Assert.Equal(hlod.CostArray[1], EnbPredictiveLodOptimizer.TotalCost);
        });

    [Fact]
    public void ACurrentLevelAboveTheMinimumStays()
        => WithCleanOptimizer(() =>
        {
            var hlod = Hlod();
            hlod.SetLodLevel(2);
            hlod.PrepareLod(new EnbCameraClass());
            Assert.Equal(2, hlod.CurrentLod);
        });

    [Fact]
    public void OnlyVisibleAdditionalModelsPrepare()
        => WithCleanOptimizer(() =>
        {
            var hlod = Hlod(1);
            var visible = new RecordingHLodMember("V") { Cost = 3 };
            visible.Bits |= EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden;
            var hidden = new RecordingHLodMember("H") { Cost = 5 };
            hidden.Bits &= ~EnbRenderObjBits.NotHidden;
            hlod.AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = visible, Pivot = 0 });
            hlod.AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = hidden, Pivot = 0 });
            hlod.PrepareLod(new EnbCameraClass());
            Assert.Equal(hlod.GetCost() + 3f, EnbPredictiveLodOptimizer.TotalCost);
            Assert.DoesNotContain("GetCost", hidden.Calls);
        });
}
