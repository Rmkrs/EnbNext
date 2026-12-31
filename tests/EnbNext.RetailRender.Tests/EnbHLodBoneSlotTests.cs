namespace EnbNext.RetailRender.Tests;

/// <summary>The HLOD bone sub-object slots (decompiled fresh): vt+0x74 0098E290, vt+0x78 0098E300, vt+0x7C
/// 0098E3F0, vt+0x84 0098E4B0 and vt+0x6C 0098E0F0.</summary>
public sealed class EnbHLodBoneSlotTests
{
    private static EnbHLodClass Hlod(int lods = 1)
    {
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "HULL", "WING", "GUN" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var levels = new EnbHLodDefinitionLevel[lods];
        for (int i = 0; i < lods; i++)
            levels[i] = new EnbHLodDefinitionLevel { SubObjectCount = 3, SubObjectNames = ["HULL", "WING", "GUN"], SubObjectPivots = [0, 0, 0] };
        var def = new EnbHLodDefinition { Name = "SHIP", HTreeName = "", LodCount = lods, Levels = levels };
        return new EnbHLodClass(def, assets);
    }

    [Fact]
    public void CountOnABoneCoversEveryLevelAndTheAdditionalModels()
    {
        var hlod = Hlod(2);
        Assert.Equal(6, hlod.GetNumSubObjectsOnBone(0));
        hlod.AddSubObjectToBone(new RecordingHLodMember("LIGHT"), 0);
        Assert.Equal(7, hlod.GetNumSubObjectsOnBone(0));
        Assert.Equal(0, hlod.GetNumSubObjectsOnBone(1));
    }

    [Fact]
    public void GetOnABoneWalksTheSameOrderAndAddsAReference()
    {
        var hlod = Hlod(2);
        var light = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(light, 0);
        var third = hlod.Levels[0].SubObjects[2].RenderObj;
        int before = third.RefCount;
        Assert.Same(third, hlod.GetSubObjectOnBone(2, 0));
        Assert.Equal(before + 1, third.RefCount);
        Assert.Same(hlod.Levels[1].SubObjects[0].RenderObj, hlod.GetSubObjectOnBone(3, 0));
        Assert.Same(light, hlod.GetSubObjectOnBone(6, 0));
        Assert.Null(hlod.GetSubObjectOnBone(7, 0));
        Assert.Null(hlod.GetSubObjectOnBone(0, 1));
    }

    [Fact]
    public void TheBoneIndexIsTheFirstEntrysPivotOrZero()
    {
        var hlod = Hlod();
        var light = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(light, 0);
        Assert.Equal(0, hlod.GetSubObjectBoneIndex(light));
        Assert.Equal(0, hlod.GetSubObjectBoneIndex(new RecordingHLodMember("NONE")));
    }

    [Fact]
    public void AddTakesAReferenceAndRemoveReleasesIt()
    {
        var hlod = Hlod();
        var light = new RecordingHLodMember("LIGHT");
        hlod.AddSubObjectToBone(light, 0);
        Assert.Equal(2, light.RefCount);
        light.ReleaseRef();
        Assert.Equal(1, hlod.RemoveSubObject(light));
        Assert.Equal(0, light.RefCount);
        Assert.True(light.Freed);
    }

    [Fact]
    public void AddAndRemoveRefreshTheBoundsAndTheTreeFlag()
    {
        var hlod = Hlod();
        hlod.TreeValid = true;
        var light = new RecordingHLodMember("LIGHT");
        Assert.True(hlod.AddSubObjectToBone(light, 0));
        Assert.False(hlod.TreeValid);
        Assert.Equal(1, hlod.RemoveSubObject(light));
        Assert.Equal(0, hlod.RemoveSubObject(null!));
    }

    [Fact]
    public void RemovingAMemberOfAnotherLevelLeavesItsSceneField()
    {
        var hlod = Hlod(2);
        var scene = new RecordingSceneClass();
        hlod.SetSceneField(scene);
        int other = hlod.CurrentLod == 0 ? 1 : 0;
        var member = hlod.Levels[other].SubObjects[0].RenderObj;
        member.AddRef();
        member.SetSceneField(scene);
        Assert.Equal(1, hlod.RemoveSubObject(member));
        Assert.Same(scene, member.Scene);
        Assert.Null(member.Container);

        var current = hlod.Levels[hlod.CurrentLod].SubObjects[0].RenderObj;
        current.AddRef();
        Assert.Equal(1, hlod.RemoveSubObject(current));
        Assert.Null(current.Scene);
    }
}
