using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>006F3810 (the thrust jets on the ~FL / ~FR / ~BL / ~BR bones) and
/// OnLocalPlayerSpaceObjectInitialized 0074D950.</summary>
public sealed class EnbShipJetSetupTests
{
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
        public readonly List<string> Lookups = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model(bones);
        public override int GetBoneIndex(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            Lookups.Add(name);
            int i = Array.IndexOf(bones, name);
            return i < 0 ? 0 : i;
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

    private sealed class Cockpit : IEnbCockpitView, IEnbCockpitObject174
    {
        public bool Has174 = true;
        public bool Byte18C { get; set; }
        public IEnbCockpitObject174? Object174 => Has174 ? this : null;
        public int Render(bool flag) => 0;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
    }

    private sealed class SClient(IEnbPresentedView? active, IEnbCockpitView? cockpit) : IEnbMainViewSClient
    {
        public EnbMainView? MainView1354 => null;
        public IEnbMainViewBoundTarget? Target128C => null;
        public int DebugPage14EC => 0;
        public IEnbMainViewDebugOverlay DebugOverlay => EnbMainViewDebugOverlayUnwired.Instance;
        public uint Id112C => 0;
        public byte LandFlag => 0;
        public IEnbPresentedView? ActiveView1350 => active;
        public IEnbCockpitView? CockpitView135C => cockpit;
    }

    [Fact]
    public void EachJetGoesOnItsBoneWhenTheBoneIndexIsNotZero()
    {
        var obj = new EnbClientGameObject();
        var jets = Enumerable.Range(0, 6).Select(i => new Leaf("jet" + i)).ToArray();
        for (int i = 0; i < 6; i++) obj.ThrustJets[i] = jets[i];
        var model = new Model(["root", "~FR", "~BL", "~FL"]);
        var child = new Model(["root", "~BR"]);
        model.Subs.Add(child);
        obj.AttachThrustJets(model);
        Assert.Equal(["~FL", "~FR", "~BL", "~BR", "~FL", "~FR"], model.Lookups);
        Assert.Equal([(jets[0], 3), (jets[1], 1), (jets[2], 2), (jets[4], 3), (jets[5], 1)],
            model.OnBones.Select(e => ((Leaf)e.Obj, e.Bone)).ToArray());
        Assert.Equal([(jets[3], 1)], child.OnBones.Select(e => ((Leaf)e.Obj, e.Bone)).ToArray());
        Assert.Equal(1, child.RefCount);
    }

    [Fact]
    public void TheCockpitFlagIsSetOnlyWhenTheCockpitIsTheActiveView()
    {
        var cockpit = new Cockpit();
        EnbClientGameObject.OnLocalPlayerSpaceObjectInitialized(new SClient(null, cockpit));
        Assert.False(cockpit.Byte18C);
        EnbClientGameObject.OnLocalPlayerSpaceObjectInitialized(new SClient(new Cockpit(), cockpit));
        Assert.False(cockpit.Byte18C);
        cockpit.Has174 = false;
        EnbClientGameObject.OnLocalPlayerSpaceObjectInitialized(new SClient(cockpit, cockpit));
        Assert.False(cockpit.Byte18C);
        cockpit.Has174 = true;
        EnbClientGameObject.OnLocalPlayerSpaceObjectInitialized(new SClient(cockpit, cockpit));
        Assert.True(cockpit.Byte18C);
    }
}
