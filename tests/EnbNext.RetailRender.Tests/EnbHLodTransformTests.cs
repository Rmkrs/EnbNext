namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodTransformTests
{
    private static EnbHLodClass Hlod(out RecordingHLodMember extra)
    {
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "HULL", "WING" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = 2,
            Levels =
            [
                new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = ["HULL"], SubObjectPivots = [0] },
                new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = ["WING"], SubObjectPivots = [0] },
            ],
        };
        var hlod = new EnbHLodClass(def, assets);
        // A second pivot for the wing (the named-tree lookup is not traced, so the test widens the default tree).
        var root = EnbTestPivot.Of(hlod.HTree, 0);
        hlod.HTree!.SetPivots([root, new EnbTestPivot { Name = "MOUNT", Index = 1, Parent = root, BaseTransform = new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M24 = 4 } }]);
        hlod.Levels[1].SubObjects[0] = hlod.Levels[1].SubObjects[0] with { Pivot = 1 };
        extra = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(extra, 1);
        return hlod;
    }

    [Fact]
    public void SetTransformMarksTheSubObjectsDirty()
    {
        var hlod = Hlod(out _);
        hlod.Bits &= ~EnbRenderObjBits.SubObjectTransformsDirty;
        hlod.TreeValid = true;
        hlod.SetTransform(EnbMatrix3D.Identity);
        Assert.NotEqual((EnbRenderObjBits)0, hlod.Bits & EnbRenderObjBits.SubObjectTransformsDirty);
        Assert.False(hlod.TreeValid);
    }

    [Fact]
    public void UpdateGivesEveryMemberItsPivot()
    {
        var hlod = Hlod(out var extra);
        // The hierarchy update (009C5DD0, mode 1) puts the HLOD's transform on pivot 0 and chains the mount's base, all
        // visible.
        hlod.HTree!.Pivots[1].Visible = 0;
        hlod.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = 3 });
        hlod.UpdateSubObjectTransforms();
        var hull = hlod.Levels[0].SubObjects[0].RenderObj;
        var wing = hlod.Levels[1].SubObjects[0].RenderObj;
        Assert.Equal(3f, hull.Transform.M14);
        Assert.True(hull.IsNotHiddenAtAll());
        Assert.Equal((3f, 4f), (wing.Transform.M14, wing.Transform.M24));
        Assert.True(wing.IsNotHiddenAtAll());
        Assert.True(hlod.TreeValid);
        Assert.Equal(4f, extra.Transform.M24);
        Assert.Contains("UpdateSubObjectTransforms", extra.Calls);
        Assert.Equal((EnbRenderObjBits)0, hlod.Bits & EnbRenderObjBits.SubObjectTransformsDirty);
    }

    [Fact]
    public void AMemberOfAPivotTheTreeHasNotIsSeenAtTheOrigin()
    {
        var hlod = Hlod(out _);
        hlod.Levels[1].SubObjects[0] = hlod.Levels[1].SubObjects[0] with { Pivot = 7 };
        hlod.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = 3 });
        hlod.UpdateSubObjectTransforms();
        var wing = hlod.Levels[1].SubObjects[0].RenderObj;
        Assert.True(wing.IsNotHiddenAtAll() && wing.Transform.IsIdentityBits());
    }

    [Fact]
    public void AMembersValidateTransformPullsTheUpdate()
    {
        var hlod = Hlod(out _);
        hlod.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M34 = 9 });
        var hull = (RecordingHLodMember)hlod.Levels[0].SubObjects[0].RenderObj;
        hull.Calls.Clear();
        hull.ValidateTransform();
        Assert.Equal(9f, hull.Transform.M34);
        Assert.Equal(1, hull.Calls.Count(c => c == "UpdateSubObjectTransforms"));
        Assert.Equal((EnbRenderObjBits)0, hlod.Bits & EnbRenderObjBits.SubObjectTransformsDirty);
    }
}
