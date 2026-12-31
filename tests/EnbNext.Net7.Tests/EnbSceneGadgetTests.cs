using System.Numerics;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The gadgets of the pictures in a window (gd_pip_scene, gd_galaxy_map, gd_starmap, gd_ship_equip_pip) and the bar that asks for a number
/// (gd_selct.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSceneGadgetTests : IDisposable
{
    /// <summary>The client with its mouse, and a galaxy map, a star map and a ship in one. The picture lies from -100 to 100 and from -50 to 50.</summary>
    private sealed class World : IEnbInterfaceClient, IEnbInterfaceMouse, IEnbGalaxyMapPip, IEnbStarMapPip, IEnbShipEquipPip
    {
        public readonly List<string> Calls = [];
        public bool Quiet, Thing, HasClient = true, HasMouse = true;
        private readonly EnbPipPlace _place = new() { Left14 = -100f, Bottom18 = -50f, Right1C = 100f, Top20 = 50f, Width24 = 200f, Height28 = 100f };
        private void Say(string what)
        {
            if (!Quiet) Calls.Add(what);
        }

        public IEnbInterfaceClient? Client04 => HasClient ? this : null;
        public ref readonly EnbPipPlace Place14 => ref _place;
        public IEnbInterfaceMouse Mouse1274 => HasMouse ? this : null!;
        public int SetPicture00515120(int picture)
        {
            if (!Quiet) Calls.Add($"mouse {picture:x}");
            return 0;
        }
        public Vector2 Place14Mouse = new(0.5f, 0.25f);
        Vector2 IEnbInterfaceMouse.Place14 => Place14Mouse;
        public Vector2 Size1C => new(0.125f, 0.0625f);

        public bool HasThingUnderMouse() => Thing;
        public void GoToThing(bool back) => Say(back ? "go True" : "go False");
        public void Pan(in Vector2 way) => Way("pan", way);
        public void Turn(in Vector2 way) => Way("turn", way);
        public void Zoom(float way) => Way("zoom", new Vector2(way, 0f));
        public bool SelectThingUnderMouse()
        {
            Say("select");
            return Thing;
        }
        public bool FollowThingUnderMouse()
        {
            Say("follow");
            return Thing;
        }
        public void FollowShip(bool on) => Say(on ? "ship True" : "ship False");
        public Vector2 PlaceAt(in Vector2 point)
        {
            Way("at", point);
            return point * 8f;
        }
        public void MoveTo(Vector2 place) => Way("to", place);
        public bool Configure(EnbRenderObjClass? place, bool byBones) => false;
        public bool Show(EnbUiView? view, int polygons, uint level) => false;
        public bool Hide() => false;
        public void SetShip(EnbRenderObjClass? ship) { }
        public void Destroy() { }
        public void Turn(in Vector2 mouse, bool first) => Way(first ? "first" : "turn", mouse);
        private void Way(string what, Vector2 way)
        {
            if (!Quiet) Calls.Add(FormattableString.Invariant($"{what} {way.X:0.####} {way.Y:0.####}"));
        }

        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => throw new NotSupportedException();
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public void Restore00515400() { }
        public void Hide005153B0() { }
    }

    /// <summary>A window whose ToAscii gives the key itself.</summary>
    private sealed class Window : IEnbInputHost
    {
        public bool IsForeground() => true;
        public int GetMessageTime() => 0;
        public uint GetMessagePos() => 0;
        public uint GetTickCount() => 0;
        public uint GetCaretBlinkTime() => 500;
        public void GetCursorPos(out int x, out int y) => (x, y) = (0, 0);
        public void SetCursorPos(int x, int y) { }
        public void ScreenToClient(ref int x, ref int y) { }
        public void ClientToScreen(ref int x, ref int y) { }
        public void GetClientRect(out int l, out int t, out int r, out int b) => (l, t, r, b) = (0, 0, 1, 1);
        public short GetKeyState(int key) => 0;
        public short GetAsyncKeyState(int key) => 0;
        public int GetSwapButton() => 0;
        public int ToAscii(byte key, ReadOnlySpan<byte> state, out byte character)
        {
            character = key;
            return 1;
        }
        public int ShowCursor(bool show) => 0;
        public void SetCapture() { }
        public void ReleaseCapture() { }
        public void PostQuitMessage() { }
    }

    private sealed class Pointer : EnbMouseHandler
    {
        public Vector2 At = new(0.5f, 0.5f);
        public override void GetPosition(out float px, out float py) => (px, py) = (At.X, At.Y);
        public override void SetPosition(float px, float py) => At = new Vector2(px, py);
    }

    private sealed class Control : EnbKeyboardHandler
    {
        public bool Down;
        public override bool Query(int a, int b) => Down && a == 0x11 && b == 0;
    }

    private sealed class Listener : IEnbGadgetListener
    {
        public int Events;
        public void OnGadgetEvent(uint events, ref EnbInputEvent e, EnbGadget gadget) => Events++;
    }

    private sealed class View(EnbSimpleSceneClass scene, IEnbInterfaceMouse? mouse) : IEnbGadgetView
    {
        private EnbRenderLayer _layer = new() { Scene1C = scene };
        public Vector2 Size40 => default;
        public ref readonly EnbRenderLayer Layer00 => ref _layer;
        public IEnbSceneClass? GetScene() => _layer.Scene1C;
        public IEnbInterfaceMouse? GetMouse() => mouse;
    }

    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly IEnbInputHost? _hostBefore = EnbInputHandlers.Host;
    private readonly World _world = new();
    private readonly Pointer _mouse = new();
    private readonly Control _control = new();
    private readonly Listener _listener = new();
    private readonly EnbSimpleSceneClass _scene = new();

    public EnbSceneGadgetTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbInputHandlers.Host = new Window();
        EnbInputHandlers.Mouse = _mouse;
        EnbInputHandlers.Keyboard = _control;
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
    }

    public void Dispose()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbInputHandlers.Host = _hostBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        _setup.Dispose();
    }

    private T Use<T>(T gadget) where T : EnbGadget
    {
        gadget.SetListener(_listener);
        return gadget;
    }

    /// <summary>The mouse at a point 0..1 of the picture, from its upper left corner.</summary>
    private bool Move(EnbGadget gadget, float x, float y)
    {
        _mouse.At = new Vector2((x * 200f - 100f + 320f) / 640f, (240f - (50f - y * 100f)) / 480f);
        return gadget.HitTest(_mouse.At.X, _mouse.At.Y);
    }

    private bool Send(EnbGadget gadget, uint events, ushort key = 1, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags };
        return gadget.OnEvent(ref e, _mouse.At.X, _mouse.At.Y, events);
    }

    private string Calls()
    {
        string calls = string.Join(", ", _world.Calls);
        _world.Calls.Clear();
        return calls;
    }

    [Fact]
    public void TheMouseIsInThePicture()
    {
        var gadget = Use(new EnbShipEquipGadget(_world));
        Assert.Equal(0x1077u, gadget.EventMask10);
        Assert.True(Move(gadget, 0.25f, 0.75f));
        Assert.Equal((new Vector2(0.25f, 0.75f), _mouse.At, true), (gadget.Mouse38, gadget.ScreenMouse50, gadget.Inside49));
        foreach (var (x, y) in new[] { (0f, 0f), (1f, 1f) }) Assert.True(Move(gadget, x, y));
        Assert.Equal(Vector2.One, gadget.Mouse38);
        foreach (var (x, y) in new[] { (-0.01f, 0.5f), (1.01f, 0.5f), (0.5f, -0.01f), (0.5f, 1.01f) }) Assert.False(Move(gadget, x, y));
        Assert.Equal((Vector2.One, false), (gadget.Mouse38, gadget.Inside49));
        // Dragged with, it is followed outside too.
        gadget.Drags48 = true;
        Assert.False(Move(gadget, 1.25f, 0.5f));
        Assert.Equal((new Vector2(1.25f, 0.5f), Vector2.Zero), (gadget.Mouse38, gadget.Last40));
        // At an edge of the screen it goes on from the other one.
        Edge(new(0f, 0.25f), new(0.99f, 0.25f));
        Edge(new(1f, 0.25f), new(0.01f, 0.25f));
        Edge(new(0.25f, 0f), new(0.25f, 0.99f));
        Edge(new(0.25f, 1f), new(0.25f, 0.01f));
        gadget.SetEnabled(false);
        Assert.False(Move(gadget, 0.5f, 0.5f));
        Assert.Empty(_lines);
        EnbGadget.Destroy(gadget);
        Assert.Null(gadget.Scene30);

        gadget = new EnbShipEquipGadget(null);
        Assert.False(gadget.HitTest(0.5f, 0.5f));
        Assert.False(Send(gadget, 1));
        Assert.Equal([0x32, 0x40, 0x3D], _lines);
        EnbGadget.Destroy(gadget);

        void Edge(Vector2 at, Vector2 there)
        {
            _mouse.At = at;
            gadget.HitTest(at.X, at.Y);
            Assert.Equal(there, _mouse.At);
            var expected = new Vector2((there.X * 640f - 320f + 100f) / 200f, (50f - (240f - there.Y * 480f)) / 100f);
            Assert.Equal((expected, expected), (gadget.Mouse38, gadget.Last40));
        }
    }

    [Fact]
    public void WithoutAClientOrItsMouseThePictureOfTheMouseIsReported()
    {
        var gadget = Use(new EnbShipEquipGadget(_world));
        _world.HasMouse = false;
        Send(gadget, 1);
        _world.HasClient = false;
        Send(gadget, 4);
        gadget.Scene30 = null;
        Send(gadget, 0x10);
        Assert.Equal([0x97, 0x94, 0x93], _lines);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void TheGalaxyMapIsClickedDraggedTurnedAndZoomed()
    {
        var gadget = Use(new EnbGalaxyMapGadget(_world));
        Move(gadget, 0.5f, 0.5f);
        Assert.True(Send(gadget, 1));
        Assert.Same(gadget, EnbGadget.StickyLeft);
        Assert.Equal(new Vector2(0.5f), gadget.Last40);
        Assert.True(Send(gadget, 2));
        Assert.True(Send(gadget, 4));
        Assert.Null(EnbGadget.StickyLeft);
        Assert.Equal("mouse 18, go False, mouse 2", Calls());
        Assert.True(Send(gadget, 0x10));
        Assert.True(Send(gadget, 0x40));
        Assert.Equal("mouse 16, go True, mouse 2", Calls());
        _world.Thing = true;
        Send(gadget, 1);
        Assert.Equal("", Calls());
        // The first way only begins the drag; the last place stays until the second.
        Move(gadget, 0.5f, 0.75f);
        Send(gadget, 2);
        Assert.Equal(("mouse 18", new Vector2(0.5f), true), (Calls(), gadget.Last40, gadget.Drags48));
        Send(gadget, 2);
        Assert.Equal(("pan 0 -0.25", new Vector2(0.5f, 0.75f)), (Calls(), gadget.Last40));
        Send(gadget, 2);
        Assert.Equal("", Calls());
        _control.Down = true;
        Move(gadget, 0.25f, 0.75f);
        Send(gadget, 2);
        Assert.Equal("turn 0.25 0", Calls());
        Send(gadget, 4);
        Assert.Equal(("mouse 2", false), (Calls(), gadget.Drags48));
        _control.Down = false;
        Send(gadget, 0x10);
        Move(gadget, 0.25f, 0.5f);
        Send(gadget, 0x20);
        Assert.Equal(("", true), (Calls(), gadget.Drags48));
        Send(gadget, 0x20);
        Move(gadget, 0.25f, 0.75f);
        Send(gadget, 0x20);
        Move(gadget, 0.5f, 0.75f);
        Send(gadget, 0x20);
        Assert.Equal("zoom 0.25 0, mouse 16, zoom -0.25 0, mouse 17, zoom 0 0, mouse 17", Calls());
        // With control the right button turns as well.
        _control.Down = true;
        Move(gadget, 0.75f, 0.75f);
        Send(gadget, 0x20);
        Assert.Equal("turn -0.25 0", Calls());
        Send(gadget, 0x40);
        Send(gadget, 0x10);
        Move(gadget, 0.5f, 0.75f);
        Send(gadget, 0x20);
        Assert.Equal("mouse 2, mouse 18", Calls());
        Send(gadget, 0x40);
        Calls();
        Rest(gadget);
        gadget = new EnbGalaxyMapGadget(null);
        Assert.False(Send(gadget, 1));
        Assert.Equal([0x32, 0x3D, 0x4C], _lines);
        EnbGadget.Destroy(gadget);
    }

    /// <summary>What the three have in common: what they do not take, and what they do for another gadget that holds the button.</summary>
    private void Rest(EnbPipSceneGadget gadget)
    {
        // The window hears of each event that is taken.
        int events = _listener.Events;
        foreach (uint one in new uint[] { 1, 2, 4, 0x10, 0x20, 0x40 }) Assert.True(Send(gadget, one));
        Assert.Equal(events + 6, _listener.Events);
        Calls();
        events += 6;
        foreach (uint none in new uint[] { 2, 4, 8, 0x20, 0x40, 0x80, 0x100 }) Assert.False(Send(gadget, none));
        Assert.Equal(events, _listener.Events);
        EnbGadget.StickyLeft = gadget;
        Assert.True(Send(gadget, 8));
        Assert.False(Send(gadget, 0x20));
        Assert.False(Send(gadget, 0x40));
        EnbGadget.StickyLeft = null;
        Assert.Equal(events + 1, _listener.Events);
        gadget.SetEnabled(false);
        Assert.False(Send(gadget, 1));
        Assert.Equal((events + 1, ""), (_listener.Events, Calls()));
        EnbGadget.Destroy(gadget);
        Assert.Null(gadget.Scene30);
    }

    [Fact]
    public void TheStarMapIsClickedDraggedAndZoomed()
    {
        var gadget = Use(new EnbStarMapGadget(_world));
        Move(gadget, 0.75f, 0.25f);
        Send(gadget, 1);
        Send(gadget, 4);
        Assert.Equal("mouse 18, select, mouse 2", Calls());
        // Nothing under the mouse: the place there goes into the middle.
        Send(gadget, 0x10);
        Send(gadget, 0x40);
        Assert.Equal("mouse 16, follow, at 0.75 0.25, ship False, to 6 2, mouse 2", Calls());
        _world.Thing = true;
        Send(gadget, 0x10);
        Send(gadget, 0x40);
        Assert.Equal("follow, mouse 2", Calls());
        _world.Thing = false;
        Send(gadget, 1);
        Move(gadget, 0.5f, 0.5f);
        Send(gadget, 2);
        Send(gadget, 2);
        Assert.Equal("mouse 18, mouse 18, at 0.75 0.25, ship False, to 6 2", Calls());
        Assert.Equal((new Vector2(0.5f), new Vector2(0.5f)), (gadget.Mouse38, gadget.Last40));
        Send(gadget, 2);
        Send(gadget, 4);
        Assert.Equal(("mouse 2", false), (Calls(), gadget.Drags48));
        Send(gadget, 0x10);
        Move(gadget, 0.5f, 0.25f);
        Send(gadget, 0x20);
        Send(gadget, 0x20);
        Move(gadget, 0.5f, 0.5f);
        Send(gadget, 0x20);
        Assert.Equal("mouse 16, zoom 0.25 0, mouse 16, zoom -0.25 0, mouse 17", Calls());
        Send(gadget, 0x40);
        Assert.Equal("mouse 2", Calls());
        Rest(gadget);
        gadget = new EnbStarMapGadget(null);
        Assert.False(Send(gadget, 1));
        Assert.Equal([0x32, 0x3C, 0x4B], _lines);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void TheShipIsTurnedAndZoomed()
    {
        var gadget = Use(new EnbShipEquipGadget(_world));
        Move(gadget, 0.5f, 0.5f);
        Send(gadget, 1);
        Send(gadget, 2);
        Assert.Equal("mouse 18", Calls());
        Move(gadget, 0.5f, 0.98f);
        Send(gadget, 2);
        Assert.Equal(("first 0.5 0.6", new Vector2(0.5f)), (Calls(), gadget.Last40));
        Send(gadget, 2);
        Assert.Equal("turn 0.5 0.6", Calls());
        Assert.Equal(gadget.Mouse38, gadget.Last40);
        Send(gadget, 4);
        Assert.Equal(("mouse 2", false), (Calls(), gadget.Drags48));
        Move(gadget, 0.5f, 0.5f);
        Send(gadget, 0x10);
        Move(gadget, 0.5f, 0.25f);
        Send(gadget, 0x20);
        Send(gadget, 0x20);
        Move(gadget, 0.5f, 0.5f);
        Send(gadget, 0x20);
        Send(gadget, 0x40);
        Assert.Equal("mouse 16, zoom -0.25 0, mouse 16, zoom 0.25 0, mouse 17, mouse 2", Calls());
        Assert.True(Send(gadget, 0x1000, 0x101));
        Assert.True(Send(gadget, 0x1000, 0x102));
        Assert.Equal("zoom 0.05 0, zoom -0.05 0", Calls());
        Assert.False(Send(gadget, 0x1000, 0x100));
        Assert.Equal([0x7B], _lines);
        Rest(gadget);
    }

    [Fact]
    public void TheBarOpensAtTheMouse()
    {
        var gadget = new EnbQuantityGadget(new View(_scene, _world), 37);
        Assert.Equal((-1000, 0x1FFu, 4, 4, 5, 5, 6), (gadget.Sort0C, gadget.EventMask10, gadget.Number50!.GetStaticSortLevel(), gadget.Bar58!.GetStaticSortLevel(),
            gadget.Back60!.GetStaticSortLevel(), gadget.NumberBack64!.GetStaticSortLevel(), gadget.Frame5C!.GetStaticSortLevel()));
        Assert.Equal((0, 0), ((int)gadget.Bar58.Model!.Bits & 0x10, (int)gadget.Frame5C.Model!.Bits & 0x10));
        Assert.True(gadget.HitTest(9f, -9f));
        gadget.Pressed41 = gadget.Done40 = true;
        Assert.False(gadget.HitTest(0.5f, 0.5f));
        gadget.SetEnabled(true);
        Assert.Equal((false, false, 37), (gadget.Pressed41, gadget.Done40, gadget.Count48));
        float number = (gadget.Number50.Font!.ScreenCharWidth('5', 640f) + 2f) * 2f, height = gadget.Number50.Font.ScreenHeight(480f) + 1f;
        // The corner of the mouse's picture is at 0.625, 0.3125: 80 and 90.
        float width = MathF.Max(37f, number * 3f);
        Assert.Equal((width, height), (gadget.Width38, gadget.Height3C));
        Assert.Equal((MathF.Floor(80f - width), MathF.Floor(90f - height)), (gadget.X30, gadget.Y34));
        Assert.Equal(gadget.X30 + width + 2f, gadget.NumberX54);
        Assert.Equal((gadget.X30, gadget.Y34, gadget.X30 + width, gadget.Y34 - height), Corners(gadget.Bar58));
        Assert.Equal((gadget.X30, gadget.Y34, gadget.X30 + width, gadget.Y34 - height), Corners(gadget.Back60));
        Assert.Equal((gadget.X30 - 1f, gadget.Y34 + 1f, gadget.X30 - 1f + (number + width + 3f), gadget.Y34 + 1f - (height + 2f)), Corners(gadget.Frame5C));
        Assert.Equal((gadget.NumberX54 - 1f, gadget.Y34, gadget.NumberX54 - 1f + number, gadget.Y34 - height), Corners(gadget.NumberBack64));
        foreach (var part in new EnbRenderObjClass[] { gadget.Number50, gadget.Bar58, gadget.Frame5C, gadget.Back60, gadget.NumberBack64 }) Assert.Same(_scene, part.PeekScene());
        // Many: 192 wide. Too far right or left: moved in.
        gadget.Most44 = 5000;
        _world.Place14Mouse = new Vector2(1f, 0.5f);
        gadget.SetEnabled(true);
        Assert.Equal(192f, gadget.Width38);
        number *= 2f;
        Assert.Equal(MathF.Floor(320f - number - 192f), gadget.X30);
        _world.Place14Mouse = new Vector2(-0.125f, 0.5f);
        gadget.SetEnabled(true);
        Assert.Equal(MathF.Floor(number - 320f), gadget.X30);
        // Below the height it does not move down any more.
        Assert.Equal(-30f, gadget.Y34);
        // A place above the screen: 480 less the height at most.
        _world.Place14Mouse = new Vector2(0.5f, -1f);
        gadget.SetEnabled(true);
        Assert.Equal(MathF.Floor(480f - height), gadget.Y34);
        // Few: as wide as three numbers.
        gadget.Most44 = 2;
        gadget.SetEnabled(true);
        Assert.Equal((gadget.Number50.Font.ScreenCharWidth('5', 640f) + 2f) * 3f, gadget.Width38);
        var parts = new EnbRenderObjClass[] { gadget.Number50, gadget.Bar58, gadget.Frame5C, gadget.Back60, gadget.NumberBack64 };
        gadget.SetEnabled(false);
        foreach (var part in parts) Assert.Null(part.PeekScene());
        gadget.SetEnabled(true);
        EnbGadget.Destroy(gadget);
        foreach (var part in parts) Assert.True(part.Freed);
        Assert.True(gadget.Editor4C == null);

        // Without the mouse's picture, the mouse.
        _mouse.At = new Vector2(0.75f, 0.25f);
        gadget = new EnbQuantityGadget(new View(_scene, null), 0);
        gadget.SetEnabled(true);
        Assert.Equal((160f, MathF.Floor(120f - height)), (gadget.X30, gadget.Y34));
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
    }

    private static (float, float, float, float) Corners(EnbRect3DRenderObj part)
    {
        var at = part.Model!.Positions!;
        return (at[0].X, at[0].Y, at[3].X, at[3].Y);
    }

    private EnbQuantityGadget Open(int most)
    {
        var gadget = Use(new EnbQuantityGadget(new View(_scene, _world), most));
        gadget.SetEnabled(true);
        return gadget;
    }

    [Fact]
    public void TheNumberGoesWithTheMouse()
    {
        var gadget = Open(192);
        Assert.Equal(192f, gadget.Width38);
        At(96.5f, 96);
        At(0f, 0);
        At(-20f, 0);
        At(192f, 192);
        At(250f, 192);
        Assert.Equal((gadget.NumberX54, gadget.Y34), (gadget.Number50!.Transform.M14, gadget.Number50.Transform.M24));
        At(10f, 10);
        // A press is noted; the bar stands still until the release takes the number.
        Assert.True(Send(gadget, 1));
        At(50f, 10);
        Assert.True(gadget.IsEnabled());
        Assert.True(Send(gadget, 4));
        Assert.Equal((10, true, false), (gadget.Count48, gadget.Done40, gadget.IsEnabled()));
        Assert.Null(gadget.Bar58!.PeekScene());
        Assert.False(Send(gadget, 1));
        // The release of the press that opened it does nothing.
        gadget.SetEnabled(true);
        Send(gadget, 4);
        Send(gadget, 0x40);
        Assert.True(gadget.IsEnabled());
        // The right button takes none.
        Send(gadget, 0x10);
        Assert.NotEqual(0, gadget.Count48);
        Send(gadget, 0x40);
        Assert.Equal((0, false), (gadget.Count48, gadget.IsEnabled()));
        EnbGadget.Destroy(gadget);

        void At(float x, int count)
        {
            _mouse.At = new Vector2((gadget.X30 + x + 320f) / 640f, 0.5f);
            Assert.True(Send(gadget, 0x80));
            Assert.Equal(count, gadget.Count48);
            var (left, _, right, _) = Corners(gadget.Bar58!);
            if (!gadget.Pressed41) Assert.Equal(Math.Clamp(x, 0f, 192f), right - left, 3);
        }
    }

    [Fact]
    public void ANumberIsTyped()
    {
        var gadget = Open(50);
        Type('4');
        Assert.Equal(4, gadget.Count48);
        Type('2');
        Assert.Equal(42, gadget.Count48);
        var (left, _, right, _) = Corners(gadget.Bar58!);
        Assert.Equal(42f / 50f * gadget.Width38, right - left, 3);
        Type('7');
        Assert.Equal((42, "42"), (gadget.Count48, Typed()));
        // 9 behind the 4 and the 2 taken away: too many again.
        Type(8);
        Type(8);
        Type('0');
        Type('0');
        Type('9');
        Assert.Equal((9, "009"), (gadget.Count48, Typed()));
        Type('9');
        Assert.Equal((9, "009"), (gadget.Count48, Typed()));
        // Enter: its press is noted, its release takes the number.
        Type(0xD, 0x1000);
        Assert.True(gadget.IsEnabled());
        Type(0xD);
        Assert.Equal((true, false), (gadget.Pressed41, gadget.Done40));
        Type(0xD, 0x1000);
        Assert.Equal((9, false), (gadget.Count48, gadget.IsEnabled()));
        // Opened again nothing is typed. Escape takes none.
        gadget.SetEnabled(true);
        Assert.Equal((50, ""), (gadget.Count48, Typed()));
        Type('8');
        Type(0x1B, 0x1000);
        Assert.True(gadget.IsEnabled());
        Type(0x1B);
        Type(0x1B, 0x1000);
        Assert.Equal((0, false), (gadget.Count48, gadget.IsEnabled()));
        EnbGadget.Destroy(gadget);

        // 11020139 of 1410576699: the quotient lies so near the middle between two floats that the way over a double takes the wrong one. The bar begins at 0.
        gadget = Open(1410576699);
        _world.Place14Mouse = new Vector2(0.676f, 0.5f);
        gadget.SetEnabled(true);
        Assert.Equal((0f, 192f), (gadget.X30, gadget.Width38));
        foreach (char digit in "11020139") Type(digit);
        Assert.Equal(1.5000011920928955f, Corners(gadget.Bar58!).Item3);
        EnbGadget.Destroy(gadget);

        void Type(ushort key, ushort flags = 0) => Assert.True(Send(gadget, 0x100, key, flags));
        string Typed() => System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)gadget.Editor4C->Text00)!;
    }

    [Fact]
    public void AStepOfThemAllocatesNothing()
    {
        _world.Quiet = true;
        var map = new EnbGalaxyMapGadget(_world);
        var stars = new EnbStarMapGadget(_world);
        var ship = new EnbShipEquipGadget(_world);
        var bar = new EnbQuantityGadget(new View(_scene, _world), 9);
        bar.SetEnabled(true);
        Step();
        Step();
        EnbAllocations.None(500, () => Step());
        foreach (var gadget in new EnbGadget[] { map, stars, ship, bar }) EnbGadget.Destroy(gadget);

        void Step()
        {
            Drag(map);
            Drag(stars);
            Drag(ship);
            // The bar moves and the number stays the same; another number builds its texture anew (006D8DC0).
            for (int i = 0; i < 2; i++)
            {
                _mouse.At = new Vector2((bar.X30 + bar.Width38 * (0.5f + 0.01f * i) + 320f) / 640f, 0.5f);
                Send(bar, 0x80);
                if (bar.Count48 != 4) throw new InvalidOperationException();
            }
        }

        void Drag(EnbGadget gadget)
        {
            Move(gadget, 0.5f, 0.5f);
            Send(gadget, 1);
            Move(gadget, 0.25f, 0.5f);
            Send(gadget, 2);
            Send(gadget, 2);
            Send(gadget, 4);
        }
    }
}
