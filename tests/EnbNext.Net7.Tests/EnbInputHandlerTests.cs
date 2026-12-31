using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The input module of retail (app\input: 0042E4A0..00431C30) over a window whose user32 answers are fixed.
/// </summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInputHandlerTests : IDisposable
{
    private sealed class Window : IEnbInputHost
    {
        public bool Foreground = true;
        public uint MessagePos;
        public int CursorX, CursorY, SwapButton, Shown, Quits, Captures;
        public int Right = 101, Bottom = 201;
        public int OriginX = 10, OriginY = 20;
        public readonly HashSet<int> Keys = [];
        public readonly Dictionary<int, short> Async = [];
        public readonly List<(int X, int Y)> Moves = [];
        public byte Shift, Control;
        public int AsciiCount = 1;
        public bool IsForeground() => Foreground;
        public int GetMessageTime() => 777;
        public uint GetMessagePos() => MessagePos;
        public uint GetTickCount() => 4321;
        public uint GetCaretBlinkTime() => 500;
        public void GetCursorPos(out int x, out int y) => (x, y) = (CursorX, CursorY);
        public void SetCursorPos(int x, int y) => Moves.Add((x, y));
        public void ScreenToClient(ref int x, ref int y) { x -= OriginX; y -= OriginY; }
        public void ClientToScreen(ref int x, ref int y) { x += OriginX; y += OriginY; }
        public void GetClientRect(out int l, out int t, out int r, out int b) => (l, t, r, b) = (0, 0, Right, Bottom);
        public short GetKeyState(int key) => Keys.Contains(key) ? (short)(key is 0x14 or 0x90 ? 1 : -128) : (short)0;
        public short GetAsyncKeyState(int key) => Async.TryGetValue(key, out short s) ? s : (short)0;
        public int GetSwapButton() => SwapButton;
        public int ToAscii(byte key, ReadOnlySpan<byte> state, out byte character)
        {
            (Shift, Control) = (state[0x10], state[0x11]);
            character = (byte)(key | 0x20);
            return AsciiCount;
        }
        public int ShowCursor(bool show) => Shown += show ? 1 : -1;
        public void SetCapture() => Captures++;
        public void ReleaseCapture() => Captures--;
        public void PostQuitMessage() => Quits++;
    }

    private readonly EnbKeyboardHandler? _keyboard = EnbInputHandlers.Keyboard;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly Action<uint, uint, int> _assert = EnbInputHandlers.ReportAssertionFailure, _fail = EnbInputHandlers.ReportFailIfTriggered;
    private readonly List<int> _reports = [];
    private readonly Window _window = new();

    public EnbInputHandlerTests()
    {
        EnbInputHandlers.ReportAssertionFailure = (_, _, line) => _reports.Add(line);
        EnbInputHandlers.ReportFailIfTriggered = (_, _, line) => _reports.Add(line);
        EnbInputHandlers.TrackMouseCounter = 0;
        Start("MESSAGE_HANDLER_MODE");
    }

    private void Start(string mode) => EnbInputHandlers.Initialize(_window, new EnbIniTestDocs.TextFiles(
        $"[INPUT]\r\nSETTINGS={mode}\r\n[MESSAGE_HANDLER_MODE]\r\nDIRECTX_KEYBOARD=F\r\nDIRECTX_MOUSE=F\r\n[DIRECTX_MODE]\r\nDIRECTX_KEYBOARD=T\r\nDIRECTX_MOUSE=T\r\n"));

    public void Dispose()
    {
        EnbInputHandlers.Shutdown();
        EnbInputHandlers.Keyboard = _keyboard;
        EnbInputHandlers.Mouse = _mouse;
        EnbInputHandlers.State = null;
        EnbInputHandlers.Host = null;
        EnbInputHandlers.TrackMouseCounter = 0;
        EnbInputHandlers.ReportAssertionFailure = _assert;
        EnbInputHandlers.ReportFailIfTriggered = _fail;
    }

    private static int Key(uint vk, int lParam = 0) => EnbWindowMessages.Dispatch(lParam < 0 ? 0x101u : 0x100u, vk, lParam);

    private static EnbInputEvent Next()
    {
        Assert.True(EnbInputHandlers.PeekEvent(out _));
        EnbInputHandlers.GetEvent(out var e);
        return e;
    }

    private static uint Pos(int x, int y) => (uint)(ushort)x | (uint)(ushort)y << 16;

    [Fact]
    public void TheIniPicksTheHandlers()
    {
        Assert.IsType<EnbWin32Keyboard>(EnbInputHandlers.Keyboard);
        Assert.IsType<EnbWin32Mouse>(EnbInputHandlers.Mouse);
        Assert.Equal(-1, _window.Shown);
        Assert.False(EnbWin32Mouse.CursorVisible);
        EnbInputHandlers.Shutdown();
        Assert.Null(EnbWindowMessages.Head);
        Assert.Null(EnbWindowMessages.Tail);
        Start("DIRECTX_MODE");
        Assert.IsType<EnbDirectInputKeyboard>(EnbInputHandlers.Keyboard);
        Assert.IsType<EnbDirectInputMouse>(EnbInputHandlers.Mouse);
        Assert.Equal(-1, EnbWindowMessages.Dispatch(0x201, 0, 0));
        Assert.Equal(-1, EnbWindowMessages.Dispatch(2, 0, 0));
        Assert.Equal(1, _window.Quits);
    }

    [Fact]
    public void ASecondMouseIsReported()
    {
        var second = new EnbWin32Mouse(EnbInputHandlers.State!);
        Assert.Equal([0x25], _reports);
        second.Destroy();
        Assert.Equal(0, EnbWindowMessages.Dispatch(0x201, 0, 0));
    }

    [Fact]
    public void AKeyEventHasPlaceTimeAndModifiers()
    {
        _window.MessagePos = Pos(10 + 25, 20 + 150);
        _window.Keys.Add(0x10);
        _window.Keys.Add(0x12);
        Assert.Equal(0, Key('A'));
        var e = Next();
        Assert.Equal(('A', 0x500, 25f / 100f, 150f / 200f, 777u), ((char)e.Key, e.Flags, e.X, e.Y, e.Time));
        Assert.False(EnbInputHandlers.PeekEvent(out _));
    }

    [Fact]
    public void AReleaseKeepsThePressesModifiers()
    {
        _window.Keys.Add(0x11);
        Key('Q');
        _window.Keys.Clear();
        Key('Q', 0x40000001);
        Key('Q', unchecked((int)0xC0000001));
        Key('Q', unchecked((int)0xC0000001));
        Assert.Equal(0x200, Next().Flags);
        Assert.Equal(0x200, Next().Flags);
        Assert.Equal(0x1200, Next().Flags);
        Assert.Equal(0x1000, Next().Flags);
    }

    [Fact]
    public void CapsLockCountsForLettersOnlyWhileTyping()
    {
        _window.Keys.Add(0x14);
        Key('B');
        Key('1');
        Assert.Equal(0x100, Next().Flags);
        Assert.Equal(0, Next().Flags);
        EnbInputHandlers.SetKeyRepeat(false);
        Key('C');
        Assert.Equal(0, Next().Flags);
    }

    [Fact]
    public void WithoutRepeatThePadHasItsOwnKeys()
    {
        Assert.True(EnbInputHandlers.SetKeyRepeat(false));
        _window.Keys.Add(0x90);
        Key(0x24);
        Key(0x24, 1 << 24);
        Key(0x0C);
        Key(0x0D, 1 << 24);
        Key(0x24, 0x40000000);
        var e = Next();
        Assert.Equal((0x67, 0x100), (e.Key, e.Flags));
        e = Next();
        Assert.Equal((0x24, 0), (e.Key, e.Flags));
        e = Next();
        Assert.Equal((0x65, 0), (e.Key, e.Flags));
        Assert.Equal(0x100, Next().Key);
        Assert.False(EnbInputHandlers.PeekEvent(out _));
    }

    [Fact]
    public void KeyRepeatIsCounted()
    {
        Assert.True(EnbInputHandlers.SetKeyRepeat(true));
        Assert.False(EnbInputHandlers.SetKeyRepeat(false));
        Assert.True(EnbInputHandlers.SetKeyRepeat(false));
        Assert.Empty(_reports);
        Assert.False(EnbInputHandlers.SetKeyRepeat(false));
        Assert.Equal([0x12A], _reports);
        Assert.Equal(0, EnbInputHandlers.KeyRepeatCount);
    }

    [Fact]
    public void NothingIsSentInTheBackgroundOrForTheWindowsKeys()
    {
        Key(0x5B);
        Key(0x5C);
        _window.Foreground = false;
        Key('A');
        Assert.Equal(0, EnbWindowMessages.Dispatch(0x201, 0, 0));
        Assert.False(EnbInputHandlers.PeekEvent(out _));
        Assert.False(EnbInputHandlers.KeyboardQuery('A', 0));
    }

    [Fact]
    public void ADoubleClickIsAPressAndARelease()
    {
        _window.MessagePos = Pos(-5 + 10, 20 + 400);
        Assert.Equal(0, EnbWindowMessages.Dispatch(0x206, 0, 0));
        var e = Next();
        Assert.Equal((2, 0, 0f, 1f), (e.Key, e.Flags, e.X, e.Y));
        e = Next();
        Assert.Equal((2, 0x1000), (e.Key, e.Flags));
    }

    [Fact]
    public void KeysAndButtonsReadTheMessagePlaceDifferently()
    {
        _window.OriginX = -200;
        _window.Right = 100001;
        _window.MessagePos = Pos(-100, 20);
        Key('A');
        Assert.Equal(100f / 100000f, Next().X);
        EnbWindowMessages.Dispatch(0x201, 0, 0);
        Assert.Equal((65436f + 200f) / 100000f, Next().X);
    }

    [Fact]
    public void TheWheelSendsOnePerNotchAndKeepsTheRest()
    {
        EnbWindowMessages.Dispatch(0x20A, 0x00B40000, 0);
        EnbWindowMessages.Dispatch(0x20A, 0x003C0000, 0);
        EnbWindowMessages.Dispatch(0x20A, unchecked((uint)(-240 << 16)), 0);
        Assert.Equal(0x101, Next().Key);
        Assert.Equal(0x101, Next().Key);
        Assert.Equal(0x102, Next().Key);
        Assert.Equal(0x102, Next().Key);
        Assert.False(EnbInputHandlers.PeekEvent(out _));
        EnbWindowMessages.Dispatch(0x20A, 0x00640000, 0);
        EnbWindowMessages.Dispatch(0x202, 0, 0);
        EnbWindowMessages.Dispatch(0x20A, 0x00640000, 0);
        Assert.Equal(1, Next().Key);
        Assert.False(EnbInputHandlers.PeekEvent(out _));
    }

    [Fact]
    public void TheQueueDropsWhenFull()
    {
        for (int i = 0; i < 254; i++) EnbWindowMessages.Dispatch(0x201, 0, 0);
        var e = new EnbInputEvent { Key = 7 };
        Assert.False(EnbInputHandlers.State!.Put(ref e));
        EnbInputHandlers.GetEvent(out _);
        Assert.True(EnbInputHandlers.State.Put(ref e));
        EnbInputHandlers.Flush();
        Assert.False(EnbInputHandlers.PeekEvent(out _));
    }

    [Fact]
    public void WithATrackerAnEmptyQueueGivesTheCursor()
    {
        _window.CursorX = 10 + 50;
        _window.CursorY = 20 + 50;
        EnbInputHandlers.TrackMouseCounter = 1;
        Assert.True(EnbInputHandlers.PeekEvent(out _));
        EnbInputHandlers.GetEvent(out var e);
        Assert.Equal((0, 0, 0.5f, 0.25f, 4321u), (e.Key, e.Flags, e.X, e.Y, e.Time));
    }

    [Fact]
    public void FlushEndsTheTrackerToo()
    {
        EnbInputHandlers.TrackMouseCounter = 1;
        EnbInputHandlers.Flush();
        Assert.Equal(0, EnbInputHandlers.TrackMouseCounter);
        Assert.False(EnbInputHandlers.PeekEvent(out _));
    }

    [Fact]
    public void UnregisteringTheLastEntryMovesTheTail()
    {
        EnbInputHandlers.Shutdown();
        EnbWindowMessageHandler first = (_, _, _) => 1, second = (_, _, _) => 2;
        EnbWindowMessages.Register(0x7001, first);
        EnbWindowMessages.Register(0x7001, second);
        Assert.NotSame(EnbWindowMessages.Head, EnbWindowMessages.Tail);
        EnbWindowMessages.Unregister(0x7001, first);
        Assert.NotNull(EnbWindowMessages.Tail);
        Assert.Same(EnbWindowMessages.Head, EnbWindowMessages.Tail);
        Assert.Equal(2, EnbWindowMessages.Dispatch(0x7001, 0, 0));
        EnbWindowMessages.Unregister(0x7001, second);
        Assert.Null(EnbWindowMessages.Head);
        Assert.Null(EnbWindowMessages.Tail);
        Start("MESSAGE_HANDLER_MODE");
    }

    [Fact]
    public void TheCursorIsPlacedInTheClientArea()
    {
        EnbInputHandlers.CentreMouse();
        EnbInputHandlers.SetMousePosition(0.999f, 0f);
        Assert.Equal([(10 + 50, 20 + 100), (10 + 100, 20)], _window.Moves);
    }

    [Fact]
    public void TheKeyQuerySwapsButtonsAndIgnoresTheLowBit()
    {
        _window.Async[2] = -32768;
        Assert.False(EnbInputHandlers.KeyboardQuery(1, 0));
        _window.SwapButton = 1;
        Assert.True(EnbInputHandlers.KeyboardQuery(1, 0));
        Assert.False(EnbInputHandlers.KeyboardQuery(2, 0));
        _window.Async['A'] = 1;
        Assert.False(EnbInputHandlers.KeyboardQuery('A', 0));
        _window.Async['A'] = -32767;
        Assert.True(EnbInputHandlers.KeyboardQuery('A', 0));
        _window.Async[0x10] = _window.Async[0x11] = 1;
        Assert.False(EnbInputHandlers.KeyboardQuery('A', 1));
        _window.Async[0x12] = 1;
        Assert.True(EnbInputHandlers.KeyboardQuery('A', 1));
    }

    [Fact]
    public void ACharacterNeedsExactlyOneFromToAscii()
    {
        var e = new EnbInputEvent { Key = 'A', Flags = 0x100 };
        Assert.Equal((byte)'a', EnbInputHandlers.ToCharacter(e));
        Assert.Equal((0x80, 0), (_window.Shift, _window.Control));
        e.Flags = 0x200;
        EnbInputHandlers.ToCharacter(e);
        Assert.Equal((0, 0x80), (_window.Shift, _window.Control));
        _window.AsciiCount = 2;
        Assert.Equal(0, EnbInputHandlers.ToCharacter(e));
        _window.AsciiCount = 1;
        e.Flags = 0x1000;
        Assert.Equal(0, EnbInputHandlers.ToCharacter(e));
    }

    [Fact]
    public void LosingTheApplicationGivesTheCursorBack()
    {
        Assert.Equal(-1, EnbWindowMessages.Dispatch(0x1C, 0, 0));
        Assert.Equal((0, -1), (_window.Shown, _window.Captures));
        EnbWindowMessages.Dispatch(0x1C, 0, 0);
        Assert.Equal(0, _window.Shown);
        EnbWindowMessages.Dispatch(0x1C, 1, 0);
        Assert.Equal(-1, _window.Shown);
    }

    private sealed class Tracker() : EnbMouseTracker(1, 0.1f, 200)
    {
        public readonly List<string> Log = [];
        protected override void OnPress(float x, float y) => Log.Add($"press {x} {y}");
        protected override void OnDoubleClick(float x, float y) => Log.Add($"double {x} {y}");
        protected override void OnDragStart(float x, float y) => Log.Add($"start {x} {y}");
        protected override void OnDrag(float x0, float y0, float x1, float y1) => Log.Add($"drag {x0} {y0} {x1} {y1}");
        protected override void OnDragEnd(float x0, float y0, float x1, float y1) => Log.Add($"end {x0} {y0} {x1} {y1}");
    }

    private static EnbInputEvent At(ushort key, ushort flags, float x, float y, uint time) => new() { Key = key, Flags = flags, X = x, Y = y, Time = time };

    [Fact]
    public void TheTrackerTellsADragFromAClick()
    {
        var t = new Tracker();
        Assert.False(t.Handle(At(0, 0, 0.5f, 0.5f, 0)));
        Assert.True(t.Handle(At(1, 0, 0.5f, 0.5f, 100)));
        Assert.Equal(1, EnbInputHandlers.TrackMouseCounter);
        Assert.False(t.Handle(At(0, 0, 0.55f, 0.5f, 110)));
        Assert.False(t.Handle(At(0, 0, 0.25f, 0.75f, 120)));
        Assert.True(t.Handle(At(1, 0x1000, 0.75f, 0.25f, 130)));
        Assert.Equal(["press 0.5 0.5", "start 0.5 0.5", "drag 0.25 0.5 0.5 0.75", "end 0.5 0.25 0.75 0.5"], t.Log);
        Assert.Equal((0, 0), (t.State, EnbInputHandlers.TrackMouseCounter));
        Assert.Empty(_reports);
    }

    [Theory]
    [InlineData(299u, true)]
    [InlineData(300u, false)]
    public void ASecondPressInTimeIsADoubleClick(uint release, bool isDouble)
    {
        var t = new Tracker();
        t.Handle(At(1, 0, 0.5f, 0.5f, 100));
        t.Handle(At(1, 0x1000, 0.5f, 0.5f, 120));
        Assert.Equal((1, 1), (t.State, EnbInputHandlers.TrackMouseCounter));
        t.Handle(At(1, 0, 0.6f, 0.5f, 150));
        t.Handle(At(1, 0x1000, 0.6f, 0.5f, release));
        Assert.Equal(isDouble, t.Log.Contains("double 0.5 0.5"));
        Assert.Equal((0, 0), (t.State, EnbInputHandlers.TrackMouseCounter));
    }

    [Fact]
    public void AClickEndsWhenItsTimeIsOver()
    {
        var t = new Tracker();
        t.Handle(At(1, 0, 0.5f, 0.5f, 100));
        t.Handle(At(1, 0x1000, 0.5f, 0.5f, 120));
        t.Handle(At(0, 0, 0.5f, 0.5f, 300));
        Assert.Equal(1, t.State);
        t.Handle(At(0, 0, 0.5f, 0.5f, 301));
        Assert.Equal(2, t.State);
        t.Handle(At(0, 0, 0.5f, 0.5f, 302));
        Assert.Equal((0, 0), (t.State, EnbInputHandlers.TrackMouseCounter));
    }
}
