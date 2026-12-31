using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The lists and tables of the galaxy map (007AD000..007B2B30, templates), in a galaxy with many parts of which some come and go.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGalaxyMapRenderRestTests
{
    private static void Add(EnbGalaxyMapClient* client, uint hash, uint system, float x, int type)
    {
        var sector = EnbGalaxyMapSector.New();
        (sector->HashId0C, sector->SystemHashId10, sector->Type24, sector->Position28) = (hash, system, type, new Vector3(x, 0f, 0f));
        fixed (byte* name = "A"u8) sector->Name14.Assign(name);
        EnbGalaxyMapData.Add(&client->Data, sector);
        EnbHeapRefCountClass.ReleaseRef(&sector->Entry.Base);
    }

    private static void AddGate(EnbGalaxyMapClient* client, uint from, uint to)
    {
        var gate = EnbGalaxyMapGate.New();
        (gate->SectorHashId0C, gate->SectorHashId10) = (from, to);
        EnbGalaxyMapData.Add(&client->Data, gate);
        EnbHeapRefCountClass.ReleaseRef(&gate->Entry.Base);
    }

    [Fact]
    public void A_table_grows_when_it_has_more_entries_than_buckets()
    {
        var table = new EnbGalaxyMapPartTable<EnbGalaxyMapGatePart>();
        for (uint i = 0; i < 193; i++) table.Set(i * 193, null);
        Assert.Equal((193, 193), (table.Count, table.BucketCount));
        table.Set(1, null);
        Assert.Equal((194, 389), (table.Count, table.BucketCount));
        for (uint i = 0; i < 193; i++) Assert.Equal(i * 193, table.Find(i * 193)!.Key);
    }

    private static void Remove(EnbGalaxyMapClient* client, EnbGalaxyMapPart part) => EnbGalaxyMapData.Remove(&client->Data, (uint)part.Entry->Id08);

    [InstalledRetailFact(windowsOnly: true)]
    public void Many_parts_come_and_go() => Rig.With(rig =>
    {
        var client = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        EnbGalaxyMapClient.Construct(client, true);
        foreach (uint hash in (uint[])[7, 8])
        {
            var system = EnbGalaxyMapSystem.New();
            system->HashId0C = hash;
            fixed (byte* name = "S"u8) system->Name10.Assign(name);
            EnbGalaxyMapData.Add(&client->Data, system);
            EnbHeapRefCountClass.ReleaseRef(&system->Entry.Base);
        }
        const int Many = 230; // more than the 193 buckets the tables begin with
        for (uint i = 0; i < Many; i++)
        {
            Add(client, 1000 + i * 3, 7, i, i % 5 == 0 ? 7 : 6);
            if (i > 0) AddGate(client, 1000, 1000 + i * 3);
        }
        var map = new EnbGalaxyMapRender(client);
        void Make()
        {
            client->Version78++;
            rig.Pass(2000);
            Assert.True(map.Step(false));
        }

        for (int round = 0; round < 3; round++)
        {
            Make();
            var (one, hub) = (map.Systems2C.Find(7)!.Part!, map.Sectors44.Find(1000)!.Part!);
            Assert.Equal((Many, Many, Many - 1, Many - 1, Many / 5), (map.Sectors44.Count, one.Sectors1C.Count, map.Gates5C.Count, hub.Gates1C.Count, map.Turning74.Count));
            Assert.Equal((389, 256, 256), (map.Sectors44.BucketCount, one.Sectors1C.Capacity, hub.Gates1C.Capacity));
            // Each part once in the table and once in the list of what it belongs to; the hub in that of each gate, a planet in that of what turns.
            int walked = 0;
            uint before = 0;
            for (var node = map.Sectors44.First; node is not null; node = map.Sectors44.After(node), walked++)
            {
                Assert.True(walked == 0 || node.Key % 389 >= before);
                before = node.Key % 389;
                Assert.Equal(node.Key, node.Part!.Sector->HashId0C);
                Assert.Equal(2 + (node.Part.Turns ? 1 : 0) + (node.Part == hub ? Many - 1 : 1), node.Part.RefCount);
            }
            Assert.Equal(Many, walked);
            Assert.Equal(1 + Many, one.RefCount);
            foreach (var gate in hub.Gates1C.AsSpan()) Assert.Equal(2, gate.RefCount);
        }

        // Every third goes, with its gate; some come back in another system.
        var gone = new List<EnbGalaxyMapPart>();
        for (uint i = 3; i < Many; i += 3)
        {
            var part = map.Sectors44.Find(1000 + i * 3)!.Part!;
            gone.Add(part);
            Remove(client, part);
        }
        int left = Many - gone.Count;
        Make();
        Assert.All(gone, part => Assert.True(part.Freed));
        Assert.Equal((left, left, left - 1), (map.Sectors44.Count, map.Systems2C.Find(7)!.Part!.Sectors1C.Count, map.Gates5C.Count));
        for (uint i = 3; i < 63; i += 3) Add(client, 1000 + i * 3, 8, i, 8);
        Make();
        Assert.Equal((left + 20, left, 20, left + 19), (map.Sectors44.Count, map.Systems2C.Find(7)!.Part!.Sectors1C.Count, map.Systems2C.Find(8)!.Part!.Sectors1C.Count, map.Gates5C.Count));
        // A whole system.
        Remove(client, map.Systems2C.Find(7)!.Part!);
        Make();
        Assert.Equal((1, 20, 0), (map.Systems2C.Count, map.Sectors44.Count, map.Gates5C.Count)); // the hub went with it, and every gate begins there
        Assert.Equal(20, map.Turning74.Count);
        var last = map.Sectors44.First!.Part!;
        map.Destroy();
        Assert.True(last.Freed);
        EnbGalaxyMapClient.Destruct(client);
        EnbRetailHeap.FreeMemory(client);
        Assert.Empty(rig.Said);
    });
}
