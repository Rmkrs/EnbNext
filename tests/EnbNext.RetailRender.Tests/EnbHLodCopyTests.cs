namespace EnbNext.RetailRender.Tests;

/// <summary>The tree and the levels of an HLOD: copies, parents and what is left out.</summary>
public sealed class EnbHLodCopyTests
{
    [Fact]
    public void TreeCopyRemapsTheParentByItsIndex()
    {
        var tree = new EnbHTreeClass();
        // A sits at array position 1 but carries Index 0: retail remaps through the index (new array + Index*0xB0).
        var a = new EnbTestPivot { Name = "A", Index = 0 };
        var b = new EnbTestPivot { Name = "B", Index = 2, Parent = a };
        var root = EnbTestPivot.Of(tree, 0);
        tree.SetPivots([root, a, b]);
        var copy = EnbHTreeClass.CopyFrom(tree);
        Assert.Equal((1, 0), (tree.ParentOf(2), copy.ParentOf(2)));
        Assert.IsType<byte>(copy.Pivots[0].ControlWorldTranslation);
    }

    [Fact]
    public void AdditionalModelsAreALevelRecord()
    {
        var kept = new EnbVertexMaterialClass();
        var def = new EnbHLodDefinition { Name = "X", HTreeName = "", LodCount = 1, Levels = [new EnbHLodDefinitionLevel()], Object20 = kept };
        var hlod = new EnbHLodClass(def, new EnbW3DAssetManager());
        Assert.IsType<EnbHLodLevel>(hlod.AdditionalModels);
        Assert.Equal(float.MaxValue, hlod.AdditionalModels.MaxScreenSize);
        Assert.Empty(hlod.AdditionalModels.SubObjects.Items());
        Assert.Null(hlod.SnapPoints);
        Assert.Same(kept, hlod.DefinitionObject128);
        Assert.Equal(2, kept.RefCount);
    }

    [Fact]
    public void CopyKeepsF0AndLevelScreenSizes()
    {
        var assets = new EnbW3DAssetManager();
        assets.AddPrototype(new TestPrototypeClass("HULL", () => new RecordingHLodMember("HULL")));
        var def = new EnbHLodDefinition
        {
            Name = "X", HTreeName = "", LodCount = 2,
            Levels =
            [
                new EnbHLodDefinitionLevel { MaxScreenSize = 0.25f, SubObjectCount = 1, SubObjectNames = ["HULL"], SubObjectPivots = [0] },
                new EnbHLodDefinitionLevel { MaxScreenSize = 1f, SubObjectCount = 1, SubObjectNames = ["HULL"], SubObjectPivots = [0] },
            ],
        };
        var source = new EnbHLodClass(def, assets) { BoundingBoxIndex = 3 };
        float computed = source.Levels[0].Cost;
        source.Levels[0].Cost = 5;
        var clone = Assert.IsType<EnbHLodClass>(source.Clone());
        // +0xF0 is copied (3), then the 0098CA20 tail runs 0098F1D0, which drops an index outside the last level.
        Assert.Equal(-1, clone.BoundingBoxIndex);
        Assert.Equal(0.25f, clone.Levels[0].MaxScreenSize);
        Assert.Equal(1f, clone.Levels[1].MaxScreenSize);
        // The cost is not copied: the 0098CA20 tail recomputes it from the members (0098EA70).
        Assert.Equal(computed, clone.Levels[0].Cost);
    }

    [Fact]
    public void IsInSceneIsTheSceneField()
    {
        var obj = new TestRenderObjClass();
        Assert.False(obj.IsInScene());
        obj.SetSceneField(new RecordingSceneClass());
        Assert.True(obj.IsInScene());
    }
}
