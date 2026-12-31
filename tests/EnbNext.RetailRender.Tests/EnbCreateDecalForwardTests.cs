using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>Create_Decal vt+0x140 through the container vtables: the base slot 00462ED0 makes nothing,
/// CompositeRenderObjClass 00986550 forwards to every sub-object and releases it, HLodClass 0098F9E0 forwards to
/// every level's members and the additional models.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbCreateDecalForwardTests
{
    private static EnbMeshClass Quad()
    {
        Vector3[] p = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        Vector3[] n = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ];
        var model = new EnbMeshModelClass
        {
            Name = "QUAD", VertexCount = 4, PolygonCount = 2, PolygonIndices = [0, 1, 2, 0, 2, 3], Positions = [.. p], Normals = [.. n],
        };
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetTransform(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f });
        return mesh;
    }

    private static EnbMeshRenderer Renderer()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.Caps!.ZBias = true;
        return new EnbMeshRenderer(dx8);
    }

    private static EnbDecalGeneratorClass Generator()
    {
        var g = new EnbDecalGeneratorClass(3, null);
        g.WorldBox.Extent = new Vector3(0.5f, 0.5f, 1f);
        return g;
    }

    [Fact]
    public void TheCollectionForwardsToEachSubObjectAndReleasesIt()
    {
        var a = Quad();
        var b = Quad();
        var c = new EnbCollectionClass();
        c.AddSubObject(a);
        c.AddSubObject(b);
        int refA = a.RefCount, refB = b.RefCount;
        c.CreateDecal(Generator(), Renderer());
        Assert.IsType<EnbRigidDecalMeshClass>(a.DecalMesh);
        Assert.IsType<EnbRigidDecalMeshClass>(b.DecalMesh);
        Assert.Equal((refA, refB), (a.RefCount, b.RefCount));
    }

    [Fact]
    public void TheHLodForwardsToItsLevelsAndAdditionalModels()
    {
        var member = Quad();
        var extra = Quad();
        var hlod = new EnbHLodClass("H", [member], 1);
        hlod.AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = extra, Pivot = 0 });
        int refM = member.RefCount;
        hlod.CreateDecal(Generator(), Renderer());
        Assert.NotNull(member.DecalMesh);
        Assert.NotNull(extra.DecalMesh);
        Assert.Equal(refM, member.RefCount);
    }

    [Fact]
    public void AnEmptyCompositeCallsNothing()
    {
        EnbRenderObjClass empty = new EnbCollectionClass();
        empty.CreateDecal(Generator(), Renderer());
    }
}
