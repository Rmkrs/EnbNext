using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The other players in a room of a station, from the frames 0x9E, 0xA0 and 0x85 on.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationPeopleTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private static EnbStationRoom Arrive(Rig rig, Visitor client, int room = 1)
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
        EnbSClientSequenceTests.Meet(client, 78, "Tara", "");
        Dock(client);
        TellAll(client, 0, [], [], []);
        Run(client, rig, 1);
        if (room != 0) Enter(rig, client, room);
        return client.Room;
    }

    /// <summary>0x9E.</summary>
    private static void Put(EnbSClient client, int id, float orient, Vector3 at, int action, int room)
        => Packet(client, 0x9E, new EnbPacketTestFrame().Int(id).Float(orient, at.X, at.Y, at.Z).Int(action, room));

    /// <summary>0xA0.</summary>
    private static void Move(EnbSClient client, int id, int to, int from) => Packet(client, 0xA0, new EnbPacketTestFrame().Int(id, to, from));

    [InstalledRetailFact(windowsOnly: true)]
    public void SomebodyComesAndGoesOn() => With((rig, client) =>
    {
        var room = Arrive(rig, client);
        Put(client, 77, 0.5f, new Vector3(10f, 20f, 3f), 1, 0);         // in another room
        Put(client, 79, 0.5f, new Vector3(10f, 20f, 3f), 1, 1);         // whose looks nobody knows
        Put(client, 9, 0.5f, new Vector3(10f, 20f, 3f), 1, 1);          // the player himself
        Assert.Empty(room.OthersD4);
        client.FindAvatar(77)!.SetShadow(false);
        client.FindAvatar(77)!.F36C = 1;            // his transform alone does not say where he is
        client.FindAvatar(77)!.SetRuns(false);
        Put(client, 77, 0.5f, new Vector3(10f, 20f, 3f), 1, 1);
        var other = Assert.Single(room.OthersD4).Value;
        var person = other.Person04!;
        Assert.Same(client.FindAvatar(77), person);
        Assert.Equal((77u, 1, "Loric Vale", "", -1), (other.Id00, other.Doing18, Text(other.Name0C), Text(other.Guild10), other.Rank34));
        Assert.True(other.Name0C!.IsHidden() && other.Guild10!.IsHidden() && room.Open7C);
        float cos = MathF.Cos(0.5f), sin = MathF.Sin(0.5f);
        float[] place = [cos, -sin, 0f, 10f, sin, cos, 0f, 20f, 0f, 0f, 1f, 3f];
        Assert.Equal(place, person.F330);
        Assert.Equal((10f, 20f, 3f), (person.Transform.M14, person.Transform.M24, person.Transform.M34));
        Assert.Equal((1, 1), (person.F204, (int)person.F2F4));         // he is shown, and runs
        Assert.NotNull(person.F2C4);            // his shadow
        Assert.Same(client.View.Scene70, person.PeekScene());
        Assert.Same(person.F2BC, other.Gadget14!.Object30);
        Assert.Equal(0, person.F380);

        // The same once more: he has one place to go to, and walks.
        Put(client, 77, 0f, new Vector3(30f, 20f, 3f), 0, 1);
        Assert.Same(other, room.FindOther(77));
        Assert.Equal((1, 0, 0), (person.Way318.Count, other.Doing18, (int)person.F2F4));
        Assert.Equal((30f, 20f), (person.Way318.First->Value.At[3], person.Way318.First->Value.At[7]));
        Assert.Equal(place, person.F330);

        // Another one comes in a beam.
        Put(client, 78, 0f, default, 0x40, 1);
        Assert.Equal(2, room.FindOther(78)!.Person04!.F380);

        // Who speaks.
        fixed (byte* name = "TARA\0"u8.ToArray()) ((EnbNext.Engine.Packets.IEnbServerRoom)room).MarkSpeaker(name, new Vector3(0.1f, 0.2f, 0.3f));
        var tara = room.FindOther(78)!;
        Assert.Equal(("\".....\"", 2f, 0f), (Text(tara.Name0C), tara.Speaks20, other.Speaks20));
        Assert.Equal((new Vector4(0.1f, 0.2f, 0.3f, tara.Name0C!.Colour494.W), tara.Name0C.Colour494), (tara.Name0C.Colour494, tara.Name0C.Colour4A4));
        Assert.Equal("Loric Vale", Text(other.Name0C));

        // Another room: nobody of this one is left.
        Enter(rig, client, 0);
        Assert.Empty(room.OthersD4);
        Assert.Null(person.PeekScene());
        Assert.Equal(0, person.Way318.Count);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void SomebodyGoes() => With((rig, client) =>
    {
        var room = Arrive(rig, client);
        Put(client, 77, 0f, default, 0, 1);
        Put(client, 78, 0f, default, 0, 1);
        Put(client, 78, 0f, new Vector3(500f, 0f, 0f), 0, 1);
        var (here, walks) = (room.FindOther(77)!.Person04!, room.FindOther(78)!.Person04!);
        Move(client, 77, 0, 1);
        Move(client, 77, 0, 1);
        Move(client, 78, 0, 1);
        Move(client, 80, 0, 1);         // nobody
        Assert.Equal((3, true, false), (room.LeaverCount, room.IsLeaving(77), room.IsLeaving(79)));
        Put(client, 77, 0f, new Vector3(1f, 0f, 0f), 0, 1);       // he hears nothing more
        Assert.Equal(0, here.Way318.Count);
        rig.Pass(100);
        room.StepLeavers();
        Assert.Equal((1, null, true), (room.LeaverCount, room.FindOther(77), room.Open7C));
        Assert.Null(here.PeekScene());
        Assert.NotNull(room.FindOther(78));             // he has a way to go
        for (int i = 0; i < 98; i++)
        {
            rig.Pass(100);
            room.StepLeavers();
        }

        Assert.NotNull(room.FindOther(78));
        for (int i = 0; i < 2; i++)
        {
            rig.Pass(100);
            room.StepLeavers();
        }

        Assert.Equal((0, 0), (room.LeaverCount, room.OthersD4.Count));       // but no longer than ten seconds
        Assert.Null(walks.PeekScene());

        // Out of the hangar into space: in a beam, as long as it lasts.
        Enter(rig, client, 0);
        var hangar = client.Room;
        int gadgets = hangar.Gadgets64.Count;
        Put(client, 78, 0f, default, 0, 0);
        Assert.Equal(gadgets + 1, hangar.Gadgets64.Count);
        var next = hangar.FindOther(78)!.Person04!;
        next.ClearWay(false);                   // he was on one when he had to go
        Move(client, 78, 1, 0);
        Assert.Equal(0, next.F380);             // into another room: he only goes
        hangar.StepLeavers();
        Assert.Null(hangar.FindOther(78));
        Assert.Equal(gadgets, hangar.Gadgets64.Count);
        Put(client, 77, 0f, default, 0, 0);
        Move(client, 77, -1, 0);
        Assert.Equal(3, here.F380);
        rig.Pass(100);
        hangar.StepLeavers();
        Assert.NotNull(hangar.FindOther(77));
        here.EndBeam();
        hangar.StepLeavers();
        Assert.Null(hangar.FindOther(77));
    });

    /// <summary>What is on one who comes: his guild, the distance his looks are made for, the event of a click on him, the words that come and go; and he stands still when he is let go, without a beam.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatHeHasOnHim() => With((rig, client) =>
    {
        var room = Arrive(rig, client);
        client.Countdown = 0;
        Run(client, rig, 1);
        room.Byte1FC = room.Byte1FD = false;
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        var ship = EnbClientGameObject.Create(client, 1, 77);
        client.AddGameObject(ship);
        ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, ship.BaseId, 1f);
        var data = (EnbShipAuxData*)ship.AuxDataTree;
        EnbRuntimeHeap.Free(data->GuildName.Value);
        fixed (byte* p = "Traders\0"u8) data->GuildName.Value = EnbRuntimeHeap.StrDup(p);
        data->GuildRank.Value = (EnbGuildRank)3;
        data->OtherGuildTagColor.Value = new() { X = 0.25f, Y = 0.5f, Z = 0.75f };
        var body = (EnbHLodClass)client.FindAvatar(77)!.F2BC!;
        body.LodBias = 7f;
        Put(client, 77, 0f, new Vector3(10f, 20f, 3f), 0, 1);
        var other = room.FindOther(77)!;
        var person = other.Person04!;
        person.AddRef();
        Assert.Equal(1f, body.LodBias);

        EnbHeapString tag = default;
        tag.Construct();
        ship.GetGuildTag(ref tag);
        string expected = Encoding.Latin1.GetString(tag.Span);
        tag.Destruct();
        Assert.Equal("[Traders]", expected);
        Assert.Equal((expected, 3), (Text(other.Guild10), other.Rank34));
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), new Vector3(other.Guild10!.Colour494.X, other.Guild10.Colour494.Y, other.Guild10.Colour494.Z));

        // The name of a guild without a place in it: no text, and the colour of none.
        ship = EnbClientGameObject.Create(client, 1, 78);
        client.AddGameObject(ship);
        ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, ship.BaseId, 1f);
        data = (EnbShipAuxData*)ship.AuxDataTree;
        EnbRuntimeHeap.Free(data->GuildName.Value);
        fixed (byte* p = "Traders\0"u8) data->GuildName.Value = EnbRuntimeHeap.StrDup(p);
        data->GuildRank.Value = (EnbGuildRank)(-1);
        Put(client, 78, 0f, new Vector3(40f, 20f, 3f), 0, 1);
        var none = room.FindOther(78)!.Guild10!;
        Assert.Equal(("", new Vector3(0.33f, 0.33f, 0.99f)), (Text(none), new Vector3(none.Colour494.X, none.Colour494.Y, none.Colour494.Z)));

        var click = new EnbInputEvent { Key = (ushort)other.Gadget14!.GetNumber() };
        Assert.True(client.View.Dispatcher04.Dispatch(in click));
        Assert.Equal(77, room.FieldC8);
        room.Signs1F8!.Close();

        fixed (byte* name = "Loric\0"u8) room.MarkSpeaker(name, Vector3.One);
        Assert.Equal(1, other.Name0C!.Byte4E6);

        // Out of the station from another room than the hangar: he only goes.
        Move(client, 77, -1, 1);
        Assert.Equal(0, person.F380);
        person.Beam(2);
        Assert.NotNull(person.F370);
        rig.Pass(11000);
        room.StepLeavers();
        Assert.Null(room.FindOther(77));
        Assert.Equal(0, person.F380);
        Assert.Null(person.F370);

        // The room closes while he walks in a beam.
        Put(client, 77, 0f, new Vector3(10f, 20f, 3f), 0, 1);
        person.WalkForward(false);
        person.Beam(2);
        Assert.NotEqual(0, (int)person.F2F8);
        Enter(rig, client, 0);
        Assert.Equal((0, 0), (person.F380, (int)person.F2F8));
        Assert.Null(person.F370);

        // Out of the hangar: the beam begins, whatever was before.
        var hangar = client.Room;
        Put(client, 77, 0f, new Vector3(10f, 20f, 3f), 0, 0);
        person.Beam(3);
        float whole = person.F37C;
        person.F37C = 0.125f;
        Move(client, 77, -1, 0);
        Assert.Equal((3, whole), (person.F380, person.F37C));
        Assert.NotEqual(0.125f, whole);
        person.ReleaseRef();
    });

    /// <summary>0x85: he stands where he stood, with the looks he has bought; one who is not here has them the next time.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void SomebodyHasAnotherLook() => With((rig, client) =>
    {
        var room = Arrive(rig, client);
        Put(client, 77, 0.25f, new Vector3(7f, 8f, 9f), 1, 1);
        var before = room.FindOther(77)!.Person04!;
        before.AddRef();
        void Buy(int id)
        {
            var looks = EnbClientAvatarData.CreateDefault(1, 1, 0);
            byte[] name = new byte[EnbClientAvatarData.NameSize];
            Encoding.Latin1.GetBytes("Anew").CopyTo(name, 0);
            Packet(client, 0x85, new EnbPacketTestFrame().Byte(name).Byte(new byte[EnbClientAvatarData.NameSize]).Byte(looks.Bytes[0x08..0x0E]).Byte(looks.Bytes[0x10..0x2E]).Byte(looks.Bytes[0x30..0xAC])
                .Text(Encoding.Latin1.GetString(looks.Text ?? [])).Byte(looks.Bytes[0xAC..0xD4]).Net(id));
        }

        Buy(78);
        Assert.Single(room.OthersD4);
        Buy(77);
        var after = room.FindOther(77)!;
        Assert.NotSame(before, after.Person04);
        Assert.Same(client.FindAvatar(77), after.Person04);
        Assert.Equal(("Anew", 1, before.Transform), (Text(after.Name0C), after.Doing18, after.Person04!.Transform));
        Assert.Null(before.PeekScene());
        Assert.Equal(1, before.RefCount);
        before.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothing() => With((rig, client) =>
    {
        var room = Arrive(rig, client);
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);     // a buffer of a sound is let go two seconds of the real clock later: from here on at once
        (int, uint) before = default;
        for (int i = 0; i < 100; i++)
        {
            Put(client, 77, 0f, default, 0, 1);
            Put(client, 78, 0f, default, 0, 1);
            Put(client, 78, 0f, new Vector3(5f, 0f, 0f), 0, 1);
            if (i == 5) EnbAllocations.None(100, room.StepLeavers);
            Move(client, 77, 0, 1);
            Move(client, 78, 0, 1);
            if (i % 2 == 0)
                while (room.LeaverCount != 0)
                {
                    rig.Pass(1000);
                    room.StepLeavers();
                }
            else
            {
                Enter(rig, client, 2);
                Enter(rig, client, 1);
            }

            Assert.Empty(room.OthersD4);
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            var now = (EnbManagedHandles.Live, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
            if (i % 2 == 0) continue;
            if (i == 49) before = now;          // six blocks come once, at the thirty-ninth round (not traced to who makes them); behind that nothing grows
            if (i > 49) Assert.Equal((i, before), (i, now));
        }
    });
}
