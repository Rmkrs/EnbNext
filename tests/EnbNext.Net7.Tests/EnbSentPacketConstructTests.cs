using System.Reflection;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The packets the client sends stand on the stack of who sends them, over whatever was there: their constructors have to write all that is read of them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSentPacketConstructTests(ITestOutputHelper output)
{
    private const int Room = 0x1000;

    private static void Dirty(byte* block) => new Span<byte>(block, Room).Fill(0xCD);

    private static MethodInfo? Constructor(Type type)
        => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.NonPublic).FirstOrDefault(m => m.Name == "Construct" && m.GetParameters() is [{ } self, ..] && self.ParameterType == type.MakePointerType());

    private static bool IsSent(Type type) => type is { IsValueType: true, IsEnum: false } && type.GetField("Base")?.FieldType == typeof(EnbPacket) && type.GetField("Table", BindingFlags.Public | BindingFlags.Static) is not null && Constructor(type) is not null;

    /// <summary>What a constructor is given: 0, an empty text, a list of nothing, a ship and a character as they are made.</summary>
    private static object? Argument(Type type, byte* empty, byte* ship)
        => type == typeof(EnbClientAvatarData) ? EnbClientAvatarData.Create(0, null) : !type.IsPointer ? Activator.CreateInstance(type) : Pointer.Box(type == typeof(EnbShipData*) ? ship : empty, type);

    /// <summary>Every class of a packet sent: no connection, the next number, its own table, and an envelope of the size that it says.</summary>
    [Fact]
    public void AConstructorWritesTheWholeBase()
    {
        byte* block = stackalloc byte[Room], empty = stackalloc byte[Room], ship = stackalloc byte[Room];
        int seen = 0;
        List<string> others = [];
        foreach (var type in typeof(EnbSClient).Assembly.GetTypes().Where(IsSent).OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            var constructor = Constructor(type)!;
            var arguments = constructor.GetParameters().Skip(1).Select(p => p.ParameterType).ToArray();
            if (!arguments.All(a => a.IsValueType || a.IsPointer || a == typeof(EnbClientAvatarData)))
            {
                others.Add(type.Name);
                continue;
            }
            new Span<byte>(empty, Room).Clear();
            EnbShipData.Construct((EnbShipData*)ship);
            var packet = (EnbPacket*)block;
            uint before = Next(block);
            Dirty(block);
            constructor.Invoke(null, [Pointer.Box(block, type.MakePointerType()), .. arguments.Select(a => Argument(a, empty, ship))]);
            Assert.True(packet->Connection == null, type.Name + " has a connection");
            Assert.True(packet->Id == before + 1, type.Name + " has no number of its own");
            Assert.True(packet->Vt == (EnbPacketVt*)Pointer.Unbox(type.GetField("Table")!.GetValue(null)!), type.Name + " has another table");
            seen++;
        }
        output.WriteLine($"{seen} classes; not here, for nothing here makes what they want: {string.Join(", ", others)}");
        Assert.Empty(others);
        Assert.True(seen >= 37);
    }

    private static uint Next(byte* block)
    {
        Dirty(block);
        EnbPacketBase.Construct((EnbPacket*)block);
        return ((EnbPacket*)block)->Id;
    }

    private static void AssertBase(byte* block, uint before, EnbPacketVt* table)
    {
        var packet = (EnbPacket*)block;
        Assert.True(packet->Connection == null && packet->Id == before + 1 && packet->Vt == table);
    }

    [Fact]
    public void TheTextsOfAChatRequestAreEmpty()
    {
        byte* block = stackalloc byte[Room];
        uint before = Next(block);
        Dirty(block);
        var self = (EnbChatRequestPacket*)block;
        EnbChatRequestPacket.Construct(self, 3, 7);
        AssertBase(block, before, EnbChatRequestPacket.Table);
        Assert.Equal((0u, 0u, 0u), ((uint)self->Text14.Length, (uint)self->Text24.Length, (uint)self->Text34.Length));
        Assert.True(self->Entries44 == null && self->EntriesSize48 == 0);
        EnbChatRequestPacket.Destruct(self);
    }

    [Fact]
    public void ANameIsCutAndNothingIsWrittenBehindIt()
    {
        byte* name = stackalloc byte[0x60], to = stackalloc byte[0x60];
        new Span<byte>(name, 0x5F).Fill((byte)'n');
        name[0x5F] = 0;
        foreach (int length in (int[])[0, 1, 0x3F, 0x40, 0x5F])
        {
            new Span<byte>(name, 0x5F).Fill((byte)'n');
            name[length] = 0;
            new Span<byte>(to, 0x60).Fill(0xCD);
            EnbCreateAvatarPacket.CopyName(to, name);
            int kept = Math.Min(length, 0x40);
            Assert.True(new ReadOnlySpan<byte>(to, kept).IndexOfAnyExcept((byte)'n') < 0);
            Assert.True(new ReadOnlySpan<byte>(to + kept, 0x41 - kept).IndexOfAnyExcept((byte)0) < 0);
            Assert.True(new ReadOnlySpan<byte>(to + 0x41, 0x1F).IndexOfAnyExcept((byte)0xCD) < 0);
        }
    }

    [Fact]
    public void TheJoinOfASectorIsAsLongAsItSays()
    {
        byte* block = stackalloc byte[Room], join = stackalloc byte[Room];
        new Span<byte>(join, Room).Clear();
        EnbSectorJoinData.Construct((EnbSectorJoinData*)join, 0);
        uint before = Next(block);
        Dirty(block);
        var self = (EnbSectorJoinPacket*)block;
        EnbSectorJoinPacket.Construct(self, (EnbSectorJoinData*)join, null, 0x01020304);
        AssertBase(block, before, EnbSectorJoinPacket.Table);
        var packet = (EnbPacket*)block;
        var envelope = packet->Vt->MakeEnvelope(packet);
        Assert.Equal(packet->Vt->GetBodySize(packet), envelope->Size - 4);
        Assert.Equal(envelope->Size - 4, envelope->Buffer.Length);
        Assert.Equal([4, 3, 2, 1], new ReadOnlySpan<byte>(envelope->Buffer.Data + envelope->Size - 8, 4).ToArray());
        EnbPacketEnvelope.Delete(envelope);
        EnbSectorJoinPacket.Destruct(self);
    }

    [Fact]
    public void ACharacterWithoutANameHasNone()
    {
        var from = EnbClientAvatarData.Create(0, null);
        from.Text = [];
        byte* block = stackalloc byte[Room];
        Dirty(block);
        var self = (EnbAvatarData*)block;
        EnbAvatarData.ConstructCopy(self, from);
        Assert.Equal(0u, (uint)self->Text.Length);
        self->Destruct();
    }
}
