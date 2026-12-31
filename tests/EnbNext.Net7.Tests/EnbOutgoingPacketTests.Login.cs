using System.Buffers.Binary;
using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

// The way in. Every name and ticket here is made up.
public sealed unsafe partial class EnbOutgoingPacketTests
{
    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes);

    [Fact]
    public void TheGlobalServerIsToldTheVersionAndTheTicket()
    {
        using var frames = new EnbSentFrames();
        Span<byte> a = stackalloc byte[32], b = stackalloc byte[32];
        EnbLoginSends.Ticket(frames.Connection, Text(a, "abc-1"), Text(b, "123456"));                       // the line has made its blocks
        frames.Take();
        uint before = Blocks;
        EnbLoginSends.Version(frames.Connection);
        EnbLoginSends.Ticket(frames.Connection, Text(a, "abc-1"), Text(b, "123456"));
        EnbLoginSends.Ticket(frames.Connection, Text(a, ""), Text(b, "x"));
        Assert.Equal(["00 0000002A00000000", "6D 06000000" + "6162632D3100" + "07000000" + "31323334353600", "6D 0100000000" + "020000007800"], frames.Take());
        Assert.Equal(before, Blocks);
    }

    [Fact]
    public void ACharacterIsChosenAndTakenAway()
    {
        using var frames = new EnbSentFrames();
        EnbLoginSends.Enter(frames.Connection, 0x01020304);
        EnbLoginSends.Delete(frames.Connection, 4);
        Assert.Equal(["6E 01020304", "71 00000004"], frames.Take());
    }

    private static EnbClientAvatarData Looks(string? skeleton)
    {
        var looks = new EnbClientAvatarData { Text = skeleton == null ? null : Encoding.ASCII.GetBytes(skeleton) };
        for (int i = 8; i < looks.Bytes.Length; i++) looks.Bytes[i] = (byte)i;
        return looks;
    }

    // 004BF260: the two names, the numbers and choices, the colours, the skeleton with its 0, the weights.
    private static byte[] Written(EnbClientAvatarData looks)
    {
        var d = looks.Bytes;
        return [.. d[0xD4..0xFC], .. d[8..0xE], .. d[0x10..0x2E], .. d[0x30..0xAC], .. looks.Text ?? [], 0, .. d[0xAC..0xD4]];
    }

    private static EnbShipData* Ship()
    {
        var ship = EnbRetailHeap.AllocateMemory<EnbShipData>();
        EnbShipData.Construct(ship);
        for (int i = 0; i < 0x1A; i++) ship->Name[i] = (byte)(0x41 + i);
        (ship->Race, ship->Profession, ship->Hull, ship->Wing, ship->Field44) = (1, 2, 3, 4, 5);
        return ship;
    }

    private static byte[] Written(EnbShipData* ship)
    {
        EnbByteBuffer to = default;
        to.Construct(EnbShipData.WireSize, 0x400);
        EnbShipData.Table->Write(ship, &to);
        byte[] bytes = new ReadOnlySpan<byte>(to.Data, to.Length).ToArray();
        to.Destruct();
        return bytes;
    }

    [Theory]
    [InlineData("Tester", null)]
    [InlineData("Tester", "sk_01")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789", "x")]
    public void ACharacterIsMadeInAFrameOfOneSize(string user, string? skeleton)
    {
        using var frames = new EnbSentFrames();
        var ship = Ship();
        var looks = Looks(skeleton);
        var name = Encoding.ASCII.GetBytes(user + "\0");
        fixed (byte* p = name) EnbLoginSends.Create(frames.Connection, 1, 3, p, looks, ship, true);         // the line has made its blocks
        frames.Take();
        // What a block of that size held before must not go out.
        var held = (byte*)EnbRetailHeap.AllocateMemory(0x21B);
        new Span<byte>(held, 0x21B).Fill(0xEE);
        EnbRetailHeap.FreeMemory(held);
        uint before = Blocks;
        fixed (byte* p = name) EnbLoginSends.Create(frames.Connection, 0x01020304, 3, p, looks, ship, true);
        var body = new List<byte> { 1, 2, 3, 4, 0, 0, 0, 3, 0, 0, 0, 1 };
        body.AddRange(name.Take(Math.Min(user.Length, 0x40)));
        body.AddRange(new byte[12 + 0x41 - body.Count]);
        byte[] person = Written(looks), vessel = Written(ship);
        Assert.Equal((0xF1 + (skeleton?.Length ?? 0), EnbShipData.WireSize), (person.Length, vessel.Length));
        body.AddRange(person);
        body.AddRange(vessel);
        body.AddRange(new byte[0x21B - body.Count]);
        Assert.Equal(["72 " + Convert.ToHexString(body.ToArray())], frames.Take());
        Assert.Equal(before, Blocks);
        // What is written is what 0x61 reads: the same person.
        EnbAvatarData again;
        EnbAvatarData.Construct(&again);
        fixed (byte* p = person)
        {
            EnbByteBuffer from = default;
            from.ConstructView(p, person.Length, 0x400, false);
            EnbAvatarData.Table->Read(&again, &from);
            Assert.Equal(person.Length, from.Position);
        }
        Assert.Equal(person.Length, EnbAvatarData.Table->Size(&again));
        Assert.Equal((skeleton ?? "", 0x57, 0xD3), (again.Text.ToString(), again.Bytes[0x57], again.Bytes[0xD3]));
        again.Destruct();
        EnbRetailHeap.FreeMemory(ship);
    }

    [Fact]
    public void WithoutLooksThePersonIsAsTheConstructorMakesIt()
    {
        var saved = new EnbReadFiles();
        EnbReadFiles.Looks = EnbNext.Assets.EnbRetailIniDocument.Parse("");
        try
        {
            using var frames = new EnbSentFrames();
            var ship = Ship();
            Span<byte> a = stackalloc byte[32];
            EnbLoginSends.Create(frames.Connection, 1, 0, Text(a, "T"), null, ship, false);
            string sent = Assert.Single(frames.Take());
            Assert.Equal((3 + 2 * 0x21B, "000000010000000000000000" + "5400"), (sent.Length, sent[3..31]));
            Assert.Equal(Hex("player\0"u8), sent.Substring(3 + 2 * 0x4D, 14));
            EnbRetailHeap.FreeMemory(ship);
        }
        finally { saved.Dispose(); }
    }

    // A block that was given back stays where it was: the pages of the heap never go. The link of the free list lies over its first four bytes.
    private static byte[] Left(byte* block, int size) => new ReadOnlySpan<byte>(block + 4, size - 4).ToArray();

    [Fact]
    public void NothingOfATicketOrANameIsLeftInTheBlocksThatAreGivenBack()
    {
        const string ticket = "made-up-ticket-0123456789", second = "made-up-second-9876543210", member = "MadeUpMember0123456789";
        Span<byte> a = stackalloc byte[32], b = stackalloc byte[32];
        EnbGlobalConnectPacket connect;
        EnbGlobalConnectPacket.Construct(&connect, Text(a, ticket), Text(b, second));
        byte* first = connect.Ticket, other = connect.Second;
        Assert.Equal((ticket[4..] + "\0", second[4..] + "\0"), (Encoding.ASCII.GetString(Left(first, ticket.Length + 1)), Encoding.ASCII.GetString(Left(other, second.Length + 1))));
        EnbGlobalConnectPacket.Destruct(&connect);
        Assert.Equal(new byte[ticket.Length - 3], Left(first, ticket.Length + 1));
        Assert.Equal(new byte[second.Length - 3], Left(other, second.Length + 1));

        EnbReferralPacket referral;
        EnbReferralPacket.Construct(&referral, Text(a, member));
        first = referral.Member.CStr();
        Assert.Equal(member[4..], Encoding.ASCII.GetString(Left(first, member.Length)));
        EnbReferralPacket.Destruct(&referral);
        Assert.Equal(new byte[member.Length - 4], Left(first, member.Length));
    }

    [Fact]
    public void WhoToldOfTheGameIsNamed()
    {
        using var frames = new EnbSentFrames();
        Span<byte> a = stackalloc byte[32];
        EnbLoginSends.Referral(frames.Connection, Text(a, "Friend7"));
        frames.Take();
        uint before = Blocks;
        EnbLoginSends.Referral(frames.Connection, Text(a, "Friend7"));
        EnbLoginSends.Referral(frames.Connection, Text(a, ""));
        Assert.Equal(["77 0700" + Hex("Friend7"u8), "77 0000"], frames.Take());
        Assert.Equal(before, Blocks);
    }

    private static EnbSectorJoinData Join(byte ticket)
    {
        EnbSectorJoinData join;
        EnbSectorJoinData.Construct(&join, 0x01020304);
        (join.Field08, join.Field0C, join.Id, join.Sector) = (0x05060708, 0x090A0B0C, 0x1112131415161718, 0x21222324);
        for (int i = 0; i < 5; i++) join.Fields1C[i] = 0x31000000u + (uint)i;
        for (int i = 0; i < 0x14; i++) ((byte*)join.Ticket)[i] = ticket == 0 ? (byte)0 : (byte)(ticket + i);
        return join;
    }

    // 008C1780: all in network order but the ticket; of the id the two halves alone change places.
    private const string JoinHead = "01020304" + "05060708" + "090A0B0C" + "1413121118171615" + "21222324" + "31000000" + "31000001" + "31000002" + "31000003" + "31000004";

    [Fact]
    public void ASectorIsJoined()
    {
        var frames = new EnbSentFrames();
        uint clock = 5000;
        EnbTimerOrigin.Reset(() => clock);
        try
        {
            EnbTimerOrigin.GetMilliseconds();
            var join = Join(0x81);
            var none = Join(0);
            EnbMasterJoinPacket master;
            EnbMasterJoinPacket.Construct(&master, &join);
            frames.Client.SendPacket(&master.Base);
            Assert.Equal("35 " + JoinHead + "8182838485868788898A8B8C8D8E8F9091929394", Assert.Single(frames.Take()));
            EnbMasterJoinPacket.Destruct(&master);
            EnbSectorJoinPacket sector;
            new Span<byte>(&sector, sizeof(EnbSectorJoinPacket)).Fill(0xEE);
            Span<byte> a = stackalloc byte[32];
            EnbSectorJoinPacket.Construct(&sector, &none, null, 0);
            clock += 0x01020304;                                                // the time is that of the envelope
            frames.Client.SendPacket(&sector.Base);
            Assert.Equal("02 " + JoinHead + new string('0', 40) + "04030201" + new string('0', 2 * 0x41) + "00000000", Assert.Single(frames.Take()));
            EnbSectorJoinPacket.Destruct(&sector);
            EnbSectorJoinPacket.Construct(&sector, &join, Text(a, "GM"), 0x0A0B0C0D);
            frames.Client.SendPacket(&sector.Base);
            Assert.Equal("02 " + JoinHead + "8182838485868788898A8B8C8D8E8F9091929394" + "04030201" + "474D" + new string('0', 2 * 0x3F) + "0D0C0B0A", Assert.Single(frames.Take()));
            // The ticket is gone from the packets, not from its owner.
            EnbSectorJoinPacket.Destruct(&sector);
            Assert.Equal((0u, 0u, 0x84838281u), (sector.Join.Ticket[0], master.Join.Ticket[4], join.Ticket[0]));
        }
        finally
        {
            EnbTimerOrigin.Reset();
            frames.Dispose();
        }
    }

    [Theory]
    [InlineData(0x02, true)]
    [InlineData(0x35, true)]
    [InlineData(0x6D, true)]
    [InlineData(0x72, true)]
    [InlineData(0x77, true)]
    [InlineData(0x33, false)]
    public void AnEnvelopeWithANameOrATicketIsClearedBeforeItGoes(short opcode, bool cleared)
    {
        byte* body = stackalloc byte[0x20];
        new Span<byte>(body, 0x20).Fill(0xAB);
        var envelope = EnbRetailHeap.AllocateMemory<EnbPacketEnvelope>();
        envelope->Opcode = opcode;
        envelope->Buffer.ConstructView(body, 0x20, 0x400, false);
        EnbPacketEnvelope.Delete(envelope);
        Assert.Equal(cleared ? 0x20 : 0, new ReadOnlySpan<byte>(body, 0x20).Count((byte)0));
    }

    [Fact]
    public void TheNameIsClearedWithThePacketOfANewCharacter()
    {
        var ship = Ship();
        Span<byte> a = stackalloc byte[32];
        EnbCreateAvatarPacket packet;
        new Span<byte>(&packet, sizeof(EnbCreateAvatarPacket)).Fill(0xEE);
        EnbCreateAvatarPacket.Construct(&packet, 1, 0, Text(a, "Tester"), Looks(null), ship, false);
        Assert.Equal("54657374" + "6572" + new string('0', 2 * 0x3B), Hex(new ReadOnlySpan<byte>(packet.UserName, 0x41)));     // nothing of what the memory held
        EnbCreateAvatarPacket.Destruct(&packet);
        Assert.Equal((0, 0), (packet.UserName[0], packet.UserName[5]));
        EnbRetailHeap.FreeMemory(ship);
    }
}
