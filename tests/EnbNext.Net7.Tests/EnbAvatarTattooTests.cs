using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Avatar_SetTattooAndRefreshHeadResources 007859F0 (thunk 004039AE).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarTattooTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAvatarTattooTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
    }

    private static EnbMeshClass Mesh(string name, params EnbTextureClass[] textures)
    {
        var model = new EnbMeshModelClass
        {
            Name = name,
            VertexCount = 3,
            PolygonCount = 1,
            PolygonIndices = [0, 1, 2],
            Positions = [new(-1f, -1f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)],
            Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
        foreach (var texture in textures) model.MaterialInfo.Textures.Add(texture);
        return new EnbMeshClass { Model = model };
    }

    private static EnbClientAvatarObject Make()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 1, null);
    }

    [Fact]
    public void WithoutAHeadObjectItReports()
    {
        var obj = Make();
        obj.SetTattooAndRefreshHeadResources(4);
        Assert.Equal([0xBD6], _lines);
        Assert.Equal(0, obj.AvatarData.Bytes[0x125 - 0xF8]);
    }

    [Fact]
    public void TheTattooGoesIntoTextureSlotOneClamped()
    {
        var obj = Make();
        var face = EnbW3DAssetManager.Instance!.GetTexture("face.tga", 0, 0, true)!;
        var old = EnbW3DAssetManager.Instance!.GetTexture("old.tga", 0, 0, true)!;
        obj.F2B8 = new EnbHLodClass("AMTHEAD00", [Mesh("HEAD0", face, old), Mesh("HEAD4", face), Mesh("head9", face, old)], 3);
        obj.SetTattooAndRefreshHeadResources(5);
        Assert.Empty(_lines);
        Assert.Equal(5, obj.AvatarData.Bytes[0x125 - 0xF8]);
        var slots = obj.F2B8.GetSubObjectByName("HEAD0")!.GetMaterialInfo()!.Textures;
        Assert.Same(face, slots[0]);
        Assert.Equal("atattoo05.tga", slots[1].Name);
        Assert.Equal(1, slots[1].AddressU);
        Assert.Equal(1, slots[1].AddressV);
        // HEAD4 holds one texture: the tattoo goes into slot 1 of the vector's spare capacity, the count stays 1.
        var one = obj.F2B8.GetSubObjectByName("HEAD4")!.GetMaterialInfo()!.Textures;
        Assert.Single(one.Items());
        Assert.Same(slots[1], one[1]);
        Assert.Same(old, obj.F2B8.GetSubObjectByName("head9")!.GetMaterialInfo()!.Textures[1]);
    }
}
