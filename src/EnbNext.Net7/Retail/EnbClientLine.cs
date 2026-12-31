using EnbNext.Net7.Transport;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

/// <summary>The host seam where retail's client has its TCP socket to the proxy (the socket transport of wwonline, made by
/// 008BBxxx). Both ends are in this process: what the proxy part appends is what the client's recv would give, what the client writes
/// is what its send would take. Of the transport's fields the two byte queues, the open flag and the lock are here. It lies on
/// the retail heap and goes when both ends let go of it.</summary>
public unsafe struct EnbClientLine
{
    private int _ends;
    private int _open;                     // +0x0C
    private EnbByteChunkQueue _received;   // +0x14
    private EnbByteChunkQueue _sent;       // +0x38
    private uint _lock;                    // +0x58, the critical section
    private int _connects;
    /// <summary>+0x74: the address the client sees as the other side's (008BC710), in host order.</summary>
    public uint PeerAddress;

    /// <summary>A line with two ends: one for a <see cref="EnbTcpConnection"/>, one for the proxy part or for the link to a server (<see cref="EnbGlobalServerLink"/>), which first has to be made: then the line <paramref name="connects"/>.</summary>
    public static EnbClientLine* Create(uint peerAddress, bool connects = false)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbClientLine>();
        self->_ends = 2;
        self->_open = 1;
        self->_received.Construct();
        self->_sent.Construct();
        self->_lock = 0;
        self->_connects = connects ? 1 : 0;
        self->PeerAddress = peerAddress;
        return self;
    }

    /// <summary>An end closes the line and lets go of it; the second one frees it. What was appended before stays readable for the
    /// client, as after a FIN; the other end's writes go nowhere.</summary>
    public static void Release(EnbClientLine* self)
    {
        Volatile.Write(ref self->_open, 0);
        EnbLineWakes.Wake(self);
        if (Interlocked.Decrement(ref self->_ends) != 0) return;
        self->_received.Destruct();
        self->_sent.Destruct();
        EnbRetailHeap.FreeMemory(self);
    }

    /// <summary>Closes the line and keeps the end: what was appended before stays readable. A second time it does nothing.</summary>
    public void Close()
    {
        Volatile.Write(ref _open, 0);
        EnbLineWakes.Wake((EnbClientLine*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref this));      // whoever waits for more hears that none comes
    }

    /// <summary>The other end is not there yet, and it is not known whether it will be. What the client writes meanwhile waits.</summary>
    public bool Connects => Volatile.Read(ref _connects) != 0;

    /// <summary>It is there now, or, on a closed line, will never be.</summary>
    public void Connected() => Volatile.Write(ref _connects, 0);

    /// <summary>+0x0C: neither end has closed it.</summary>
    public bool IsOpen => Volatile.Read(ref _open) != 0;

    /// <summary>The client's read, 008BC280 with no time to wait: the bytes there are, at most <paramref name="room"/>; -1 when
    /// there are none now; 0 when the line is closed and empty.</summary>
    public int Read(byte* target, int room)
    {
        Enter();
        try { return _received.ByteCount != 0 || room == 0 ? _received.Consume(target, room) : IsOpen ? -1 : 0; }
        finally { Leave(); }        // the queue makes and gives back blocks, and may find no memory: then the other thread must not wait for good
    }

    /// <summary>The client's write, 008BBF00: all of it, or 0 on a closed line.</summary>
    public int Write(byte* source, int count)
    {
        if (!IsOpen) return 0;
        Enter();
        try { _sent.Append(source, count); }
        finally { Leave(); }
        EnbLineWakes.Wake((EnbClientLine*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref this));
        return count;
    }

    /// <summary>The proxy part's send to the client: appended whole, so a frame is never seen in part. Any thread. False on a
    /// closed line.</summary>
    public bool Append(byte* source, int count)
    {
        if (!IsOpen) return false;
        Enter();
        try { _received.Append(source, count); }
        finally { Leave(); }
        return true;
    }

    /// <summary>The proxy part's read of what the client wrote: at most <paramref name="room"/> bytes, 0 when there are none.</summary>
    public int TakeWritten(byte* target, int room)
    {
        Enter();
        try { return _sent.Consume(target, room); }
        finally { Leave(); }
    }

    private void Enter()
    {
        var wait = new SpinWait();
        while (Interlocked.Exchange(ref _lock, 1) != 0) wait.SpinOnce();
    }

    private void Leave() => Volatile.Write(ref _lock, 0);
}
