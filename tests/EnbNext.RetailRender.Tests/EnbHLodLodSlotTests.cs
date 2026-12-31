namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodLodSlotTests
{
    [Fact]
    public void BaseBodiesAreRetails()
    {
        var obj = new TestRenderObjClass();
        Assert.Equal(0, obj.GetNumPolys());
        var ri10_24 = new EnbRenderInfoClass(new EnbCameraClass());
        obj.Render(ref ri10_24);
        obj.IncrementLod();
        obj.DecrementLod();
        Assert.Equal(1.0e-6f, obj.GetCost());
        Assert.Equal(float.MaxValue, obj.GetValue());
        Assert.Equal(-1f, obj.GetPostIncrementValue());
        obj.SetLodLevel(1);
        Assert.Equal(0, obj.GetLodLevel());
        Assert.Equal(1, obj.GetLodCount());
        obj.SetLodBias(1f);
    }

    [Fact]
    public void TheHlodStoresTheBias()
    {
        var def = new EnbHLodDefinition { Name = "X", HTreeName = "", LodCount = 1, Levels = [new EnbHLodDefinitionLevel()] };
        var hlod = new EnbHLodClass(def, new EnbW3DAssetManager());
        hlod.SetLodBias(0.25f);
        Assert.Equal(0.25f, hlod.LodBias);
    }

    [Fact]
    public void TheRecordingMemberRecordsEachSlot()
    {
        var member = new RecordingHLodMember("M") { Cost = 2, Value = 3 };
        member.SetLodLevel(2); member.IncrementLod(); member.DecrementLod(); member.SetLodBias(0.5f);
        Assert.Equal(2, member.GetLodLevel());
        Assert.Equal(2f, member.GetCost());
        Assert.Equal(3f, member.GetValue());
        Assert.Equal(0.5f, member.Bias);
        Assert.Equal(["SetLodLevel 2", "IncrementLod", "DecrementLod", "SetLodBias", "GetLodLevel", "GetCost", "GetValue"], member.Calls);
    }
}
