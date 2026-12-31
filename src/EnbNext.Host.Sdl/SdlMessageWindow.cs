using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace EnbNext.Host.Sdl;

/// <summary>The real window for <see cref="EnbHostMessages"/>. The keys' text comes for as long as it lives: retail has no moment in which it does not take characters.</summary>
internal sealed unsafe class SdlMessageWindow : IEnbMessageWindow, IDisposable
{
    private readonly SDL_Window* _window;
    // SDL takes a hidden pointer that goes to the middle twice within 30 ms for a wish to have the relative mode, and moves it no more; it is not the mode of this window, so nothing holds the pointer either. Then the
    // camera's gadget (0050ABC0), which puts it back in each picture, sees the way from the middle again and again, and a click has the place SDL has worked out, not the one the pointer is seen at.
    internal const string TakesWarps = "SDL_MOUSE_EMULATE_WARP_WITH_RELATIVE";
    private const ulong WarpsEnd = 250_000_000;

    private readonly bool _screen;
    private ulong _warped;

    internal SdlMessageWindow(SDL_Window* window)
    {
        _window = window;
        // Wayland tells nobody where a window or the pointer on the screen is.
        _screen = SDL_GetCurrentVideoDriver() != "wayland";
        // Wayland cannot do without: there the pointer read below is SDL's own, and the mode ends with the turning (Pointer).
        if (_screen) SDL_SetHint(TakesWarps, "0");
        NativePins.Check(SDL_StartTextInput(window), "text of the keys");
    }

    // Asked each time: a window that goes to a screen with another scale has other pixels from one event to the next.
    public int PixelWidth => Pixels().Width;
    public int PixelHeight => Pixels().Height;
    public float Density => SDL_GetWindowPixelDensity(_window) is > 0f and var density ? density : 1f;

    private (int Width, int Height) Pixels()
    {
        int width, height;
        NativePins.Check(SDL_GetWindowSizeInPixels(_window, &width, &height), "pixel size");
        return (width, height);
    }

    public ulong Ticks => SDL_GetTicksNS();
    public SDL_Keymod Modifiers => SDL_GetModState();

    public void Pointer(out float x, out float y)
    {
        float px, py;
        if (!_screen)
        {
            if (_warped != 0 && SDL_GetTicksNS() - _warped > WarpsEnd)
            {
                // Else the window would keep the mouse until it loses the front.
                _warped = 0;
                SDL_SetHint(TakesWarps, "0");
                SDL_SetHint(TakesWarps, "1");
            }

            SDL_GetMouseState(&px, &py);
            (x, y) = (px, py);
            return;
        }
        SDL_GetGlobalMouseState(&px, &py);
        int left, top;
        NativePins.Check(SDL_GetWindowPosition(_window, &left, &top), "window position");
        (x, y) = (px - left, py - top); // below 0 as well: the first screen has the 0, not the leftmost
    }

    public void Warp(float x, float y)
    {
        _warped = SDL_GetTicksNS();
        SDL_WarpMouseInWindow(_window, x, y);
    }

    public void ShowPointer(bool show) => NativePins.Check(show ? SDL_ShowCursor() : SDL_HideCursor(), "pointer");
    public uint KeyAt(SDL_Scancode place, SDL_Keymod modifiers) => (uint)SDL_GetKeyFromScancode(place, modifiers, false);

    // MAPVK_VSC_TO_VK on the layout of this thread, on which the messages of the window come.
    public uint VirtualKeyOf(ushort raw) => OperatingSystem.IsWindows() ? MapVirtualKeyExW((uint)(raw & 0xFF), 1, GetKeyboardLayout(0)) : 0;
    public uint CaretBlinkTime => OperatingSystem.IsWindows() ? GetCaretBlinkTime() : 530;

    public void Dispose() => SDL_StopTextInput(_window);

    [DllImport("user32.dll")] private static extern uint MapVirtualKeyExW(uint code, uint mapType, nint layout);
    [DllImport("user32.dll")] private static extern nint GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] private static extern uint GetCaretBlinkTime();
}
