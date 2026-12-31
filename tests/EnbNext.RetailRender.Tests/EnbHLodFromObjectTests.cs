namespace EnbNext.RetailRender.Tests;

/// <summary>The HLodClass constructor 0098BF30. It swaps the asset manager global (DAT_00BFAEE0), as the loader tests do.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbHLodFromObjectTests
{
    /// <summary>A member with a set object sphere / box and a Scale count.</summary>
    private sealed class BoundsMember(string name, EnbSphereClass sphere, EnbAABoxClass box) : EnbRenderObjClass
    {
        public int Scales;
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => new BoundsMember(name, sphere, box);
        public override void GetObjectSphere(ref EnbSphereClass s) => s = sphere;
        public override void GetObjectBox(ref EnbAABoxClass b) => b = box;
        public override void Scale(float scale) => Scales++;
    }

    /// <summary>A Class_ID 1 holder of sub-objects with bones; Remove_Sub_Object drops one and releases it.</summary>
    private sealed class Holder(List<(EnbRenderObjClass Obj, int Bone)> subs) : EnbRenderObjClass
    {
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetNumSubObjects() => subs.Count;
        public override EnbRenderObjClass? GetSubObject(int index) { subs[index].Obj.AddRef(); return subs[index].Obj; }
        public override int GetSubObjectBoneIndex(EnbRenderObjClass obj) => subs.First(s => s.Obj == obj).Bone;
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            int i = subs.FindIndex(s => s.Obj == obj);
            subs.RemoveAt(i);
            obj.ReleaseRef();
            return 1;
        }
    }

    private static (EnbW3DAssetManager Assets, List<RecordingHLodMember> Made, List<string> Log) Assets(params string[] names)
    {
        var assets = new EnbW3DAssetManager();
        var made = new List<RecordingHLodMember>();
        var log = new List<string>();
        foreach (var name in names)
            assets.AddPrototype(new TestPrototypeClass(name, () => { var m = new RecordingHLodMember(name, 0) { Log = log }; made.Add(m); return m; }));
        return (assets, made, log);
    }

    [Fact]
    public void AHolderObjectGivesItsSubObjectsWithTheirBones()
    {
        var a = new RecordingHLodMember("A");
        var b = new RecordingHLodMember("B");
        var single = new RecordingHLodMember("S");
        var holder = new Holder([(a, 0), (b, 3)]);
        var hlod = new EnbHLodClass("H", [holder, single], 2);
        Assert.Equal(0, holder.GetNumSubObjects());
        Assert.Equal(["A", "B"], hlod.Levels[0].SubObjects.Items().Select(s => s.RenderObj.GetName()));
        Assert.Equal([0, 3], hlod.Levels[0].SubObjects.Items().Select(s => s.Pivot));
        Assert.Equal(["S"], hlod.Levels[1].SubObjects.Items().Select(s => s.RenderObj.GetName()));
        Assert.Same(hlod, a.Container);
        Assert.Same(hlod, single.Container);
        // a: 1 made + 1 Get_Sub_Object + 1 add - 1 Remove_Sub_Object - 1 release; single: 1 + 1 add.
        Assert.Equal(1, a.RefCount);
        Assert.Equal(2, single.RefCount);
        Assert.Equal(["SetContainer", "SetTransform"], a.Calls.Take(2));
    }
}
