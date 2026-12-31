using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Class 10 AttachEffect (006EC570 / 006E4750, vtable 00AFFE88: vt+8 006E4BA0, vt+0x18 006E4BE0, vt+0x20
/// 006E4CC0) with 006E4D00 and retail's +0xD8 vector.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAttachEffectClassTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private static EnbAttachEffectObject? Create(string text, List<int> fails)
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n[BASE-13]\nOTHER=1\n");
        var ini = new EnbIniClass();
        ini.LoadFile(new EnbIniTestDocs.TextFiles(text), "effect.ini");
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        try
        {
            return EnbAttachEffectObject.CreateFromDefinition(ini, "EFFECT-60\0"u8, 5, 10, 1000, 0, null, 1f, [0f, 0f, 0f]);
        }
        finally { EnbClientGameObject.ReportFailIfTriggered = null; }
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
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        return new EnbMeshClass { Model = model };
    }

    private static EnbHLodClass Hlod(string name, params string[] bones)
    {
        var mesh = Mesh(name + ".HULL");
        var hlod = new EnbHLodClass(name, [mesh], 1);
        mesh.ReleaseRef();
        var root = EnbTestPivot.Of(hlod.HTree, 0);
        hlod.HTree!.SetPivots([root, .. bones.Select((b, i) => new EnbTestPivot { Name = b, Index = i + 1, Parent = root })]);
        return hlod;
    }

    private static int[] BonesHolding(EnbHLodClass hlod, EnbStdVector<EnbRenderObjClass> objects)
        => [.. objects.AsSpan().ToArray().Select(o => hlod.AdditionalModels.SubObjects.Items().ToList().FindIndex(s => ReferenceEquals(s.RenderObj, o)) is var k && k >= 0 ? hlod.AdditionalModels.SubObjects[k].Pivot : -1)];

    [Fact]
    public void TheFactoryReadsThePrefixAndTheTwoFlags()
    {
        var fails = new List<int>();
        var e = Create("[EFFECT-60]\nEffectClass=AttachEffect\nBaseAssetID=12\nBoneNamePrefix=MOUNT\nHideAsOtherObjects=1\n", fails)!;
        Assert.Empty(fails);
        Assert.Equal(("MOUNT", 5), (e.BoneFilter, e.BoneFilterLength));
        Assert.Equal(0x200u, e.Flags & 0x600u);
        Assert.Equal((5u, 10u, 1000u), (e.Id, e.StartTime, e.Duration));
        // The creation reference released, the constructor's kept.
        Assert.Equal(1, e.Model!.RefCount);
        Assert.Equal(0, e.Attached.Count);

        e = Create("[EFFECT-60]\nEffectClass=AttachEffect\nBaseAssetID=12\nResetMappers=1\n", fails)!;
        // No prefix: the buffer's "" duplicated, so a filter of length 0 that every bone passes.
        Assert.Equal(("", 0), (e.BoneFilter, e.BoneFilterLength));
        Assert.Equal(0x400u, e.Flags & 0x600u);
    }

    [Fact]
    public void NoRenderObjectReportsAndGivesNone()
    {
        var fails = new List<int>();
        // BASE-13 has none of the keys 006F51D0 knows: no render object.
        Assert.Null(Create("[EFFECT-60]\nEffectClass=AttachEffect\nBaseAssetID=13\n", fails));
        Assert.Equal(0x668, fails[^1]);
    }

    [Fact]
    public void AnEmptyPrefixAttachesToEveryBoneAndTheVectorGrowsAsRetailsDoes()
    {
        var hlod = Hlod("SHIP", "MOUNT01", "ENGINE");
        var e = new EnbAttachEffectObject(null, 0, 0, 0, 0, Mesh("FX"), "");
        e.AttachToRenderObj(hlod);
        Assert.Equal([0, 1, 2], BonesHolding(hlod, e.Attached));
        // 004740E0: 1, then 1 + max(1, 1) = 2, then 2 + max(2, 1) = 4.
        Assert.Equal((3, 4), (e.Attached.Count, e.Attached.Capacity));
    }

    [Fact]
    public void DeactivationRemovesEachCopyAndKeepsTheVector()
    {
        var hlod = Hlod("SHIP", "MOUNT01", "MOUNT02");
        var e = new EnbAttachEffectObject(null, 0, 0, 0, 0, Mesh("FX"), "MOUNT");
        e.AttachToRenderObj(hlod);
        Assert.Equal([1, 2], BonesHolding(hlod, e.Attached));
        e.Deactivate();
        Assert.Equal([-1, -1], BonesHolding(hlod, e.Attached));
        Assert.Equal(2, e.Attached.Count);
    }

    [Fact]
    public void ANullRenderObjectReportsTheRobjLine()
    {
        var fails = new List<int>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, line) => fails.Add(line);
        try
        {
            new EnbAttachEffectObject(null, 0, 0, 0, 0, Mesh("FX"), null).AttachToRenderObj(null);
            Assert.Equal([0x40], fails);
        }
        finally { EnbClientGameObject.ReportFailIfTriggered = null; }
    }

    [Fact]
    public void ThePositionIsTheSourceTranslation()
    {
        var e = new EnbAttachEffectObject(null, 0, 0, 0, 0, Mesh("FX"), null);
        e.SetSourceTransform(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 4f, M24 = 5f, M34 = 6f });
        Assert.Equal(new Vector3(4f, 5f, 6f), e.GetPosition());
    }
}
