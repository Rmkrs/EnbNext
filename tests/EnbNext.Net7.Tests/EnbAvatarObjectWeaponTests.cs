using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>0077DA20 with +0x100 == 0, the weapon attachments 0077E0E0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectWeaponTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly bool _savedFix = EnbMeshModelClass.PriGradientFix;
    private readonly List<int> _lines = [];

    public EnbAvatarObjectWeaponTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbMeshModelClass.PriGradientFix = _savedFix;
    }

    private sealed class Model(string name) : EnbRenderObjClass
    {
        public readonly List<string> Log = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model(name + ".clone");
        public override int GetNumBones() => 0;
        public override string? GetName() => name;
        public override int GetBoneIndex(ReadOnlySpan<char> bone) => bone.ToString() switch
        {
            "WEAPON01" => 1, "WEAPON02" => 2, "WEAPON03" => 3, "WEAPON04" => 4, _ => 9,
        };
        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> bone) => new();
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
        public override void ReleaseBone(int index) { }
        public override int GetLodCount() => 1;
        public override void SetLodLevel(int level) { }
    }

    private sealed class Assets(params string[] known) : EnbW3DAssetManager
    {
        public readonly List<string> Names = [];
        public readonly List<bool> Fix = [];
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            Names.Add(name);
            Fix.Add(EnbMeshModelClass.PriGradientFix);
            return known.Contains(name) ? new Model(name) : null;
        }
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name) => null;
    }

    private static EnbClientAvatarObject Make(byte gender, sbyte leg, sbyte hip, sbyte back, int npc = 0)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[0x18] = gender;
        data.Bytes[8] = (byte)npc;
        data.Bytes[0x122 - 0xF8] = (byte)leg;
        data.Bytes[0x121 - 0xF8] = (byte)hip;
        data.Bytes[0x123 - 0xF8] = (byte)back;
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    [Fact]
    public void TheThreeWeaponsAreNamedByKindAndAttachedToTheirBones()
    {
        var assets = new Assets("AMTBODY0000", "AMTWEAPLEG03", "aWEAPBAK07");
        EnbW3DAssetManager.Instance = assets;
        EnbMeshModelClass.PriGradientFix = false;
        var obj = Make(gender: 0, leg: 3, hip: -1, back: 7);
        // No head (+0x2B0 null): the parts after the weapons fault on it as retail's 0077FFA0 vt+0x70 call does.
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        Assert.Equal(["AMTWEAPLEG03", "AMTWEAPHIP-1", "aWEAPBAK07"], assets.Names.Skip(assets.Names.Count - 3));
        Assert.All(assets.Fix.Skip(assets.Fix.Count - 3), Assert.True);
        Assert.False(EnbMeshModelClass.PriGradientFix);
        Assert.Equal("AMTWEAPLEG03", obj.F2D8!.GetName());
        Assert.Null(obj.F2DC);
        Assert.Equal("aWEAPBAK07", obj.F2E0!.GetName());
        Assert.Equal(["add AMTWEAPLEG03 1", "add aWEAPBAK07 3"], ((Model)obj.F2BC!).Log.Where(l => l.Contains("WEAP")));
        // the head (0x39C), the poses (0x243), the missing hip weapon (0x280, LogInfoMessage), 0077F960's HeadSource (0x3DD)
        Assert.Equal([0x39C, 0x243, 0x280, 0x3DD], _lines);
    }

    [Fact]
    public void AFemaleCarriesTheLegWeaponOnTheArm()
    {
        var assets = new Assets("AFTBODY0000", "AFTWEAPARM12");
        EnbW3DAssetManager.Instance = assets;
        var obj = Make(gender: 1, leg: 12, hip: 0, back: 0);
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        Assert.Equal("AFTWEAPARM12", obj.F2D8!.GetName());
        Assert.Equal(["add AFTWEAPARM12 4"], ((Model)obj.F2BC!).Log.Where(l => l.Contains("WEAP")));
        Assert.DoesNotContain(assets.Names, n => n.Contains("HIP") || n.Contains("BAK"));
    }

    [Fact]
    public void ANpcModelEndsAfterTheAnimations()
    {
        var assets = new Assets("ANPCBODY000", "AMTWEAPLEG03");
        EnbW3DAssetManager.Instance = assets;
        var obj = Make(gender: 0, leg: 3, hip: 0, back: 0, npc: 1);
        obj.BuildModel();
        Assert.Null(obj.F2D8);
        Assert.DoesNotContain(assets.Names, n => n.Contains("WEAP"));
    }

    [Fact]
    public void ASecondBuildRemovesAndReleasesTheOldWeapon()
    {
        var assets = new Assets("AMTBODY0000", "AMTWEAPHIP02");
        EnbW3DAssetManager.Instance = assets;
        var obj = Make(gender: 0, leg: 0, hip: 2, back: 0);
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        var first = obj.F2DC!;
        Assert.Equal(1, first.RefCount);
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        Assert.NotSame(first, obj.F2DC);
        Assert.True(first.Freed);
    }
}
