using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>0077B870's weight normalisations, 00781410 / 00781570 and the body scale 00780AF0 with 004C1780.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectWeightTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbReadFiles _read = new();
    private readonly List<int> _lines = [];

    public EnbAvatarObjectWeightTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbReadFiles.Looks = null;
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        _read.Dispose();
    }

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

    private static void Write(EnbClientAvatarObject obj, int dataOffset, params float[] values)
    {
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteSingleLittleEndian(obj.AvatarData.Bytes.AsSpan(dataOffset + i * 4), values[i]);
    }

    private static float Read(EnbClientAvatarObject obj, int dataOffset, int i)
        => BinaryPrimitives.ReadSingleLittleEndian(obj.AvatarData.Bytes.AsSpan(dataOffset + i * 4));

    [Fact]
    public void TheWeightsAreDividedByTheirSum()
    {
        var obj = Make();
        Write(obj, 0x1A4 - 0xF8, 0.5f, 0.5f, 1f, 0f, 0f);
        obj.NormaliseWeights(0x1A4 - 0xF8, 0x2D5);
        Assert.Empty(_lines);
        Assert.Equal([0.25f, 0.25f, 0.5f, 0f, 0f], Enumerable.Range(0, 5).Select(i => Read(obj, 0x1A4 - 0xF8, i)));
    }

    [Fact]
    public void AWeightOutsideZeroToOneAssertsAndIsStillSummed()
    {
        var obj = Make();
        Write(obj, 0x1B8 - 0xF8, -0.5f, 1.5f, 0f, 0f, 0f);
        obj.NormaliseWeights(0x1B8 - 0xF8, 0x2EC);
        Assert.Equal([0x2EC, 0x2EC], _lines);
        Assert.Equal(-0.5f, Read(obj, 0x1B8 - 0xF8, 0));
        Write(obj, 0x1B8 - 0xF8, 0f, 0f, 0f, 0f, 0f);
        obj.NormaliseWeights(0x1B8 - 0xF8, 0x2EC);
        Assert.Equal(0f, Read(obj, 0x1B8 - 0xF8, 0));
    }

    [Fact]
    public void TheBlendStepsTowardTheTargets()
    {
        var obj = Make();
        Write(obj, 0x1A4 - 0xF8, 0f, 0.5f, 0.25f, 0f, 0f);
        float[] current = [1f, 0.50005f, 0.25f, 0f, 0f];
        Assert.True(obj.BlendWeights(current, 0x1A4 - 0xF8, 0, 2));
        Assert.Equal(0.5625f, current[0]);
        Assert.Equal(0.5f, current[1]);
        Assert.False(obj.BlendWeights(current, 0x1A4 - 0xF8, 1, 2));
        Assert.Equal(0f, current[0]);
    }

    [Fact]
    public void WithoutABodyOrAHeadTheBlendsReport()
    {
        var obj = Make();
        obj.F29C = 1;
        obj.F29D = 1;
        obj.BlendHeadWeights(1, 0);
        Assert.Equal(0, obj.F29D);
        Assert.Equal(1, obj.F29C);
        obj.F29D = 1;
        obj.BlendBodyWeights(1, 0);
        Assert.Equal(0, obj.F29C);
        Assert.Equal(0, obj.F29D);
        Assert.Equal([0x5D2, 0x5A3], _lines);
    }

    [Fact]
    public void TheBodyPartsAreResetFromTheSourceAndScaled()
    {
        var obj = Make();
        var source = new EnbHLodClass("AMTBODY0000", [Mesh("ARM0"), Mesh("PANT4"), Mesh("HAND0")], 3);
        obj.F2B4 = source;
        obj.F2BC = source.Clone();
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(obj.F2BC, true);
        obj.F274[2] = 2f;
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse("[male_terran_morph]\nshort_fat=1,2,3\n");
        obj.ScaleBody();
        obj.ScaleBody();
        Assert.Empty(_lines);
        // scale (2, 4, 6) goes to the mesh as (y, z, x)
        var arm = obj.F2BC!.GetSubObjectByName("ARM0")!;
        Assert.Equal([new(-4f, -6f, 0f), new(4f, 0f, 0f), new(0f, 6f, 2f)], ((EnbMeshClass)arm).Model!.Positions.ToArray());
        var hand = obj.F2BC.GetSubObjectByName("HAND0")!;
        Assert.Equal(new Vector3(-1f, -1f, 0f), ((EnbMeshClass)hand).Model!.Positions![0]);
        Assert.Equal(new Vector3(1f, 2f, 3f), obj.AvatarData.GetBodyMorphScale(2));
        Assert.Equal(new Vector3(1f, 1f, 1f), obj.AvatarData.GetBodyMorphScale(3));
    }

    [Fact]
    public void ZeroBodyWeightsAreABadScale()
    {
        var obj = Make();
        var source = new EnbHLodClass("AMTBODY0000", [Mesh("ARM0")], 1);
        obj.F2B4 = source;
        obj.F2BC = source.Clone();
        obj.ScaleBody();
        Assert.Equal([0x52A], _lines);
        obj.F2BC = null;
        obj.ScaleBody();
        Assert.Equal([0x52A, 0x521], _lines);
    }
}
