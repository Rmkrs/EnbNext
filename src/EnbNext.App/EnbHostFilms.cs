using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.App;

/// <summary>A film while it plays.</summary>
internal interface IEnbHostFilm : IDisposable
{
    /// <summary>One turn. False: it is over.</summary>
    bool Step();
    void Render();
    /// <summary>What it has on the graphics card goes: the card changes, or <paramref name="lost"/>, the device is gone already.</summary>
    void LeaveCard(bool lost);
    void OnCard();
}

/// <summary>What plays the films of <see cref="EnbFilmTask"/>. A film that cannot be made or fails is told and is over; the next one, or the login, comes then.</summary>
/// <param name="make">The film of that name, or null when there is none.</param>
internal sealed class EnbHostFilms(Func<string, IEnbHostFilm?> make, Action<string> log) : IEnbFilmPlayer
{
    private IEnbHostFilm? _film;

    /// <summary>For the choice of another card, which waits for the end.</summary>
    internal bool Playing => _film is not null;

    // One that has come to its end stays for its last picture, until the task goes on.
    private bool _ended;
    public bool IsOver => _film is null || _ended;

    public void Open(string name)
    {
        Close();
        try { _film = make(name); }
        catch (Exception ex) { log("A film could not be started: " + ex); }
        _ended = false;
    }

    public void Step() => Contain(film => _ended |= !film.Step());
    public void Draw() => Contain(static film => film.Render());

    public void Close()
    {
        var film = _film;
        _film = null;
        try { film?.Dispose(); }
        catch (Exception ex) { log("The end of a film failed: " + ex); }
    }

    // One that throws is over.
    private void Contain(Action<IEnbHostFilm> work)
    {
        if (_film is null) return;
        try { work(_film); }
        catch (Exception ex)
        {
            log("A film failed: " + ex);
            Close();
        }
    }

    /// <summary>For <see cref="EnbHostCard"/>.</summary>
    internal EnbHostCardOwner OnCard => new(lost => Contain(film => film.LeaveCard(lost)), () => Contain(static film => film.OnCard()));
}

/// <summary>A film of the game (Bink), with its subtitles: the reading runs on another thread, for a picture can take longer than a turn, and the turns show the last one that is ready.</summary>
/// <param name="gl">The entry points of the context that is bound now.</param>
/// <param name="stopReading">Ends a reading that waits.</param>
internal sealed class EnbHostVideo(EnbRetailVideoRuntime video, EnbVideoRenderer renderer, Func<EnbGlApi> gl, Func<(int Width, int Height)> size, Action stopReading, Func<uint> clock, Action<string> log) : IEnbHostFilm
{
    private Task? _reading;
    private bool _onCard, _told;

    public bool Step()
    {
        if (!_onCard) OnCard();
        if (_reading is { } reading)
        {
            if (!reading.IsCompleted) return true;
            _reading = null;
            reading.GetAwaiter().GetResult();
        }
        if (video.Failure is { } failure && !_told)
        {
            _told = true;
            log("Video playback: " + failure);
        }
        if (video.Ended) return false;
        renderer.SetFrame(video.Frame, video.Subtitles.Displayed);
        _reading = Task.Run(() => video.Tick(clock()));
        return true;
    }

    public void Render()
    {
        var (width, height) = size();
        if (_onCard && width > 0 && height > 0) EnbRetailHost.DrawPlain(gl(), gl => renderer.RenderGl(gl, 0, width, height));
    }

    public void LeaveCard(bool lost)
    {
        if (!_onCard) return;
        _onCard = false;
        if (lost) renderer.ContextLost();
        else renderer.DeinitializeGl(gl());
    }

    public void OnCard()
    {
        if (_onCard) return;
        renderer.InitializeGl(gl());
        _onCard = true;
    }

    public void Dispose()
    {
        stopReading();
        video.Dispose(); // waits for a reading that is under way
        renderer.SetFrame(null, null);
        LeaveCard(false);
    }
}
