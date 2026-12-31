using EnbNext.Host.Sdl;
using SDL;
using SkiaSharp;

namespace EnbNext.App;

/// <summary>SDL's window for the ported client. The pictures of the screen are taken (<see cref="SdlScreenshot"/>): by the compositor on Windows, out of the back buffer elsewhere.</summary> <param
/// name="hidden">The window is never shown (tests, the benchmark).</param>
internal sealed class SdlHostSurface(SdlGameWindow window, bool hidden = false) : IEnbHostSurface, IDisposable
{
    private readonly SdlMessageWindow _messages = Make(window);
    private bool _shown, _seen, _cloaked, _quiet;

    private static unsafe SdlMessageWindow Make(SdlGameWindow window) => new(window.Window);

    internal SdlGameWindow Window => window;
    public IEnbMessageWindow Messages => _messages;
    public IEnbDisplayWindow Display { get; } = new SdlDisplayWindow(window);
    public IEnbCardWindow Card { get; } = new SdlCardWindow(window);
    private WindowsHold? _hold;

    public bool Poll(out SDL_Event e)
    {
        if (_hold is not { } hold) return window.Poll(out e);
        hold.Begin();
        try { return window.Poll(out e); }
        finally { hold.End(); }
    }

    public bool Take(out SDL_Event e) => window.Take(out e);
    public void LetGo() => _hold?.LetGo();

    // Only Windows has such loops.
    public Action? Held
    {
        set
        {
            _hold?.Dispose();
            _hold = value is null || !OperatingSystem.IsWindows() ? null : new WindowsHold(window.NativeHandle, () =>
            {
                window.Held = true;
                try { value(); }
                finally { window.Held = false; }
            });
        }
    }

    public bool Front => window.Focused;

    /// <summary>Where a window comes with its first picture only (Wayland) it has to be shown before that; elsewhere behind it, so that nobody sees an empty one.</summary>
    public void Present()
    {
        bool first = !hidden && !Waits && !_seen;
        if (Waits && window.MapsOnPresent) return;
        if (first && !_shown && window.MapsOnPresent) Show();
        window.Swap();
        if (!first) return;
        if (!_shown) Show();
        if (_cloaked) window.Cloak(false);
        _seen = true;
    }

    public bool Waits { get; set; }

    public void Open(bool quiet)
    {
        _quiet = quiet;
        if (!hidden && !_shown && window.Cloak(true))
        {
            _cloaked = true;
            Show();
            window.Settle();
        }

        if (window.MapsOnPresent) return;
        // What is drawn to has the size of the window only once a picture was handed over: without this one the picture of the start is cut off in the corner, at the size the window was made with.
        window.Clear();
        window.Swap();
    }

    public void Above() => window.Above();

    private void Show()
    {
        if (_quiet) window.ShowQuietly();
        else window.Show();
        _shown = true;
    }

    public void Hide() => window.Hide();
    public bool CloseRequested() => window.CloseRequested();
    public Func<SKBitmap>? Capture => OperatingSystem.IsWindows() && !hidden ? Shot : null;
    private SKBitmap Shot() => SdlScreenshot.Capture(_handle);
    private readonly nint _handle = window.NativeHandle;

    /// <summary>GL's rows go from the bottom up.</summary>
    public unsafe SKBitmap Read()
    {
        int width = window.PixelWidth, height = window.PixelHeight;
        var image = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        byte* pixels = (byte*)image.GetPixels();
        for (int row = 0; row < height; row++) window.Gl.ReadPixels(0, height - 1 - row, width, 1, 0x1908, 0x1401, pixels + row * image.RowBytes);
        return image;
    }

    public void Dispose()
    {
        Held = null;
        _messages.Dispose();
    }
}
