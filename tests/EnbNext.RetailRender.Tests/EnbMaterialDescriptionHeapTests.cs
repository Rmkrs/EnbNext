using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The material info 00951A90 and the material description 009461A0 on the retail heap with their arrays: what is shared by
/// count, what is copied, and that nothing stays behind (blocks, bytes of the heap, handles of managed objects).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMaterialDescriptionHeapTests
{
    private static unsafe (uint Blocks, uint Bytes, int Handles, int Live) Heap()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->GetUsedBlocks(), heap->GetUsedBytes(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread);
    }

    private static EnbMaterialDescription Full(EnbTextureClass texture, EnbVertexMaterialClass material)
    {
        var d = new EnbMaterialDescription();
        d.Reset(2, 3, 2);
        d.InstallUVArray(0, 0, [new(0, 1), new(1, 0), new(1, 1)], 3);
        d.InstallUVArray(1, 1, [new(5, 1), new(1, 0), new(1, 1)], 3);
        d.GetColourArray(0, true).Span.Fill(0xFF102030);
        d.GetColourArray(1, true).Span.Fill(0xFF405060);
        for (int p = 0; p < 4; p++)
        {
            d.SetVertexMaterial(material, p);
            d.SetVertexVertexMaterial(2, material, p);
            d.SetPolygonShader(1, 7, p);
            d.SetTexture(texture, p, 0);
            d.SetTexture(texture, p, 1);
            d.SetPolygonTexture(1, texture, p, 0);
            d.SetPolygonTexture(0, texture, p, 1);
        }
        return d;
    }

    [Fact]
    public void ADescriptionGivesBackEverythingItHolds()
    {
        var texture = TestTextures.Make();
        var material = new EnbVertexMaterialClass();
        var before = Heap();
        var d = Full(texture, material);
        // The description, two UV sets, two colour arrays, and 4 + 4 + 8 arrays of the passes.
        Assert.Equal(before.Live + 21, EnbMaterialBlocks.LiveOfThread);
        Assert.Equal((17, 9), (texture.RefCount, material.RefCount));
        d.Free();
        Assert.Equal(before.Live + 1, EnbMaterialBlocks.LiveOfThread);
        Assert.Equal((1, 1), (texture.RefCount, material.RefCount));
        Assert.True(d.IsEmpty());
        d.Destroy();
        Assert.Equal(before, Heap());
    }

    [Fact]
    public void ACopySharesTheVertexArraysAndCopiesThePolygonArrays()
    {
        var texture = TestTextures.Make();
        var material = new EnbVertexMaterialClass();
        var before = Heap();
        var source = Full(texture, material);
        var copy = EnbMaterialDescription.CopyFrom(source);
        Assert.True(copy.DiffuseColors == source.DiffuseColors && copy.SpecularColors == source.SpecularColors);
        Assert.True(copy.UVArrays[0] == source.UVArrays[0] && copy.UVArrays[1] == source.UVArrays[1]);
        Assert.Equal((2, 2), (source.DiffuseColors.RefCount, source.UVArrays[1].RefCount));
        Assert.True(copy.PolygonShaders[3] != source.PolygonShaders[3]);
        Assert.Equal([0u, 7u], copy.PolygonShaders[3].ToArray());
        Assert.True(copy.PolygonTextures[4] != source.PolygonTextures[4]);
        Assert.Same(texture, copy.PolygonTextures[4][1]);
        Assert.Null(copy.PolygonTextures[4][0]);
        Assert.Equal((33, 17), (texture.RefCount, material.RefCount));
        copy.Assign(copy);
        copy.Assign(source); // over what it holds
        Assert.Equal((33, 17, 2), (texture.RefCount, material.RefCount, source.SpecularColors.RefCount));
        source.Destroy();
        Assert.Equal((1, 0xFF102030u), (copy.DiffuseColors.RefCount, copy.DiffuseColors[2]));
        copy.Destroy();
        Assert.Equal(before, Heap());
        Assert.Equal((1, 1), (texture.RefCount, material.RefCount));
    }

    [Fact]
    public void AColourArrayIsCopiedOnlyWhileItIsShared()
    {
        var source = new EnbMaterialDescription();
        source.Reset(1, 2, 1);
        source.GetColourArray(0, true).Span.Fill(5);
        var own = source.DiffuseColors;
        source.MakeColourArrayUnique(0);
        source.MakeColourArrayUnique(1);
        Assert.True(own == source.DiffuseColors);
        Assert.True(source.SpecularColors.IsNull);
        var copy = EnbMaterialDescription.CopyFrom(source);
        copy.MakeColourArrayUnique(0);
        Assert.True(own != copy.DiffuseColors);
        copy.DiffuseColors[1] = 9;
        Assert.Equal([5u, 5u], own.ToArray());
        Assert.Equal((1, 1), (own.RefCount, copy.DiffuseColors.RefCount));
        copy.Destroy();
        source.Destroy();
    }

    [Fact]
    public void TheAlternateSharesWithBothSidesAndLeavesNothing()
    {
        var texture = TestTextures.Make();
        var material = new EnbVertexMaterialClass();
        var before = Heap();
        var source = Full(texture, material);
        var overrides = new EnbMaterialDescription();
        overrides.InstallUVArray(0, 0, [new(9, 9)], 1);
        var alternate = new EnbMaterialDescription();
        alternate.InitAlternate(source, overrides);
        Assert.Equal((2, 2, 2), (overrides.UVArrays[0].RefCount, source.PolygonShaders[0].RefCount, source.PolygonTextures[7].RefCount));
        Assert.Equal((0, 1), (alternate.UVSetIndex[0], alternate.UVSetIndex[3]));
        Assert.True(alternate.UVArrays[1] == source.UVArrays[1]);
        overrides.Destroy();
        source.Destroy();
        alternate.Destroy();
        Assert.Equal(before, Heap());
        Assert.Equal((1, 1), (texture.RefCount, material.RefCount));
    }

    [Fact]
    public void AnEntryInTheSlackKeepsItsCountButNoHandle()
    {
        var material = new EnbVertexMaterialClass();
        var before = Heap();
        var array = new EnbRefPointerArray<EnbVertexMaterialClass>(1);
        array.Set(0, material);
        array.StoreInBlock(2, material);
        array.StoreInBlock(3, material); // past the block of three
        Assert.Equal(4, material.RefCount);
        array.ReleaseRef();
        Assert.Equal(3, material.RefCount); // retail's release loop ends at the length
        Assert.Equal(before, Heap());
    }

    [Fact]
    public void AnInfoGrowsByTenAndForgetsItsSpareSlotsWithoutARelease()
    {
        var textures = new EnbTextureClass[12];
        for (int i = 0; i < textures.Length; i++) textures[i] = TestTextures.Make();
        var before = Heap();
        var info = new EnbMaterialInfoClass();
        for (int i = 0; i < 11; i++) Assert.Equal(i, info.AddTexture(textures[i]));
        Assert.Equal((11, 20), (info.Textures.Count, info.Textures.VectorMax));
        for (int i = 0; i < 11; i++) Assert.Same(textures[i], info.Textures[i]);
        Assert.Null(info.Textures[19]);
        textures[11].AddRef();
        info.Textures.Store(15, textures[11]); // 00495FD0 on a spare slot
        info.Reset();
        Assert.Equal((0, 20), (info.Textures.Count, info.Textures.VectorMax));
        Assert.Null(info.Textures[15]);
        Assert.Equal(2, textures[11].RefCount);
        Assert.All(textures[..11], t => Assert.Equal(1, t.RefCount));
        info.AddTexture(textures[0]);
        info.Textures.Store(1, textures[1]);
        info.AddTexture(textures[2]); // over the spare slot
        Assert.Same(textures[2], info.Textures[1]);
        Assert.Equal((2, 1, 2), (textures[0].RefCount, textures[1].RefCount, textures[2].RefCount));
        info.ReleaseRef();
        Assert.Equal(before, Heap());
        Assert.Equal((1, 1), (textures[0].RefCount, textures[2].RefCount));
    }

    [Fact]
    public void ARefusedTextureLeavesNoHandle()
    {
        var texture = TestTextures.Make();
        var before = Heap();
        var info = new EnbMaterialInfoClass();
        info.Textures.GrowthStep = 0;
        Assert.Equal(0, info.AddTexture(texture));
        Assert.Equal((0, 2, false), (info.Textures.Count, texture.RefCount, info.Textures.HasBlock));
        info.ReleaseRef();
        Assert.Equal(before, Heap());
    }

    [Fact]
    public void ARoundTakesNoManagedMemory()
    {
        var texture = TestTextures.Make();
        var material = new EnbVertexMaterialClass();
        Vector2[] uv = [new(0, 1), new(1, 0), new(1, 1)];
        void Round()
        {
            var info = new EnbMaterialInfoClass();
            info.AddTexture(texture);
            material.AddRef();
            info.VertexMaterials.Add(material);
            var d = new EnbMaterialDescription();
            d.Reset(2, 3, 1);
            d.InstallUVArray(0, 0, uv, 3);
            d.GetColourArray(0, true).Span.Fill(1);
            d.SetPolygonTexture(1, texture, 0, 0);
            d.SetVertexVertexMaterial(1, material, 0);
            d.SetPolygonShader(1, 3, 0);
            var copy = EnbMaterialDescription.CopyFrom(d);
            copy.MakeColourArrayUnique(0);
            d.Destroy();
            copy.Destroy();
            info.ReleaseRef();
        }
        Round();
        var heap = Heap();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => Round());
        Assert.Equal(heap, Heap());
    }

    [InstalledRetailFact]
    public void TheTextureTableGivesItsReferencesBack()
    {
        var manager = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
        for (int i = 0; i < 30; i++) manager.GetTexture("t" + i + ".tga", 0, 0, false)!.ReleaseRef();
        manager.ReleaseUnusedTextures();
        int handles = EnbManagedHandles.Live;
        var textures = new EnbTextureClass[30];
        for (int i = 0; i < 30; i++) textures[i] = manager.GetTexture("t" + i + ".tga", 0, 0, false)!;
        Assert.Equal(handles + 30, EnbManagedHandles.Live);
        for (int i = 0; i < 30; i++)
        {
            var found = manager.GetTexture("T" + i + ".tga", 0, 0, false)!;
            Assert.Same(textures[i], found);
            found.ReleaseRef();
        }
        foreach (var texture in textures) texture.ReleaseRef();
        manager.ReleaseUnusedTextures();
        Assert.Equal(handles, EnbManagedHandles.Live);
        Assert.All(textures, t => Assert.True(t.Freed));
    }
}
