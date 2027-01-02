using System.Numerics;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The frames the port sends, recorded (Fixed/EnbNextOutgoingComparisonTests.txt) while they were the same as those of the client before it, which logged in and played with the emulator. Values made up here only.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class EnbNextOutgoingComparisonTests : IDisposable
{
    private readonly EnbSentFrames _frames = new();
    private readonly Random _random = new(281);

    public void Dispose() => _frames.Dispose();

    private EnbSClient Client => _frames.Client;
    private IEnbInterfaceClient Window => _frames.Client;
    private uint Player => _frames.Client.PlayerObjectId;
    private uint Ship => _frames.Client.ShipObjectId;
    private uint Start => (uint)_frames.Client.StartId1138;

    private uint Number() => _random.Next(4) switch { 0 => (uint)_random.Next(5), 1 => uint.MaxValue - (uint)_random.Next(3), _ => (uint)_random.NextInt64(1L << 32) };
    private byte Byte() => (byte)_random.Next(256);
    private bool Yes() => _random.Next(2) == 0;

    // Letters of Latin-1, none of them 0.
    private string Name(int most = 24)
    {
        var text = new char[_random.Next(most + 1)];
        for (int i = 0; i < text.Length; i++) text[i] = (char)_random.Next(1, 256);
        return new string(text);
    }

    private delegate void WithText(byte* text);

    private static void Give(string text, WithText to)
    {
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0")) to(p);
    }

    /// <summary>A few hundred rounds with other ids each: one frame a round, with this opcode, and all of them as recorded.</summary>
    private void Same(int opcode, Action send)
    {
        var all = new StringBuilder();
        for (int i = 0; i < 200; i++)
        {
            (Client.PlayerObjectId, Client.ShipObjectId, Client.StartId1138) = (Number(), Number(), (int)Number());
            send();
            string frame = Assert.Single(_frames.Take());
            Assert.StartsWith($"{opcode:X2} ", frame, StringComparison.Ordinal);
            all.AppendLine(frame);
        }
        NextFixed.Is($"{opcode:X2}", Encoding.ASCII.GetBytes(all.Replace("\r", "").ToString()));
    }

    [Fact]
    public void TheFlightIsTheSame()
    {
        Same(0x12, () => { float f = _random.NextSingle() * 2 - 1; Window.SendTurn(f); });
        Same(0x13, () => { float f = _random.NextSingle() * 2 - 1; Window.SendTilt(f); });
        Same(0x14, () => { byte b = Byte(); Window.SendMove(b); });
        Same(0x51, () => { Window.SendLootRequest(); });
        Same(0x8D, () => { Window.SendRescueDetailsRequest(); });
        Same(0x8F, () => { Window.SendRescueRequest(true); });
        Same(0x8E, () => { bool on = Yes(); Window.SendDistressBeacon(on); });
        var view = Client.MainView1354 = new EnbMainView();
        var radar = new EnbRadarSystem(Client);
        view.Radar80 = radar;
        try
        {
            Same(0x9B, () =>
            {
                radar.Warp40.List.Ids.Clear();
                var way = Enumerable.Range(0, _random.Next(9)).Select(_ => Number()).ToArray();
                foreach (uint id in way) radar.Warp40.List.Ids.Append(id);
                Window.SendWarp();
            });
        }
        finally
        {
            Client.MainView1354 = null;
            view.Radar80 = null;
            radar.Destroy();
        }
    }

    [Fact]
    public void ActionsAndItemsAreTheSame()
    {
        Client.ActiveView1350 = Client.CockpitView135C = new EnbPacketTestClient.Cockpit(); // in space the vault is only looked at
        // The action is a signed byte in retail's constructor and a number in Next's writer: alike for all there are (0 to 0x1E).
        Same(0x2C, () => { var (a, t, v) = (_random.Next(0x20), Number(), Number()); Window.SendPlayerAction(a, t, (int)v); });
        Same(0x2D, () => { var (a, n, v) = (_random.Next(0x20), Name(), Number()); Give(n, p => Window.SendPlayerActionByName(a, p, (int)v)); });
        Same(0x5A, () => { var (t, k) = (Number(), Number()); Window.SendVerbRequest(t, (int)k); });
        Same(0x27, () => { var (a, b, c, d, e) = (Number(), Number(), Number(), Number(), Number()); Window.SendInventoryTransaction((int)a, (int)b, (int)c, (int)d, (int)e); });
        Same(0x28, () => { var (a, b, c, d, r) = (Number(), Number(), Number(), Number(), Yes()); Window.SendInventorySort((int)a, (int)b, (int)c, (int)d, r); });
        Same(0x29, () => { var (k, s, m, on) = (Byte(), Byte(), Number(), Yes()); Window.SendItemState(k, s, m, on); });
        Same(0x5D, () => { var (i, s) = (Byte(), Byte()); Window.SendUseItem(i, s); });
        Same(0x18, () => { uint m = Number(); Window.SendTargetsTarget(m); });
        Same(0x57, () => { uint s = Number(); Window.SendTrainSkill((int)s); });
        Same(0x58, () => { uint a = Number(); Window.SendAbility((int)a); });
        Same(0x68, () => { var (a, n) = (Number(), Name()); Give(n, p => Window.SendGadgetControl((int)a, p)); });
    }

    [Fact]
    public void WhatIsSaidIsTheSame()
    {
        Same(0x33, () =>
        {
            var (kind, text, other) = (Byte(), Name(200), Yes() ? Name() : null);
            Give(text, t => { if (other == null) Window.SendLine(t, kind, null); else Give(other, o => Window.SendLine(t, kind, o)); });
        });
        Same(0xA3, () =>
        {
            var (what, a, b, c) = (_random.Next(0x1F), Name(), Name(), Name());
            Give(a, p => Give(b, q => Give(c, r => Window.SendChatRequest(what, p, q, r))));
        });
        Same(0x5E, () =>
        {
            byte[] stream = [.. Enumerable.Range(0, _random.Next(40)).Select(_ => Byte()), 8, 0, 0, 0];
            EnbPersonSaysPacket packet;
            fixed (byte* p = stream) { EnbPersonSaysPacket.Construct(&packet, Player, p, stream.Length, 1, null); Client.SendPacket(&packet.Base); }
        });
        Same(0xC0, () => { var (a, y) = (Number(), Yes()); Client.SendActionAnswer(a, y); });
        Same(0xA1, () => { uint k = Number(); Window.SendShipEmote((int)k); });
        Same(0x55, () => { byte b = Byte(); Window.SendTalkAction(b); });
        Same(0x88, () => { var (k, s, t, l) = (Number(), Name(), Name(200), Name()); Give(s, p => Give(t, q => Give(l, r => Window.SendPetition((int)k, p, q, r)))); });
    }

    [Fact]
    public void TheGroupAndTheGuildAreTheSame()
    {
        Same(0xBC, () => { var (m, w) = (Number(), Number()); Window.SendGroupRequest(m, (int)w); });
        Same(0x2E, () => { var (w, on) = (Number(), Yes()); Window.SendOption((int)w, on); });
        Same(0xC5, () => { var (n, y) = (Name(), Yes()); Give(n, p => Window.SendGuildLeaderAnswer(p, y)); });
        Same(0xC9, () => { bool y = Yes(); Window.SendGuildRecruitAnswer(y); });
        Same(0xCD, () => { var (a, n) = (Number(), Name()); Give(n, p => Window.SendGuildAction((int)a, p)); });
        Same(0xD4, () => { Window.SendGuildRanksRequest(); });
        Same(0xE8, () => { uint p = Number(); Window.SendBonusPoints((int)p); });
        Same(0xEC, () => { var (id, n, e) = (Number(), Name(), Yes()); Give(n, p => Window.SendMasterList(false, id, p, e)); });
        Same(0xED, () => { var (id, n, e) = (Number(), Name(), Yes()); Give(n, p => Window.SendMasterList(true, id, p, e)); });
    }

    [Fact]
    public void TheStationAndTheLaboratoryAreTheSame()
    {
        Same(0x4E, () => { var (a, s) = (Byte(), Number()); Client.SendStationAction(a, (int)s); });
        Same(0x79, () => { uint m = Number(); Window.SendManufacturingMode((int)m); });
        Same(0x7A, () => { uint c = Number(); Window.SendManufacturingCategory((int)c); });
        Same(0x7B, () => { uint i = Number(); Window.SendManufactureItem((int)i); });
        Same(0x7C, () => { uint i = Number(); Window.SendRefineryItem((int)i); });
        Same(0x7E, () => { uint a = Number(); Window.SendManufactureAction((int)a); });
        Same(0x80, () => { var (on, l) = (Yes(), Number()); Window.SendTechLevelFilter(on, l); });
        Same(0x86, () => { uint m = Number(); Window.SendMissionForfeit((int)m); });
        Same(0x87, () => { uint m = Number(); Window.SendMissionDismissal((int)m); });
        Same(0x9D, () =>
        {
            var (room, heading, place, doing) = (_random.Next(-1, 40), _random.NextSingle(), new Vector3(_random.NextSingle(), -_random.NextSingle(), 300f * _random.NextSingle()), Number());
            Window.SendStationPlace(room, heading, place, (int)doing);
        });
        Same(0x9F, () => { var (to, from) = (_random.Next(-1, 40), _random.Next(-1, 40)); Window.SendRoomChange(to, from); });
        Same(0xB9, () => { Window.LogOff0074BB50(0); });
        Same(0x65, () =>
        {
            uint what = Number();
            EnbIdAndNumberPacket packet;
            EnbIdAndNumberPacket.Construct(&packet, EnbIdAndNumberPacket.TriggerTable, Player, what);
            Client.SendPacket(&packet.Base);
        });
    }

    [Fact]
    public void TheMapAndTheSmallOnesAreTheSame()
    {
        Same(0x98, () =>
        {
            var (type, data, channel, all) = (Number(), Enumerable.Range(0, _random.Next(1, 300)).Select(_ => Byte()).ToArray(), Number(), Yes());
            EnbGalaxyMapSentPacket packet;
            fixed (byte* p = data)
            {
                EnbByteBuffer body = default;
                body.ConstructView(p, data.Length, 0x400, false);
                EnbGalaxyMapSentPacket.Construct(&packet, (int)type, &body, (int)channel, all);
            }
            Client.SendPacket(&packet.Base);
            EnbGalaxyMapSentPacket.Destruct(&packet);
        });
        Same(0x1A, () =>
        {
            var (a, b, c) = (Number(), Number(), Number());
            EnbDebugPacket packet;
            EnbDebugPacket.Construct(&packet, a, (int)b, (int)c);
            Client.SendPacket(&packet.Base);
        });
        Same(0x06, () =>
        {
            uint id = Number();
            EnbStartAckPacket packet;
            EnbStartAckPacket.Construct(&packet, (int)id);
            Client.SendPacket(&packet.Base);
        });
        Same(0x17, () =>
        {
            uint id = Number();
            EnbRequestTargetPacket packet;
            EnbRequestTargetPacket.Construct(&packet, Player, id);
            Client.SendPacket(&packet.Base);
        });
        uint clock = 0;
        EnbTimerOrigin.Reset(() => clock);
        try
        {
            EnbTimerOrigin.GetMilliseconds();
            Same(0x44, () =>
            {
                clock = Number();
                EnbRequestTimePacket packet;
                EnbRequestTimePacket.Construct(&packet);
                Client.SendPacket(&packet.Base);
            });
        }
        finally { EnbTimerOrigin.Reset(); }
    }

    private static readonly string[] s_words = ["", "Bo", "Tester", "sk_01"];

    private EnbClientAvatarData Looks(string? skeleton)
    {
        var port = new EnbClientAvatarData { Text = skeleton == null ? null : Encoding.ASCII.GetBytes(skeleton) };
        _random.NextBytes(port.Bytes);
        // Numbers that are none lose bits on their way through a float; both names end with 0.
        for (int o = 0x30; o < 0x9C; o += 4) BitConverter.GetBytes(_random.NextSingle()).CopyTo(port.Bytes, o);
        foreach (int o in new[] { 0xD4, 0xE8 }) { port.Bytes.AsSpan(o, 0x14).Clear(); Encoding.ASCII.GetBytes(s_words[_random.Next(4)]).CopyTo(port.Bytes, o); }
        return port;
    }

    private static EnbShipData* Ship1()
    {
        var ship = EnbRetailHeap.AllocateMemory<EnbShipData>();
        EnbShipData.Construct(ship);
        for (int i = 0; i < 0x1A; i++) ship->Name[i] = (byte)(i + 1);
        return ship;
    }

    [Fact]
    public void TheLooksOfThePersonAndTheShipAreTheSame()
    {
        Same(0x84, () =>
        {
            Window.SendAvatarLooks(Looks(s_words[_random.Next(4)]));
        });
        var ship = Ship1();
        Same(0x82, () =>
        {
            (ship->Hull, ship->Wing, ship->Field44) = ((int)Number(), (int)Number(), (int)Number());
            Window.SendShipLooks(ship);
        });
        EnbRetailHeap.FreeMemory(ship);
    }

    [Fact]
    public void ASectorIsJoinedWithTheSameBytes()
    {
        uint clock = 0;
        EnbTimerOrigin.Reset(() => clock);
        try
        {
            EnbTimerOrigin.GetMilliseconds();
            Same(0x02, () =>
            {
                clock = Number();
                // As the server's 0x6F or 0x3A have it: who, which sector, and the level of a helper.
                var wire = new byte[0x40];
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(wire.AsSpan(0x10), Number() | 1);
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(wire.AsSpan(0x14), Number());
                BitConverter.TryWriteBytes(wire.AsSpan(0x1C), _random.Next(200));
                "MY_Avatar_Ticket"u8.CopyTo(wire.AsSpan(0x2C));
                EnbSectorJoinData join;
                EnbSectorJoinData.Construct(&join, 0);
                fixed (byte* p = wire)
                {
                    EnbByteBuffer from = default;
                    from.ConstructView(p, EnbSectorJoinData.WireSize, 0x400, false);
                    EnbSectorJoinData.Table->Read(&join, &from);
                }
                string? master = Yes() ? null : s_words[1 + _random.Next(3)];
                EnbSectorJoinPacket packet;
                if (master == null) EnbSectorJoinPacket.Construct(&packet, &join, null, 0);
                else fixed (byte* p = Encoding.ASCII.GetBytes(master + "\0")) EnbSectorJoinPacket.Construct(&packet, &join, p, 0);
                Client.SendPacket(&packet.Base);
                EnbSectorJoinPacket.Destruct(&packet);
            });
        }
        finally { EnbTimerOrigin.Reset(); }
    }

    /// <summary>The way in: what goes over the line to the global server.</summary>
    [Fact]
    public void TheGlobalServerHearsWhatNextTellsIt()
    {
        fixed (byte* p = "tester-0123-xyz\0"u8, second = "123456\0"u8) EnbLoginSends.Ticket(_frames.Connection, p, second);
        NextFixed.Shown("ticket", _frames.Take());
        var looks = Looks("sk_01");
        EnbLoginSends.Enter(_frames.Connection, 3);
        EnbLoginSends.Delete(_frames.Connection, 4);
        var ship = Ship1();
        fixed (byte* p = "tester\0"u8) EnbLoginSends.Create(_frames.Connection, 7, 2, p, looks, ship, true);
        EnbRetailHeap.FreeMemory(ship);
        NextFixed.Shown("enter, delete, create", _frames.Take());
    }
}
