using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The place in the frame for Next's own windows (EnbOwnInterface): drawn over the client's windows and under the mouse, the first look at the input, and a window of the client that is not shown because Next has one. The place
/// in the main view's frame is in EnbMainViewHostTests, the one before the login in EnbCharacterViewTests.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbNextHooksTests : IDisposable
{
    internal sealed class Own : IEnbOwnWindow
    {
        public readonly List<string> Calls = [];
        public Action<EnbUiView>? OnDraw;
        public Func<EnbInputEvent, bool>? OnTake;
        public bool Mouse;
        public readonly HashSet<nuint> Windows = [];
        public Exception? Throws;

        private void Throw()
        {
            if (Throws is not null) throw Throws;
        }

        public void Draw(EnbUiView view)
        {
            Calls.Add("draw");
            Throw();
            OnDraw?.Invoke(view);
        }

        public void Rests(bool first)
        {
            Calls.Add(first ? "rests" : "still rests");
            Throw();
        }

        public bool Take(in EnbInputEvent e)
        {
            Calls.Add($"take {e.Key:X}{((e.Flags & 0x1000) != 0 ? " up" : "")}");
            Throw();
            return OnTake?.Invoke(e) == true;
        }

        public readonly HashSet<EnbGadget> Lines = [];
        public bool Hears(EnbGadget gadget) { Throw(); return Lines.Contains(gadget); }

        public bool HasMouse { get { Throw(); return Mouse; } }
        public bool Replaces(nuint window) { Throw(); return Windows.Contains(window); }
    }

    private sealed class Mouse : EnbMouseHandler
    {
        public override void Destroy() { }
        public override void GetPosition(out float x, out float y) => (x, y) = (0.5f, 0.5f);
        public override void SetPosition(float x, float y) { }
    }

    private sealed class Keyboard : EnbKeyboardHandler
    {
        public override void Destroy() { }
        public override bool Query(int key, int withModifiers) => false;
        public override bool SetRepeat(bool on) => false;
    }

    private sealed class Listener : IEnbGadgetListener
    {
        public readonly List<(uint Events, uint Number)> Got = [];
        public Action<EnbGadget>? Then;
        public void OnGadgetEvent(uint events, ref EnbInputEvent e, EnbGadget gadget)
        {
            Got.Add((events, gadget.Number04));
            Then?.Invoke(gadget);
        }
    }

    private sealed class Plain : EnbUiView
    {
        public bool Waits;
        public override bool IsWaiting => Waits;

        public Plain(EnbClientUiList list)
        {
            View1C = new EnbClientUiView(list);
            Scene24 = new EnbSimpleSceneClass();
            Camera20 = new EnbCameraClass();
            Camera28 = new EnbCameraClass();
        }
    }

    private readonly EnbKeyboardHandler? _keyboardBefore = EnbInputHandlers.Keyboard;
    private readonly EnbMouseHandler? _mouseBefore = EnbInputHandlers.Mouse;
    private readonly EnbInputState? _stateBefore = EnbInputHandlers.State;
    private readonly EnbW3DAssetManager? _assetsBefore = EnbW3DAssetManager.Instance;
    private readonly Keyboard _keyboard = new();
    private readonly EnbGadgetListManager _manager = new();
    private readonly Own _own = new();
    private readonly Listener _listener = new();

    public EnbNextHooksTests()
    {
        EnbInputHandlers.Keyboard = _keyboard;
        EnbInputHandlers.Mouse = new Mouse();
        EnbInputHandlers.State = new EnbInputState();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) };
        EnbTimerOrigin.Reset(() => 5000);
        Clear();
    }

    private static void Clear()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = EnbGadget.EventGadget = EnbGadget.FrontGadget = null;
        EnbGadget.EventFlags = 0;
    }

    public void Dispose()
    {
        EnbOwnInterface.CloseAll();
        EnbOwnInterface.Failed = null;
        Clear();
        EnbInputHandlers.Keyboard = _keyboardBefore;
        EnbInputHandlers.Mouse = _mouseBefore;
        EnbInputHandlers.State = _stateBefore;
        EnbW3DAssetManager.Instance = _assetsBefore;
        EnbTimerOrigin.Reset();
    }

    private EnbRectGadget Add(nuint window)
    {
        var gadget = new EnbRectGadget(0, 0, 640, 480, 0x1FF) { Listener18 = _listener };
        gadget.AddToList(_manager, window);
        return gadget;
    }

    private static void Put(ushort key, ushort flags = 0)
    {
        EnbInputHandlers.State!.Events[EnbInputHandlers.State.Write] = new EnbInputEvent { Key = key, Flags = flags, X = 0.5f, Y = 0.5f, Time = 9 };
        EnbInputHandlers.State.Write++;
    }

    /// <summary>The loading map is the client's alone: nothing of Next's is drawn or under the mouse, no press goes there, but the release of an earlier one does.</summary>
    [Fact]
    public void WhileTheClientShowsItsOwnPictureNextRests()
    {
        var view = new Plain(new EnbClientUiList());
        _own.Mouse = true;
        _own.OnTake = _ => true;
        EnbOwnInterface.Open(_own);
        EnbOwnInterface.Draw(view);
        Assert.True(EnbOwnInterface.HasMouse);
        view.Waits = true;
        EnbOwnInterface.Draw(view);
        EnbOwnInterface.Draw(view);
        Assert.False(EnbOwnInterface.HasMouse);
        Assert.False(EnbOwnInterface.Take(new EnbInputEvent { Key = 1 }));
        Assert.True(EnbOwnInterface.Take(new EnbInputEvent { Key = 1, Flags = 0x1000 }));
        Assert.True(EnbOwnInterface.IsOpen(_own));
        view.Waits = false;
        EnbOwnInterface.Draw(view);
        Assert.True(EnbOwnInterface.HasMouse);
        Assert.True(EnbOwnInterface.Take(new EnbInputEvent { Key = 1 }));
        view.Waits = true;
        EnbOwnInterface.Draw(view);
        Assert.Equal(["draw", "rests", "still rests", "take 1 up", "draw", "take 1", "rests"], _own.Calls);

        // A fault there closes that window alone, as in its drawing.
        var fails = new Own { Throws = new InvalidOperationException() };
        EnbOwnInterface.Open(fails);
        EnbOwnInterface.Draw(view);
        Assert.False(EnbOwnInterface.IsOpen(fails));
        Assert.True(EnbOwnInterface.IsOpen(_own));

        // Without a window and a view it begins anew.
        EnbOwnInterface.CloseAll();
        EnbOwnInterface.Open(_own);
        Assert.True(EnbOwnInterface.HasMouse);
    }

    /// <summary>The one rule for all who wait for a release: it comes, once, also when the queue was emptied, when the event never came, or when the button is pressed again before anybody has looked. What nobody has heard pressed goes with the queue, as in retail.</summary>
    [Fact]
    public void AReleaseAlwaysComes()
    {
        var keys = new EnbSymbolChatTests.Buttons();
        EnbInputHandlers.Keyboard = keys;
        EnbOwnInterface.Open(_own);
        void Run() => EnbGadget.RunInput(_manager);
        foreach (ushort button in new ushort[] { 1, 2, 4, 0x1B })
        {
            void Hold()
            {
                keys.Down = button;
                Put(button);
                Run();
                Run();
                Assert.Equal([$"take {button:X}"], _own.Calls); // held: nothing comes by itself
                _own.Calls.Clear();
                keys.Down = 0;
            }

            string up = $"take {button:X} up";
            Hold();
            Put('Q');
            Put('Q', 0x1000);
            Put(button, 0x1000);
            Put(button);
            Put(button, 0x1000);
            EnbInputHandlers.Flush();
            for (int i = 0; i < 4; i++) Run();
            Assert.Equal([up], _own.Calls);
            _own.Calls.Clear();

            Hold();
            for (int i = 0; i < 3; i++) Run();
            Assert.Equal([up], _own.Calls);
            _own.Calls.Clear();
            if (button == 0x1B) continue; // a key repeats

            Hold();
            Put(button);
            Put(button, 0x1000);
            for (int i = 0; i < 5; i++) Run();
            Assert.Equal([up, $"take {button:X}", up], _own.Calls);
            _own.Calls.Clear();
        }

        // A key that is held (a step in a station) is let go of too, when the queue is emptied.
        Put('W');
        Run();
        Put('W', 0x1000);
        EnbInputHandlers.Flush();
        Run();
        Assert.Equal(["take 57", "take 57 up"], _own.Calls);
        EnbInputHandlers.Flush();
        Assert.Equal(EnbInputHandlers.State!.Read, EnbInputHandlers.State.Write);

        // A gadget of the client's that holds the button.
        EnbOwnInterface.CloseAll();
        var gadget = Add(7);
        _listener.Then = g => EnbGadget.StickyLeft = g;
        keys.Down = 1;
        Put(1);
        Run();
        _listener.Then = null;
        _listener.Got.Clear();
        keys.Down = 0;
        Run();
        Assert.Contains(_listener.Got, g => (g.Events & 4) != 0 && g.Number == gadget.Number04);
    }

    [Fact]
    public void NextLooksAtTheInputFirst()
    {
        var gadget = Add(7);
        EnbOwnInterface.Open(_own);
        _own.OnTake = e => e.Key is 'A' or 1;
        Put('A');
        Put('A', 0x1000);
        Put(1);
        Put('B');
        Put('C');
        // What is Next's goes, all in one step, and the first that is not is the client's.
        EnbGadget.RunInput(_manager);
        Assert.Equal('B', EnbGadget.LastEvent.Key);
        Assert.Equal(["take 41", "take 41 up", "take 1", "take 42"], _own.Calls);
        Assert.Equal([(0x100u, gadget.Number04)], _listener.Got);
        EnbGadget.RunInput(_manager);
        Assert.Equal('C', EnbGadget.LastEvent.Key);
        // Only Next's in the queue: a frame without a key, with the mouse where it is.
        _listener.Got.Clear();
        _own.Calls.Clear();
        Put(1);
        EnbGadget.RunInput(_manager);
        var e = EnbGadget.LastEvent;
        Assert.Equal((0, 0.5f, 0u), (e.Key, e.X, e.Time));
        Assert.Equal([(0x88u, gadget.Number04)], _listener.Got);
        Put(1, 0x1000);
        EnbGadget.RunInput(_manager);
        // Without a key nobody is asked.
        _own.Calls.Clear();
        EnbGadget.RunInput(_manager);
        Assert.Empty(_own.Calls);
        // The middle button, which no gadget of the client has, is Next's too when it wants it.
        Put(0x10);
        EnbGadget.RunInput(_manager);
        Assert.Equal(["take 10"], _own.Calls);
    }

    [Fact]
    public void UnderSomethingOfNextsNothingOfTheClientIsUnderTheMouse()
    {
        var gadget = Add(7);
        EnbOwnInterface.Open(_own);
        EnbGadget.RunInput(_manager);
        Assert.Equal(1, _manager.UnderMouse3C.Count);
        Assert.Equal(4u, gadget.Flags2C & 4);
        _own.Mouse = true;
        _listener.Got.Clear();
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.Equal(0, _manager.UnderMouse3C.Count);
        Assert.Equal(0u, gadget.Flags2C & 4);
        Assert.Empty(_listener.Got);
        Put(1, 0x1000);
        EnbGadget.RunInput(_manager);
        // A key is no matter of the mouse.
        Put('B');
        EnbGadget.RunInput(_manager);
        Assert.Equal([(0x100u, gadget.Number04)], _listener.Got);
        // A gadget that holds the button hears that it is let go of.
        _own.Mouse = false;
        _listener.Then = g => EnbGadget.StickyLeft = g;
        Put(1);
        EnbGadget.RunInput(_manager);
        _own.Mouse = true;
        _listener.Then = null;
        _listener.Got.Clear();
        Put(1, 0x1000);
        EnbGadget.RunInput(_manager);
        Assert.Contains(_listener.Got, g => (g.Events & 4) != 0 && g.Number == gadget.Number04);
    }

    [Fact]
    public void AWindowThatNextHasGetsNoInputAndTheOneBehindItDoes()
    {
        var behind = Add(7);
        var window = Add(8);
        EnbOwnInterface.Open(_own);
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.Equal(window.Number04, _listener.Got.Single().Number);
        _own.Windows.Add(8);
        _listener.Got.Clear();
        Put(1);
        EnbGadget.RunInput(_manager);
        Put('B');
        EnbGadget.RunInput(_manager);
        Assert.All(_listener.Got, g => Assert.Equal(behind.Number04, g.Number));
        Assert.Equal(2, _listener.Got.Count);
        Assert.Equal((0u, 4u), (window.Flags2C & 4, behind.Flags2C & 4));
        // It is asked anew: the classic one again.
        _own.Windows.Clear();
        EnbGadget.RunInput(_manager);
        Assert.Equal(4u, window.Flags2C & 4);
        // Alone, a key of the client goes to nobody while it is replaced.
        behind.RemoveFromList(_manager);
        _own.Windows.Add(8);
        _listener.Got.Clear();
        Put('B');
        EnbGadget.RunInput(_manager);
        Assert.Empty(_listener.Got);
    }

    /// <summary>What an item of a window of Next's is let go on: by the place, in the client's order, also while Next has the mouse; nothing that is off or that Next stands for; the flags of the frame stay.</summary>
    [Fact]
    public void WhatLiesAtAPlaceIsFoundWhileNextHasTheMouse()
    {
        Assert.Null(EnbGadget.At(null, .5f, .5f));
        var behind = Add(7);
        var window = Add(8);
        var half = new EnbRectGadget(0, 0, 320, 480, 0x1FF);
        half.AddToList(_manager, 9);
        EnbOwnInterface.Open(_own);
        _own.Mouse = true;
        EnbGadget.RunInput(_manager);
        uint flags = behind.Flags2C;
        Assert.Null(EnbGadget.FindUnderMouse(_manager, true, false));
        Assert.Same(half, EnbGadget.At(_manager, .25f, .75f));
        Assert.Same(window, EnbGadget.At(_manager, .75f, .25f));
        half.SetEnabled(false);
        Assert.Same(window, EnbGadget.At(_manager, .25f, .75f));
        _own.Windows.Add(8);
        Assert.Same(behind, EnbGadget.At(_manager, .25f, .75f));
        behind.SetEnabled(false);
        Assert.Null(EnbGadget.At(_manager, .5f, .5f));
        behind.SetEnabled(true);
        Assert.Equal((flags, 0), (behind.Flags2C, _manager.UnderMouse3C.Count));
    }

    /// <summary>A line of a replaced window that Next shows gets its keys, in the client's own order, and nothing of the mouse; the rest of that window gets nothing (nobody could begin to type in the chat).</summary>
    [Fact]
    public void ALineThatNextShowsGetsItsKeys()
    {
        var other = Add(8);
        var line = Add(8);
        var behind = Add(7);
        _own.Windows.Add(8);
        EnbOwnInterface.Open(_own);
        void Key(params uint[] who)
        {
            _listener.Got.Clear();
            Put('B');
            EnbGadget.RunInput(_manager);
            Assert.Equal(who, _listener.Got.Select(static g => g.Number));
        }

        Key(behind.Number04);
        behind.RemoveFromList(_manager);
        Key();
        _own.Lines.Add(line);
        Key(line.Number04);
        Assert.Equal(0u, line.Flags2C & 4);
        _listener.Got.Clear();
        Put(1);
        EnbGadget.RunInput(_manager);
        Assert.Empty(_listener.Got);
        // Next's window has the first look all the same.
        _own.OnTake = _ => true;
        Key();
        _own.OnTake = null;
        // A fault there closes that window, and the client's is its own again.
        _own.Throws = new InvalidOperationException();
        Key(other.Number04);
        Assert.False(EnbOwnInterface.IsOpen(_own));
    }

    private static void Device(Action work)
    {
        var assets = EnbW3DAssetManager.Instance;
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8 };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
        var sorted = new EnbStaticSortList();
        EnbWW3D.DefaultStaticSortList = sorted;
        EnbWW3D.StaticSortList = sorted;
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        dx8.ResolutionWidth = 640;
        dx8.ResolutionHeight = 480;
        int frames = EnbWW3D.FrameCount;
        try { work(); }
        finally
        {
            EnbW3DAssetManager.Instance = assets;
            EnbWW3D.Initialized = EnbWW3D.InRender = false;
            EnbWW3D.MeshRenderer = null;
            EnbWW3D.StaticSortList = EnbWW3D.DefaultStaticSortList = null;
            EnbWW3D.SortingRenderer = null;
            EnbWW3D.CurrentCamera = null;
            EnbWW3D.FrameCount = frames;
        }
    }

    [Fact]
    public void ItsPlaceInThePictureIsUnderTheMouse() => Device(() =>
    {
        var view = new Plain(new EnbClientUiList());
        EnbOwnInterface.Open(_own);
        _own.OnDraw = v => Assert.True(v == view && EnbWW3D.InRender && EnbWW3D.CurrentCamera != view.Camera28);
        view.Render(true);
        Assert.True(EnbOwnInterface.IsOpen(_own));         // what it asserts above threw nothing
        Assert.Equal(["draw"], _own.Calls);
        Assert.Same(view.Camera28, EnbWW3D.CurrentCamera);
        Assert.False(EnbWW3D.InRender);
    });

    /// <summary>One fault does not take all of Next's own windows away.</summary>
    [Fact]
    public void AFaultClosesThatWindowAloneAndTheFrameGoesOn() => Device(() =>
    {
        var view = new Plain(new EnbClientUiList());
        var told = new List<(IEnbOwnWindow, Exception)>();
        EnbOwnInterface.Failed = (window, fault) => { told.Add((window, fault)); throw new InvalidOperationException("the log is full"); };
        var gadget = Add(8);
        _own.Windows.Add(8);
        var (behind, front) = (new Own(), new Own());
        foreach (var step in (Action[])[() => view.Render(true), () => { Put('B'); EnbGadget.RunInput(_manager); }, () => EnbGadget.RunInput(_manager), () => EnbOwnInterface.Replaces(8)])
        {
            _own.Throws = new InvalidOperationException("own");
            foreach (var window in (Own[])[behind, _own, front])
            {
                Assert.True(EnbOwnInterface.Open(window));
                window.Calls.Clear();
            }
            _listener.Got.Clear();
            step();
            Assert.Equal((true, false, true), (EnbOwnInterface.IsOpen(behind), EnbOwnInterface.IsOpen(_own), EnbOwnInterface.IsOpen(front)));
            Assert.Equal(front.Calls, behind.Calls); // both were asked
            Assert.False(EnbWW3D.InRender);
            Assert.Equal((_own, _own.Throws), Assert.Single(told));
            told.Clear();
            EnbOwnInterface.CloseAll();
            Assert.Null(EnbUiLayeredSortList.Replaced);
        }
        // The key that was being asked about is the client's.
        EnbOwnInterface.Open(_own);
        Put('B');
        EnbGadget.RunInput(_manager);
        Assert.Contains((0x100u, gadget.Number04), _listener.Got);
    });

    [Fact]
    public void AWindowThatThrowsAtEachOpeningStaysClosedUntilTheNextSector()
    {
        int told = 0;
        EnbOwnInterface.Failed = (_, _) => told++;
        var other = new Own();
        _own.Throws = new InvalidOperationException("own");
        EnbOwnInterface.Open(other);
        for (int i = 0; i < EnbOwnInterface.Openings; i++)
        {
            Assert.True(EnbOwnInterface.Open(_own));
            Assert.False(EnbOwnInterface.HasMouse);
        }
        Assert.False(EnbOwnInterface.Open(_own));
        Assert.Equal((1, false, true), (told, EnbOwnInterface.IsOpen(_own), EnbOwnInterface.IsOpen(other)));
        EnbOwnInterface.NewSector();
        Assert.True(EnbOwnInterface.Open(_own));
        Assert.False(EnbOwnInterface.HasMouse);
        Assert.Equal(2, told);
        // One that the player closed was well: it is counted anew.
        for (int i = 0; i < 2 * EnbOwnInterface.Openings; i++)
        {
            _own.Throws = null;
            Assert.True(EnbOwnInterface.Open(_own));
            Assert.False(EnbOwnInterface.HasMouse);
            EnbOwnInterface.Close(_own);
            EnbOwnInterface.Close(_own); // it is closed
            _own.Throws = new InvalidOperationException("own");
            Assert.True(EnbOwnInterface.Open(_own));
            Assert.False(EnbOwnInterface.HasMouse);
        }
        Assert.Equal(2, told);
    }

    [Fact]
    public void TheWindowInFrontIsAskedFirstAndDrawnLast() => Device(() =>
    {
        var view = new Plain(new EnbClientUiList());
        var asked = new List<string>();
        Own Named(string name) => new() { OnTake = _ => { asked.Add(name); return false; }, OnDraw = _ => asked.Add("draw " + name) };
        var (a, b, c) = (Named("a"), Named("b"), Named("c"));
        foreach (var window in (Own[])[a, b, c, a]) Assert.True(EnbOwnInterface.Open(window)); // a comes to the front
        view.Render(true);
        Assert.False(EnbOwnInterface.Take(default));
        Assert.Equal(["draw b", "draw c", "draw a", "a", "c", "b"], asked);
        asked.Clear();
        c.OnTake = _ => true;
        Assert.True(EnbOwnInterface.Take(default));
        Assert.Equal(["a"], asked);
        c.Mouse = true;
        c.Windows.Add(5);
        Assert.Equal((true, true, false), (EnbOwnInterface.HasMouse, EnbOwnInterface.Replaces(5), EnbOwnInterface.Replaces(6)));
        // One that closes another and opens a new one while they are asked.
        asked.Clear();
        a.OnTake = _ => { EnbOwnInterface.Close(c); EnbOwnInterface.Open(Named("d")); return false; };
        Assert.False(EnbOwnInterface.Take(default));
        Assert.Equal(["b"], asked);
        Assert.Equal((false, false), (EnbOwnInterface.HasMouse, EnbOwnInterface.Replaces(5)));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) _ = EnbOwnInterface.HasMouse | EnbOwnInterface.Replaces(5);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    });

    [Fact]
    public void AWindowThatClosesAllIsTheLastOneAsked()
    {
        var (behind, front) = (new Own(), new Own { OnTake = _ => { EnbOwnInterface.CloseAll(); return false; } });
        EnbOwnInterface.Open(behind);
        EnbOwnInterface.Open(front);
        Assert.False(EnbOwnInterface.Take(default));
        Assert.Empty(behind.Calls);
        Assert.False(EnbOwnInterface.IsOpen(behind));
    }

    /// <summary>Also one that is open when the sector begins, with faults from the one before.</summary>
    [Fact]
    public void ANewSectorCountsAnew()
    {
        for (int round = 0; round < 2; round++)
        {
            _own.Throws = new InvalidOperationException("own");
            for (int i = 1; i < EnbOwnInterface.Openings; i++)
            {
                Assert.True(EnbOwnInterface.Open(_own));
                Assert.False(EnbOwnInterface.HasMouse);
            }
            _own.Throws = null;
            Assert.True(EnbOwnInterface.Open(_own));
            Assert.False(EnbOwnInterface.HasMouse);
            EnbOwnInterface.NewSector();
        }
        _own.Throws = new InvalidOperationException("own");
        Assert.False(EnbOwnInterface.HasMouse);
        Assert.True(EnbOwnInterface.Open(_own));
    }

    private sealed class Closer(IEnbOwnWindow other) : IEnbOwnWindow
    {
        private bool Close() { EnbOwnInterface.Close(other); return false; }
        public void Draw(EnbUiView view) => Close();
        public bool Take(in EnbInputEvent e) => Close();
        public bool HasMouse => Close();
        public bool Replaces(nuint window) => Close();
    }

    [Fact]
    public void AWindowThatIsClosedWhileAnotherIsAskedIsNotAskedAnyMore() => Device(() =>
    {
        var view = new Plain(new EnbClientUiList());
        var other = new Own { Mouse = true };
        other.Windows.Add(5);
        EnbOwnInterface.Open(new Closer(other));
        foreach (var step in (Func<bool>[])[() => EnbOwnInterface.HasMouse, () => EnbOwnInterface.Replaces(5), () => { view.Render(true); return other.Calls.Count != 0; }])
        {
            EnbOwnInterface.Open(other);
            Assert.False(step());
            Assert.False(EnbOwnInterface.IsOpen(other));
        }
    });

    private sealed class Window(EnbUiView view) : EnbInterfaceWindow(view, view.GetScene(), 0x84);

    [Fact]
    public void AWindowThatNextHasIsNotDrawn() => Device(() =>
    {
        var list = new EnbClientUiList();
        var plain = new Plain(list);
        var view = (EnbClientUiView)plain.View1C!;
        var ui = new Window(plain);
        var other = new Window(plain);
        EnbOwnInterface.Open(_own);
        _own.Windows.Add(ui.Key);
        var sub = list.List.UiMap.Find(ui)!.Value!;
        var rest = list.List.UiMap.Find(other)!.Value!;
        list.List.SetCurrentInterface(ui);
        var shown = new EnbNullRenderObjClass("n");
        list.List.RegisterRoot(shown);
        list.List.SetCurrentInterface(other);
        var second = new EnbNullRenderObjClass("n");
        list.List.RegisterRoot(second);
        list.List.Add(shown, 5);
        list.List.Add(second, 5);
        Assert.Equal((0x20u, 0u, 5u, 5u), (sub.LowestLevel, sub.HighestLevel, rest.LowestLevel, rest.HighestLevel));
        // Nor its picture-in-picture scenes (a face, a ship).
        (sub.LowestLevel, sub.HighestLevel) = (3, 9);
        EnbMainView.UpdateSceneCameraBinding(view, new EnbCameraClass());
        Assert.Equal((3u, 9u), (sub.LowestLevel, sub.HighestLevel));
        Assert.Equal((0x20u, 0u), (rest.LowestLevel, rest.HighestLevel));
        _own.Windows.Clear();
        EnbMainView.UpdateSceneCameraBinding(view, new EnbCameraClass());
        Assert.Equal((0x20u, 0u, 3u, 9u), (sub.LowestLevel, sub.HighestLevel, sub.MinLevel, sub.MaxLevel));
        list.List.Add(shown, 5);
        Assert.Equal((5u, 5u), (sub.LowestLevel, sub.HighestLevel));
        list.List.UnregisterRoot(shown);
        list.List.UnregisterRoot(second);
        foreach (var window in (Window[])[ui, other])
        {
            window.SetView(null, false);
            window.Release();
        }
    });

    [Fact]
    public void WithoutNextNothingIsAskedAndNothingMade()
    {
        Add(7).Listener18 = null;
        Assert.Null(EnbUiLayeredSortList.Replaced);
        for (int i = 0; i < 50; i++) EnbGadget.RunInput(_manager);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++) EnbGadget.RunInput(_manager);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        EnbOwnInterface.Open(_own);
        _own.Windows.Add(7);
        for (int i = 0; i < 50; i++) EnbGadget.RunInput(_manager);
        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++) EnbGadget.RunInput(_manager);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
