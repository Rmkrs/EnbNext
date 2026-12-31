using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The face texture 007857D0 with 00495FD0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarFaceTextureTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAvatarFaceTextureTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
    }

    private static EnbMeshClass Mesh(string name, EnbTextureClass? texture)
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
        if (texture is not null) model.MaterialInfo.Textures.Add(texture);
        return new EnbMeshClass { Model = model };
    }

    private static EnbClientAvatarObject Make()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 1, null);
    }

    private static EnbTextureClass? Slot0(EnbRenderObjClass head, string name)
    {
        var info = head.GetSubObjectByName(name)!.GetMaterialInfo()!;
        return info.Textures.Count == 0 ? null : info.Textures[0];
    }

    [Fact]
    public void WithoutAHeadObjectItReports()
    {
        var obj = Make();
        obj.SetFaceTexture(3);
        Assert.Equal([0xBBB], _lines);
        Assert.Equal(0, obj.AvatarData.Bytes[0x124 - 0xF8]);
    }

    [Fact]
    public void TheFaceTextureGoesIntoTextureSlotZeroOfEachHeadMesh()
    {
        var obj = Make();
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(obj.AvatarData.Bytes.AsSpan(0x110 - 0xF8), 1);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(obj.AvatarData.Bytes.AsSpan(0x108 - 0xF8), 2);
        var old = EnbW3DAssetManager.Instance!.GetTexture("old.tga", 0, 0, true)!;
        obj.F2B8 = new EnbHLodClass("AFPHEAD00", [Mesh("head0", old), Mesh("head3", old), Mesh("FACE0", old)], 3);
        obj.SetFaceTexture(7);
        Assert.Empty(_lines);
        Assert.Equal(7, obj.AvatarData.Bytes[0x124 - 0xF8]);
        Assert.Equal("afpfacetex07.tga", Slot0(obj.F2B8, "head0")!.Name);
        Assert.Equal("afpfacetex07.tga", Slot0(obj.F2B8, "head3")!.Name);
        Assert.Same(old, Slot0(obj.F2B8, "FACE0"));
    }

    [Fact]
    public void TheSameTextureIsLeftAndASpareSlotIsKept()
    {
        var texture = EnbW3DAssetManager.Instance!.GetTexture("a.tga", 0, 0, true)!;
        var same = Mesh("head0", texture);
        Assert.True(EnbClientAvatarObject.ReplaceMaterialTexture(same, texture, 0));
        Assert.Same(texture, same.GetMaterialInfo()!.Textures[0]);
        // Slot 1 of an info holding one texture lies in the vector's spare capacity: stored there, the count stays 1.
        var spare = Mesh("head1", EnbW3DAssetManager.Instance!.GetTexture("b.tga", 0, 0, true)!);
        Assert.False(EnbClientAvatarObject.ReplaceMaterialTexture(spare, texture, 1));
        Assert.Same(texture, spare.GetMaterialInfo()!.Textures[1]);
        Assert.Single(spare.GetMaterialInfo()!.Textures.Items());
        // No texture ever added: the vector has no block, and retail's read through it faults.
        var empty = Mesh("head2", null);
        Assert.Throws<NullReferenceException>(() => EnbClientAvatarObject.ReplaceMaterialTexture(empty, texture, 1));
        Assert.False(EnbClientAvatarObject.ReplaceMaterialTexture(null, texture, 0));
    }
}
