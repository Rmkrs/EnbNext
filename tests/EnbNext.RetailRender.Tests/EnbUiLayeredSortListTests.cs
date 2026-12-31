namespace EnbNext.RetailRender.Tests;

/// <summary>The 0x74 UI layered sort list 006DA930 (vtable 00AFF314 over 00AFF324), its maps (006DD4F0 / 006DD770 /
/// 006DD9F0 over the primes 00AFF270, find 006DD940, resize 006DF5E0), vt+4 006DB2C0 with 006DC5F0, vt+8 006DACF0 and the
/// destructor 006DB010.</summary>
[Collection("RetailRenderStatics")] // shares the report global with EnbRetailFaithfulSceneTests
public sealed class EnbUiLayeredSortListTests
{
    private static List<(uint Text, int Line)> CaptureReports()
    {
        var reports = new List<(uint, int)>();
        EnbRetailReport.DiagnosticManager = (channel, tag, file, line, format, text) => reports.Add((text, line));
        return reports;
    }

    /// <summary>A UI sub-list registered for a top container as the map holds it (a counted copy).</summary>
    private static EnbUiSortSubList Register(EnbUiLayeredSortList list, EnbRenderObjClass root, object ui)
    {
        var sub = new EnbUiSortSubList(ui, list.Layers.Count);
        var node = list.RenderObjMap.FindOrAdd(root);
        sub.RefCount++;
        node.Value = sub;
        sub.ReleaseRef();
        return sub;
    }

    [Fact]
    public void TheConstructorBuildsTheTwoLayersAndTheEmptyMaps()
    {
        var list = new EnbUiLayeredSortList();
        Assert.Equal([list.BottomLayer, list.BaseLayer], list.Layers.AsSpan().ToArray());
        Assert.NotSame(list.BaseLayer, list.BottomLayer);
        Assert.Equal((2, 2), (list.BaseLayer!.RefCount, list.BottomLayer!.RefCount));
        Assert.Equal((193, 193, 193), (list.UiMap.BucketCount, list.RenderObjMap.BucketCount, list.PipScenes.BucketCount));
        Assert.Equal((0, 0, 0), (list.UiMap.Count, list.RenderObjMap.Count, list.PipScenes.Count));
        Assert.Null(list.Current);
        Assert.Null(list.LastSubList);
        Assert.Equal(0f, list.PipPolyBudget);
    }

    [Fact]
    public void AnObjectGoesToTheSubListOfItsTopContainer()
    {
        var list = new EnbUiLayeredSortList();
        var root = new TestRenderObjClass();
        var middle = new TestRenderObjClass();
        var leaf = new TestRenderObjClass();
        middle.SetContainer(root);
        leaf.SetContainer(middle);
        var ui = new object();
        var sub = Register(list, root, ui);
        Assert.Equal(1, sub.RefCount);
        list.Add(leaf, 5);
        Assert.Same(root, list.LastRoot);
        Assert.Same(sub, list.LastSubList);
        Assert.Equal(2, sub.RefCount);
        Assert.Equal([leaf], sub.Buckets[5].Items());
        Assert.Equal((5u, 5u), (sub.LowestLevel, sub.HighestLevel));
        Assert.Same(ui, list.SelectSubList(middle));
        Assert.Equal(2, sub.RefCount);
    }

    [Fact]
    public void AnUnknownTopContainerIsReportedAndGoesToTheBaseLayer()
    {
        var reports = CaptureReports();
        try
        {
            var list = new EnbUiLayeredSortList();
            var stray = new TestRenderObjClass();
            list.Add(stray, 3);
            Assert.Same(list.BaseLayer, list.LastSubList);
            Assert.Null(list.LastRoot);
            Assert.Equal(3, list.BaseLayer!.RefCount);
            Assert.Equal([stray], list.BaseLayer.Buckets[3].Items());
            Assert.Null(list.SelectSubList(null));
            Assert.Equal([(0x00B6F5E0u, 0x285), (0x00B7200Cu, 0x274)], reports);
        }
        finally { EnbRetailReport.DiagnosticManager = null; }
    }

    [Fact]
    public void TheBaseLayerFlagSendsEverythingToTheBaseLayer()
    {
        var list = new EnbUiLayeredSortList();
        var root = new TestRenderObjClass();
        Register(list, root, new object());
        EnbUiLayeredSortList.AllToBaseLayer = true;
        try
        {
            list.Add(root, 7);
            Assert.Same(list.BaseLayer, list.LastSubList);
            Assert.Null(list.LastRoot);
            Assert.Equal([root], list.BaseLayer!.Buckets[7].Items());
        }
        finally { EnbUiLayeredSortList.AllToBaseLayer = false; }
    }

    [Fact]
    public void ItsRenderSlotDoesNothingAndItInstallsAsTheStaticSortList()
    {
        var saved = EnbWW3D.StaticSortList;
        try
        {
            var list = new EnbUiLayeredSortList();
            var obj = new TestRenderObjClass();
            list.Add(obj, 2);
            EnbWW3D.SetStaticSortList(list);
            Assert.Same(list, EnbWW3D.StaticSortList);
            var info = new EnbRenderInfoClass(new EnbCameraClass());
            list.RenderBuckets(ref info, new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }));
            Assert.Equal([obj], list.BaseLayer!.Buckets[2].Items());
        }
        finally { EnbWW3D.StaticSortList = saved; }
    }

    [Fact]
    public void TheDestructorReleasesEverythingAndReportsWhatIsLeft()
    {
        var reports = CaptureReports();
        try
        {
            var clean = new EnbUiLayeredSortList();
            var cleanBase = clean.BaseLayer!;
            var cleanBottom = clean.BottomLayer!;
            clean.ScalarDeletingDestructor(1);
            Assert.True(clean.Freed);
            Assert.True(cleanBase.Freed);
            Assert.True(cleanBottom.Freed);
            Assert.Empty(reports);

            var list = new EnbUiLayeredSortList();
            var root = new TestRenderObjClass();
            var sub = Register(list, root, new object());
            list.Add(root, 4);
            root.ReleaseRef();
            list.PipPolyBudget = 1f;
            list.ScalarDeletingDestructor(1);
            Assert.Equal([(0x00B9296Cu, 0xD3), (0x00B9292Cu, 0xD6)], reports);
            Assert.True(sub.Freed);
            Assert.True(root.Freed);
            Assert.Equal((0, 0, 0), (list.RenderObjMap.Count, list.RenderObjMap.BucketCount, list.Layers.Capacity));
            Assert.Null(list.LastSubList);

            // Not as retail: what is still in a picture is let go.
            reports.Clear();
            list = new EnbUiLayeredSortList();
            list.SetCurrentToBaseLayer();
            sub = list.BaseLayer!;
            var scene = new EnbSimpleSceneClass();
            var camera = new EnbCameraClass();
            int scenes = scene.RefCount, cameras = camera.RefCount;
            Assert.True(list.AddPipScene(scene, camera, 0f, 3));
            Assert.Equal((scenes + 1, cameras + 1), (scene.RefCount, camera.RefCount));
            list.ScalarDeletingDestructor(1);
            Assert.Equal([(0x00B92954u, 0xD4)], reports);
            Assert.Equal((scenes, cameras, true), (scene.RefCount, camera.RefCount, sub.Freed));
        }
        finally { EnbRetailReport.DiagnosticManager = null; }
    }
}
