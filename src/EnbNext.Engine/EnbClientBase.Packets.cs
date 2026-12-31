using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The client's connection, what the handlers of the packets keep in the client, and what it sends (the fields by 00726100).
public unsafe partial class EnbClientBase
{
    /// <summary>+0x1124: the connection packets come from and go to.</summary>
    public EnbPacketCacheConnection* Connection1124 { get; set; }

    /// <summary>+0x11: goes to the server with the player's object id. 0; no writer is ported.</summary>
    public bool Flag11;

    /// <summary>+0x113C: the last id the client gave to something of its own; they count down from -1.</summary>
    public int NextOwnId;

    /// <summary>+0x86C: the influence objects (vt+0x54 = 00727B40 is its Register).</summary>
    public readonly EnbClientObjectRegistry InfluenceObjects = new();

    /// <summary>+0x10C0: the server's clock less the client's, in ms (ProcessSetClientTimePacket 00737960 sets it).</summary>
    public long ServerTimeOffset;

    /// <summary>+0x10C8: how far behind the clock the positional updates are, added up so that one of <see cref="DriftWeight"/> parts goes with
    /// each new one; +0x10CC: 32; +0x10D0: how many there were since the last correction.</summary>
    public float DriftSum;
    public int DriftWeight = 0x20;
    public int DriftCount;

    // Not in retail: how far behind the clock the refused updates were since the last one that was not, and how many.
    private readonly int[] _refusedBehind = new int[0x40];
    private int _refused;

    /// <summary>00BE7D6C and 00BE7D70, globals in retail: the updates of the player's own ship by packet 0x3E and 0x41 since the client last
    /// asked for the time.</summary>
    internal int OwnUpdates3E, OwnUpdates41;

    /// <summary>A time of the server as the client's (inline in the positional handlers; the duration of shared/duration.h): as a whole number
    /// with a sign, cut at both its ends; above the greatest is reported.</summary>
    internal uint ToClientTime(uint serverTime)
    {
        long time = serverTime - ServerTimeOffset;
        if (time > int.MaxValue)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B73118, 0x00B95530, 0xBE);
            return int.MaxValue;
        }
        return time < int.MinValue ? 0x80000000 : (uint)(int)time;
    }

    /// <summary>The drift with one more update (inline in 00733DC0 and 00734130, raw): the time since then goes into the sum. After more
    /// than 64 updates that are more than 50 ms off on average the offset is corrected.
    /// <para>Not as in retail: an update that is <paramref name="refused"/> for its time does not go into that sum: one time 25 days ahead would
    /// move the offset by 18 hours (its 32nd part), and then the good ones are refused. The refused ones are counted apart: when 64 come and none between them is
    /// good, it is the offset that is wrong, and it goes by the middle one of them at once; damaged ones among them do not count for it.</para></summary>
    internal void CountDrift(uint time, bool refused)
    {
        int behind = (int)(FrameTime - time);
        if (refused)
        {
            _refusedBehind[_refused] = behind;
            if (++_refused < _refusedBehind.Length) return;
            Array.Sort(_refusedBehind);
            ServerTimeOffset -= _refusedBehind[_refusedBehind.Length / 2];
            DriftCount = 0;
            DriftSum = 0f;
        }
        _refused = 0;
        if (refused) return;
        DriftCount++;
        DriftSum = EnbX87.AddI32(behind, DriftSum - EnbX87.DivByI32(DriftSum, DriftWeight));
        if (Math.Abs(EnbX87.DivByI32(DriftSum, DriftWeight)) > 50f && DriftCount > 0x40) CorrectServerTime();      // 00B03188
    }

    /// <summary>The server's time is unknown (+0x10C0, +0x10C8, +0x10D0 are 0), and what was counted against the old one is forgotten.</summary>
    internal void ForgetServerTime()
    {
        ServerTimeOffset = 0;
        DriftSum = 0f;
        DriftCount = 0;
        _refused = 0;
    }

    /// <summary>SClientAdjustSimplePositionUpdateTimebase 00728180.</summary>
    private void CorrectServerTime()
    {
        ServerTimeOffset -= EnbX87.Ftol(EnbX87.DivByI32(DriftSum, DriftWeight));
        DriftCount = 0;
        DriftSum = 0f;
    }

    /// <summary>Asks for the time with every 33rd update of the player's own ship.</summary>
    internal void CountOwnUpdate(ref int updates)
    {
        if (++updates <= 0x20) return;
        SendRequestTime();
        updates = 0;
    }

    /// <summary>SClientQueueOutgoingPacket 00728150. The packet stays the caller's. Not as in retail, which reads through a null: without a connection the packet is refused and reported ("Connection" 00B70A60, line 0), so that what a
    /// window says when it goes (the talk's 0x55) does not leave the rest of the client behind. The one place for all that is sent.</summary>
    public void SendPacket(EnbPacket* packet)
    {
        if (Connection1124 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B70A60, File, 0);
            return;
        }
        var connection = &Connection1124->Base.Base;
        connection->Vt->SendPacket(connection, packet);
    }

    /// <summary>Asks the server for its time (0x44), as the handlers do it.</summary>
    internal void SendRequestTime()
    {
        EnbRequestTimePacket packet;
        EnbRequestTimePacket.Construct(&packet);
        SendPacket(&packet.Base);
    }

    /// <summary>ClientSetPlayerObjectId 00728010 (vt+0x24; the sclient's 00745730 calls it): +0x112C, and the server hears of it. Answers
    /// the id before. No connection: reported, and then retail reads through the null.</summary>
    public virtual uint SetPlayerObjectId(uint id)
    {
        uint before = PlayerObjectId;
        PlayerObjectId = id;
        if (Connection1124 == null) EnbRetailReport.ReportAssertionFailure(0x00B70A60, File, 0x14A);
        EnbDebugPacket packet;
        EnbDebugPacket.Construct(&packet, id, 0x21, Flag11 ? 1 : 0);
        SendPacket(&packet.Base);
        return before;
    }
}
