namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodRenderTests
{
    private static (EnbHLodClass Hlod, List<string> Log, RecordingHLodMember Extra) Hlod()
    {
        var log = new List<string>();
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "LOW", "HIGH1", "HIGH2" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name) { Log = log, Polys = 10 }));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = 2,
            Levels =
            [
                new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = ["LOW"], SubObjectPivots = [0] },
                new EnbHLodDefinitionLevel { SubObjectCount = 2, SubObjectNames = ["HIGH1", "HIGH2"], SubObjectPivots = [0, 0] },
            ],
        };
        var hlod = new EnbHLodClass(def, assets);
        var extra = new RecordingHLodMember("EXTRA") { Log = log, Polys = 3 };
        hlod.AddSubObjectToBone(extra, 0);
        hlod.SetLodLevel(1);
        log.Clear();
        return (hlod, log, extra);
    }

    private static EnbRenderInfoClass Info() => new(new EnbCameraClass());

    [Fact]
    public void TheCurrentLevelThenTheAdditionalModels()
    {
        var (hlod, log, _) = Hlod();
        hlod.UpdateSubObjectTransforms();
        hlod.TreeValid = true;
        log.Clear();
        var ri37_25 = Info();
        hlod.Render(ref ri37_25);
        Assert.Equal(["Render HIGH1", "Render HIGH2", "Render EXTRA"], log);
    }

    [Fact]
    public void AHiddenHlodRendersNothing()
    {
        var (hlod, log, _) = Hlod();
        hlod.SetHidden(true);
        var ri46_25 = Info();
        hlod.Render(ref ri46_25);
        Assert.Empty(log);
    }

    [Fact]
    public void ADirtyHlodUpdatesBeforeTheFirstRender()
    {
        var (hlod, log, _) = Hlod();
        var ri54_25 = Info();
        hlod.Render(ref ri54_25);
        int firstRender = log.IndexOf("Render HIGH1");
        Assert.True(log.IndexOf("SetTransform HIGH1") is >= 0 and var t && t < firstRender);
        Assert.Equal((EnbRenderObjBits)0, hlod.Bits & EnbRenderObjBits.SubObjectTransformsDirty);
    }

    [Fact]
    public void Bit10000SyncsTheAdditionalModelsLevel()
    {
        var (hlod, log, extra) = Hlod();
        hlod.Bits |= EnbRenderObjBits.SyncAdditionalLod;
        var ri65_25 = Info();
        hlod.Render(ref ri65_25);
        Assert.Equal(log.IndexOf("Render EXTRA") - 1, log.IndexOf("SetLodLevel EXTRA 1"));
        log.Clear();
        hlod.Bits &= ~EnbRenderObjBits.SyncAdditionalLod;
        var ri69_25 = Info();
        hlod.Render(ref ri69_25);
        Assert.DoesNotContain(log, entry => entry.StartsWith("SetLodLevel", StringComparison.Ordinal));
    }

    [Fact]
    public void PolysCountOnlyTheVisible()
    {
        var (hlod, _, extra) = Hlod();
        Assert.Equal(23, hlod.GetNumPolys());
        hlod.Levels[1].SubObjects[0].RenderObj.SetHidden(true);
        Assert.Equal(13, hlod.GetNumPolys());
    }
}
