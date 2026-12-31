using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The head scale 00780F30 with 004C1930, 007812A0, 0098A2D0 and the HLOD's vt+0x1D0 0098FB00 ->
/// 009C6450.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarHeadScaleTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbReadFiles _read = new();
    private readonly List<int> _lines = [];

    public EnbAvatarHeadScaleTests()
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

    private static EnbClientAvatarObject WithHead()
    {
        var obj = Make();
        var head = new EnbHLodClass("AMTHEAD00", [Mesh("FACE0")], 1);
        obj.F2B0 = head;
        obj.F2B8 = head.Clone();
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(obj.F2B8, true);
        return obj;
    }

    private static Vector3[] Positions(EnbRenderObjClass head)
    {
        var sub = head.GetSubObject(0)!;
        var positions = ((EnbMeshClass)sub).Model!.Positions.ToArray();
        sub.ReleaseRef();
        return positions;
    }

    [Fact]
    public void WithoutAHeadObjectItReports()
    {
        var obj = Make();
        obj.F2B0 = new EnbHLodClass("AMTHEAD00", [Mesh("FACE0")], 1);
        obj.ScaleHead();
        Assert.Equal([0x557], _lines);
    }

    [Fact]
    public void ZeroWeightsAreABadScale()
    {
        var obj = WithHead();
        var tree = ((EnbHLodClass)obj.F2B8!).HTree;
        obj.ScaleHead();
        Assert.Equal([0x563], _lines);
        Assert.Same(tree, ((EnbHLodClass)obj.F2B8).HTree);
    }

    [Fact]
    public void TheWeightedScaleIsAppliedToTheSourcePositions()
    {
        var obj = WithHead();
        obj.F288[0] = 1.5f;
        obj.F288[3] = 0.5f;
        var tree = ((EnbHLodClass)obj.F2B8!).HTree;
        obj.ScaleHead();
        obj.ScaleHead();
        Assert.Empty(_lines);
        Assert.Equal([new(-2f, -2f, 0f), new(2f, 0f, 0f), new(0f, 2f, 2f)], Positions(obj.F2B8));
        Assert.Equal([new(-1f, -1f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)], Positions(obj.F2B0!));
        Assert.NotSame(tree, ((EnbHLodClass)obj.F2B8).HTree);
    }

    [Fact]
    public void TheMorphScaleComesFromTheRaceAndGenderSection()
    {
        var data = new EnbClientAvatarData();
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(data.Bytes.AsSpan(0x10), 1);
        Assert.Equal(new Vector3(1f, 1f, 1f), data.GetMorphScale(1));
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse("[male_jenquai_morph]\nshort_narrow=0.5,0.75,0.25\n");
        Assert.Equal(new Vector3(1f, 0.5f, 0.75f), data.GetMorphScale(1));
        Assert.Equal(new Vector3(1f, 1f, 1f), data.GetMorphScale(2));
        Assert.Equal(new Vector3(1f, 1f, 1f), data.GetMorphScale(0));
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(data.Bytes.AsSpan(0x18), 1);
        Assert.Equal(new Vector3(1f, 1f, 1f), data.GetMorphScale(1));
    }

    [Fact]
    public void TheAvatarTreeTranslationsAreScaledInTheParentSpace()
    {
        var root = new EnbTestPivot { Name = "ROOT", Index = 0 };
        var spine = new EnbTestPivot { Name = "SPINE", Index = 1, Parent = root };
        spine.Transform.M14 = 1f;
        spine.Transform.M24 = 2f;
        spine.Transform.M34 = 3f;
        spine.Transform.M11 = 0f;
        spine.Transform.M12 = -1f;
        spine.Transform.M21 = 1f;
        spine.Transform.M22 = 0f;
        var hand = new EnbTestPivot { Name = "RIGHTHAND", Index = 2, Parent = spine };
        hand.Transform.M14 = 1f;
        hand.Transform.M24 = 4f;
        hand.Transform.M34 = 3f;
        var tree = new EnbHTreeClass().SetPivots([root, spine, hand]);
        var scaled = EnbHTreeClass.ScaleForAvatar(tree, new Vector3(2f, 3f, 5f));
        Assert.Equal(1, scaled.ParentOf(2));
        Assert.Equal((2f, 6f, 15f), (scaled.Pivots[1].BaseTransform.M14, scaled.Pivots[1].BaseTransform.M24, scaled.Pivots[1].BaseTransform.M34));
        // the hand's y uses z (5): d = (0, 10, 0), rotated by the spine's inverse (x = d.y, y = -d.x)
        Assert.Equal((10f, 0f, 0f), (scaled.Pivots[2].BaseTransform.M14, scaled.Pivots[2].BaseTransform.M24, scaled.Pivots[2].BaseTransform.M34));
        Assert.Equal(0f, tree.Pivots[1].BaseTransform.M14);
    }
}
