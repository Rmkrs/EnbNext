using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The MainView user-interface view's +0x9C as 006DA4D0 makes it (the 0x74 layered list 006DA930, <see
/// cref="EnbClientUiList"/>), installed by 00919070 and walked by 006DB330 / 006DC8F0 from UpdateSceneCameraBinding
/// 00414C4A. Shares the WW3D globals, so it is in the shared-globals collection.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewUiViewTests : IDisposable
{
    private readonly EnbStaticSortList _defaultList = new();

    public EnbMainViewUiViewTests()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
        EnbWW3D.DefaultStaticSortList = _defaultList;
        EnbWW3D.StaticSortList = _defaultList;
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        dx8.ResolutionWidth = 640;
        dx8.ResolutionHeight = 480;
    }

    public void Dispose()
    {
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.DefaultStaticSortList = null;
        EnbWW3D.SortingRenderer = null;
        EnbWW3D.CurrentCamera = null;
    }

    [Fact]
    public void TheViewsListIsTheLayeredSortList()
    {
        var list = new EnbClientUiList();
        Assert.Same(list.List, list.SortList);
        Assert.Equal([list.List.BottomLayer, list.List.BaseLayer], list.List.Layers.AsSpan().ToArray());
        var view = new EnbClientUiView(list);
        Assert.Same(list, view.List9C);
    }

    [Fact]
    public void TheBindingRendersEachLayersWindowAndPutsTheDefaultListBack()
    {
        var list = new EnbClientUiList();
        var view = new EnbClientUiView(list);
        var ui = new object();
        list.List.PushInterface(ui);
        var sub = list.List.UiMap.Find(ui)!.Value!;
        sub.LowestLevel = 3;
        sub.HighestLevel = 9;
        var bottom = list.List.BottomLayer!;
        EnbMainView.UpdateSceneCameraBinding(view, new EnbCameraClass());
        Assert.Equal((3u, 9u), (sub.MinLevel, sub.MaxLevel));
        Assert.Equal((0x20u, 0u), (sub.LowestLevel, sub.HighestLevel));
        // An empty range (+0x344 0x20 above +0x348 0) draws no window and keeps both.
        Assert.Equal((1u, 0x20u, 0x20u, 0u), (bottom.MinLevel, bottom.MaxLevel, bottom.LowestLevel, bottom.HighestLevel));
        Assert.Same(_defaultList, EnbWW3D.StaticSortList);
        Assert.True(view.Byte98);
        Assert.False(view.Byte99);
        Assert.Equal(1, view.RefCount);
    }

    [Fact]
    public void APipSceneOfTheCurrentUiRendersBetweenItsWindows()
    {
        var list = new EnbClientUiList();
        var view = new EnbClientUiView(list);
        var ui = new object();
        list.List.PushInterface(ui);
        list.List.SetCurrentInterface(ui);
        var sub = list.List.UiMap.Find(ui)!.Value!;
        sub.LowestLevel = 1;
        sub.HighestLevel = 12;
        var pipScene = new EnbSimpleSceneClass();
        Assert.True(list.List.AddPipScene(pipScene, new EnbCameraClass(), 1000f, 6));
        EnbMainView.UpdateSceneCameraBinding(view, new EnbCameraClass());
        // The window under the scene's level: +0x344 1 up to 5.
        Assert.Equal((1u, 5u), (sub.MinLevel, sub.MaxLevel));
        Assert.Same(_defaultList, EnbWW3D.StaticSortList);
        Assert.True(list.List.RemovePipScene(pipScene));
        Assert.Equal(0f, list.List.PipPolyBudget);
    }
}
