using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using EnbNext.Net7.Gameplay;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Transport;

/// <summary>A datagram that has come from the sector's server or goes there; it is not kept.</summary>
public delegate void EnbWireReader(bool outwards, ReadOnlySpan<byte> datagram);

/// <summary>One life of the proxy part with what net7proxy.exe has around it: the two UDP sockets (0040C710, 0040C8C0) with a thread each that receives (0040D280, 0040BDF0), the connections of the client, which are lines in this process, with a
/// thread each that reads what the client writes, and one thread that sends all there is to send and looks after what has ended. An exception on one of them is told and the thread goes on;
/// so many of one thread in a row end the session, never the process.</summary>
internal sealed unsafe class EnbNetworkSession : IDisposable
{
    /// <summary>The ports of the server as the proxy part names them.</summary>
    private const ushort Control = 0xEDE, Handoff = 0xEE0;
    /// <summary>What the client is told of the proxy's sector connection (0x36). Nothing listens there: whatever sector the client connects to is a line of this session.</summary>
    internal const uint LocalAddress = 0x7F000001;
    internal const ushort LocalSectorPort = 0xEDC;
    private const int FaultLimit = 20, FrameRoom = 0x10000;

    private sealed class Line(EnbClientLine* end, EnbProxyLink? link)
    {
        public readonly EnbClientLine* End = end;
        /// <summary>Null: the sector's.</summary>
        public readonly EnbProxyLink? Link = link;
        public readonly AutoResetEvent Written = new(false);
    }

    public readonly EnbProxy Proxy;
    /// <summary>Not in the original client: how the connection is, and what the client waits for.</summary>
    public readonly Net7ConnectionMeter Meter;
    private readonly Net7ServerOptions _options;
    private readonly Action<Exception> _fault;
    private readonly Socket _controlSocket, _sectorSocket;
    private readonly SocketAddress _to;
    private readonly EnbHostOutbox _outbox = new();
    private readonly ManualResetEvent _stop = new(false);
    // What is open, and that a line's end is there as long as it is in the list. Never held in a call of the proxy part.
    private readonly object _gate = new();
    private readonly List<Line> _lines = [];
    private readonly List<Thread> _threads = [];
    private readonly List<EnbGlobalServerLink> _globals = [];
    private readonly Thread _sender;
    private Line? _sector;
    private volatile bool _over;

    /// <summary>The proxy part has ended, or this has: the client's lines are closed, and the next login needs a new one.</summary>
    public bool Over => _over;

    /// <summary>The client's lines whose end is here.</summary>
    public int Lines { get { lock (_gate) return _lines.Count; } }
    /// <summary>Next's own, for a recording: each datagram of the sector, as it came or goes, on the thread that has it.</summary>
    internal EnbWireReader? Wire { get; init; }
    /// <summary>For tests: before each look at what has ended.</summary>
    internal Action? Looking { get; set; }
    /// <summary>For tests: the threads that run.</summary>
    internal int Threads { get { lock (_gate) return _threads.Count(static t => t.IsAlive); } }

    public EnbNetworkSession(Net7ServerOptions options, IPAddress server, Action<Exception> told, Net7CDataCatalog? data, ReadOnlySpan<byte> galaxyMap, EnbProxyClientPlace? place, Func<long>? clock = null)
    {
        Meter = new Net7ConnectionMeter(clock);
        _options = options;
        Action<Exception> fault;
        // None of its threads ends the process, also when what hears of a fault fails itself.
        _fault = fault = ex => { try { told(ex); } catch (Exception) { } };
        _to = new IPEndPoint(server, 0).Serialize();
        _controlSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            _sectorSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            _controlSocket.Bind(new IPEndPoint(IPAddress.Any, 0));
            _controlSocket.Connect(server, options.MasterControlUdpPort);
            _sectorSocket.Bind(new IPEndPoint(IPAddress.Any, 0));
        }
        catch
        {
            _controlSocket.Dispose();
            _sectorSocket?.Dispose();
            throw;
        }
        Proxy = new EnbProxy(options, Send)
        {
            Fault = fault, LinkSend = SendLink, LocalAddress = LocalAddress, LocalSectorPort = LocalSectorPort, CData = data, ClientPlace = place, Meter = Meter,
        };
        if (!galaxyMap.IsEmpty) Proxy.SetGalaxyMap(galaxyMap);
        Proxy.Control.ServerAddress = Proxy.Sector.ServerAddress = MemoryMarshal.Read<uint>(server.GetAddressBytes());
        _sender = Begin("network out", SendAll);
        Begin("network control", () => Receive(_controlSocket, Proxy.Control));
        Begin("network sector", () => Receive(_sectorSocket, Proxy.Sector));
        Proxy.Start();
    }

    private Thread Begin(string name, Action work)
    {
        var thread = new Thread(() =>
        {
            try { work(); }
            catch (Exception ex)
            {
                _fault(ex);
                _over = true;
                _outbox.Wake();
            }
        }) { IsBackground = true, Name = name };
        lock (_gate)
        {
            _threads.RemoveAll(static t => !t.IsAlive);
            _threads.Add(thread);
            thread.Start();
        }
        return thread;
    }

    // ---- UDP

    // Under the proxy part's lock.
    private void Send(EnbProxyClient from, ushort port, byte* datagram, int length)
        => _outbox.Put(from == Proxy.Control ? _controlSocket : _sectorSocket, port, new ReadOnlySpan<byte>(datagram, length));

    private int PortOf(ushort port) => port switch
    {
        Control => _options.MasterControlUdpPort,
        Handoff => _options.MasterHandoffUdpPort,
        _ => port,
    };

    /// <summary>0040D280 with 0040BDF0: a receive that fails is followed by a rest of 200 ms and the next one.</summary>
    private void Receive(Socket socket, EnbProxyClient client)
    {
        byte* buffer = (byte*)NativeMemory.Alloc(FrameRoom);
        try
        {
            var from = new SocketAddress(AddressFamily.InterNetwork);
            int faults = 0;
            while (!_over && !client.Closed)
            {
                int length;
                try { length = socket.ReceiveFrom(new Span<byte>(buffer, FrameRoom), SocketFlags.None, from); }
                catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
                {
                    if (_over || ex is ObjectDisposedException) break;
                    _stop.WaitOne(200);
                    continue;
                }
                Meter.Received(length);
                if (client == Proxy.Sector) Wire?.Invoke(false, new ReadOnlySpan<byte>(buffer, length));
                try
                {
                    // sockaddr_in: the address at 4, everywhere.
                    Proxy.Receive(client, buffer, length, MemoryMarshal.Read<uint>(from.Buffer.Span[4..]));
                    faults = 0;
                }
                catch (Exception ex)
                {
                    _fault(ex);
                    if (++faults < FaultLimit) continue;
                    _over = true;
                    _outbox.Wake();
                }
            }
        }
        finally { NativeMemory.Free(buffer); }
    }

    // ---- the client's lines

    /// <summary>The client connects: its end of a new line, or null when the session is over. The proxy accepts each connection in the same way (0040BB6C).</summary>
    public EnbClientLine* Connect(bool master)
    {
        if (_over) return null;
        var end = EnbClientLine.Create(LocalAddress);
        var line = new Line(end, master ? new EnbProxyLink() : null);
        EnbLineWakes.Add(end, line.Written);
        if (!master && !Proxy.TakeLine(end)) end->Close();
        // Behind it: a sector's line that the proxy part does not have is let go of.
        lock (_gate)
        {
            _lines.Add(line);
            if (!master) _sector = line;
        }
        Begin("network line", () => Read(line));
        return end;
    }

    // What the client writes, frame by frame, until either end is closed. A frame of the login is carried out here and rests here until the server has answered, as in the proxy, whose connections have a thread each.
    private void Read(Line line)
    {
        byte* buffer = (byte*)NativeMemory.Alloc(FrameRoom);
        try
        {
            int have = 0, faults = 0;
            while (true)
            {
                bool open = line.End->IsOpen && !_over;
                int got;
                while ((got = line.End->TakeWritten(buffer + have, FrameRoom - have)) > 0)
                {
                    have += got;
                    int at = 0;
                    while (have - at >= 4)
                    {
                        int size = *(short*)(buffer + at);
                        if (size < 4) return;               // there is no next frame in such a stream
                        if (have - at < size) break;
                        try
                        {
                            Take(line, *(ushort*)(buffer + at + 2), buffer + at + 4, size - 4);
                            faults = 0;
                        }
                        catch (Exception ex)
                        {
                            _fault(ex);
                            if (++faults >= FaultLimit) return;
                        }
                        at += size;
                    }
                    EnbSecretBytes.Copy(buffer + at, buffer, have - at);
                    NativeMemory.Clear(buffer + have - at, (nuint)at);
                    have -= at;
                }
                if (!open) return;
                line.Written.WaitOne();
            }
        }
        finally
        {
            NativeMemory.Clear(buffer, FrameRoom);
            NativeMemory.Free(buffer);
            if (line.Link is { } link) Proxy.LetGo(link);
            else Proxy.LetGo(line.End);
            lock (_gate)
            {
                _lines.Remove(line);
                if (_sector == line) _sector = null;
                EnbLineWakes.Remove(line.End);
                EnbClientLine.Release(line.End);
            }
        }
    }

    private void Take(Line line, ushort opcode, byte* body, int count)
    {
        if (line.Link is not { } link)
        {
            Meter.Asked(opcode, new ReadOnlySpan<byte>(body, count));          // first: the answer can be here before this thread goes on
            Proxy.FromClient(opcode, body, count);
        }
        else Proxy.FromMasterClient(link, opcode, body, count);
    }

    // Under the proxy part's lock.
    private void SendLink(EnbProxyLink to, ushort opcode, byte* body, int count) => _outbox.Put(to, opcode, new ReadOnlySpan<byte>(body, count));

    /// <summary>The client's own line to the global server ends with this session, as its other connections do: without the proxy part it leads nowhere, and the login makes the next one with the next session.</summary>
    public void Ends(EnbGlobalServerLink link)
    {
        lock (_gate)
        {
            _globals.RemoveAll(static one => one.Over);
            if (!_over)
            {
                _globals.Add(link);
                return;
            }
        }
        link.Dispose(false);
    }

    // ---- the thread that sends

    private void SendAll()
    {
        EnbHostOutbox.Sender deliver = Deliver;
        try
        {
            while (!_over)
            {
                _outbox.Wait(100);
                _outbox.Send(deliver, _fault);
                LookAfter();
            }
            _outbox.Send(deliver, _fault);
            LookAfter();
        }
        catch (Exception ex)
        {
            _fault(ex);
            // Nobody looks after the lines any more: they end here, else their threads wait for good, and Dispose for them.
            _over = true;
            lock (_gate)
                foreach (var line in _lines)
                {
                    line.End->Close();
                    if (line.Link is { } link) link.Gone = true;
                }
        }
        finally
        {
            _outbox.Dispose();
            lock (_gate)
                foreach (var link in _globals) link.Dispose(false);
        }
    }

    private void Deliver(object to, ushort number, ReadOnlySpan<byte> bytes)
    {
        if (to is Socket socket)
        {
            Meter.Sent(MemoryMarshal.Read<ushort>(bytes[2..]), bytes[12..], bytes.Length);
            if (socket != _controlSocket) Wire?.Invoke(true, bytes);
            // As in the proxy, nobody hears of a datagram that could not go: what matters is asked for again.
            try
            {
                if (socket == _controlSocket) socket.Send(bytes);
                else
                {
                    int port = PortOf(number);
                    _to.Buffer.Span[2] = (byte)(port >> 8);
                    _to.Buffer.Span[3] = (byte)port;
                    socket.SendTo(bytes, SocketFlags.None, _to);
                }
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { }
            return;
        }
        var link = (EnbProxyLink)to;
        Span<byte> header = stackalloc byte[4];
        MemoryMarshal.Write(header, (ushort)(bytes.Length + 4));
        MemoryMarshal.Write(header[2..], number);
        lock (_gate)
            foreach (var line in _lines)
                if (line.Link == link)
                    fixed (byte* head = header, body = bytes)
                    {
                        line.End->Append(head, 4);
                        if (bytes.Length != 0) line.End->Append(body, bytes.Length);
                    }
    }

    /// <summary>What has ended is let go of: the connection the proxy part is done with (behind a 0xBA, a login given up), all of it when the proxy part itself ends (0044E611).</summary>
    private void LookAfter()
    {
        Looking?.Invoke();
        if (Proxy.Quit) _over = true;
        lock (_gate)
        {
            foreach (var line in _lines)
            {
                bool over = _over || (line == _sector && Proxy.Line == null);
                if (over) line.End->Close();            // its thread wakes, takes what is still there and lets go of the end
                // A request of the login rests on the line's own thread; so its end is seen here.
                if (line.Link is { Gone: false } link && !line.End->IsOpen) link.Gone = true;
            }
        }
    }

    /// <summary>The end, from any thread but one of its own: what the proxy part has sent goes out, then everything is closed and every thread has ended. A server that has the client in a sector hears that he goes (0x1008). A second time it does nothing.</summary>
    public void Dispose()
    {
        Proxy.TellClientEnded();
        Proxy.Dispose();
        _over = true;
        _stop.Set();
        _outbox.Wake();
        Thread[] threads;
        lock (_gate) threads = [.. _threads];
        _sender.Join();                     // the last datagrams are out
        _controlSocket.Dispose();
        _sectorSocket.Dispose();
        foreach (var thread in threads)
            if (thread != Thread.CurrentThread) thread.Join();
    }
}
