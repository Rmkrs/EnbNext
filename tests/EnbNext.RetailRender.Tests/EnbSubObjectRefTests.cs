namespace EnbNext.RetailRender.Tests;

/// <summary>Get_Sub_Object (vt+0x64) adds a reference (the HLOD's 0098E050, the collection's 00990D50), so each walled caller
/// releases it where retail does: 0075F750 (asm 0075F806..0075F849), 0047C580 (0047C5FF..0047C648), 0045E550
/// (0045E584..0045E5BC) and Get_Sub_Object_By_Name 00941E90. Each test runs the caller over a CollectionClass, whose
/// Get_Sub_Object adds the reference as retail's does.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSubObjectRefTests
{
    private static (EnbCollectionClass Collection, Dictionary<string, RecordingHLodMember> Made) Collection(params (string Name, int ClassId)[] members)
    {
        var assets = new EnbW3DAssetManager();
        var made = new Dictionary<string, RecordingHLodMember>();
        foreach (var (name, classId) in members)
            assets.AddPrototype(new TestPrototypeClass(name, () => made[name] = new RecordingHLodMember(name, classId)));
        var def = new EnbCollectionDefinition { Name = "SET" };
        foreach (var (name, _) in members) def.ObjectNames.Add(name);
        return (new EnbCollectionClass(def, assets), made);
    }

    [Fact]
    public void SetEmitterColorsReleasesEachSubObject()
    {
        var (c, made) = Collection(("a", 5), ("b", 5));
        EnbGameScene.SetEmitterColors(c, new System.Numerics.Vector3(1f, 0.5f, 0.25f));
        Assert.All(made.Values, m => Assert.Equal(1, m.RefCount));
    }

    [Fact]
    public void FindPartReleasesTheSearchedSubObjectsAndKeepsTheResultsOwnReference()
    {
        var (c, made) = Collection(("rock.x", 0), ("rock.d", 0), ("rock.s", 0));
        var found = EnbLandDecorations.FindPart(c, true);
        Assert.Same(made["rock.d"], found);
        // The result: its 1 + 0047C580's own add; vt+0x64's add released.
        Assert.Equal(2, made["rock.d"].RefCount);
        Assert.Equal(1, made["rock.x"].RefCount);
        // The search stops at the result: the third is not asked.
        Assert.Equal(1, made["rock.s"].RefCount);
    }

    [Fact]
    public void MarkModelsReleasesEachSubObject()
    {
        var (c, made) = Collection(("a", 5), ("b", 5));
        EnbRenderStateObject.MarkModels(c);
        Assert.All(made.Values, m => Assert.Equal(1, m.RefCount));
    }

    [Fact]
    public void GetSubObjectByNameKeepsTheMatchsReferenceOnly()
    {
        var (c, made) = Collection(("ship.hull", 5), ("ship.gun", 5));
        var gun = c.GetSubObjectByName("GUN");
        Assert.Same(made["ship.gun"], gun);
        Assert.Equal(2, made["ship.gun"].RefCount);
        Assert.Equal(1, made["ship.hull"].RefCount);
        gun!.ReleaseRef();

        var hull = c.GetSubObjectByName("ship.hull");
        Assert.Same(made["ship.hull"], hull);
        Assert.Equal(2, made["ship.hull"].RefCount);
        Assert.Equal(1, made["ship.gun"].RefCount);
        hull!.ReleaseRef();

        Assert.Null(c.GetSubObjectByName("none"));
        Assert.All(made.Values, m => Assert.Equal(1, m.RefCount));
    }
}
