using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The ported client as a whole, put together as the program does it: the proxy part, the line, the receive queue, the packet factory, the
/// handlers, the game objects with their position states, in the order of SClientRunFrame 00742B60. The server's side is made up: the kinds of packets
/// of a session, with a datagram lost now and then. The main view, the sound, the input and the windows are not in it yet; the tests add them as an
/// <see cref="EnbPortedClientPart"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPortedClientRunTests : IDisposable
{
    private const int Player = 1, FirstShip = 100, Ships = 100;
    private const uint Address = 0x0100007F;

    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly IEnbFileFactory? _savedEffectFiles = EnbEffectFactory.FileFactory;
    private readonly List<int> _lines = [];
    private readonly List<Shown> _made = [];
    private readonly SortedSet<string> _faults = [];

    private sealed class Shown : EnbRenderObjClass
    {
        public override void SetLodBias(float bias) { }
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0x17;
    }

    private sealed class Proto(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0x19;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    public EnbPortedClientRunTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        _jets = EnbTestJets.Make();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("[BASE-1559]\nMount0=0\nMount1=0\nMount2=0\n");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("");
        var assets = new EnbW3DAssetManager { FileFactory = EnbClientGameObject.Files };
        assets.AddPrototype(new Proto("missing", () => { var shown = new Shown(); _made.Add(shown); return shown; }));
        EnbW3DAssetManager.Instance = assets;
        EnbPacketFactory.Install();
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(
            "[EFFECT-100]\nEffectClass=RObjEffect\nBaseAssetID=1559\nDuration=1\n[EFFECT-101]\nEffectClass=RObjLookAtEffect\nBaseAssetID=1559\nDuration=1\n");
    }

    public void Dispose()
    {
        EnbPacketFactory.Install();
        EnbSClientPackets.PassFaults = true;
        EnbSClientPackets.LogFault = null;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        _jets.Dispose();
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = _savedEffectFiles;
    }

    /// <summary>The server, the proxy part with a clock of its own, the line, and the client at its other end.</summary>
    private sealed class Session : IDisposable
    {
        public bool KnowsGalaxy;
        /// <summary>Nothing is lost now: the start of a place and its end. While an older gap is waited for, net7proxy.exe gives a second one up when 25 datagrams have come behind it
        /// ("Seem to have lost the stream of packets"), so what stood in that never comes.</summary>
        public bool Sure;
        public readonly EnbPortedClientWorld Client = new() { FrameTime = 1 };
        public readonly EnbProxy Proxy;
        public uint Clock = 100000;
        public int LoseEvery, Lost, Repeated;
        /// <summary>The host cannot send this opcode of the proxy part.</summary>
        public int Unsendable;
        public int Faults;
        /// <summary>What has come to the server, by opcode.</summary>
        public readonly int[] AtServer = new int[0x4000];
        /// <summary>The first number of the last packet of each opcode.</summary>
        public readonly Dictionary<ushort, uint> FirstNumber = [];
        private EnbClientLine* _line = EnbClientLine.Create(Address);
        private readonly Dictionary<int, byte[]> _datagrams = [];
        private readonly Queue<int> _wanted = [];
        private readonly List<byte> _body = [];
        private int _sequence;
        private bool _closed;

        public Session()
        {
            Proxy = new EnbProxy(true, true, (_, _, datagram, length) =>         // /POPT and /EXREORDER, as the launcher starts it
            {
                // The proxy part's lock is held: only a note.
                ushort opcode = *(ushort*)(datagram + 2);
                if (opcode == Unsendable) throw new InvalidOperationException("no socket");
                AtServer[opcode & 0x3FFF]++;
                if (length >= 16) FirstNumber[opcode] = *(uint*)(datagram + 12);
                if (opcode == 0x2017 && length >= 16) _wanted.Enqueue(*(int*)(datagram + 12));
            }, () => Clock);
            Proxy.Sector.ServerAddress = Proxy.Control.ServerAddress = Address;
            Proxy.Sector.Id = Proxy.Control.Id = 77;
            Proxy.Sector.Cursor = -1;
            Proxy.Fault = _ => Faults++;
            Proxy.StartWorkers();
            Connect();
            Client.OnHandoff = Handoff;
            foreach (var part in Client.Parts) part.Begin(Client);
        }

        private void Connect()
        {
            Proxy.Line = _line;
            Client.Connection1124 = EnbPacketCacheConnection.Create(&EnbTrafficMeterConnection.Create(EnbTcpConnection.Create(_line))->Base.Base);
            Login();
        }

        private void Login()
        {
            byte* login = stackalloc byte[0x44];
            new Span<byte>(login, 0x44).Clear();
            Proxy.FromClient(0x02, login, 0x44);
        }

        /// <summary>How often the client has gone to another sector.</summary>
        public int Handoffs;

        // The client is in the handler of 0x3A: its connection goes, with the packet and whatever waits behind it, and it logs in on a new one.
        // Then the server begins again at number 0.
        private void Handoff()
        {
            Handoffs++;
            EnbConnection.Delete(&Client.Connection1124->Base.Base);
            EnbClientLine.Release(_line);
            _line = EnbClientLine.Create(Address);
            Connect();
            _datagrams.Clear();
            _wanted.Clear();
            _body.Clear();
            _sequence = 0;
        }

        public uint ServerTime => Clock;

        /// <summary>One frame of the server's, into the datagram that is being filled.</summary>
        public void Send(short opcode, EnbPacketTestFrame body)
        {
            byte* frame = body.Frame(opcode);
            var record = new ReadOnlySpan<byte>(frame, *(short*)frame);
            if (_body.Count + record.Length > 1400) Flush();
            if (record.Length <= 1400) _body.AddRange(record);
            else
                for (int at = 0; at < record.Length; at += 1400) Datagram(at == 0 ? (ushort)0x2016 : (ushort)0x201A, record.Slice(at, Math.Min(1400, record.Length - at)));
            EnbRetailHeap.FreeMemory(frame);
        }

        public void Flush()
        {
            if (_body.Count == 0) return;
            var body = _body.ToArray();
            _body.Clear();
            Datagram(0x2016, body);
        }

        private void Datagram(ushort opcode, ReadOnlySpan<byte> body)
        {
            var bytes = new byte[12 + body.Length];
            body.CopyTo(bytes.AsSpan(12));
            fixed (byte* at = bytes)
            {
                *(short*)at = (short)bytes.Length;
                *(ushort*)(at + 2) = opcode;
                *(int*)(at + 4) = 77;
                *(int*)(at + 8) = _sequence;
                _datagrams[_sequence] = bytes;
                bool lost = !Sure && LoseEvery != 0 && _sequence % LoseEvery == LoseEvery - 1;
                _sequence++;
                if (lost) Lost++;
                else Proxy.Receive(Proxy.Sector, at, bytes.Length, Address);
            }
        }

        /// <summary>A datagram that is written once and goes out with each call under a new number: nothing is made for it.</summary>
        public void Repeat(byte* datagram, int length)
        {
            *(int*)(datagram + 8) = _sequence++;
            Proxy.Receive(Proxy.Sector, datagram, length, Address);
        }

        public void Frame(uint milliseconds = 16)
        {
            Clock += milliseconds;
            Flush();
            while (_wanted.TryDequeue(out int number))
            {
                // Lost just before the handoff, it is asked for of the new server, which does not have it.
                if (!_datagrams.TryGetValue(number, out byte[]? again)) continue;
                Repeated++;
                fixed (byte* at = again) Proxy.Receive(Proxy.Sector, at, again.Length, Address);
            }
            Proxy.RunDueJobs(goOn: true);
            if (Proxy.Quit) Close();            // as its host does it
            Client.RunFrame(Clock);
            if (_closed) return;                // the line is freed with its second end
            byte* written = stackalloc byte[512];
            for (int count; (count = _line->TakeWritten(written, 4)) == 4;)
            {
                int rest = *(short*)written - 4;
                if (_line->TakeWritten(written + 4, rest) != rest) throw new InvalidOperationException("half a frame of the client's");
                Proxy.FromClient(*(ushort*)(written + 2), written + 4, rest);
            }
        }

        /// <summary>A tenth of a second, in six frames.</summary>
        public void Tick()
        {
            for (int i = 0; i < 6; i++) Frame(17);
        }

        /// <summary>The proxy part ends, and its end of the line with it.</summary>
        public void Close()
        {
            if (_closed) return;
            _closed = true;
            if (LoseEvery >= 0 && Unsendable == 0) Assert.Equal(0, Faults);
            Proxy.Dispose();
            EnbClientLine.Release(_line);
        }

        public void Dispose()
        {
            Close();
            foreach (var part in Client.Parts.Reverse()) part.End(Client);
            Client.EndEffects(all: true);
            Client.Avatars.ReleaseAll();
            Client.Destroy();
            EnbConnection.Delete(&Client.Connection1124->Base.Base);
            Client.Connection1124 = null;
        }
    }

    private static EnbPacketTestFrame CreateBody(int id, byte type, short asset = 1559) => new EnbPacketTestFrame().Int(id).Float(1f).Short(asset).Byte(type).Float(0, 0, 0);
    private static EnbPacketTestFrame Fly(int id, uint time, float x) => new EnbPacketTestFrame().Short(0x103).Int(id, (int)time).Float(x, id, 0, 0, 0, 0, 1).Float(100, 100).Int(1).Int(0);
    private static EnbPacketTestFrame Drift(int id, uint time, float x) => new EnbPacketTestFrame().Int(id, (int)time).Float(x, id, 0, 0, 0, 0, 1, 10, 0, 0);

    // What there is in every sector beside the ships: a sun and its planets, a light, stations and gates, rocks that a ship pulls.
    private static readonly (int Id, byte Type)[] s_place = [(10, 3), (11, 3), (12, 3), (13, 8), (14, 0x0C), (15, 0x0B), (16, 0x0B), (17, 0x26), (18, 0x04), (19, 0x23), (20, 0x25)];

    private static void Enter(Session session, int ships, bool unported)
    {
        session.Sure = true;
        session.Send(0x05, new EnbPacketTestFrame().Int(Player));
        session.Flush();
        session.Sure = false;
        session.Send(0x38, Splines());                              // more than one datagram holds
        foreach (var (id, type) in s_place) session.Send(0x04, CreateBody(id, type));
        session.Send(0x3F, new EnbPacketTestFrame().Int(10, (int)session.ServerTime).Float(0, 0, 0).Int(0).Float(0, 0, 0, 0, 0.1f, 0));
        for (int id = 11; id <= 12; id++) session.Send(0x3F, new EnbPacketTestFrame().Int(id, (int)session.ServerTime).Float(0, 0, 0).Int(id - 1).Float(5000, 0, 0.01f, 0, 0.1f, 0));
        for (int id = 13; id <= 17; id++) session.Send(0x40, new EnbPacketTestFrame().Int(id).Float(id * 100, 0, 0, 0, 0, 0, 1));
        session.Send(0x04, CreateBody(Player, 1));
        session.Send(0x3E, Fly(Player, session.ServerTime, 0));
        session.Send(0x37, new EnbPacketTestFrame().Int(Player));
        session.Send(0x47, new EnbPacketTestFrame().Int(Player));
        session.Send(0x1B, new EnbPacketTestFrame().Int(0).Short(2000).Byte(new byte[2000]));      // nothing changed, and bytes behind it
        session.Send(0x1C, new EnbPacketTestFrame().Int(0).Short(13).Byte(new byte[13]));
        for (int i = 0; i < 3; i++) session.Send(0x25, new EnbPacketTestFrame().Net(1000 + i).Int(2, 3, 4).Byte(0).Int(0, 0).NetShort(41, -1, 43).Net(51, 52, 53).Int(54).Shared("Laser").Shared("Text").Shared("Maker"));
        if (!session.KnowsGalaxy)                       // the server tells of a system once
        {
            session.KnowsGalaxy = true;
            session.Send(0x97, EnbGalaxyPacketTests.Place(20));
            session.Send(0x97, EnbGalaxyPacketTests.System(100));
            for (int id = 6; id <= 7; id++) session.Send(0x97, EnbGalaxyPacketTests.Sector(id, id, id, 100));
            session.Send(0x97, EnbGalaxyPacketTests.Gate(17, 6, 7));
            session.Send(0x97, EnbGalaxyPacketTests.Known(1, 2, 3));
            session.Send(0x97, EnbGalaxyPacketTests.Gone(6));
        }
        if (unported)
        {
            session.Send(0x34, new EnbPacketTestFrame().Int(0, 0, 0));
        }
        for (int id = 14; id <= 17; id++) session.Send(0x99, new EnbPacketTestFrame().Int(id).Float(1000).Byte(1).Int(2).Byte(0));
        session.Send(0x9A, new EnbPacketTestFrame().Int(17));
        for (int i = 0; i < ships; i++)
        {
            session.Send(0x04, CreateBody(FirstShip + i, 0));
            session.Send(0x3E, Fly(FirstShip + i, session.ServerTime, i));
            if (i % 10 == 3) session.Send(0x11, new EnbPacketTestFrame().Int(FirstShip + i).Short(1).Int(-1).Float(1, 0, 0).Int(-2).Float(0, 0, 1));
            if (i % 10 == 4) session.Send(0x10, new EnbPacketTestFrame().Int(FirstShip + i).Short(2).Int(0, 5).Float(1, 1, 1, 1).Int(1, -1).Float(1, 0, 0, 1));
            if (i % 10 == 5) session.Send(0xB2, new EnbPacketTestFrame().Int(9999).Byte(new byte[0x20]).Float(1, 0, 0));      // a ship's wants the font
            if (i % 10 == 6) session.Send(0x89, new EnbPacketTestFrame().Net(FirstShip + i).Int(3).Byte(0));
            if (i % 10 == 7) session.Send(0x8A, new EnbPacketTestFrame().Net(2).Net(FirstShip + i - 1).Int(1).Net(FirstShip + i).Int(2));
            if (i % 10 == 8) session.Send(0x8B, new EnbPacketTestFrame().Byte(1).Net(2, FirstShip + i - 1, FirstShip + i));
            if (i % 10 == 8) session.Send(0x19, new EnbPacketTestFrame().Int(Player, FirstShip + i));
            if (i % 10 == 9) session.Send(0x4A, new EnbPacketTestFrame().Net(FirstShip + i - 1, FirstShip + i, i / 10 % 3));
        }
    }

    private static EnbPacketTestFrame Splines()
    {
        const int Keys = 400;
        var block = new EnbPacketTestFrame().Short(2).Int(0x11).Byte(3, 0).Int(Keys);
        for (int i = 0; i < Keys; i++) block.Float(i, i / (float)Keys);
        block.Int(0x22).Byte(1).Int(0x11, 0x11, 0x11);
        return new EnbPacketTestFrame().Int(block.Length).Append(block);
    }

    // A tenth of a second of flight, with a fight and the chat. The server sends one datagram then: with /EXREORDER the proxy part takes one every
    // 100 ms and no more (00414180), and the client is behind for good by whatever comes above that.
    private static void Fly(Session session, int frame, int ships, bool unported)
    {
        uint time = session.ServerTime;
        session.Send(0x3E, Fly(Player, time, frame));
        for (int i = frame % 7; i < ships; i += 7)
        {
            int id = FirstShip + i;
            switch (i % 10)
            {
                case 7: session.Send(0x08, Drift(id, time, frame)); break;
                case 6: session.Send(0x41, new EnbPacketTestFrame().Int(id, Player).Float(10, i, 0)); break;
                default: session.Send(0x3E, Fly(id, time, frame + i)); break;
            }
        }
        if (frame % 40 == 5) session.Send(0x46, Drift(18, time, frame).Float(5, 10).Int(Player, 0));
        if (frame % 40 == 25) session.Send(0x46, Drift(19, time, frame).Float(0, 0).Int(0, 0));
        if (ships != 0 && frame % 10 == 4)
        {
            // One is shot, and another comes.
            int id = FirstShip + frame / 10;
            session.Send(0x07, new EnbPacketTestFrame().Int(id));
            session.Send(0x04, CreateBody(id, 0));
            session.Send(0x3E, Fly(id, time, frame));
        }
        if (frame % 70 == 3) session.Send(0x26, new EnbPacketTestFrame().Int(FirstShip + 3, 1560).Float(2, 0, 0, 0));
        if (ships != 0 && frame % 15 == 0)
        {
            session.Send(0x09, new EnbPacketTestFrame().Byte(3).Int(FirstShip + frame / 15).Short(100).Int(5000 + frame, (int)time));
            session.Send(0x0A, new EnbPacketTestFrame().Int(6000 + frame, (int)time).Float(1, 2, 3).Short(-1, 100).Float(1, 0, 0, 0));
            session.Send(0x0B, new EnbPacketTestFrame().Short(3).Int(FirstShip, Player).Short(101).Byte(0).Int(7000 + frame, (int)time));
            session.Send(0x30, new EnbPacketTestFrame().Int(FirstShip + 1, 3));
            session.Send(0x32, new EnbPacketTestFrame().Int(FirstShip + 1, 3));
        }
        if (ships != 0 && frame % 15 == 9)
        {
            session.Send(0x0F, new EnbPacketTestFrame().Int(5000 + frame - 9));
            session.Send(0x0F, new EnbPacketTestFrame().Int(6000 + frame - 9));
            session.Send(0x0F, new EnbPacketTestFrame().Int(7000 + frame - 9));
        }
        if (frame % 9 == 0) session.Send(0x1B, new EnbPacketTestFrame().Int(FirstShip + 1).Short(20).Byte(new byte[20]));
        if (!unported) return;
        if (frame % 30 == 0) session.Send(0x1D, new EnbPacketTestFrame().Short(12).Byte(3).Text("hello there"));
        if (frame % 30 == 10) session.Send(0x5F, new EnbPacketTestFrame().Short(3).Byte(1).Int(FirstShip).Text("Hi"));
        if (frame % 60 == 0) session.Send(0x8B, new EnbPacketTestFrame().Byte(1).Net(2, FirstShip, FirstShip + 1));
    }

    private static void Leave(Session session, int ships)
    {
        for (int i = 0; i < ships; i++) session.Send(0x07, new EnbPacketTestFrame().Int(FirstShip + i));
        foreach (var (id, _) in s_place) session.Send(0x07, new EnbPacketTestFrame().Int(id));
        session.Send(0x07, new EnbPacketTestFrame().Int(Player));
    }

    // Login, dock, leave, two gates, landing, logoff: six places, the station and the planet without other ships.
    private static void RunSession(Session session, bool unported)
    {
        int places = 0;
        foreach (int ships in new[] { Ships, 0, Ships, Ships, Ships, 0 })
        {
            Enter(session, ships, unported);
            for (int i = 0; i < 100; i++)
            {
                Fly(session, i, ships, unported);
                session.Tick();
            }
            session.Flush();
            session.Sure = true;
            Leave(session, ships);
            session.Flush();
            session.Sure = false;
            // What was lost is asked for and comes late; then the order is caught up with, the start of this place too.
            places++;
            for (int i = 0; i < 2000 && (i < 20 || session.Client.GameObjects.Count != 0 || session.Client.Starts < places); i++) session.Tick();
            Assert.Equal(0, session.Client.GameObjects.Count);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(23)]
    public void ASessionRunsAndLeavesNothing(int loseEvery)
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = 0;
        for (int round = 0; round < 2; round++)         // the first one makes what stays, as the tables
        {
            _made.Clear();
            _lines.Clear();
            before = heap->GetUsedBlocks();
            var session = new Session { LoseEvery = loseEvery };
            RunSession(session, unported: false);
            Assert.Equal((6, 6, 6, 6), (session.Client.Starts, session.AtServer[0x06], session.AtServer[0x3004], session.AtServer[0x1A]));
            Assert.InRange(session.AtServer[0x44], 7, 100);          // with each start, and with every 33rd update of the own ship
            Assert.True(session.Repeated >= session.Lost, $"{session.Lost} lost, {session.Repeated} sent again");
            Assert.Equal(loseEvery != 0, session.Lost != 0);
            Assert.False(session.Client.Lost);
            Assert.Equal((0, true), (session.Client.EffectCount, session.Client.EffectsMade >= 3 * 7 * 4));
            session.Close();
            session.Client.RunFrame(session.Clock + 16);
            Assert.True(session.Client.Lost);
            session.Dispose();
            Assert.All(_made, static shown => Assert.Equal(0, shown.RefCount));
            Assert.Empty(_lines.Distinct().Except([0x27B, 0x27, 0x11F1]));
            Assert.Equal(1, _lines.Count(static line => line == 0x11F1));       // this client has no chat: "Lost connection to server." is reported (0074D990)
        }
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(23)]
    public void ASectorChangeWithPacketsInEveryQueueLeavesNothing(int loseEvery)
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = 0;
        for (int round = 0; round < 2; round++)
        {
            _made.Clear();
            before = heap->GetUsedBlocks();
            using (var session = new Session { LoseEvery = loseEvery })
            {
                for (int sector = 1; sector <= 5; sector++)
                {
                    Enter(session, Ships, unported: false);
                    for (int i = 0; i < 40; i++)
                    {
                        Fly(session, i, Ships, unported: false);
                        session.Tick();
                    }
                    // More than the proxy part takes in a second; the handoff in the middle of a datagram, so that frames wait behind it in the
                    // client's queue; and datagrams behind that one.
                    for (int i = 40; i < 55; i++) Fly(session, i, Ships, unported: false);
                    session.Send(0x3A, new EnbPacketTestFrame().Byte(new byte[0x90]));
                    for (int i = 55; i < 70; i++) Fly(session, i, Ships, unported: false);
                    for (int i = 0; i < 500 && session.Handoffs < sector; i++) session.Tick();
                    Assert.Equal((sector, 0), (session.Handoffs, session.Client.GameObjects.Count));
                }
                Enter(session, 0, unported: false);
                for (int i = 0; i < 100; i++) session.Tick();
                Assert.Equal((6, 1 + s_place.Length), (session.Client.Starts, session.Client.GameObjects.Count));
                Assert.Equal(6, session.AtServer[0x02]);
            }
            Assert.All(_made, static shown => Assert.Equal(0, shown.RefCount));
        }
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    [Theory]
    [InlineData(false, 20)]         // twenty steps in a row that fail
    [InlineData(true, 6)]           // a lost datagram, and none of the six requests for it can be sent
    public void TheClientHearsThatTheProxyPartCannotGoOn(bool lost, int faults)
    {
        using var session = new Session { Unsendable = lost ? 0x2017 : -1 };
        Enter(session, 0, unported: false);
        for (int i = 0; i < 20; i++) session.Tick();
        Assert.Equal((0, false), (session.Faults, session.Client.Lost));
        if (lost) session.LoseEvery = 1;
        else session.Proxy.Stream = static (_, _) => throw new InvalidOperationException();
        for (int i = 0; i < 30; i++)
        {
            session.Send(0x3E, Fly(Player, session.ServerTime, i));
            session.Tick();
            session.LoseEvery = 0;
        }
        for (int i = 0; i < 20; i++) session.Tick();
        Assert.Equal((faults, true), (session.Faults, session.Client.Lost));
        Assert.Equal(1 + s_place.Length, session.Client.GameObjects.Count);        // the client itself goes on
    }

    /// <summary>The server gives three ids: of the start (0x05), of the player's object (0x37) and of his ship (0x47). In the recordings the last two are alike and the first is another; here all three differ. What steers the ship says
    /// which object the player is, as client.exe does (+0x112C at each of the callers).</summary>
    [Fact]
    public void WhatThePlayerDoesCarriesTheIdOfHisObjectAndNotOfTheStart()
    {
        const uint Start = 0x21222324, Object = 0x01020304, Ship = 0x41424344;
        Steer(Start, Object, Ship);
    }

    private static void Steer(uint start, uint mine, uint ship)
    {
        using var session = new Session();
        session.Sure = true;
        session.Send(0x05, new EnbPacketTestFrame().Int((int)start));
        session.Flush();
        session.Send(0x04, CreateBody((int)mine, 1));
        session.Send(0x04, CreateBody((int)ship, 1));
        session.Send(0x37, new EnbPacketTestFrame().Int((int)mine));
        session.Send(0x47, new EnbPacketTestFrame().Int((int)ship));
        for (int i = 0; i < 20; i++) session.Tick();
        Assert.Equal((start, mine, ship), ((uint)session.Client.StartId1138, session.Client.PlayerObjectId, session.Client.ShipObjectId));
        IEnbInterfaceClient window = session.Client;
        window.SendTurn(0.5f);
        window.SendTilt(-0.5f);
        window.SendMove(1);
        window.SendAbility(3);
        window.SendRescueDetailsRequest();
        window.SendLootRequest();                               // one with the id of the start
        for (int i = 0; i < 3; i++) session.Tick();
        // In their datagrams: 0x58 and 0x8D begin with it in the order of the network or not, as their writers have it.
        static uint Turned(uint id) => System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(id);
        foreach (ushort opcode in new ushort[] { 0x12, 0x13, 0x14, 0x58, 0x8D, 0x51 })
        {
            uint expected = opcode == 0x51 ? start : mine, first = session.FirstNumber[opcode];
            Assert.True(first == expected || first == Turned(expected), $"{opcode:X2}");
        }
    }

    public static TheoryData<int, int, int> WaysOut()
    {
        var all = new TheoryData<int, int, int>();
        for (int kind = 0; kind <= 3; kind++)
            for (int place = 0; place <= 3; place++)
                foreach (int waiting in new[] { 0, 40 }) all.Add(kind, place, waiting);
        return all;
    }

    /// <summary>The kinds of 0074BB50: 1 /quit, 2 the login screen, 3 another character; 0: nobody asked. The 0xBA and the end of the line come at one place of the frame, with
    /// frames before it that the client has not read yet, and with some behind it.</summary>
    [Theory]
    [MemberData(nameof(WaysOut))]
    public void WhoAskedForTheWayOutTakesItAndWhoDidNotHearsThatTheConnectionIsLost(int kind, int place, int waiting)
    {
        using var session = new Session();
        Enter(session, 0, unported: false);
        for (int i = 0; i < 30; i++) session.Tick();
        Assert.Equal((1, false), (session.Client.Starts, session.Client.Lost));
        _lines.Clear();
        if (kind != 0)
        {
            ((IEnbInterfaceClient)session.Client).LogOff0074BB50(kind);
            session.Tick();
            Assert.Equal(1, session.AtServer[0xB9]);
        }
        var result = EnbSClient.FrameResult.GoOn;
        bool sent = false;
        session.Client.Meanwhile = at =>
        {
            if (at == 3) result = session.Client.Result;
            if (at != place || sent) return;
            sent = true;
            for (int i = 0; i < waiting; i++) Direct(session, 0x3E, Fly(Player, session.ServerTime, i));
            Direct(session, 0xBA, new EnbPacketTestFrame());
            Direct(session, 0xBA, new EnbPacketTestFrame());
            Direct(session, 0x3E, Fly(Player, session.ServerTime, 0));
        };
        int frames = 0;
        for (; frames < 200 && result == EnbSClient.FrameResult.GoOn && !session.Client.Lost; frames++) session.Frame();
        Assert.InRange(frames, 1, 199);
        Assert.False(session.Proxy.Quit);
        if (kind == 0)
        {
            Assert.Equal((EnbSClient.FrameResult.GoOn, true, true), (result, session.Client.Lost, session.Client.IsConnectionLost));
            Assert.Equal((1, 1), (_lines.Count(static line => line == 0x3AC), _lines.Count(static line => line == 0x11F1)));    // the 0xBA was read; the line of the chat, once
            for (int i = 0; i < 20; i++) session.Tick();
            Assert.Equal(1, _lines.Count(static line => line == 0x11F1));
            return;
        }
        Assert.Equal((kind switch { 1 => EnbSClient.FrameResult.End3, 2 => EnbSClient.FrameResult.End, _ => EnbSClient.FrameResult.End2 }, false, false), (result, session.Client.Lost, session.Client.IsConnectionLost));
        Assert.DoesNotContain(0x3AC, _lines);
        Assert.DoesNotContain(0x11F1, _lines);
    }

    public static TheoryData<int, int, bool, int> LongFrames()
    {
        var all = new TheoryData<int, int, bool, int>();
        foreach (int kind in new[] { 0, 1, 3 })
            foreach (int length in new[] { 4092, 4093, 9000, 20000 })       // the longest in the recordings has 6,490
                foreach (bool loading in new[] { false, true })
                    for (int place = 0; place <= 3; place++) all.Add(kind, length, loading, place);
        return all;
    }

    /// <summary>As above, with a frame before the 0xBA that is longer than what the connection reads at once. While the client loads, a lost connection ends it (2: the login screen).</summary>
    [Theory]
    [MemberData(nameof(LongFrames))]
    public void ALongFrameBeforeTheEndDoesNotHideTheWayOut(int kind, int length, bool loading, int place)
    {
        using var session = new Session();
        Enter(session, 0, unported: false);
        for (int i = 0; i < 30; i++) session.Tick();
        if (kind != 0) ((IEnbInterfaceClient)session.Client).LogOff0074BB50(kind);
        session.Tick();
        _lines.Clear();
        session.Client.IsLoading = loading;
        bool sent = false, seen = false;
        var result = EnbSClient.FrameResult.GoOn;
        session.Client.Meanwhile = at =>
        {
            if (at == 2) seen |= _lines.Contains(0x3AC) || session.Client.Result != EnbSClient.FrameResult.GoOn;
            if (at == 3) result = session.Client.Result;
            if (at != place || sent) return;
            sent = true;
            Direct(session, 0x1B, new EnbPacketTestFrame().Int(0).Short((short)(length - 10)).Byte(new byte[length - 10]));
            Direct(session, 0xBA, new EnbPacketTestFrame());
        };
        for (int i = 0; i < 20 && !seen; i++) session.Frame();
        Assert.True(seen);                                      // the 0xBA was read
        Assert.False(session.Client.Lost);
        Assert.Equal(kind switch { 0 => EnbSClient.FrameResult.GoOn, 1 => EnbSClient.FrameResult.End3, _ => EnbSClient.FrameResult.End2 }, result);
        if (kind != 0) return;
        session.Frame();
        Assert.Equal((!loading, true), (session.Client.Lost, _lines.Contains(0x3AC)));
    }

    private static void Direct(Session session, ushort opcode, EnbPacketTestFrame body)
    {
        byte* frame = body.Frame((short)opcode);
        int count = *(short*)frame - 4;
        byte* datagram = stackalloc byte[12 + count];
        *(short*)datagram = (short)(12 + count);
        *(ushort*)(datagram + 2) = opcode;
        *(int*)(datagram + 4) = 77;
        *(int*)(datagram + 8) = 0;
        new ReadOnlySpan<byte>(frame + 4, count).CopyTo(new Span<byte>(datagram + 12, count));
        session.Proxy.Receive(session.Proxy.Sector, datagram, 12 + count, Address);
        EnbRetailHeap.FreeMemory(frame);
    }

    [Fact]
    public void PacketsWithoutTheirHandlerYetStopNothing()
    {
        // Every class whose Process_Packet is still a placeholder throws; the loop goes on behind it.
        EnbSClientPackets.PassFaults = false;
        EnbSClientPackets.LogFault = fault => _faults.Add(fault.GetType().Name + " " + fault.Message);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = 0;
        for (int round = 0; round < 2; round++)
        {
            before = heap->GetUsedBlocks();
            using var session = new Session { LoseEvery = 31 };
            RunSession(session, unported: true);
            Assert.Equal((6, 6, 6, 6), (session.Client.Starts, session.AtServer[0x06], session.AtServer[0x3004], session.AtServer[0x1A]));
        }
        Assert.Equal(before, heap->GetUsedBlocks());
        Assert.All(_faults, static fault => Assert.Matches("^NotSupportedException .*until N[34]-", fault));
        Assert.All(_made, static shown => Assert.Equal(0, shown.RefCount));
    }

    [Fact]
    public void AFrameOfFlightMakesNothingOnTheGcHeap()
    {
        using var session = new Session();
        Enter(session, Ships, unported: false);
        for (int i = 0; i < 200; i++)
        {
            Fly(session, i, Ships, unported: false);
            session.Tick();
        }
        for (int i = 0; i < 100; i++) session.Tick();

        // One datagram with the updates of a frame: the time of each is written into it, nothing is made for it.
        var body = new EnbPacketTestFrame();
        var times = new List<int>();
        void Add(short opcode, int time, EnbPacketTestFrame frame)
        {
            times.Add(12 + body.Length + 4 + time);
            body.Short((short)(frame.Length + 4), opcode).Append(frame);
        }
        Add(0x3E, 6, Fly(Player, 0, 500));
        for (int i = 0; i < 8; i++) Add(0x3E, 6, Fly(FirstShip + 11 * i, 0, 500 + i));
        Add(0x08, 4, Drift(FirstShip + 17, 0, 500));
        Add(0x46, 4, Drift(18, 0, 500).Float(5, 10).Int(Player, 0));
        Add(0x3F, 4, new EnbPacketTestFrame().Int(11, 0).Float(0, 0, 0).Int(10).Float(5000, 0, 0.01f, 0, 0.1f, 0));
        var offsets = times.ToArray();
        int length = 12 + body.Length;
        byte* frame = body.Frame(0);
        byte* datagram = (byte*)EnbRetailHeap.AllocateMemory((uint)length);
        new Span<byte>(datagram, 12).Clear();
        new ReadOnlySpan<byte>(frame + 4, body.Length).CopyTo(new Span<byte>(datagram + 12, body.Length));
        *(short*)datagram = (short)length;
        *(ushort*)(datagram + 2) = 0x2016;
        *(int*)(datagram + 4) = 77;
        void Work()
        {
            foreach (int at in offsets) *(uint*)(datagram + at) = session.ServerTime;
            session.Repeat(datagram, length);
            session.Tick();
        }
        EnbPortedClientSoundPart.Quiet = true;
        for (int i = 0; i < 500; i++) Work();
        EnbPortedClientSoundPart.Settle();
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        try { EnbAllocations.None(1000, Work); }
        finally { EnbPortedClientSoundPart.Quiet = false; }
        Assert.InRange((int)(heap->GetUsedBlocks() - blocks), -10, 10);
        Assert.Equal(1 + Ships + s_place.Length, session.Client.GameObjects.Count);
        EnbRetailHeap.FreeMemory(datagram);
        EnbRetailHeap.FreeMemory(frame);
        Leave(session, Ships);
        for (int i = 0; i < 50; i++) session.Tick();
        Assert.Equal(0, session.Client.GameObjects.Count);
    }
}
