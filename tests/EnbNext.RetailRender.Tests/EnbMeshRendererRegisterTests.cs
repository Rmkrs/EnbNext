using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshRendererRegisterTests
{
    private static EnbMeshModelClass Triangle(int uvSets = 1)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
        };
        for (int i = 0; i < uvSets; i++) model.CurrentMaterial.UVArrays[i] = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        return model;
    }

    [Fact]
    public void ModelsOfOneFvfShareAContainer()
    {
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        var first = Triangle(); var second = Triangle();
        first.RegisterForRendering(renderer);
        second.RegisterForRendering(renderer);
        Assert.True(first.Registered);
        var group = Assert.Single(renderer.FvfGroups.Items());
        var container = Assert.Single(group.Items());
        Assert.Equal(0x112u, container.Fvf);
        Assert.Equal(6, container.UsedVertices);
        Assert.Equal([first, second], renderer.RegisteredModels.Items());
    }

    [Fact]
    public void AnotherFvfMakesASecondGroup()
    {
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        renderer.RegisterModel(Triangle(1));
        renderer.RegisterModel(Triangle(2));
        Assert.Equal(2, renderer.FvfGroups.Count);
        Assert.Equal(0x212u, renderer.FvfGroups[1].Items()[0].Fvf);
    }

    [Fact]
    public void RegisteringTwiceAddsNothing()
    {
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        var model = Triangle();
        renderer.RegisterModel(model);
        renderer.RegisterModel(model);
        Assert.Single(renderer.RegisteredModels.Items());
        Assert.Equal(3, renderer.FvfGroups[0].Items()[0].UsedVertices);
    }

    [Fact]
    public void AModelWithoutPolygonsIsNotListed()
    {
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        var model = Triangle();
        model.PolygonCount = 0;
        renderer.RegisterModel(model);
        Assert.Empty(renderer.RegisteredModels.Items());
        Assert.Single(renderer.FvfGroups.Items());
    }

    [Fact]
    public void ASortedModelGoesToASortingContainerOnlyAtSortLevelZero()
    {
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }) { TriangleSorting = true };
        var sorted = Triangle();
        sorted.Bits |= EnbMeshModelBits.Sort;
        renderer.RegisterModel(sorted);
        Assert.True(renderer.FvfGroups[0].Items()[0].Sorting);
        Assert.Equal(0x252u, renderer.FvfGroups[0].Items()[0].Fvf);
    }

    [Fact]
    public void SkinBitWithoutInfluencesRegistersRigid()
    {
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        var model = Triangle();
        model.Bits |= EnbMeshModelBits.Skin;
        renderer.RegisterModel(model);
        Assert.Equal([model], renderer.RegisteredModels.Items());
        Assert.Single(renderer.FvfGroups.Items());
        var skinned = Triangle();
        skinned.Bits |= EnbMeshModelBits.Skin;
        skinned.VertexInfluences = [0, 0, 0];
        renderer.RegisterModel(skinned);
        Assert.Single(renderer.SkinContainers.Items());
    }
}
