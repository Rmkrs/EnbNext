using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.RetailRender;
using SDL;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>How far the hand has to go for the turn and the zoom of the camera (0050ABC0), from SDL's events to the camera: a point of the mouse always does the same, whatever the number of pictures, how even they are and how large the window is. In the original client a picture's time has a part in it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbZoomTravelTests : IDisposable
{
    private static int Width = 1920, Height = 1080;

    /// <summary>A pointer as the system has it. Keeps: what SDL does when it takes the put-backs for a relative mode: the pointer stays where the hand has brought it.</summary>
    private sealed class Window : IEnbMessageWindow
    {
        public float X = 700, Y = 300;
        public bool Keeps;
        public int Warps;
        public int PixelWidth => Width;
        public int PixelHeight => Height;
        public float Density => 1f;
        public ulong Ticks => 0;
        public SDL_Keymod Modifiers { get; set; }
        public void Pointer(out float x, out float y) => (x, y) = (X, Y);
        public void Warp(float x, float y)
        {
            if (++Warps > 2 && Keeps) return;
            (X, Y) = (x, y);
        }
        public void ShowPointer(bool show) { }
        public uint KeyAt(SDL_Scancode place, SDL_Keymod modifiers) => 0;
        public uint VirtualKeyOf(ushort raw) => 0;
        public uint CaretBlinkTime => 530;
    }

    private readonly EnbKeyboardHandler? _keyboard = EnbInputHandlers.Keyboard;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly EnbW3DAssetManager? _assets = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new EnbNext.RetailRender.Tests.RecordingDX8Device());
    private readonly EnbChatGadgetTests.Still _client = new();
    private readonly Window _window = new();
    private readonly EnbHostMessages _host;
    private readonly EnbCentreGadget _gadget;
    private readonly ITestOutputHelper _output;
    private uint _now = 1000;

    public EnbZoomTravelTests(ITestOutputHelper output)
    {
        _output = output;
        (Width, Height) = (1920, 1080);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        _host = new EnbHostMessages(_window, () => 0, front: true);
        EnbInputHandlers.TrackMouseCounter = 0;
        EnbInputHandlers.Initialize(_host, new EnbIniTestDocs.TextFiles("[INPUT]\r\nSETTINGS=M\r\n[M]\r\nDIRECTX_KEYBOARD=F\r\nDIRECTX_MOUSE=F\r\n"));
        _gadget = new EnbCentreGadget(0, 0, 640, 480, _client);
        _dx8.SetSyncTime(1000);
    }

    public void Dispose()
    {
        EnbGadget.Destroy(_gadget);
        EnbInputHandlers.Shutdown();
        (EnbInputHandlers.Keyboard, EnbInputHandlers.Mouse, EnbInputHandlers.State, EnbInputHandlers.Host) = (_keyboard, _mouse, null, null);
        EnbInputHandlers.TrackMouseCounter = 0;
        EnbW3DAssetManager.Instance = _assets;
    }

    // One picture: the hand goes that far in so many messages, then the gadget is asked once.
    private unsafe void Picture(uint milliseconds, int right, int down, int messages = 1)
    {
        for (int i = 0; i < messages; i++)
        {
            _window.X = Math.Clamp(_window.X + right * (i + 1) / messages - right * i / messages, 0, Width - 1);
            _window.Y = Math.Clamp(_window.Y + down * (i + 1) / messages - down * i / messages, 0, Height - 1);
            var e = default(SDL_Event);
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
            (e.motion.x, e.motion.y) = (_window.X, _window.Y);
            Assert.True(_host.Handle(e));
        }

        _dx8.SetSyncTime(_now += milliseconds);
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        var input = default(EnbInputEvent);
        _gadget.OnEvent(ref input, x, y, 0x80);
    }

    private void Begin(SDL_Keymod key, float distance = 1f)
    {
        _window.Modifiers = key;
        _client.Distance0C = distance;
        Picture(16, 1, 0); // the first move takes the mouse and does nothing else
        Assert.False(_gadget.Idle44);
        Assert.Equal(distance, _client.Distance0C);
    }

    // So many points in a second, in so many pictures.
    private void Goes(int perSecond, int right, int down, int messages = 1)
    {
        for (int i = 0; i < perSecond; i++)
            Picture((uint)((i + 1) * 1000 / perSecond - i * 1000 / perSecond), right * (i + 1) / perSecond - right * i / perSecond, down * (i + 1) / perSecond - down * i / perSecond, messages);
    }

    /// <summary>A thousand points to the side turn 50 degrees, as the original does at 60 pictures a second in a window 1920 wide; and up and down it is its way there too.</summary>
    [Theory]
    [InlineData(60, 1920, 1)]
    [InlineData(60, 1920, 17)]
    [InlineData(144, 1920, 1)]
    [InlineData(300, 1920, 3)]
    [InlineData(360, 2560, 1)]
    [InlineData(1000, 2560, 1)]
    [InlineData(60, 1024, 2)]
    public void TheSameWayIsTheSameTurn(int perSecond, int width, int messages)
    {
        (Width, Height) = (width, width * 9 / 16);
        Begin(SDL_Keymod.SDL_KMOD_LCTRL);
        Goes(perSecond, 1000, 500, messages);
        Assert.Equal(-1000 * .1 * 1000 / 60 / 1919, _client.Heading08, 4);
        Assert.Equal(500 * .1 * 1000 / 60 / 1079, _client.Tilt10, 4);
        Assert.Equal(-49.8, _client.Heading08 * 180 / Math.PI, .1);
        Assert.Equal(1f, _client.Distance0C);

        // And back to where it was: nothing is added up on the way.
        Goes(perSecond, -1000, -500, messages);
        Assert.Equal(0, _client.Heading08, 4);
        Assert.Equal(0, _client.Tilt10, 4);
    }

    /// <summary>Single points, the same step again and again, and the last one before the key goes up: all of them count. A hand that lies still turns nothing.</summary>
    [Fact]
    public void NoPointIsLost()
    {
        Begin(SDL_Keymod.SDL_KMOD_LCTRL);
        for (int i = 1; i <= 300; i++)
        {
            Picture(3, 1, 0);
            Assert.Equal(-i * (double)EnbCentreGadget.Across, _client.Heading08, 4);
        }

        float there = _client.Heading08;
        for (int i = 0; i < 300; i++) Picture(3, 0, 0);
        Assert.Equal((there, 0f), (_client.Heading08, _client.Tilt10));
    }

    /// <summary>The key goes down with the mouse anywhere: no jump, neither with it nor in the pictures behind it. And a picture of 200 ms does no more than another.</summary>
    [Fact]
    public void NeitherTheKeyNorALongPictureMakesAJump()
    {
        (_window.X, _window.Y) = (1900, 20);
        (_client.Heading08, _client.Tilt10) = (1f, .5f);
        Begin(SDL_Keymod.SDL_KMOD_LCTRL);
        for (int i = 0; i < 5; i++) Picture(3, 0, 0);
        Assert.Equal((1f, .5f), (_client.Heading08, _client.Tilt10));
        Picture(200, 0, 0);
        Assert.Equal((1f, .5f), (_client.Heading08, _client.Tilt10));
        Picture(200, 100, 0);
        float turned = 1f - _client.Heading08;
        Picture(3, 100, 0);
        Assert.Equal(turned, 1f - turned - _client.Heading08, 5);
        // Let go, and pressed again somewhere else.
        float there = _client.Heading08;
        _window.Modifiers = default;
        Picture(3, 300, 100);
        Assert.True(_gadget.Idle44);
        Picture(3, 50, 50);
        _window.Modifiers = SDL_Keymod.SDL_KMOD_LCTRL;
        Picture(3, 7, 7);
        Picture(3, 0, 0);
        Assert.Equal(there, _client.Heading08);
    }

    /// <summary>The player's option makes the turn faster and slower, and leaves the zoom alone.</summary>
    [Theory]
    [InlineData(.1f)]
    [InlineData(3f)]
    public void TheSpeedIsThePlayers(float speed)
    {
        _client.CameraTurnSpeed = speed;
        Begin(SDL_Keymod.SDL_KMOD_LCTRL);
        Goes(300, 400, 100);
        Assert.Equal(-400 * (double)EnbCentreGadget.Across * speed, _client.Heading08, 4);
        Assert.Equal(100 * (double)EnbCentreGadget.Down * speed, _client.Tilt10, 4);
        _window.Modifiers = default;
        Picture(3, 5, 5);
        Begin(SDL_Keymod.SDL_KMOD_LSHIFT);
        Goes(300, 0, 400);
        Assert.Equal(Math.Exp(400 * (double)EnbCentreGadget.Down), _client.Distance0C, 3);
        Assert.Equal((10, 300, 100), (new Presentation.EnbQualityOfLifeOptions(CameraTurnSpeed: 0).TurnSpeedPercent, new Presentation.EnbQualityOfLifeOptions(CameraTurnSpeed: 999).TurnSpeedPercent, new Presentation.EnbQualityOfLifeOptions().TurnSpeedPercent));
    }

    /// <summary>From one end of the zoom to the other: ln 20 of the exponent, 1,939 points at any number of pictures. Far behind the end the first step back is a step back.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(300)]
    [InlineData(1000)]
    public void TheZoomIsTheSameWayToo(int perSecond)
    {
        Begin(SDL_Keymod.SDL_KMOD_LSHIFT, 0.5f);
        int far = Way(5, 10f), near = Way(-5, 0.5f);
        _output.WriteLine($"{perSecond} pictures: {far} points out, {near} in");
        Assert.InRange(far, 1935, 1950);
        Assert.InRange(near, 1935, 1950);

        int Way(int by, float end)
        {
            int points = 0;
            while (_client.Distance0C != end && points < 10_000)
            {
                Picture((uint)(1000 / perSecond), 0, by);
                points += Math.Abs(by);
            }

            for (int i = 0; i < 50; i++) Picture((uint)(1000 / perSecond), 0, by);
            return points;
        }
    }

    /// <summary>Where the system does not put the pointer back, the way is counted from where it stays.</summary>
    [Fact]
    public void APointerThatIsNotPutBackDoesNotRunAway()
    {
        _window.Keeps = true;
        Begin(SDL_Keymod.SDL_KMOD_LCTRL);
        for (int i = 0; i < 100; i++) Picture(3, 6, 0);
        Assert.Equal(-600 * (double)EnbCentreGadget.Across, _client.Heading08, 4);
    }
}
