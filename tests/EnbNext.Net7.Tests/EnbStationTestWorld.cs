using System.Numerics;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>A whole client in a station, for the tests of its view: the client makes itself and the view, from the packet 0x4F on, as the game does. The rooms are doubles (the real ones: EnbStationRoomTests): windows with the installed model of the room.</summary>
internal static unsafe class EnbStationTestWorld
{
    /// <summary>A room: it says what the view does with it.</summary>
    internal sealed class Room(EnbStationView view, int room, string model, List<string> log) : EnbMeshWindow(new EnbBridgeInterfaceMesh(model, 1), view, in view.Layer80, 0x224), IEnbStationRoom
    {
        public readonly string Model = model;
        public readonly List<string> Said = [];
        public int Steps;
        public bool Gone;
        public EnbMeshWindow Window => this;
        public bool Byte18C { get; set; }
        public int RoomAC => room;
        bool IEnbServerRoom.Open7C => Open7C;
        public void PutAvatar(uint id, float orient, Vector3 position, int action) => log.Add($"put {id} into {room}");
        public void MoveAvatar(uint id, int to) => log.Add($"move {id} to {to}");
        public void ReplaceAvatar(uint id, EnbAvatarData* looks) => log.Add("looks of " + id);
        public void Leave() => log.Add("leave " + room);
        public void Return() => log.Add("return " + room);
        public void SetDoing(int what) => log.Add($"doing {what} in {room}");
        public void ShowPlayerAnew() => log.Add("anew in " + room);
        public void Say(ReadOnlySpan<byte> text) => Said.Add(EnbRslSoundSystem.Text(text));

        public override void Load()
        {
            log.Add($"load {room} {Model}");
            base.Load();
        }

        public override void Open()
        {
            log.Add("open " + room);
            base.Open();
        }

        public override void Close()
        {
            log.Add("close " + room);
            base.Close();
        }

        public override void Step()
        {
            Steps++;
            base.Step();
        }

        protected override void Destruct()
        {
            Gone = true;
            base.Destruct();
        }
    }

    internal sealed class View(EnbSClient client, int station, List<string> log) : EnbStationView(client, station)
    {
        protected override IEnbStationRoom? MakeRoom(int room, string model) => new Room(this, room, model, log);
    }

    /// <summary>The client of the game, whose station has rooms.</summary>
    internal class Guest : EnbSClient, IEnbInterfaceClient, IEnbMainViewSClient
    {
        /// <summary>In the place of the text for those who made the game.</summary>
        public IEnbDebugTextObject? Texts { get; set; }
        IEnbDebugTextObject? IEnbMainViewSClient.Text13C4 => Texts ?? DebugText;

        public readonly List<string> Log = [];

        /// <summary>What it says to the server of the station, by its number: 0 in, 1 out, and what the windows ask.</summary>
        public readonly List<(int Action, int Station)> Asked = [];

        /// <summary>The packet 0x2C: what, at whom, how much; and the looks he bought (0x84).</summary>
        public readonly List<(int Action, uint Target, int Value)> Actions = [];
        public readonly List<byte[]> Bought = [];
        void IEnbInterfaceClient.SendPlayerAction(int action, uint target, int value) => Actions.Add((action, target, value));
        void IEnbInterfaceClient.SendAvatarLooks(EnbClientAvatarData looks) => Bought.Add((byte[])looks.Bytes.Clone());

        public View? Station => (View?)CockpitView135C;
        protected override EnbStationView NewStationView(int station) => new View(this, station, Log);
        public override void SendStationAction(int action, int station) => Asked.Add((action, station));
        public Room RoomOf(int room) => (Room)Station!.GetRoom(room)!;
    }

    /// <summary>A packet of the server, through its own handler.</summary>
    internal static void Packet(EnbSClient client, short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        EnbPacket.Delete(packet);
    }

    /// <summary>0x4F: into the station.</summary>
    internal static void Dock(EnbSClient client, int station = 5) => Packet(client, 0x4F, new EnbPacketTestFrame().Int(station).Byte(0, 0));

    /// <summary>0x52: what there is in it: the five rooms the server knows, each with its flags, and nobody in them.</summary>
    internal static void Tell(EnbSClient client, int whose = 0, params int[] flags)
    {
        var body = new EnbPacketTestFrame().Int(whose, 5);
        for (int i = 0; i < 5; i++) body.Int(i, i < flags.Length ? flags[i] : 0, 0, 0).Float(0f, 0f, 0f);
        Packet(client, 0x52, body.Int(0).Int(0));
    }

    /// <summary>A client in space, then in the station, with its hangar on the screen.</summary>
    internal static Guest Arrive(Rig rig, Guest? guest = null)
    {
        var client = EnbSClientSequenceTests.Start(rig, guest ?? new Guest());
        client.IsLoading = false;
        client.SetMode(0);
        EnbSClientSequenceTests.Run(client, rig, 2);
        Dock(client);
        Tell(client);
        EnbSClientSequenceTests.Run(client, rig, 1);
        rig.Said.Clear();
        return client;
    }
}
