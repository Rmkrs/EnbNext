namespace EnbNext.RetailRender.Tests;

/// <summary>The writers of the 0x74 UI layered sort list: push 006DB380, pop 006DB6D0, raise 006DB950, the current UI 006DBC00
/// / 006DBD70 / 006DBDE0, the render-object map writer 006DBE50 / 006DBF40 (operator[] 006DCF90), the picture-in-picture add
/// 006DC0A0 / remove 006DC380 and the map erase 006DEF00 / 006DED40.</summary>
[Collection("RetailRenderStatics")] // shares the report global with EnbRetailFaithfulSceneTests
public sealed class EnbUiLayeredSortWriteTests
{
    private static List<(uint Text, int Line)> CaptureReports()
    {
        var reports = new List<(uint, int)>();
        EnbRetailReport.DiagnosticManager = (channel, tag, file, line, format, text) => reports.Add((text, line));
        return reports;
    }

    private static EnbUiSortSubList SubOf(EnbUiLayeredSortList list, object ui) => list.UiMap.Find(ui)!.Value!;

    private static int[] Indexes(EnbUiLayeredSortList list) => list.Layers.AsSpan().ToArray().Select(s => s!.Index).ToArray();

    [Fact]
    public void APushedUiGoesUnderTheBaseLayer()
    {
        var list = new EnbUiLayeredSortList();
        var a = new object();
        var b = new object();
        list.PushInterface(a);
        list.PushInterface(b);
        var subA = SubOf(list, a);
        var subB = SubOf(list, b);
        Assert.Equal([list.BottomLayer, subA, subB, list.BaseLayer], list.Layers.AsSpan().ToArray());
        Assert.Equal([0, 1, 2, 3], Indexes(list));
        Assert.Equal((2, 2, 2), (subA.RefCount, subB.RefCount, list.BaseLayer!.RefCount));
        Assert.Same(a, subA.Interface);
        Assert.Equal(2, list.UiMap.Count);
    }

    [Fact]
    public void AnUnknownOrNullPushIsReportedAndATwiceErasesTheBaseLayer()
    {
        var reports = CaptureReports();
        try
        {
            var list = new EnbUiLayeredSortList();
            var a = new object();
            list.PushInterface(null);
            list.PushInterface(a);
            list.PushInterface(a);
            // 006DB380 erases the last entry before the find, so the second push leaves the base layer out.
            Assert.Equal([list.BottomLayer, SubOf(list, a)], list.Layers.AsSpan().ToArray());
            Assert.Equal(1, list.BaseLayer!.RefCount);
            Assert.Equal([(0x00B8CE08u, 0x11D), (0x00B92A24u, 0x124)], reports);
        }
        finally { EnbRetailReport.DiagnosticManager = null; }
    }

    [Fact]
    public void APopClosesTheGapAndFreesTheSubList()
    {
        var list = new EnbUiLayeredSortList();
        var a = new object();
        var b = new object();
        list.PushInterface(a);
        list.PushInterface(b);
        var subA = SubOf(list, a);
        var root = new TestRenderObjClass();
        list.SetCurrentInterface(a);
        list.RegisterRoot(root);
        list.Add(root, 4);
        Assert.Same(subA, list.LastSubList);
        list.UnregisterRoot(root);
        list.SetCurrentInterface(null);
        list.PopInterface(a);
        Assert.Null(list.LastSubList);
        Assert.Null(list.LastRoot);
        Assert.True(subA.Freed);
        Assert.Equal([list.BottomLayer, SubOf(list, b), list.BaseLayer], list.Layers.AsSpan().ToArray());
        Assert.Equal([0, 1, 2], Indexes(list));
        Assert.Equal(1, list.UiMap.Count);
    }

    [Fact]
    public void APopOfAnUnknownUiIsReported()
    {
        var reports = CaptureReports();
        try
        {
            var list = new EnbUiLayeredSortList();
            list.PopInterface(null);
            list.PopInterface(new object());
            list.RaiseInterface(null);
            list.RaiseInterface(new object());
            Assert.Equal([(0x00B8CE08u, 0x140), (0x00B92AA0u, 0x14A), (0x00B8CE08u, 0x17B), (0x00B92AA0u, 0x17F)], reports);
            Assert.Equal(2, list.Layers.Count);
        }
        finally { EnbRetailReport.DiagnosticManager = null; }
    }

    [Fact]
    public void ARaisedUiMovesToJustUnderTheBaseLayer()
    {
        var list = new EnbUiLayeredSortList();
        var a = new object();
        var b = new object();
        var c = new object();
        list.PushInterface(a);
        list.PushInterface(b);
        list.PushInterface(c);
        var subA = SubOf(list, a);
        list.RaiseInterface(a);
        Assert.Equal([list.BottomLayer, SubOf(list, b), SubOf(list, c), subA, list.BaseLayer], list.Layers.AsSpan().ToArray());
        Assert.Equal([0, 1, 2, 3, 4], Indexes(list));
        Assert.Equal((2, 2), (subA.RefCount, list.BaseLayer!.RefCount));
        list.RaiseInterface(a);
        Assert.Equal([0, 1, 2, 3, 4], Indexes(list));
        Assert.Equal(2, subA.RefCount);
    }

    [Fact]
    public void TheCurrentUiSettersReturnThePreviousUi()
    {
        var reports = CaptureReports();
        try
        {
            var list = new EnbUiLayeredSortList();
            var a = new object();
            list.PushInterface(a);
            var subA = SubOf(list, a);
            Assert.Null(list.SetCurrentInterface(a));
            Assert.Same(subA, list.Current);
            Assert.Equal(3, subA.RefCount);
            Assert.Same(a, list.SetCurrentInterface(a));
            Assert.Same(a, list.SetCurrentInterface(new object()));
            Assert.Null(list.Current);
            Assert.Equal(2, subA.RefCount);
            Assert.Null(list.SetCurrentToBottomLayer());
            Assert.Same(list.BottomLayer, list.Current);
            Assert.Null(list.SetCurrentToBaseLayer());
            Assert.Same(list.BaseLayer, list.Current);
            Assert.Equal((2, 3), (list.BottomLayer!.RefCount, list.BaseLayer!.RefCount));
            Assert.Equal([(0x00B92AA0u, 0x1B7)], reports);
        }
        finally { EnbRetailReport.DiagnosticManager = null; }
    }

    [Fact]
    public void AnObjectThatComesAndGoesMakesNothing()
    {
        EnbUiLayeredSortList one = new(), other = new();
        EnbRenderObjClass a = new EnbInterfaceElementRenderObj(2, 4), b = new EnbInterfaceElementRenderObj(2, 4);
        one.SetCurrentToBaseLayer();
        other.SetCurrentToBaseLayer();
        void Round()
        {
            for (int i = 0; i < 100; i++)
            {
                one.RegisterRoot(a);
                one.RegisterRoot(a);
                one.RegisterRoot(b);
                one.UnregisterRoot(a);
                one.UnregisterRoot(b);
            }
        }
        Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Round();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());

        // In two lists at once each has its own.
        one.RegisterRoot(a);
        other.RegisterRoot(a);
        Assert.Same(one.BaseLayer, one.RenderObjMap.Find(a)!.Value);
        Assert.Same(other.BaseLayer, other.RenderObjMap.Find(a)!.Value);
        one.UnregisterRoot(a);
        Assert.Equal((0, 1), (one.RenderObjMap.Count, other.RenderObjMap.Count));
        one.RegisterRoot(a);
        other.UnregisterRoot(a);
        Assert.Equal((1, 0), (one.RenderObjMap.Count, other.RenderObjMap.Count));
        Assert.Same(one.BaseLayer, one.RenderObjMap.Find(a)!.Value);
        one.UnregisterRoot(a);
        Assert.Null(one.RenderObjMap.Find(a));
    }

    [Fact]
    public void ARootIsRegisteredForTheCurrentUiOrTheBaseLayer()
    {
        var reports = CaptureReports();
        try
        {
            var list = new EnbUiLayeredSortList();
            var root = new TestRenderObjClass();
            var child = new TestRenderObjClass();
            child.SetContainer(root);
            list.RegisterRoot(root);
            Assert.Same(list.BaseLayer, list.RenderObjMap.Find(root)!.Value);
            Assert.Equal(3, list.BaseLayer!.RefCount);
            var a = new object();
            list.PushInterface(a);
            list.SetCurrentInterface(a);
            list.RegisterRoot(root);
            Assert.Same(SubOf(list, a), list.RenderObjMap.Find(root)!.Value);
            Assert.Equal(2, list.BaseLayer.RefCount);
            list.RegisterRoot(null);
            list.RegisterRoot(child);
            list.UnregisterRoot(null);
            list.UnregisterRoot(child);
            list.UnregisterRoot(root);
            list.UnregisterRoot(root);
            Assert.Equal(0, list.RenderObjMap.Count);
            Assert.Equal(3, SubOf(list, a).RefCount);
            Assert.Equal([(0x00B92AE0u, 0x1F7), (0x00B7200Cu, 0x1F8), (0x00B92AC4u, 0x1F9), (0x00B7200Cu, 0x20C),
                (0x00B92AC4u, 0x20D), (0x00B92AF4u, 0x210)], reports);
        }
        finally { EnbRetailReport.DiagnosticManager = null; }
    }

    [Fact]
    public void APipSceneIsAddedToTheCurrentUiAndRemovedAgain()
    {
        var reports = CaptureReports();
        try
        {
            var list = new EnbUiLayeredSortList();
            var scene = new EnbSimpleSceneClass();
            var camera = new EnbCameraClass();
            Assert.False(list.AddPipScene(scene, camera, 500f, 3));
            var a = new object();
            list.PushInterface(a);
            list.SetCurrentInterface(a);
            var subA = SubOf(list, a);
            Assert.True(list.AddPipScene(scene, camera, 500f, 3));
            var entry = list.PipScenes.Find(scene)!.Value!;
            Assert.Equal([entry], subA.PipScenes.AsSpan().ToArray());
            Assert.Equal((4, 2, 2), (subA.RefCount, scene.RefCount, camera.RefCount));
            Assert.Equal(500f, list.PipPolyBudget);
            Assert.True(list.RemovePipScene(scene));
            Assert.False(list.RemovePipScene(scene));
            Assert.Equal(0f, list.PipPolyBudget);
            Assert.Equal(0, list.PipScenes.Count);
            Assert.Equal(0, subA.PipScenes.Count);
            Assert.Equal((3, 1, 1), (subA.RefCount, scene.RefCount, camera.RefCount));
            Assert.Null(entry.SubList);
            Assert.Equal([(0x00B92B1Cu, 0x224), (0x00B92B60u, 0x243)], reports);
        }
        finally { EnbRetailReport.DiagnosticManager = null; }
    }
}
