using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>00493340, the static shadow rebuild of the texture projector manager, with its frame-slot multi-list
/// (00494E10 / 009D0FE0, vtable 00AEA750) and the cache's Clear / Resize to its old capacity.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbStaticShadowRebuildTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbMeshRenderer? _savedRenderer = EnbWW3D.MeshRenderer;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public EnbStaticShadowRebuildTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(_dx8);
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbWW3D.MeshRenderer = _savedRenderer;
    }

    private static EnbShadowSource Source(EnbTextureProjectorManager manager, EnbShadowDefinition? definition)
    {
        var owner = new EnbRslRenderObjClass(0) { Transform = EnbMatrix3D.Identity };
        return new EnbShadowSource(owner, null, manager) { Definition = definition };
    }

    [Fact]
    public void ResetAsConstructed_00494E10_EmptiesTheListAndLeavesTheChains()
    {
        var manager = new EnbTextureProjectorManager();
        var list = new EnbMultiListClass<EnbShadowSource>();
        var source = Source(manager, null);
        Assert.True(list.AddHead(source));
        list.ResetAsConstructed();
        Assert.True(list.IsEmpty);
        Assert.True(EnbMultiListObject.IsListed(source));
        Assert.False(list.StartWalk().MoveNext());
    }

    [Fact]
    public void Rebuild_00493340_UnlistedSourcesAreLeftAndTheCacheKeepsItsCapacity()
    {
        var manager = new EnbTextureProjectorManager();
        var texmgr = manager.GetStaticShadowTexMgr();
        var texture = new EnbTextureClass(_dx8, "shadow.tga", 0, 0, false);
        texmgr.Shadows.Add(new EnbStaticShadowTexEntry { TypeId = new EnbRslRenderObjClass(0), Orientation = Quaternion.Identity, Texture = texture });
        texmgr.ReleaseRef();
        var oldBlock = texmgr.Shadows.Data;
        Assert.Equal(10, texmgr.Shadows.Capacity);

        var sources = new EnbMultiListClass<EnbShadowSource>();
        var none = Source(manager, null);
        var off = Source(manager, new EnbShadowDefinition { Byte08 = false });
        var kept = new EnbTexProjectClass();
        off.TexProject = kept;
        sources.AddHead(none);
        sources.AddHead(off);

        manager.RebuildStaticShadows(sources);

        Assert.Same(texmgr, manager.Object1C);
        Assert.Equal(1, texmgr.RefCount);
        Assert.Equal(0, texmgr.Shadows.ActiveCount);
        Assert.Equal(10, texmgr.Shadows.Capacity);
        Assert.NotSame(oldBlock, texmgr.Shadows.Data);
        Assert.True(texmgr.Shadows.IsAllocated);
        Assert.Same(kept, off.TexProject);
        Assert.False(kept.Freed);
        Assert.Equal((1, 1), (none.RefCount, off.RefCount));
        Assert.True(sources.Contains(none) && sources.Contains(off));
        Assert.False(EnbTextureProjectorManager.RebuildStaticShadowsFrameLive);
    }

    [Fact]
    public void Rebuild_00493340_MakesTheCacheOnTheFirstNeed()
    {
        var manager = new EnbTextureProjectorManager();
        manager.RebuildStaticShadows(new EnbMultiListClass<EnbShadowSource>());
        Assert.NotNull(manager.Object1C);
        Assert.Equal(1, manager.Object1C!.RefCount);
        Assert.Equal(0, manager.Object1C.Shadows.Capacity);
        Assert.Null(manager.Object1C.Shadows.Data);
    }

    [Fact]
    public void Rebuild_00493340_AListedSourceLosesItsTexProjectIsCountedAndReachesTheRenderTarget()
    {
        var manager = new EnbTextureProjectorManager();
        var source = Source(manager, new EnbShadowDefinition { Byte08 = true, Intensity = 0.75f, Float10 = -1f, Float14 = -1f });
        var old = new EnbTexProjectClass();
        source.TexProject = old;
        var sources = new EnbMultiListClass<EnbShadowSource>();
        sources.AddHead(source);

        manager.RebuildStaticShadows(sources); // the render target 00926790 is made
        Assert.True(old.Freed);
        Assert.NotSame(old, source.TexProject);
        Assert.False(EnbTextureProjectorManager.RebuildStaticShadowsFrameLive);

        var fresh = Source(manager, new EnbShadowDefinition { Byte08 = true, Float10 = -1f, Float14 = -1f });
        var more = new EnbMultiListClass<EnbShadowSource>();
        more.AddHead(fresh);
        manager.RebuildStaticShadows(more);
        Assert.Equal(0, EnbTextureProjectorManager.RebuildStaticShadowsDepth);
    }
}
