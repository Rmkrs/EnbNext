using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>0077DA20 up to its HSKEL / HANIM loop: 0077E9D0 (the body), "avcollision", 0077F000 (the head), the hmask
/// head mask, 00496DB0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectModelTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly bool _savedFix = EnbMeshModelClass.PriGradientFix;
    private readonly List<int> _lines = [];

    public EnbAvatarObjectModelTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbMeshModelClass.PriGradientFix = _savedFix;
    }

    private sealed class Model(string name, float head = 0f, float skel = 0f) : EnbRenderObjClass
    {
        public readonly List<string> Log = [];
        public int Lod = -5;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model(name + ".clone", head, skel);
        public override int GetNumBones() => 0;
        public override string? GetName() => name;
        public override int GetBoneIndex(ReadOnlySpan<char> bone) => bone.ToString() switch
        {
            "K_HEAD" or "K_Head" => 3,
            "skel_reference" => 1,
            "WEAPON01" => 4,
            "WEAPON04" => 6,
            _ => 7,
        };
        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> bone)
            => new() { M34 = bone is "K_HEAD" ? head : bone is "skel_reference" ? skel : 99f };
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
        public override void ReleaseBone(int index) => Log.Add("release " + index);
        public override int GetLodCount() => 4;
        public override void SetLodLevel(int level) => Lod = level;
    }

    private sealed class Assets(params string[] known) : EnbW3DAssetManager
    {
        public readonly List<string> Names = [];
        public readonly List<bool> Fix = [];
        public readonly Dictionary<string, Model> Made = [];
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            Names.Add(name);
            Fix.Add(EnbMeshModelClass.PriGradientFix);
            if (!known.Contains(name)) return null;
            var m = new Model(name, 5.5f, 1.25f);
            Made[name] = m;
            return m;
        }
        /// <summary>The one pose that is there.</summary>
        public EnbHMorphAnimClass? Pose;
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name)
        {
            if (Pose is null || !name.EndsWith("01")) return null;
            Pose.AddRef();
            return Pose;
        }
    }

    private static EnbClientAvatarObject Make(byte gender = 0, byte race = 0, int npc = 0)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[0x18] = gender;
        data.Bytes[0x10] = race;
        data.Bytes[8] = (byte)npc;
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    [Fact]
    public void TheBodyIsNamedClonedAtTheLowestLodAndMeasured()
    {
        var assets = new Assets("AFPBODY03-1");
        EnbW3DAssetManager.Instance = assets;
        EnbMeshModelClass.PriGradientFix = false;
        var obj = Make(gender: 1, race: 2);
        obj.BuildBody(3, -1, 0);
        Assert.Equal(["AFPBODY03-1"], assets.Names);
        Assert.Equal([true], assets.Fix);
        Assert.False(EnbMeshModelClass.PriGradientFix);
        Assert.Same(assets.Made["AFPBODY03-1"], obj.F2B4);
        Assert.Equal("AFPBODY03-1.clone", obj.F2BC!.GetName());
        Assert.Equal(3, ((Model)obj.F2BC).Lod);
        Assert.Equal(5.5f - 1.25f, obj.F234);
        Assert.Equal(3, obj.AvatarData.Bytes[0x22]);
        Assert.Equal(0xFF, obj.AvatarData.Bytes[0x23]);
    }

    [Fact]
    public void AnNpcBodyUsesTheAnpcNameAndASetFixStaysSet()
    {
        var assets = new Assets("ANPCBODY007");
        EnbW3DAssetManager.Instance = assets;
        EnbMeshModelClass.PriGradientFix = true;
        var obj = Make(npc: 1);
        obj.BuildBody(7, 0, 0);
        Assert.Equal(["ANPCBODY007"], assets.Names);
        Assert.True(EnbMeshModelClass.PriGradientFix);
        Assert.NotNull(obj.F2BC);
    }

    [Fact]
    public void AMissingBodyLogsAndReturns()
    {
        EnbW3DAssetManager.Instance = new Assets();
        var obj = Make();
        obj.BuildBody(1, 2, 1);
        Assert.Equal([0x33A], _lines);
        Assert.Null(obj.F2B4);
        Assert.Null(obj.F2BC);
    }

    [Fact]
    public void ARebuildDetachesTheOldModelAndReattachesOnTheNewOne()
    {
        var assets = new Assets("AMTBODY0102");
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        var old = new Model("old");
        var head = new Model("headobj");
        var collision = new Model("coll");
        var weapon = new Model("gun");
        obj.F2BC = old;
        obj.F2B8 = head;
        obj.F2C0 = collision;
        obj.F2D8 = weapon;
        obj.BuildBody(1, 2, 0);
        Assert.Equal(["remove headobj", "remove gun", "remove coll", "release 3"], old.Log);
        Assert.Equal(["add headobj 3", "add coll 1", "add gun 4"], ((Model)obj.F2BC!).Log);
    }

    [Fact]
    public void ANonZeroThirdArgumentBlendsTheBodyWeights()
    {
        EnbW3DAssetManager.Instance = new Assets("AMTBODY0000");
        var obj = Make();
        obj.BuildBody(0, 0, 1);
        Assert.Equal([0x52A], _lines);
        Assert.Equal(4.25f, obj.F234);
    }

    [Fact]
    public void TheModelBuildAttachesTheCollisionAndTheMaskWhenTheHeadIsMissing()
    {
        var assets = new Assets("AMTBODY0000", "avcollision", "hmask_02") { Pose = new EnbHMorphAnimClass() };
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.AvatarData.Bytes[0x24] = 4;
        // No head: the parts after the weapons fault on +0x2B0 as retail does.
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        Assert.Equal(["AMTBODY0000", "avcollision", "AMTHEAD04", "hmask_02"], assets.Names.Take(4));
        Assert.Equal([0x39C, 0x243, 0x3DD], _lines);
        Assert.Null(obj.FBC);
        Assert.Equal(1, assets.Pose.RefCount); // the one pose found is given back
        Assert.Same(assets.Made["avcollision"], obj.F2C0);
        Assert.Same(assets.Made["hmask_02"], obj.F2E4);
        Assert.True(obj.F2E4!.IsHidden());
        Assert.Equal(["add avcollision 1", "add hmask_02 3"], ((Model)obj.F2BC!).Log);
    }

    [Fact]
    public void ALoadedHeadIsBuiltOntoTheBody()
    {
        var assets = new Assets("AMTBODY0000", "AMTHEAD-3") { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.AvatarData.Bytes[0x24] = 0xFD;
        obj.BuildModel();
        Assert.Same(assets.Made["AMTHEAD-3"], obj.F2B0);
        Assert.NotNull(obj.F2B8);
        Assert.NotSame(obj.F2B0, obj.F2B8);
    }
}
