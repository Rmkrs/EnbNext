using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>ShipVisuals_UpdateDamageAndTractorEffects 00810CF0 and MarkEffectTreeForRemoval 006E6E30.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbShipDamageTractorEffectsTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly Action<uint, uint, int>? _savedFail = EnbClientGameObject.ReportFailIfTriggered;
    private readonly Action<uint, uint, int>? _savedAssert = EnbClientGameObject.ReportAssertionFailure;

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbClientGameObject.ReportFailIfTriggered = _savedFail;
        EnbClientGameObject.ReportAssertionFailure = _savedAssert;
    }

    private sealed class Proto(string name, List<string> made) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() { made.Add(name); return new Leaf(name); }
        public override void Destroy() { }
    }

    private sealed class Leaf(string name) : EnbRenderObjClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => new Leaf(name);
    }

    private sealed class Model(string[] bones) : EnbRenderObjClass
    {
        public readonly List<(EnbRenderObjClass Obj, int Bone)> OnBones = [];
        public readonly List<EnbRenderObjClass> Subs = [];
        public override int GetClassId() => 0;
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
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            obj.AddRef();
            OnBones.Add((obj, bone));
            return true;
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            int i = OnBones.FindIndex(e => ReferenceEquals(e.Obj, obj));
            if (i < 0) return 0;
            OnBones.RemoveAt(i);
            obj.ReleaseRef();
            return 1;
        }
        public override int GetNumSubObjects() => Subs.Count;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            var obj = Subs[index];
            obj.AddRef();
            return obj;
        }
        public string[] On(int bone) => OnBones.Where(e => e.Bone == bone).Select(e => e.Obj.GetName()!).ToArray();
    }

    private sealed class Client(uint time) : IEnbGameObjectClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public uint Id112C => 0;
        public readonly Dictionary<uint, EnbEffectBase> Effects = [];
        public readonly List<uint> Lookups = [];
        public uint Time10BC => time;
        public float ZMin10D4 => 0f;
        public float ZMax10D8 => 0f;
        public float XMin10DC => 0f;
        public float YMin10E0 => 0f;
        public float XMax10E4 => 0f;
        public float YMax10E8 => 0f;
        public EnbEffectBase? FindLiveEffectById(uint id)
        {
            Lookups.Add(id);
            return Effects.GetValueOrDefault(id);
        }
    }

    private static List<string> Assets()
    {
        var made = new List<string>();
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "d4m02_01", "d4m03_01", "d4m_elec01", "d4m_elec02", "d4m_fire01", "d4m_fire02", "d4m_smoke01", "d4m01_01", "d4m01_02" })
            assets.AddPrototype(new Proto(name, made));
        EnbW3DAssetManager.Instance = assets;
        return made;
    }

    [Fact]
    public void PartBonesTakeTheirLevelsDamageObjectsAreSwappedAndOthersStay()
    {
        var made = Assets();
        var model = new Model(["part0q0", "part0q1", "part0q2", "part0q3", "part0q4", "part0q12"]);
        var keep0 = new Leaf("d4m_old");
        var old1 = new Leaf("MOBDAM_x");
        var other1 = new Leaf("hullplate");
        model.AddSubObjectToBone(keep0, 0);
        model.AddSubObjectToBone(old1, 1);
        model.AddSubObjectToBone(other1, 1);
        int r = EnbShipUtils.UpdateDamageAndTractorEffects(model, [0, 1, 2, 3], 0, null, 0, 7);
        Assert.Equal(7, r);
        Assert.Equal(["d4m_old"], model.On(0));
        Assert.Equal(["hullplate"], model.On(1));
        Assert.Equal(1, old1.RefCount);
        Assert.Equal(2, other1.RefCount);     // its own and the bone's
        Assert.Equal(["d4m02_01"], model.On(2));
        Assert.Equal(["d4m_elec01"], model.On(3));
        Assert.Empty(model.On(4));
        Assert.Equal(["d4m02_01", "d4m_elec01"], made);
        Assert.All(model.OnBones.Where(e => e.Bone >= 2), e => Assert.Equal(1, e.Obj.RefCount));
    }

    [Fact]
    public void FireAndOddEvenNamesAndTheLevelAsserts()
    {
        Assets();
        var asserts = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportAssertionFailure = (a, b, c) => asserts.Add((a, b, c));
        var model = new Model(["part0q0", "part0q1", "part0q2"]);
        EnbShipUtils.UpdateDamageAndTractorEffects(model, [4, 4, 5, 0], 0, null, 0, 0);
        Assert.Equal(["d4m_fire02"], model.On(0));
        Assert.Equal(["d4m_fire01"], model.On(1));
        Assert.Empty(model.On(2));
        Assert.Equal([(0x00B6E944u, 0x00BA7530u, 0x2AD)], asserts);
    }

    [Fact]
    public void TractorAndWeaponBonesFollowTheTractorLevel()
    {
        var made = Assets();
        var asserts = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportAssertionFailure = (a, b, c) => asserts.Add((a, b, c));
        var model = new Model(["TRACTOR_1", "~weap_02", "weapon", "part0q"]);
        var old = new Leaf("d4m_smoke01");
        model.AddSubObjectToBone(old, 0);
        EnbShipUtils.UpdateDamageAndTractorEffects(model, [0, 0, 0, 0], 0, null, 0, 0);
        Assert.Equal(["d4m_smoke01"], model.On(0));
        EnbShipUtils.UpdateDamageAndTractorEffects(model, [0, 0, 0, 0], 2, null, 0, 0);
        Assert.Equal(1, old.RefCount);
        Assert.Equal(["d4m_smoke01"], model.On(0));
        Assert.Equal(["d4m_smoke01"], model.On(1));
        Assert.Empty(model.On(2));
        Assert.Empty(model.On(3));
        Assert.Equal(["d4m_smoke01", "d4m_smoke01"], made);
        EnbShipUtils.UpdateDamageAndTractorEffects(model, [0, 0, 0, 0], 5, null, 0, 0);
        Assert.Empty(model.On(0));
        Assert.Equal([(0x00B6E944u, 0x00BA7530u, 0x2E9), (0x00B6E944u, 0x00BA7530u, 0x2E9)], asserts);
        EnbShipUtils.UpdateDamageAndTractorEffects(model, [0, 0, 0, 0], 4, null, 0, 0);
        Assert.Equal(["d4m01_01"], model.On(0));
        Assert.Equal(["d4m01_01"], model.On(1));
    }

    [Fact]
    public void TheEffectIsMarkedForRemovalAndSubObjectsAreWalked()
    {
        Assets();
        var client = new Client(1000);
        var child = new EnbEffectBase(client, 0, 100, 0, 400);
        var sibling = new EnbEffectBase(client, 0, 2000, 0, 30);
        var root = new EnbEffectBase(client, 0, 100, 0, 300) { StartChild = child, NextSibling = sibling };
        client.Effects[55] = root;
        var sub = new Model(["part0q2"]);
        var model = new Model([]);
        model.Subs.Add(sub);
        Assert.Equal(0, EnbShipUtils.UpdateDamageAndTractorEffects(model, [0, 0, 1, 0], 0, client, 0, 55));
        Assert.Equal([55u], client.Lookups);
        Assert.Equal(900u, root.Duration);
        Assert.Equal(1200u, child.Duration);
        Assert.Equal(30u, sibling.Duration);
        Assert.All(new[] { root, child, sibling }, e => Assert.Equal(4u, e.Flags));
        Assert.Equal(1, sub.RefCount);
        Assert.Equal(0, EnbShipUtils.UpdateDamageAndTractorEffects(model, [0, 0, 0, 0], 0, client, 0, 56));
        Assert.Equal(9, EnbShipUtils.UpdateDamageAndTractorEffects(model, [0, 0, 0, 0], 0, null, 0, 9));
    }

    [Fact]
    public void ANullRobjReportsLine0x260AndReturnsTheId()
    {
        var reports = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        Assert.Equal(12, EnbShipUtils.UpdateDamageAndTractorEffects(null, [0, 0, 0, 0], 1, new Client(0), 0, 12));
        Assert.Equal([(0x00B7200Cu, 0x00BA7530u, 0x260)], reports);
    }
}
