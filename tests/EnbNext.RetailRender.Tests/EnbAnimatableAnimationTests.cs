using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed unsafe class EnbAnimatableAnimationTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureClock = 1000 };

    public EnbAnimatableAnimationTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbAnimationEventTable.Shutdown();
        EnbAnimationEventTable.Hook = null;
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbAnimationEventTable.Shutdown();
        EnbAnimationEventTable.Hook = null;
    }

    private sealed class Animatable : EnbAnimatable3DObjClass
    {
        public int Updates;
        // The default tree widened by a child pivot ARM (the named-tree lookup is not traced).
        public Animatable() : base("")
        {
            var root = EnbTestPivot.Of(HTree, 0);
            HTree!.SetPivots([root, new EnbTestPivot { Name = "ARM", Index = 1, Parent = root }]);
        }
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => -3;
        public override void UpdateSubObjectTransforms()
        {
            Updates++;
            UpdateHierarchy();
        }
        public void Render() => UpdateForRender();
    }

    private sealed class Hook : IEnbAnimationEventHook
    {
        public readonly List<string> Calls = [];
        public void Play(string name, in EnbPivotClass root) => Calls.Add("play " + name + " " + root.Index);
        public void Load(string name) => Calls.Add("load " + name);
    }

    private static EnbMotionChannelClass* Channel(int type, params ReadOnlySpan<float> data) => EnbTestChannels.Motion(type, 1, 0, data);

    // 11 frames at 10 per second; pivot 1 (ARM) moves x = frame.
    private static EnbHRawAnimClass Anim(string name = "ROOTTRANSFORM.WALK") => new EnbHRawAnimClass { Name = name, NumFrames = 11, NumPivots = 2, FrameRate = 10f }
        .With(new EnbNodeMotionStruct(), new EnbNodeMotionStruct { X = Channel(0, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10) });

    [Fact]
    public void SetAnimationTakesAReferenceAndStampsTheSyncTime()
    {
        var obj = new Animatable();
        var anim = Anim();
        obj.SetAnimation(anim, 2f, 1);
        Assert.Equal((2, 2f, 1, 1000u, 2), (obj.AnimMode, obj.Frame, obj.PlayMode, obj.Timestamp, anim.RefCount));
        Assert.False(obj.TreeValid);
        obj.SetAnimation(anim, 3f, 0);
        Assert.Equal((2f, 2), (obj.PrevFrame, anim.RefCount));
        obj.ClearAnimation();
        Assert.Equal((1, 1), (obj.AnimMode, anim.RefCount));
        obj.SetAnimation(null, 0f, 0);
        Assert.Equal(1, obj.AnimMode);
    }

    [Fact]
    public void TheCurrentFrameAdvancesByRateAndTimeAndLoopsOrStops()
    {
        var obj = new Animatable();
        obj.SetAnimation(Anim(), 1f, 1);
        _dx8.TextureClock = 1500;
        // 10 frames a second for 0.5 s: 1 + 5.
        Assert.Equal(10f * 500f * 0.001f + 1f, obj.ComputeCurrentFrame());
        _dx8.TextureClock = 2000;
        // 11 past the last frame (10): 11 - 10 = 1.
        Assert.Equal(1f, obj.ComputeCurrentFrame(), 5);
        obj.SetAnimation(Anim(), 1f, 2);
        _dx8.TextureClock = 3000;
        Assert.Equal(10f, obj.ComputeCurrentFrame());
        obj.SetAnimation(Anim(), 4f, 0);
        Assert.Equal(4f, obj.ComputeCurrentFrame());
        obj.ClearAnimation();
        Assert.Equal(0f, obj.ComputeCurrentFrame());
    }

    [Fact]
    public void RenderAdvancesTheFrameAndPosesTheTree()
    {
        var obj = new Animatable();
        obj.SetAnimation(Anim(), 0f, 1);
        _dx8.TextureClock = 1300;
        obj.Render();
        // The frame moved to 3 and ARM to x = 3 (the advance in 009C5700, then 009C5DD0's own with the same clock).
        Assert.Equal(3f, obj.Frame, 5);
        Assert.Equal(3f, obj.HTree!.Pivots[1].Transform.M14, 5);
        Assert.True(obj.TreeValid);
        Assert.Equal(1, obj.Updates);
    }

    [Fact]
    public void TheEventTableLoadsListsAndFiresBetweenFrames()
    {
        EnbAnimationEventTable.LoadText("[RootTransform.Walk]\nBoneName=RootTransform\nstep1=2, foot.wav\nstep2=5,boom.wav,2\nbad=7\n[Empty]\nBoneName=X\n");
        var list = Assert.Single(EnbAnimationEventTable.AllLists.Items());
        Assert.Same(list, EnbAnimationEventTable.Find("roottransform.walk"));
        Assert.Equal("RootTransform", list.BoneName);
        Assert.Equal([(2, "foot.wav", false), (5, "boom.wav", true)], list.Events.Data!.Take(list.Events.Count).Select(e => (e.Frame, e.Name, e.LoadOnly)));
        var hook = new Hook();
        EnbAnimationEventTable.Hook = hook;
        var obj = new Animatable();
        var anim = Anim();
        obj.SetAnimation(anim, 0f, 0);
        Assert.Equal(0, anim.GetEmbeddedSoundBone());
        Assert.True(anim.HasEmbeddedSounds());
        float last = EnbAnimationEventTable.Fire(anim, 1f, 6f, obj.HTree!.Pivots[0]);
        Assert.Equal(5f, last);
        Assert.Equal(["play foot.wav 0", "load boom.wav"], hook.Calls);
        Assert.Equal(6f, EnbAnimationEventTable.Fire(anim, 6f, 9f, obj.HTree.Pivots[0]));
        EnbAnimationEventTable.Hook = null;
        Assert.Equal(1f, EnbAnimationEventTable.Fire(anim, 1f, 6f, obj.HTree.Pivots[0]));
    }

    [Fact]
    public void TheHierarchyUpdateFiresTheEventsAndKeepsTheLastFrame()
    {
        EnbAnimationEventTable.LoadText("[RootTransform.Walk]\nBoneName=RootTransform\nstep=2,foot.wav\n");
        var hook = new Hook();
        EnbAnimationEventTable.Hook = hook;
        var obj = new Animatable();
        obj.SetAnimation(Anim(), 3f, 0);
        obj.UpdateHierarchy();
        Assert.Equal(["play foot.wav 0"], hook.Calls);
        Assert.Equal(2f, obj.PrevFrame);
        Assert.Equal(3f, obj.HTree!.Pivots[1].Transform.M14);
    }

    [Fact]
    public void ABlendAndAComboPoseTheTree()
    {
        var obj = new Animatable();
        var a = Anim();
        var b = Anim();
        obj.SetAnimation(a, 2f, b, 4f, 0.5f);
        Assert.Equal((3, 2, 2), (obj.AnimMode, a.RefCount, b.RefCount));
        obj.UpdateHierarchy();
        // ARM halfway between x = 2 and x = 4.
        Assert.Equal(3f, obj.HTree!.Pivots[1].Transform.M14);
        obj.ClearAnimation();
        Assert.Equal((1, 1, 1), (obj.AnimMode, a.RefCount, b.RefCount));
        var combo = new EnbHAnimComboClass();
        combo.Entries.Add(new EnbHAnimComboEntry { Anim = a, Frame = 1f, Weight = 1f });
        obj.SetAnimation(combo);
        Assert.Equal(4, obj.AnimMode);
        obj.UpdateHierarchy();
        Assert.True(obj.TreeValid);
    }

    [Fact]
    public void TheBoneAccessorsGoThroughTheTree()
    {
        var obj = new Animatable();
        Assert.Equal((2, 1), (obj.GetNumBones(), obj.GetBoneIndex("arm")));
        obj.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = 7 });
        Assert.Equal(7f, obj.GetBoneTransform("RootTransform").M14);
        Assert.Equal(1, obj.Updates);
        obj.CaptureBone(0);
        Assert.True(obj.IsBoneCaptured(0));
        obj.ReleaseBone(0);
        Assert.False(obj.IsBoneCaptured(0));
        obj.TreeValid = true;
        obj.ControlBone(0, EnbMatrix3D.Identity, true);
        Assert.False(obj.TreeValid);
        Assert.True(obj.SimpleEvaluateBone(0, 0f, out var m));
        Assert.Equal(7f, m.M14);
    }
}
