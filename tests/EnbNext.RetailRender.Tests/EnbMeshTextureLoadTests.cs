using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMeshTextureLoadTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbW3DAssetManager _assets = new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    public EnbMeshTextureLoadTests() => EnbW3DAssetManager.Instance = _assets;
    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private static byte[] Map(uint id, string name, int nameLength = -1)
    {
        var nameBytes = new byte[nameLength < 0 ? name.Length + 1 : nameLength];
        Encoding.ASCII.GetBytes(name).CopyTo(nameBytes, 0);
        return ByteFile.Container(id, [.. ByteFile.Chunk(0x1A, nameBytes), .. ByteFile.Chunk(0x1B, new byte[8])]);
    }

    [Fact]
    public void ATextureMapFetchesThroughGetTextureAndTheContextKeepsIt()
    {
        var context = new EnbMeshLoadContext();
        var model = new EnbMeshModelClass();
        Assert.Equal(0, EnbLegacyMaterialTests.Load(model, ref context,
            EnbLegacyMaterialTests.Material("A", EnbLegacyMaterialTests.Info(false, 255), Map(0x19, "Hull.tga")),
            EnbLegacyMaterialTests.Material("B", EnbLegacyMaterialTests.Info(true, 9), Map(0x19, "HULL.TGA"))));
        var texture = Assert.IsType<EnbTextureClass>(Assert.Single(context.Textures.Items()));
        Assert.Equal("hull.tga", texture.Name);
        Assert.Same(texture, _assets.Textures().Single());
        // Get_Texture's reference per fetch, the context's once, each fetch released after its entry: the table's and the
        // context's remain, plus the model's material description's (00946CC0).
        Assert.Equal(3, texture.RefCount);
        Assert.Equal((2, 0, 0), (context.MaterialRecords.Count, context.MaterialRecord(0).Texture, context.MaterialRecord(1).Texture));
        Assert.All(context.Shaders.Items(), s => Assert.NotEqual(0u, s & 0x10000));
        // With a texture the diffuse stays (no ambient swap).
        Assert.NotEqual(Vector3.Zero, context.VertexMaterials[0].GetDiffuse());
        Assert.Same(texture, model.CurrentMaterial.Textures[0]);
    }

    [Fact]
    public void ADiffuseMapOnlyLoadsWhenTheDiffuseIsBlack()
    {
        var black = EnbLegacyMaterialTests.Info(false, 255);
        black[0x14] = 0; black[0x15] = 0; black[0x16] = 0;
        var context = new EnbMeshLoadContext();
        Assert.Equal(0, EnbLegacyMaterialTests.Load(new EnbMeshModelClass(), ref context,
            EnbLegacyMaterialTests.Material("A", black, Map(0x1E, "glow.tga")),
            EnbLegacyMaterialTests.Material("B", EnbLegacyMaterialTests.Info(false, 255), Map(0x1E, "skip.tga"))));
        var texture = Assert.IsType<EnbTextureClass>(Assert.Single(context.Textures.Items()));
        Assert.Equal("glow.tga", texture.Name);
        Assert.Equal((0x8441Bu & 0xFFFF633F) | 0x14020, context.Shaders[context.MaterialRecord(0).Shader]);
        Assert.Equal(-1, context.MaterialRecord(1).Texture);
    }

    [Fact]
    public void ATooLongTextureNameReturnsTwo()
    {
        var fresh = new EnbMeshLoadContext();
        Assert.Equal(2, EnbLegacyMaterialTests.Load(new EnbMeshModelClass(), ref fresh,
            EnbLegacyMaterialTests.Material("A", EnbLegacyMaterialTests.Info(false, 255), Map(0x19, "x", 0x200))));
    }
}
