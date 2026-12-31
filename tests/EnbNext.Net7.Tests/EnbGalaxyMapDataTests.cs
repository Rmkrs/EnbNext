using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The galaxy as the server sends it (common/galaxy_map.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGalaxyMapDataTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly List<string> _texts = [];
    private readonly EnbGalaxyMapData* _map = EnbRetailHeap.AllocateMemory<EnbGalaxyMapData>();

    public EnbGalaxyMapDataTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, file, line, _, argument) =>
        {
            if (argument.Text is { } text) _texts.Add(Encoding.ASCII.GetString(text));
            else if (file != 0x00B73424) _lines.Add(line); // the byte buffer tells of a read past its end by itself
        };
        EnbGalaxyMapData.Construct(_map);
    }

    public void Dispose()
    {
        EnbGalaxyMapData.Destruct(_map);
        EnbRetailHeap.FreeMemory(_map);
        EnbRetailReport.DiagnosticManager = _reportBefore;
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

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
                _ => throw new ArgumentException(part.ToString()),
            });
        return to.ToArray();
    }

    private static bool Read(void* entry, byte[] from)
    {
        fixed (byte* data = from)
        {
            EnbByteBuffer buffer = default;
            buffer.ConstructView(data, from.Length, 0x400, false);
            bool all = ((EnbGalaxyMapEntry*)entry)->Vt->Read((EnbGalaxyMapEntry*)entry, &buffer);
            buffer.Destruct();
            return all;
        }
    }

    private static byte[] SystemBytes(int id, uint hash) => Bytes(id, hash, "Sol", 0.1f, 0.2f, 0.3f, 1f, 2f, 3f, 4f, 2);
    private static byte[] SectorBytes(int id, uint hash) => Bytes(id, hash, 77u, "Luna", 5, 6f, 7f, 8f);

    private static void Release(void* entry) => EnbHeapRefCountClass.ReleaseRef((EnbHeapRefCountClass*)entry);
    private static int Count(void* entry) => ((EnbHeapRefCountClass*)entry)->RefCount;
    private static string Text(ref EnbHeapString name) => Encoding.Latin1.GetString(name.Span);

    private EnbGalaxyMapSystem* AddSystem(int id, uint hash)
    {
        var system = EnbGalaxyMapSystem.New();
        Assert.True(Read(system, SystemBytes(id, hash)));
        EnbGalaxyMapData.Add(_map, system);
        Release(system);
        return system;
    }

    private EnbGalaxyMapSector* AddSector(int id, uint hash)
    {
        var sector = EnbGalaxyMapSector.New();
        Assert.True(Read(sector, SectorBytes(id, hash)));
        EnbGalaxyMapData.Add(_map, sector);
        Release(sector);
        return sector;
    }

    private bool SetCount(params object[] parts)
    {
        byte[] from = Bytes(parts);
        fixed (byte* data = from)
        {
            EnbByteBuffer buffer = default;
            buffer.ConstructView(data, from.Length, 0x400, false);
            bool sane = EnbGalaxyMapData.ReadCount(_map, &buffer);
            buffer.Destruct();
            return sane;
        }
    }

    [Fact]
    public void AnEntryIsReadAsTheServerWritesIt()
    {
        var system = EnbGalaxyMapSystem.New();
        Assert.Equal((-1, uint.MaxValue, 1f, 3, 1), (system->Entry.Id08, system->HashId0C, system->Scale38, system->NameSide3C, Count(system)));
        Assert.True(Read(system, SystemBytes(4, 9)));
        Assert.Equal((4, 9u, "Sol", new Vector3(0.1f, 0.2f, 0.3f), new Vector3(1f, 2f, 3f), 4f, 2),
            (system->Entry.Id08, system->HashId0C, Text(ref system->Name10), system->Colour20, system->Position2C, system->Scale38, system->NameSide3C));
        Assert.Equal((9u, EnbGalaxyMapKind.System), (system->Entry.Vt->GetHashId(&system->Entry), system->Entry.Vt->Kind));

        var sector = EnbGalaxyMapSector.New();
        Assert.Equal((-1, uint.MaxValue, uint.MaxValue, -1), (sector->Entry.Id08, sector->HashId0C, sector->SystemHashId10, sector->Type24));
        Assert.True(Read(sector, SectorBytes(5, 10)));
        Assert.Equal((5, 10u, 77u, "Luna", 5, new Vector3(6f, 7f, 8f)),
            (sector->Entry.Id08, sector->HashId0C, sector->SystemHashId10, Text(ref sector->Name14), sector->Type24, sector->Position28));
        Assert.Equal((10u, EnbGalaxyMapKind.Sector), (sector->Entry.Vt->GetHashId(&sector->Entry), sector->Entry.Vt->Kind));

        var gate = EnbGalaxyMapGate.New();
        Assert.True(Read(gate, Bytes(6, 10u, 11u)));
        Assert.Equal((6, 10u, 11u, 0f), (gate->Entry.Id08, gate->SectorHashId0C, gate->SectorHashId10, gate->Value14));
        Assert.Equal((6u, EnbGalaxyMapKind.Gate), (gate->Entry.Vt->GetHashId(&gate->Entry), gate->Entry.Vt->Kind));

        // Let go with a number, as if a map still had them: each is told.
        Assert.Empty(_lines);
        Release(system);
        Release(sector);
        Release(gate);
        Assert.Equal([0xA1, 0xA1, 0xA1], _lines);
    }

    [Fact]
    public void AnEntryNeedsItsTextAndNothingElse()
    {
        // What the server sends: one byte of the last four, over the 3 that stood there.
        var cut = EnbGalaxyMapSystem.New();
        cut->NameSide3C = 0x01020303;
        Assert.True(Read(cut, SystemBytes(-1, 2)[..^3]));
        Assert.Equal((0x01020302, 4f), (cut->NameSide3C, cut->Scale38));
        Release(cut);
        for (int kind = 0; kind < 3; kind++)
        {
            byte[] whole = kind switch { 0 => SystemBytes(1, 2), 1 => SectorBytes(1, 2), _ => Bytes(1, 2u, 3u) };
            for (int length = 1; length <= whole.Length; length++)
            {
                void* entry = kind switch { 0 => EnbGalaxyMapSystem.New(), 1 => EnbGalaxyMapSector.New(), _ => EnbGalaxyMapGate.New() };
                int text = kind switch { 0 => 8, 1 => 12, _ => 0 };
                Assert.Equal(kind == 2 || length > text, Read(entry, whole[..length]));
                ((EnbGalaxyMapEntry*)entry)->Id08 = EnbGalaxyMapEntry.NotInMap;
                Release(entry);
            }
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheListAndTheTableBothHoldIt()
    {
        Assert.True(SetCount(10));
        Assert.Equal((10, 10), (_map->MaxDataObjects74, _map->AllData04.Count));
        var system = AddSystem(3, 0x100);
        var sector = AddSector(4, 0x100); // the same hash in another table
        Assert.Equal((2, 2), (Count(system), Count(sector)));
        Assert.True(EnbGalaxyMapData.Get(_map, 3) == &system->Entry && EnbGalaxyMapData.Get(_map, 4) == &sector->Entry);
        Assert.True(EnbGalaxyMapData.Get(_map, 5) == null && EnbGalaxyMapData.Get(_map, 10) == null && EnbGalaxyMapData.Get(_map, uint.MaxValue) == null);
        Assert.True(_map->Systems14.Find(0x100)->Value == system && _map->Sectors2C.Find(0x100)->Value == sector);

        // The list never gets shorter.
        Assert.True(SetCount(2));
        Assert.Equal((2, 10), (_map->MaxDataObjects74, _map->AllData04.Count));
        Assert.Empty(_lines);
    }

    [Fact]
    public void ANumberAboveTheCountIsToldAndTaken()
    {
        Assert.True(SetCount(2));
        AddSystem(5, 1);
        Assert.Equal((6, 12), (_map->MaxDataObjects74, _map->AllData04.Count));
        Assert.Equal([0x62], _lines);
        // One without a number gets the next.
        var gate = EnbGalaxyMapGate.New();
        EnbGalaxyMapData.Add(_map, gate);
        Assert.Equal((6, 7, 3), (gate->Entry.Id08, _map->MaxDataObjects74, Count(gate)));
        Assert.True(_map->Gates44.Find(6)->Value == gate);
        Release(gate);
        Assert.Equal([0x62], _lines);
    }

    [Fact]
    public void WhatIsThereTwiceIsTold()
    {
        Assert.True(SetCount(8));
        var first = AddSystem(1, 0x55);
        AddSystem(2, 0x55); // the hash: not taken, and let go with its number
        Assert.True(EnbGalaxyMapData.Get(_map, 2) == null && _map->Systems14.Find(0x55)->Value == first);
        Assert.Equal([0xA0, 0xA1], _lines);
        _lines.Clear();
        var second = AddSystem(1, 0x56); // the place: the new one has it, the old one stays in its table
        Assert.True(EnbGalaxyMapData.Get(_map, 1) == &second->Entry);
        Assert.Equal((1, 2), (Count(first), Count(second)));
        Assert.Equal([0x6A], _lines);
        _lines.Clear();
        EnbGalaxyMapData.Add(_map, (EnbGalaxyMapSystem*)null);
        EnbGalaxyMapData.Add(_map, (EnbGalaxyMapSector*)null);
        EnbGalaxyMapData.Add(_map, (EnbGalaxyMapGate*)null);
        AddSector(3, 9);
        AddSector(4, 9);
        Assert.Equal([0x9F, 0xA9, 0xB3, 0xAA, 0xA1], _lines);
        // So that the end of the test finds nothing wrong with the first one.
        first->Entry.Id08 = EnbGalaxyMapEntry.NotInMap;
    }

    [Fact]
    public void OneIsTakenOut()
    {
        Assert.True(SetCount(8));
        var system = AddSystem(1, 0x55);
        var sector = AddSector(2, 0x55);
        EnbHeapRefCountClass.AddRef(&system->Entry.Base);
        EnbGalaxyMapData.Remove(_map, 1);
        Assert.Equal((1, -1), (Count(system), system->Entry.Id08));
        Assert.True(EnbGalaxyMapData.Get(_map, 1) == null && _map->Systems14.Find(0x55) == null && EnbGalaxyMapData.Get(_map, 2) == &sector->Entry && _map->Sectors2C.Find(0x55) != null);
        Release(system);
        Assert.Empty(_lines);

        EnbGalaxyMapData.Remove(_map, 8);
        EnbGalaxyMapData.Remove(_map, uint.MaxValue);
        EnbGalaxyMapData.Remove(_map, 1);
        Assert.Equal([0x70, 0x70, 0x73], _lines);
        _lines.Clear();
        // One whose table lost it stays where it is.
        uint hash = sector->HashId0C;
        sector->HashId0C = 0x99;
        EnbGalaxyMapData.Remove(_map, 2);
        Assert.Equal([0x80], _lines);
        Assert.Equal((2, 2), (Count(sector), sector->Entry.Id08));
        sector->HashId0C = hash;
        EnbGalaxyMapData.Remove(_map, 2);
        Assert.Equal((0, 0), (_map->Systems14.Count, _map->Sectors2C.Count));
        Assert.Equal([0x80], _lines);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    [InlineData(EnbGalaxyMapData.MostEntries + 1)]
    public void ASenselessCountChangesNothing(int count)
    {
        Assert.True(SetCount(3));
        Assert.False(SetCount(count));
        Assert.Equal((3, 3), (_map->MaxDataObjects74, _map->AllData04.Count));
        Assert.Single(_texts);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    [InlineData(EnbGalaxyMapData.MostEntries)]
    public void ASenselessNumberIsNotTaken(int id)
    {
        Assert.True(SetCount(3));
        AddSystem(id, 1);
        Assert.Equal((3, 3, 0), (_map->MaxDataObjects74, _map->AllData04.Count, _map->Systems14.Count));
        Assert.Single(_texts);
        Assert.Empty(_lines);
        // The greatest count there may be leaves no number for one that has none.
        Assert.True(SetCount(EnbGalaxyMapData.MostEntries));
        var gate = EnbGalaxyMapGate.New();
        EnbGalaxyMapData.Add(_map, gate);
        Release(gate);
        Assert.Equal((EnbGalaxyMapData.MostEntries, 0, 2), (_map->MaxDataObjects74, _map->Gates44.Count, _texts.Count));
    }

    [Fact]
    public void NothingIsLeftOfAHundredMaps()
    {
        uint before = 0;
        for (int round = 0; round < 100; round++)
        {
            var map = EnbRetailHeap.AllocateMemory<EnbGalaxyMapData>();
            EnbGalaxyMapData.Construct(map);
            for (int i = 0; i < 300; i++) // more than the 193 buckets a table begins with
            {
                var system = EnbGalaxyMapSystem.New();
                system->HashId0C = (uint)i * 7;
                EnbGalaxyMapData.Add(map, system);
                Release(system);
            }
            for (uint i = 0; i < 300; i += 3) EnbGalaxyMapData.Remove(map, i);
            Assert.Equal((200, 300), (map->Systems14.Count, map->MaxDataObjects74));
            for (uint i = 0; i < 3; i++)
            {
                var named = EnbGalaxyMapSystem.New();
                Assert.True(Read(named, SystemBytes(-1, 5000 + i)));
                EnbGalaxyMapData.Add(map, named);
                Release(named);
                var sector = EnbGalaxyMapSector.New();
                Assert.True(Read(sector, SectorBytes(-1, i)));
                EnbGalaxyMapData.Add(map, sector);
                Release(sector);
                var gate = EnbGalaxyMapGate.New();
                EnbGalaxyMapData.Add(map, gate);
                Release(gate);
            }
            EnbGalaxyMapData.Destruct(map);
            EnbRetailHeap.FreeMemory(map);
            if (round == 0) before = Used;
        }
        Assert.Equal(before, Used);
        Assert.Empty(_lines);
    }
}
