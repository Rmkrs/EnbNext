using System.Numerics;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the server puts into a sector comes and goes in the whole client, with the installed files: nothing of it is left on any heap, whichever of them goes first.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSectorLifeTests
{
    private static void Packet(EnbSClient client, short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        try { Assert.True(packet->Vt->ProcessPacket(packet, client)); }
        finally { EnbPacket.Delete(packet); }
    }

    private static void Create(EnbSClient client, int id, byte type, int asset, float scale = 1f, float hue = 0f)
        => Packet(client, 0x04, new EnbPacketTestFrame().Int(id).Float(scale).Short((short)asset).Byte(type).Float(hue, hue == 0f ? 0f : 0.1f, 0f));

    private static void Remove(EnbSClient client, int id) => Packet(client, 0x07, new EnbPacketTestFrame().Int(id));
    private static void Attach(EnbSClient client, int parent, int child) => Packet(client, 0x4A, new EnbPacketTestFrame().Net(parent, child, 0));
    private static int[] Assets() => [.. Enumerable.Range(1, 2999).Where(static id => EnbBaseAssetRenderObjectFactory.Basset!.TryGetSection("BASE-" + id, out _))];

    private static (int, int, int, int, uint) Now()
    {
        EnbWW3D.MeshRenderer!.DrainPendingDeletes();
        return (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    private static EnbSClient Begin(EnbInstalledInterfaceRig rig)
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(0);
        client.EnterSector(-1, 1060);
        return client;
    }

    /// <summary>Each base asset of the game made, changed and removed four times: from the second time on nothing more is held.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    [Trait("Category", "Heavy")]
    public void EveryBaseAssetOfTheGameComesAndGoes() => EnbSClientSequenceTests.With(rig =>
    {
        var client = Begin(rig);
        List<string> left = [], failed = [];
        int made = 0;
        foreach (int asset in Assets())
        {
            var held = new (int, int, int, int, uint)[4];
            try
            {
                for (int round = 0; round < 4; round++)
                {
                    float scale = asset % 2 == 0 ? 1f : 1.5f, hue = asset % 3 == 0 ? 40f : 0f;
                    Create(client, 70000, asset % 7 == 0 ? (byte)0 : (byte)3, asset, scale, hue);
                    if (round == 2) Packet(client, 0x26, new EnbPacketTestFrame().Int(70000, asset).Float(scale, hue, hue == 0f ? 0f : 0.1f, 0f));
                    Remove(client, 70000);
                    held[round] = Now();
                }

                made++;
                if (held[3] != held[1]) left.Add($"{asset}: {string.Join(' ', held)}");
            }
            catch (Exception e) when (e is not Xunit.Sdk.XunitException) { failed.Add($"{asset}: {e.GetType().Name} {e.Message}"); }
        }

        EnbSClientSequenceTests.EndClient(client);
        Assert.Equal([], failed);
        Assert.Equal([], left);
        Assert.True(made > 2000, made + " made");
    });

    /// <summary>A sector full of objects of every kind, some on another: it ends with the client, with the way to another sector, or each of them goes before.</summary>
    [InstalledRetailTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AFullSectorLeavesNothing(int way) => EnbSClientSequenceTests.With(rig =>
    {
        (int, int, int, int, uint) before = default;
        for (int round = 0; round < 5; round++)
        {
            var client = Begin(rig);
            var basset = EnbBaseAssetRenderObjectFactory.Basset!;
            int[] assets = [.. Assets().Where(static id => id % 17 == 0).Take(120)];
            byte[] types = [0, 1, 2, 3, 8, 0x18, 0x1C, 0x19, 0x0B, 0x25];
            var empty = Now();
            for (int i = 0; i < assets.Length; i++)
            {
                Create(client, 1000 + i, types[i % types.Length], assets[i], 1f, i % 2 * 40f);
                Packet(client, 0x40, new EnbPacketTestFrame().Int(1000 + i).Float(i * 300f, 500f, 100f, 0f, 0f, 0f, 1f).Float(0f, 0f, 0f, 0f, 0f, 0f));
            }

            Assert.Equal(assets.Length, client.GameObjects.Count);
            Assert.True(Now().Item1 > empty.Item1);
            // One on the next, and a ring that is refused; one of them goes, another looks different.
            for (int i = 0; i + 1 < assets.Length; i += 5) Attach(client, 1000 + i, 1001 + i);
            Attach(client, 1001, 1000);
            Remove(client, 1005);
            Packet(client, 0x26, new EnbPacketTestFrame().Int(1011, assets[3]).Float(2f, 0f, 0f, 0f));
            EnbSClientSequenceTests.Run(client, rig, 4);
            if (way == 1)
            {
                EnbSectorJoinData join = default;
                join.Sector = 1070;
                client.HandOff(&join, "a"u8, "b"u8, "c"u8, "d"u8);
                client.EnterSector(-1, 1070);
                client.IsLoading = false;
                EnbSClientSequenceTests.Run(client, rig, 2);
            }

            if (way == 2)
            {
                for (int i = 0; i < assets.Length; i++) Remove(client, 1000 + i);
                Assert.Equal(0, client.GameObjects.Count);
            }

            EnbSClientSequenceTests.EndClient(client);
            rig.Assets.FreeAssets();
            if (round == 2) before = Now();
            else if (round > 2) Assert.Equal((round, before), (round, Now()));
        }
    });

    /// <summary>An id that is taken: the client has one object of it, and what was made for nothing is gone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnIdHasOneObject() => EnbSClientSequenceTests.With(rig =>
    {
        var client = Begin(rig);
        int asset = Assets()[0], count = client.GameObjects.Count;
        (int, int, int, int, uint) once = default;
        for (int i = 0; i < 6; i++)
        {
            try { Create(client, 70000, 3, asset); }
            catch (InvalidOperationException) { }
            Assert.Equal(count + 1, client.GameObjects.Count);
            Assert.NotNull(client.FindClientObjectByObjectId(70000)!.RenderObject);
            if (i == 2) once = Now();
            else if (i > 2) Assert.Equal((i, once), (i, Now()));
        }

        Remove(client, 70000);
        Assert.Null(client.FindClientObjectByObjectId(70000));
        Assert.Equal(count, client.GameObjects.Count);
        EnbSClientSequenceTests.EndClient(client);
    });

    /// <summary>The wind of a gas giant stands in its file in units of a second; the debris has it for an hour (00513B90).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindOfAGasGiantComesFromItsFile() => EnbSClientSequenceTests.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        client.SetMode(5);
        int seen = 0;
        for (int sector = 1000; sector < 5000; sector++)
        {
            if (EnbRenderStateListStore.ReadIni(rig.Files, $"gas{sector}.ini") is not { } file) continue;
            var wind = new Vector3(EnbRetailIni.GetFloat(file, "GENERAL", "WINDX", 0f), EnbRetailIni.GetFloat(file, "GENERAL", "WINDY", 0f), EnbRetailIni.GetFloat(file, "GENERAL", "WINDZ", 0f));
            if (wind == Vector3.Zero) continue;
            client.EnterSector(-1, sector);
            Assert.Equal(wind * 3600f, client.MainView1354!.Rate1BC);
            seen++;
        }

        Assert.True(seen > 0);
        EnbSClientSequenceTests.EndClient(client);
    });

    /// <summary>The sky has no place of its own: it goes with the camera of the view.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSkyGoesWithTheCamera() => EnbSClientSequenceTests.With(rig =>
    {
        var client = Begin(rig);
        var view = client.MainView1354!;
        var sky = ((EnbMainViewSkyScreen)view.Interface1DC!).Screen.Sky!;
        foreach (var at in new[] { new Vector3(10f, -20f, 30f), new Vector3(-50000f, 7f, 900f) })
        {
            var place = EnbMatrix3D.Identity;
            (place.M14, place.M24, place.M34) = (at.X, at.Y, at.Z);
            view.Camera!.SetTransform(place);
            view.UpdateView();
            Assert.Equal(at, new Vector3(sky.Transform.M14, sky.Transform.M24, sky.Transform.M34));
        }

        EnbSClientSequenceTests.EndClient(client);
    });
}
