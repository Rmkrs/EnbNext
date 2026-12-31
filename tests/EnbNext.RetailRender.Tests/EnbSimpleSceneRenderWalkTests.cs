namespace EnbNext.RetailRender.Tests;

public sealed class EnbSimpleSceneRenderWalkTests
{
    private sealed class LoggingScene(List<string> log) : EnbSimpleSceneClass
    {
        public override void CheckVisibility(EnbCameraClass camera)
        {
            log.Add("Check");
            VisibilityChecked = true;
        }
    }

    private sealed class Hook(List<string> log, bool render) : IEnbRenderHook
    {
        public bool PreRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo) { log.Add("PreRender"); return render; }
        public void PostRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo) => log.Add("PostRender");
        public void Delete() => log.Add("Delete");
    }

    private const EnbRenderObjBits Shown = EnbRenderObjBits.Visible | EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden;

    private static RecordingHLodMember Member(string name, List<string> log)
        => new(name) { Bits = Shown, Log = log };

    private static (LoggingScene Scene, List<string> Log, EnbDX8Wrapper Dx8, EnbRenderInfoClass Info) Setup()
    {
        var log = new List<string>();
        return (new LoggingScene(log), log, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, new EnbRenderInfoClass(new EnbCameraClass()));
    }

    [Fact]
    public void AnUncheckedSceneIsCheckedFirstAndEndsUnchecked()
    {
        var (scene, log, dx8, info) = Setup();
        scene.AddRenderObject(Member("A", log));
        scene.CustomizedRender(ref info, dx8);
        Assert.Equal(["Check", "Render A"], log);
        Assert.False(scene.VisibilityChecked);
    }

    [Fact]
    public void ACheckedSceneIsNotCheckedAgain()
    {
        var (scene, log, dx8, info) = Setup();
        scene.VisibilityChecked = true;
        scene.CustomizedRender(ref info, dx8);
        Assert.Empty(log);
        Assert.False(scene.VisibilityChecked);
    }

    [Fact]
    public void ObjectsRenderNewestFirstAndOnlyWhenVisible()
    {
        var (scene, log, dx8, info) = Setup();
        scene.VisibilityChecked = true;
        scene.AddRenderObject(Member("A", log));
        scene.AddRenderObject(Member("B", log));
        var hidden = Member("C", log);
        hidden.Bits &= ~EnbRenderObjBits.Visible;
        scene.AddRenderObject(hidden);
        scene.CustomizedRender(ref info, dx8);
        Assert.Equal(["Render B", "Render A"], log);
    }

    [Fact]
    public void TwoLightsEnableTwoSlots()
    {
        var (scene, _, dx8, info) = Setup();
        scene.VisibilityChecked = true;
        scene.Register(new EnbLightClass(0), 1);
        scene.Register(new EnbLightClass(0), 1);
        dx8.Dirty = 0;
        scene.CustomizedRender(ref info, dx8);
        Assert.True(dx8.LightEnabled(0));
        Assert.True(dx8.LightEnabled(1));
        Assert.False(dx8.LightEnabled(2));
        Assert.False(dx8.LightEnabled(3));
        Assert.Equal((EnbDX8DirtyMask)0x3C, dx8.Dirty & (EnbDX8DirtyMask)0x3C);
    }

    [Fact]
    public void AHookDecidesAndIsAlwaysCalledAfter()
    {
        var (scene, log, dx8, info) = Setup();
        scene.VisibilityChecked = true;
        var refused = Member("A", log);
        refused.Hook = new Hook(log, false);
        scene.AddRenderObject(refused);
        scene.CustomizedRender(ref info, dx8);
        Assert.Equal(["PreRender", "PostRender"], log);
        log.Clear();
        refused.Hook = new Hook(log, true);
        scene.VisibilityChecked = true;
        scene.CustomizedRender(ref info, dx8);
        Assert.Equal(["PreRender", "Render A", "PostRender"], log);
    }

    [Fact]
    public void AnUpdateListObjectDoesNotStopTheWalk()
    {
        var (scene, log, dx8, info) = Setup();
        scene.VisibilityChecked = true;
        scene.AddRenderObject(Member("A", log));
        scene.Register(new TestRenderObjClass(), 0);
        scene.CustomizedRender(ref info, dx8);
        Assert.Equal(["Render A"], log);
    }
}
