using System.Numerics;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The picture of a person beside a talk (avatar_pip.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarPipTests(ITestOutputHelper output)
{
    private sealed class Client : IEnbInterfaceClient, IEnbGameObjectClient
    {
        public EnbAuxDataObject* Tree;
        public EnbView? View;
        public readonly Dictionary<uint, EnbClientAvatarObject> People = [];
        public readonly List<uint> Asked = [];
        public EnbClientGameObject? Thing;
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => null!;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public EnbAuxDataObject* PlayerTree12C0 => Tree;
        public EnbView? View1350 => View;
        public int SpacePolygons => 12_345;
        public EnbClientAvatarObject? TakeAvatar(uint id)
        {
            Asked.Add(id);
            if (!People.TryGetValue(id, out var person)) return null;
            person.AddRef();
            return person;
        }
        public int Finds;
        EnbClientGameObject? IEnbGameObjectClient.FindObject(uint id)
        {
            Finds++;
            return id == 77 ? Thing : null;
        }
        uint IEnbGameObjectClient.Time10BC => 0;
        float IEnbGameObjectClient.ZMin10D4 => -1e6f;
        float IEnbGameObjectClient.ZMax10D8 => 1e6f;
        float IEnbGameObjectClient.XMin10DC => -1e6f;
        float IEnbGameObjectClient.YMin10E0 => -1e6f;
        float IEnbGameObjectClient.XMax10E4 => 1e6f;
        float IEnbGameObjectClient.YMax10E8 => 1e6f;
        void IEnbGameObjectClient.RemoveGameObjectAndNotify(uint id) { }
        uint IEnbGameObjectClient.Id112C => 7;
        IEnbMainViewSClient? IEnbGameObjectClient.GetSClient() => null;
        EnbEffectBase? IEnbGameObjectClient.FindLiveEffectById(uint id) => null;
    }

    private sealed class View : EnbClientView;

    private sealed class Window(EnbUiView view) : EnbInterfaceWindow(view, view.GetScene(), 0x84);

    /// <summary>Where the picture lies.</summary>
    private sealed class Frame : EnbRenderObjClass
    {
        public EnbAABoxClass Room = new() { Extent = new Vector3(60f, 80f, 0f) };
        public override ref readonly EnbAABoxClass GetBoundingBox() => ref Room;
        public override int GetStaticSortLevel() => 8;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    private sealed class Stage
    {
        public required EnbInstalledInterfaceRig Rig;
        public required Client Client;
        public required View View;
        public required Frame Frame;
        public required EnbAvatarPip Pip;
        public Vector3 Eye => new(Pip.Camera08!.Transform.M14, Pip.Camera08.Transform.M24, Pip.Camera08.Transform.M34);
        public Vector3 Looks => Pip.Camera08!.Transform.RotateVector(new Vector3(0f, 0f, -1f));
        public EnbUiLayeredSortList List => (EnbUiLayeredSortList)View.GetSortList()!;
    }

    private static EnbClientAvatarObject Person(int race) => new(EnbClientAvatarData.CreateDefault(race, 0, 0), 1, 1, null);

    private static void With(bool near, Action<Stage> body) => EnbCharacterViewTests.With(rig =>
    {
        var view = new View();
        view.InitializeClientViewRenderResources();
        var window = new Window(view);
        var sort = new EnbLocalInterfaceSort(window);
        var frame = new Frame();
        var at = EnbMatrix3D.Identity;
        (at.M14, at.M24, at.M34) = (100f, -40f, 3f);
        frame.SetTransform(in at);
        var stage = new Stage { Rig = rig, Client = new Client { View = view }, View = view, Frame = frame, Pip = new EnbAvatarPip() };
        Assert.True(stage.Pip.Init(stage.Client, frame, near));
        rig.Pass(16);
        body(stage);
        stage.Pip.Release();
        Assert.Equal(1, frame.RefCount);
        frame.ReleaseRef();
        sort.Close();
        window.SetView(null, false);
        window.Release();
        view.ReleaseClientViewRenderResources();
        view.Destroy();
    });

    private static void Near(Vector3 expected, Vector3 actual, float within = 1e-3f) => Assert.True((expected - actual).Length() <= within, $"{expected} expected, {actual}");

    [Fact]
    public void It_lies_in_the_box_of_its_place() => With(true, s =>
    {
        var camera = s.Pip.Camera08!;
        // 120 x 160 with the middle at (100, -40): from (360, 200) to (480, 360) of 640 x 480.
        Near(new Vector3(360f / 640f, 200f / 480f, 0f), new Vector3(camera.ViewportMin, 0f), 1e-6f);
        Near(new Vector3(480f / 640f, 360f / 480f, 0f), new Vector3(camera.ViewportMax, 0f), 1e-6f);
        Assert.Equal((new Vector2(-0.375f, -0.5f), new Vector2(0.375f, 0.5f)), (camera.ViewPlaneMin, camera.ViewPlaneMax));
        Assert.Equal((new Vector2(120f, 160f), new Vector3(100f, -40f, 3f), true), (s.Pip.Size14, s.Pip.At1C, s.Pip.Near38));
        Assert.Equal((false, Vector3.Zero), (s.Pip.Scene0C!.FogEnabled, s.Pip.Scene0C.Ambient));
        camera.ViewportMin = default;
        camera.ProjectionValid = true;
        s.Pip.FollowPlace(false);
        Assert.Equal(default, camera.ViewportMin);                 // it has not moved
        s.Pip.FollowPlace(true);
        Assert.NotEqual(default, camera.ViewportMin);
        Assert.False(camera.ProjectionValid);
        s.Frame.Room.Extent.X = 80f;
        s.Pip.FollowPlace(false);
        Assert.Equal((new Vector2(0.5f, 0.5f), 340f / 640f), (camera.ViewPlaneMax, camera.ViewportMin.X));
        var at = s.Frame.Transform;
        at.M24 = 0f;
        s.Frame.SetTransform(in at);
        s.Pip.FollowPlace(false);
        Assert.Equal(160f / 480f, camera.ViewportMin.Y);
    });

    [Fact]
    public void Without_what_it_needs_it_does_not_begin() => With(true, s =>
    {
        var pip = s.Pip;
        Assert.False(pip.Init(s.Client, null, false));
        Assert.Equal((null, null, null, null, 1), (pip.Client00, pip.Scene0C, pip.Camera08, pip.Place10, s.Frame.RefCount));
        Assert.False(pip.Show(null, 0, null));
        Assert.False(pip.Init(null, s.Frame, false));
        s.Client.View = null;
        Assert.False(pip.Init(s.Client, s.Frame, false));
        Assert.Equal([$"{0x9B}", $"{0x9C}", $"{0xA1}"], s.Rig.Said);
        s.Client.View = s.View;
        s.Rig.Said.Clear();
        Assert.True(pip.Init(s.Client, s.Frame, false));
        Assert.Equal((2, false), (s.Frame.RefCount, pip.Near38));
        Assert.False(pip.Show(null, 0, null));
        Assert.Equal([$"{0xD3}"], s.Rig.Said);                     // no tree of the player
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_eye_stands_before_the_head(bool near) => With(near, s =>
    {
        var pip = s.Pip;
        var person = Person(0);
        // It stands somewhere in its own scene and looks along y.
        (person.F330[0], person.F330[1], person.F330[4], person.F330[5]) = (0f, -1f, 1f, 0f);
        (person.F330[3], person.F330[7], person.F330[11]) = (10f, 20f, 30f);
        Assert.False(pip.Show(null, 0, person));                   // given, not found
        Assert.Equal((person, person, person), (pip.Person2C, pip.Shown30, pip.Proxy34!.Wrapped));
        Assert.Equal(1, person.F204);
        Near(new Vector3(10f, 20f, 30f), new Vector3(person.Transform.M14, person.Transform.M24, person.Transform.M34), 0.1f);
        Assert.Equal(person.Transform, pip.Proxy34.Transform);
        var head = person.F2BC!.GetBoneTransform("K_HEAD");
        var foot = person.F2BC.GetBoneTransform("skel_reference");
        var up = head.M34 - foot.M34;
        Assert.InRange(up, 4f, 9f);
        Near(new Vector3(0f, -1f, 0f), s.Looks);                   // back at the person
        Near(new Vector3(-1f, 0f, 0f), pip.Camera08!.Transform.RotateVector(new Vector3(1f, 0f, 0f)));   // not as in a mirror
        Near(new Vector3(0f, 0f, 1f), pip.Camera08.Transform.RotateVector(new Vector3(0f, 1f, 0f)));
        float before = near ? head.M24 - foot.M24 + 2.5f : 3f;
        Near(new Vector3(10f + head.M14 - foot.M14, 20f + before, 30f + up + (near ? 0.1f : -0.1f)), s.Eye, 0.02f);
        // The lamp: one and a half times as far as the eye, to y and up.
        float distance = (s.Eye - new Vector3(10f, 20f, 30f)).Length();
        var lamp = pip.Light28!.Transform;
        Near(new Vector3(10f, 20f + distance * 1.5f, 30f + distance * 1.5f), new Vector3(lamp.M14, lamp.M24, lamp.M34), 0.02f);
        Assert.Equal((0.1f, distance * 2f), (pip.Camera08!.ZNear, MathF.Round(pip.Camera08.ZFar, 2) is var far && MathF.Abs(far - distance * 2f) < 0.02f ? distance * 2f : far));
        Assert.Equal((0, 1f, new Vector3(0.5f), Vector3.One, Vector3.Zero, 1e6f, 1e6f, true), (pip.Light28.Type, pip.Light28.Intensity, pip.Light28.Ambient, pip.Light28.Diffuse, pip.Light28.Specular,
            pip.Light28.AttenuationStart, pip.Light28.AttenuationEnd, pip.Light28.IsForceVisible()));
        // A tenth of the polygons of space, one layer behind its place.
        var entry = s.List.PipScenes.Find(pip.Scene0C!)!.Value!;
        Assert.Equal((pip.Camera08, 1234f, 9u), (entry.Camera, entry.PolyBudget, entry.Level));
        Assert.Equal((pip.Scene0C, pip.Scene0C), (pip.Light28.Scene, pip.Proxy34.Scene));
        int count = person.RefCount;
        pip.Leave();
        Assert.Equal((count - 3, null, null, null, null, null, 0), (person.RefCount, pip.Person2C, pip.Shown30, pip.Proxy34.Wrapped, pip.Light28.Scene, pip.Proxy34.Scene, s.List.PipScenes.Count));
        person.ReleaseRef();
        Assert.Empty(s.Rig.Said);
    });

    /// <summary>For a window of Next's own: the same picture, in no view and in no window of the client's.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Alone_the_picture_is_the_same_and_in_no_view(bool near) => With(near, s =>
    {
        var person = Person(1);
        (person.F330[0], person.F330[1], person.F330[4], person.F330[5]) = (0.6f, -0.8f, 0.8f, 0.6f);
        (person.F330[3], person.F330[7], person.F330[11]) = (3f, -4f, 5f);
        int count = person.RefCount;
        s.Pip.Show(null, 0, person);
        var eye = s.Pip.Camera08!.Transform;
        var lamp = s.Pip.Light28!.Transform;
        s.Pip.Leave();
        var alone = new EnbAvatarPip();
        Assert.False(alone.Show(null, 0, person)); // not begun
        Assert.Null(alone.Person2C);
        alone.InitAlone(s.Client, near);
        alone.Fit(120f, 160f);
        Assert.False(alone.Show(null, 0, person));
        Assert.Equal((person, 0, null, null), (alone.Person2C, s.List.PipScenes.Count, alone.View04, alone.Place10));
        Assert.Equal((eye, lamp), (alone.Camera08!.Transform, alone.Light28!.Transform));
        Assert.Equal((s.Pip.Camera08.ViewPlaneMin, s.Pip.Camera08.ViewPlaneMax, s.Pip.Camera08.ZFar), (alone.Camera08.ViewPlaneMin, alone.Camera08.ViewPlaneMax, alone.Camera08.ZFar));
        Assert.Equal((near, new Vector2(-0.375f, -0.5f), new Vector2(0.375f, 0.5f)), (alone.Near38, alone.Camera08.ViewPlaneMin, alone.Camera08.ViewPlaneMax));
        Assert.Equal((alone.Scene0C, alone.Scene0C, Vector3.Zero, false), (alone.Light28.Scene, alone.Proxy34!.Scene, alone.Scene0C!.GetAmbient(), alone.Scene0C.GetFogEnable()));
        alone.Release();
        Assert.Equal((count, null, null), (person.RefCount, alone.Scene0C, alone.Camera08));
        Assert.True(alone.Init(s.Client, s.Frame, near)); // and in a window again
        Assert.Equal((s.Frame, s.View), (alone.Place10, alone.View04));
        alone.InitAlone(s.Client, near);
        Assert.Equal((null, null), (alone.Place10, alone.View04));
        alone.Release();
        person.ReleaseRef();
        Assert.Empty(s.Rig.Said);
    });

    /// <summary>A person that looks askew: the eye goes along with the head to the side and up, near also to the front, and stands before it.</summary>
    [Theory]
    [InlineData(true, 0.7f)]
    [InlineData(false, 0.7f)]
    [InlineData(true, -2.5f)]
    [InlineData(false, 4f)]
    public void The_eye_goes_with_a_head_askew(bool near, float angle) => EnbCharacterViewTests.With(rig =>
    {
        var person = Person(0);
        for (int i = 0; i < 40; i++)
        {
            rig.Pass(100);
            person.SetF204(1);
            person.FE4++;                                          // as if a frame had been drawn
            person.AnimateFrame();                                // the head is no longer right above the feet
        }
        var at = EnbMatrix3D.Identity;
        (float s, float c) = MathF.SinCos(angle);
        (at.M11, at.M12, at.M14, at.M21, at.M22, at.M24, at.M34) = (c, -s, 5f, s, c, 6f, 7f);
        person.SetTransform(in at);
        var eye = EnbMatrix3D.Identity;
        EnbAvatarPip.PlaceEye(person, ref eye, near);
        var head = person.F2BC!.GetBoneTransform("K_HEAD");
        var foot = person.F2BC.GetBoneTransform("skel_reference");
        var way = new Vector3(head.M14 - foot.M14, head.M24 - foot.M24, head.M34 - foot.M34);
        Assert.True(new Vector2(way.X, way.Y).Length() > 0.01f, way.ToString());
        Vector3 front = new(c, s, 0f), side = new(-s, c, 0f);
        var wanted = new Vector3(5f, 6f, 7f + way.Z + (near ? 0.1f : -0.1f)) + side * Vector3.Dot(side, way) + front * (near ? 2.5f + Vector3.Dot(front, way) : 3f);
        Near(wanted, new Vector3(eye.M14, eye.M24, eye.M34), 2e-3f);
        person.ReleaseRef();
    });

    [Fact]
    public void Who_speaks_is_found_by_the_id() => With(true, s =>
    {
        var pip = s.Pip;
        EnbLocalPlayerTrees trees = default;
        trees.Initialize(0x77);
        s.Client.Tree = trees.Player;
        Assert.False(pip.Show(null, 0, null));
        Assert.Equal([$"{0xDD}"], s.Rig.Said);                     // the player's tree says nobody yet
        s.Rig.Said.Clear();
        var (first, second) = (Person(0), Person(1));
        s.Client.People[5] = first;
        s.Client.People[6] = second;
        var player = (EnbLocalPlayerAuxData*)trees.Player;
        player->PIPAvatarID.Value = 6;
        Assert.False(pip.Show(null, 0, null));                     // a number, but not one that was sent
        player->PIPAvatarID.Property.State = 2;
        s.Rig.Said.Clear();
        Assert.True(pip.Show(null, 0, null));
        Assert.Equal((second, 1), (pip.Person2C, first.RefCount));
        Assert.False(pip.Show(null, 5, null));                     // somebody is there already
        Assert.Same(second, pip.Person2C);
        Assert.Equal([6u], s.Client.Asked);
        pip.Leave();
        Assert.Equal(1, second.RefCount);
        Assert.Equal(0, first.FE8.Size);
        Assert.True(pip.Show("/happy hello\0"u8.ToArray(), 5, null));
        Assert.True(first.FE8.Size > 0, "it was told something");
        Assert.Same(first, pip.Person2C);
        pip.SetPerson(second);
        Assert.Equal((second, second, 1), (pip.Person2C, pip.Shown30, first.RefCount));
        pip.SetPerson(null);
        Assert.Equal((null, null, 1), (pip.Person2C, pip.Shown30, second.RefCount));
        // Nobody of that id, and nothing.
        Assert.False(pip.Show(null, 9, null));
        Assert.Null(pip.Shown30);
        Assert.Empty(s.Rig.Said);
        first.ReleaseRef();
        second.ReleaseRef();
        trees.Destroy();
    });

    [Fact]
    public void Something_that_is_no_person_is_shown_whole() => With(true, s =>
    {
        var pip = s.Pip;
        var ship = s.Rig.Assets.CreateRenderObj("comp00a")!;
        s.Client.Thing = new EnbClientGameObject();
        s.Client.Thing.SetRenderObj(ship, 1, 1f);
        s.Client.Tree = (EnbAuxDataObject*)1;                      // only asked whether it is there
        Assert.False(pip.Show(null, 77, null));
        Assert.Equal((null, ship), (pip.Person2C, pip.Shown30));
        float radius = ship.GetBoundingSphere().Radius;
        Near(new Vector3(radius * 1.8f, 0f, 0f), s.Eye);
        Near(new Vector3(-1f, 0f, 0f), s.Looks);
        Near(new Vector3(0f, radius * 2.7f, radius * 2.7f), new Vector3(pip.Light28!.Transform.M14, pip.Light28.Transform.M24, pip.Light28.Transform.M34));
        int count = ship.RefCount;
        pip.Show(null, 77, null);
        Assert.Equal((count, 1), (ship.RefCount, s.Client.Finds));  // it is there already
        // A person that comes takes its place.
        var person = Person(2);
        s.Client.People[77] = person;
        Assert.True(pip.Show(null, 77, null));
        Assert.Equal((person, count - 2), (pip.Shown30, ship.RefCount));
        pip.Clear();
        person.ReleaseRef();
        ship.ReleaseRef();
    });

    [Fact]
    public void All_that_it_counts_is_let_go() => With(true, s =>
    {
        var pip = new EnbAvatarPip();
        pip.Init(s.Client, s.Frame, true);
        var person = Person(0);
        pip.Show(null, 0, person);
        var (proxy, lamp, scene, camera) = (pip.Proxy34!, pip.Light28!, pip.Scene0C!, pip.Camera08!);
        proxy.AddRef();
        lamp.AddRef();
        scene.AddRef();
        camera.AddRef();
        pip.Release();
        Assert.Equal((1, 1, 1, 1, 1, 2), (proxy.RefCount, lamp.RefCount, scene.RefCount, camera.RefCount, person.RefCount, s.Frame.RefCount));
        Assert.Equal((null, null, null), (pip.Client00, pip.View04, pip.Place10));
        proxy.ReleaseRef();
        lamp.ReleaseRef();
        scene.ReleaseRef();
        camera.ReleaseRef();
        person.ReleaseRef();
    });

    [Fact]
    public void Its_frames_make_nothing() => With(true, s =>
    {
        var pip = s.Pip;
        var person = Person(0);
        long a = GC.GetAllocatedBytesForCurrentThread();
        pip.Show(null, 0, person);
        output.WriteLine($"shown: {GC.GetAllocatedBytesForCurrentThread() - a} bytes");
        void Draw()
        {
            s.Rig.Pass(16);
            pip.Show(null, 0, null);
            s.View.Render(true);
        }
        for (int i = 0; i < 60; i++)
        {
            Thread.Sleep(1);                                       // the loader's turn
            Draw();
        }
        for (int i = 0; i < 300; i++)
        {
            var before = (person.FC0[0], person.FC0[1], EnbNativeBlock.MadeByThread);
            a = GC.GetAllocatedBytesForCurrentThread();
            Draw();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - a;
            if (before == (person.FC0[0], person.FC0[1], EnbNativeBlock.MadeByThread)) Assert.Equal(0, bytes);
        }
        // It walks, and the picture goes with it.
        float before33C = person.F330[3];
        person.F308 = 10f;
        person.FE4--;                                              // another frame than the last one
        s.Rig.Pass(50);
        pip.Show(null, 0, null);
        Assert.True(person.F330[3] > before33C, "it stands still");
        Assert.Equal(person.F330[3], pip.Proxy34!.Transform.M14);
        person.F308 = 0f;
        pip.Leave();
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        int handles = EnbManagedHandles.Live;
        for (int i = 0; i < 40; i++)
        {
            pip.Show(null, 0, person);
            if ((i & 1) == 0) pip.Leave();
            else Assert.True(pip.Init(s.Client, s.Frame, true));
        }
        Assert.Equal((blocks, handles, 1, 2), (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, person.RefCount, s.Frame.RefCount));
        person.ReleaseRef();
    });
}
