namespace EnbNext.RetailRender.Tests;

/// <summary>MaterialInfoClass's two DynamicVectorClass vectors (ctor 00951A90, add 007B45D0 / 00951D50, Resize 00952C30 /
/// 00952E90, Clear 009529C0 / 00952A10, reset 00951E20, destructor 00951AE0).</summary>
[Collection("RetailRenderStatics")] // one of them counts the blocks of the whole heap
public sealed class EnbMaterialInfoVectorTests
{
    [Fact]
    public void ANewInfoHasNoBlockAndGrowthTen()
    {
        var info = new EnbMaterialInfoClass();
        Assert.Equal((0, 0, 10, true, false), (info.VertexMaterials.VectorMax, info.VertexMaterials.Count,
            info.VertexMaterials.GrowthStep, info.VertexMaterials.IsValid, info.VertexMaterials.IsAllocated));
        Assert.False(info.VertexMaterials.HasBlock);
        Assert.Equal((0, 0, 10, true, false), (info.Textures.VectorMax, info.Textures.Count, info.Textures.GrowthStep,
            info.Textures.IsValid, info.Textures.IsAllocated));
        Assert.False(info.Textures.HasBlock);
    }

    [Fact]
    public void TheFirstAppendMakesABlockOfTenWhoseSpareSlotsReadZeroAndKeepStores()
    {
        var info = new EnbMaterialInfoClass();
        var a = EnbMaterialInfoClassTests.Tex("a.tga");
        var b = EnbMaterialInfoClassTests.Tex("b.tga");
        int refs = a.RefCount;
        Assert.Equal(0, info.AddTexture(a));
        Assert.Equal(refs + 1, a.RefCount);
        Assert.Equal(1, info.Textures.Count);
        Assert.Equal(10, info.Textures.VectorMax);
        Assert.True(info.Textures.IsAllocated);
        Assert.Null(info.Textures[1]);
        info.Textures.Store(1, b);
        Assert.Same(b, info.Textures[1]);
        Assert.Equal(1, info.Textures.Count);
        Assert.Same(a, Assert.Single(info.Textures.Items()));
    }

    [Fact]
    public void AFullVectorGrowsByTenKeepingItsEntries()
    {
        var info = new EnbMaterialInfoClass();
        var made = new EnbVertexMaterialClass[11];
        for (int i = 0; i < made.Length; i++)
        {
            made[i] = new EnbVertexMaterialClass();
            Assert.True(info.VertexMaterials.Add(made[i]));
        }
        Assert.Equal(20, info.VertexMaterials.VectorMax);
        Assert.Equal(11, info.VertexMaterials.Count);
        for (int i = 0; i < made.Length; i++) Assert.Same(made[i], info.VertexMaterials[i]);
    }

    [Fact]
    public void AFullVectorOverABlockItDoesNotOwnRefusesTheAppend()
    {
        var info = new EnbMaterialInfoClass();
        var kept = EnbMaterialInfoClassTests.Tex("kept.tga");
        var v = info.Textures;
        v.GrowthStep = 1;
        Assert.True(v.Add(kept));
        v.GrowthStep = 10;
        v.IsAllocated = false;
        var refused = EnbMaterialInfoClassTests.Tex("refused.tga");
        int refs = refused.RefCount;
        Assert.Equal(1, info.AddTexture(refused));
        Assert.Equal(refs + 1, refused.RefCount);
        Assert.Equal(1, v.Count);
        Assert.Equal(1, v.VectorMax);
        Assert.Same(kept, v[0]);
    }

    [Fact]
    public void AFullVectorWithGrowthZeroRefusesTheAppend()
    {
        var info = new EnbMaterialInfoClass();
        info.VertexMaterials.GrowthStep = 0;
        Assert.False(info.VertexMaterials.Add(new EnbVertexMaterialClass()));
        Assert.Equal(0, info.VertexMaterials.Count);
        Assert.False(info.VertexMaterials.HasBlock);
    }

    [Fact]
    public void ResetReleasesEmptiesAndKeepsTheCapacityWithAZeroedBlock()
    {
        var info = new EnbMaterialInfoClass();
        var a = EnbMaterialInfoClassTests.Tex("a.tga");
        info.AddTexture(a);
        info.Textures.Store(1, EnbMaterialInfoClassTests.Tex("spare.tga"));
        var vm = new EnbVertexMaterialClass();
        info.VertexMaterials.Add(vm);
        int refs = a.RefCount;
        info.Reset();
        Assert.Equal(refs - 1, a.RefCount);
        Assert.Equal(0, info.Textures.Count);
        Assert.Equal(10, info.Textures.VectorMax);
        Assert.True(info.Textures.IsAllocated);
        Assert.Null(info.Textures[0]);
        Assert.Null(info.Textures[1]);
        Assert.Equal(0, info.VertexMaterials.Count);
        Assert.Equal(10, info.VertexMaterials.VectorMax);
        Assert.Null(info.VertexMaterials[0]);
    }

    [Fact]
    public void TheCopyAppendsCopiesAndReferencedTexturesButNotTheSpareSlots()
    {
        var info = new EnbMaterialInfoClass();
        var a = EnbMaterialInfoClassTests.Tex("a.tga");
        info.AddTexture(a);
        info.Textures.Store(1, EnbMaterialInfoClassTests.Tex("spare.tga"));
        info.VertexMaterials.Add(new EnbVertexMaterialClass());
        var copy = EnbMaterialInfoClass.CopyFrom(info);
        Assert.Same(a, Assert.Single(copy.Textures.Items()));
        Assert.Null(copy.Textures[1]);
        Assert.Equal(10, copy.Textures.VectorMax);
        Assert.NotSame(info.VertexMaterials[0], Assert.Single(copy.VertexMaterials.Items()));
    }

    [Fact]
    public unsafe void TheDestructorFreesBothBlocks()
    {
        var texture = EnbMaterialInfoClassTests.Tex();
        var heap = EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator();
        var before = (heap->GetUsedBlocks(), heap->GetUsedBytes(), texture.RefCount);
        var material = new EnbVertexMaterialClass();
        var info = new EnbMaterialInfoClass();
        info.AddTexture(texture);
        info.VertexMaterials.Add(material);
        Assert.Equal(before.Item1 + 4, heap->GetUsedBlocks()); // the material, the info and its two vectors
        info.ReleaseRef(); // the info is gone with it: nothing may be read in it
        Assert.Equal(before, (heap->GetUsedBlocks(), heap->GetUsedBytes(), texture.RefCount));
        Assert.Equal(0, material.RefCount); // the vector took the reference it was made with
    }
}
