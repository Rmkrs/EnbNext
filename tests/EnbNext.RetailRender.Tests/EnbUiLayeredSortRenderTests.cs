namespace EnbNext.RetailRender.Tests;

/// <summary>The UI layered list's render walk 006DB330, the sub-list's level windows 006DC8F0, the picture-in-picture
/// entry render 006DC7C0 and the scene iterator (SimpleSceneClass vt+0x14 00966370 / vt+0x18 009663D0, vtable
/// 00B12164).</summary>
[Collection("RetailRenderStatics")] // shares the static-sort list global with the other static-sort tests
public sealed class EnbUiLayeredSortRenderTests
{
    /// <summary>A scene that notes, at each visibility check, the window of the sub-list given and the installed list.</summary>
    private sealed class WindowScene(EnbUiSortSubList sub, List<(uint Min, uint Max, bool Installed)> seen) : EnbSimpleSceneClass
    {
        public override void CheckVisibility(EnbCameraClass camera)
        {
            seen.Add((sub.MinLevel, sub.MaxLevel, ReferenceEquals(EnbWW3D.StaticSortList, sub)));
            base.CheckVisibility(camera);
        }
    }

    /// <summary>A render object that counts its Set_Transform calls.</summary>
    private sealed class TransformCounter : EnbRenderObjClass
    {
        public int Sets;
        public override EnbRenderObjClass Clone() => new TransformCounter();
        public override int GetClassId() => -1;
        public override void SetTransform(in EnbMatrix3D m)
        {
            Sets++;
            base.SetTransform(in m);
        }
    }

    private static EnbUiPipScene Pip(EnbUiSortSubList owner, EnbSimpleSceneClass scene, uint level)
    {
        owner.AddRef();
        return new EnbUiPipScene(owner, scene, new EnbCameraClass(), 0f, level);
    }

    [Fact]
    public void TheWindowsRunBetweenThePipLevelsAndTheSubListStaysInstalled()
    {
        var saved = EnbWW3D.StaticSortList;
        try
        {
            var sub = new EnbUiSortSubList { LowestLevel = 2, HighestLevel = 20 };
            var seen = new List<(uint, uint, bool)>();
            var scene = new WindowScene(sub, seen);
            sub.AddPipScene(Pip(sub, scene, 5));
            sub.AddPipScene(Pip(sub, scene, 12));
            sub.RenderPipLayers(new EnbSimpleSceneClass(), new EnbCameraClass());
            // Each entry renders after its window (above it) was set and 00919080 put the default list back.
            Assert.Equal([(12u, 20u, false), (5u, 11u, false)], seen);
            // The window below the last entry: from +0x344 to its level - 1; 00919070 left installed.
            Assert.Equal((2u, 4u), (sub.MinLevel, sub.MaxLevel));
            Assert.Same(sub, EnbWW3D.StaticSortList);
            Assert.Equal((0x20u, 0u), (sub.LowestLevel, sub.HighestLevel));
        }
        finally { EnbWW3D.StaticSortList = saved; }
    }

    [Fact]
    public void AWindowIsSkippedWhenTheTopIsNotAboveTheLevelAndTheWindowsClampTo0x20()
    {
        var saved = EnbWW3D.StaticSortList;
        try
        {
            EnbWW3D.StaticSortList = null;
            var sub = new EnbUiSortSubList { LowestLevel = 9, HighestLevel = 40 };
            var seen = new List<(uint, uint, bool)>();
            var scene = new WindowScene(sub, seen);
            sub.AddPipScene(Pip(sub, scene, 40));
            sub.AddPipScene(Pip(sub, scene, 0x30));
            sub.RenderPipLayers(new EnbSimpleSceneClass(), new EnbCameraClass());
            // 0x30 first: top 40 is not above it (no window, the constructor's 1 / 0x20 kept); then top 0x2F above 40:
            // both clamp to 0x20; last top 39 above +0x344 9: +4 9, +8 0x20.
            Assert.Equal([(1u, 0x20u, false), (0x20u, 0x20u, false)], seen);
            Assert.Equal((9u, 0x20u), (sub.MinLevel, sub.MaxLevel));
        }
        finally { EnbWW3D.StaticSortList = saved; }
    }

    [Fact]
    public void WithoutPipScenesAnEmptyRangeReturnsAndKeepsTheLevels()
    {
        var saved = EnbWW3D.StaticSortList;
        try
        {
            EnbWW3D.StaticSortList = null;
            var sub = new EnbUiSortSubList { LowestLevel = 7, HighestLevel = 3 };
            sub.RenderPipLayers(new EnbSimpleSceneClass(), new EnbCameraClass());
            Assert.Null(EnbWW3D.StaticSortList);
            Assert.Equal((7u, 3u), (sub.LowestLevel, sub.HighestLevel));
            sub.LowestLevel = 3;
            sub.HighestLevel = 50;
            sub.RenderPipLayers(new EnbSimpleSceneClass(), new EnbCameraClass());
            Assert.Same(sub, EnbWW3D.StaticSortList);
            Assert.Equal((3u, 0x20u), (sub.MinLevel, sub.MaxLevel));
            Assert.Equal((0x20u, 0u), (sub.LowestLevel, sub.HighestLevel));
        }
        finally { EnbWW3D.StaticSortList = saved; }
    }

    [Fact]
    public void TheLayeredListWalksEveryLayer()
    {
        var saved = EnbWW3D.StaticSortList;
        try
        {
            var list = new EnbUiLayeredSortList();
            list.BottomLayer!.HighestLevel = 6;
            list.BaseLayer!.LowestLevel = 1;
            list.BaseLayer.HighestLevel = 4;
            list.RenderLayers(new EnbSimpleSceneClass(), new EnbCameraClass());
            Assert.Same(list.BaseLayer, EnbWW3D.StaticSortList);
            Assert.Equal((1u, 4u), (list.BaseLayer.MinLevel, list.BaseLayer.MaxLevel));
            // The bottom layer's range is empty (+0x344 0x20 above +0x348 6): no window, its levels kept.
            Assert.Equal((1u, 0x20u), (list.BottomLayer.MinLevel, list.BottomLayer.MaxLevel));
            Assert.Equal((0x20u, 6u, 0x20u, 0u), (list.BottomLayer.LowestLevel, list.BottomLayer.HighestLevel,
                list.BaseLayer.LowestLevel, list.BaseLayer.HighestLevel));
        }
        finally { EnbWW3D.StaticSortList = saved; }
    }

    [Fact]
    public void TheEntryRenderSetsEachProxysWrappedTransform()
    {
        var scene = new EnbSimpleSceneClass();
        var wrapped = new TransformCounter();
        var proxy = new EnbProxyRenderObj(false);
        Assert.True(proxy.SetWrapped(wrapped));
        var empty = new EnbProxyRenderObj(false);
        var plain = new TransformCounter();
        scene.AddRenderObject(proxy);
        scene.AddRenderObject(empty);
        scene.AddRenderObject(plain);
        var pip = new EnbUiPipScene(null, scene, new EnbCameraClass(), 100f, 3);
        pip.Render();
        Assert.Equal((1, 0), (wrapped.Sets, plain.Sets));
        Assert.True(scene.VisibilityChecked);
        EnbAllocations.None(200, pip.Render); // once a frame
    }

    [Fact]
    public void TheIteratorWalksTheRenderListNewestFirst()
    {
        var scene = new EnbSimpleSceneClass();
        var a = new TransformCounter();
        var b = new TransformCounter();
        scene.AddRenderObject(a);
        scene.AddRenderObject(b);
        var iterator = scene.CreateIterator(true);
        Assert.True(iterator.OnlyVisible);
        var walked = new List<EnbRenderObjClass?>();
        for (; !iterator.IsDone(); iterator.Next()) walked.Add(iterator.CurrentItem());
        Assert.Equal([b, a], walked);
        iterator.First();
        Assert.Same(b, iterator.CurrentItem());
        scene.DestroyIterator(iterator);
        Assert.True(new EnbSimpleSceneClass().CreateIterator(false).IsDone());
    }
}
