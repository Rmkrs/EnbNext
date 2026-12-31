using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.RetailRender;
using SDL;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>How far the hand has to go for the zoom and the turn of the camera (0050ABC0), from SDL's events to the camera: the pointer is read once in a picture (00431950), the way from the middle goes in with 0.1 for each millisecond of
/// the picture before, and the pointer goes back to the middle (0042ED20). So the messages between two pictures do not count, and nothing is added up behind an end.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbZoomTravelTests : IDisposable
{
    private const int Width = 2560, Height = 1440;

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
    private int _picture;
    private uint _before;
    // What Retail's formula makes of the same way: the sum of its exponents.
    private double _retail, _retailAside;

    public EnbZoomTravelTests(ITestOutputHelper output)
    {
        _output = output;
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

    /// <summary>One picture: the hand goes that far in so many messages, then the gadget is asked once.</summary>
    private unsafe void Picture(int perSecond, int right, int down, int messages)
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

        uint now = (uint)(++_picture * 1000L / perSecond), time = now - _before;
        _before = now;
        _dx8.SetSyncTime(1000 + now);
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        bool moved = x != _gadget.LastX48 || y != _gadget.LastY4C;
        bool starts = _gadget.Idle44;
        var input = default(EnbInputEvent);
        Assert.Equal(moved, _gadget.OnEvent(ref input, x, y, 0x80));
        if (!moved || starts) return;
        _retail += ((double)Row(y) / (Height - 1) - 0.5) * time * 0.1;
        _retailAside += (0.5 - (double)x) * time * 0.1;
        static int Row(float y) => (int)Math.Round(y * (Height - 1));
    }

    private void Begin(int perSecond, SDL_Keymod key, float distance)
    {
        _window.Modifiers = key;
        _client.Distance0C = distance;
        Picture(perSecond, 0, 0, 0);
        Assert.False(_gadget.Idle44);
        Assert.Equal(distance, _client.Distance0C);
    }

    /// <summary>The same way of the hand, at any number of pictures and of messages between them, is what Retail makes of it; and at the end nothing is added up.</summary>
    [Theory]
    [InlineData(60, 1)]
    [InlineData(60, 17)]
    [InlineData(400, 1)]
    [InlineData(400, 3)]
    [InlineData(500, 2)]
    public void TheZoomGoesAsFarAsRetailsFormulaSays(int perSecond, int messages)
    {
        Begin(perSecond, SDL_Keymod.SDL_KMOD_LSHIFT, 1f);
        for (int i = 0; i < perSecond; i++) Picture(perSecond, 0, 1000 / perSecond + 1, messages);
        Assert.InRange(_client.Distance0C, 1.05f, 9f);
        Assert.Equal(Math.Exp(_retail), _client.Distance0C, 3);

        // Far behind the end; the first step back is a step back.
        for (int i = 0; i < 40 * perSecond; i++) Picture(perSecond, 0, 20, messages);
        Assert.Equal(10f, _client.Distance0C);
        Picture(perSecond, 0, -20, messages);
        Assert.InRange(_client.Distance0C, 1f, 9.99f);
    }

    /// <summary>From one end to the other: ln 20 of the exponent, so 2.996 / (0.1 * milliseconds of a picture) heights of the window.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(250)]
    [InlineData(360)]
    [InlineData(500)]
    public void FromEndToEndItIsRetailsWay(int perSecond)
    {
        int step = Math.Max(4, 8000 / perSecond);
        Begin(perSecond, SDL_Keymod.SDL_KMOD_LSHIFT, 0.5f);
        int far = Way(step, 10f), near = Way(-step, 0.5f);
        double way = Math.Log(20) / (100.0 / perSecond) * (Height - 1);
        _output.WriteLine($"{perSecond} pictures: {far} counts out, {near} in, {way:F0} by the formula");
        // The middle of 1440 rows is row 720, half a row below 0.5: so out goes a little easier than in, in Retail too.
        Assert.InRange((far + near) / 2.0, way * 0.97, way * 1.03 + 2 * step);

        int Way(int by, float end)
        {
            int counts = 0;
            while (_client.Distance0C != end && counts < 200_000)
            {
                Picture(perSecond, 0, by, 1);
                counts += Math.Abs(by);
            }

            return counts;
        }
    }

    /// <summary>Why the pointer has to be put back really: where it stays, a few hundred counts are the whole zoom, and the way back is dead up to the middle.</summary>
    [Fact]
    public void APointerThatIsNotPutBackRunsAway()
    {
        _window.Keeps = true;
        Begin(360, SDL_Keymod.SDL_KMOD_LSHIFT, 0.5f);
        int counts = 0;
        for (; _client.Distance0C < 10f; counts += 6) Picture(360, 0, 6, 1);
        _output.WriteLine($"not put back, 360 pictures, 2160 counts a second: {counts} counts");
        Assert.InRange(counts, 100, 1000);
        Picture(360, 0, -20, 1);
        Assert.Equal(10f, _client.Distance0C);
    }

    /// <summary>The turn with control is the same way of the hand.</summary>
    [Theory]
    [InlineData(60, 9)]
    [InlineData(400, 1)]
    public void TheTurnGoesAsFarAsRetailsFormulaSays(int perSecond, int messages)
    {
        Begin(perSecond, SDL_Keymod.SDL_KMOD_LCTRL, 1f);
        for (int i = 0; i < perSecond; i++) Picture(perSecond, 1000 / perSecond + 1, 0, messages);
        Assert.True(Math.Abs(_retailAside) > 0.05);
        Assert.Equal(_retailAside, _client.Heading08, 3);
        Assert.Equal(1f, _client.Distance0C);
    }
}
