using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

public sealed class EnbRslRenderObjModelTests
{
    private static List<int> Ids(EnbRslRenderObjClass obj)
    {
        var ids = new List<int>();
        foreach (var state in obj.States.States) ids.Add(state.Id);
        return ids;
    }

    [Fact]
    public void TheBaseAssetRslidBranchBuildsTheRslObjectAndShowsItsState()
    {
        var store = new EnbRenderStateListStore();
        var definition = new EnbRenderStateListClass(EnbRetailIniDocument.Parse(
            "[0\\STATE0]\nTYPE=message\nMESSAGE=3\n[0\\STATE1]\nTYPE=message\nMESSAGE=4\n"), "0", new EnbRenderStateFactory());
        store.Resize(1);
        store.Slots[0] = definition;
        var basset = EnbRetailIniDocument.Parse("[BASE-5]\nRSLID=0\nRSID=1\n[BASE-6]\nNULLOBJECT=1\n[BASE-7]\nRSLID=0\nLINKID=0\nRSID=2\n");
        var obj = Assert.IsType<EnbRslRenderObjClass>(EnbBaseAssetRenderObjectFactory.CreateBaseAssetRenderObjectFromConfig(basset, 5, store, 1f, [0f, 0f, 0f]));
        // 0045FFB0 clones every definition state into the object's list (0045C990) before the RSID is shown.
        Assert.Equal([0, 1], Ids(obj));
        Assert.True(obj.StateShown);
        var linked = Assert.IsType<EnbRslRenderObjClass>(EnbBaseAssetRenderObjectFactory.CreateBaseAssetRenderObjectFromConfig(basset, 7, store, 1f, [0f, 0f, 0f]));
        Assert.Equal([0, 1], Ids(linked));
        Assert.True(linked.StateShown);
        Assert.IsType<EnbNullRenderObjClass>(EnbBaseAssetRenderObjectFactory.CreateBaseAssetRenderObjectFromConfig(basset, 6, store, 1f, [0f, 0f, 0f]));
    }
}
