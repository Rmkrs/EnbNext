using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.LocalData;
using EnbNext.Net7.Protocol;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The client's galaxy (galaxy_map_client.cpp) and what it sends.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGalaxyMapClientTests : IDisposable
{
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly List<string> _texts = [];
    private readonly IEnbFileFactory? _filesBefore = EnbClientGameObject.Files;
    private readonly EnbPacketTestClient _client;
    private readonly EnbGalaxyMapClient* _map = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();

    public EnbGalaxyMapClientTests()
    {
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder")); // for its splines
        _client = new EnbPacketTestClient();
        EnbRetailReport.DiagnosticManager = (_, _, file, line, _, argument) =>
        {
            if (argument.Text is { } text) _texts.Add(Encoding.ASCII.GetString(text));
            else if (file != 0x00B73424) _lines.Add(line); // the byte buffer tells of a read past its end by itself
        };
        _text.Files.AddBytes("galaxy_map_c.ini", "[GalaxyMap]\r\nSize=70\r\nSystemPosScale=2.5\r\nSectorPosScale=0.5\r\nGalaxyShiftX=-3\r\n"u8.ToArray());
        EnbGalaxyMapClient.Construct(_map, false);
    }

    public void Dispose()
    {
        EnbGalaxyMapClient.Destruct(_map);
        EnbRetailHeap.FreeMemory(_map);
        _client.Dispose();
        EnbClientGameObject.Files = _filesBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        _text.Dispose();
    }

    private static byte[] Bytes(params object[] parts)
    {
        var to = new MemoryStream();
        foreach (object part in parts)
            to.Write(part switch
            {
                int i => BitConverter.GetBytes(i),
                uint u => BitConverter.GetBytes(u),
                float f => BitConverter.GetBytes(f),
                string s => Encoding.Latin1.GetBytes(s + "\0"),
                byte[] b => b,
                _ => throw new ArgumentException(part.ToString()),
            });
        return to.ToArray();
    }

    private void Apply(int type, byte[] body, bool hasClient = true)
    {
        fixed (byte* data = body)
        {
            byte nothing = 0;
            EnbByteBuffer buffer = default;
            buffer.ConstructView(body.Length == 0 ? &nothing : data, body.Length, 0x400, false);
            EnbGalaxyMapClient.Apply(_map, hasClient ? _client : null, type, &buffer);
            if (type == 3) Assert.Equal(buffer.Length, buffer.Position); // all of it is taken
            buffer.Destruct();
        }
    }

    private void Place(int count) => Apply(4, Bytes(0x1234, "Sol", "Luna", "Orbit", count));
    private static string Text(ref EnbHeapString text) => Encoding.Latin1.GetString(text.Span);

    [Fact]
    public void TheLayoutComesFromItsFile()
    {
        Assert.Equal((70, 2.5f, 0.5f, new Vector2(-3f, 0f), false, 0, 0),
            (_map->Size84, _map->SystemScale88, _map->SectorScale8C, _map->Shift90, _map->ShowsAll98, _map->Version78, _map->Place7C));
        Assert.Equal(new Vector3(22f, 50f, 7f), EnbGalaxyMapClient.PlaceOfSystem(_map, new Vector3(10f, 20f, 7f)));
        Assert.Equal(new Vector3(5f, 10f, 7f), EnbGalaxyMapClient.PlaceOfSector(_map, new Vector3(10f, 20f, 7f)));
    }

    [Fact]
    public void AHundredGalaxiesLeaveNothingBehind()
    {
        _text.Files.AddBytes("galaxy_map_c.ini", "[Other]\r\n"u8.ToArray());
        uint before = 0;
        for (int round = 0; round < 101; round++)
        {
            EnbGalaxyMapClient.Destruct(_map);
            EnbGalaxyMapClient.Construct(_map, true);
            Assert.Equal((100, 1f, 1f, Vector2.Zero, true), (_map->Size84, _map->SystemScale88, _map->SectorScale8C, _map->Shift90, _map->ShowsAll98)); // the file has none of it
            Place(20);
            Apply(5, Bytes(0, 100u, "Sol", 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0));
            Apply(3, [1, 2, 3]);
            Apply(3, [1]);
            Place(20);
            EnbGalaxyMapClient.ToggleShowsAll(_map, _client, 1);
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 0) before = used;
            else Assert.Equal(before, used);
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void ThePlaceIsAnsweredWithWhatTheClientHas()
    {
        Place(20);
        Assert.Equal(("Sol", "Luna", "Orbit", 1, 1, 20), (Text(ref _map->System9C), Text(ref _map->SectorAC), Text(ref _map->PlaceBC), _map->Version78, _map->Place7C, _map->Data.MaxDataObjects74));
        Assert.Equal(0x98, EnbPacketTestClient.Sent[^1].Opcode);
        Assert.Equal(Bytes(0, 7, 3, new byte[3], 0x1234, new byte[1]), EnbPacketTestClient.Sent[^1].Body);

        Apply(5, Bytes(0, 100u, "Sol", 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0));
        foreach (int type in new[] { 6, 7, 8, 11 }) Apply(type, Bytes(type, (uint)type, 100u, "S", type, 0f, 0f, 0f));
        Apply(9, Bytes(17, 6u, 7u));
        Assert.Equal((7, 1, 4, 1), (_map->Version78, _map->Data.Systems14.Count, _map->Data.Sectors2C.Count, _map->Data.Gates44.Count));
        Place(20);
        Assert.Equal((1, 2), (_map->Version78, _map->Place7C));
        Assert.Equal(Bytes(0, 7, 3, new byte[] { 0b1100_0001, 0b0000_1001, 0b10 }, 0x1234, new byte[1]), EnbPacketTestClient.Sent[^1].Body);

        Apply(2, Bytes(6, 17));
        Assert.Equal((2, 3, 0), (_map->Version78, _map->Data.Sectors2C.Count, _map->Data.Gates44.Count));
        Assert.Empty(_lines);
        Assert.Empty(_texts);
        Apply(10, []);
        Assert.Equal([0x957], _lines);
    }

    [Fact]
    public void WhichSectorsAreKnown()
    {
        Place(20);
        Apply(6, Bytes(3, 1u, 100u, "A", 6, 0f, 0f, 0f));
        Apply(6, Bytes(4, 2u, 100u, "B", 6, 0f, 0f, 0f));
        Apply(6, Bytes(8, 3u, 100u, "C", 6, 0f, 0f, 0f));
        bool Knows(uint hash) => EnbGalaxyMapClient.Knows(_map, (EnbGalaxyMapSector*)_map->Data.Sectors2C.Find(hash)->Value);
        Assert.False(Knows(1));
        Apply(3, [0b0000_1000]);
        Assert.Equal((true, false, false), (Knows(1), Knows(2), Knows(3))); // the third has no bit there
        Apply(3, [0b0001_0000, 1]);
        Assert.Equal((false, true, true), (Knows(1), Knows(2), Knows(3)));
        Assert.Equal(6, _map->Version78);
        Assert.Empty(_lines);
        Assert.False(EnbGalaxyMapClient.Knows(_map, null));
        Apply(3, []);
        Assert.False(Knows(1));
        Assert.Equal(0xC6, _lines[0]);
        Assert.Contains(0x1C, _lines);
    }

    [Fact]
    public void WhatComesBeforeThePlaceIsTold()
    {
        Apply(5, Bytes(0, 100u, "Sol", 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0));
        Assert.Equal((new[] { 0x62, 0x8B }, 1), (_lines.ToArray(), _map->Version78), (a, b) => a.Item1.SequenceEqual(b.Item1) && a.Item2 == b.Item2);
        foreach (var (type, line, body) in new[] { (6, 0x95, Bytes(1, 6u, 100u, "S", 6, 0f, 0f, 0f)), (9, 0x9F, Bytes(2, 6u, 7u)), (2, 0xAC, Bytes()), (3, 0xBD, new byte[] { 1 }) })
        {
            _map->Version78 = 0;
            _lines.Clear();
            Apply(type, body);
            Assert.Equal(line, _lines[^1]);
        }
    }

    [Fact]
    public void WhatIsCutOffIsToldAndNotTaken()
    {
        Place(20);
        int sent = EnbPacketTestClient.Sent.Count;
        byte[] whole = Bytes(0x1234, "Sol", "Luna", "Orbit", 20);
        for (int length = 1; length < whole.Length; length++)
        {
            // A text without its 0 is taken as far as it goes (004AAE90), so only the count can still be missing then.
            _texts.Clear();
            Apply(4, whole[..length]);
            Assert.Single(_texts);
        }
        Assert.Equal((sent, 1, 1), (EnbPacketTestClient.Sent.Count, _map->Version78, _map->Place7C));
        foreach (var (type, body) in new[] { (5, Bytes(0, 100u)), (6, Bytes(1, 6u, 100u)) })
            for (int length = 1; length <= body.Length; length++)
            {
                _texts.Clear();
                Apply(type, body[..length]);
                Assert.Single(_texts);
            }
        Assert.Equal((0, 0, 0), (_map->Data.Systems14.Count, _map->Data.Sectors2C.Count, _map->Data.Gates44.Count));
        Assert.Empty(_lines);
        Apply(4, whole, hasClient: false);
        Assert.Equal([0x55], _lines);
        Assert.Equal(sent, EnbPacketTestClient.Sent.Count);
    }

    [Fact]
    public void ThePlayerSeesAllOfItOrWhatTheyKnow()
    {
        Assert.True(EnbGalaxyMapClient.ToggleShowsAll(_map, _client, 0x55));
        Assert.Equal(0x98, EnbPacketTestClient.Sent[^1].Opcode);
        Assert.Equal(Bytes(1, 0, 0x55, new byte[] { 1 }), EnbPacketTestClient.Sent[^1].Body);
        Place(0); // no bits at all: told by them, answered all the same
        Assert.Equal(Bytes(0, 4, 0, 0x1234, new byte[] { 1 }), EnbPacketTestClient.Sent[^1].Body);
        Assert.False(EnbGalaxyMapClient.ToggleShowsAll(_map, _client, 0x55));
        Assert.Equal(Bytes(1, 0, 0x55, new byte[] { 0 }), EnbPacketTestClient.Sent[^1].Body);
        _lines.Clear();
        Assert.False(EnbGalaxyMapClient.ToggleShowsAll(_map, null, 0x55));
        Assert.Equal([0xE0], _lines);
    }

    /// <summary>The frames the launcher's proxy sends at each login, and a captured place: the answer is the one Next's own code makes, which was written from the packets.</summary>
    [InstalledRetailFact]
    public void TheInstalledGalaxyIsTakenWhole()
    {
        byte[] captured = Convert.FromHexString(Net7GalaxyMapLocationTests.Captured)[8..]; // behind the type and the size
        Apply(4, captured);
        byte[] raw = File.ReadAllBytes(Path.Combine(EnbNext.Installation.EnbInstallDiscovery.RequireLauncher(), "database", "GalaxyMap.dat"));
        int frames = 0;
        for (int at = 0; at < raw.Length; at += BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(at)), frames++)
        {
            int size = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at + 8));
            Apply(BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at + 4)), raw[(at + 12)..(at + 12 + size)]);
        }
        var next = Net7LocalDataAssets.CurrentGalaxyMap;
        Assert.Equal((next.Systems.Count, next.Sectors.Count, next.Gates.Count), (_map->Data.Systems14.Count, _map->Data.Sectors2C.Count, _map->Data.Gates44.Count));
        Assert.True(frames > 300 && next.Sectors.Count > 50);
        foreach (var expected in next.Sectors)
        {
            var sector = (EnbGalaxyMapSector*)_map->Data.Sectors2C.Find(expected.SectorHashId)->Value;
            Assert.Equal((expected.Name, expected.IsKnownBy(next)), (Text(ref sector->Name14), EnbGalaxyMapClient.Knows(_map, sector)));
        }
        Apply(4, captured);
        // The answer: a bit for each thing the map has, among as many as the place says there are; then the number the place came with.
        int count = BinaryPrimitives.ReadInt32LittleEndian(captured.AsSpan(captured.Length - 4));
        var bits = new byte[(count + 7) / 8];
        foreach (uint id in next.Systems.Select(static s => s.Field0).Concat(next.Sectors.Select(static s => s.Field0)).Concat(next.Gates.Select(static g => g.GateHashId)))
            if (id < count) bits[id >> 3] |= (byte)(1 << (int)(id & 7));
        Assert.True(bits.Sum(static b => BitOperations.PopCount(b)) > 50);
        Assert.Equal(Bytes(0, 4 + bits.Length, bits.Length, bits, BinaryPrimitives.ReadInt32LittleEndian(captured), new byte[1]), EnbPacketTestClient.Sent[^1].Body);
        Assert.Empty(_texts);
        Assert.Empty(_lines);
    }
}

file static class EnbGalaxyMapClientTestExtensions
{
    public static bool IsKnownBy(this Net7GalaxySectorRecord sector, Net7GalaxyMapData map) => map.IsKnown(sector);
}
