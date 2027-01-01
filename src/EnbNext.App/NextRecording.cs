using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;
using SDL;

namespace EnbNext.App;

/// <summary>What a recording asks of the client round it.</summary>
internal interface IEnbRecordedHost
{
    EnbHostWindow Window { get; }
    EnbHostNetwork Network { get; }
    EnbTurnMarks Marks { get; }
    EnbClientWorld World { get; }
    /// <summary>The window has the player's attention.</summary>
    bool Front { get; }
    /// <summary>A page of the browser is there, and may have the keys.</summary>
    bool HasPage { get; }
}

/// <summary>A session of the player written down, to be played again and measured (--record): from the moment the login is over, each datagram of the sector both ways, the keys and the mouse, and for each picture what its time was spent on, how much there was, and where the ship and the camera were. One
/// file for each session, in a folder of the player's own on this PC. It has the names and the chat of others, so it stays there. <para>No password and no ticket: it begins behind the login, only the sector's own datagrams are taken, and what a ticket or the password of a chat channel stands in is
/// blanked before it is kept (<see cref="Clean"/>). What the player types is not in it either: of the keys that go into a text only that one was pressed, and while there is a page of the browser, or into a box that shows stars, not even that (<see cref="Heard"/>).</para> <para>It must not cost what it measures: everything goes into blocks that are there from the start, and one
/// thread writes those. When the disk does not follow, pieces are left out and counted.</para> <para>On Windows also what the PC did beside it: for each picture the cycles of the game's thread and the processor it was on, and once a second <see cref="NextRecordingLoad"/>, with the names of the five
/// busiest other programs.</para> <para>The file: "ENBREC1\n", the ticks of a second (8 bytes), the time of the PC (ticks of UTC, 8), then pieces: kind (1), length (4), when (ticks, 8), what.</para></summary>
internal sealed unsafe class NextRecording(string folder, Action<string> log) : IEnbHostFeature, IDisposable
{
    internal const string Option = "--record";
    internal enum Kind : byte { In = 1, Out, Picture, Event, Text, Kinds, Turn, Second, Frame }
    internal const int HeadSize = 13;
    private const int BlockSize = 1 << 20, FirstBlocks = 8, MostBlocks = 64, Header = 12;

    /// <summary>Takes it from the arguments. The other clients of a group are not told of it.</summary>
    internal static bool Take(ref string[] args)
    {
        string[] rest = [.. args.Where(static a => !a.Equals(Option, StringComparison.OrdinalIgnoreCase))];
        bool found = rest.Length != args.Length;
        args = rest;
        return found;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    internal struct Of
    {
        /// <summary>The beginning, then the ends of: the messages, the host's part, the waiting of the kernel, the task's turn, its picture; and of all of it with the rest behind it. Ticks.</summary>
        public fixed long Moments[7];
        /// <summary><see cref="EnbTurnParts.Part"/>, ticks.</summary>
        public fixed long Parts[EnbTurnParts.Count];
        /// <summary>The pauses of the collector since the program began (100 ns), and what was allocated: by this thread, by all.</summary>
        public long Paused, AllocatedHere, Allocated;
        public int Young, Middle, Old, Objects, Effects, Draws, Calls, Polygons, Vertices, Width, Height;
        /// <summary>1 in front, 2 loads, 4 in a station; from 16 on what the player changes himself (<see cref="EnbOwnChange"/>), which is no slowness of the game.</summary>
        public int Flags;
        public fixed float Ship[12];
        public fixed float Camera[12];
        public fixed float Bounds[4];
        public uint Speed, LeftOut;
    }

    private sealed class Block
    {
        public readonly byte[] Bytes = GC.AllocateUninitializedArray<byte>(BlockSize);
        public int Length;
    }

    /// <summary>One file: what is still to be written into it, and whether that is all. Each has its own, for on a slow disk the last one can still be written when the next one begins.</summary>
    private sealed class Session
    {
        public readonly Queue<Block> Full = [];
        public bool Over;
        public uint Main;
    }

    private Session? _session;
    /// <summary>The disk; the tests have a slow one.</summary>
    internal Func<string, Stream> Make { get; init; } = static path => new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 0);

    /// <summary>For <see cref="NextBlackBox"/>: what the client makes of the server's messages without names and chat (<see cref="EnbFrameTexts"/>), and of the datagrams their heads alone, without the number of the character. Of what the client sends the numbers alone.</summary>
    internal bool WithoutNames { get; init; }

    /// <summary>For the box: the player's option. Null: always.</summary>
    internal Func<bool>? Wanted { get; init; }
    /// <summary>For the box: what goes when he turns it off.</summary>
    internal Action? Ended { get; init; }
    /// <summary>It was turned on in the middle of a session: what the server said before is not there.</summary>
    internal bool InTheMiddle { get; private set; }

    /// <summary>A picture in which Next's own windows took longer than this is told with the one that took the most of it.</summary>
    internal TimeSpan Slow { get; init; } = TimeSpan.FromMilliseconds(8);

    /// <summary>The client whose sessions these are.</summary>
    internal IEnbRecordedHost? Host { get; set; }
    /// <summary>The file of this session, or of the last one.</summary>
    internal string? Path { get; private set; }

    private readonly object _gate = new();
    private readonly Stack<Block> _free = [];
    private readonly AutoResetEvent _wake = new(false);
    private Block? _now;
    private Thread? _writer;
    private bool _on;
    private volatile bool _front;
    private int _blocks;
    private uint _leftOut;
    private EnbSClient? _client, _there; // the one that is recorded; the one that plays
    private long _pictures, _spent, _pressed; // _pressed: the turn of the last key or button
    private readonly bool[] _down = new bool[512]; // the keys that were told when they went down
    private readonly bool[] _untold = new bool[512]; // those that went down where a password can be typed

    private bool IsSilent => Host is { HasPage: true } || EnbInputGadget.ActiveUI is EnbTextGadget { AsStars5C: true };
    private object? _windows;
    private readonly Dictionary<Type, int> _kinds = [];
    private readonly int[] _counts = new int[512];

    // ---- a session

    void IEnbHostFeature.Session(EnbSClient client)
    {
        _there = client;
        Begin(client, false);
    }

    private void Begin(EnbSClient client, bool middle)
    {
        Stop();
        InTheMiddle = middle;
        if (Wanted?.Invoke() == false) return;
        try { Start(client); }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException) { log("RECORDING: it cannot be written: " + fault.Message); }
    }

    void IEnbHostFeature.Behind(EnbKernel kernel)
    {
        if (Wanted is not { } wanted || _there is not { } client || wanted() == _writer is not null) return;
        if (_writer is null) Begin(client, true);
        else
        {
            Stop();
            Ended?.Invoke();
            lock (_gate)
            {
                _free.Clear();
                _blocks = 0;
            }
        }
    }

    void IEnbHostFeature.Leaves(EnbSClient client)
    {
        _there = null;
        Stop();
    }

    void IEnbHostFeature.End(TimeSpan limit) => Stop();
    public void Dispose() => Stop();

    private void Start(EnbSClient client)
    {
        if (folder.Length != 0) Directory.CreateDirectory(folder);
        string path = System.IO.Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".enbrec");
        var file = Make(path);
        Span<byte> head = stackalloc byte[24];
        "ENBREC1\n"u8.CopyTo(head);
        BinaryPrimitives.WriteInt64LittleEndian(head[8..], Stopwatch.Frequency);
        BinaryPrimitives.WriteInt64LittleEndian(head[16..], DateTime.UtcNow.Ticks);
        file.Write(head);
        Path = path;
        (_client, _pictures, _spent, _windows, _leftOut, _pressed) = (client, 0, 0, null, 0, -1);
        _kinds.Clear();
        Array.Clear(_down);
        Array.Clear(_untold);
        var session = new Session { Main = OperatingSystem.IsWindows() ? NextRecordingLoad.GetCurrentThreadId() : 0 };
        lock (_gate)
        {
            while (_blocks < (WithoutNames ? 2 : FirstBlocks))
            {
                _free.Push(new Block());
                _blocks++;
            }

            _session = session;
            _on = Next();
        }

        _writer = new Thread(() => Write(file, session)) { IsBackground = true, Name = "recording", Priority = ThreadPriority.BelowNormal };
        _writer.Start();
        if (Host is { } host)
        {
            var kept = host.Window.Preferences;
            Say(FormattableString.Invariant($"settings limit {kept.ForegroundFpsLimit} modern {kept.QualityOfLife?.ModernUi == true} better {kept.EnhancedGraphics?.ToString() ?? "none"} full {kept.FullScreen} processors {Environment.ProcessorCount} runtime {Environment.Version}"));
            host.Network.Wire = WithoutNames ? Head : Datagram;
        }

        if (WithoutNames)
        {
            EnbFrameTexts.Tell(frame => Put(Kind.Frame, frame));
            if (InTheMiddle) LearnAll(client);
        }

        EnbTurnParts.Switch(true);
        log("RECORDING: begins, " + System.IO.Path.GetFileName(path));
    }

    /// <summary>Who is there already when the box is turned on in the middle: what brought them came before. Their objects, and the numbers in the trees of the objects and of the player.</summary>
    internal static void LearnAll(EnbClientBase client)
    {
        EnbFrameTexts.Learn(client.PlayerObjectId);
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } one) continue;
            EnbFrameTexts.Learn(one.ObjectId);
            Tree(one.AuxDataTree);
        }

        Tree(client.LocalPlayer.Player);
        Tree(client.LocalPlayer.PlayerVar);

        static void Tree(EnbAuxDataObject* tree)
        {
            if (tree == null) return;
            var lookup = EnbAuxDataLookup.Of(tree);
            for (int i = 0; i < lookup->PropertyCount; i++)
            {
                var property = lookup->Resolve(i);
                if (EnbAuxDataValue<int>.From(property) is var number && number != null) EnbFrameTexts.LearnIn(property, (uint)number->Value);
                else if (EnbAuxDataValue<uint>.From(property) is var other && other != null) EnbFrameTexts.LearnIn(property, other->Value);
            }
        }
    }

    private void Stop()
    {
        if (_writer is not { } writer) return;
        if (Host is { } host) host.Network.Wire = null;
        if (WithoutNames) EnbFrameTexts.Tell(null);
        EnbTurnParts.Switch(false);
        lock (_gate)
        {
            _on = false;
            if (_session is { } session)
            {
                if (_now is not null) session.Full.Enqueue(_now);
                session.Over = true;
            }

            (_now, _session) = (null, null);
        }

        _wake.Set();
        // It ends by itself also when the client does not wait for it; the last quarter of a second is all there is left.
        if (!writer.Join(1000)) log("RECORDING: the disk is slow, the end of it may be missing");
        (_writer, _client) = (null, null);
        log(FormattableString.Invariant($"RECORDING: ends, {_pictures} pictures, {_leftOut} pieces left out, {(_pictures == 0 ? 0 : _spent * 1e6 / Stopwatch.Frequency / _pictures):0.0} microseconds of its own for each"));
    }

    // ---- what goes in

    // of: the session that the thread which writes speaks for; its file can be the last one's.
    private void Put(Kind kind, ReadOnlySpan<byte> what, Session? of = null)
    {
        long when = Stopwatch.GetTimestamp();
        lock (_gate)
        {
            if (!_on || of is not null && of != _session) return;
            int size = HeadSize + what.Length;
            if (_now is null || _now.Length + size > BlockSize)
            {
                if (size > BlockSize || !Next())
                {
                    _leftOut++;
                    return;
                }
            }

            var to = _now!.Bytes.AsSpan(_now.Length, size);
            what.CopyTo(to[HeadSize..]);
            int length = kind is Kind.In or Kind.Out ? Clean(kind == Kind.Out, to[HeadSize..]) : what.Length;
            to[0] = (byte)kind;
            BinaryPrimitives.WriteInt32LittleEndian(to[1..], length);
            BinaryPrimitives.WriteInt64LittleEndian(to[5..], when);
            _now.Length += HeadSize + length;
        }
    }

    // Under the lock. False: the disk is too far behind.
    private bool Next()
    {
        if (_now is not null)
        {
            _session!.Full.Enqueue(_now);
            _now = null;
            _wake.Set();
        }

        if (_free.TryPop(out var free)) _now = free;
        else if (_blocks < (WithoutNames ? 8 : MostBlocks)) // the last minutes have a fixed maximum
        {
            _now = new Block();
            _blocks++;
        }

        return _now is not null;
    }

    private void Say(string text) => Put(Kind.Text, Encoding.UTF8.GetBytes(text));

    private void Datagram(bool outwards, ReadOnlySpan<byte> datagram) => Put(outwards ? Kind.Out : Kind.In, datagram);

    // What the client sends that is numbers and nothing else, by the function that writes each: how it flies, what it aims at, shoots, does and asks for.
    private static bool IsNumbers(int opcode) => opcode is 0x06 or 0x12 or 0x13 or 0x14 or 0x17 or 0x18 or 0x1A or 0x2C or 0x2E or 0x44 or 0x4E or 0x51 or 0x5A or 0x5D or 0x9D or 0x9F or 0xA1 or 0xB9;

    /// <summary>The head of a datagram (size, opcode, a number of whose it is, which is 0 here, its place in the order); behind it only what is numbers alone.</summary>
    internal static int HeadOf(bool outwards, ReadOnlySpan<byte> datagram, Span<byte> to)
    {
        int length = Math.Min(datagram.Length, Header);
        if (outwards && datagram.Length > Header && IsNumbers(BinaryPrimitives.ReadUInt16LittleEndian(datagram[2..]))) length = Math.Min(datagram.Length, to.Length);
        datagram[..length].CopyTo(to);
        if (length >= 8) to[4..8].Clear();
        if (length > Header) EnbFrameTexts.Sent(BinaryPrimitives.ReadUInt16LittleEndian(to[2..]), to[Header..length]);
        return length;
    }

    private void Head(bool outwards, ReadOnlySpan<byte> datagram)
    {
        if (datagram.Length >= 8) EnbFrameTexts.Learn(BinaryPrimitives.ReadUInt32LittleEndian(datagram[4..]));
        Span<byte> head = stackalloc byte[64];
        int length = HeadOf(outwards, datagram, head);
        Put(outwards ? Kind.Out : Kind.In, head[..length]);
    }

    // What a password or a ticket can stand in: the joins (0x02, 0x35) and the frames of the login.
    private static bool IsSecret(int opcode) => opcode is 0x02 or 0x35 or 0x6D or 0x6E or 0x6F or 0x70 or 0x71 or 0x72;

    // What the player asks of the chat channels (EnbSClient.Ask): its text is the password when he enters one or gives it one.
    private const int Channels = 0xA3;

    /// <summary>How much of a datagram is kept, and nothing of a ticket in it. Of those of the proxy part itself that no playing needs, and of what can have a secret, the header alone; in the handoff to another sector (0x3A) the ticket is blanked. (A part, 0x201A, is kept as it is: it goes on a record of more than 512 bytes and of nothing else, EnbProxy.StepLocked, and a handoff has 95 to 147.)</summary>
    internal static int Clean(bool outwards, Span<byte> datagram)
    {
        if (datagram.Length <= Header) return datagram.Length;
        int opcode = BinaryPrimitives.ReadUInt16LittleEndian(datagram[2..]);
        if (opcode is > 0 and <= 0xFE)
        {
            if (IsSecret(opcode)) return Header;
            if (opcode == 0x3A) Blank(datagram[Header..]);
            if (outwards && opcode == Channels) return Header;
            return datagram.Length;
        }

        if (outwards) return opcode is 0x2017 or 0x3004 or 0x3005 or 0x3008 ? datagram.Length : Header;
        if (opcode is not (0x2010 or 0x2012 or 0x2013 or 0x2014 or 0x2016 or 0x201A)) return Header;
        if (opcode is not (0x2010 or 0x2016)) return datagram.Length;
        for (var rest = datagram[Header..]; rest.Length >= 4;)
        {
            int size = BinaryPrimitives.ReadUInt16LittleEndian(rest), inner = BinaryPrimitives.ReadUInt16LittleEndian(rest[2..]);
            if (size < 4) break;
            var body = rest[4..Math.Min(size, rest.Length)]; // the first piece of a longer one ends with the datagram
            if (IsSecret(inner)) body.Clear();
            else if (inner == 0x3A) Blank(body);
            rest = rest[Math.Min(size, rest.Length)..];
        }

        return datagram.Length;
    }

    // EnbSectorJoinData: the ticket is the last 0x14 of its 0x40 bytes, which come first in the handoff.
    private static void Blank(Span<byte> handoff)
    {
        if (handoff.Length > 0x2C) handoff[0x2C..Math.Min(0x40, handoff.Length)].Clear();
    }

    /// <summary>One event of the window, before anybody has it: the type, four numbers of the mouse, three of the keys. Which key it was is not kept while a text has the keys, nor when something else was pressed in the same turn, for that can have opened one; what was typed never is. While there is a page of the browser, or a box that shows stars has the keys, nothing of them is kept, for their number alone says how long a password is. That a key goes up is told of those alone that were told going down: the last letter of a line goes up when its text is closed.</summary>
    internal void Heard(in SDL_Event e)
    {
        if (!_on) return;
        var type = (SDL_EventType)e.type;
        Span<byte> what = stackalloc byte[32];
        what.Clear();
        void Say(Span<byte> to, float x, float y, float z, float w, uint a, uint b, uint c)
        {
            MemoryMarshal.Write(to[4..], x);
            MemoryMarshal.Write(to[8..], y);
            MemoryMarshal.Write(to[12..], z);
            MemoryMarshal.Write(to[16..], w);
            MemoryMarshal.Write(to[20..], a);
            MemoryMarshal.Write(to[24..], b);
            MemoryMarshal.Write(to[28..], c);
        }

        switch (type)
        {
            case SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP:
                int code = (int)e.key.scancode;
                bool known = (uint)code < (uint)_down.Length, down = type == SDL_EventType.SDL_EVENT_KEY_DOWN, untold = IsSilent;
                bool told = known && (down ? _pressed != _pictures && EnbInputGadget.ActiveUI is null && !EnbOwnInterface.Types && !untold : _down[code]);
                bool silent = !told && (untold || known && !down && _untold[code]);
                if (known) (_down[code], _untold[code]) = (down && told, down && untold);
                if (told) Say(what, 0, 0, 0, 0, (uint)e.key.scancode, (uint)e.key.key, (uint)e.key.mod | (e.key.repeat ? 0x10000u : 0));
                _pressed = _pictures;
                if (silent) return;
                break;
            case SDL_EventType.SDL_EVENT_TEXT_INPUT when IsSilent:
                return;
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                Say(what, e.motion.x, e.motion.y, e.motion.xrel, e.motion.yrel, (uint)e.motion.state, 0, 0);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
                Say(what, e.button.x, e.button.y, 0, 0, e.button.button, e.button.clicks, 0);
                _pressed = _pictures;
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                Say(what, e.wheel.x, e.wheel.y, e.wheel.mouse_x, e.wheel.mouse_y, 0, 0, 0);
                break;
            case SDL_EventType.SDL_EVENT_TEXT_INPUT or SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED or SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
                break;
            default:
                return;
        }

        MemoryMarshal.Write(what, e.type);
        Put(Kind.Event, what);
    }

    /// <summary>Behind each turn and its rest.</summary>
    internal void Picture()
    {
        if (!_on || Host is not { } host || _client is not { HasParts: true } client) return;
        if (WithoutNames) EnbFrameTexts.Finish();
        Of now = default;
        host.Marks.Write(new Span<long>(now.Moments, 6));
        now.Moments[6] = Stopwatch.GetTimestamp();
        var here = OperatingSystem.IsWindows() ? NextRecordingLoad.Here() : default;
        EnbTurnParts.Take(new Span<long>(now.Parts, EnbTurnParts.Count));
        now.Paused = GC.GetTotalPauseDuration().Ticks;
        (now.AllocatedHere, now.Allocated) = (GC.GetAllocatedBytesForCurrentThread(), GC.GetTotalAllocatedBytes());
        (now.Young, now.Middle, now.Old) = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
        (now.Objects, now.Effects) = (client.GameObjects.Count, client.Effects.Count);
        if (EnbRetailHost.Current?.Dx8 is { } dx8)
        {
            (now.Draws, now.Calls, now.Polygons, now.Vertices) = (dx8.LastFrameStatistics[9], dx8.LastFrameStatistics[8], dx8.DrawnPolygons, dx8.DrawnVertices);
            (now.Width, now.Height) = (dx8.DisplayWidth, dx8.DisplayHeight);
        }

        now.Flags = ((_front = host.Front) ? 1 : 0) | (client.IsLoading ? 2 : 0) | (client.IsInAvatarPresentation ? 4 : 0) | (int)host.Marks.Change << 4;
        host.World.Ship.Read(now.Ship, &now.Speed);
        if (client.MainView1354?.GetCamera() is { } camera)
        {
            *(EnbMatrix3D*)now.Camera = camera.Transform;
            camera.GetProjectionBounds(out var low, out var high);
            (now.Bounds[0], now.Bounds[1], now.Bounds[2], now.Bounds[3]) = (low.X, low.Y, high.X, high.Y);
        }

        // The part of this turn that is the recording's own falls into the next one's "rest"; it is told at the end.
        long began = now.Moments[6];
        now.LeftOut = _leftOut;
        Put(Kind.Picture, MemoryMarshal.AsBytes(new ReadOnlySpan<Of>(in now)));
        if (here.Cycles != 0)
        {
            Span<ulong> turn = [here.Cycles, here.Processor];
            Put(Kind.Turn, MemoryMarshal.AsBytes(turn));
        }

        var (window, most) = EnbTurnParts.TakeSlowest();
        double own = Stopwatch.GetElapsedTime(0, now.Parts[(int)EnbTurnParts.Part.Own]).TotalMilliseconds, longest = Stopwatch.GetElapsedTime(0, most).TotalMilliseconds;
        if (window is not null && host.Marks.Change == EnbOwnChange.None && Math.Max(own, longest) > Slow.TotalMilliseconds) Say(FormattableString.Invariant($"slow {own:0.0} {window.Name} {longest:0.0}")); // one that lies under the client's windows has its time in theirs
        if (_pictures++ % 32 == 0) Count(client);
        if (EnbOwnInterface.WhatIsOpen is var open && open != _windows)
        {
            _windows = open;
            Say("windows " + EnbOwnInterface.OpenKinds());
        }

        _spent += Stopwatch.GetTimestamp() - began;
    }

    // How many there are of each kind, objects (0) and effects (1): number of the kind, how many; its name is said the first time.
    private void Count(EnbSClient client)
    {
        Array.Clear(_counts);
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node)) Add(node.NodeObject);
        Tell(0);
        Array.Clear(_counts);
        for (var node = client.Effects.Head.Next; node is { Record: { } effect }; node = node.Next) Add(effect);
        Tell(1);

        void Add(object? one)
        {
            if (one is null) return;
            if (!_kinds.TryGetValue(one.GetType(), out int kind))
            {
                _kinds[one.GetType()] = kind = _kinds.Count;
                Say(FormattableString.Invariant($"kind {kind} {one.GetType().Name}"));
            }

            if (kind < _counts.Length) _counts[kind]++;
        }

        void Tell(int of)
        {
            Span<int> what = stackalloc int[1 + 2 * 64];
            what[0] = of;
            int length = 1;
            for (int i = 0; i < Math.Min(_kinds.Count, _counts.Length) && length + 2 <= what.Length; i++)
                if (_counts[i] != 0) (what[length++], what[length++]) = (i, _counts[i]);
            Put(Kind.Kinds, MemoryMarshal.AsBytes(what[..length]));
        }
    }

    // ---- the thread that writes

    private void Write(Stream file, Session session)
    {
        NextRecordingLoad? load = null;
        long next = 0;
        Action<string> tell = text => Put(Kind.Text, Encoding.UTF8.GetBytes(text), session);
        try
        {
            using (file)
                while (true)
                {
                    _wake.WaitOne(250);
                    bool last;
                    while (true)
                    {
                        Block? one;
                        lock (_gate)
                        {
                            last = session.Over;
                            if (!last && session.Full.Count == 0 && _now is { Length: > 0 }) Next(); // also what is not a whole block yet: a program that is cut off loses a quarter of a second
                            session.Full.TryDequeue(out one);
                        }

                        if (one is null) break;
                        file.Write(one.Bytes, 0, one.Length);
                        lock (_gate)
                        {
                            one.Length = 0;
                            _free.Push(one);
                        }
                    }

                    if (last) return;
                    if (!OperatingSystem.IsWindows() || Stopwatch.GetTimestamp() < next) continue;
                    if (load is null) (load = new(session.Main)).Begin(tell);
                    next = Stopwatch.GetTimestamp() + (WithoutNames && !_front ? 5 : 1) * Stopwatch.Frequency; // several clients of one player ask Windows in turn, and only one is in front
                    if (load.Take(tell) is { IsEmpty: false } what) Put(Kind.Second, what, session);
                }
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException)
        {
            lock (_gate) if (_session == session) _on = false;
            log("RECORDING: it ends here: " + fault.Message);
        }
        finally
        {
            if (OperatingSystem.IsWindows()) load?.Dispose();
        }
    }
}
