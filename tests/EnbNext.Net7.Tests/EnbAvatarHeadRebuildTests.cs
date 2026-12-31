using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Avatar_RebuildHeadAppearanceResources (0040D1A2 -> 0077F750) and the eye colours 007804A0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarHeadRebuildTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly List<int> _lines = [];

    public EnbAvatarHeadRebuildTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private static EnbMeshClass Mesh(string name, int materials = 1)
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
        for (int i = 0; i < materials; i++) model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
        return new EnbMeshClass { Model = model };
    }

    private sealed class Body : EnbRenderObjClass
    {
        public readonly List<string> Log = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Body();
        public override string? GetName() => "BODY";
        public override int GetBoneIndex(ReadOnlySpan<char> bone) => bone.ToString() == "K_HEAD" ? 7 : 1;
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            Log.Add("add " + obj.GetName() + " " + bone);
            return true;
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            Log.Add("remove " + obj.GetName());
            return 1;
        }
    }

    private static EnbClientAvatarObject Make(int npc)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[8] = (byte)npc;
        return new EnbClientAvatarObject(data, 0, 1, null);
    }

    [Fact]
    public void WithoutAHeadOrABodyItReportsAndReturns()
    {
        var obj = Make(1);
        obj.F2B0 = new EnbHLodClass("AMTHEAD00", [Mesh("FACE0")], 1);
        obj.RebuildHeadAppearanceResources();
        Assert.Null(obj.F2B8);
        Assert.Equal([0x3BD], _lines);
    }

    [Fact]
    public void ANpcHeadIsClonedAtItsLowestLevelOntoKHead()
    {
        var obj = Make(1);
        var head = new EnbHLodClass("AMTHEAD00", [Mesh("FACE0"), Mesh("FACE1")], 2);
        var body = new Body();
        obj.F2B0 = head;
        obj.F2BC = body;
        obj.RebuildHeadAppearanceResources();
        var first = Assert.IsType<EnbHLodClass>(obj.F2B8);
        Assert.NotSame(head, first);
        Assert.Equal(1, first.CurrentLod);
        Assert.Equal(["add AMTHEAD00 7"], body.Log);
        obj.RebuildHeadAppearanceResources();
        Assert.Equal(["add AMTHEAD00 7", "remove AMTHEAD00", "add AMTHEAD00 7"], body.Log);
        Assert.NotSame(first, obj.F2B8);
        Assert.True(first.Freed);
        Assert.Empty(_lines);
    }

    [Fact]
    public void APlayerHeadGoesThroughTheHeadAppearanceOntoKHead()
    {
        var obj = Make(0);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        var body = new Body();
        obj.F2B0 = new EnbHLodClass("AMTHEAD00", [Mesh("FACE0")], 1);
        obj.F2BC = body;
        obj.RebuildHeadAppearanceResources();
        Assert.NotNull(obj.F2B8);
        Assert.Equal(["add AMTHEAD00 7"], body.Log);
        Assert.Equal([0x563], _lines);
    }

    [Fact]
    public void TheEyeColourGoesOnVertexMaterialOneOfEachEye()
    {
        var obj = Make(0);
        var left = Mesh("LEYE010", 2);
        var right = Mesh("REYE014", 1);
        obj.F2B8 = new EnbHLodClass("AMTHEAD00", [left, right, Mesh("FACE0", 2)], 3);
        byte[] colour = new byte[12];
        BinaryPrimitives.WriteSingleLittleEndian(colour, 0.5f);
        BinaryPrimitives.WriteSingleLittleEndian(colour.AsSpan(8), 0.25f);
        obj.SetEyeColour(colour);
        Assert.Equal(colour, obj.AvatarData.Bytes.AsSpan(0x14C - 0xF8, 12).ToArray());
        var eye = obj.F2B8.GetSubObjectByName("LEYE010")!.GetMaterialInfo()!.VertexMaterials;
        Assert.Equal(new Vector3(0.5f, 0f, 0.25f), eye[1].GetDiffuse());
        Assert.Equal(new Vector3(0.5f, 0f, 0.25f), eye[1].GetAmbient());
        Assert.NotEqual(new Vector3(0.5f, 0f, 0.25f), eye[0].GetDiffuse());
        var face = obj.F2B8.GetSubObjectByName("FACE0")!.GetMaterialInfo()!.VertexMaterials;
        Assert.NotEqual(new Vector3(0.5f, 0f, 0.25f), face[1].GetDiffuse());
    }

    [Fact]
    public void WithoutAHeadObjectTheEyeColourIsOnlyStored()
    {
        var obj = Make(0);
        byte[] colour = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];
        obj.SetEyeColour(colour);
        Assert.Equal(colour, obj.AvatarData.Bytes.AsSpan(0x14C - 0xF8, 12).ToArray());
    }
}
