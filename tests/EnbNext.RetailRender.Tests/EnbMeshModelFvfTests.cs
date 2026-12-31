using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshModelFvfTests
{
    private static EnbMeshModelClass Model(int uvSets = 1)
    {
        var model = new EnbMeshModelClass();
        for (int i = 0; i < uvSets; i++) model.CurrentMaterial.UVArrays[i] = [Vector2.Zero];
        return model;
    }

    [Fact]
    public void SortedModelWithSortingTakesTheSortingFvf()
    {
        var model = Model();
        model.Bits |= EnbMeshModelBits.Sort;
        Assert.Equal(0x252u, EnbMeshModelClass.ComputeFvf(model, true, Dx8, 0));
        Assert.Equal(0x112u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0));
    }

    [Fact]
    public void UvSetsCountUpToTheFirstMissingArray()
    {
        var model = Model(0);
        model.CurrentMaterial.UVArrays[0] = [Vector2.Zero];
        model.CurrentMaterial.UVArrays[1] = [Vector2.Zero];
        model.CurrentMaterial.UVArrays[3] = [Vector2.Zero];
        Assert.Equal(0x200u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0) & 0xF00);
    }

    [Fact]
    public void ColoursAndNormal()
    {
        var model = Model();
        Assert.Equal(0x112u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0));
        model.CurrentMaterial.DiffuseColors = EnbShareBuffer<uint>.MakeZeroed(3);
        Assert.Equal(0x152u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0));
        model.CurrentMaterial.SpecularColors = EnbShareBuffer<uint>.MakeZeroed(3);
        Assert.Equal(0x1D2u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0));
    }

    [Fact]
    public void MapperBitsAskTheMappers_00948620()
    {
        var model = Model();
        model.Bits |= (EnbMeshModelBits)0x2000;
        Assert.Equal(0x102u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0)); // no pass: no normal
        var material = new EnbVertexMaterialClass();
        model.CurrentMaterial.PassCount = 1;
        model.CurrentMaterial.VertexMaterials.Store(0, material);
        Assert.Equal(0x102u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0));
        material.Mappers[3] = new EnbClassicEnvironmentMapperClass(0); // vt+0x1C 00930620: true
        Assert.Equal(0x112u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0));
        // per-vertex materials: the whole-pass one null, +0xD4's entries walked
        model.CurrentMaterial.VertexMaterials.Store(0, null);
        model.CurrentMaterial.VertexCount = 2;
        Assert.Equal(0x102u, EnbMeshModelClass.ComputeFvf(model, false, Dx8, 0));
        // the device, caps +0xDF and DAT_00BB965C above 1 decide alone
        var npatch = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        npatch.Caps!.NPatches = true;
        Assert.Equal(0x112u, EnbMeshModelClass.ComputeFvf(model, false, npatch, 2));
        Assert.Equal(0x102u, EnbMeshModelClass.ComputeFvf(model, false, npatch, 1));
    }

    private static readonly EnbDX8Wrapper Dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };
}
