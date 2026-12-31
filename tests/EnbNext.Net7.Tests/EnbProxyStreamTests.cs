using System.Buffers.Binary;
using System.Text;
using EnbNext.Net7.Gameplay;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>The records inside a server datagram, 00412AA0, 00410CC0, 00412700 and 00413550 of net7proxy.exe, with the frames the
/// proxy makes itself (00401DA0 .. 004032C0) and what it does later.</summary>
public sealed unsafe class EnbProxyStreamTests : IDisposable
{
    private const int Own = 0x01020304;
    private readonly EnbProxy _proxy;
    private readonly EnbClientLine* _line = EnbClientLine.Create(0);
    private readonly List<string> _sent = [];
    private readonly List<int> _requested = [];
    private uint _clock = 50000;
    private int _sequence;

    public EnbProxyStreamTests()
    {
        _proxy = Make(optimise: true, reorder: true);
    }

    public void Dispose()
    {
        _proxy.Dispose();
        EnbClientLine.Release(_line);
        EnbClientLine.Release(_line);
    }

    private EnbProxy Make(bool optimise, bool reorder)
    {
        var proxy = new EnbProxy(optimise, reorder, (from, port, datagram, length) => _sent.Add(port + ":" + Hex(datagram, length)), () => _clock)
        {
            Line = _line,
            ReRequest = _requested.Add,
        };
        proxy.Sector.Id = proxy.Control.Id = Own;
        proxy.Sector.Forwards = true;
        proxy.Sector.Port = 3600;
        _clock += 10000;
        return proxy;
    }

    private static string Hex(byte* at, int count) => Convert.ToHexString(new ReadOnlySpan<byte>(at, count));

    private static byte[] Record(ushort opcode, params byte[] body)
    {
        var record = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt16LittleEndian(record, (short)record.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(2), opcode);
        body.CopyTo(record, 4);
        return record;
    }

    private static byte[] Body(params object[] fields)
    {
        var body = new MemoryStream();
        using var to = new BinaryWriter(body);
        foreach (object field in fields)
            switch (field)
            {
                case int v: to.Write(v); break;
                case uint v: to.Write(v); break;
                case ushort v: to.Write(v); break;
                case byte v: to.Write(v); break;
                case float v: to.Write(v); break;
                case string v: to.Write((ushort)v.Length); to.Write(Encoding.ASCII.GetBytes(v)); break;
                default: throw new ArgumentException(field.GetType().Name);
            }
        return body.ToArray();
    }

    // The records as one datagram in order, through the cache and the step.
    private bool Read(params byte[][] records) => Read(_proxy, records);

    private bool Read(EnbProxy proxy, params byte[][] records)
    {
        byte[] body = [.. records.SelectMany(static record => record)];
        var datagram = new byte[12 + body.Length];
        BinaryPrimitives.WriteInt16LittleEndian(datagram, (short)datagram.Length);
        BinaryPrimitives.WriteInt32LittleEndian(datagram.AsSpan(8), _sequence);
        body.CopyTo(datagram, 12);
        int before = _requested.Count;
        fixed (byte* at = datagram) proxy.Arrive(proxy.Sector, at, datagram.Length, 0);
        if (proxy.Reorder) proxy.Step();
        bool good = _requested.Count == before;
        if (good) _sequence++;
        return good;
    }

    private List<(int Opcode, string Body)> Received()
    {
        var frames = new List<(int, string)>();
        byte[] bytes = new byte[300000];
        int count;
        fixed (byte* at = bytes) count = Math.Max(0, _line->Read(at, bytes.Length));
        for (int i = 0; i < count;)
        {
            int length = BitConverter.ToInt16(bytes, i);
            frames.Add((BitConverter.ToUInt16(bytes, i + 2), Convert.ToHexString(bytes, i + 4, length - 4)));
            i += length;
        }
        return frames;
    }

    private int[] Opcodes() => [.. Received().Select(static frame => frame.Opcode)];

    [Fact]
    public void RecordsBecomeFramesInTheirOrder()
    {
        Assert.True(Read(Record(0x08, 1, 2, 3), Record(0x1E), Record(0xFE, 9)));
        Assert.Equal([(0x08, "010203"), (0x1E, ""), (0xFE, "09")], Received());
    }

    [Theory]
    [InlineData(0xFF)]
    [InlineData(0x00)]
    [InlineData(0x2015)]
    [InlineData(0x202C)]
    [InlineData(0x9000)]
    public void AnUnknownOpcodeThrowsAwayWhatIsCollectedAndTheDatagramIsAskedForAgain(int opcode)
    {
        // Before the login is complete each frame goes out at once, so the first ones come twice.
        Assert.False(Read(Record(0x08, 1), Record((ushort)opcode, 2), Record(0x08, 3)));
        Assert.Equal([0x08], Opcodes());
        Assert.StartsWith("3600:1000" + "2220", Assert.Single(_sent));
        _proxy.Control.LoginComplete = true;
        _proxy.Sector.BadOnce = false;
        Assert.False(Read(Record(0x08, 1), Record((ushort)opcode, 2)));
        Assert.Empty(Received());
        Assert.Single(_sent);                   // 0x2022 is the login's only
    }

    [Fact]
    public void WhatIsCollectedGoesOutWhenItIsMoreThan5000Bytes()
    {
        _proxy.Control.LoginComplete = true;
        byte[] thousand = Record(0x08, new byte[996]);
        Assert.False(Read(thousand, thousand, thousand, thousand, thousand, Record(0xFF)));
        Assert.Empty(Received());               // exactly 5000 still waits
        _proxy.Sector.BadOnce = false;
        Assert.False(Read(thousand, thousand, thousand, thousand, thousand, Record(0x1E), thousand, Record(0xFF)));
        Assert.Equal([0x08, 0x08, 0x08, 0x08, 0x08, 0x1E], Opcodes());
    }

    [Theory]
    [InlineData(new byte[] { 0, 0, 8, 0 })]             // 0: the proxy never gets past it
    [InlineData(new byte[] { 3, 0, 8, 0, 0 })]
    [InlineData(new byte[] { 9, 0, 8, 0, 1, 2, 3, 4 })] // one byte more than there is
    [InlineData(new byte[] { 4, 0, 8 })]                // no whole header
    public void ABadLengthMakesABadDatagram(byte[] tail)
    {
        _proxy.Control.LoginComplete = true;
        Assert.False(Read(Record(0x08, 1), tail));
        Assert.Empty(Received());
    }

    [Fact]
    public void ANegativeLengthEndsAGoodDatagram()
    {
        _proxy.Control.LoginComplete = true;
        Assert.True(Read(Record(0x08, 1), [0xFF, 0xFF, 8, 0], Record(0x08, 2)));
        Assert.Equal([(0x08, "01")], Received());
        Assert.Empty(_sent);
        _proxy.Control.LoginComplete = false;
        Assert.True(Read([0x00, 0x80, 8, 0]));
        Assert.Single(_sent);                   // 0x2022
    }

    [Fact]
    public void AShortAuxFrameIsSwallowed()
    {
        Assert.True(Read(Record(0x1B, 1, 2, 3), Record(0x1B, 1, 2, 3, 4), Record(0x1B)));
        Assert.Equal([(0x1B, "01020304")], Received());
    }

    [Fact]
    public void AShutdownGivesTheClient0x0003AndEndsTheProxyASecondLater()
    {
        Assert.True(Read(Record(0x08, 1), Record(0x100A), Record(0x08, 2)));
        Assert.Equal([(0x08, "01"), (0x03, "04030201")], Received());
        Assert.True(_proxy.Closing);
        Assert.True(Read(Record(0x08, 3)));
        Assert.Empty(Received());
        Assert.Equal(1000, _proxy.RunDueJobs());
        _clock += 999;
        Assert.Equal(1, _proxy.RunDueJobs());
        Assert.False(_proxy.Quit);
        _clock++;
        Assert.Equal(-1, _proxy.RunDueJobs());
        Assert.True(_proxy.Quit);
    }

    [Fact]
    public void TheFirstClientTimeAfterAHandoffIsTheOneSaved()
    {
        _proxy.Sector.ClientTime = 0x11223344;
        Assert.True(Read(Record(0x34, Body(1, 2)), Record(0x34, Body(1, 2))));
        Assert.Equal([(0x34, "4433221102000000"), (0x34, "0100000002000000")], Received());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandoffStopsForwardingAndForgetsThePacketsUnlessInATransition(bool transition)
    {
        for (int i = 0; i < 20; i++) Read(Record(0x08, 1));
        Received();
        *_proxy.Sector.Created.At(5) = 1;
        _proxy.Control.Forwards = true;
        _proxy.Sector.Transition = transition;
        byte[] body = [.. Enumerable.Range(1, 200).Select(static i => (byte)i)];
        Assert.True(Read(Record(0x3A, body)));
        Assert.Equal((0x3A, Convert.ToHexString(body)), Assert.Single(Received()));
        Assert.False(_proxy.Sector.Forwards || _proxy.Control.Forwards);
        Assert.True(_proxy.Sector.HandoffSeen);
        Assert.Equal(0, *_proxy.Sector.Created.At(5));
        Assert.Equal(Convert.ToHexString(body.AsSpan(0, 0xC0)), Hex(_proxy.Sector.Handoff, 0xC0));
        Assert.Equal(transition ? 21 : 0, _proxy.Sector.Cursor);
        Assert.Equal(transition ? EnbProxy.Processed : 0, *_proxy.Sector.Packets.At(3));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]              // what is collected waits for the end of the datagram then
    public void ALogoffClearsTheAvatarsIdOnBothClientsAndEndsTheLineBehindIt(bool complete)
    {
        _proxy.Control.Forwards = true;
        _proxy.Control.LoginComplete = complete;
        Assert.True(Read(Record(0x08, 1), Record(0xBA), Record(0x08, 2), Record(0xFF)));
        Assert.True(_proxy.Line == null);
        Assert.False(_line->IsOpen);
        Assert.Equal([(0x08, "01"), (0xBA, "")], Received());
        byte one;
        Assert.Equal(0, _line->Read(&one, 1));                  // closed, not only empty
        Assert.False(_proxy.Sector.Forwards || _proxy.Control.Forwards);
        Assert.Equal((0, 0), (_proxy.Sector.Id, _proxy.Control.Id));
        // A second one, and whatever comes late: nothing.
        _proxy.Sector.Id = _proxy.Control.Id = Own;             // without them nothing would come as far as the line
        _proxy.Sector.Forwards = true;
        Assert.True(Read(Record(0xBA), Record(0x08, 3)));
        Direct(0xBA);
        Direct(0x08, 4);
        Assert.Empty(Received());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]              // inside a 0x2010
    public void ALogoffAsADatagramOfItsOwnEndsTheLineToo(bool wrapped)
    {
        _proxy.Control.Forwards = true;
        if (wrapped) Direct(0x2010, Record(0xBA));
        else Direct(0xBA);
        Direct(0x08, 1);
        Assert.Equal([0xBA], Opcodes());
        Assert.Equal((true, false), (_proxy.Line == null, _line->IsOpen));
        Assert.Equal(wrapped, _proxy.Control.Forwards);         // the proxy does not look into a 0x2010
    }

    [Fact]
    public void TheNextLineAfterALogoffIsUsedAsTheFirst()
    {
        Assert.True(Read(Record(0xBA)));
        var next = EnbClientLine.Create(0);
        _proxy.Line = next;
        _proxy.Sector.Id = _proxy.Control.Id = Own;             // the login's
        _proxy.Sector.Forwards = true;
        Assert.True(Read(Record(0x08, 1)));
        byte* frame = stackalloc byte[16];
        Assert.Equal((5, true), (next->Read(frame, 16), next->IsOpen));
        Assert.Equal([0xBA], Opcodes());
        EnbClientLine.Release(next);
        EnbClientLine.Release(next);
    }

    // A datagram that is one frame, or one of the proxy's own.
    private void Direct(ushort opcode, params byte[] body)
    {
        var datagram = new byte[12 + body.Length];
        BinaryPrimitives.WriteInt16LittleEndian(datagram, (short)datagram.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(datagram.AsSpan(2), opcode);
        body.CopyTo(datagram, 12);
        fixed (byte* at = datagram) _proxy.Receive(_proxy.Sector, at, datagram.Length, _proxy.Sector.ServerAddress);
    }

    [Fact]
    public void AnObjectMadeTwiceIsRemovedFirst()
    {
        _proxy.Control.LoginComplete = true;
        byte[] create = Record(0x04, Body(77, 1));
        Assert.True(Read(create, Record(0x08, 1), create));
        // The 0x0007 goes out at once, before the frames that wait for the end of the datagram.
        Assert.Equal([(0x07, "4D000000"), (0x04, "4D00000001000000"), (0x08, "01"), (0x04, "4D00000001000000")], Received());
        Assert.True(Read(Record(0x07, Body(77)), create));
        Assert.Equal([0x07, 0x04], Opcodes());
        Assert.True(Read(Record(0x04, 77)));                    // too short to have an id
        Assert.Equal([0x04], Opcodes());
        using var plain = Make(optimise: false, reorder: true);
        _sequence = 0;
        Read(plain, create, create);
        Assert.Equal([0x04, 0x04], Opcodes());
    }

    [Fact]
    public void ALoginStageIsConfirmed()
    {
        Assert.True(Read(Record(0x2020, Body(6))));
        Assert.Equal("3600:10002120" + "04030201" + "00000000" + "06000000", Assert.Single(_sent));
        Assert.Empty(Received());
        _proxy.Sector.Forwards = false;
        _proxy.Sector.Transition = true;
        Assert.True(Read(Record(0x2020, Body(9))));
        Assert.Single(_sent);
    }

    [Theory]
    [InlineData(0x2012, 20)]
    [InlineData(0x2013, 42)]
    [InlineData(0x2014, 42)]
    [InlineData(0x2018, 61)]
    [InlineData(0x2019, 46)]
    [InlineData(0x2020, 4)]
    [InlineData(0x2025, 4)]
    [InlineData(0x202A, 36)]
    public void ATranslatedRecordThatIsTooShortMakesABadDatagram(int opcode, int needed)
    {
        // With no name (or a name of two characters less), the smallest whole record.
        int whole = opcode is 0x2013 or 0x2014 ? 40 : opcode == 0x2018 ? 4 + 1 + 2 + 16 + 2 + 28 + 4 + 1 + 2 : opcode == 0x2019 ? 4 + 2 + 12 + 28 + 2 : needed;
        Assert.False(Read(Record((ushort)opcode, new byte[whole - 1])));
        _proxy.Sector.BadOnce = false;
        Assert.True(Read(Record((ushort)opcode, new byte[whole])));
    }

    [Fact]
    public void AProspectIsAnEffectWithoutAnEndAndForThePlayerASkillAndAMessage()
    {
        _proxy.Control.LoginComplete = true;
        byte[] body = Body(5, 6, 7, 0x0A0B0C0D, 1500);
        Assert.True(Read(Record(0x08, 1), Record(0x2012, body), Record(0x08, 2)));
        Assert.Equal([(0x08, "01"), (0x0B, "0300" + "05000000" + "06000000" + "BF00" + "00" + "07000000" + "0D0C0B0A"), (0x08, "02")], Received());
        Assert.Equal(1500, _proxy.RunDueJobs());
        _clock += 1500;
        _proxy.RunDueJobs();
        Assert.Equal([(0x0F, "07000000")], Received());
        Assert.True(Read(Record(0x2012, Body(Own, 6, 8, 0, -5))));
        var frames = Received();
        Assert.Equal((0x1B, "00000000" + "15000001" + "00000059" + "0B00" + "00" + "00000000" + "0000000000000000"), frames[0]);
        Assert.Equal((0x1D, "1C00" + "00" + Convert.ToHexString("Prospect ability activated.\0"u8)), frames[1]);
        string now = Convert.ToHexString(BitConverter.GetBytes(_clock - 50000));        // no time: the proxy's own
        Assert.Equal((0x0B, "0300" + "04030201" + "06000000" + "BF00" + "00" + "08000000" + now), frames[2]);
        Assert.Equal(200, _proxy.RunDueJobs());
    }

    private static byte[] Tractor(int source) =>
        Body(source, 0x11223344, 9, (ushort)0x55, 0x01010101, "ore", 2500, 1.5f, 1f, 2f, 3f);

    [Theory]
    [InlineData(0x2013, false, new[] { 0x04, 0x0B, 0x89, 0x1B, 0x46 })]
    [InlineData(0x2013, true, new[] { 0x1B, 0x92, 0x04, 0x92, 0x0B, 0x89, 0x1B, 0x46 })]
    [InlineData(0x2014, false, new[] { 0x04, 0x0B, 0x89, 0x46, 0x1B })]
    [InlineData(0x2014, true, new[] { 0x04, 0x92, 0x0B, 0x89, 0x46, 0x1B, 0x92 })]
    public void ATractorBeamIsAnItemOnItsWay(int opcode, bool own, int[] order)
    {
        Assert.True(Read(Record((ushort)opcode, Tractor(own ? Own : 5))));
        var frames = Received();
        Assert.Equal(order, frames.Select(static frame => frame.Opcode));
        string source = own ? "04030201" : "05000000";
        Assert.Equal("44332211" + "0000803F" + "5500" + "04" + "00000000" + "00000000" + "00000000", frames.Single(static f => f.Opcode == 0x04).Body);
        // The name has no 0 behind it: the effect's id follows at once.
        Assert.Equal("0700" + source + "44332211" + "0200" + "54524143544F52" + "09000000" + "01010101" + "C409", frames.Single(static f => f.Opcode == 0x0B).Body);
        Assert.Equal("11223344" + "02000000" + "00", frames.Single(static f => f.Opcode == 0x89).Body);
        Assert.Equal("44332211" + "0700" + "0112" + "0300" + "6F7265", frames.Last(static f => f.Opcode == 0x1B).Body);
        Assert.Equal("44332211" + "01010101" + "0000803F" + "00000040" + "00004040" + "0000803F" + new string('0', 48) + "CDCC1C41" + "0000C03F" + source + "09000000",
            frames.Single(static f => f.Opcode == 0x46).Body);
        foreach (var camera in frames.Where(static f => f.Opcode == 0x92)) Assert.Equal("00000003" + "11223344", camera.Body);
        if (opcode == 0x2013 && own)
            Assert.Equal("00000000" + "1D000002" + "00000015" + "0C000000" + "010000F5" + "0C000000" + "01000000" + "00000000" + "000000", frames[0].Body);
        Assert.Equal(2500, _proxy.RunDueJobs());
        _clock += 2500;
        _proxy.RunDueJobs();
        Assert.Equal([(0x07, "44332211")], Received());
    }

    [Theory]
    [InlineData(118, true)]
    [InlineData(119, false)]        // does not fit 004020D0's buffer
    [InlineData(128, false)]        // nor the first one
    public void ATractorBeamsNameHasARoom(int length, bool fits)
    {
        byte[] body = Body(5, 6, 9, (ushort)1, 1, new string('x', length), 1, 1f, 1f, 2f, 3f);
        Assert.Equal(fits, Read(Record(0x2013, body)));
    }

    [Fact]
    public void AShortCreateBecomesFourFramesAndForANavigationPointFive()
    {
        _proxy.Control.LoginComplete = true;
        byte[] body = Body(0x11223344, (byte)0x25, (ushort)0x66, 2f, 0.5f, 0.25f, 0.125f, (byte)3, (byte)0xEE, 1f, 2f, 3f, 0f, 0f, 0f, 1f, 8f, (byte)0xB5, "nav");
        Assert.True(Read(Record(0x2018, body)));
        Assert.Equal(
        [
            (0x04, "44332211" + "00000040" + "6600" + "25" + "0000003F" + "0000803E" + "0000003E"),
            (0x89, "11223344" + "03000000" + "00"),
            (0x40, "44332211" + "0000803F" + "00000040" + "00004040" + "00000000" + "00000000" + "00000000" + "0000803F"),
            (0x1B, "44332211" + "0C00" + "0172" + "0300" + "6E6176" + "01" + "00000041"),
            (0x99, "44332211" + "00000041" + "01" + "05000000" + "00"),
        ], Received());
        body[4] = 0x0C;                         // another type: no signature
        body[^6] = 0x40;                        // the flags: no navigation frame
        Assert.True(Read(Record(0x2018, body)));
        Assert.Equal((0x1B, "44332211" + "0700" + "0112" + "0300" + "6E6176"), Received()[3]);
    }

    [Fact]
    public void AShortNavigationCreateHasItsTypeAndRelationFixed()
    {
        byte[] body = Body(0x11223344, (ushort)0x66, 2f, 0.5f, 0.25f, 1f, 2f, 3f, 0f, 0f, 0f, 1f, "n");
        Assert.True(Read(Record(0x2019, body)));
        Assert.Equal(
        [
            (0x04, "44332211" + "00000040" + "6600" + "26" + "0000003F" + "0000803E" + "00000000"),
            (0x89, "11223344" + "02000000" + "00"),
            (0x40, "44332211" + "0000803F" + "00000040" + "00004040" + "00000000" + "00000000" + "00000000" + "0000803F"),
            (0x1B, "44332211" + "0500" + "0112" + "0100" + "6E"),
        ], Received());
    }

    [Fact]
    public void AWarpsEndIsAPositionHalfASecondLater()
    {
        Assert.True(Read(Record(0x202A, Body(1f, 2f, 3f, 4f, 5f, 6f, 7f, 0x55, 0x66))));
        Assert.Empty(Received());
        Assert.Equal(500, _proxy.RunDueJobs());
        _clock += 500;
        _proxy.RunDueJobs();
        Assert.Equal([(0x3E, "0301" + "04030201" + "66000000" + "0000803F" + "00000040" + "00004040" + "00008040" + "0000A040" + "0000C040" + "0000E040"
            + "55000000" + "00000000" + "00000000" + "64000000")], Received());
    }

    [Fact]
    public void GateCachingNeedsTheSwitchAndTheServersWord()
    {
        Assert.True(Read(Record(0x202D), Record(0x202B)));
        Assert.False(_proxy.Sector.Transition || _proxy.GateCaching);
        Assert.True(Read(Record(0x202E), Record(0x202D)));
        Assert.True(_proxy.GateCaching && _proxy.Sector.Transition && _proxy.Sector.Armed);
        Assert.Empty(Received());
        using var plain = Make(optimise: true, reorder: false);
        _sequence = 0;
        Assert.True(Read(plain, Record(0x202E), Record(0x202D)));
        Assert.False(plain.GateCaching || plain.Sector.Transition);
    }

    [Fact]
    public void TheGalaxyMapsFileIsSentAsItIsAndAtOnce()
    {
        _proxy.Control.LoginComplete = true;
        Assert.True(Read(Record(0x2011)));
        Assert.Empty(Received());               // no file
        _proxy.SetGalaxyMap([.. Record(0x97, 1, 2), .. Record(0x97, 3)]);
        Assert.True(Read(Record(0x08, 1), Record(0x2011)));
        Assert.Equal([(0x97, "0102"), (0x97, "03"), (0x08, "01")], Received());
        _proxy.SetGalaxyMap(new byte[0x20000]);
        Assert.True(Read(Record(0x2011)));
        Assert.Empty(Received());
    }

    [Fact]
    public void AnItemsTextComesFromTheLocalFile()
    {
        static byte[] Encode(byte[] plain)
        {
            var encoded = new byte[plain.Length];
            for (int i = 0; i < plain.Length; i++) encoded[^(i + 1)] = (byte)(plain[i] - i - 0x6A);
            return encoded;
        }

        // Two records: 5 with three bytes, 6 with one more than fits the proxy's buffer.
        _proxy.CData = Net7CDataCatalog.Decode(
        [
            .. Encode(BitConverter.GetBytes(3 + 0x7FD)), .. Encode([7, 8, 9]), .. Encode(new byte[0x7FD]),
            .. Encode(BitConverter.GetBytes(2)), .. Encode(Body(5, 0)), .. Encode(Body(6, 3)),
        ]);
        _proxy.Control.LoginComplete = true;
        Assert.True(Read(Record(0x08, 1), Record(0x2025, Body(5)), Record(0x2025, Body(6)), Record(0x2025, Body(4))));
        Assert.Equal([(0x08, "01"), (0x25, "070809")], Received());
    }

    [Fact]
    public void ASplitRecordLongerThanItsFirstDatagramIsWhole()
    {
        byte[] record = Record(0x1B, [.. Enumerable.Range(0, 3000).Select(static i => (byte)(i * 3))]);
        void Send(int sequence, byte[] part, byte variant)
        {
            var datagram = new byte[12 + part.Length];
            BinaryPrimitives.WriteInt16LittleEndian(datagram, (short)datagram.Length);
            BinaryPrimitives.WriteInt32LittleEndian(datagram.AsSpan(8), sequence);
            part.CopyTo(datagram, 12);
            fixed (byte* at = datagram) _proxy.Arrive(_proxy.Sector, at, datagram.Length, variant);
        }
        Send(0, record[..1400], 0);
        Send(1, record[1400..2800], 1);
        Send(2, record[2800..], 1);
        while (_proxy.Step()) { }
        Assert.Equal([(0x1B, Convert.ToHexString(record.AsSpan(4)))], Received());
    }

    [Fact]
    public void WithoutAClientNothingIsReadAndTheDatagramIsGood()
    {
        _proxy.Line = null;
        Assert.True(Read(Record(0x3A), Record(0xFF)));
        Assert.True(_proxy.Sector.Forwards);
    }

    [Fact]
    public void JobsRunInTheOrderOfTheirTimesAndThenTheirMaking()
    {
        Assert.True(Read(Record(0x2012, Body(5, 6, 1, 1, 900)), Record(0x2012, Body(5, 6, 2, 1, 300)), Record(0x2012, Body(5, 6, 3, 1, 900))));
        Received();
        _clock += 1000;
        _proxy.RunDueJobs();
        Assert.Equal(["02000000", "01000000", "03000000"], Received().Select(static frame => frame.Body));
    }

    [Theory]
    [InlineData(0x2012)]
    [InlineData(0x2013)]
    [InlineData(0x202A)]
    public void WhatWaitsForTheOldSectorEndsWithTheHandoff(int opcode)
    {
        byte[] body = opcode switch { 0x2012 => Body(5, 6, 7, 1, 900), 0x2013 => Tractor(5), _ => Body(1f, 2f, 3f, 4f, 5f, 6f, 7f, 0x55, 0x66) };
        Assert.True(Read(Record((ushort)opcode, body)));
        Assert.InRange(_proxy.RunDueJobs(), 1, 5000);
        Assert.True(Read(Record(0x3A, new byte[16])));
        Received();
        Assert.Equal(-1, _proxy.RunDueJobs());
        _clock += 5000;
        _proxy.RunDueJobs();
        Assert.Empty(Received());
    }

    // A datagram of its own, so that no job is at work when it comes.
    private void HandoffFromOutside()
    {
        byte[] datagram = [28, 0, 0x3A, 0, .. new byte[24]];
        fixed (byte* at = datagram) _proxy.Receive(_proxy.Sector, at, datagram.Length, 0);
        Assert.False(_proxy.Sector.Forwards);
    }

    private void LogIn()
    {
        fixed (byte* login = new byte[0x44]) _proxy.FromClient(0x02, login, 0x44);
    }

    [Fact]
    public void TheOrderedStepAndTheHeartbeatAreNoSectors()
    {
        _proxy.StartWorkers();
        LogIn();
        for (int i = 0; i < 20; i++) { _clock += 50; _proxy.RunDueJobs(); }
        HandoffFromOutside();
        LogIn();
        _sent.Clear();
        Received();
        byte[] first = [20, 0, 0x16, 0x20, 0, 0, 0, 0, 0, 0, 0, 0, .. Record(0x08, Body(5))];
        fixed (byte* at = first) _proxy.Receive(_proxy.Sector, at, first.Length, 0);
        for (int i = 0; i < 800; i++) { _clock += 50; _proxy.RunDueJobs(); }
        Assert.Equal([(0x08, "05000000")], Received());
        Assert.Contains(_sent, static datagram => datagram.Contains(":0C000530"));
    }

    [Fact]
    public void TheEndOfTheProxyPartComesAfterAHandoffToo()
    {
        Assert.True(Read(Record(0x100A, Body(Own))));
        HandoffFromOutside();
        Assert.Equal(1000, _proxy.RunDueJobs());
        _clock += 1000;
        _proxy.RunDueJobs();
        Assert.True(_proxy.Quit);
    }

    [Fact]
    public void TheWorkerThreadWakesForANewJobAndEndsWithTheProxy()
    {
        var proxy = new EnbProxy(true, true, (_, _, _, _) => { }) { Line = _line };
        proxy.Sector.Forwards = true;
        proxy.Start();
        proxy.Start();                          // a second time does nothing
        _sequence = 0;
        Read(proxy, Record(0x2012, Body(5, 6, 1, 1, 200)));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var seen = new List<int>();
        while (!seen.Contains(0x0F) && clock.ElapsedMilliseconds < 20000) { seen.AddRange(Opcodes()); Thread.Sleep(5); }
        Assert.Contains(0x0F, seen);
        clock.Restart();
        proxy.Dispose();                        // waits for the thread, which has nothing to do
        Assert.InRange(clock.ElapsedMilliseconds, 0, 20000);
        Assert.True(proxy.Quit);
        proxy.Dispose();
    }

    [Fact]
    public void AHandoffShorterThanTheLastLeavesNothingOfIt()
    {
        Assert.True(Read(Record(0x3A, [.. Enumerable.Repeat((byte)7, 0xC0)])));
        _proxy.Sector.Forwards = true;
        _sequence = 0;
        Assert.True(Read(Record(0x3A, 1, 2)));
        Assert.Equal("0102" + new string('0', 2 * 0xC0 - 4), Hex(_proxy.Sector.Handoff, 0xC0));
    }

    [Fact]
    public void ASignallingNaNInATranslatedRecordComesOutQuiet()
    {
        byte[] body = Body(1, (byte)4, (ushort)5, 0x7F800001, unchecked((int)0xFF812345), 0, 0, (byte)1, (byte)0, 0, 0, 0, 0, 0, 0, 0, 0, (byte)0, "");
        Assert.True(Read(Record(0x2018, body)));
        Assert.Equal("01000000" + "0100C07F" + "0500" + "04" + "4523C1FF" + "00000000" + "00000000", Received()[0].Body);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0x1FFFF, true)]
    [InlineData(0x20000, false)]
    public void TheGalaxyMapsFileHasALargestSize(int size, bool sent)
    {
        _proxy.SetGalaxyMap(new byte[size]);
        Assert.True(Read(Record(0x2011)));
        byte* sink = (byte*)System.Runtime.InteropServices.NativeMemory.Alloc(0x20000);
        int count = 0;
        for (int n; (n = _line->Read(sink, 0x20000)) > 0;) count += n;
        System.Runtime.InteropServices.NativeMemory.Free(sink);
        Assert.Equal(sent ? size : 0, count);
    }

    [Fact]
    public void ADurationIsLookedAtWith32BitsAndWrittenWith16()
    {
        Assert.True(Read(Record(0x2013, Body(5, 6, 9, (ushort)1, 1, "", 0x10000, 1f, 1f, 2f, 3f))));
        string body = Received().Single(static frame => frame.Opcode == 0x0B).Body;
        Assert.StartsWith("0700", body);
        Assert.EndsWith("0000", body);
        Assert.True(Read(Record(0x2013, Body(5, 6, 9, (ushort)1, 1, "", 0, 1f, 1f, 2f, 3f))));
        Assert.StartsWith("0300", Received().Single(static frame => frame.Opcode == 0x0B).Body);
    }

    [Fact]
    public void EveryWaitingWorkerWakesForANewJob()
    {
        // 200 proxy parts at once, each with a thread that waits without an end until the job is made.
        var burn = new CancellationTokenSource();
        var load = Enumerable.Range(0, Environment.ProcessorCount).Select(_ => new Thread(() => { while (!burn.IsCancellationRequested) Thread.SpinWait(1000); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToArray();
        foreach (var thread in load) thread.Start();
        var all = new EnbProxy[200];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = new EnbProxy(true, false, static (_, _, _, _) => { }) { Line = _line };
            all[i].Sector.Forwards = true;
            all[i].Start();
        }
        foreach (var proxy in all)
        {
            _sequence = 0;
            Read(proxy, Record(0x100A));        // the end a second later
        }
        bool ended = SpinWait.SpinUntil(() => all.All(static proxy => proxy.Quit), 60000);
        burn.Cancel();
        foreach (var proxy in all) proxy.Dispose();
        Assert.True(ended);
    }

    [Fact]
    public void ADatagramMakesNothingOnTheGcHeap()
    {
        _proxy.Control.LoginComplete = true;
        byte[] body = [.. Record(0x08, new byte[40]), .. Record(0x04, Body(1, 2)), .. Record(0x2012, Body(5, 6, 7, 8, 200)), .. Record(0x2013, Tractor(Own))];
        var datagram = new byte[12 + body.Length];
        BinaryPrimitives.WriteInt16LittleEndian(datagram, (short)datagram.Length);
        body.CopyTo(datagram, 12);
        byte* sink = stackalloc byte[4096];
        fixed (byte* at = datagram)
        {
            Round(at, datagram.Length, sink, 0, 60);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Round(at, datagram.Length, sink, 60, 1000);
            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        }
        Assert.Equal(1000, _proxy.Sector.Cursor);
    }

    private void Round(byte* datagram, int length, byte* sink, int from, int to)
    {
        for (int i = from; i < to; i++)
        {
            *(int*)(datagram + 8) = i;
            _proxy.Arrive(_proxy.Sector, datagram, length, 0);
            _proxy.Step();
            _clock += 250;
            _proxy.RunDueJobs();
            while (_line->Read(sink, 4096) > 0) { }
        }
    }
}
