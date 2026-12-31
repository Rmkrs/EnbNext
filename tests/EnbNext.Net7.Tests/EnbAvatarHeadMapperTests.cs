using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The head texture mapper 00785C00 with the LinearOffset mapper 009329F0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarHeadMapperTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAvatarHeadMapperTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static EnbMeshClass Mesh(string name)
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
        return new EnbMeshClass { Model = model };
    }

    private static EnbClientAvatarObject Make()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 1, null);
    }

    private static byte[] Values(float x, float y, float z)
    {
        var bytes = new byte[12];
        BinaryPrimitives.WriteSingleLittleEndian(bytes, x);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(4), y);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(8), z);
        return bytes;
    }

    private static EnbVertexMaterialClass Material(EnbRenderObjClass head, string name)
        => head.GetSubObjectByName(name)!.GetMaterialInfo()!.VertexMaterials[0];

    [Fact]
    public void WithoutAHeadObjectItReports()
    {
        var obj = Make();
        obj.SetHeadMapper(Values(1f, 2f, 3f));
        Assert.Equal([0xBF6], _lines);
        Assert.Equal(new byte[12], obj.AvatarData.Bytes.AsSpan(0x128 - 0xF8, 12).ToArray());
    }

    [Fact]
    public void EachHeadMeshGetsALinearOffsetMapperOnStageOne()
    {
        var obj = Make();
        obj.F2B8 = new EnbHLodClass("AMTHEAD00", [Mesh("HEAD0"), Mesh("HEAD2"), Mesh("FACE0")], 3);
        var values = Values(0.25f, 0.75f, 2f);
        obj.SetHeadMapper(values);
        Assert.Empty(_lines);
        Assert.Equal(values, obj.AvatarData.Bytes.AsSpan(0x128 - 0xF8, 12).ToArray());
        var material = Material(obj.F2B8, "HEAD2");
        Assert.True(material.Dirty);
        Assert.Null(material.Mappers[0]);
        var mapper = Assert.IsType<EnbLinearOffsetMapperClass>(material.Mappers[1]);
        Assert.Equal(1u, mapper.Stage);
        Assert.Equal((2f, 2f), (mapper.UScale, mapper.VScale));
        Assert.Equal((0f, -1f), (mapper.UOffset, mapper.VOffset));
        Assert.Equal((0f, -1f), (mapper.UCurrent, mapper.VCurrent));
        Assert.Equal((0f, 0f), (mapper.UPerMs, mapper.VPerMs));
        Assert.True(mapper.ClampFix);
        Assert.Null(Material(obj.F2B8, "FACE0").Mappers[1]);
        obj.SetHeadMapper(values);
        Assert.NotSame(mapper, Material(obj.F2B8, "HEAD2").Mappers[1]);
    }

    [Theory]
    [InlineData(0.1f, 0.5f)]
    [InlineData(100f, 16f)]
    [InlineData(float.NaN, 0.5f)]
    [InlineData(16f, 16f)]
    public void TheScaleIsClampedToHalfAndSixteen(float z, float clamped)
    {
        var obj = Make();
        obj.F2B8 = new EnbHLodClass("AMTHEAD00", [Mesh("HEAD0")], 1);
        obj.SetHeadMapper(Values(1f, 1f, z));
        var mapper = (EnbLinearOffsetMapperClass)Material(obj.F2B8, "HEAD0").Mappers[1]!;
        Assert.Equal(clamped, mapper.UScale);
        float scale = 1f / clamped;
        float offset = scale * 0.5f;
        Assert.Equal(-((1f - offset) / scale), mapper.UOffset);
    }
}
