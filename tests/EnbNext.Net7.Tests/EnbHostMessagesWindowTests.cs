using EnbNext.Host.Sdl;
using SDL;
using static SDL.SDL3;

namespace EnbNext.Net7.Tests;

/// <summary>The real window behind the messages, hidden: nothing is moved, shown or typed.</summary>
[Collection(EnbRealDriverCollection.Name)]
[Trait("Category", "RealDriver")]
public sealed unsafe class EnbHostMessagesWindowTests(EnbRealDriver driver)
{
    [RealDriverFact]
    public void TheWindowAnswersInPixelsAndForTheLayoutInUse() => driver.OnWindow(window =>
    {
        using var real = new SdlMessageWindow(window.Window);
        Assert.Equal((window.PixelWidth, window.PixelHeight), (real.PixelWidth, real.PixelHeight));
        Assert.True(real.Density > 0f);
        // The pointer is put back by us, and really (EnbZoomTravelTests).
        Assert.Equal("0", SDL_GetHint(SdlMessageWindow.TakesWarps));
        Assert.InRange(real.CaretBlinkTime, 1u, uint.MaxValue);
        ulong now = real.Ticks;
        Assert.InRange(real.Ticks, now, ulong.MaxValue);
        // The scan codes 0x10 to 0x19 (Q to P on an American keyboard): where the layout has a letter, Windows and SDL say the same one.
        SDL_Scancode[] row = [SDL_Scancode.SDL_SCANCODE_Q, SDL_Scancode.SDL_SCANCODE_W, SDL_Scancode.SDL_SCANCODE_E, SDL_Scancode.SDL_SCANCODE_R, SDL_Scancode.SDL_SCANCODE_T,
            SDL_Scancode.SDL_SCANCODE_Y, SDL_Scancode.SDL_SCANCODE_U, SDL_Scancode.SDL_SCANCODE_I, SDL_Scancode.SDL_SCANCODE_O, SDL_Scancode.SDL_SCANCODE_P];
        for (int i = 0; i < row.Length; i++)
        {
            Assert.NotEqual(0u, real.VirtualKeyOf((ushort)(0x10 + i)));
            if (real.KeyAt(row[i], 0) is >= 'a' and <= 'z' and var letter) Assert.Equal(letter - 0x20, real.VirtualKeyOf((ushort)(0x10 + i)));
        }
        var host = new EnbHostMessages(real, () => 5);
        host.GetClientRect(out int left, out int top, out int right, out int bottom);
        Assert.Equal((0, 0, window.PixelWidth, window.PixelHeight), (left, top, right, bottom));
        host.GetCursorPos(out _, out _);
        host.SetCursorPos(1, 1);        // without the front it leaves the pointer alone
        Assert.False(host.IsForeground());
    });

    /// <summary>A window of its own, hidden, on every screen of this PC in turn: also those left of or above the first, and those with another scale.</summary>
    [RealDriverFact]
    public void OnEveryScreenThePointerIsWhereWindowsSaysItIs() => driver.OnWindow(_ =>
    {
        var window = SDL_CreateWindow("EnbNext test", 640, 480, (SDL_WindowFlags)(SDL_WINDOW_HIDDEN | SDL_WINDOW_HIGH_PIXEL_DENSITY));
        Assert.True(window != null, SDL_GetError());
        try
        {
            using var real = new SdlMessageWindow(window);
            var host = new EnbHostMessages(real, () => 5);
            using var screens = SDL_GetDisplays();
            Assert.NotNull(screens);
            for (int i = 0; i < screens.Count; i++)
            {
                SDL_Rect bounds;
                Assert.True(SDL_GetDisplayBounds(screens[i], &bounds));
                Assert.True(SDL_SetWindowPosition(window, bounds.x + 40, bounds.y + 30));
                SDL_SyncWindow(window);
                int left, top, width, height;
                SDL_GetWindowPosition(window, &left, &top);
                // Not exactly there: a screen with another scale gives the window another frame.
                Assert.InRange(left, bounds.x, bounds.x + bounds.w - 1);
                Assert.InRange(top, bounds.y, bounds.y + bounds.h - 1);
                SDL_GetWindowSizeInPixels(window, &width, &height);
                host.GetClientRect(out int _, out int _, out int right, out int bottom);
                Assert.Equal((width, height), (right, bottom));
                // The player may move the pointer meanwhile: read again until it stood still.
                for (int tries = 0; ; tries++)
                {
                    float x, y, x2, y2;
                    SDL_GetGlobalMouseState(&x, &y);
                    host.GetCursorPos(out int cx, out int cy);
                    SDL_GetGlobalMouseState(&x2, &y2);
                    if ((x, y) != (x2, y2) && tries < 100) continue;
                    Assert.Equal(((int)MathF.Floor((x - left) * real.Density), (int)MathF.Floor((y - top) * real.Density)), (cx, cy));
                    break;
                }
            }
        }
        finally { SDL_DestroyWindow(window); }
    });
}
