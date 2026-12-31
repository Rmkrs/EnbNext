namespace EnbNext.RetailRender.Tests;

/// <summary>An animated object in MainView's walled scene animates through the scene's update list: the scene walk
/// (009661C0) calls the RSL render object's On_Frame_Update (00461460), which runs the RSL per-frame update (00460E80:
/// the active anim states advance and their combo goes to the model's Set_Animation vt+0x94) and validates the transform;
/// the model's HTree is then posed from the combo (009C5DD0 mode 4).</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbAnimatedHlodSwitchTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public EnbAnimatedHlodSwitchTests()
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
    }

    private sealed class ModelState(EnbRenderObjClass? obj) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass? GetRenderObj() => obj;
    }

    private static EnbMotionChannelClass* Channel(params ReadOnlySpan<float> data) => EnbTestChannels.Motion(0, 1, 0, data);

    // 11 frames at 10 frames a second; pivot 1 (ARM) moves x = frame.
    private static EnbHRawAnimClass Anim() => new EnbHRawAnimClass { Name = "SHIP.SPIN", NumFrames = 11, NumPivots = 2, FrameRate = 10f }
        .With(new EnbNodeMotionStruct(), new EnbNodeMotionStruct { X = Channel(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10) });

    private (EnbSimpleSceneClass Scene, EnbRslRenderObjClass Host, Animatable Model, EnbRenderStateAnim State) Setup()
    {
        var model = new Animatable();
        model.SetHidden(false);
        var host = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(model) };
        var state = new EnbRenderStateAnim(host.States, 1, -1, 0x10, "spin", "", -1, null);
        state.Combo.SetAnim(Anim());
        state.ActivateInList();
        var scene = new EnbSimpleSceneClass();
        scene.AddRenderObject(host);
        return (scene, host, model, state);
    }

    [Fact]
    public void AddingTheObjectRegistersItForTheFrameUpdate()
    {
        var (scene, host, _, _) = Setup();
        Assert.Contains(host, scene.UpdateList.Items());
        Assert.Contains(host, scene.RenderList.Items());
    }

    [Fact]
    public void EachSceneFramePosesTheAnimatedPivotByTheRetailRule()
    {
        var (scene, host, model, state) = Setup();
        var info = new EnbRenderInfoClass(new EnbCameraClass());

        // Frame 1: the sync time moves 300 ms; 00460E80: time = 300 * 0.001f; the anim state (0045xxxx Update) adds
        // rate * time to its frame (0 -> 3, under the 11 frames); the combo goes to the model (mode 4).
        _dx8.SetSyncTime(1000);
        _dx8.SetSyncTime(1300);
        scene.VisibilityChecked = true;
        scene.CustomizedRender(ref info, _dx8);
        float time1 = (float)300u * 0.001f;
        float frame1 = 10f * time1 + 0f;
        Assert.Equal(4, model.AnimMode);
        Assert.Same(host.AnimCombo, model.Combo);
        Assert.Equal(frame1, state.Combo.Frame);
        // The pivot through the combo pose (00989BC0, one entry of weight 1): ARM's x is the channel at the frame.
        Assert.Equal(frame1, model.GetBoneTransform(1).M14, 5);

        // Frame 2: another 300 ms: 3 -> 6. The +0x8C bit 2 set by frame 1 keeps the combo (no new Set_Animation); the
        // state's entry, shared with the combo, still advances. The object moves (Set_Transform invalidates the tree),
        // so the next bone read poses the tree again from the combo.
        Assert.Equal(2, host.SceneFlags & 2);
        _dx8.SetSyncTime(1600);
        scene.VisibilityChecked = true;
        scene.CustomizedRender(ref info, _dx8);
        float frame2 = 10f * ((float)300u * 0.001f) + frame1;
        Assert.Equal(frame2, state.Combo.Frame);
        Assert.Same(host.AnimCombo, model.Combo);
        model.SetTransform(EnbMatrix3D.Identity);
        Assert.Equal(frame2, model.GetBoneTransform(1).M14, 5);
    }

    [Fact]
    public void AHiddenModelSkipsTheUpdateAndTheValidation()
    {
        var (scene, host, model, state) = Setup();
        model.SetHidden(true);
        _dx8.SetSyncTime(1000);
        _dx8.SetSyncTime(1300);
        scene.VisibilityChecked = true;
        var ri126_36 = new EnbRenderInfoClass(new EnbCameraClass());
        scene.CustomizedRender(ref ri126_36, _dx8);
        Assert.Equal(0f, state.Combo.Frame);
        Assert.Equal(1, model.AnimMode);
        Assert.True(host.AnimCombo is null || host.AnimCombo.Count == 0);
        Assert.Equal(0, host.SceneFlags & 2);
    }
}
