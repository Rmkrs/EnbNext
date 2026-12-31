using System.Net;
using EnbNext.Net7.Gameplay;
using EnbNext.Net7.Retail;
using EnbNext.Net7.Transport;

namespace EnbNext.Net7;

/// <summary>The network of the ported client: what the login task and the game task ask the host for. Retail's client has three TCP connections, all to net7proxy.exe on the same PC (GlobalServer, MasterServer, the sector's);
/// the proxy speaks with the server. Here the proxy part is in this process and a connection is a line in memory.
/// <para>The client's thread calls this; the rest runs on threads of its own, and none of them ends the process: what goes wrong is told (<see cref="Failed"/>), and in the end the client sees a connection that is closed, as it would with retail's proxy.</para>
/// <para>When the proxy part has ended (a server that is gone or restarts, a logoff that ended it) the next login begins with a new one.</para></summary>
public sealed unsafe class EnbHostNetwork : IDisposable
{
    private Net7ServerOptions _options;
    private EnbSecureTicketFetch _tickets;
    private readonly List<EnbGlobalServerLink> _globals = [];

    public EnbHostNetwork(Net7ServerOptions options)
    {
        _options = options;
        _tickets = MakeTickets(options);
    }

    private EnbSecureTicketFetch MakeTickets(Net7ServerOptions options)
        => new(options.Host, options.TicketTcpPort) { Failed = fault => Tell(new InvalidOperationException("The login's link to the server: " + fault.FullName)) };

    /// <summary>The name of the server.</summary>
    public string Host => _options.Host;

    private Task _left = Task.CompletedTask;

    /// <summary>All of it anew with the same server, at the login window alone.</summary>
    public void Again() => GoTo(_options);

    /// <summary>Next's own, at the login window alone: another server from now on. What there is to the one before ends on another thread and nobody waits for it but the end; the client lets go of its connection (EnbLoginTask.Disconnect), and the next one it makes, and
    /// the next ticket, are the other server's.</summary>
    public void GoTo(Net7ServerOptions options)
    {
        lock (_gate)
        {
            if (_disposed) return;
            var (tickets, links, open, next) = (_tickets, _globals.ToArray(), _opening, _next);
            _globals.Clear();
            (_opening, _next, _restsUntil) = (null, null, 0);
            _options = options;
            _tickets = MakeTickets(options);
            _whyNotConnected = "";
            _left = Task.WhenAll(_left, End(open) ?? Task.CompletedTask, End(next) ?? Task.CompletedTask, Task.Run(() =>
            {
                try
                {
                    tickets.Dispose();
                    foreach (var link in links) link.Dispose(false);
                }
                catch (Exception ex) { Tell(ex); }
            }));
        }
    }

    /// <summary>IEnbLoginWorld.Tickets: each is asked for on a thread of its own; the game's thread never waits.</summary>
    public IEnbTicketSource Tickets => _tickets;

    private EnbNetworkSession Found()
    {
        Volatile.Read(ref _leaving)?.Wait();       // the server hears first that the one before has gone
        bool begun;
        lock (_gate) begun = _opening is { IsCompleted: false };
        // One that was under way already may have asked before the server was there.
        if ((Opening().GetAwaiter().GetResult() ?? (begun ? Opening().GetAwaiter().GetResult() : null)) is not { } session) throw new EnbServerRefusedException(_why);
        return session;
    }

    // Before the line to the global server: the proxy part, which is asked next.
    private void Before(EnbGlobalServerLink link)
    {
        _whyNotConnected = "";
        try { Found().Ends(link); }
        catch (EnbServerRefusedException why)
        {
            _whyNotConnected = why.Message;
            throw;
        }
    }

    private volatile string _whyNotConnected = "";
    /// <summary>IEnbLoginWorld.WhyNotConnected: what the server has said when the last <see cref="ConnectToGlobal"/> failed, else nothing.</summary>
    public string WhyNotConnected => _whyNotConnected;

    /// <summary>For tests: <see cref="EnbGlobalServerLink.Time"/> and <see cref="EnbGlobalServerLink.Rest"/>.</summary>
    internal int GlobalTime { get; set; } = 20000;
    internal int GlobalRest { get; set; } = 3000;
    private long _restsUntil;

    /// <summary>The place and heading of the player's ship (three rows of four numbers) and the speed the cockpit shows; false: there is no ship. Called from a thread of the network.</summary>
    public delegate bool ShipPlace(float* matrix, uint* speed);

    // Starting is the proxy's own message box (0040EB60). The others are Next's: the proxy's (00406E53, 0040BE70) do not say what the player can do.
    private const string NoServer = "The server is not responding. It may be offline or busy. Please try again shortly.", Unreachable = "Unable to reach the server. Please check your connection and try again shortly.";
    private const string Starting = "Server is still starting up - should be online within 5 minutes";

    private readonly object _gate = new();
    private Task<EnbNetworkSession?>? _opening, _next;
    private Task? _leaving;
    private bool _disposed;

    /// <summary>What went wrong, with its exception, from any thread. No name, password or ticket is in it.</summary>
    public Action<Exception>? Failed { get; init; }
    /// <summary>The data of the installation the proxy part answers the client from (0x2025, 0x2011); set before <see cref="Begin"/>.</summary>
    /// <summary>Another one counts from the next <see cref="GoTo"/> or <see cref="Again"/> on.</summary>
    public Net7CDataCatalog? Data { get; set; }
    public ReadOnlyMemory<byte> GalaxyMap { get; set; }
    public ShipPlace? Ship { get; init; }
    /// <summary>Not in the original client: a recording hears each datagram of the sector (<see cref="EnbWireReader"/>), on a thread of the network. Null: nobody does.</summary>
    public EnbWireReader? Wire { get; set; }
    /// <summary>For tests: the clock of <see cref="Connection"/>.</summary>
    internal Func<long>? Clock { get; init; }

    /// <summary>At the start of the client: looks for the server on a thread of its own, so that the login finds it there.</summary>
    public void Begin() => Opening();

    private Task<EnbNetworkSession?> Opening()
    {
        lock (_gate)
        {
            EnbNetworkSession? old = null;
            if (_opening is { IsCompleted: true } ended && ended.Result is var before && before is not { Over: false })
            {
                old = before;
                _opening = null;
            }
            return _opening ??= _disposed ? Task.FromResult<EnbNetworkSession?>(null) : Task.Factory.StartNew(() =>
            {
                // The one before has ended with its threads, sockets and mailbox when the next one begins.
                try { old?.Dispose(); }
                catch (Exception ex) { Tell(ex); }
                return Open();
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
    }

    // 0040D2A0, before the proxy starts the client: 0x1000 to the control port, five times a second apart.
    private EnbNetworkSession? Open()
    {
        EnbNetworkSession? session = null;
        try
        {
            IPAddress server = Net7AddressResolver.ResolveIpv4Async(_options.Host, CancellationToken.None).GetAwaiter().GetResult();
            EnbProxyClientPlace? place = Ship is { } ship ? (matrix, speed) => ship(matrix, speed) : null;
            session = new EnbNetworkSession(_options, server, Tell, Data, GalaxyMap.Span, place, Clock) { Wire = (outwards, datagram) => Wire?.Invoke(outwards, datagram) };
            if (session.Proxy.FindServer(session.Proxy.Control)) return session;
            _why = Told(session) ?? NoServer;
        }
        catch (Exception ex)
        {
            Tell(ex);
            _why = ex is System.Net.Sockets.SocketException ? Unreachable : NoServer;
        }
        try { session?.Dispose(); }
        catch (Exception ex) { Tell(ex); } // this task never fails: its result is asked for by the client's thread
        return null;
    }

    private volatile string _why = "";

    private void Tell(Exception ex)
    {
        try { Failed?.Invoke(ex); }
        catch (Exception) { } // the log must never become the next fault
    }

    private static string? Told(EnbNetworkSession session) => session.Proxy.Notice switch
    {
        EnbProxyNotice.ServerStarting => Starting,
        EnbProxyNotice.WrongVersion => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"The server requires a different client version ({session.Proxy.NoticeValue / 100f:F2}). Please check for an EnbNext update."),
        _ => null,
    };

    /// <summary>For tests.</summary>
    internal EnbNetworkSession? Session => Now;
    internal EnbNetworkSession? Next { get { lock (_gate) return _next is { IsCompleted: true } next ? next.Result : null; } }
    internal EnbSecureTicketFetch SecureTickets => _tickets;

    /// <summary>The session there is, without waiting for one.</summary>
    private EnbNetworkSession? Now
    {
        get
        {
            lock (_gate) return _opening is { IsCompleted: true } open && open.Result is { Over: false } session ? session : null;
        }
    }

    /// <summary>The proxy part has ended: the server is gone, or has ended the session. The client's connections are closed; the next ticket begins anew.</summary>
    public bool IsOver => Now is null;

    /// <summary>IEnbGameTaskWorld.Connections (0082E1D0): the connections that are still there. One the client has let go of counts until all it wrote has been taken.</summary>
    public int Connections
    {
        get
        {
            lock (_gate)
            {
                int count = Now?.Lines ?? 0;
                foreach (var link in _globals) if (!link.Over) count++;
                return count;
            }
        }
    }

    /// <summary>What the server had to say to the proxy itself and the proxy shows in a box of its own; null: nothing.</summary>
    public string? Notice => _opening is { IsCompleted: true, Result: { } session } ? Told(session) : null;

    /// <summary>IEnbLoginWorld.CreateConnection("GlobalServer_Client"), with ConnectsMeanwhile: retail's own connection to the server, enciphered as there; everything about the characters goes over it. The proxy part, which is asked
    /// next, is looked for first; without it, or without the server, the connection fails and the login task shows that. Null behind the end.</summary>
    public EnbConnection* ConnectToGlobal()
    {
        EnbClientLine* line;
        lock (_gate)
        {
            if (_disposed) return null;
            foreach (var one in _globals) _restsUntil = Math.Max(_restsUntil, one.RestsUntil);
            _globals.RemoveAll(static link => link.Over);
            EnbGlobalServerLink link = null!;
            link = new EnbGlobalServerLink(_options.Host, _options.GlobalTcpPort, () => Before(link), Tell) { Time = GlobalTime, Rest = GlobalRest, Rests = (int)Math.Clamp(_restsUntil - Environment.TickCount64, 0, GlobalRest) };
            _globals.Add(link);
            line = link.Begin();
        }
        return EnbTcpConnection.Create(line);
    }

    /// <summary>IEnbGameTaskWorld.ConnectToMaster: whatever the address, it is the proxy part.</summary>
    public EnbConnection* ConnectToMaster() => Connect(master: true);

    /// <summary>IEnbGameTaskWorld.ConnectTo: the way into a sector, with the address the proxy part gave (0x36).</summary>
    public EnbConnection* ConnectToSector() => Connect(master: false);

    private EnbConnection* Connect(bool master)
    {
        if (Now is not { } session) return null;
        var line = session.Connect(master);
        return line == null ? null : EnbTcpConnection.Create(line);
    }

    // ---- Next's own: how the connection is, and another one for the same player

    /// <summary>Null: there is none.</summary>
    public Net7ConnectionSample? Connection => Now?.Meter.Sample();

    /// <summary>True once for each wait that is late: whoever asks sends one request of the time (0x44), and its answer tells whether the server says anything at all.</summary>
    public bool ShouldAskTime() => Now is { } session && session.Meter.ShouldProbe();

    /// <summary>How many frames the client was given of the server it has now; -1: it has none.</summary>
    public long Frames => Now?.Meter.Frames ?? -1;

    /// <summary>The server says nothing more to a client that waits for its sector: it hears that the player has gone, and the connection ends on another thread. The next login looks for the server anew.</summary>
    public void GiveUp()
    {
        lock (_gate)
        {
            if (_opening is not { IsCompleted: true, Result: { } session }) return;
            _opening = null;
            _leaving = Task.Run(() =>
            {
                try
                {
                    session.Proxy.TellClientEnded(onTheWay: true);
                    session.Dispose();
                }
                catch (Exception ex) { Tell(ex); }
            });
        }
    }

    public enum Renewal
    {
        None,
        /// <summary>The server is looked for.</summary>
        Looks,
        /// <summary>It is there, and <see cref="Change"/> goes over to it.</summary>
        Found,
        /// <summary>It is not; <see cref="WhyNot"/>.</summary>
        NotFound,
    }

    /// <summary>What came of <see cref="Renew"/>.</summary>
    public Renewal Renewed
    {
        get
        {
            lock (_gate) return _next is not { } next ? Renewal.None : !next.IsCompleted ? Renewal.Looks : next.Result is { Over: false } ? Renewal.Found : Renewal.NotFound;
        }
    }

    /// <summary>Why the server was not found, in the words of the login.</summary>
    public string WhyNot => _why;

    /// <summary>Looks for the server anew, on a thread of its own. What the client has goes on meanwhile.</summary>
    public void Renew()
    {
        lock (_gate)
            if (!_disposed && _next is null) _next = Task.Factory.StartNew(Open, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    /// <summary>The new one is the client's from now on. The one before ends on another thread, and a ticket waits for that; its connections are closed then, so the client lets go of them at once.</summary>
    public void Change()
    {
        lock (_gate)
        {
            if (_next is not { IsCompleted: true, Result: not null }) return;
            _leaving = End(_opening);
            _opening = _next;
            _next = null;
        }
    }

    /// <summary>It is not wanted any more.</summary>
    public void ForgetRenewed()
    {
        lock (_gate)
        {
            End(_next);
            _next = null;
        }
    }

    // Also one that is still being looked for. The task never fails (Open).
    private Task? End(Task<EnbNetworkSession?>? session) => session?.ContinueWith(one =>
    {
        try { one.Result?.Dispose(); }
        catch (Exception ex) { Tell(ex); }
    }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

    /// <summary>The end of the client, behind its last write: what was sent goes out, and no thread of the network is left.</summary>
    public void Dispose()
    {
        Task<EnbNetworkSession?>? open;
        Task? leaving;
        Task left;
        ForgetRenewed();
        lock (_gate)
        {
            _disposed = true;
            leaving = _leaving;
            left = _left;
            open = _opening;
            _opening = null;
        }
        if (open is { IsCompleted: true, Result: { } session }) session.Dispose();
        _tickets.Dispose();
        leaving?.Wait();
        left.Wait();
        // One that still waits for the proxy part ends with that.
        foreach (var link in _globals) link.Dispose(open is null or { IsCompleted: true });
        if (open is null) return;
        // One that still looks for the server ends by itself within its five seconds; nobody waits for that.
        if (!open.IsCompleted) open.ContinueWith(static t => t.Result?.Dispose(), TaskScheduler.Default);
    }
}
