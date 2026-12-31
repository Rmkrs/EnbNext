using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The engine-glow toggle 00810750 (shipu).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbShipExhaustToggleTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly Action<uint, uint, int>? _savedFail = EnbClientGameObject.ReportFailIfTriggered;

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbClientGameObject.ReportFailIfTriggered = _savedFail;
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
        public override int GetNumSubObjects() => Subs.Count;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            var obj = Subs[index];
            obj.AddRef();
            return obj;
        }
    }

    private static List<string> Assets()
    {
        var made = new List<string>();
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "p-eng1", "p-eng2", "p-eng3", "p-eng4" }) assets.AddPrototype(new Proto(name, made));
        EnbW3DAssetManager.Instance = assets;
        return made;
    }

    [Fact]
    public void ExhaustBoneObjectsTakeTheHiddenState()
    {
        Assets();
        var model = new Model(["EXHAUST01", "hull"]);
        var flame = new Leaf("flame");
        var other = new Leaf("other");
        model.AddSubObjectToBone(flame, 0);
        model.AddSubObjectToBone(other, 1);
        EnbShipUtils.SetEngineGlow(model, false);
        Assert.True(flame.IsHidden());
        Assert.False(other.IsHidden());
        EnbShipUtils.SetEngineGlow(model, true);
        Assert.False(flame.IsHidden());
        Assert.Equal(2, flame.RefCount);
    }

    [Fact]
    public void AnEmptyEngBoneGetsTheFourGlowsOnceAndTheyTakeTheState()
    {
        var made = Assets();
        var model = new Model(["eng1", "eng", "engX", "Eng25"]);
        EnbShipUtils.SetEngineGlow(model, false);
        Assert.Equal(["p-eng1", "p-eng2", "p-eng3", "p-eng4"], made);
        Assert.Equal(4, model.OnBones.Count);
        Assert.All(model.OnBones, e => Assert.Equal(0, e.Bone));
        Assert.All(model.OnBones, e => Assert.Equal(1, e.Obj.RefCount));
        Assert.All(model.OnBones, e => Assert.True(e.Obj.IsHidden()));
        EnbShipUtils.SetEngineGlow(model, true);
        Assert.Equal(4, made.Count);
        Assert.All(model.OnBones, e => Assert.False(e.Obj.IsHidden()));
    }

    [Fact]
    public void SubObjectsAreWalkedAndANullRobjReportsLine0x219()
    {
        Assets();
        var reports = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        var child = new Model(["exhaust"]);
        var flame = new Leaf("flame");
        child.AddSubObjectToBone(flame, 0);
        var model = new Model([]);
        model.Subs.Add(child);
        EnbShipUtils.SetEngineGlow(model, false);
        Assert.True(flame.IsHidden());
        Assert.Equal(1, child.RefCount);
        Assert.Empty(reports);
        EnbShipUtils.SetEngineGlow(null, false);
        Assert.Equal([(0x00B7200Cu, 0x00BA7530u, 0x219)], reports);
    }
}
