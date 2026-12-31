namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodConstructionTests
{
    private static (EnbHLodClass Hlod, List<RecordingHLodMember> Made) Build()
    {
        var made = new List<RecordingHLodMember>();
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "HULL", "WING", "GUN" })
            assets.AddPrototype(new TestPrototypeClass(name, () => { var m = new RecordingHLodMember(name); made.Add(m); return m; }));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP01", HTreeName = "", LodCount = 2,
            Levels =
            [
                new EnbHLodDefinitionLevel { MaxScreenSize = 0.25f, SubObjectCount = 1, SubObjectNames = ["HULL"], SubObjectPivots = [0] },
                new EnbHLodDefinitionLevel { MaxScreenSize = 1f, SubObjectCount = 2, SubObjectNames = ["WING", "GUN"], SubObjectPivots = [0, 0] },
            ],
        };
        return (new EnbHLodClass(def, assets), made);
    }

    [Fact]
    public void MembersFollowTheDefinition()
    {
        var (hlod, made) = Build();
        Assert.Equal(2, hlod.LodCount);
        Assert.Equal("SHIP01", hlod.GetName());
        Assert.Equal(0.25f, hlod.Levels[0].MaxScreenSize);
        Assert.Equal(1f, hlod.Levels[1].MaxScreenSize);
        Assert.Equal(["HULL"], hlod.Levels[0].SubObjects.Items().Select(s => s.RenderObj.GetName()));
        Assert.Equal(["WING", "GUN"], hlod.Levels[1].SubObjects.Items().Select(s => s.RenderObj.GetName()));
        Assert.All(hlod.Levels.SelectMany(l => l.SubObjects.Items()), s => Assert.Equal(0, s.Pivot));
        Assert.Equal(3, made.Count);
    }

    [Fact]
    public void EachMemberGetsTheContainerAndItsPivotTransform()
    {
        var (hlod, made) = Build();
        foreach (var member in made)
        {
            Assert.Same(hlod, member.Container);
            Assert.True(member.Transform.IsIdentityBits());
            Assert.Equal(["SetContainer", "SetTransform"], member.Calls.Take(2));
        }
    }

    [Fact]
    public void AMissingMemberIsSkipped()
    {
        var def = new EnbHLodDefinition
        {
            Name = "X", HTreeName = "", LodCount = 1,
            Levels = [new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = ["NONE"], SubObjectPivots = [0] }],
        };
        Assert.Empty(new EnbHLodClass(def, new EnbW3DAssetManager()).Levels[0].SubObjects.Items());
    }
}
