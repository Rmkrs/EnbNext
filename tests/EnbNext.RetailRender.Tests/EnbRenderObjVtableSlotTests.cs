using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

/// <summary>The base render object's vt+0x88 / vt+0x8C / vt+0xE8 / vt+0x134 / vt+0x148 / vt+0x1A8 bodies of 00AE84F8
/// (00942000, 00941F90, 00942560, 00462EB0, 00462F10, 00463270) and the overrides of ProxyRObj (00480A10, 00480330,
/// 00480720, 00480750, 004807E0, 00480900), the RSL object (00461CE0, 00461F30, 00462030) and HLodClass (0098EF30,
/// 0098D3C0).</summary>
public sealed class EnbRenderObjVtableSlotTests
{
    private sealed class Ball(Vector3 centre, float radius) : EnbRenderObjClass
    {
        public readonly List<(int Index, int Bone)> BoneQueries = [];
        public readonly List<EnbRenderObjClass> Removed = [];
        public readonly List<EnbRenderObjClass?> OnBone = [];
        public int BoneOfName = 5;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Ball(centre, radius);
        public override void GetObjectSphere(ref EnbSphereClass sphere)
        {
            sphere.Center = centre;
            sphere.Radius = radius;
        }
        public override int GetBoneIndex(ReadOnlySpan<char> name) => BoneOfName;
        public override int GetNumSubObjectsOnBone(int bone) => OnBone.Count;
        public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone)
        {
            BoneQueries.Add((index, bone));
            OnBone[index]?.AddRef();
            return OnBone[index];
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            Removed.Add(obj);
            return 2;
        }
    }

    private static EnbIntersectionClass Ray(Vector3 origin, Vector3 direction, float max, bool withNormal) => new()
    {
        RayLocation = origin,
        RayDirection = direction,
        MaxDistance = max,
        IntersectionNormal = withNormal ? Vector3.Zero : null,
    };

    [Fact]
    public void TheBaseSlotsAnswerAsRetail()
    {
        var ball = new Ball(Vector3.Zero, 1f);
        Assert.Same(ball, ball.GetCurrentLod());
        Assert.Equal(2, ball.RefCount);
        Assert.True(ball.GetMaterialInfo().IsNull);
        Assert.False(ball.IsComplete());
    }

    [Fact]
    public void RemovingByBoneWalksDownAndSumsTheRemovals()
    {
        var ball = new Ball(Vector3.Zero, 1f);
        var a = new Ball(Vector3.Zero, 1f);
        var b = new Ball(Vector3.Zero, 1f);
        ball.OnBone.AddRange([a, null, b]);
        Assert.Equal(4, ball.RemoveSubObjectsFromBone("bone"));
        Assert.Equal([(2, 5), (1, 5), (0, 5)], ball.BoneQueries);
        Assert.Equal([b, a], ball.Removed);
        Assert.Equal(1, a.RefCount);
        Assert.Equal(1, b.RefCount);
        Assert.Equal(0, new Ball(Vector3.Zero, 1f).RemoveSubObjectsFromBone(3));
    }

    [Fact]
    public void IntersectSphereFindsTheNearHitAndTheNormal()
    {
        var ball = new Ball(new Vector3(0f, 0f, -10f), 2f);
        var ray = Ray(Vector3.Zero, new Vector3(0f, 0f, -1f), 100f, true);
        var result = new EnbIntersectionResultClass();
        Assert.True(ball.IntersectSphere(ref ray, ref result));
        Assert.True(result.Intersects);
        Assert.Equal(10f, result.Range);
        Assert.Equal(4f, result.SphereDiscriminant);
        Assert.Equal(8f, result.IntersectionDistance);
        Assert.Equal(new Vector3(0f, 0f, -8f), result.Intersection);
        Assert.Equal(new Vector3(0f, 0f, 2f), ray.IntersectionNormal);
    }

    [Fact]
    public void IntersectSphereMissesAndStopsAtTheMaximum()
    {
        var ball = new Ball(new Vector3(5f, 0f, -10f), 2f);
        var ray = Ray(Vector3.Zero, new Vector3(0f, 0f, -1f), 100f, false);
        var result = new EnbIntersectionResultClass { Intersects = true };
        Assert.False(ball.IntersectSphere(ref ray, ref result));
        Assert.False(result.Intersects);
        var near = new Ball(new Vector3(0f, 0f, -10f), 2f);
        var shortRay = Ray(Vector3.Zero, new Vector3(0f, 0f, -1f), 7.5f, true);
        Assert.False(near.IntersectSphere(ref shortRay, ref result));
        Assert.True(result.Intersects);
        Assert.Equal(8f, result.IntersectionDistance);
        Assert.Equal(Vector3.Zero, shortRay.IntersectionNormal);
    }

    [Fact]
    public void TheProxyForwardsTheNewSlotsOrAnswersItsDefaults()
    {
        var proxy = new EnbProxyRenderObj(false);
        Assert.Same(proxy, proxy.GetCurrentLod());
        Assert.Equal(2, proxy.RefCount);
        Assert.True(proxy.GetMaterialInfo().IsNull);
        Assert.False(proxy.IsComplete());
        Assert.Null(proxy.GetSubObjectByName("x"));
        Assert.Equal(0, proxy.RemoveSubObjectsFromBone("x"));
        var ball = new Ball(Vector3.Zero, 1f);
        ball.OnBone.Add(new Ball(Vector3.Zero, 1f));
        proxy.SetWrapped(ball);
        Assert.Same(ball, proxy.GetCurrentLod());
        Assert.Equal(3, ball.RefCount);
        Assert.Equal(2, proxy.RemoveSubObjectsFromBone("x"));
        var ray = Ray(Vector3.Zero, Vector3.UnitZ, 1f, false);
        var result = new EnbIntersectionResultClass();
        var unwrapped = new EnbProxyRenderObj(false);
        Assert.False(unwrapped.IntersectSphere(ref ray, ref result));
    }

    [Fact]
    public void TheHLodCurrentLodIsItsFirstModelReferenced()
    {
        var member = new Ball(Vector3.Zero, 1f);
        var hlod = new EnbHLodClass("H", [member], 1);
        var first = hlod.PeekLodModel(hlod.CurrentLod, 0);
        int refs = first?.RefCount ?? 0;
        Assert.Same(first, hlod.GetCurrentLod());
        if (first is not null) Assert.Equal(refs + 1, first.RefCount);
        var empty = new EnbHLodClass(new EnbHLodDefinition { Name = "EMPTY", HTreeName = "", LodCount = 0 }, new EnbW3DAssetManager());
        Assert.Null(empty.GetCurrentLod());
    }
}
