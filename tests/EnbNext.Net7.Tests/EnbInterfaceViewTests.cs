using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What every window stands on: the input dispatcher (inpdsp.cpp), a window's lists (intrlist.cpp), the views (view.cpp, uiview.cpp), the interface's
/// scene (interface_scene.cpp), the window base (intrface.cpp) and the local sort's constructors.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInterfaceViewTests : IDisposable
{
    /// <summary>The windows of a view, the first one first.</summary>
    internal static List<IEnbMainViewInterface> WindowsOf(EnbView view)
    {
        var all = new List<IEnbMainViewInterface>();
        for (var node = view.Windows08.Head; node is not null; node = node.Next0) all.Add(EnbSList<IEnbMainViewInterface>.DataOf(node));
        return all;
    }

    private sealed class View : EnbClientView;

    /// <summary>A view with an interface that is no client's.</summary>
    private sealed class PlainView : EnbUiView;

    private sealed class Mouse : IEnbInterfaceMouse
    {
        public void Restore00515400() { }
        public void Hide005153B0() { }
        public int SetPicture00515120(int picture) => 0;
        public Vector2 Place14 => default;
        public Vector2 Size1C => default;
    }

    private sealed class Client : IEnbInterfaceClient
    {
        public IEnbInterfaceClient? SClient;
        public IEnbInterfaceClient? GetSClient() => SClient;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 { get; } = new Mouse();
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public Net7.Retail.EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
    }

    /// <summary>The key manager: one client's keys.</summary>
    private sealed class Keys(Client client) : IEnbControlKeys, IEnbClientKeys
    {
        public ushort Key = 'K';
        public nuint SignalKey { get; } = EnbSignalMap.NewKey(0x10);
        public bool SetKeyId(ref readonly EnbHeapString module, ref readonly EnbHeapString name, int id) => false;
        public int FindKeyId(IEnbInterfaceClient of, ref readonly EnbHeapString module, ref EnbInputEvent e) => -1;
        public IEnbClientKeys? GetClientKeys(IEnbInterfaceClient? of) => of == client ? this : null;
    }

    private sealed class Obj : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => new Obj();
        public override int GetClassId() => 5;
    }

    private sealed class Box(uint mask = 0x1FF) : EnbRectGadget(0, 0, 640, 480, mask)
    {
        public bool Gone;
        public IEnbSceneClass? Scene;
        public EnbCameraClass? Camera;
        public int Layers;
        public override void SetView(ref readonly EnbRenderLayer layer)
        {
            (Scene, Camera) = (layer.Scene1C, layer.Camera20);
            Layers++;
        }
        protected override void Destruct()
        {
            Gone = true;
            base.Destruct();
        }
    }

    private sealed class Window : EnbInterfaceWindow
    {
        private readonly List<string> _log;
        private readonly string _name;
        public Action<Window>? OnStep;
        public bool Takes = true, Logs = true;
        public int LastId;

        public Window(string name, EnbUiView? view, List<string> log) : base(view, view?.GetScene(), 0x84) => (_name, _log) = (name, log);
        public Window(string name, IEnbInterfaceClient? client, List<string> log) : base(client, 0x84) => (_name, _log) = (name, log);

        public bool Freed;
        protected override void Destruct()
        {
            Freed = true;
            base.Destruct();
        }
        public override void Open()
        {
            if (Logs) _log.Add(_name + " open");
            base.Open();
        }
        public override void Close()
        {
            if (Logs) _log.Add(_name + " close");
            base.Close();
        }
        public override void Step()
        {
            if (Logs) _log.Add(_name + " step " + (GetSortList()?.Current?.Interface as Window)?._name);
            OnStep?.Invoke(this);
        }
        public override void StepClosed()
        {
            if (Logs) _log.Add(_name + " closed");
        }
        public override bool OnAction(int id)
        {
            LastId = id;
            return Takes;
        }
        protected override void AddKeys(IEnbClientKeys? keys)
        {
            if (keys is null) return;
            var e = new EnbInputEvent { Key = ((Keys)keys).Key, Flags = 0x100 };
            Keys4C.Add(in e, 40);
        }
        protected override void RemoveKeys(IEnbClientKeys? keys)
        {
            foreach (ushort key in (ReadOnlySpan<ushort>)['K', 'L'])
            {
                var e = new EnbInputEvent { Key = key };
                Keys4C.Remove(in e);
            }
        }
    }

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbControlKeys? _keysBefore = EnbChatGadget.Keys;
    private readonly uint _connected = EnbSignalMap.Interface.Count;
    private readonly List<int> _lines = [];
    private readonly List<string> _log = [];
    private readonly Client _client = new();
    private readonly View _view;

    public EnbInterfaceViewTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        _client.SClient = _client;
        EnbChatGadget.Keys = null;
        _view = NewView();
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _reportBefore;
        EnbChatGadget.Keys = _keysBefore;
        Assert.Equal(_connected, EnbSignalMap.Interface.Count);
        Assert.Equal(0u, EnbInterfaceWindow.KeySignals.Count);
    }

    private View NewView()
    {
        var view = new View { Client4C = _client };
        view.InitializeClientViewRenderResources();
        return view;
    }

    private static List<object?> LayersOf(EnbUiView view)
    {
        var all = new List<object?>();
        foreach (var layer in view.GetSortList()!.Layers.AsSpan()) all.Add(layer!.Interface);
        return all;
    }

    private static object? LayerOf(EnbUiView view, EnbRenderObjClass obj) => view.GetSortList()!.RenderObjMap.Find(obj)?.Value?.Interface;

    private static bool Send(EnbUiView view, uint key, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = (ushort)key, Flags = flags };
        return view.Dispatcher04.Dispatch(in e);
    }

    // ---- inpdsp.cpp ----

    private sealed class Action1(List<string> log, string name, bool takes = true) : IEnbInputAction
    {
        public bool Do(int id)
        {
            log.Add(name + id);
            return takes;
        }
    }

    [Fact]
    public void TheLastTakerOfAKeyHasIt()
    {
        var dispatcher = new EnbInputDispatcher();
        object a = new(), b = new(), c = new();
        var e = new EnbInputEvent { Key = 'A', Flags = 0x200, X = 1f, Time = 7 };
        Assert.False(dispatcher.Dispatch(in e));
        Assert.False(dispatcher.Remove(in e, a));
        Assert.True(dispatcher.Add(in e, new Action1(_log, "a"), 1, a));
        Assert.True(dispatcher.Add(in e, new Action1(_log, "b", false), 2, b));
        Assert.True(dispatcher.Add(in e, new Action1(_log, "c"), 3, c));
        Assert.False(dispatcher.Add(in e, new Action1(_log, "x"), 9, a));
        Assert.Equal(1, dispatcher.Count);
        Assert.True(dispatcher.Dispatch(in e));
        // Only the key and the flags count, and both do.
        var same = new EnbInputEvent { Key = 'A', Flags = 0x200 };
        Assert.True(dispatcher.Dispatch(in same));
        var other = new EnbInputEvent { Key = 'A' };
        Assert.False(dispatcher.Dispatch(in other));
        other = new EnbInputEvent { Key = 'A', Flags = 0x1200 };
        Assert.False(dispatcher.Dispatch(in other));
        // The one in the middle, then the top one: what it answers comes back.
        Assert.False(dispatcher.Remove(in e, new object()));
        Assert.True(dispatcher.Remove(in e, b));
        Assert.True(dispatcher.Remove(in e, c));
        Assert.True(dispatcher.Dispatch(in e));
        Assert.True(dispatcher.Add(in e, new Action1(_log, "b", false), 2, b));
        Assert.False(dispatcher.Dispatch(in e));
        Assert.True(dispatcher.Remove(in e, b));
        Assert.True(dispatcher.Remove(in e, a));
        Assert.Equal(0, dispatcher.Count);
        Assert.False(dispatcher.Dispatch(in e));
        Assert.Equal(["c3", "c3", "a1", "b2"], _log);
        // The first of three goes from under the others.
        for (int i = 0; i < 3; i++) Assert.True(dispatcher.Add(in e, new Action1(_log, "abc"[i..(i + 1)]), i, i switch { 0 => a, 1 => b, _ => c }));
        Assert.True(dispatcher.Remove(in e, a));
        Assert.False(dispatcher.Remove(in e, a));
        Assert.True(dispatcher.Remove(in e, c));
        Assert.True(dispatcher.Dispatch(in e));
        Assert.Equal("b1", _log[^1]);
        Assert.True(dispatcher.Remove(in e, b));
        Assert.Equal(0, dispatcher.Count);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheTableGrowsAndKeepsEveryKey()
    {
        var dispatcher = new EnbInputDispatcher();
        object owner = new();
        for (int i = 0; i < 1000; i++)
        {
            var e = new EnbInputEvent { Key = (ushort)(i * 193), Flags = (ushort)(i >> 3) };
            Assert.True(dispatcher.Add(in e, new Action1(_log, ""), i, owner));
        }
        Assert.Equal((1000, 1543), (dispatcher.Count, dispatcher.Buckets));
        for (int i = 0; i < 1000; i++)
        {
            var e = new EnbInputEvent { Key = (ushort)(i * 193), Flags = (ushort)(i >> 3) };
            Assert.True(dispatcher.Dispatch(in e));
            if (i % 3 == 0) Assert.True(dispatcher.Remove(in e, owner));
        }
        Assert.Equal(Enumerable.Range(0, 1000).Select(i => i.ToString()), _log);
        Assert.Equal(666, dispatcher.Count);
        for (int i = 0; i < 1000; i++)
        {
            var e = new EnbInputEvent { Key = (ushort)(i * 193), Flags = (ushort)(i >> 3) };
            Assert.Equal(i % 3 != 0, dispatcher.Dispatch(in e));
        }
        dispatcher.Destroy();
        Assert.False(Send(new View(), 0));
    }

    [Fact]
    public void TheTableGrowsWithTheFirstKeyItHasNoBucketFor()
    {
        var dispatcher = new EnbInputDispatcher();
        for (int i = 0; i < 194; i++)
        {
            Assert.Equal(193, dispatcher.Buckets);
            var e = new EnbInputEvent { Key = (ushort)i };
            Assert.True(dispatcher.Add(in e, new Action1(_log, ""), i, this));
        }
        Assert.Equal((194, 389), (dispatcher.Count, dispatcher.Buckets));
    }

    // ---- the window ----

    [Fact]
    public void AWindowLiesInItsViewAsALayerAndIsNotOpenYet()
    {
        var scene = _view.GetScene()!;
        int refs = ((EnbClientUiView)scene).RefCount;
        var a = new Window("a", _view, _log);
        var b = new Window("b", _view, _log);
        Assert.Equal([null, a, b, null], LayersOf(_view));
        Assert.Equal((1, _client, scene, _view, 0, a, false), (a.Count3C, a.Client40, a.Scene44, a.View48, a.Layer74, a.Local78, a.Open7C));
        Assert.Equal(refs + 2, ((EnbClientUiView)scene).RefCount);
        Assert.NotEqual((nuint)0, a.Key);
        Assert.Equal(1, EnbSignalMap.Interface.SlotCount(a.Key));
        Assert.Empty(WindowsOf(_view));
        Assert.Empty(_lines);
        // Released while it is in a view: asserted, and freed all the same.
        a.Release();
        Assert.Equal([0x8D], _lines);
        Assert.Equal((true, (nuint)0, null), (a.Freed, a.Key, a.Scene44));
        b.SetView(null, false);
        Assert.Equal(1, b.Count3C);
        b.Release();
        Assert.True(b.Freed);
        Assert.Equal(refs, ((EnbClientUiView)scene).RefCount);
        Assert.Equal([null, a, null], LayersOf(_view));
    }

    [Fact]
    public void AWindowOfNoClientOrWithoutAListSaysSo()
    {
        var plain = new PlainView();
        plain.InitializeClientViewRenderResources();
        var window = new Window("p", plain, _log);
        Assert.Null(window.Client40);
        Assert.Null(plain.GetMouse());
        Assert.Same(_client.Mouse1274, _view.GetMouse());
        Assert.Empty(_lines);
        // A view whose scenes are not made.
        var bare = new View { Client4C = _client };
        var lost = new Window("l", bare, _log);
        Assert.Equal([0x54], _lines);
        Assert.Same(_client, lost.Client40);
        lost.Open();
        Assert.Equal([0x54], _lines); // no scene, nothing more
        lost.Scene44 = _view.GetScene();
        lost.Scene44!.AddRef();
        lost.Open();
        Assert.False(lost.Open7C);
        lost.BringToFront();
        Assert.Equal([0x54, 0xBF, 0x1BF], _lines);
        var e = new EnbGadgetGroupToFrontEvent { Group = lost.Key };
        EnbSignalMap.Interface.Emit(lost.Key, null, ref e);
        lost.SetView(null, false);
        Assert.Equal([0x54, 0xBF, 0x1BF, 0x1AA, 0x11A], _lines);
        lost.SetView(new View(), true);
        Assert.Equal(0x123, _lines[^1]);
        Assert.False(lost.Open7C);
        lost.SetView(null, false);
        lost.Release();
        window.SetView(null, false);
        window.Release();
    }

    [Fact]
    public void OpeningPutsItsObjectsAndGadgetsIntoTheViewAndTakesItsKeys()
    {
        var keys = new Keys(_client);
        EnbChatGadget.Keys = keys;
        var a = new Window("a", _view, _log);
        var b = new Window("b", _view, _log);
        Obj one = new(), two = new();
        Box used = new(), idle = new(), hidden = new();
        a.Objects58.Add(one, a.Scene44);
        a.Objects58.Add(two, a.Scene44);
        a.Gadgets64.Add(used, 7, _view);
        a.Gadgets64.Add(idle, 0, _view);
        a.Gadgets64.Add(hidden, 8, _view, shown: false);
        Assert.Equal((2, 3, 2), (a.Objects58.Count, a.Gadgets64.Count, one.RefCount));
        Assert.False(Send(_view, used.Number04));

        a.Open();
        Assert.True(a.Open7C);
        Assert.Equal([null, b, a, null], LayersOf(_view)); // its layer came to the top
        Assert.Null(_view.GetSortList()!.Current);         // and the list is on no layer again
        Assert.Equal((a, a), (LayerOf(_view, one), LayerOf(_view, two)));
        Assert.Same(_view.GetScene(), one.PeekScene());
        Assert.Equal((a.Key, a.Key, (nuint)0), (used.Group08, idle.Group08, hidden.Group08));
        Assert.True(Send(_view, used.Number04));
        Assert.Equal(7, a.LastId);
        a.Takes = false;
        Assert.False(Send(_view, used.Number04));
        a.Takes = true;
        Assert.False(Send(_view, idle.Number04));
        Assert.False(Send(_view, hidden.Number04));
        Assert.False(Send(_view, used.Number04, 0x100)); // a gadget's event has no flags
        Assert.True(Send(_view, 'K', 0x100));
        Assert.Equal((40, 1), (a.LastId, a.Keys4C.Count));
        Assert.Equal(1, EnbInterfaceWindow.KeySignals.SlotCount(keys.SignalKey));
        a.Open(); // open already
        Assert.Equal((1, 3), (a.Keys4C.Count, _view.Dispatcher04.Count + 1));

        // The player changes the key.
        keys.Key = 'L';
        var changed = new EnbKeysChangedEvent();
        EnbInterfaceWindow.KeySignals.Emit(keys.SignalKey, keys, ref changed);
        Assert.False(Send(_view, 'K', 0x100));
        Assert.True(Send(_view, 'L', 0x100));
        Assert.Equal(1, a.Keys4C.Count);
        Assert.Empty(_lines);
        EnbInterfaceWindow.KeySignals.Emit(keys.SignalKey, null, ref changed);
        Assert.Equal([0x191], _lines);
        Assert.True(Send(_view, 'L', 0x100));

        a.Close();
        Assert.False(a.Open7C);
        Assert.Equal((0, 0), (_view.Dispatcher04.Count, a.Keys4C.Count));
        Assert.Null(one.PeekScene());
        Assert.Equal((nuint)0, used.Group08);
        Assert.Equal(0, _view.GetSortList()!.RenderObjMap.Count);
        Assert.Equal(0, EnbInterfaceWindow.KeySignals.SlotCount(keys.SignalKey));
        a.Close();
        Assert.Equal([0x191], _lines);
        a.SetView(null, false);
        b.SetView(null, false);
        a.Release();
        b.Release();
        Assert.Equal((true, true, true, 1, 1), (used.Gone, idle.Gone, hidden.Gone, one.RefCount, two.RefCount));
        EnbSignalMap.FreeKey(keys.SignalKey);
    }

    [Fact]
    public void TheListsGiveBackWhatTheyHold()
    {
        var a = new Window("a", _view, _log);
        Obj one = new(), two = new(), three = new();
        var scene = (EnbClientUiView)_view.GetScene()!;
        int held = scene.RefCount;
        foreach (var obj in (Obj[])[one, two, three]) a.Objects58.Add(obj, a.Scene44);
        a.Open();
        // Retail frees the entries of the other two as well here.
        two.RemoveFromScene();
        a.Objects58.Remove(two);
        Assert.Equal((2, 1, 3, 3), (a.Objects58.Count, two.RefCount, one.RefCount, three.RefCount));
        Box own = new(), theirs = new();
        a.Gadgets64.Add(own, 1, _view);
        a.Gadgets64.Add(theirs, 2, _view, borrowed: true);
        a.Gadgets64.Remove(new Box());
        Assert.Equal(2, a.Gadgets64.Count);
        a.Gadgets64.Remove(own);
        a.Gadgets64.Remove(theirs);
        Assert.Equal((0, true, false), (a.Gadgets64.Count, own.Gone, theirs.Gone));
        a.Close();
        // Without a scene, and a gadget without a view.
        a.Objects58.Add(two, null);
        a.Gadgets64.Add(theirs, 2, null, borrowed: true);
        a.Open();
        Assert.Equal([0x2E, 0x58], _lines);
        Assert.Same(_view.GetScene(), one.PeekScene());
        Assert.Null(two.PeekScene());
        a.Objects58.Remove(two);
        a.Close();
        Assert.Equal([0x2E, 0x58, 0x63], _lines);
        // An object that is in a scene when the window goes to another view.
        one.AddToScene(_view.Scene24!);
        var next = NewView();
        a.SetView(next, false);
        Assert.Equal([0x2E, 0x58, 0x63, 0x3A], _lines);
        Assert.Null(one.PeekScene());
        Assert.Equal(held - 1, scene.RefCount); // nor the window nor its list holds it
        a.Open();
        Assert.Same(next.GetScene(), one.PeekScene());
        a.SetView(null, false);
        a.Release();
        Assert.Equal((1, 1, false), (one.RefCount, three.RefCount, theirs.Gone));
        EnbGadget.Destroy(theirs);
    }

    [Fact]
    public void AWindowGoesFromOneViewToAnother()
    {
        var window = new Window("w", (IEnbInterfaceClient?)null, _log);
        Assert.Equal((null, null, 1), (window.View48, window.Scene44, EnbSignalMap.Interface.SlotCount(window.Key)));
        window.Open();
        window.SetView(null, true);
        Assert.False(window.Open7C);
        var box = new Box();
        var obj = new Obj();
        window.Gadgets64.Add(box, 3, null);
        window.Objects58.Add(obj, null);
        window.SetView(_view, true);
        Assert.Equal((true, _client, _view, 2), (window.Open7C, window.Client40, window.View48, window.Count3C));
        Assert.Equal([window], WindowsOf(_view));
        Assert.Equal((_view.GetScene(), _view.Camera20, 1), (box.Scene, box.Camera, box.Layers));
        Assert.True(Send(_view, box.Number04));
        Assert.Same(_view.GetScene(), obj.PeekScene());
        window.SetView(_view, false);
        Assert.Equal((2, 1), (window.Count3C, box.Layers));
        window.Close();
        window.SetView(_view, true);
        Assert.True(window.Open7C);

        var next = NewView();
        int refs = ((EnbClientUiView)next.GetScene()!).RefCount;
        _log.Clear();
        window.SetView(next, false);
        Assert.Equal(["w close"], _log);
        Assert.Empty(WindowsOf(_view));
        Assert.Equal([null, null], LayersOf(_view));
        Assert.Equal([null, window, null], LayersOf(next));
        Assert.Equal((false, 2, 2, refs + 2), (window.Open7C, window.Count3C, box.Layers, ((EnbClientUiView)next.GetScene()!).RefCount));
        Assert.False(Send(_view, box.Number04));
        // The view's count is the last one: it goes with it.
        window.Release();
        Assert.False(window.Freed);
        window.SetView(null, false);
        Assert.True(window.Freed);
        Assert.Equal((true, 1, refs), (box.Gone, obj.RefCount, ((EnbClientUiView)next.GetScene()!).RefCount));
        Assert.Empty(_lines);
    }

    [Fact]
    public void ACoveredWindowKeepsItsPlaceWithoutItsGadgets()
    {
        var a = new Window("a", _view, _log);
        var box = new Box();
        var obj = new Obj();
        a.Gadgets64.Add(box, 5, _view);
        a.Objects58.Add(obj, a.Scene44);
        int groups = _view.Gadgets2C!.GroupCount;
        a.Cover();
        a.Uncover();
        Assert.Equal([0x141, 0x14C], _lines);
        a.Open();
        a.Cover();
        a.Cover();
        Assert.Equal([0x141, 0x14C, 0x140], _lines);
        var cover = a.Cover80!;
        Assert.Equal((a.Key, (nuint)0, true, null), (cover.Group08, box.Group08, a.Open7C, obj.PeekScene()));
        Assert.False(cover.HitTest(0.5f, 0.5f));
        Assert.False(Send(_view, box.Number04));
        Assert.Equal(groups + 1, _view.Gadgets2C!.GroupCount);
        a.Open();
        Assert.Equal(0xB1, _lines[^1]);
        a.Uncover();
        Assert.NotEqual(0u, cover.Flags2C & 0x200); // destroyed
        Assert.Equal((null, a.Key, _view.GetScene(), a), (a.Cover80, box.Group08, obj.PeekScene(), LayerOf(_view, obj)));
        Assert.Null(_view.GetSortList()!.Current);
        Assert.True(Send(_view, box.Number04));
        a.Cover();
        a.Close();
        Assert.Equal([0xE2, 0xBC, 0x6A], _lines[^3..]); // and the list reports a gadget it does not have
        Assert.False(a.Open7C);
        a.Uncover();
        Assert.Equal(0x14D, _lines[^1]);
        a.Cover80!.RemoveFromList(_view.Gadgets2C);
        EnbGadget.Destroy(a.Cover80);
        a.Cover80 = null;
        a.SetView(null, false);
        a.Release();
    }

    [Fact]
    public void AJoinedWindowLiesInTheOthersLayerAndGroup()
    {
        var a = new Window("a", _view, _log);
        var b = new Window("b", _view, _log);
        var c = new Window("c", _view, _log);
        var obj = new Obj();
        var box = new Box();
        b.Objects58.Add(obj, b.Scene44);
        b.Gadgets64.Add(box, 1, _view);
        b.JoinWindow(a);
        c.JoinWindow(b);
        Assert.Equal((a, a), (b.Local78, c.Local78));
        a.Open();
        b.Open();
        Assert.Equal((a, a.Key), (LayerOf(_view, obj), box.Group08));
        b.Close();
        c.JoinWindow(null);
        Assert.Same(c, c.Local78);

        // A click on a gadget of the group: the signal with the window's key as its sender.
        c.Open();
        Assert.Equal([null, a, b, c, null], LayersOf(_view));
        var e = new EnbGadgetGroupToFrontEvent { Group = a.Key };
        EnbSignalMap.Interface.Emit(a.Key, null, ref e);
        Assert.Equal([null, b, c, a, null], LayersOf(_view));
        b.BringToFront();
        Assert.Equal([null, c, a, b, null], LayersOf(_view));
        Assert.Empty(_lines);
        foreach (var window in (Window[])[a, b, c])
        {
            window.SetView(null, false);
            window.Release();
        }
    }

    [Fact]
    public void ACoverStandsInTheGroupOfTheWindowThatIsJoined()
    {
        var host = new Window("h", _view, _log);
        var guest = new Window("g", _view, _log);
        guest.JoinWindow(host);
        host.Open();
        guest.Open();
        guest.Cover();
        Assert.Equal(host.Key, guest.Cover80!.Group08);
        guest.Uncover();
        foreach (var window in (Window[])[guest, host])
        {
            window.SetView(null, false);
            window.Release();
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void AWindowKeepsItsClientInAnotherView()
    {
        var other = new Client();
        var next = new View { Client4C = other };
        next.InitializeClientViewRenderResources();
        var window = new Window("w", _view, _log);
        Assert.Same(_client, window.Client40);
        window.SetView(next, false);
        Assert.Same(_client, window.Client40);
        window.SetView(null, false);
        window.Release();
        next.ReleaseClientViewRenderResources();
        Assert.Empty(_lines);
    }

    [Fact]
    public void AWindowCanLieInTheTopOrTheBottomLayer()
    {
        var a = new Window("a", _view, _log) { Layer74 = 1 };
        var b = new Window("b", _view, _log) { Layer74 = 2 };
        Obj top = new(), bottom = new();
        a.Objects58.Add(top, a.Scene44);
        b.Objects58.Add(bottom, b.Scene44);
        a.Open();
        b.Open();
        var list = _view.GetSortList()!;
        Assert.Same(list.BaseLayer, list.RenderObjMap.Find(top)!.Value);
        Assert.Same(list.BottomLayer, list.RenderObjMap.Find(bottom)!.Value);
        Assert.Null(list.Sharing); // nobody's once they are open
        // Not in the original client: where one of its windows stands for a window of these two layers only that one's objects are not drawn; the layers know no window.
        var replaced = EnbUiLayeredSortList.Replaced;
        Obj nobodys = new();
        var sort = new EnbLocalInterfaceSort(_view, true);
        nobodys.AddToScene(_view.GetScene()!);
        sort.Close();
        try
        {
            foreach (var window in (Window[])[a, b])
            {
                EnbUiLayeredSortList.Replaced = ui => ui == window;
                Assert.Equal((window == a, window == b, false), (list.IsLeftOut(top), list.IsLeftOut(bottom), list.IsLeftOut(nobodys)));
            }
            // What is put beside an object of such a window (a gadget that flashes does it) is that window's too.
            Obj beside = new();
            var its = new EnbLocalInterfaceSort(top);
            beside.AddToScene(_view.GetScene()!);
            its.Close();
            EnbUiLayeredSortList.Replaced = ui => ui == a;
            Assert.Equal((true, false), (list.IsLeftOut(beside), list.IsLeftOut(nobodys)));
            beside.RemoveFromScene();
            EnbUiLayeredSortList.Replaced = null;
            Assert.False(list.IsLeftOut(top) || list.IsLeftOut(bottom));
        }
        finally
        {
            EnbUiLayeredSortList.Replaced = replaced;
            nobodys.RemoveFromScene();
        }
        foreach (var window in (Window[])[a, b])
        {
            window.SetView(null, false);
            window.Release();
        }
    }

    [Fact]
    public void AHundredWindowsLeaveNothingBehind()
    {
        EnbChatGadget.Keys = new Keys(_client);
        var scene = (EnbClientUiView)_view.GetScene()!;
        var obj = new Obj();
        long blocks = EnbMaterialBlocks.LiveOfThread;
        int refs = scene.RefCount, nodes = 0, groups = _view.Gadgets2C!.GroupCount;
        var keys = new HashSet<nuint>();
        for (int i = 0; i < 102; i++)
        {
            var window = new Window("w", _view, _log) { Logs = false };
            keys.Add(window.Key);
            var box = new Box();
            window.Gadgets64.Add(box, 3, _view);
            window.Objects58.Add(obj, window.Scene44);
            _view.Attach(window);
            window.Open();
            _view.UpdateView();
            if (i % 2 == 0)
            {
                window.Cover();
                window.Uncover();
            }
            window.Release();
            window.SetView(null, false);
            Assert.True(window.Freed && box.Gone);
            if (i == 1) nodes = EnbBridgeMeshPoolNode.TotalCount;
        }
        Assert.True(keys.Count < 102); // a key that is given back is another window's
        Assert.Equal((refs, 1, blocks, nodes), (scene.RefCount, obj.RefCount, EnbMaterialBlocks.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount));
        Assert.Equal((0, 0, 0, 2), (_view.Dispatcher04.Count, _view.GetSortList()!.UiMap.Count, _view.GetSortList()!.RenderObjMap.Count, LayersOf(_view).Count));
        Assert.Equal(groups, _view.Gadgets2C!.GroupCount);
        Assert.Empty(_lines);
        EnbSignalMap.FreeKey(((Keys)EnbChatGadget.Keys).SignalKey);
    }

    // ---- the views ----

    [Fact]
    public void AViewStepsItsWindowsWithTheListOnTheirLayer()
    {
        var a = new Window("a", _view, _log);
        var b = new Window("b", _view, _log);
        var c = new Window("c", _view, _log);
        foreach (var window in (Window[])[a, b, c]) _view.Attach(window);
        Assert.Equal((2, 3), (a.Count3C, WindowsOf(_view).Count));
        a.Open();
        c.Open();
        c.JoinWindow(a);
        _log.Clear();
        _view.UpdateView();
        Assert.Equal(["a step a", "b closed", "c step a"], _log);
        Assert.Null(_view.GetSortList()!.Current);
        // One that leaves in its own step: the others have the next frame.
        a.OnStep = w => w.SetView(null, false);
        _log.Clear();
        _view.UpdateView();
        Assert.Equal(["a step a", "a close"], _log);
        Assert.Equal((1, 2), (a.Count3C, WindowsOf(_view).Count));
        c.JoinWindow(null);
        _log.Clear();
        _view.UpdateView();
        Assert.Equal(["b closed", "c step c"], _log);
        a.Release();

        // One that throws leaves the list as it was.
        c.OnStep = _ => throw new InvalidOperationException();
        Assert.Throws<InvalidOperationException>(_view.UpdateView);
        Assert.Null(_view.GetSortList()!.Current);

        Assert.False(_view.Detach(null));
        Assert.False(_view.Detach(a));
        Assert.Equal([0x71], _lines);
        // The view goes: its windows leave it, closed; the makers' counts stay.
        _log.Clear();
        _view.ReleaseClientViewRenderResources();
        Assert.Equal(["c close"], _log);
        Assert.Equal((null, null, 1, 1), (_view.Windows08.Head, _view.Client4C, b.Count3C, c.Count3C));
        Assert.Equal((null, false), (c.View48, c.Open7C));
        _view.Destroy();
        Assert.Equal((null, null), (_view.Gadgets2C, _view.Camera20));
        Assert.Equal([0x71], _lines);
        b.Release();
        c.Release();
    }

    [Fact]
    public void AWindowWhoseLastCountIsTheViewsIsFreedWithIt()
    {
        var window = new Window("w", (IEnbInterfaceClient?)null, _log);
        _view.Attach(window);
        window.Release();
        Assert.False(window.Freed);
        Assert.True(_view.Detach(window));
        Assert.True(window.Freed);
        Assert.Empty(_lines);
        // Freed while it is open: closed first.
        var open = new Window("o", _view, _log);
        var box = new Box();
        open.Gadgets64.Add(box, 5, _view);
        open.Open();
        int groups = _view.Gadgets2C!.GroupCount;
        open.Release();
        Assert.Equal([0x8D], _lines);
        Assert.Equal((false, 0, true, groups - 1), (open.Open7C, _view.Dispatcher04.Count, box.Gone, _view.Gadgets2C.GroupCount));
    }

    [Fact]
    public void AViewThatGoesWithAWindowInItSaysSo()
    {
        var window = new Window("w", _view, _log);
        _view.Attach(window);
        _view.Destroy();
        Assert.Equal([0x28], _lines);
        Assert.Null(_view.Windows08.Head);
        window.SetView(null, false);
        Assert.Equal(2, window.Count3C); // the count the view had stays, as in retail
        window.Release();
        window.Release();
    }

    [Fact]
    public void AStepTakesNothingFromTheHeap()
    {
        var a = new Window("a", _view, _log) { Logs = false };
        var b = new Window("b", _view, _log) { Logs = false };
        var box = new Box();
        a.Gadgets64.Add(box, 3, _view);
        _view.Attach(a);
        _view.Attach(b);
        a.Open();
        var e = new EnbInputEvent { Key = (ushort)box.Number04 };
        _view.UpdateView();
        EnbAllocations.None(1000, () =>
        {
            _view.UpdateView();
            _view.Dispatcher04.Dispatch(in e);
            _view.ToInterface(new Vector2(0.3f, 0.4f));
            a.BringToFront();
            b.BringToFront();
        });
        Assert.Equal(3, a.LastId);
        foreach (var window in (Window[])[a, b])
        {
            window.SetView(null, false);
            window.Release();
        }
    }

    [Fact]
    public void APlaceOnTheScreenIsAPlaceInTheInterface()
    {
        Assert.Equal((new Vector2(-320f, -240f), new Vector2(320f, 240f)), (_view.UiBoundsMin38, _view.UiBoundsMax40));
        Assert.Equal(new Vector2(-320f, 240f), _view.ToInterface(Vector2.Zero));
        Assert.Equal(new Vector2(320f, -240f), _view.ToInterface(Vector2.One));
        Assert.Equal(new Vector2(-160f, 120f), _view.ToInterface(new Vector2(0.25f, 0.25f)));
        _view.GetBounds(out var least, out var most);
        Assert.Equal((_view.UiBoundsMin38, _view.UiBoundsMax40), (least, most));
        Assert.Equal(_view.UiBoundsMax40, ((IEnbGadgetView)_view).Size40);
        // Each product is a float before the corner comes to it.
        (_view.UiBoundsMin38, _view.UiBoundsMax40) = (new Vector2(-0.3f, -0.7f), new Vector2(0.1f, 0.9f));
        float x = (float)(0.1f + 0.3f) * 0.1f, y = (float)(-0.7f - 0.9f) * 0.7f;
        Assert.Equal(new Vector2(x + -0.3f, y + 0.9f), _view.ToInterface(new Vector2(0.1f, 0.7f)));
    }

    [Fact]
    public void TheKindsOfViews()
    {
        Assert.Equal((_view, _view, _view.Scene24), ((object?)_view.AsUiView(), _view.AsClientView(), _view.GetBoundSceneObject()));
        Assert.Same(_view, _view.GetClientViewBase());
        Assert.Same(_view.Gadgets2C, _view.GetClientViewBase()!.Object2C);
        var plain = new PlainView();
        Assert.Equal((plain, null), ((object?)plain.AsUiView(), plain.AsClientView()));
        var main = new EnbMainView();
        Assert.Null(main.Client4C);
        main.Client = _client;
        Assert.Same(_client, main.Client4C);
        Assert.Same(main, main.AsClientView());
    }

    // ---- interface_scene.cpp ----

    [Fact]
    public void AnObjectGoesIntoTheLayerThatIsTheListsNow()
    {
        var scene = (EnbClientUiView)_view.GetScene()!;
        var list = _view.GetSortList()!;
        var window = new Window("w", _view, _log);
        Obj inside = new(), outside = new();
        list.SetCurrentInterface(window);
        scene.AddRenderObject(inside);
        Assert.Same(window, LayerOf(_view, inside));
        list.SetCurrentInterface(null);
        scene.AddRenderObject(outside);
        Assert.Equal([0x1F7], _lines);
        Assert.Same(list.BaseLayer, list.RenderObjMap.Find(outside)!.Value);
        scene.RemoveRenderObject(inside);
        scene.RemoveRenderObject(outside);
        Assert.Equal((0, 1, 1, null), (list.RenderObjMap.Count, inside.RefCount, outside.RefCount, inside.PeekScene()));

        // The scenes in windows: their polygons count.
        var pip = new EnbSimpleSceneClass();
        var camera = new EnbCameraClass();
        Assert.False(_view.AddPipScene(pip, camera, 50f, 1));
        Assert.Equal([0x1F7, 0x224], _lines);
        list.SetCurrentInterface(window);
        Assert.True(_view.AddPipScene(pip, camera, 50f, 1));
        list.SetCurrentInterface(null);
        float before = EnbPredictiveLodOptimizer.TotalCost;
        scene.CheckVisibility(camera);
        Assert.Equal(before + 50f, EnbPredictiveLodOptimizer.TotalCost);
        Assert.True(scene.VisibilityChecked);
        EnbPredictiveLodOptimizer.TotalCost = before;
        Assert.True(_view.RemovePipScene(pip));
        Assert.False(_view.RemovePipScene(pip));
        Assert.Equal((0f, 0x243), (list.PipPolyBudget, _lines[^1]));
        Assert.False(new View().AddPipScene(pip, camera, 50f, 1));
        Assert.False(new View().RemovePipScene(pip));

        window.SetView(null, false);
        window.Release();
        scene.AddRef();
        _view.ReleaseClientViewRenderResources();
        Assert.False(list.Freed);
        scene.ReleaseRef();
        Assert.True(list.Freed);
    }

    [Fact]
    public void TheLocalSortIsOpenedOnAListASceneOrAView()
    {
        var scene = (EnbClientUiView)_view.GetScene()!;
        var list = _view.GetSortList()!;
        var window = new Window("w", _view, _log);
        list.SetCurrentInterface(window);
        for (int kind = 0; kind < 4; kind++)
        {
            foreach (bool top in (ReadOnlySpan<bool>)[true, false])
            {
                var sort = kind switch
                {
                    0 => new EnbLocalInterfaceSort(list, top),
                    1 => new EnbLocalInterfaceSort(scene, top),
                    2 => new EnbLocalInterfaceSort((IEnbSceneClass)scene, top),
                    _ => new EnbLocalInterfaceSort(_view, top),
                };
                Assert.Same(top ? list.BaseLayer : list.BottomLayer, list.Current);
                sort.Close();
                Assert.Same(window, list.Current!.Interface);
            }
        }
        Assert.Empty(_lines);
        new EnbLocalInterfaceSort((EnbUiLayeredSortList?)null, true).Close();
        new EnbLocalInterfaceSort((EnbClientUiView?)null, true).Close();
        new EnbLocalInterfaceSort((IEnbSceneClass?)null, true).Close();
        new EnbLocalInterfaceSort((IEnbSceneClass)_view.Scene24!, true).Close();
        new EnbLocalInterfaceSort((EnbUiView?)null, true).Close();
        new EnbLocalInterfaceSort(new View(), true).Close();
        Assert.Equal([0x5B, 0x64, 0x71, 0x72, 0x82, 0x85], _lines);
        list.SetCurrentInterface(null);
        window.SetView(null, false);
        window.Release();
    }

    // ---- the picture ----

    private sealed class ProbeScene(List<string> log, string name, EnbSimpleSceneClass under) : EnbSimpleSceneClass
    {
        public override void CheckVisibility(EnbCameraClass camera) => log.Add($"{name} checked {under.VisibilityChecked}");
        public override void CustomizedRender(ref EnbRenderInfoClass rinfo, EnbDX8Wrapper dx8) => log.Add(name + " drawn");
    }

    /// <summary>An object that notes when it is drawn.</summary>
    private sealed class Drawn(List<string> log, EnbClientUiView scene) : EnbRenderObjClass
    {
        public override void Render(ref EnbRenderInfoClass rinfo) => log.Add($"object {scene.Byte98} {scene.Byte99}");
        public override bool IsReallyVisible() => true;
        public override EnbRenderObjClass Clone() => this;
        public override int GetClassId() => 5;
        public override bool IsForceVisible() => true;
    }

    [Fact]
    public void ThePictureIsTheInterfaceAndWhatLiesOverIt()
    {
        var list = new EnbStaticSortList();
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), ResolutionWidth = 640, ResolutionHeight = 480 };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
        EnbWW3D.StaticSortList = EnbWW3D.DefaultStaticSortList = list;
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        try
        {
            var scene = (EnbClientUiView)_view.GetScene()!;
            var window = new Window("w", _view, _log);
            window.Objects58.Add(new Drawn(_log, scene), scene);
            window.Open();
            _view.Scene24!.ReleaseRef();
            _view.Scene24 = new ProbeScene(_log, "over", scene);
            _log.Clear();
            Assert.Equal(0, _view.Render(true));
            Assert.Equal(["over checked True", "object False True", "over drawn"], _log);
            Assert.Equal((true, false), (scene.Byte98, scene.Byte99));
            Assert.Same(list, EnbWW3D.StaticSortList);
            Assert.Empty(_lines);
            // Drawn by itself it draws nothing.
            _log.Clear();
            EnbWW3D.BeginRender(false, true, Vector3.Zero, null);
            EnbWW3D.RenderScene(scene, _view.Camera20!, false, false, Vector3.Zero);
            EnbWW3D.EndRender(false);
            Assert.Empty(_log);
            Assert.Equal([0x93], _lines);
            // Its layers are drawn: not its objects once more.
            scene.Byte99 = true;
            EnbWW3D.BeginRender(false, true, Vector3.Zero, null);
            EnbWW3D.RenderScene(scene, _view.Camera20!, false, false, Vector3.Zero);
            EnbWW3D.EndRender(false);
            scene.Byte99 = false;
            Assert.Empty(_log);
            Assert.Equal([0x93], _lines);
            window.SetView(null, false);
            window.Release();
        }
        finally
        {
            EnbWW3D.Initialized = false;
            EnbWW3D.MeshRenderer = null;
            EnbWW3D.StaticSortList = EnbWW3D.DefaultStaticSortList = null;
            EnbWW3D.SortingRenderer = null;
            EnbWW3D.CurrentCamera = null;
        }
    }
}
