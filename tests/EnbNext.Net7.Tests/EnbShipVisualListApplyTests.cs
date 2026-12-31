using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>0080F220 / 0080F250 / 0080F470 / 00700E30.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbShipVisualListApplyTests : IDisposable
{
    private readonly Action<uint, uint, int>? _savedFail = EnbClientGameObject.ReportFailIfTriggered;
    private readonly EnbReadFiles _read = new();

    public void Dispose()
    {
        EnbClientGameObject.ReportFailIfTriggered = _savedFail;
        _read.Dispose();
    }

    private sealed class Model(string[] bones) : EnbRenderObjClass
    {
        public readonly List<(EnbRenderObjClass Obj, int Bone)> OnBones = [];
        public readonly List<EnbRenderObjClass> Subs = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model(bones);
        public override int GetNumBones() => bones.Length;
        public override string? GetBoneName(int index) => bones[index];
        public override int GetNumSubObjectsOnBone(int bone) => OnBones.Count(e => e.Bone == bone);
        public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone)
        {
            var obj = OnBones.Where(e => e.Bone == bone).Select(e => e.Obj).ElementAtOrDefault(index);
            obj?.AddRef();
            return obj;
        }
        public override int GetNumSubObjects() => Subs.Count;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            var obj = Subs[index];
            obj.AddRef();
            return obj;
        }
    }

    private static (EnbMeshClass Mesh, EnbVertexMaterialClass[] Materials) Mesh(params string[] names)
    {
        var model = new EnbMeshModelClass();
        var materials = names.Select(n => new EnbVertexMaterialClass { Name = n }).ToArray();
        foreach (var m in materials) model.MaterialInfo.VertexMaterials.Add(m);
        return (new EnbMeshClass { Model = model }, materials);
    }

    private static EnbRegionMaterialDef[] Defs(int count, int at, EnbRegionMaterialDef def)
    {
        var defs = new EnbRegionMaterialDef[count];
        for (int i = 0; i < count; i++) defs[i] = i == at ? def : new EnbRegionMaterialDef { Metal = -1 };
        return defs;
    }

    [Fact]
    public void AMismatchedS1MaterialRecoloursEveryS1Material()
    {
        var (mesh, m) = Mesh("~s1a", "hull", "~S1b");
        var colour = new Vector3(0.5f, 0.25f, 1f);
        var defs = Defs(1, 0, new EnbRegionMaterialDef { Metal = -1, R = 0.5f, G = 0.25f, B = 1f });
        Assert.Equal(1, EnbShipUtils.RegionMaterialCount(defs));
        var model = mesh.Model;
        EnbShipUtils.ApplyRegionMetal(mesh, defs, 0);
        Assert.Same(model, mesh.Model);
        Assert.Equal(colour, m[0].GetDiffuse());
        Assert.Equal(colour, m[0].GetAmbient());
        Assert.Equal(colour, m[2].GetDiffuse());
        Assert.Equal(colour, m[2].GetAmbient());
        Assert.NotEqual(colour, m[1].GetDiffuse());
        Assert.Equal(1, mesh.Model!.MaterialInfo.RefCount);
    }

    [Fact]
    public void WithinTheEpsilonNothingChangesAndARangeMissReports0x9D()
    {
        var (mesh, m) = Mesh("~s1");
        var near = new Vector3(0.5f + 0.003f, 0.25f, 1f);
        m[0].SetDiffuse(near);
        m[0].SetAmbient(near);
        var defs = Defs(1, 0, new EnbRegionMaterialDef { Metal = -1, R = 0.5f, G = 0.25f, B = 1f });
        EnbShipUtils.ApplyRegionMetal(mesh, defs, 0);
        Assert.Equal(near, m[0].GetDiffuse());
        var reports = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        EnbShipUtils.ApplyRegionMetal(mesh, defs, 1);
        EnbShipUtils.ApplyRegionMetal(mesh, default, 0);
        Assert.Equal([(0x00BA75F8u, 0x00BA7530u, 0x9D), (0x00BA75F8u, 0x00BA7530u, 0x9D)], reports);
    }

    [Fact]
    public void AMetalIndexTakesTheIniColourForASingleMaterial()
    {
        EnbReadFiles.Metals = EnbRetailIniDocument.Parse("[Metal-03]\nR=0.1\nG=0.2\n");
        var (mesh, m) = Mesh("~s1");
        var defs = Defs(2, 1, new EnbRegionMaterialDef { Metal = 3, R = 9f, G = 9f, B = 9f });
        EnbShipUtils.ApplyRegionMetal(mesh, defs, 1);
        Assert.Equal(new Vector3(0.1f, 0.2f, 1.0f), m[0].GetDiffuse());
        Assert.Equal(new Vector3(0.1f, 0.2f, 1.0f), m[0].GetAmbient());
    }

    [Fact]
    public void TheWalkCarriesBoneIndicesAndTheWeaponFlagToMeshes()
    {
        var colour12 = new EnbRegionMaterialDef { Metal = -1, R = 0.75f, G = 0.5f, B = 0.25f };
        var defs = Defs(13, 12, colour12);
        var (weaponMesh, wm) = Mesh("~s1");
        var (plainMesh, pm) = Mesh("~s1");
        var (subMesh, sm) = Mesh("~s1");
        var inner = new Model(["~12b"]);
        inner.OnBones.Add((weaponMesh, 0));
        var outer = new Model(["~weap_a", "~12c"]);
        outer.OnBones.Add((inner, 0));
        outer.OnBones.Add((plainMesh, 1));
        var root = new Model([]);
        root.Subs.Add(outer);
        root.Subs.Add(subMesh);
        EnbShipUtils.ApplyRegionMaterials(root, defs);
        Assert.Equal(new Vector3(0.75f, 0.5f, 0.25f), wm[0].GetDiffuse());
        Assert.NotEqual(new Vector3(0.75f, 0.5f, 0.25f), pm[0].GetDiffuse());
        Assert.NotEqual(new Vector3(0.75f, 0.5f, 0.25f), sm[0].GetDiffuse());
        Assert.Equal(1, inner.RefCount);
        Assert.Equal(1, outer.RefCount);
    }

    [Fact]
    public void ANonEmptyRangeListForcesTheModelCopy()
    {
        // 0080F7B8: [mesh +0x8C] is the model, [model +0x8C] the next link of the sentinel node at model +0x88 (the
        // +0x84 list: vtable, then the inline sentinel {[0] prev, [1] next}; 009D1430 tests list +8 == list +4 for
        // empty), so the SETNZ force is "the range list is not empty", even with the model's count at 1.
        var savedRenderer = EnbWW3D.MeshRenderer;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        try
        {
            var (mesh, m) = Mesh("~s1");
            var model = mesh.Model!;
            unsafe { EnbRangeRecord.Create(3, model, EnbTextureCategory.Create(new EnbRigidContainer(0x112, false), null, null, 0, null, 0), 0, 0, false); }
            Assert.Equal(1, model.RefCount);
            var defs = Defs(1, 0, new EnbRegionMaterialDef { Metal = -1, R = 0.5f, G = 0.25f, B = 1f });
            EnbShipUtils.ApplyRegionMetal(mesh, defs, 0);
            Assert.NotSame(model, mesh.Model);
            Assert.Equal(new Vector3(0.5f, 0.25f, 1f), mesh.Model!.MaterialInfo.VertexMaterials[0].GetDiffuse());
        }
        finally { EnbWW3D.MeshRenderer = savedRenderer; }
    }

    [Fact]
    public void ANullRobjReportsLine0xF9()
    {
        var reports = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        EnbShipUtils.ApplyRegionMaterials(null, default);
        Assert.Equal([(0x00B7200Cu, 0x00BA7530u, 0xF9)], reports);
    }
}
