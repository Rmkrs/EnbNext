using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>0077DA20's parts (0077F960, 0077FFA0, the BEARD%d sub-objects through 0077FEC0) and 0077F000's part
/// re-attach (00789D80, 0077FEC0, 004740B0, 007802F0), with the HLOD's vt+0x200 0098F920.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectAttachTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly bool _savedFix = EnbMeshModelClass.PriGradientFix;

    public EnbAvatarObjectAttachTests() => EnbRetailReport.DiagnosticManager = (_, _, _, _, _, _) => { };

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbMeshModelClass.PriGradientFix = _savedFix;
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

    private static EnbHLodClass Lods(string name, params string[] meshes)
        => new(name, meshes.Select(m => (EnbRenderObjClass)Mesh(m)).ToArray(), meshes.Length);

    private sealed class Body : EnbRenderObjClass
    {
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Body();
        public override string? GetName() => "BODY";
        public override int GetBoneIndex(ReadOnlySpan<char> bone) => 1;
        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> bone) => new();
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone) => true;
        public override int RemoveSubObject(EnbRenderObjClass obj) => 1;
        public override void ReleaseBone(int index) { }
        public override int GetLodCount() => 1;
        public override void SetLodLevel(int level) { }
    }

    private sealed class Assets : EnbW3DAssetManager
    {
        public Assets() => Dx8 = EnbMainViewOptionsApplyTests.Dx8();
        public readonly List<string> Names = [];
        public readonly Dictionary<string, Func<EnbRenderObjClass>> Known = [];
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            Names.Add(name);
            return Known.TryGetValue(name, out var make) ? make() : null;
        }
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name) => null;
    }

    private static EnbClientAvatarObject Make(sbyte hair, sbyte beard)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[0x11D - 0xF8] = (byte)hair;
        data.Bytes[0x120 - 0xF8] = (byte)beard;
        Colour(data.Bytes, 0x134, new(0.25f, 0.5f, 0.75f));
        Colour(data.Bytes, 0x140, new(1f, 0f, 0.5f));
        return new EnbClientAvatarObject(data, 0, 1, null);
    }

    private static void Colour(byte[] bytes, int offset, Vector3 c)
    {
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(offset - 0xF8), c.X);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(offset - 0xF8 + 4), c.Y);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(offset - 0xF8 + 8), c.Z);
    }

    private static Vector3 Diffuse(EnbRenderObjClass head, string name)
    {
        var sub = head.GetSubObjectByName(name)!;
        var info = sub.GetMaterialInfo()!;
        var material = info.VertexMaterials[0];
        Assert.Equal(material.GetDiffuse(), material.GetAmbient());
        return material.GetDiffuse();
    }

    private static List<string?> Level(EnbHLodClass head, int lod)
        => Enumerable.Range(0, head.GetLodModelCount(lod)).Select(j => head.PeekLodModel(lod, j)!.GetName()).ToList();

    [Fact]
    public void ThePartsAreClonedPutIntoTheHeadLevelsAndColoured()
    {
        var assets = new Assets();
        assets.Known["AMTHAIR02"] = () => Lods("AMTHAIR02", "HAIR0", "HAIR1");
        assets.Known["AMTBEARD01"] = () => Lods("AMTBEARD01", "BEARD0");
        EnbW3DAssetManager.Instance = assets;
        EnbMeshModelClass.PriGradientFix = false;
        var obj = Make(hair: 2, beard: 1);
        var head = Lods("AMTHEAD00", "FACE0", "FACE1");
        obj.F2B0 = head;
        // No body (+0x2BC): Avatar_RebuildHeadAppearanceResources reports 0x3BD and returns.
        obj.AttachParts();
        Assert.Equal(["AMTHAIR02", "AMTEAR00", "AMTGOGGLE00", "AMTBEARD01"], assets.Names);
        Assert.False(EnbMeshModelClass.PriGradientFix);
        Assert.IsType<EnbHLodClass>(obj.F2C8);
        Assert.Equal("AMTHAIR02", obj.F2C8!.GetName());
        Assert.Equal(1, obj.F2C8.RefCount);
        Assert.Null(obj.F2CC);
        Assert.Null(obj.F2D0);
        Assert.Equal("AMTBEARD01", obj.F2D4!.GetName());
        // 00789D80: each mesh of the part's level lod joins the head's level lod at bone 0.
        Assert.Equal(["FACE0", "HAIR0", "BEARD0"], Level(head, 0));
        Assert.Equal(["FACE1", "HAIR1"], Level(head, 1));
        var added = head.PeekLodModel(0, 1)!;
        Assert.Same(head, added.Container);
        Assert.NotSame(((EnbHLodClass)obj.F2C8).PeekLodModel(0, 0), added);
        Assert.Equal(1, added.RefCount);
        // 0077FFA0 copies +0x134 to +0x140 as well, so the beard takes the hair colour.
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), Diffuse(head, "HAIR0"));
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), Diffuse(head, "HAIR1"));
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), Diffuse(head, "BEARD0"));
        Assert.Equal(obj.AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12).ToArray(), obj.AvatarData.Bytes.AsSpan(0x140 - 0xF8, 12).ToArray());
    }

    [Fact]
    public void ASecondAttachRemovesTheOldPartMeshesFromTheHead()
    {
        var assets = new Assets();
        assets.Known["AMTHAIR02"] = () => Lods("AMTHAIR02", "HAIR0");
        EnbW3DAssetManager.Instance = assets;
        var obj = Make(hair: 2, beard: 0);
        var head = Lods("AMTHEAD00", "FACE0");
        obj.F2B0 = head;
        obj.AttachParts();
        var first = obj.F2C8!;
        obj.AttachParts();
        Assert.NotSame(first, obj.F2C8);
        Assert.True(first.Freed);
        Assert.Equal(["FACE0", "HAIR0"], Level(head, 0));
    }

    [Fact]
    public void ANewHeadTakesThePartsBackInTheHairColour()
    {
        var assets = new Assets();
        assets.Known["AMTHEAD05"] = () => Lods("AMTHEAD05", "FACE0", "FACE1");
        EnbW3DAssetManager.Instance = assets;
        var obj = Make(hair: 0, beard: 0);
        obj.F2BC = new Body();
        obj.F2C8 = Lods("AMTHAIR02", "HAIR0", "HAIR1");
        obj.F2D4 = Lods("AMTBEARD01", "BEARD0");
        obj.BuildHead(5);
        var head = (EnbHLodClass)obj.F2B0!;
        Assert.Equal(["FACE0", "HAIR0", "BEARD0"], Level(head, 0));
        Assert.Equal(["FACE1", "HAIR1"], Level(head, 1));
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), Diffuse(head, "HAIR1"));
        // +0x140 = +0x134, and the five BEARD%d take +0x134 through 0077FEC0.
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), Diffuse(head, "BEARD0"));
        Assert.Equal(obj.AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12).ToArray(), obj.AvatarData.Bytes.AsSpan(0x140 - 0xF8, 12).ToArray());
    }

    [Fact]
    public void TheBeardColourLeavesTheHairColourAndCanRebuild()
    {
        EnbW3DAssetManager.Instance = new Assets();
        var obj = Make(hair: 0, beard: 0);
        var head = Lods("AMTHEAD00", "BEARD0", "HAIR0");
        obj.F2B0 = head;
        byte[] colour = new byte[12];
        BinaryPrimitives.WriteSingleLittleEndian(colour, 0.125f);
        obj.SetBeardColour(colour, 0);
        Assert.Equal(new Vector3(0.125f, 0f, 0f), Diffuse(head, "BEARD0"));
        Assert.Equal(new Vector3(1f, 1f, 1f), Diffuse(head, "HAIR0"));
        Assert.Equal(0.25f, BinaryPrimitives.ReadSingleLittleEndian(obj.AvatarData.Bytes.AsSpan(0x134 - 0xF8)));
        Assert.Equal(0.125f, BinaryPrimitives.ReadSingleLittleEndian(obj.AvatarData.Bytes.AsSpan(0x140 - 0xF8)));
        obj.SetBeardColour(colour, 1); // the rebuild without a body reports 0x3BD
        obj.SetHairColour(colour, 1);
    }
}
