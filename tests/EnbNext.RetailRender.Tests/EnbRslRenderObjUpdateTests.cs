namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbRslRenderObjUpdateTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public EnbRslRenderObjUpdateTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private sealed class Model : EnbRenderObjClass
    {
        public int Clears;
        public EnbHAnimComboClass? Combo;
        public int ComboCalls;
        public readonly List<(EnbRenderObjClass Obj, int Bone)> Added = [];
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
        public override void SetAnimation() => Clears++;
        public override void SetAnimation(EnbHAnimComboClass? combo)
        {
            Combo = combo;
            ComboCalls++;
        }
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            Added.Add((obj, bone));
            return bone == 3;
        }
    }

    private sealed class ModelState(EnbRenderObjClass? obj) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass? GetRenderObj() => obj;
    }

    private sealed class Probe(IEnbRenderStateOwner owner, int id, EnbHAnimComboEntry? data, List<string> log)
        : EnbRenderStateClass(owner, id, -1, 0)
    {
        public bool SelfStop;
        public readonly List<float> Times = [];
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner o) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override void Update(EnbRslRenderObjClass host, float time)
        {
            log.Add("u" + Id);
            Times.Add(time);
            if (SelfStop) DeactivateInList();
        }
        public override void AddAnimation(EnbRslRenderObjClass host)
        {
            log.Add("a" + Id);
            if (data is not null) host.AddAnimationCombo(data);
        }
    }

    private static EnbHRawAnimClass Anim(int pivots) => new() { NumFrames = 2, NumPivots = pivots, FrameRate = 30f };

    private (EnbRslRenderObjClass Host, Model Model) Host()
    {
        var model = new Model();
        model.SetHidden(false);
        var host = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(model) };
        return (host, model);
    }

    [Fact]
    public void TheUpdateRunsTheActiveStatesThenHandsTheNormalizedComboToTheModel()
    {
        var (host, model) = Host();
        var log = new List<string>();
        var first = new Probe(host.States, 1, new EnbHAnimComboEntry(true) { Anim = Anim(2), Weight = 1f }, log);
        var second = new Probe(host.States, 2, new EnbHAnimComboEntry(true) { Anim = Anim(2), Weight = 3f }, log);
        first.ActivateInList();
        second.ActivateInList();
        _dx8.SetSyncTime(1000);
        _dx8.SetSyncTime(1033);

        Assert.True(host.UpdateStates());
        Assert.Equal(["u1", "u2", "a1", "a2"], log);
        Assert.Equal(33f * 0.001f, first.Times[0]);
        Assert.Equal(2, host.SceneFlags & 2);
        Assert.Same(host.AnimCombo, model.Combo);
        // 00931970 with no pivot maps: s = 1 / (1 + 3), each weight * s.
        Assert.Equal((0.25f, 0.75f), (host.AnimCombo!.GetWeight(0), host.AnimCombo.GetWeight(1)));
        Assert.Equal(0, model.Clears);

        // +0x8C bit 2 set: only the update walk runs.
        log.Clear();
        Assert.True(host.UpdateStates());
        Assert.Equal(["u1", "u2"], log);
        Assert.Equal(1, model.ComboCalls);
    }

    [Fact]
    public void AnEmptyComboIsDestroyedAndTheModelsAnimationCleared()
    {
        var (host, model) = Host();
        var log = new List<string>();
        var data = EnbHAnimComboEntryPool.Allocate(false);
        var anim = Anim(2);
        data.Anim = anim;
        anim.RefCount = 2;
        host.AddAnimationCombo(data);
        new Probe(host.States, 1, null, log).ActivateInList();

        Assert.True(host.UpdateStates());
        // 009318E0 released the unshared entry's animation; 009317C0 then destroyed the empty combo.
        Assert.Equal(1, anim.RefCount);
        Assert.Null(host.AnimCombo);
        Assert.Equal((1, 0), (model.Clears, model.ComboCalls));
    }

    [Fact]
    public void AnEmptyComboIsKeptWhenFlag4IsSet()
    {
        var (host, model) = Host();
        host.SceneFlags = 4;
        host.AddAnimationCombo(new EnbHAnimComboEntry(true) { Anim = Anim(1) });
        Assert.True(host.UpdateStates());
        Assert.NotNull(host.AnimCombo);
        Assert.Equal(0, host.AnimCombo!.Count);
        Assert.Equal(1, model.Clears);
    }

    [Fact]
    public void AHiddenOrMissingModelStopsTheUpdate()
    {
        var (host, model) = Host();
        var log = new List<string>();
        new Probe(host.States, 1, null, log).ActivateInList();
        model.SetHidden(true);
        Assert.True(model.IsHidden());
        Assert.False(host.UpdateStates());
        Assert.Empty(log);
        Assert.False(new EnbRslRenderObjClass(0).UpdateStates());
    }

    [Fact]
    public void AStateThatLeavesTheActiveListEndsTheWalk()
    {
        var (host, _) = Host();
        var log = new List<string>();
        new Probe(host.States, 1, null, log) { SelfStop = true }.ActivateInList();
        new Probe(host.States, 2, null, log).ActivateInList();
        host.SceneFlags = 2;
        Assert.True(host.UpdateStates());
        Assert.Equal(["u1"], log);
    }

    [Fact]
    public void TheBoneAddForwardsToTheCurrentModel()
    {
        var (host, model) = Host();
        var obj = new Model();
        Assert.True(host.AddSubObjectToBone(obj, 3));
        Assert.False(host.AddSubObjectToBone(obj, 4));
        Assert.Equal([(obj as EnbRenderObjClass, 3), (obj, 4)], model.Added);
        Assert.False(new EnbRslRenderObjClass(0).AddSubObjectToBone(obj, 3));
        // 00462AD0: the base adds nothing.
        Assert.False(new ModelOnly().AddSubObjectToBone(obj, 3));
    }

    private sealed class ModelOnly : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
    }

    private sealed class AnswerState(EnbRenderObjClass answer) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public EnbRenderObjClass Answer = answer;
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass? GetRenderObj() => Answer;
    }

    /// <summary>00460260 takes what the state answers now out of the scene and the container, as retail does, also when that is not the
    /// object it holds a reference to; it releases only the latter.</summary>
    [Fact]
    public void TheModelThatGoesIsWhatTheStateAnswersAndWhatWasCounted()
    {
        EnbNullRenderObjClass counted = new("A"), answer = new("B");
        var state = new AnswerState(counted);
        var host = new EnbRslRenderObjClass(0) { CurrentState = state };
        var scene = new EnbSimpleSceneClass();
        host.SetSceneField(scene);
        host.SetModel(counted);
        Assert.Equal((2, scene), (counted.RefCount, counted.PeekScene()));
        answer.SetSceneField(scene);
        answer.SetContainer(host);
        state.Answer = answer;
        host.SetModel(null);
        Assert.Equal((null, null, 1), (answer.GetContainer(), answer.PeekScene(), answer.RefCount));
        Assert.Equal((null, null, 1), (counted.GetContainer(), counted.PeekScene(), counted.RefCount));
    }

    [Fact]
    public void NormalizeScalesEveryPivotOfMappedEntriesAndRefusesMixedOnes()
    {
        var combo = new EnbHAnimComboClass();
        var mapA = EnbEventObjectAllocationTests.Map(1f, 1f, 0.5f);
        var mapB = EnbEventObjectAllocationTests.Map(1f, 1f, 0.5f);
        combo.Add(new EnbHAnimComboEntry(true) { Anim = Anim(3), Weight = 1f, PivotMap = mapA });
        combo.Add(new EnbHAnimComboEntry(true) { Anim = Anim(4), Weight = 1f, PivotMap = mapB });
        Assert.True(combo.Normalize());
        // Pivot 0 is never touched; pivot 1: sum 2 -> * 0.5; pivot 2: sum 1 -> left alone.
        Assert.Equal([1f, 0.5f, 0.5f], mapA.Weights[..3].ToArray());
        Assert.Equal([1f, 0.5f, 0.5f], mapB.Weights[..3].ToArray());
        Assert.Equal((1, 1), (mapA.RefCount, mapB.RefCount));

        combo.Add(new EnbHAnimComboEntry(true) { Anim = Anim(3), Weight = 1f });
        Assert.False(combo.Normalize());

        var near = new EnbHAnimComboClass();
        near.Add(new EnbHAnimComboEntry(true) { Anim = Anim(1), Weight = 1.00005f });
        Assert.True(near.Normalize());
        Assert.Equal(1.00005f, near.GetWeight(0));
        Assert.True(new EnbHAnimComboClass().Normalize());
    }
}
