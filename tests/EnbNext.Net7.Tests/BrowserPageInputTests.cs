using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using SDL;

namespace EnbNext.Net7.Tests;

/// <summary>A page over the game and the messages of the game behind it, as the loop asks them: the page first (<see cref="BrowserPageInput"/>), then <see cref="EnbHostMessages"/>. The page lies right of 100.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class BrowserPageInputTests : IDisposable
{
    private sealed class Window : IEnbMessageWindow
    {
        public int PixelWidth => 1000;
        public int PixelHeight => 500;
        public float Density => 1f;
        public ulong Ticks => 50_000_000_000;
        public SDL_Keymod Modifiers => 0;
        public void Pointer(out float x, out float y) => x = y = 0f;
        public void Warp(float x, float y) { }
        public void ShowPointer(bool show) { }
        public uint KeyAt(SDL_Scancode place, SDL_Keymod modifiers) => 'w';
        public uint VirtualKeyOf(ushort raw) => 0;
        public uint CaretBlinkTime => 530;
    }

    private const uint Down = 0x100, Up = 0x101, LeftDown = 0x201, LeftUp = 0x202, RightDown = 0x204, RightUp = 0x205;
    private static readonly uint[] s_all = [Down, Up, 0x104, 0x105, LeftDown, LeftUp, RightDown, RightUp];

    private readonly EnbHostMessages _game;
    private readonly BrowserPageInput _page;
    private readonly List<uint> _told = [];
    private readonly EnbWindowMessageHandler _spy;

    public BrowserPageInputTests()
    {
        _game = new EnbHostMessages(new Window(), () => 1000, front: true);
        _page = new BrowserPageInput(_game.LetGo);
        _spy = (message, _, _) =>
        {
            _told.Add(message);
            return 0;
        };
        foreach (uint message in s_all) EnbWindowMessages.Register(message, _spy);
    }

    public void Dispose()
    {
        foreach (uint message in s_all) EnbWindowMessages.Unregister(message, _spy);
    }

    private uint[] Told()
    {
        uint[] told = [.. _told];
        _told.Clear();
        return told;
    }

    // True: it was the page's.
    private bool Button(int button, float x, bool down)
    {
        var e = default(SDL_Event);
        e.type = (uint)(down ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP);
        (e.button.x, e.button.button) = (x, (byte)button);
        if (down ? _page.Press(button, x >= 100f) : _page.Release(button)) return true;
        if (down) _page.Focus(false);
        _game.Handle(e);
        return false;
    }

    private bool Key(bool down)
    {
        if (_page.Focused) return true;
        var e = default(SDL_Event);
        e.type = (uint)(down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP);
        (e.key.scancode, e.key.key, e.key.down) = (SDL_Scancode.SDL_SCANCODE_W, (SDL_Keycode)'w', down);
        _game.Handle(e);
        return false;
    }

    /// <summary>What of a page is seen beside the windows that lie over it, against each pixel by itself.</summary>
    [Fact]
    public void APageIsNotThereUnderAWindow()
    {
        var random = new Random(301);
        for (int round = 0; round < 200; round++)
        {
            EnbNext.Presentation.EnbUiRect One() => new(random.Next(0, 30), random.Next(0, 30), random.Next(0, 25), random.Next(0, 25));
            var view = new BrowserPageView { Bounds = One(), Covered = [.. Enumerable.Range(0, random.Next(0, 5)).Select(_ => One())] };
            if (round % 2 == 0) view.Bounds = One(); // moved, the windows stay
            for (int y = 0; y < 60; y++)
                for (int x = 0; x < 60; x++)
                {
                    double px = x + .5, py = y + .5;
                    bool In(EnbNext.Presentation.EnbUiRect r) => px >= r.X && px < r.Right && py >= r.Y && py < r.Bottom;
                    bool seen = In(view.Bounds) && !view.Covered.Any(In);
                    Assert.Equal((seen, seen ? 1 : 0), (view.Contains(px, py), view.Pieces.Count(In)));
                }
        }
    }

    [Fact]
    public void AKeyThatIsHeldIsLetGoWhenAPageTakesTheKeys()
    {
        Assert.False(Key(true));
        Assert.Equal([Down], Told());
        Assert.True(Button(1, 200f, true));
        Assert.Equal([Up], Told());
        Assert.Equal(0, _game.GetKeyState('W'));
        // Its real release comes to the page, and the next press on the page lets go of nothing any more.
        Assert.True(Key(false));
        Assert.True(Button(1, 200f, false));
        Assert.True(Button(1, 210f, true));
        Assert.True(Button(1, 210f, false));
        Assert.Empty(Told());
        // A press beside it gives the keys back.
        Assert.False(Button(1, 50f, true));
        Assert.False(Button(1, 50f, false));
        Assert.False(Key(true));
        Assert.False(Key(false));
        Assert.Equal([LeftDown, LeftUp, Down, Up], Told());
    }

    [Fact]
    public void AButtonGoesWhereItWasPressed()
    {
        // In the game, and let go over the page.
        Assert.False(Button(1, 50f, true));
        Assert.False(_page.Moves(true, 1));             // a drag of the game that comes over the page
        Assert.False(Button(1, 200f, false));
        Assert.Equal([LeftDown, LeftUp], Told());
        Assert.False(_page.Focused);
        Assert.True(_page.Moves(true, 0));
        Assert.False(_page.Moves(false, 0));
        // On the page, and let go beside it.
        Assert.True(Button(3, 200f, true));
        Assert.Equal(64, _page.Buttons);
        Assert.True(_page.Moves(false, 4));
        Assert.True(Button(1, 50f, true));              // while it has one, it has the others too
        Assert.True(Button(1, 50f, false));
        Assert.True(Button(3, 50f, false));
        Assert.Empty(Told());
        Assert.Equal(0, _page.Buttons);

        // The right button turns the ship, and the left one is pressed on the page: the game lets go of the right one at once, and hears no more of it.
        _page.Focus(false);
        Assert.False(Button(3, 50f, true));
        Assert.Equal([RightDown], Told());
        Assert.True(Button(1, 200f, true));
        Assert.Equal([RightUp], Told());
        Assert.False(Button(3, 200f, false));
        Assert.Empty(Told());
        // The window loses the front: the page has nothing any more.
        _page.Focus(false);
        Assert.Equal((0, false), (_page.Buttons, _page.Focused));
        Assert.Equal([16, 32, 64], new[] { 1, 2, 3 }.Select(BrowserPageInput.FlagOf));
    }
}
