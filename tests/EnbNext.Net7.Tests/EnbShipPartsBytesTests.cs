using EnbNext.Net7.Retail;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What a ship with its parts makes on the GC heap when it comes into sight for the second time, with the installed files: the render objects of its parts, and next to nothing for the parts themselves.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShipPartsBytesTests(ITestOutputHelper output)
{
    private static long Now => GC.GetAllocatedBytesForCurrentThread();

    [Fact]
    public void ThePartsOfAShipCostTheirPicturesAndLittleElse() => Rig.With(rig =>
    {
        var files = new EnbReadFiles();
        EnbReadFiles.Radii = EnbRenderStateListStore.ReadIni(rig.Files, "cbasset.ini");
        EnbLegoDefinition.LoadIni(rig.Files, "cbasset.ini");
        var definitions = new EnbRenderStateListStore();
        definitions.LoadRenderSettingsIni(rig.Files, "rs.ini");
        var basset = EnbReadFiles.Basset = EnbRenderStateListStore.ReadIni(rig.Files, "basset.ini");
        var client = new EnbPacketTestClient { FrameTime = 1000, PlayerObjectId = 1, Definitions = definitions };
        var scene = new EnbGameScene(true) { Ambient = System.Numerics.Vector3.One };
        var camera = new EnbCameraClass();
        Dictionary<string, List<int>> kinds = [];
        for (int id = 0; id < 5000; id++)
            if (basset!.NumberedSection("BASE-", id) is { } name && basset.TryGetSection(name, out var values) && values.TryGetValue("Category", out string? category))
            {
                if (!kinds.TryGetValue(category!, out var list)) kinds.Add(category!, list = []);
                list.Add(id);
            }

        // A hull of the players, a turret on each of its bones.
        const int hull = 0;
        var first = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(hull, client, 1f, [0f, 0f, 0f])!;
        var tree = ((EnbHLodClass)first).HTree!;
        string[] mounts = [.. Enumerable.Range(1, tree.PivotCount - 1).Select(tree.NameOf).Distinct()];
        first.ReleaseRef();
        int[] parts = [.. kinds.Where(k => k.Key.StartsWith("Turrets", StringComparison.Ordinal)).SelectMany(k => k.Value)];
        Assert.True(parts.Length >= 8 && mounts.Length >= 8);
        const int LegosPart = 1257;
        uint number = 100;
        byte[] Data(int count, int from)
        {
            List<(int, object)> all = [];
            for (int i = 0; i < count; i++)
            {
                all.Add((LegosPart + 5 * i + 1, mounts[i]));
                all.Add((LegosPart + 5 * i + 2, 1));
                all.Add((LegosPart + 5 * i + 3, parts[(from + i) % parts.Length]));
            }
            return EnbAuxDataTestData.Of([.. all]);
        }

        void Draw()
        {
            rig.Pass(17);
            client.FrameTime += 17;
            EnbPredictiveLodOptimizer.Clear();
            EnbWW3D.BeginRender(true, true, System.Numerics.Vector3.Zero, null);
            EnbWW3D.RenderScene(scene, camera, false, false, System.Numerics.Vector3.Zero);
            EnbWW3D.EndRender(false);
        }

        // [made, packet, first frame, drawn]
        long[] See(byte[]? data)
        {
            uint id = ++number;
            long a = Now;
            var it = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(hull, client, 1f, [0f, 0f, 0f])!;
            var ship = EnbClientGameObject.Create(client, 0, id);
            ship.SetRenderObj(it, hull, 1f);
            var at = EnbMatrix3D.Identity;
            at.M34 = -Math.Max(60f, Math.Min(it.GetBoundingSphere().Radius, 2000f) * 2f);
            it.SetTransform(at);
            it.AddToScene(scene);
            it.ReleaseRef();
            client.AddGameObject(ship);
            long made = Now - a, packetBytes = 0;
            if (data != null)
            {
                var packet = new EnbPacketTestFrame().Int((int)id).Short((short)data.Length).Byte(data).Make(0x1B);
                a = Now;
                packet->Vt->ProcessPacket(packet, client);
                packetBytes = Now - a;
                EnbPacket.Delete(packet);
            }
            a = Now;
            ship.Process();
            long frame = Now - a;
            ship.NormalizeAuxData();
            a = Now;
            for (int i = 0; i < 4; i++)
            {
                Draw();
                EnbTextureLoader.FlushPendingLoadTasks();
            }
            long drawn = Now - a;
            client.RemoveGameObject(id)!.Destroy();
            return [made, packetBytes, frame, drawn];
        }

        long Pictures(int[] of)
        {
            long a = Now;
            foreach (int asset in of) EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(asset, client, 1f, [0f, 0f, 0f])!.ReleaseRef();
            return Now - a;
        }

        try
        {
            byte[] data = Data(8, 0);
            See(null);
            See(data);
            Pictures(parts[..8]);
            long[] bare = See(null), full = See(data);
            long pictures = Pictures(parts[..8]);
            long jets = Pictures([0x618, 0x618, 0x617, 0x617, 0x73F, 0x73F]);      // the ship has its jets anew with its parts (006FCB70)
            output.WriteLine($"a ship: {bare.Sum():N0}; with 8 parts: made {full[0]:N0}, packet {full[1]:N0}, frame {full[2]:N0}, drawn {full[3]:N0}; their render objects alone {pictures:N0}, the jets {jets:N0}");
            Assert.Equal(0, full[1]);
            Assert.InRange(full[2] - pictures - jets, 0, 8_000);      // measured 4,864; 28,384 with the buckets of empty maps
            Assert.InRange(pictures, 1, 130_000);              // measured 110,128
        }
        finally
        {
            client.Destroy();
            files.Dispose();
        }
    });
}
