using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbLegacyMaterialTests
{
    internal static byte[] Info(bool blended, byte red)
    {
        var info = new byte[0x2C];
        info[0] = blended ? (byte)1 : (byte)0;
        info[0x04] = red;
        info[0x14] = 255; info[0x15] = 255; info[0x16] = 255;
        info[0x10] = 51;
        BitConverter.GetBytes(0.5f).CopyTo(info, 0x1C);
        BitConverter.GetBytes(1f).CopyTo(info, 0x20);
        return info;
    }

    internal static byte[] Material(string name, byte[] info, params byte[][] extra)
        => ByteFile.Container(0x16, [.. ByteFile.Chunk(0x17, [.. Encoding.ASCII.GetBytes(name), 0]), .. ByteFile.Chunk(0x18, info), .. extra.SelectMany(e => e)]);

    internal static int Load(EnbMeshModelClass model, ref EnbMeshLoadContext context, params byte[][] materials)
    {
        context.MaterialCount = materials.Length;
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x15, [.. materials.SelectMany(m => m)])));
        Assert.True(loader.OpenChunk());
        return model.ReadLegacyMaterials(loader, ref context);
    }

    [Fact]
    public void EqualMaterialsShareAndADifferentOneAdds()
    {
        var model = new EnbMeshModelClass();
        var context = new EnbMeshLoadContext();
        Assert.Equal(0, Load(model, ref context, Material("A", Info(false, 255)), Material("B", Info(false, 255)), Material("C", Info(true, 128))));
        Assert.Equal(2, context.VertexMaterials.Count);
        Assert.Equal([0x8441Bu, (0x8441Bu & 0xFFFFBFB7) | 0x80A0], context.Shaders.Items());
        Assert.Equal(new[] { (0, 0), (0, 0), (1, 1) }, Enumerable.Range(0, 3).Select(i => (context.MaterialRecord(i).VertexMaterial, context.MaterialRecord(i).Shader)));
        Assert.Equal(3, context.MaterialRecords.Count);
        for (int i = 0; i < 3; i++) Assert.Equal(-1, context.MaterialRecord(i).Texture);
        Assert.True((model.Bits & EnbMeshModelBits.Sort) != 0);
        var first = context.VertexMaterials[0];
        Assert.Equal("A", first.Name);
        Assert.Equal(EnbVertexMaterialClass.ConvertColor([255, 0, 0]) * EnbVertexMaterialClass.ConvertColor([255, 255, 255]), first.GetAmbient());
        Assert.Equal(Vector3.Zero, first.GetDiffuse());
        Assert.Equal(0.5f, first.Material.Power);
        Assert.Equal(1f, first.GetOpacity());
        Assert.Same(first, model.CurrentMaterial.VertexMaterials[0]);
        Assert.Equal(0x8441Bu, model.CurrentMaterial.Shaders[0]);
    }

    [Fact]
    public void AMissingNameChunkReturnsTwo()
    {
        var material = ByteFile.Container(0x16, ByteFile.Chunk(0x18, Info(false, 255)));
        var fresh = new EnbMeshLoadContext();
        Assert.Equal(2, Load(new EnbMeshModelClass(), ref fresh, material));
    }

    private static (EnbMeshModelClass Model, EnbMeshLoadContext Context) ThreeMaterials()
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(2, 4, 1);
        model.PolygonIndices = [0, 1, 2, 1, 2, 3];
        var context = new EnbMeshLoadContext();
        Assert.Equal(0, Load(model, ref context, Material("A", Info(false, 255)), Material("B", Info(false, 255)), Material("C", Info(true, 128))));
        return (model, context);
    }

    private static EnbChunkLoadClass Ids(params byte[] payload)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x21, payload)));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    [Fact]
    public void TriangleIdsSetShadersAndVertexMaterials()
    {
        var (model, context) = ThreeMaterials();
        Assert.Equal(0, model.ReadLegacyTriangleMaterials(Ids(0, 0, 2, 0), ref context));
        var material = model.CurrentMaterial;
        Assert.Equal(new[] { context.Shaders[0], context.Shaders[1] }, material.PolygonShaders[0].ToArray());
        var vm = context.VertexMaterials;
        Assert.Equal(new EnbVertexMaterialClass?[] { vm[0], vm[1], vm[1], vm[1] }, material.PolygonVertexMaterials[0].Items());
        Assert.True(material.PolygonTextures[0].IsNull);
        Assert.Null(material.Textures[0]);
    }

    [Fact]
    public void OneMaterialReadsNothing()
    {
        var (model, context) = ThreeMaterials();
        context.MaterialCount = 1;
        Assert.Equal(0, model.ReadLegacyTriangleMaterials(Ids(), ref context));
        Assert.True(model.CurrentMaterial.PolygonShaders[0].IsNull);
    }

    [Fact]
    public void AShortIdReturnsTwo()
    {
        var (model, context) = ThreeMaterials();
        Assert.Equal(2, model.ReadLegacyTriangleMaterials(Ids(0, 0, 2), ref context));
    }

    [Fact]
    public void CloseChunkResultIsIgnored()
    {
        // 009BB260 discards each 009D4370 result: the loop only stops on an open or id failure, and every chunk it
        // opened is closed again.
        var model = new EnbMeshModelClass();
        var context = new EnbMeshLoadContext { MaterialCount = 2 };
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x15, [.. Material("A", Info(false, 255), ByteFile.Chunk(0x77, 1, 2)), .. Material("B", Info(true, 9))])));
        Assert.True(loader.OpenChunk());
        Assert.Equal(0, model.ReadLegacyMaterials(loader, ref context));
        Assert.Equal(1, loader.CurChunkDepth());
        Assert.Equal(2, context.MaterialRecords.Count);
    }
}
