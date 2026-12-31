using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>An element of the interface that throws while it is drawn goes alone; not in retail (<see cref="EnbObjectFaults"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceFaultsTests : IDisposable
{
    private readonly EnbSClientFaultTests _around = new();
    private readonly List<string> _told = [];

    public EnbInterfaceFaultsTests() => EnbObjectFaults.Failed = (text, _) => _told.Add(text);

    public void Dispose()
    {
        EnbObjectFaults.Failed = null;
        _around.Dispose();
    }

    private sealed class Client : EnbSClient { }

    // An element with a level goes to the static-sort list first, as retail's do.
    private sealed class Element : EnbInterfaceElementRenderObj
    {
        public int Drawn;
        public Exception? Fault;

        public Element(int level) : base(2, 4) => SetStaticSortLevel(level);
        public override bool IsForceVisible() => true;

        public override void Render(ref EnbRenderInfoClass rinfo)
        {
            if (EnbWW3D.StaticSortAdmissionEnabled && StaticSortLevel != 0)
            {
                EnbWW3D.StaticSortList!.Add(this, (uint)(int)StaticSortLevel);
                return;
            }
            if (rinfo.PassCount + rinfo.OverrideDepth != 0) Assert.Fail("passes left");        // what the one before had begun is ended
            Drawn++;
            if (Fault is null) return;
            rinfo.PushPass(null);
            rinfo.PushOverrideFlags(4);
            throw Fault;
        }
    }

    private static void With(Action<Client, EnbClientUiView> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var client = new Client { FrameTime = 1000, PlayerObjectId = 9, Options = EnbSClientSequenceTests.OwnOptions() };
        client.MakeParts();
        client.IsLoading = false;
        client.SetMode(0);
        bool admission = EnbWW3D.StaticSortAdmissionEnabled;
        EnbWW3D.EnableStaticSortAdmission();
        try { body(client, (EnbClientUiView)client.MainView1354!.View1C!); }
        finally
        {
            EnbWW3D.StaticSortAdmissionEnabled = admission;
            EnbSClientSequenceTests.EndClient(client);
        }
    });

    // Two windows: the first three elements are in one, the others in the other.
    private static void InWindows(EnbClientUiView scene, Element[] elements, Action body)
    {
        object[] windows = [new(), new()];
        var list = ((EnbClientUiList)scene.List9C).List;
        for (int w = 0; w < 2; w++)
        {
            list.PushInterface(windows[w]);
            list.SetCurrentInterface(windows[w]);
            foreach (var element in w == 0 ? elements[..3] : elements[3..]) scene.AddRenderObject(element);
        }
        try { body(); }
        finally
        {
            foreach (var element in elements) scene.RemoveRenderObject(element);
            list.SetCurrentInterface(null);
            foreach (object window in windows) list.PopInterface(window);
            foreach (var element in elements) element.ReleaseRef();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void OneIsLeftOut() => With((client, scene) =>
    {
        Element before = new(5), sorted = new(5), direct = new(0), other = new(5), last = new(1);
        InWindows(scene, [before, sorted, direct, other, last], () =>
        {
            void Pictures(int n) { for (int i = 0; i < n; i++) client.UpdatePicture(); }
            Pictures(4);
            Assert.Equal((4, 4, 4, 4, 4), (before.Drawn, sorted.Drawn, direct.Drawn, other.Drawn, last.Drawn));
            int count = sorted.RefCount;
            (sorted.Fault, direct.Fault) = (new InvalidOperationException("sorted"), new InvalidOperationException("direct"));
            Pictures(9);

            // Not ten in a row: the count begins anew.
            sorted.Fault = null;
            Pictures(1);
            sorted.Fault = new InvalidOperationException("sorted");
            Pictures(15);
            Assert.Equal((29, 24, 14, 29, 29), (before.Drawn, sorted.Drawn, direct.Drawn, other.Drawn, last.Drawn));
            Assert.Equal(count, sorted.RefCount);
            Assert.Equal(2, _told.Count);
            Assert.All(_told, x => Assert.Contains("interface", x));

            // Built anew: only that one.
            sorted.Rebuild(4, 8);
            sorted.SetStaticSortLevel(5);
            Pictures(12);
            Assert.Equal((34, 14, 41), (sorted.Drawn, direct.Drawn, other.Drawn));

            // Another sector: all. And well again.
            client.LeaveSector();
            direct.Fault = null;
            Pictures(12);
            Assert.Equal((44, 26, 53), (sorted.Drawn, direct.Drawn, other.Drawn));
            Assert.Equal(2, _told.Count);

            // A memory that is full is the host's.
            other.Fault = new OutOfMemoryException();
            Assert.Throws<OutOfMemoryException>(client.UpdatePicture);
            other.Fault = null;
            Pictures(1);
            Assert.Null(EnbWW3D.SceneInRender);
        });
    });

    /// <summary>What has a scene of its own in a window (the picture of a person, of a ship) goes alone as well. The mouse's picture does not.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InASceneOfAWindow() => With((client, scene) =>
    {
        var inner = new EnbSimpleSceneClass();
        var camera = new EnbCameraClass();
        Element person = new(0), beside = new(3), before = new(12), under = new(1), floor = new(1), other = new(5), last = new(1);
        inner.AddRenderObject(person);
        inner.AddRenderObject(beside);
        InWindows(scene, [before, under, floor, other, last], () =>
        {
            Assert.True(scene.AddPipScene(inner, camera, 1000f, 6));
            person.Fault = beside.Fault = new InvalidOperationException("person");
            for (int i = 0; i < 15; i++) client.UpdatePicture();
            Assert.Equal((10, 10, 15, 15, 15), (person.Drawn, beside.Drawn, before.Drawn, under.Drawn, other.Drawn));
            Assert.Equal(2, _told.Count);
            Assert.True(scene.RemovePipScene(inner));

            var mouse = client.MainView1354!.Scene24!;
            var picture = new Element(0) { Fault = new InvalidOperationException("mouse") };
            mouse.AddRenderObject(picture);
            Assert.Throws<InvalidOperationException>(client.UpdatePicture);
            mouse.RemoveRenderObject(picture);
            picture.ReleaseRef();
        });
        inner.RemoveRenderObject(person);
        inner.RemoveRenderObject(beside);
        person.ReleaseRef();
        beside.ReleaseRef();
        inner.ReleaseRef();
        camera.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void OverTheLoadingMap() => With((client, _) =>
    {
        var view = new EnbLoadingView(client);
        view.Initialize();
        view.Begin("Earth Station"u8, "Sol"u8, "Glenn"u8, "Alpha Centauri"u8);
        var element = new Element(0) { Fault = new InvalidOperationException("map") };
        view.GetScene()!.AddRenderObject(element);
        for (int i = 0; i < 15; i++) view.Render(true);
        Assert.Equal(10, element.Drawn);
        view.GetScene()!.RemoveRenderObject(element);
        element.ReleaseRef();
        view.ReleaseClientViewRenderResources();
        view.Destroy();
    });

    private sealed class Screen() : EnbScreenElementRenderObj(2, 4);

    /// <summary>A part that is sorted belongs to the object whose model it is in, and wakes with it; a text wakes when it says something else.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoWakesWhom() => With((client, scene) =>
    {
        Element model = new(0), part = new(0), own = new(0), wing = new(0);
        part.SetContainer(model);
        wing.SetContainer(own);
        var ship = EnbClientGameObject.Create(client, 0, 20);
        client.AddGameObject(ship);
        ship.SetRenderObj(model, 0, 1f);
        var mine = EnbClientGameObject.Create(client, 0, 9);
        client.AddGameObject(mine);
        mine.SetRenderObj(own, 0, 1f);
        var world = client.MainView1354!.GetWorldScene()!;
        var fault = new InvalidOperationException("part");
        Assert.False(client.Faults.Takes(world, wing, fault, true));
        for (int i = 0; i < 10; i++) Assert.True(client.Faults.Takes(world, part, fault, true));
        Assert.Contains("00000014", Assert.Single(_told));
        Assert.True(client.Faults.Rests(part, true));
        Assert.False(client.Faults.Rests(part, false));
        EnbObjectFaults.Wake(mine);
        Assert.True(client.Faults.Rests(part, true));
        EnbObjectFaults.Wake(ship);
        Assert.False(client.Faults.Rests(part, true));

        // Each packet with a place asks: nothing is made for it, also after something has thrown.
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            EnbObjectFaults.Wake(ship);
            EnbObjectFaults.Wake(mine);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        var text = new EnbInterfaceTextElementRenderObj("ShieldDamage0\0"u8, null, "one\0"u8);
        text.SetTextWidgetText("one\0"u8, 0);
        for (int i = 0; i < 10; i++) client.Faults.Takes(scene, text, fault, true);
        text.SetTextWidgetText("one\0"u8, 0);
        Assert.True(client.Faults.Rests(text, true));
        text.SetTextWidgetText("two\0"u8, 0);
        Assert.False(client.Faults.Rests(text, true));
        text.ReleaseRef();

        var screen = new Screen();
        for (int i = 0; i < 10; i++) client.Faults.Takes(scene, screen, fault, false);
        Assert.True(client.Faults.Rests(screen, false));
        screen.ResetElement();
        Assert.False(client.Faults.Rests(screen, false));
        screen.ReleaseRef();
        part.SetContainer(null);
        wing.SetContainer(null);
    });

    /// <summary>The meshes of all objects are drawn together; whoever draws them asks here as well.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void MeshesAreToldOnce() => With((client, _) =>
    {
        EnbWW3D.MeshRenderer!.TakesFault = null;
        client.UpdatePicture();
        var takes = EnbWW3D.MeshRenderer.TakesFault!;
        EnbSkinContainer one = new(false), other = new(false);
        for (int i = 0; i < 3; i++) Assert.True(takes(one, new InvalidOperationException("mesh")));
        Assert.True(takes(other, new InvalidOperationException("mesh")));
        Assert.False(takes(one, new OutOfMemoryException()));
        Assert.Equal(2, _told.Count);
        EnbWW3D.MeshRenderer.TakesFault = null;
    });

    /// <summary>A part that throws at the end of the client is told; the parts behind it end all the same.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheEndGoesOn() => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var client = new Client { FrameTime = 1000, PlayerObjectId = 9, Options = EnbSClientSequenceTests.OwnOptions() };
        client.MakeParts();
        var camera = System.Reflection.DispatchProxy.Create<IEnbSClientCamera, Broken>();
        ((Broken)(object)camera).Inner = client.Camera!;
        client.Camera = camera;
        client.ReleaseParts();
        Assert.Contains("end", Assert.Single(_told));
        Assert.True(client.Camera is null && client.Lines1280 is null && client.Player1284 is null && client.ChatPanel is null && client.MainView1354 is null && client.Mouse is null && client.DebugText is null && client.Verbs1294 is null);
        EnbSClientSequenceTests.EndClient(client);
    });

    public class Broken : System.Reflection.DispatchProxy
    {
        public IEnbSClientCamera? Inner;
        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args)
        {
            object? answer = method!.Invoke(Inner, args);
            return method.Name == "Destroy" ? throw new InvalidOperationException("it cannot end") : answer;
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietPictureMakesNothing() => With((client, scene) =>
    {
        Element[] elements = [.. Enumerable.Range(0, 20).Select(i => new Element(i % 4))];
        InWindows(scene, elements, () =>
        {
            client.UpdatePicture();
            var view = client.MainView1354!;
            for (int round = 0; round < 2; round++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 200; i++)
                {
                    client.Faults.Watch(view);
                    EnbMainView.UpdateSceneCameraBinding(scene, view.Camera20);
                }
                if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            Assert.Equal(401, elements[1].Drawn);
        });
    });
}
