namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodAddSubObjectTests
{
    private static EnbHLodClass Hlod()
    {
        var def = new EnbHLodDefinition { Name = "SHIP", HTreeName = "", LodCount = 1, Levels = [new EnbHLodDefinitionLevel()] };
        var hlod = new EnbHLodClass(def, new EnbW3DAssetManager()) { TreeValid = true };
        hlod.SetLodBias(0.5f);
        return hlod;
    }

    [Fact]
    public void TheObjectJoinsTheAdditionalModels()
    {
        var hlod = Hlod();
        var member = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(member, 0);
        var last = hlod.AdditionalModels.SubObjects[^1];
        Assert.Same(member, last.RenderObj);
        Assert.Equal(0, last.Pivot);
        Assert.Equal(0.5f, member.Bias);
        Assert.Same(hlod, member.Container);
        Assert.True(member.IsNotHiddenAtAll());
        Assert.False(hlod.TreeValid);
        Assert.NotEqual((EnbRenderObjBits)0, hlod.Bits & EnbRenderObjBits.SubObjectTransformsDirty);
        Assert.Empty(hlod.Levels[0].SubObjects.Items());
    }

    [Fact]
    public void AnInvisiblePivotHidesTheObjectForAnimation()
    {
        var hlod = Hlod();
        hlod.HTree!.Pivots[0].Visible = 0;
        var member = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(member, 0);
        Assert.Equal((EnbRenderObjBits)0, member.Bits & EnbRenderObjBits.NotAnimationHidden);
    }

    [Fact]
    public void APivotPastTheTreeAddsNothing()
    {
        var hlod = Hlod();
        hlod.AddSubObjectToBone(new RecordingHLodMember("LIGHT"), hlod.HTree!.PivotCount);
        Assert.Empty(hlod.AdditionalModels.SubObjects.Items());
        Assert.True(hlod.TreeValid);
    }

    [Fact]
    public void AnHlodInASceneGivesTheObjectTheScene()
    {
        var hlod = Hlod();
        var scene = new RecordingSceneClass();
        hlod.SetSceneField(scene);
        var member = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(member, 0);
        Assert.Same(scene, member.Scene);
    }
}
