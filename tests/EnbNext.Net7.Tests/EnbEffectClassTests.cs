using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The effect destructors: the base 006E6930, the source-object part 006E4970 (SoundEffect 006E93D0,
/// RenderStateEffect 006F02C0), the object part 006E5510, the 00B00238 part 006EFA70 / 006EFDE0 (render-object and
/// seek effects), RObjEffect 006EF040, LineEffect 006E5600, ParticleJet 006ECED0, AttachEffect 006E4A30, PassEffect
/// 006EDA60, SplineRandomSeek 006F1250, LinearRandomSeek 006F19C0 and the curves 008D3C40.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbEffectClassTests
{
    private static EnbClientGameObject Watched() => new();

    [Fact]
    public void TheBaseReleasesItsSceneAndCameraDestroysItsLinksAndUnlinksItsHashNode()
    {
        var scene = new EnbSimpleSceneClass();
        var camera = new EnbSimpleSceneClass();
        var e = new EnbSoundEffect(null, 1, 0, 100, 0);
        e.SetScene(scene);
        e.SetCamera(camera);
        Assert.Equal((2, 2), (scene.RefCount, camera.RefCount));
        e.Sfx.Assign([1, 2, 0]);
        // The first child in state 1 leaves its scene (vt+0x20) and is deleted; the sibling (state 0) is only deleted.
        var child = new EnbSoundEffect(null, 2, 0, 100, 0);
        child.SetScene(scene);
        child.Flags = 1;
        var sibling = new EnbSoundEffect(null, 3, 0, 100, 0);
        sibling.SetScene(scene);
        e.StartChild = child;
        e.NextSibling = sibling;
        Assert.Equal(4, scene.RefCount);
        var prev = new EnbEffectHashNode();
        var next = new EnbEffectHashNode();
        prev.Next = e;
        e.Prev = prev;
        e.Next = next;
        next.Prev = e;

        e.Delete();

        Assert.Equal((1, 1), (scene.RefCount, camera.RefCount));
        Assert.Null(e.Scene);
        Assert.Null(e.Camera);
        Assert.True(e.Sfx.IsNull);
        Assert.Null(child.Scene);
        Assert.Null(sibling.Scene);
        // +0x5C / +0x60 keep their values.
        Assert.Same(child, e.StartChild);
        Assert.Same(sibling, e.NextSibling);
        Assert.Same(next, prev.Next);
        Assert.Same(prev, next.Prev);
        Assert.Null(e.Next);
        Assert.Null(e.Prev);
    }

    [Fact]
    public void AHashNodeWithOneLinkStaysAsItIs()
    {
        var e = new EnbSoundEffect(null, 1, 0, 100, 0);
        var next = new EnbEffectHashNode();
        e.Next = next;
        e.Delete();
        Assert.Same(next, e.Next);
    }

    [Fact]
    public void TheSourcePartFreesTheChainAndLeavesTheSourceList()
    {
        var obj = Watched();
        var e = new EnbSoundEffect(null, 1, 0, 100, 0);
        e.BoneNameChain.PushBack("SHIP");
        e.SourceListener.Listen(obj);
        Assert.Same(e.SourceListener, obj.FirstListener);
        e.Delete();
        Assert.Equal((0, 0), (e.BoneNameChain.Count, e.BoneNameChain.Capacity));
        Assert.Null(obj.FirstListener);
        Assert.Null(e.SourceListener.Object);
    }

    [Fact]
    public void TheRObjEffectReleasesItsRenderObject()
    {
        var robj = new EnbNullRenderObjClass("NULL");
        var e = new EnbRObjEffect(null, 1, 0, 100, 0, robj);
        int refs = robj.RefCount;
        e.Delete();
        Assert.Equal(refs - 1, robj.RefCount);
        Assert.Null(e.RenderObject);
    }

    [Fact]
    public void TheRenderObjectPartReleasesTheObjectAndLeavesBothLists()
    {
        var robj = new EnbNullRenderObjClass("NULL");
        var source = Watched();
        var target = Watched();
        var e = new EnbStraightSeekEffect(null, 1, 0, 100, 0, robj);
        e.SourceListener.Listen(source);
        e.TargetListener.Listen(target);
        e.BoneNameChain.PushBack("A");
        int refs = robj.RefCount;
        var reports = new List<(uint, uint, int)>();
        var saved = EnbClientGameObject.ReportAssertionFailure;
        EnbClientGameObject.ReportAssertionFailure = (a, b, c) => reports.Add((a, b, c));
        try
        {
            e.Delete();
        }
        finally
        {
            EnbClientGameObject.ReportAssertionFailure = saved;
        }
        Assert.Empty(reports);
        Assert.Equal(refs - 1, robj.RefCount);
        Assert.Null(source.FirstListener);
        Assert.Null(target.FirstListener);
        Assert.Equal(0, e.BoneNameChain.Capacity);
    }

    [Fact]
    public void ARenderObjectStillInASceneIsReportedAndItsSceneReferenceGivenBack()
    {
        var robj = new EnbNullRenderObjClass("NULL");
        var scene = new EnbSimpleSceneClass();
        var e = new EnbStraightSeekEffect(null, 1, 0, 100, 0, robj);
        robj.AddToScene(scene);
        int sceneRefs = scene.RefCount;
        var reports = new List<(uint, uint, int)>();
        var saved = EnbClientGameObject.ReportAssertionFailure;
        EnbClientGameObject.ReportAssertionFailure = (a, b, c) => reports.Add((a, b, c));
        try
        {
            e.Delete();
        }
        finally
        {
            EnbClientGameObject.ReportAssertionFailure = saved;
        }
        // "RObj->Get_Scene == NULL", eff_robj.cpp, 0xD0; retail keeps Get_Scene's reference, the port gives it back.
        Assert.Equal([(0x00B93988u, 0x00B93958u, 0xD0)], reports);
        Assert.Equal(sceneRefs, scene.RefCount);
    }

    [Fact]
    public void TheAttachEffectReleasesItsModelAndItsCopies()
    {
        var model = new EnbNullRenderObjClass("M");
        var copy = new EnbNullRenderObjClass("C");
        var e = new EnbAttachEffectObject(null, 1, 0, 100, 0, model, "BONE");
        e.Attached.PushBack(copy);
        int modelRefs = model.RefCount, copyRefs = copy.RefCount;
        e.Delete();
        Assert.Equal((modelRefs - 1, copyRefs - 1), (model.RefCount, copy.RefCount));
        Assert.Null(e.Model);
        Assert.Null(e.BoneFilter);
        Assert.Equal(4, e.BoneFilterLength);
        Assert.Equal((0, 0), (e.Attached.Count, e.Attached.Capacity));
    }

    [Fact]
    public void TheCurvesFreeOwnedKeysAndKeepTheirActiveCount()
    {
        var curve = new EnbLinearCurve3DClass();
        curve.AddKey(Vector3.One, 1f);
        curve.AddKey(Vector3.Zero, 2f);
        Assert.True(curve.Keys.IsAllocated);
        curve.Destruct();
        Assert.True(curve.Keys.All.IsEmpty);
        Assert.False(curve.Keys.IsAllocated);
        Assert.Equal(0, curve.Keys.VectorMax);
        Assert.Equal(2, curve.Keys.ActiveCount);

        var spline = new EnbCatmullRomSpline3DClass();
        spline.AddKey(Vector3.One, 1f);
        spline.Destruct();
                Assert.Equal((0, 0), (spline.Keys.VectorMax, spline.Tangents.VectorMax));
    }
}
