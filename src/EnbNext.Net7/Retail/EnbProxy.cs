namespace EnbNext.Net7.Retail;

/// <summary>Sends one whole datagram for the proxy part: from which of its two UDP clients, to which port of the server. It is called with the
/// proxy part's lock held, so that the sends keep the order of what caused them. The host only puts a copy of the datagram in a queue
/// here: it takes no lock of its own that it could hold while it calls the proxy part, and it does not wait. It may end the proxy
/// part here.</summary>
internal unsafe delegate void EnbProxySend(EnbProxyClient from, ushort port, byte* datagram, int length);

/// <summary>The part of Net7Proxy that stands between the server's datagrams and the client's connection, ported from net7proxy.exe (its
/// addresses, not client.exe's). It ends where the proxy writes to the client's TCP socket: at <see cref="EnbClientLine.Append"/>. <para>One
/// object for the process, as the proxy's globals: its two clients, their shared state, one lock. In the proxy the receive threads and the
/// workers hold a critical section only around parts of their steps, so what two of them do at the same moment depends on the scheduler; here
/// one step runs at a time, which is one of the orders the proxy can take. What is undefined there (a read or write outside a buffer, an endless
/// loop) is refused here: such a datagram counts as a bad one. The packets lie outside the GC heap; a datagram makes nothing on
/// it.</para></summary>
internal sealed unsafe partial class EnbProxy : IDisposable
{
    /// <summary>The proxy's locks (+0x3817F of a client and the one of its TCP side) as one.</summary>
    private readonly object _lock = new();
    private readonly EnbProxySend _send;
    private uint _clockOrigin;          // 0044E604

    /// <summary>0044E620 +0x22E: the client of the sector connection; the ordered step works on this one only.</summary>
    public readonly EnbProxyClient Sector = new();
    /// <summary>0044E620 +0x232: the client of the control connection.</summary>
    public readonly EnbProxyClient Control = new();
    /// <summary>0044E620 +0xB10: the connection to the client; null while there is none.</summary>
    public EnbClientLine* Line;
    /// <summary>0044E636: /POPT.</summary>
    public readonly bool Optimise;
    /// <summary>0044E614: /EXREORDER.</summary>
    public readonly bool Reorder;

    /// <summary>0044E634: a client has begun a sector's login (0x0002) or is on its way out (0x00B9).</summary>
    public bool Started { get; private set; }

    /// <summary>GetTickCount; tests give another.</summary>
    private readonly Func<uint> _tickCount;
    /// <summary>Tests give a Sleep of their own.</summary>
    internal Action<int>? Sleep;

    // The end of the proxy part. The proxy's own clients live as long as its process; these live as long as a session.
    private bool _ended, _freed;
    private int _depth;                                         // how often the thread that has the lock has taken it
    private readonly ManualResetEvent _stop = new(false);       // never closed by hand: a thread of the host may still wait on it
    private Thread? _workers;

    /// <summary>The Sleep of a thread that is not the workers', called without the lock. It ends early when the proxy part does.</summary>
    private void Rest(int milliseconds)
    {
        if (Sleep != null) Sleep(milliseconds);
        else _stop.WaitOne(milliseconds);
    }

    /// <summary>The proxy's switches, and what the server is told of them at the Master login (00414BE1..00414C07): 1 for /POPT,
    /// 2 for /SP, 4 for /EXREORDER.</summary>
    public readonly Net7FeatureFlags Features;

    public EnbProxy(bool optimise, bool reorder, EnbProxySend send, Func<uint>? tickCount = null)
        : this((optimise ? Net7FeatureFlags.UdpPacketOptimisation : 0) | (reorder ? Net7FeatureFlags.SectorCaching : 0), send, tickCount)
    {
    }

    public EnbProxy(Net7ServerOptions options, EnbProxySend send) : this(options.ProxyFeatures, send) { }

    public EnbProxy(Net7FeatureFlags features, EnbProxySend send, Func<uint>? tickCount = null)
    {
        Features = features;
        Optimise = (features & Net7FeatureFlags.UdpPacketOptimisation) != 0;
        Reorder = (features & Net7FeatureFlags.SectorCaching) != 0;
        _send = send;
        _tickCount = tickCount ?? (static () => (uint)Environment.TickCount);
        _clockOrigin = _tickCount();
        Stream = ReadStream;
        ReRequest = StartReRequest;
    }

    /// <summary>00405D00: milliseconds since the start, 31 bits.</summary>
    internal uint Now => (_tickCount() - _clockOrigin) & 0x7FFFFFFF;

    /// <summary>0040CC40: the header with the client's ID and its next send number, then the data.</summary>
    internal void SendNumbered(EnbProxyClient from, ushort port, ushort opcode, void* data, int count)
    {
        byte* to = from.SendBuffer;
        *(short*)to = (short)(count + 12);
        *(ushort*)(to + 2) = opcode;
        *(int*)(to + 4) = from.Id;
        *(int*)(to + 8) = from.SendSequence++;
        if (count != 0) System.Runtime.InteropServices.NativeMemory.Copy(data, to + 12, (nuint)count);
        Send(from, port, to, count + 12);
    }

    private void Send(EnbProxyClient from, ushort port, byte* datagram, int length)
    {
        if (_ended) return;
        BeforeHostSend();
        try { _send(from, port, datagram, length); }
        finally { AfterHostSend(); }
    }

    // ---- the rule for the host's sends, checked in debug builds: it may only put a copy in a queue. A send that waits for a lock another
    // thread of the host holds while that one calls the proxy part hangs both for good; seen here the first time it waits at all.

    internal bool CheckHostSends =
#if DEBUG
        true;
#else
        false;
#endif
    private WaitWatch? _waitWatch;
    private SynchronizationContext? _hostContext;

    /// <summary>Is asked for every wait of its thread: a lock that is taken, an event, a join (not Sleep).</summary>
    private sealed class WaitWatch : SynchronizationContext
    {
        public bool Waited;
        public WaitWatch() => SetWaitNotificationRequired();

        public override int Wait(IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout)
        {
            Waited = true;
            return base.Wait(waitHandles, waitAll, millisecondsTimeout);
        }
    }

    private void BeforeHostSend()
    {
        if (!CheckHostSends) return;
        _waitWatch ??= new WaitWatch();
        _waitWatch.Waited = false;
        _hostContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(_waitWatch);
    }

    private void AfterHostSend()
    {
        if (_waitWatch == null || SynchronizationContext.Current != _waitWatch) return;
        SynchronizationContext.SetSynchronizationContext(_hostContext);
        if (_waitWatch.Waited)
            throw new InvalidOperationException("The host's send waited while the proxy part's lock was held. It may only put a copy of what it gets in a queue.");
    }

    /// <summary>0040F220: to the client's own port, while it has an ID and forwards; else nothing.</summary>
    internal void SendIfForwarding(EnbProxyClient from, ushort opcode, void* data, int count)
    {
        if (from.Id != 0 && from.Forwards) SendNumbered(from, from.Port, opcode, data, count);
    }

    private Held Hold()
    {
        Monitor.Enter(_lock);
        _depth++;
        return new Held(this);
    }

    /// <summary>The lock, until the end of a using. The last one out after the end frees.</summary>
    private readonly ref struct Held(EnbProxy proxy)
    {
        public void Dispose()
        {
            if (proxy._depth == 1 && proxy._ended && !proxy._freed) proxy.Free();
            proxy._depth--;
            Monitor.Exit(proxy._lock);
        }
    }

    /// <summary>Marks the end and waits for the workers' thread. From then on nothing is sent and <see cref="Line"/> is not used. A thread
    /// of the host that waits for the lock or rests in a call finds the mark when it goes on, and leaves without touching anything.
    /// From inside a call of the proxy part (its send) or on its own thread this only marks: that call is still using what is to be
    /// freed, and frees it when it is done.</summary>
    public void Dispose()
    {
        bool inside = Monitor.IsEntered(_lock);
        Thread? workers;
        using (Hold())
        {
            if (_ended) return;
            _ended = true;
            Quit = true;
            Line = null;
            _stop.Set();
            Monitor.PulseAll(_lock);
            workers = _workers;
        }
        if (!inside && workers != Thread.CurrentThread) workers?.Join();
    }

    /// <summary>For tests: everything is freed.</summary>
    internal bool IsFreed => Volatile.Read(ref _freed);

    private void Free()
    {
        _freed = true;
        FreeJobs();
        FreeStream();
        FreeEffects();
        Sector.Dispose();
        Control.Dispose();
    }
}

/// <summary>One UDP client of the proxy (0x382D9 bytes, set up by 0040E8C4): the fields its part here uses, at their offsets.</summary>
internal sealed unsafe class EnbProxyClient : IDisposable
{
    private const int BufferBytes = 0x10000, ToClientBytes = 0x8000;
    public const int HandoffBytes = 0xC0, RepeatedBytes = 9 + 16, MailBytes = 0x8000;
    private byte* _buffers = (byte*)System.Runtime.InteropServices.NativeMemory.AllocZeroed(2 * BufferBytes + ToClientBytes + HandoffBytes + RepeatedBytes + MailBytes);

    /// <summary>+0x10: the avatar's ID, in every header.</summary>
    public int Id;
    /// <summary>+0x1002F, 0x10000 bytes: the datagram being sent.</summary>
    public byte* SendBuffer => _buffers;
    /// <summary>+0x2802F, 0x10000 bytes: a split packet being put together.</summary>
    public byte* SplitBuffer => _buffers + BufferBytes;
    /// <summary>+0x2002F, 0x8000 bytes: frames on their way to the client.</summary>
    public byte* ToClient => _buffers + 2 * BufferBytes;
    public const int ToClientRoom = ToClientBytes;

    /// <summary>+0x381FC, 0xC0 bytes: the body of the last 0x003A.</summary>
    public byte* Handoff => _buffers + 2 * BufferBytes + ToClientBytes;

    /// <summary>+0x382C0: the payload of the repeated leave (9 bytes) and, behind it at +0x382C9, of the repeated action (16).</summary>
    public byte* Repeated => Handoff + HandoffBytes;

    /// <summary>What +0x380CE points at in the proxy: the body of the last answer.</summary>
    public byte* MailBuffer => Repeated + RepeatedBytes;
    public EnbProxy.Mailbox Mail;
    /// <summary>+0x08: the server's address, as the socket has it.</summary>
    public uint ServerAddress;
    /// <summary>+0x18, the other way round: this client takes nothing more; its host closes the socket.</summary>
    public bool Closed;
    /// <summary>+0x380CB: the server has answered 0x1000.</summary>
    public bool ServerThere;
    /// <summary>+0x0C: the sector's number; a starbase has 10000 and more. The way into a sector sets it (00401790, <see cref="EnbProxy.FromMasterClient"/>).</summary>
    public int SectorId;
    /// <summary>+0x38156: until then the heartbeat goes at its fastest; 0: no such time.</summary>
    public uint FastUntil;
    /// <summary>+0x380B3: the number of the packet the split starts in; after another good packet the number after it.</summary>
    public int SplitStart;
    /// <summary>+0x380B7, as an offset in <see cref="SplitBuffer"/>.</summary>
    public int SplitAt;
    /// <summary>+0x380BB: the bytes still missing.</summary>
    public int SplitLeft;
    /// <summary>+0x380BF: the bytes missing after the start.</summary>
    public int SplitTotal;
    /// <summary>+0x380C3: the time the next 0x0034 gets instead of its own; 0: none.</summary>
    public uint ClientTime;
    /// <summary>+0x380C8: the action itself has been sent, so the sector may hand over.</summary>
    public bool Armed;
    /// <summary>+0x380C7: the client goes through a gate or a door.</summary>
    public bool Transition;
    /// <summary>+0x380CA: no ordered step.</summary>
    public bool Paused;
    /// <summary>+0x380CD: what comes and goes is passed on.</summary>
    public bool Forwards;
    /// <summary>+0x3815C.</summary>
    public ushort Port;
    /// <summary>+0x38162: the number of the next packet; -1 until number 0 is there.</summary>
    public int Cursor;
    /// <summary>+0x38166.</summary>
    public int Marker;
    /// <summary>+0x3816B: the login is through (0x0005 has been passed on). Read of the control client only.</summary>
    public bool LoginComplete;
    /// <summary>+0x3816D: the login was asked to start again (0x2022).</summary>
    public bool Restarting;
    /// <summary>+0x3816E: a 0x003A has come since the last action. One mark for every handoff that is repeated.</summary>
    public bool HandoffSeen;
    /// <summary>+0x3816F: every packet up to the marker is there, and the server knows (0x202C).</summary>
    public bool CacheComplete;
    /// <summary>+0x38170: the client has sent its 0x0002 to the new sector.</summary>
    public bool ClientReady;
    /// <summary>+0x38172: the packets are only looked through for the marker 0x202B.</summary>
    public bool ScanMode;
    /// <summary>+0x38173.</summary>
    public uint RestartedAt;
    /// <summary>+0x3817B: the number of the packet that came last as a new one; it can go back.</summary>
    public int LastSeen;
    /// <summary>+0x3819B: the packets by number: a datagram in native memory or one of the marks of <see cref="EnbProxy"/>.</summary>
    public EnbProxyMap Packets;
    /// <summary>+0x381BB: 0 for a 0x2016, 1 for a 0x201A.</summary>
    public EnbProxyMap Variants;
    /// <summary>+0x381EC: 1 for an object that was made and not removed (/POPT).</summary>
    public EnbProxyMap Created;
    /// <summary>+0x381E7: the next send number.</summary>
    public int SendSequence;
    /// <summary>+0x381EB: the packet at the cursor was bad once already.</summary>
    public bool BadOnce;

    public void Dispose()
    {
        ClearPackets();
        Packets.Destruct();
        Variants.Destruct();
        Created.Destruct();
        System.Runtime.InteropServices.NativeMemory.Free(_buffers);
        _buffers = null;
    }

    /// <summary>0040DED0 on the packets and 0040DF20 on their variants. The proxy forgets the datagrams without freeing them; here
    /// they are freed.</summary>
    public void ClearPackets()
    {
        Packets.Clear(freeValues: true);
        Variants.Clear(freeValues: false);
    }
}

/// <summary>The proxy's std::map from a packet's number to a value (operator[] 00412430, 004124B0, clear 0040DED0): asking for a number
/// makes it, with 0. Nothing walks it in order, so it is a table with chains here.</summary>
internal unsafe struct EnbProxyMap
{
    private struct Node
    {
        public Node* Next;
        public int Key;
        public nint Value;
    }

    private Node** _heads;
    private int _headCount;
    private int _count;

    public readonly int Count => _count;

    public nint* At(int key)
    {
        if (_heads != null)
            for (Node* node = _heads[key & (_headCount - 1)]; node != null; node = node->Next)
                if (node->Key == key) return &node->Value;
        if (_count >= _headCount) Grow();
        var made = (Node*)System.Runtime.InteropServices.NativeMemory.Alloc((nuint)sizeof(Node));
        Node** head = &_heads[key & (_headCount - 1)];
        *made = new Node { Next = *head, Key = key };
        *head = made;
        _count++;
        return &made->Value;
    }

    private void Grow()
    {
        int count = Math.Max(64, _headCount * 2);
        var heads = (Node**)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)count, (nuint)sizeof(Node*));
        for (int i = 0; i < _headCount; i++)
            for (Node* node = _heads[i], next; node != null; node = next)
            {
                next = node->Next;
                Node** head = &heads[node->Key & (count - 1)];
                node->Next = *head;
                *head = node;
            }
        System.Runtime.InteropServices.NativeMemory.Free(_heads);
        _heads = heads;
        _headCount = count;
    }

    public void Clear(bool freeValues)
    {
        for (int i = 0; i < _headCount; i++)
        {
            for (Node* node = _heads[i], next; node != null; node = next)
            {
                next = node->Next;
                if (freeValues) EnbProxy.FreePacket(node->Value);
                System.Runtime.InteropServices.NativeMemory.Free(node);
            }
            _heads[i] = null;
        }
        _count = 0;
    }

    public void Destruct()
    {
        Clear(freeValues: false);
        System.Runtime.InteropServices.NativeMemory.Free(_heads);
        _heads = null;
        _headCount = 0;
    }
}
