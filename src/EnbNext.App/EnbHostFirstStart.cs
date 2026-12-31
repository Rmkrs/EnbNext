using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Rendering.OpenGL;
using SDL;

namespace EnbNext.App;

/// <summary>The player closed the window while the game was being prepared: the program ends without a word.</summary>
internal sealed class EnbHostStartGivenUpException() : Exception("The window was closed during the first start.");

/// <summary>Not in the original client: the first start, and the one behind an update of the game, works out the thumbnails of all textures (some seconds; client.exe has a notice for it, 0091B310, which it never shows). The window stands from the
/// beginning, and when the work takes longer than a second a line says what is being done. Between two textures the messages of the window are heard: it can be moved, and it closes. A start that has its thumbnails does nothing of this.</summary>
internal sealed class EnbHostFirstStart(IEnbHostSurface surface, Action<SDL_Event> heard, Func<long> milliseconds)
{
    internal const string Text = "Preparing the game's textures. This is done once.";
    // So often the messages are heard; the work goes on in between.
    private const long Pace = 30;

    /// <summary>The line comes when the work has taken so long (milliseconds).</summary>
    internal static long LineAfter = 1000;

    private EnbVideoRenderer? _renderer;
    private long _began = -1, _next;
    private (int, int) _size;

    /// <summary>What the window says; null: nothing yet.</summary>
    public string? Line { get; private set; }
    public int Pictures { get; private set; }

    /// <summary>Nothing was kept yet: the work will come, and the window stands before anything else is made.</summary>
    public void Begin(EnbGlApi gl, string? thumbnails)
    {
        if (thumbnails is null || Directory.Exists(thumbnails) && Directory.EnumerateFiles(thumbnails, "*.th6").Any()) return;
        _began = milliseconds();
        Show(gl);
    }

    /// <summary>Behind each texture.</summary>
    public void Step(EnbGlApi gl)
    {
        long now = milliseconds();
        if (_began < 0)
        {
            _began = now;
            Show(gl);
        }

        if (now < _next) return;
        _next = now + Pace;
        while (surface.Poll(out var e))
        {
            if ((SDL_EventType)e.type is SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED or SDL_EventType.SDL_EVENT_QUIT) throw new EnbHostStartGivenUpException();
            heard(e);
        }

        if (now - _began < LineAfter) return;
        if (Line is not null && _size == (surface.Display.PixelWidth, surface.Display.PixelHeight)) return;
        Line = Text;
        Show(gl);
    }

    private void Show(EnbGlApi gl)
    {
        var (width, height) = _size = (surface.Display.PixelWidth, surface.Display.PixelHeight);
        if (width <= 0 || height <= 0) return;
        EnbRetailHost.DrawPlain(gl, gl =>
        {
            if (Line is null)
            {
                gl.BindFramebuffer(EnbGlConstants.GL_FRAMEBUFFER, 0);
                gl.ClearColor(0f, 0f, 0f, 1f);
                gl.Clear(EnbGlConstants.GL_COLOR_BUFFER_BIT);
                return;
            }

            if (_renderer is null)
            {
                _renderer = new EnbVideoRenderer(() => new PortableVideoFont("Bahnschrift", Math.Clamp(height / 45f, 15f, 40f)));
                _renderer.InitializeGl(gl);
            }

            _renderer.SetFrame(null, new EnbRetailVideoSubtitle(0, uint.MaxValue, 0xD8E8F4, 8, 2, Line)); // a new one each time, for another size has another place
            _renderer.RenderGl(gl, 0, width, height);
        });
        surface.Present();
        Pictures++;
    }

    /// <summary>The graphics are there, or did not come: what it had on the card goes.</summary>
    public void End(EnbGlApi gl)
    {
        if (_renderer is { } renderer) EnbRetailHost.DrawPlain(gl, renderer.DeinitializeGl);
        _renderer = null;
    }
}
