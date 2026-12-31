namespace EnbNext.App;

/// <summary>The graphics device goes away (a driver update, a reset of the card) and comes back. Retail keeps one byte for it
/// (00C005EC): while the device is lost 00924890 asks it 200 ms apart whether it can be reset, resets it, and goes on. Here a lost
/// Direct3D 11 device never comes back itself, so a new one is made with everything on it, 200 ms apart until it works.
/// <para>While there is none, nothing is drawn, and what a frame throws is no fault of the game. The card that was running is
/// waited for first; after <see cref="AnyCardAfter"/> any card will do, and after <see cref="GiveUpAfter"/> the game ends with a
/// message.</para></summary>
internal sealed class DeviceLossRecovery(Func<bool> lost, Func<bool, bool> remake, Action<string> log, Action<string> giveUp, Func<long> milliseconds)
{
    internal const long RetryEvery = 200, AnyCardAfter = 15_000, GiveUpAfter = 60_000;
    /// <summary>So many losses within a minute end the game too: a device that goes each time it is back would be made for ever.</summary>
    internal const int MostLosses = 5;
    private readonly long[] _losses = new long[MostLosses]; // when the last ones were, in a ring
    private int _lossCount;
    private long _since, _next;
    private string? _failure;
    private bool _ended;
    private readonly HashSet<string> _explained = [];

    /// <summary>There is no device now.</summary>
    internal bool Active { get; private set; }

    /// <summary>Once a frame, before anything is drawn: is there a device to draw on? Makes a new one when it is time to.</summary>
    internal bool Ready()
    {
        if (!Notice()) return true;
        if (_ended || milliseconds() < _next) return false;
        long waited = milliseconds() - _since;
        bool again = _lossCount >= MostLosses && _since - _losses[_lossCount % MostLosses] < GiveUpAfter;
        if (again || waited >= GiveUpAfter)
        {
            _ended = true;
            giveUp(again ? FormattableString.Invariant($"The graphics card was lost {MostLosses} times within a minute.")
                : "The graphics card was lost and did not come back" + (_failure is null ? "." : ": " + _failure));
            return false;
        }
        bool made = false;
        try { made = remake(waited >= AnyCardAfter); }
        catch (Exception e) { _failure = e.Message; }
        _next = milliseconds() + RetryEvery;
        if (!made || lost()) return false; // also when the new one went while it was filled
        Active = false;
        log(FormattableString.Invariant($"The graphics device is back after {milliseconds() - _since} ms."));
        return true;
    }

    /// <summary>For what a frame threw: true when the device is lost, which is then the reason.</summary>
    internal bool Explains(Exception fault)
    {
        bool known = Active;
        if (!Notice()) return false;
        if (!known) log("What ended the frame: " + fault.Message);
        // While there is no device everything that draws can fail, but a fault of the game is among it now and then: each is named once.
        else if (_explained.Count < 20 && _explained.Add(fault.Message)) log("Without a graphics device: " + fault);
        return true;
    }

    private bool Notice()
    {
        if (Active) return true;
        if (!lost()) return false;
        Active = true;
        _ended = false;
        _failure = null;
        _explained.Clear();
        _since = _next = milliseconds();
        _losses[_lossCount++ % MostLosses] = _since;
        log("The graphics device is lost.");
        return true;
    }
}
