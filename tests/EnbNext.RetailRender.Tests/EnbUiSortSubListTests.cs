namespace EnbNext.RetailRender.Tests;

/// <summary>The 0x34C user-interface sort sub-list (vtable 00AFF304) as 006DA930 / 006DB380 build it over 0097CF10, its Add
/// 006DC8B0, the base walk 0097D0A0 between +8 and +4, the picture-in-picture scene vector (006DCAD0 insert, 006DCD50 remove, the
/// entry constructor 006DC2F0) and the destructor 006DAD40.</summary>
[Collection("RetailRenderStatics")] // shares the report global with EnbRetailFaithfulSceneTests
public sealed class EnbUiSortSubListTests
{
    private static EnbRenderInfoClass Info() => new(new EnbCameraClass());
    private static EnbMeshRenderer Renderer() => new(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });

    private static List<(uint Text, int Line)> CaptureReports()
    {
        var reports = new List<(uint, int)>();
        EnbRetailReport.DiagnosticManager = (channel, tag, file, line, format, text) => reports.Add((text, line));
        return reports;
    }

    [Fact]
    public void TheConstructorsLeaveRetailsValues()
    {
        var list = new EnbUiSortSubList();
        Assert.Equal((1, 1u, 0x20u, 0x20u, 0u, 0, 0), (list.RefCount, list.MinLevel, list.MaxLevel, list.LowestLevel,
            list.HighestLevel, list.Index, list.PipScenes.Count));
        Assert.Null(list.Interface);
        var ui = new object();
        var pushed = new EnbUiSortSubList(ui, 3);
        Assert.Same(ui, pushed.Interface);
        Assert.Equal(3, pushed.Index);
    }

    [Fact]
    public void AddTracksTheLevelWindowBeforeTheBaseRejects()
    {
        var list = new EnbUiSortSubList();
        var a = new TestRenderObjClass();
        var b = new TestRenderObjClass();
        list.Add(a, 7);
        list.Add(b, 0x21);
        Assert.Equal((7u, 0x21u), (list.LowestLevel, list.HighestLevel));
        list.Add(b, 0);
        Assert.Equal((0u, 0x21u), (list.LowestLevel, list.HighestLevel));
        Assert.Equal([a], list.Buckets[7].Items());
        Assert.Equal((2, 1), (a.RefCount, b.RefCount));
    }

    [Fact]
    public void TheBaseWalksFromItsMaxLevelDownToItsMinLevel()
    {
        var log = new List<string>();
        var list = new EnbUiSortSubList();
        var low = new RecordingHLodMember("low") { Log = log };
        var mid = new RecordingHLodMember("mid") { Log = log };
        var top = new RecordingHLodMember("top") { Log = log };
        var high = new RecordingHLodMember("high") { Log = log };
        list.Add(low, 2);
        list.Add(mid, 4);
        list.Add(top, 5);
        list.Add(high, 6);
        list.MinLevel = 3;
        list.MaxLevel = 5;
        var info = Info();
        list.RenderBuckets(ref info, Renderer());
        Assert.Equal(["Render top", "Render mid"], log);
        Assert.Equal([low], list.Buckets[2].Items());
        Assert.Equal([high], list.Buckets[6].Items());
        list.MinLevel = 6;
        list.RenderBuckets(ref info, Renderer());
        Assert.Equal(["Render top", "Render mid"], log);
    }

    [Fact]
    public void PipScenesKeepTheHighestLevelFirstAndANewEqualLevelGoesBefore()
    {
        var list = new EnbUiSortSubList();
        var a = new EnbUiPipScene(null, null, null, 0f, 5);
        var b = new EnbUiPipScene(null, null, null, 0f, 9);
        var c = new EnbUiPipScene(null, null, null, 0f, 5);
        var d = new EnbUiPipScene(null, null, null, 0f, 1);
        var capacities = new List<int>();
        foreach (var pip in new[] { a, b, c, d })
        {
            list.AddPipScene(pip);
            capacities.Add(list.PipScenes.Capacity);
        }
        Assert.Equal([b, c, a, d], list.PipScenes.AsSpan().ToArray());
        Assert.Equal([1, 2, 4, 4], capacities);
        list.RemovePipScene(c);
        Assert.Equal([b, a, d], list.PipScenes.AsSpan().ToArray());
        Assert.Equal(4, list.PipScenes.Capacity);
    }

    [Fact]
    public void ANullOrMissingSceneIsReportedAndChangesNothing()
    {
        var reports = CaptureReports();
        try
        {
            var list = new EnbUiSortSubList();
            var a = new EnbUiPipScene(null, null, null, 0f, 5);
            list.AddPipScene(null);
            list.RemovePipScene(null);
            list.RemovePipScene(a);
            Assert.Equal(0, list.PipScenes.Count);
            Assert.Equal([(0x00B92B18u, 0x316), (0x00B92B18u, 0x324), (0x00B92B34u, 0x327)], reports);
        }
        finally { EnbRetailReport.DiagnosticManager = null; }
    }

    [Fact]
    public void ThePipSceneConstructorCountsItsPointers()
    {
        var list = new EnbUiSortSubList();
        var scene = new EnbSimpleSceneClass();
        var camera = new EnbCameraClass();
        // 006DC0A0 copy-constructs the by-value sub-list argument before the call.
        list.AddRef();
        var pip = new EnbUiPipScene(list, scene, camera, 1.5f, 4);
        Assert.Equal((2, 2, 2), (list.RefCount, scene.RefCount, camera.RefCount));
        Assert.Equal((1.5f, 4u), (pip.PolyBudget, pip.Level));
        Assert.Same(list, pip.SubList);
    }

    [Fact]
    public void TheLastReleaseFreesTheVectorAndReleasesTheBuckets()
    {
        var list = new EnbUiSortSubList();
        var obj = new TestRenderObjClass();
        list.Add(obj, 9);
        obj.ReleaseRef();
        list.AddPipScene(new EnbUiPipScene(null, null, null, 0f, 1));
        list.AddRef();
        list.ReleaseRef();
        Assert.False(list.Freed);
        list.ReleaseRef();
        Assert.True(list.Freed);
        Assert.True(obj.Freed);
        Assert.Equal((0, 0), (list.PipScenes.Count, list.PipScenes.Capacity));
    }
}
