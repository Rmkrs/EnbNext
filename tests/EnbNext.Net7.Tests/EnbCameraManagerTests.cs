using System.Numerics;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The camera in the sclient: its mode at the start, the signal of the camera behind the ship, the bridge, and what a picture costs.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCameraManagerTests
{
    private static void With(Action<EnbSClient> body, bool fromShip, int times = 1) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        uint used = 0;
        for (int i = 0; i < times; i++)
        {
            if (i == times - 1) used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            var client = new EnbSClient { FrameTime = 1000, PlayerObjectId = 9, Options = EnbSClientSequenceTests.OwnOptions() };
            client.Options.FindBoolean("Bridge_Mode"u8)->Value = fromShip ? (byte)1 : (byte)0;
            uint signals = EnbCameraModule.Signals.Count;
            EnbSClientSequenceTests.GiveNobody(client);
            client.MakeParts();
            Assert.Equal(signals + 1, EnbCameraModule.Signals.Count);
            try { body(client); }
            finally { EnbSClientSequenceTests.EndClient(client); }
            Assert.Equal(signals, EnbCameraModule.Signals.Count);
        }

        // No block stays from the second client on. A few bytes do, each time fewer (40, 23, 17, 12, 6, 4, 3 .. 0), and are retail's: an entry that is let go in the table of the trees (EnbHashTemplateClass, 0048F720)
        // keeps its name, and that takes more room when the next one there has a longer name.
        if (times > 1) Assert.Equal(0, (int)(EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks() - used));
    });

    private static EnbClientGameObject AddShip(EnbSClient client)
    {
        var ship = EnbClientGameObject.Create(client, 1, 9);
        var data = new EnbConstantPositionalData { Position = new Vector3(1000f, -2000f, 300f), Orientation = Quaternion.Identity };
        EnbPositionState.Delete(ship.PositionState);
        ship.PositionState = EnbFixedPositionState.New(&data);
        client.AddGameObject(ship);
        return ship;
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ItStartsInTheModeOfThePlayer(bool fromShip)
    {
        using var globals = new EnbSClientSequenceTests();
        With(client =>
        {
            Assert.True(client.CameraModes.Count > 2);
            Assert.Equal((fromShip ? 0 : 1, !fromShip), (client.ViewMode117C, ((IEnbInterfaceClient)client).IsOutside117C));
            var camera = (EnbCameraManager)client.Camera!;
            ref var mode = ref client.CameraModes[fromShip ? 0u : 1u];
            Assert.Equal((mode.Heading, mode.Distance, mode.Tilt, mode.ElevationOffset, mode.FieldOfView), (camera.Heading08, camera.Distance0C, camera.Tilt10, camera.Chase.ElevationOffset, camera.FieldOfView));
            Assert.Equal(fromShip, camera.Chase.Hides);
            Assert.NotEqual(client.CameraModes[0].Distance, client.CameraModes[1].Distance);
            mode.FieldOfView = 1.25f;
            mode.ElevationOffset = 0.125f;
            client.TakeCameraMode();
            Assert.Equal((1.25f, 0.125f), (camera.FieldOfView, camera.Chase.ElevationOffset));
        }, fromShip);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void FromTheShipItsBridgeIsSeen()
    {
        using var globals = new EnbSClientSequenceTests();
        With(client =>
        {
            var bridge = client.Bridge128C!;
            var scene = client.MainView1354!.Scene120!;
            client.SetMode(0);
            Assert.Null(bridge.Held14);
            AddShip(client);
            client.Camera!.Process();
            client.Camera.Process();
            Assert.Same(scene, bridge.Held14);
            client.QueueCameraEvent(1);
            client.Camera.Process();
            Assert.Null(bridge.Held14);
            client.QueueCameraEvent(22);
            client.Camera.Process();
            Assert.Same(scene, bridge.Held14);

            client.ShowsBridge1178 = false;
            client.BindBridge();
            Assert.Null(bridge.Held14);
            client.ShowsBridge1178 = true;
            client.BindBridge();
            Assert.Same(scene, bridge.Held14);
            client.CameraModes.Set(1);
            client.TakeCameraMode();
            client.BindBridge();
            Assert.Null(bridge.Held14);
            Assert.False(((EnbCameraManager)client.Camera).Chase.Hides);
            client.CameraModes.Set(0);
            client.BindBridge();
            Assert.Same(scene, bridge.Held14);
            client.SetMode(2);
            client.BindBridge();
            Assert.Null(bridge.Held14);
        }, true, 2);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutACameraTheBridgeIsReported()
    {
        using var globals = new EnbSClientSequenceTests();
        With(client =>
        {
            var saved = EnbRetailReport.DiagnosticManager;
            List<int> lines = [];
            EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
            var camera = client.Camera;
            client.Camera = null;
            client.BindBridge();
            client.Camera = camera;
            EnbRetailReport.DiagnosticManager = saved;
            Assert.Equal([0x814], lines);
        }, false);
    }

    [Fact]
    public void ItsReportsNameTheFileAndTheText()
    {
        using var world = new EnbCameraTestWorld();
        var saved = EnbRetailReport.DiagnosticManager;
        List<(uint Text, uint File, int Line)> said = [];
        EnbRetailReport.DiagnosticManager = (_, _, file, line, format, argument) => said.Add((argument.Text == null ? argument.Address : format, file, line));
        world.Play("ev 22", "run 1 16");        // behind no ship
        Assert.Equal([(0x00B9E650u, 0x00B9E658u, 0x1E), (0x00B9E650u, 0x00B9E658u, 0x2B)], said);
        said.Clear();
        EnbRetailReport.DiagnosticManager = saved;
        world.Play("obj 9 1 30 0 0 0", "fixed 9 0 0 0 0 0 0 1 0 0 0");
        EnbRetailReport.DiagnosticManager = (_, _, file, line, format, argument) => said.Add((argument.Text == null ? argument.Address : format, file, line));
        world.Client.MainView1354 = null;
        world.Play("run 1 16");
        world.Client.MainView1354 = world.View;
        EnbRetailReport.DiagnosticManager = saved;
        Assert.Contains((0x00B9E60Cu, 0x00B9E5C0u, 0xBC), said);
    }

    [Fact]
    public void WhatIsNotThereIsNothing()
    {
        using var world = new EnbCameraTestWorld();
        Assert.Equal((0f, 0f, 0f), (world.Client.CameraModes[1].Distance, world.Client.CameraModes[1].Heading, world.Client.CameraModes[1].Tilt));
        var options = world.Client.Options;
        world.Client.Options = null;
        Assert.False(world.Camera.IsEnabled(2));
        world.Client.Options = options;
        Assert.True(world.Camera.IsEnabled(2));
    }

    private static void Change(EnbPositionState* state, EnbClientBase client, EnbConstantPositionalData* data) => EnbFixedPositionState.Update(state, data);
    private static EnbPositionState* Make(EnbClientBase client, EnbConstantPositionalData* data) => EnbFixedPositionState.New(data);

    /// <summary>A packet brings another place while a camera has the ship on its line: the state from before the line goes too.</summary>
    [Fact]
    public void APacketOnTheLineOfACameraLosesNothing()
    {
        using var world = new EnbCameraTestWorld();
        world.Play("obj 9 1 30 0 0 0", "line 9 0 0 0 100 0 0 1");
        var ship = world.Client.GetPlayerObject()!;
        var data = new EnbConstantPositionalData { Position = new Vector3(1f, 2f, 3f), Orientation = Quaternion.Identity };
        ulong used = 0;
        for (int i = 0; i < 3; i++)
        {
            ship.PositionState = EnbLinePositionState.New(default, Vector3.UnitX, 1f, world.Client.FrameTime, ship.PositionState);
            EnbPositionProcess.Put(ship, 1, world.Client, &data, &Change, &Make);
            if (i == 0) used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }

        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        Assert.Equal(data.Position, ship.GetPosition());
    }

    /// <summary>The camera of the gate lays a second line over its first one; then a packet comes for what stands behind (session 450 of the recorded ones).</summary>
    [Fact]
    public void APacketUnderTwoLinesLosesNothing()
    {
        UnderTwoLines();        // the tables are made
        ulong used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        UnderTwoLines();
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    }

    private static void UnderTwoLines()
    {
        using var world = new EnbCameraTestWorld();
        world.Play("obj 9 1 30 0 0 0", "fixed 9 1000 -2000 300 0 0 0 1 0 0 0", "obj 30 11 400 0 0 0", "fixed 30 1300 -2000 300 0 0 0 1 0 0 0", "run 3 16", "set gate 30");
        var ship = world.Client.GetPlayerObject()!;
        var data = new EnbConstantPositionalData { Position = new Vector3(1f, 2f, 3f), Orientation = Quaternion.Identity };
        world.Play("ev 6", "run 60 16");
        Assert.Equal(EnbCameraManager.State.Wait, world.Camera.Current);
        var line = ship.PositionState;
        Assert.Equal((0xC, 0xC), (line->Vt->Kind(line), line->Vt->GetPrevious(line)->Vt->Kind(line->Vt->GetPrevious(line))));
        EnbPositionProcess.PutUnder(ship, 1, world.Client, &data, &Change, &Make);
        Assert.Equal(1, line->Vt->GetPrevious(line)->Vt->Kind(line->Vt->GetPrevious(line)));
        ship.PositionState = line->Vt->GetPrevious(line);
        EnbPositionState.Delete(line);
        Assert.Equal(data.Position, ship.GetPosition());
    }

    public static IEnumerable<object[]> States =>
    [
        [EnbCameraManager.State.Follow, "ev 22"],
        [EnbCameraManager.State.Warp, "route 1 20;ev 2"],
        [EnbCameraManager.State.Gate, "set gate 30;ev 6"],
        [EnbCameraManager.State.Land, "set land 40;ev 8"],
        [EnbCameraManager.State.Dock, "set dock 20;ev 10"],
        [EnbCameraManager.State.PlanetLand, "set height 5;ev 13"],
        [EnbCameraManager.State.Tractor, "set loot 40;ev 15"],
        [EnbCameraManager.State.TakeOff, "ev 17"],
        [EnbCameraManager.State.Emote, "ev 20"],
        [EnbCameraManager.State.Rescue, "ev 23"],
    ];

    [Theory]
    [MemberData(nameof(States))]
    public void APictureMakesNothing(EnbCameraManager.State state, string start)
    {
        using var world = new EnbCameraTestWorld();
        world.Play("obj 9 1 30 0 0 0", "fixed 9 1000 -2000 300 0 0 0 1 0 0 0", "pic 9 ship 0 0 0 0 0 0 1", "obj 20 37 60 0 0 0", "fixed 20 60000 1500 -200 0 0 0 1 0 0 0", "obj 40 2 300 0 0 0", "fixed 40 9000 4000 -1000 0 0 0 1 0 0 0",
            "obj 30 11 400 0 0 0", "fixed 30 60000 -2500 250 0 0 0 1 0 0 0", "pic 20 Port 4000 1500 -200 0 0 0 1", "ini PORT EX 50", "ini PORT Bone bay", "run 3 16");
        world.Play(start.Split(';'));
        world.Play("run 5 16");
        Assert.Equal((state, state is EnbCameraManager.State.Land or EnbCameraManager.State.Dock or EnbCameraManager.State.PlanetLand or EnbCameraManager.State.TakeOff), (world.Camera.Current, world.Client.IsCameraAway));
        Step(world, 10);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Step(world, 60);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(state, world.Camera.Current);
    }

    private static void Step(EnbCameraTestWorld world, int count)
    {
        for (int i = 0; i < count; i++)
        {
            world.Client.FrameTime += 16;
            world.Camera.Process();
        }
    }
}
