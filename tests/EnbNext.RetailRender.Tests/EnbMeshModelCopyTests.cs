using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshModelCopyTests
{
    private static EnbMeshModelClass Source(out EnbVertexMaterialClass vm, out EnbTextureClass texture)
    {
        var model = new EnbMeshModelClass
        {
            Name = "m",
            Bits = (EnbMeshModelBits)0x2011,
            SortLevel = 3,
            Attributes = 0x40,
            PolygonCount = 2,
            VertexCount = 3,
            PolygonIndices = [0, 1, 2, 2, 1, 0],
            Positions = [new(1, 2, 3), new(4, 5, 6), new(7, 8, 9)],
            Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            BoxMin = new(-1, -2, -3),
            BoxMax = new(1, 2, 3),
            SphereCenter = new(0.5f, 0, 0),
            SphereRadius = 7f,
        };
        model.AABTree = new EnbAABTreeClass { Nodes = [new EnbAABTreeNode { FrontOrPoly = 0x80000000, BackOrCount = 2 }], PolygonIndices = [0, 1], Model = model };
        vm = new EnbVertexMaterialClass { Name = "vm", Flags = 5, Reserved64 = 9 };
        vm.Dirty = false;
        model.MaterialInfo.VertexMaterials.Add(vm);
        texture = new EnbTextureClass(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, "a.tga", 0, 0, false);
        model.MaterialInfo.AddTexture(texture);
        var d = model.DefaultMaterial;
        d.Reset(2, 3, 1);
        d.SetVertexMaterial(vm, 0);
        d.SetTexture(texture, 0, 0);
        d.SetShader(0x1234, 0);
        d.SetPolygonShader(1, 0x77, 0);
        d.DiffuseColors = [1, 2, 3];
        return model;
    }

    [Fact]
    public void CopyCopiesTheBaseSharesTheArraysAndRemapsTheMaterials()
    {
        var source = Source(out var vm, out var texture);
        var copy = EnbMeshModelClass.ConstructFromCopy(source);
        Assert.Equal(1, copy.RefCount);
        Assert.Equal(source.Bits, copy.Bits);
        Assert.Equal(3, copy.SortLevel);
        Assert.Equal(0x40u, copy.Attributes);
        Assert.Equal(7f, copy.SphereRadius);
        Assert.Equal(source.BoxMin, copy.BoxMin);
        Assert.True(source.Positions == copy.Positions);
        Assert.True(source.PolygonIndices == copy.PolygonIndices);
        Assert.NotSame(source.AABTree, copy.AABTree);
        Assert.Same(copy, copy.AABTree!.Model);
        Assert.Equal(source.AABTree!.PolygonIndices, copy.AABTree.PolygonIndices);
        Assert.True(copy.DefaultMaterial == copy.CurrentMaterial);
        Assert.True(source.DefaultMaterial != copy.DefaultMaterial);
        Assert.True(copy.AlternateMaterial.IsNull);
        Assert.Empty(copy.Ranges().Items());
        Assert.False(copy.Registered);

        // 00951B60: a new vertex material assigned from the source's (+0x6C from the source: no mappers -> false).
        var newVm = Assert.Single(copy.MaterialInfo.VertexMaterials.Items());
        Assert.NotSame(vm, newVm);
        Assert.Equal("vm", newVm.Name);
        Assert.Equal(5u, newVm.Flags);
        Assert.Equal(9u, newVm.Reserved64);
        Assert.False(newVm.Dirty);
        Assert.Same(texture, Assert.Single(copy.MaterialInfo.Textures.Items()));

        // 00952080: the copy's description uses the new info's material; the texture maps to itself.
        Assert.Same(newVm, copy.DefaultMaterial.VertexMaterials[0]);
        Assert.Same(vm, source.DefaultMaterial.VertexMaterials[0]);
        Assert.Same(texture, copy.DefaultMaterial.Textures[0]);
        Assert.Equal(0x1234u, copy.DefaultMaterial.Shaders[0]);
        Assert.True(source.DefaultMaterial.PolygonShaders[0] != copy.DefaultMaterial.PolygonShaders[0]);
        Assert.Equal(source.DefaultMaterial.PolygonShaders[0].ToArray(), copy.DefaultMaterial.PolygonShaders[0].ToArray());
        Assert.True(source.DefaultMaterial.DiffuseColors == copy.DefaultMaterial.DiffuseColors);

        // Counts: the old vm by the source info and the source description; the new one by the copy's info and
        // description; the texture by both infos and both descriptions (plus the test's own).
        Assert.Equal(2, vm.RefCount);
        Assert.Equal(2, newVm.RefCount);
        Assert.Equal(5, texture.RefCount);
    }

    [Fact]
    public void EnsureUniqueCopiesASharedModelAndReleasesTheOld()
    {
        var source = Source(out _, out _);
        var mesh = new EnbMeshClass { Model = source };
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, false);
        Assert.Same(source, mesh.Model);

        source.AddRef();
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, false);
        Assert.NotSame(source, mesh.Model);
        Assert.Equal(1, mesh.Model!.RefCount);
        Assert.Equal(1, source.RefCount);

        var unique = mesh.Model;
        unique.AddRef();
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, true);
        Assert.NotSame(unique, mesh.Model);
        Assert.Equal(1, unique.RefCount);
    }

    [Fact]
    public void AssignClonesMappersAndSetsDirty()
    {
        var source = new EnbVertexMaterialClass();
        var vm = new EnbVertexMaterialClass();
        source.UVSources[1] = 5;
        source.Dirty = false;
        vm.Assign(source);
        Assert.False(vm.Dirty);
        Assert.Equal(5, vm.UVSources[1]);
        vm.Assign(vm);
        Assert.Equal(5, vm.UVSources[1]);
    }
}
