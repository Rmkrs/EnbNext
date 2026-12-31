using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>00812390 part 1 and the direct grid mapper constructors 00939EE0 / 0093A890.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbShipColorizationWriteTests : IDisposable
{
    private readonly Action<uint, uint, int>? _savedFail = EnbClientGameObject.ReportFailIfTriggered;
    private readonly Action<uint, uint, int>? _savedAssert = EnbClientGameObject.ReportAssertionFailure;
    private readonly List<(uint, int)> _reports = [];

    public EnbShipColorizationWriteTests()
    {
        EnbClientGameObject.ReportFailIfTriggered = (a, _, line) => _reports.Add((a, line));
        EnbClientGameObject.ReportAssertionFailure = (a, _, line) => _reports.Add((a, line));
    }

    public void Dispose()
    {
        EnbClientGameObject.ReportFailIfTriggered = _savedFail;
        EnbClientGameObject.ReportAssertionFailure = _savedAssert;
    }

    private sealed class Plain : EnbRenderObjClass
    {
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => new Plain();
    }

    private static (EnbMeshClass Mesh, EnbVertexMaterialClass?[] Materials) Mesh(params string?[] names)
    {
        var model = new EnbMeshModelClass();
        var materials = names.Select(n => n is null ? null : new EnbVertexMaterialClass { Name = n }).ToArray();
        foreach (var m in materials) model.MaterialInfo.VertexMaterials.Add(m!);
        return (new EnbMeshClass { Model = model }, materials);
    }

    private static EnbStdVector<EnbShipColorizationEntry> Entries(int index0, int index1)
    {
        var entries = new EnbStdVector<EnbShipColorizationEntry>();
        entries.PushBack(new EnbShipColorizationEntry { Index0 = index0, R0 = 0.1f, G0 = 0.2f, B0 = 0.3f, Index1 = index1 });
        return entries;
    }

    private static void Apply(EnbRenderObjClass robj, EnbStdVector<EnbShipColorizationEntry> entries, int region = 0) =>
        EnbShipUtils.ApplyShipColorization(robj, entries, region, 1, new EnbClientAvatarData());

    [Fact]
    public void ARegionNotBelowTheCountReports0x3AA()
    {
        var (mesh, _) = Mesh("~S1");
        Apply(mesh, Entries(0, 0), 1);
        Apply(mesh, new EnbStdVector<EnbShipColorizationEntry>(), 0);
        Apply(mesh, Entries(0, 0), -1);
        Assert.Equal([(0x00BA75F8u, 0x3AA), (0x00BA75F8u, 0x3AA), (0x00BA75F8u, 0x3AA)], _reports);
    }

    [Fact]
    public void AnUnknownIndexAssertsPerHalf()
    {
        var (mesh, _) = Mesh("~S1");
        Apply(mesh, Entries(-3, 0));
        Apply(mesh, Entries(-2, -7));
        Assert.Equal([(0x00B6E944u, 0x3C6), (0x00B6E944u, 0x3E2)], _reports);
    }

    [Fact]
    public void NoMaterialInfoReports0x3ED()
    {
        var plain = new Plain();
        Apply(plain, Entries(-1, -2));
        Assert.Equal([(0x00BA75B4u, 0x3ED)], _reports);
    }

    [Fact]
    public void ANullVertexMaterialReports0x3F5()
    {
        var (mesh, _) = Mesh("hull", null);
        Apply(mesh, Entries(0, -1));
        Assert.Equal([(0x00BA75BCu, 0x3F5)], _reports);
        Assert.Equal(1, mesh.Model!.MaterialInfo.RefCount);
    }

    [Theory]
    [InlineData("~S3")]
    [InlineData("~T1")]
    [InlineData("S1")]
    [InlineData("~S")]
    [InlineData("hull")]
    public void NoColourMaterialLeavesTheModelShared(string name)
    {
        var (mesh, m) = Mesh(name, "~x2");
        var model = mesh.Model!;
        model.AddRef();
        Apply(mesh, Entries(0, -2));
        Assert.Same(model, mesh.Model);
        Assert.Empty(_reports);
        Assert.Equal(1, model.MaterialInfo.RefCount);
        Assert.Equal(1, m[0]!.RefCount);
    }

    [Theory]
    [InlineData("~S1", 0xCF0000u)]
    [InlineData("~s2a", 0xBF0000u)]
    [InlineData("~SK", 0x0F0000u)]
    [InlineData("~sk", 0x0F0000u)]
    public void OneColourMaterialWritesTheUniqueModel(string name, uint shader)
    {
        var (mesh, _) = Mesh(name);
        var model = mesh.Model!;
        model.CurrentMaterial.Shaders[0] = 0x0F0000;
        model.AddRef();
        Apply(mesh, Entries(-1, 3));
        Assert.NotSame(model, mesh.Model);
        Assert.Equal(1, model.RefCount);
        Assert.Equal(0x0F0000u, model.CurrentMaterial.Shaders[0]);
        Assert.Equal(shader, mesh.Model!.CurrentMaterial.Shaders[0]);
        Assert.Empty(_reports);
    }

    [Fact]
    public void OneMaterialTakesS1BeforeS2AndStampsEveryPolygonShader()
    {
        var (mesh, m) = Mesh("~S2");
        var model = mesh.Model!;
        var material = model.CurrentMaterial;
        model.PolygonCount = 2;
        material.PolygonCount = 2;
        material.PolygonShaders[0] = [0x10, 0xFFF00020];
        // Only the scan's flags count: a lone "~S2" material is written with the second half.
        Apply(mesh, Entries(-2, -1));
        Assert.Equal([0xC00010u, 0xFFC00020u], material.PolygonShaders[0].ToArray());
        Assert.Equal(0xC00000u, material.Shaders[0] & 0xF00000u);
        var mapper = Assert.IsType<EnbAxisGridMapperClass>(m[0]!.Mappers[1]);
        Assert.Equal((3u, 1), (mapper.Offset, mapper.RefCount));
        Assert.Equal(1, m[0]!.RefCount);
        Assert.Equal(1, model.MaterialInfo.RefCount);
    }

    [Fact]
    public void ALoneSKMaterialTakesTheColoursArgument()
    {
        var (mesh, m) = Mesh("~sk");
        var data = new EnbClientAvatarData();
        BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0x60), 2f);
        EnbShipUtils.ApplyShipColorization(mesh, Entries(0, 0), 0, 0, data);
        Assert.Equal(new Vector3(2f, 0f, 0f), m[0]!.GetAmbient());
        Assert.Equal(new Vector3(2f, 0f, 0f), m[0]!.GetDiffuse());
        Assert.Null(m[0]!.Mappers[1]);
    }

    private static readonly Vector3 Quarter = new(0.25f, 0.25f, 0.25f);

    [Fact]
    public void OneS2MaterialTakesTheSecondMapperAndStampsThePassShader()
    {
        var (mesh, m) = Mesh("hull", "~s2x");
        var model = mesh.Model!;
        model.CurrentMaterial.Shaders[0] = 0xFFFFFFFF;
        var hullAmbient = m[0]!.GetAmbient();
        Apply(mesh, Entries(-1, 4));
        Assert.Same(model, mesh.Model);
        Assert.Equal(0xFFBFFFFFu, model.CurrentMaterial.Shaders[0]);
        var mapper = Assert.IsType<EnbAxisGridMapperClass>(m[1]!.Mappers[1]);
        Assert.Equal((4u, 2, 1, 1), (mapper.Offset, mapper.Log2Width, mapper.Axis, mapper.RefCount));
        Assert.Equal(Quarter, m[1]!.GetAmbient());
        Assert.Equal(Quarter, m[1]!.GetDiffuse());
        Assert.Null(m[0]!.Mappers[1]);
        Assert.Equal(hullAmbient, m[0]!.GetAmbient());
        Assert.Equal((1, 1, 1), (model.MaterialInfo.RefCount, model.RefCount, m[1]!.RefCount));
        Assert.Empty(_reports);
    }

    [Fact]
    public void S1AndS2WithoutPolygonShadersReport0x460()
    {
        var (mesh, m) = Mesh("~S1", "~S2");
        var model = mesh.Model!;
        model.CurrentMaterial.Shaders[0] = 0x10;
        Apply(mesh, Entries(-1, -2));
        Assert.Equal([(0x00BA78C0u, 0x460)], _reports);
        Assert.Equal(0x10u, model.CurrentMaterial.Shaders[0]);
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), m[0]!.GetDiffuse());
        Assert.Equal(22, m[0]!.Mappers[1]!.GetMapperId());
        Assert.Equal(21, m[1]!.Mappers[1]!.GetMapperId());
        Assert.Equal((1, 1), (m[0]!.Mappers[1]!.RefCount, m[1]!.Mappers[1]!.RefCount));
        Assert.Equal(1, model.RefCount);
    }

    [Fact]
    public void AnSKMaterialTakesTheColoursArgumentAndTheOldMapperIsReleased()
    {
        var (mesh, m) = Mesh("~S1", "~sK");
        var old = new EnbAxisGridMapperClass(0f, 1, 0, 0, 0, 1, 0);
        m[0]!.Mappers[1] = old;
        var data = new EnbClientAvatarData();
        BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0x60), 0.5f);
        BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0x64), 0.75f);
        BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0x68), 1.5f);
        EnbShipUtils.ApplyShipColorization(mesh, Entries(-2, 0), 0, 2, data);
        Assert.Equal(0, old.RefCount);
        Assert.Equal(21, m[0]!.Mappers[1]!.GetMapperId());
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), m[0]!.GetAmbient());
        Assert.Equal(new Vector3(0.5f, 0.75f, 1.5f), m[1]!.GetAmbient());
        Assert.Equal(new Vector3(0.5f, 0.75f, 1.5f), m[1]!.GetDiffuse());
        Assert.Null(m[1]!.Mappers[1]);
        Assert.Equal(0x200000u, mesh.Model!.CurrentMaterial.Shaders[0] & 0xF00000u);
    }

    [Fact]
    public void PolygonShadersTakeTheStageOfTheFirstVertexMaterial()
    {
        var (mesh, m) = Mesh("~S1", "~S2", "hull");
        var model = mesh.Model!;
        var material = model.CurrentMaterial;
        model.PolygonCount = 3;
        model.PolygonIndices = [0, 1, 2, 1, 2, 0, 2, 0, 1];
        material.VertexCount = 3;
        material.PolygonCount = 3;
        for (int v = 0; v < 3; v++) material.SetVertexVertexMaterial(v, m[v], 0);
        material.PolygonShaders[0] = [0xFFF00010, 0x20, 0x30];
        material.Shaders[0] = 0x40;
        Apply(mesh, Entries(-1, 7));
        Assert.Equal([0xFFC00010u, 0xB00020u, 0x30u], material.PolygonShaders[0].ToArray());
        Assert.Equal(0x40u, material.Shaders[0]);
        Assert.Equal((2, 2, 2), (m[0]!.RefCount, m[1]!.RefCount, m[2]!.RefCount));
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheDirectAxisGridConstructorRunsTheGridInit()
    {
        var m = new EnbAxisGridMapperClass(0f, 2, 0, 21, 1, 5, 77);
        Assert.Equal((22, 1u, 1), (m.GetMapperId(), m.Stage, m.Axis));
        Assert.Equal((16u, 5u, 2, 0.25f), (m.Last, m.Offset, m.Log2Width, m.Step));
        Assert.Equal((0, 1, 5u, 0u, 77u), (m.Direction, m.Period, m.Frame, m.Accumulated, m.Time));
        Assert.Equal(1, m.RefCount);
        var c = new EnbAxisGridClassicMapperClass(0f, 4, 0, 0xFF, 2, 0, 9);
        Assert.Equal((21, 0u, 2), (c.GetMapperId(), c.Stage, c.Axis));
        Assert.Equal((256u, 255u, 0.0625f, 255u), (c.Last, c.Offset, c.Step, c.Frame));
        var r = new EnbAxisGridMapperClass(0f, 1, 0, 3, 0, 1, 0);
        Assert.Equal((4u, 3u, 0.5f), (r.Last, r.Offset, r.Step));
    }
}
