namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodCloneTests
{
    private static EnbHLodClass Source()
    {
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "HULL", "WING", "GUN" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP01", HTreeName = "", LodCount = 2,
            Levels =
            [
                new EnbHLodDefinitionLevel { MaxScreenSize = 0.25f, SubObjectCount = 1, SubObjectNames = ["HULL"], SubObjectPivots = [0] },
                new EnbHLodDefinitionLevel { MaxScreenSize = 1f, SubObjectCount = 2, SubObjectNames = ["WING", "GUN"], SubObjectPivots = [0, 0] },
            ],
        };
        return new EnbHLodClass(def, assets) { LodBias = 0.5f };
    }

    [Fact]
    public void ACloneHasItsOwnMembersInOrder()
    {
        var source = Source();
        var before = source.Levels.Select(l => l.SubObjects.Items().Select(s => s.RenderObj).ToList()).ToList();
        var clone = Assert.IsType<EnbHLodClass>(source.Clone());
        Assert.Equal(2, clone.LodCount);
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal(source.Levels[i].SubObjects.Items().Select(s => s.RenderObj.GetName()), clone.Levels[i].SubObjects.Items().Select(s => s.RenderObj.GetName()));
            Assert.Equal(source.Levels[i].SubObjects.Items().Select(s => s.Pivot), clone.Levels[i].SubObjects.Items().Select(s => s.Pivot));
            for (int j = 0; j < clone.Levels[i].SubObjects.Count; j++)
            {
                var member = clone.Levels[i].SubObjects[j].RenderObj;
                Assert.NotSame(source.Levels[i].SubObjects[j].RenderObj, member);
                Assert.IsType<RecordingHLodMember>(member);
                Assert.Same(clone, member.Container);
            }
            Assert.Equal(before[i], source.Levels[i].SubObjects.Items().Select(s => s.RenderObj));
        }
        Assert.All(source.Levels.SelectMany(l => l.SubObjects.Items()), s => Assert.Same(source, s.RenderObj.Container));
        Assert.Equal(0.5f, clone.LodBias);
        Assert.Equal("SHIP01", clone.GetName());
    }
}
