using EnbNext.Engine.Packets;

namespace EnbNext.Engine;

/// <summary>Hears of each hit the server tells (0x64), whoever hits whom: the damage meter.</summary>
public interface IEnbHitListener
{
    /// <summary>The numbers of the packet, before retail's handler makes its texts of them; <paramref name="time"/> is that of the frame.</summary>
    void Hit(uint source, uint victim, float damage, float modifier, int type, int inflicted, uint time);
}

/// <summary>Hears of each question of the server (0xBE: a group, a trade, a wormhole, a rescue), and may answer it before the player sees it.</summary>
public interface IEnbQuestionListener
{
    /// <summary>The text without its end, gone after the call. True or false: that goes to the server, and nothing is shown; null: the player is asked, as in retail.</summary>
    bool? Answer(uint id, int type, ReadOnlySpan<byte> text);

    /// <summary>The time of that question is over (0xBF).</summary>
    void Over(uint id, int type);
}

/// <summary>What a client is doing now: numbers of the sclient that are there already.</summary>
public readonly record struct EnbClientNow(long Character, uint Player, int StartId, uint Target, uint Time, bool Loading, bool InStation, bool ConnectionLost);

/// <summary>That, for another thread (multibox, reports, Discord): written once a frame, read whole at any time. Nobody waits: the game writes over it, and who reads in that moment reads again.</summary>
public sealed class EnbClientNowBoard
{
    private int _version;           // odd while it is written
    private EnbClientNow _now;

    /// <summary>How many frames it was written in.</summary>
    public int Frames => Volatile.Read(ref _version) >> 1;

    /// <summary>On the frame's thread only.</summary>
    internal void Write(in EnbClientNow now)
    {
        Volatile.Write(ref _version, _version + 1);
        Interlocked.MemoryBarrier();
        _now = now;
        Volatile.Write(ref _version, _version + 1);
    }

    public EnbClientNow Read()
    {
        var wait = new SpinWait();
        while (true)
        {
            int before = Volatile.Read(ref _version);
            var now = _now;
            Interlocked.MemoryBarrier();
            if ((before & 1) == 0 && before == Volatile.Read(ref _version)) return now;
            wait.SpinOnce();
        }
    }
}

// What Next's own things ask of the client and retail does not have. Each is null when nobody uses it, and then a null check is all it costs.
public unsafe partial class EnbSClient
{
    public IEnbHitListener? HitListener { get; set; }
    public IEnbQuestionListener? QuestionListener { get; set; }
    public EnbClientNowBoard? NowBoard { get; set; }

    /// <summary>One of the two threw: it and why, once until the next sector. The packet goes on as without it; one that throws <see cref="FaultsOfAListener"/> times in a row is not asked again before the next sector. What this throws goes nowhere.</summary>
    public Action<object, Exception>? ListenerFailed { get; set; }
    public const int FaultsOfAListener = 3;

    private struct ListenerGuard
    {
        public int InARow;
        public bool Told;
        public readonly bool IsOff => InARow >= FaultsOfAListener;
    }
    private ListenerGuard _hitGuard, _questionGuard;

    private void Fault(ref ListenerGuard guard, object listener, Exception fault)
    {
        guard.InARow++;
        if (guard.Told) return;
        guard.Told = true;
        try { ListenerFailed?.Invoke(listener, fault); }
        catch (Exception) { } // the log must never become the next fault
    }

    // The client is in a sector: Next's own things may be tried again.
    private void NewSectorForNext()
    {
        _hitGuard = _questionGuard = default;
        EnbOwnInterface.NewSector();
    }

    internal void HearHit(EnbDamagePacket* hit)
    {
        if (HitListener is not { } listener || _hitGuard.IsOff) return;
        try
        {
            listener.Hit((uint)hit->Source, (uint)hit->Victim, hit->Damage, hit->Modifier, hit->Type, hit->Inflicted, FrameTime);
            _hitGuard.InARow = 0;
        }
        catch (Exception fault) { Fault(ref _hitGuard, listener, fault); }
    }

    // True: it was answered here.
    private bool AnswerForPlayer(byte* text, uint id, int type)
    {
        if (QuestionListener is not { } listener || _questionGuard.IsOff) return false;
        bool? answer = null;
        try
        {
            answer = listener.Answer(id, type, text == null ? default : EnbGadget.TextOf(text));
            _questionGuard.InARow = 0;
        }
        catch (Exception fault) { Fault(ref _questionGuard, listener, fault); }
        if (answer is not { } yes) return false;
        ((IEnbInterfaceClient)this).SendActionAnswer(id, yes);
        return true;
    }

    private void HearOver(uint id, int type)
    {
        if (QuestionListener is not { } listener || _questionGuard.IsOff) return;
        try
        {
            listener.Over(id, type);
            _questionGuard.InARow = 0;
        }
        catch (Exception fault) { Fault(ref _questionGuard, listener, fault); }
    }

    // The last thing of a frame.
    private void WriteNow()
        => NowBoard?.Write(new(AvatarId, PlayerObjectId, StartId1138, IsLoading ? 0 : GetMainViewTarget()?.ObjectId ?? 0, FrameTime, IsLoading, IsInAvatarPresentation, IsConnectionLost));
}
