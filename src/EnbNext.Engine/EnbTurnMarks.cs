using System.Diagnostics;

namespace EnbNext.Engine;

/// <summary>What the player causes himself, or what loads because of him: a turn that takes long then is no lag of the game.</summary>
internal enum EnbOwnChange
{
    None,
    /// <summary>It is held, moved, sized, snapped, maximized, minimized, on another screen, or goes into focus mode or out of it.</summary>
    Window,
    /// <summary>The options of the picture: detail, better graphics, textures, the card, the scale of the interface.</summary>
    Picture,
    /// <summary>Original or Modern.</summary>
    Interface,
    /// <summary>The first page, with which the browser starts.</summary>
    Browser,
    /// <summary>A world, a sector or a station was entered.</summary>
    Place,
    /// <summary>The game is the window in front again.</summary>
    Front,
}

/// <summary>Not in the original client: when the parts of a turn of <see cref="EnbKernel"/> ended, for the reports about lag. The kernel writes them when it has one (<see cref="EnbKernel.Marks"/>); fields only.</summary>
public sealed class EnbTurnMarks
{
    private readonly Func<long> _now;
    private long _begin, _messages, _host, _slept, _ran, _drawn, _until;
    private EnbOwnChange _change;
    private int _fresh;
    // EnbTurnParts as this turn began, as the last one began that the monitor heard of, and what they had between the two when that was a stop.
    private readonly long[] _parts = new long[EnbTurnParts.Count], _partsTold = new long[EnbTurnParts.Count], _partsOfStop = new long[EnbTurnParts.Count];

    /// <param name="now">Tests: the clock, in ticks of <see cref="Stopwatch"/>.</param>
    public EnbTurnMarks(Func<long>? now = null) => _now = now ?? Stopwatch.GetTimestamp;

    /// <summary>The turn begins: the messages of the window come first.</summary>
    public void Begin()
    {
        _begin = _messages = _host = _slept = _ran = _drawn = _now();
        EnbTurnParts.Read(_parts);
        if (_fresh == 0) return;
        _fresh--;
        _until = _begin + TicksOf(_change);
    }

    /// <summary>How long such a change goes on behind it, and nothing is judged.</summary>
    internal static TimeSpan LengthOf(EnbOwnChange change) => TimeSpan.FromSeconds(change switch { EnbOwnChange.None => 0, EnbOwnChange.Place => 20, EnbOwnChange.Front or EnbOwnChange.Browser => 5, _ => 2 });
    /// <summary>The same for the log.</summary>
    internal static string? NameOf(EnbOwnChange change) => change switch
    {
        EnbOwnChange.Window => "the window was moved, sized or switched",
        EnbOwnChange.Picture => "the options of the picture were changed",
        EnbOwnChange.Interface => "the interface was changed",
        EnbOwnChange.Browser => "the browser was starting",
        EnbOwnChange.Place => "a world, a sector or a station had just been entered",
        EnbOwnChange.Front => "the game had just come to the front",
        _ => null,
    };

    private static long TicksOf(EnbOwnChange change) => (long)(LengthOf(change).TotalSeconds * Stopwatch.Frequency);

    /// <summary>The player changes something in this turn. Its time counts from the end of this turn and of the next one, for some of it is done only there.</summary>
    internal void Changed(EnbOwnChange change)
    {
        if (Change != EnbOwnChange.None && _until > _now() + TicksOf(change)) return; // a longer one goes on
        (_change, _until, _fresh) = (change, _now() + TicksOf(change), 2);
    }

    /// <summary>What this turn is excused by.</summary>
    internal EnbOwnChange Change => _begin < _until ? _change : EnbOwnChange.None;
    /// <summary>The messages and the player's keys are dealt with.</summary>
    public void Messages() => _messages = _host = _slept = _ran = _drawn = _now();
    /// <summary>What the host itself had to do is done.</summary>
    public void Host() => _host = _slept = _ran = _drawn = _now();
    /// <summary>The kernel has waited until a task has its time.</summary>
    internal void Slept() => _slept = _ran = _drawn = _now();
    /// <summary>The task in front had its turn; its picture comes now.</summary>
    internal void Ran() => _ran = _drawn = _now();
    /// <summary>The picture is drawn.</summary>
    internal void Drawn() => _drawn = _now();

    /// <summary>The six moments, for a recording.</summary>
    internal void Write(Span<long> to) => (to[0], to[1], to[2], to[3], to[4], to[5]) = (_begin, _messages, _host, _slept, _ran, _drawn);

    /// <summary>What each part (<see cref="EnbTurnParts"/>) had of the stop the monitor has found (<see cref="EnbLagMonitor.TakeStop"/>), in ticks.</summary>
    internal ReadOnlySpan<long> PartsOfStop => _partsOfStop;

    /// <summary>The turn for the monitor. The waiting counts for the length of the frame, which goes from one beginning to the next, and for none of its parts. A turn that belongs to a change of the player's, and the one before it, are not judged.</summary>
    /// <param name="excuse">Why it is not judged; null: it is, unless a change excuses it.</param>
    internal void Tell(EnbLagMonitor monitor, string? excuse)
    {
        long waited = _slept - _host;
        excuse ??= NameOf(Change);
        monitor.Frame(_begin, _messages, _host, _ran - waited, _drawn - waited, excuse is null, excuse);
        if (monitor.HasStop)
            for (int i = 0; i < _parts.Length; i++) _partsOfStop[i] = _parts[i] - _partsTold[i];
        _parts.CopyTo(_partsTold, 0);
    }
}
