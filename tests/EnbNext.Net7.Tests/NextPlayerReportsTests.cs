using System.Numerics;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>Things players have reported, tried in the whole client: the server's packets go in, and the frame of space is looked at.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextPlayerReportsTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;

    public void Dispose()
    {
        EnbInputHandlers.Mouse = _mouse;
        _around.Dispose();
    }

    private const int Own = 9;

    private static void Packet(EnbSClient client, short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        EnbPacket.Delete(packet);
    }

    private static EnbClientGameObject Put(EnbSClient client, int id, int type, short asset, float scale, Vector3 at)
    {
        Packet(client, 0x04, new EnbPacketTestFrame().Int(id).Float(scale).Short(asset).Byte((byte)type).Float(0f, 0f, 0f));
        // A planet is told with its way round another one; this one stands still.
        if (type == 3) Packet(client, 0x3F, new EnbPacketTestFrame().Int(id, 0).Float(at.X, at.Y, at.Z).Int(0).Float(0f, 0f, 0f, 0f, 0f, 0f));
        else Packet(client, 0x40, new EnbPacketTestFrame().Int(id).Float(at.X, at.Y, at.Z, 0f, 0f, 0f, 1f));
        return client.FindClientObjectByObjectId((uint)id)!;
    }

    // In space, in that sector, the player's ship at 0, 0, 0 and the camera behind it, looking along x.
    private static void InSpace(Rig rig, int sector, Action<EnbSClient> body)
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            client.SetMode(0);
            client.EnterSector(378, sector);
            client.PlayerObjectId = client.ShipObjectId = Own;
            Put(client, Own, 1, 1620, 1f, Vector3.Zero);
            body(client);
        }
        finally { EnbSClientSequenceTests.End(client); }
    }

    private static void Look(EnbSClient client, Vector3 from, Vector3 to)
    {
        var forward = Vector3.Normalize(to - from);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitZ));
        var up = Vector3.Cross(right, forward);
        client.MainView1354!.Camera!.SetTransform(new EnbMatrix3D
        {
            M11 = right.X, M12 = up.X, M13 = -forward.X, M14 = from.X,
            M21 = right.Y, M22 = up.Y, M23 = -forward.Y, M24 = from.Y,
            M31 = right.Z, M32 = up.Z, M33 = -forward.Z, M34 = from.Z,
        });
    }

    private static int Polygons(Rig rig, EnbSClient client)
    {
        rig.Pass(16);
        client.FrameTime += 16;
        client.UpdatePicture();
        return EnbW3DAssetManager.Instance!.Dx8!.DrawnPolygons;
    }

    // How many more polygons the picture has with the thing than without it.
    private static int DrawnOf(Rig rig, EnbSClient client, EnbClientGameObject thing)
    {
        for (int i = 0; i < 5; i++) Polygons(rig, client); // the first three show nothing (Countdown)
        int with = Polygons(rig, client);
        thing.RenderObject!.SetHidden(true);
        int without = Polygons(rig, client);
        thing.RenderObject.SetHidden(false);
        return with - without;
    }

    /// <summary>"The planet is gone, its rings are there": Saturn as a recording has it, the planet (177, eight times as large) and its rings (1018), seen from the gates and the station of its sector, 340,000 to 520,000 away.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void SaturnIsInItsRings() => EnbSClientSequenceTests.With(rig => InSpace(rig, 1071, client =>
    {
        var planet = Put(client, 100000, 3, 177, 8f, new(-7970f, -101110f, -183820f));
        var rings = Put(client, 100020, 0x25, 1018, 6f, new(-7333.15f, -101334f, -183820f));
        Assert.Equal(("PLT06A", "PLT_RINGS"), (planet.RenderObject!.GetName()!.ToUpperInvariant(), rings.RenderObject!.GetName()!.ToUpperInvariant()));
        foreach (var from in new Vector3[] { new(68680, -415260, 0), new(129150, -489960, 0), new(199110, -321590, 0), new(313640, -425050, 0), new(206164, -247476, 0), new(89610, -467280, 0) })
        {
            Look(client, from, new(-7970f, -101110f, -183820f));
            int of = DrawnOf(rig, client, planet), round = DrawnOf(rig, client, rings);
            Assert.True(of > 100 && round > 50, $"from {from}: {of} of the planet, {round} of the rings");
        }
    }));

    /// <summary>"Some gates are not shown": the three kinds of gate the recordings have. Each is drawn, and has the sign of a gate on the map (007BF4C0 asks only for the type).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachKindOfGateIsDrawnAndHasItsSign() => EnbSClientSequenceTests.With(rig => InSpace(rig, 1071, client =>
    {
        foreach (short asset in (short[])[48, 1462, 1463])
        {
            var gate = Put(client, 200000 + asset, 11, asset, 1f, new(3000f, 0f, 0f));
            float far = 3f * gate.RenderObject!.GetBoundingSphere().Radius;
            Look(client, new(3000f - far, 0f, 0.1f * far), new(3000f, 0f, 0f));
            int of = DrawnOf(rig, client, gate);
            Assert.True(of > 20, $"{asset}: {of}");
            Assert.Equal("m_gate", EnbStarMapObjectPresentation.IconName(gate));
            gate.RenderObject.SetHidden(true);
        }
    }));

    /// <summary>"The glow of the gate has large black squares round it on the map": the picture of an object is added to the map (00C01180: one and one), so what is black in it cannot be seen; with a glow, a gate has much of that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePictureOfAGateIsAddedToTheMap() => EnbSClientSequenceTests.With(rig => InSpace(rig, 1071, client =>
    {
        foreach (short asset in (short[])[48, 1462, 1463])
        {
            var gate = Put(client, 200000 + asset, 11, asset, 1f, new(3000f, 0f, 0f));
            var data = EnbStarMapObjectPresentation.FindOrCreate(gate, true)!;
            data.AddToScene(new EnbSimpleSceneClass());
            data.Scale30 = gate.GetDistanceRadius();
            data.UpdateMapTransform(Vector3.Zero, Vector2.Zero, 0f, 1f, false);
            Assert.NotNull(data.Texture);
            uint shader = data.Element!.Model!.Material!.Shaders[0];
            Assert.Equal((1u, 1u), (shader >> 14 & 3, shader >> 5 & 7)); // both D3DBLEND_ONE
        }
    }));

    /// <summary>"The asteroids of Akeron's Gate are black": the sector has a light of its own from two sides (2.4 and 1.9), and none that comes from everywhere or from the camera (its file has 0 for them), so a rock is lit on the one side and black on the other, in retail too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AkeronsGateHasItsLights() => EnbSClientSequenceTests.With(rig => InSpace(rig, 1075, client =>
    {
        for (int i = 0; i < 5; i++) Polygons(rig, client);
        var lights = client.MainView1354!.OrbitalManager!;
        Assert.Equal((2.4f, 1.9f, 0f, 0f, 0f), (MathF.Round(lights.GetLightColor(0)[3], 1), MathF.Round(lights.GetLightColor(1)[3], 1), lights.GetLightColor(2)[3], lights.GetLightColor(3)[3], lights.GetLightColor(4)[3]));
        for (int i = 0; i < 2; i++) for (int part = 0; part < 3; part++) Assert.True(lights.GetLightColor(i)[part] > .5f);
    }));

    private static void Materials(EnbRenderObjClass? o, List<(string Name, Vector3 Colour, bool Mapped)> to)
    {
        if (o is null) return;
        if (o.GetClassId() == 0 && o.GetMaterialInfo() is { IsNull: false } info)
        {
            for (int i = 0; i < info.VertexMaterials.Count; i++)
                if (info.VertexMaterials[i] is { } v && v.Name.StartsWith("~s", StringComparison.OrdinalIgnoreCase)) to.Add((v.Name.ToLowerInvariant(), v.GetDiffuse(), v.Mappers[1] is EnbAxisGridMapperClass));
            info.ReleaseRef();
        }
        for (int i = 0; i < o.GetNumSubObjects(); i++)
        {
            var part = o.GetSubObject(i);
            Materials(part, to);
            part?.ReleaseRef();
        }
    }

    /// <summary>"The ship is green, and brown in retail": a ship of a metal (the server sends its number, and the colour it had before with it) is of the metal alone, all of it, and the colour is not looked at (00812390); one without a metal has the colour. The numbers are those of a recorded Explorer.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(-1)]
    [InlineData(1)]
    public void AShipOfMetalDoesNotHaveTheColour(int metal) => EnbSClientSequenceTests.With(rig => InSpace(rig, 1071, client =>
    {
        var ship = Put(client, 555, 1, 1615, 1f, new(3000f, 0f, 0f));
        var body = new EnbPacketTestFrame().Int(555).Short(8);
        for (int i = 0; i < 4; i++) body.Int(metal).Float(0f, .26f, .086f).Int(metal < 0 ? 0 : metal).Float(0f, 0f, 0f);
        Packet(client, 0x11, body);
        for (int i = 0; i < 5; i++) Polygons(rig, client);
        var found = new List<(string Name, Vector3 Colour, bool Mapped)>();
        Materials(ship.RenderObject, found);
        Assert.Contains(found, m => m.Name.StartsWith("~s1"));
        Assert.Contains(found, m => m.Name.StartsWith("~s2"));
        var metals = new Vector3(.25f);
        Assert.All(found, m => Assert.Equal((metal < 0 && m.Name.StartsWith("~s1") ? new Vector3(0f, .26f, .086f) : metals, true), (m.Colour, m.Mapped)));
    }));

    /// <summary>"The mouse over an enemy's sign does not tell the level": it does, behind the name (007B50D0); over a player's it does not, as in retail.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSignOfAnEnemyTellsItsLevel() => EnbSClientSequenceTests.With(rig => InSpace(rig, 1071, client =>
    {
        var enemy = Put(client, 555, 0, 14, 1f, new(3000f, 0f, 0f));
        var tree = (EnbShipAuxData*)enemy.AuxDataTree;
        EnbRuntimeHeap.Free(tree->Name.Value);
        fixed (byte* name = "Drone\0"u8) tree->Name.Value = EnbRuntimeHeap.StrDup(name);
        tree->Name.Property.State = 1;
        tree->CombatLevel.Value = 12;
        tree->CombatLevel.Property.State = 1;
        Look(client, new(-300f, 0f, 60f), new(3000f, 0f, 0f));
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        EnbGutterData? sign = null;
        for (int i = 0; i < 12; i++)
        {
            Polygons(rig, client);
            client.MainView1354!.RefreshRadar(null);
            sign = EnbGutterData.FindOrCreate(enemy, false);
        }

        Assert.NotNull(sign);
        Assert.Equal("Drone (12)", Rig.TextOf(sign.Name1C!));
        Assert.NotNull(sign.Name1C!.PeekScene()); // it is shown
    }));
}
