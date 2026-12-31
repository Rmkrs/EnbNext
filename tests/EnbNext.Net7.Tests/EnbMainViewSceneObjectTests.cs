using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>An options manager over a dictionary (0 / false for a missing name).</summary>
internal sealed class EnbTestMainViewOptions : IEnbMainViewOptions
{
    public readonly Dictionary<string, float> Floats = new();
    public readonly Dictionary<string, bool> Bools = new();
    public readonly List<string> Reads = [];
    public bool GetBoolean(string name) { Reads.Add(name); return Bools.TryGetValue(name, out var b) && b; }
    public float GetFloat(string name) { Reads.Add(name); return Floats.TryGetValue(name, out var f) ? f : 0f; }
}

/// <summary>The 00AEA258 object at MainView +0x134 and the options read 00514480.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewSceneObjectTests
{
    private static EnbRenderInfoClass Rinfo() => new(new EnbCameraClass());

    [Fact]
    public void TheConstructorTakesTheValueTwiceAndForcesVisible()
    {
        var obj = new EnbMainViewItemListRenderObj(0x1234);
        Assert.Equal(0x34, obj.Byte8C);
        Assert.Equal(0x1234, obj.Budget);
        Assert.Empty(obj.Items);
        Assert.True(obj.Bits.HasFlag(EnbRenderObjBits.ForceVisible));
        Assert.Equal(-1, obj.GetClassId());
        Assert.Null(obj.Clone());
    }

    [Fact]
    public void RenderWithNoItemsDoesNothing()
    {
        var ri42_60 = Rinfo();
        new EnbMainViewItemListRenderObj(10).Render(ref ri42_60);
    }

    [Fact]
    public void AnItemRenderNamesItsChunk()
    {
        var obj = new EnbMainViewItemListRenderObj(10);
        obj.Items.Add(new EnbMainViewRenderItem { Cost = 1 });
        // 00481B70 on an item 00481DB0 never filled reads +8's array through null, as retail would.
        var ri50_68 = Rinfo();
        Assert.Throws<IndexOutOfRangeException>(() => obj.Render(ref ri50_68));
    }

    [Fact]
    public void TheDestructorDestroysEachItemInOrder()
    {
        var obj = new EnbMainViewItemListRenderObj(10);
        var group = new EnbPointGroupClass();
        var item = new EnbMainViewRenderItem { Owned = group };
        var positions = item.Positions = EnbShareBuffer<System.Numerics.Vector3>.MakeZeroed(1);
        var frames = item.Frames = EnbShareBuffer<byte>.MakeZeroed(1);
        positions.AddRef();
        frames.AddRef();
        obj.Items.Add(item);
        obj.Items.Add(null);
        obj.ReleaseRef();
        Assert.Equal((1, 1), (positions.RefCount, frames.RefCount));
        positions.ReleaseRef();
        frames.ReleaseRef();
        Assert.True(group.Freed);
        Assert.Null(item.Owned);
        Assert.Empty(obj.Items);
    }

    [Fact]
    public void TheSceneSetAddsTheObjectToScene114AndReadsTheOptions()
    {
        var options = new EnbTestMainViewOptions();
        options.Floats["Graphics_Gamma"] = 50f;
        options.Floats["Graphics_Texture_Size"] = 0.5f;
        options.Bools["Doppler_Enabled"] = true;
        var view = new EnbMainView();
        view.InitializeRenderResources(EnbMainViewOptionsApplyTests.Dx8(), false, 20000, options);
        try
        {
            Assert.NotNull(view.ItemList134);
            Assert.Equal(20000, view.ItemList134!.Budget);
            Assert.Contains(view.ItemList134, view.Scene114!.RenderList.Items());
            Assert.Equal(2, view.ItemList134.RefCount);
            Assert.Equal(["Graphics_Default", "Graphics_Gamma", "Graphics_Land_Poly", "Graphics_Land_Detail", "Graphics_Space_Poly",
                "Graphics_Texture_Size", "Doppler_Enabled"], options.Reads);
            Assert.Equal(50f, view.GraphicsGamma);
            Assert.Equal(0f, view.GraphicsTextureSize);
            Assert.True(EnbSound3D.IsDopplerOn);
            Assert.True(view.GraphicsValuesChanged);
            Assert.True(view.GraphicsDefaultChanged);
        }
        finally { view.ReleaseRenderResources(); }
    }

    [Fact]
    public void OnlyChangesAboveOneAreTaken()
    {
        var view = new EnbMainView { GraphicsGamma = 10f, GraphicsLandPoly = 10f, GraphicsDefault = true };
        var options = new EnbTestMainViewOptions();
        options.Bools["Graphics_Default"] = true;
        options.Floats["Graphics_Gamma"] = 11f;
        options.Floats["Graphics_Land_Poly"] = 11.5f;
        options.Floats["Graphics_Land_Detail"] = float.NaN;
        view.ReadGraphicsOptions(options);
        Assert.False(view.GraphicsDefaultChanged);
        Assert.Equal(10f, view.GraphicsGamma);
        Assert.Equal(11.5f, view.GraphicsLandPoly);
        Assert.Equal(0f, view.GraphicsLandDetail);
        Assert.True(view.GraphicsValuesChanged);
        options.Bools["Graphics_Default"] = false;
        options.Floats["Graphics_Land_Poly"] = 11.5f;
        options.Floats["Graphics_Land_Detail"] = 0f;
        view.ReadGraphicsOptions(options);
        Assert.True(view.GraphicsDefaultChanged);
        Assert.False(view.GraphicsValuesChanged);
    }
}
