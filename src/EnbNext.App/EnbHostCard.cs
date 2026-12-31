using System.Diagnostics;
using EnbNext.Client;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.App;

/// <summary>What <see cref="EnbHostCard"/> asks of the window that presents; <see cref="SdlCardWindow"/> is the real one.</summary>
internal interface IEnbCardWindow
{
    /// <summary>Linux settles the card when the program starts.</summary>
    bool CanSwitch { get; }
    long? Card { get; }
    bool Lost { get; }
    /// <summary>The cards that are there, by the key that is kept and the id that a device is made on.</summary>
    (string Key, string Name, long Id)[] Cards();
    /// <summary>Another context on that card (null: the one the system picks), or the old card's again and an exception.</summary>
    void Switch(long? id);
    /// <summary>Another context in place of a lost one, or an exception.</summary>
    void Remake(long? id);
    EnbGlApi Gl { get; }
}

internal sealed class SdlCardWindow(SdlGameWindow window) : IEnbCardWindow
{
    public bool CanSwitch => window.CanSwitchAdapter;
    public long? Card => window.AdapterLuid;
    public bool Lost => window.DeviceLost;
    public (string Key, string Name, long Id)[] Cards() => OperatingSystem.IsWindows() ? [.. WindowsGraphicsAdapters.List().Select(c => (c.Key, c.Name, c.Luid))]
        : OperatingSystem.IsLinux() ? [.. LinuxGraphicsAdapters.List().Select(c => (c.Adapter.Key, c.Adapter.Name, 0L))] : [];
    public void Switch(long? id) => window.SwitchAdapter(id);
    public void Remake(long? id) => window.RemakeDevice(id);
    public EnbGlApi Gl => window.Gl;
}

/// <summary>What Next itself has on the graphics card (its own windows, the browser): it lets go of it before the context goes, and makes it again on the next one. The client's own objects need none (<see cref="EnbRetailHost.Renew"/>).</summary>
/// <param name="Suspend">true: the context is lost already.</param>
internal readonly record struct EnbHostCardOwner(Action<bool> Suspend, Action Resume);

/// <summary>The graphics card for the ported client: the choice of the options in play, and the way back when the device is lost (a driver update, a reset of the card). The card that was running is waited for first (<see cref="DeviceLossRecovery"/>,
/// <see cref="GraphicsRemake"/>). The client's objects stay, and get their GL side again by retail's own way back from a lost device (00921C50); the objects are not made anew.</summary> <param name="running">The key of the card that the window was
/// made on, null when the system picked it.</param> <param name="film">A film is on: its decoder has things of its own on the card, so there is no other card before its end.</param>
internal sealed class EnbHostCard(IEnbCardWindow window, string? running, Func<bool> film, Action<Action> contain, Action<string> log, Action<string> giveUp, Func<long> milliseconds, params EnbHostCardOwner[] owners)
{
    private DeviceLossRecovery? _loss;
    private GraphicsRemake? _remake;
    private string? _lastKey;
    private long _lastId;

    /// <summary>The card in use as it was chosen; null: the system's.</summary>
    internal string? Running { get; private set; } = running;

    /// <summary>As in the options: Automatic first; none when there is nothing to choose from.</summary>
    internal (string? Key, string Name)[] Choices()
    {
        var cards = window.Cards();
        return cards.Length == 0 ? [] : [(null, "Automatic"), .. cards.Select(c => ((string?)c.Key, c.Name))];
    }

    /// <summary>A card that is used only when the program starts again (Linux).</summary>
    internal bool AtRestart(string? key) => !window.CanSwitch && key != Running;

    /// <summary>Between two turns. Null: done; else why not, for the player, and the card is the one it was.</summary>
    internal string? Choose(string? key)
    {
        if (key == Running || !window.CanSwitch) return null;
        if (film()) return "The graphics card can be changed when the video has ended.";
        long? id = null;
        if (key is not null)
        {
            var card = Array.Find(window.Cards(), c => c.Key == key);
            if (card.Key is null) return "That graphics card is not available.";
            id = card.Id;
            if (id == window.Card)
            {
                Running = key; // the system had picked it: nothing moves
                return null;
            }
        }
        long started = milliseconds();
        string? failure = null;
        foreach (var owner in owners) contain(() => owner.Suspend(false));
        try
        {
            window.Switch(id);
            Running = key;
        }
        catch (InvalidOperationException ex) { failure = "That graphics card could not be used: " + ex.Message; }
        Resume();
        log(FormattableString.Invariant($"Graphics card changed in {milliseconds() - started} ms{(failure is null ? "" : " (" + failure + ")")}."));
        return failure;
    }

    private void Resume()
    {
        EnbRetailHost.Renew(window.Gl);
        foreach (var owner in owners) contain(owner.Resume);
    }

    /// <summary>The client is there: it asks from now on whether the device is lost, and draws nothing while it is.</summary>
    internal void Watch() => EnbRetailHost.AskWhetherLost(() => window.Lost);

    private DeviceLossRecovery Loss => _loss ??= new(() => window.Lost, Remake, log, giveUp, milliseconds);

    /// <summary>There is no device now.</summary>
    internal bool IsLost => _loss is { Active: true };

    /// <summary>Once a turn, before anything is drawn: is there a device? Makes one when it is time to. At the latest a minute after a loss the client is told to end.</summary>
    internal bool Ready()
    {
        if (!Loss.Ready()) return false;
        if (window.Card is { } id && id != _lastId)
        {
            _lastId = id;
            foreach (var card in window.Cards()) if (card.Id == id) _lastKey = card.Key;
        }
        return true;
    }

    /// <summary>For what a turn threw: true when the device is lost, which is then the reason.</summary>
    internal bool Explains(Exception fault) => Loss.Explains(fault);

    private bool Remake(bool anyCard)
    {
        _remake ??= new(contain, [.. owners.Select(owner => (Action)(() => owner.Suspend(true)))], () => [.. window.Cards().Select(c => (c.Key, c.Id))], window.Remake, Resume);
        return _remake.Try(_lastKey ?? Running, anyCard, key =>
        {
            // The next loss waits for this card. A chosen one that was not to be had is not the one in use; the choice itself stays the player's.
            _lastKey = key;
            if (Running != key) Running = null;
        });
    }
}

/// <summary>How many turns the ported client has in a second. The kernel itself waits for nothing while there are pictures (the tasks' interval is 0 then), and retail with another window in front has two turns a second and no picture: that is
/// not passed on, so six clients side by side all go on. The player's limit for the background sets it; 60 before a world is there.</summary>
internal sealed class EnbHostPace(Func<bool> world, Func<bool> front, Func<int> foregroundLimit, Func<int> backgroundLimit, Func<long> ticks, Action<long> sleepUntil)
{
    private long _began = ticks(), _due = ticks();

    internal int PerSecond => Math.Clamp(EnbFrameRatePolicy.Resolve(world(), front(), foregroundLimit(), backgroundLimit()), 1, EnbFrameRatePolicy.Highest);

    /// <summary>Behind each turn: the rest of its time. Windows wakes nobody within a millisecond, so what a rest was too long the next one is shorter, and the number is met on the whole (it was 333 of 360) without waiting awake. A turn that took longer itself is not made up for,
    /// and none is ever shorter than the highest rate allows.</summary>
    internal void Rest()
    {
        long due = _due + Stopwatch.Frequency / PerSecond;
        sleepUntil(Math.Max(due, _began + (Stopwatch.Frequency + EnbFrameRatePolicy.Highest - 1) / EnbFrameRatePolicy.Highest));
        _began = ticks();
        _due = _began - due <= Stopwatch.Frequency / 500 ? due : _began;
    }
}
