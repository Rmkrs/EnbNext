using System.Buffers.Binary;
using System.Text;
using EnbNext.Net7.LocalData;
using EnbNext.Net7.Protocol;

namespace EnbNext.Net7.Tests;

public sealed class Net7GalaxyMapUpdatesTests
{
    internal static byte[] Packet(uint command, byte[] blob)
    {
        byte[] packet = new byte[8 + blob.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(packet, command);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(4), (uint)blob.Length);
        blob.CopyTo(packet, 8);
        return packet;
    }

    [Fact]
    public void LocalFramesUseTheSameAdmissionAsIncomingUpdates()
    {
        using var record = new MemoryStream();
        using var writer = new BinaryWriter(record, Encoding.Latin1, true);
        writer.Write(3u); writer.Write(100u); writer.Write(999u);
        writer.Write(Encoding.Latin1.GetBytes("Sector\0"));
        writer.Write(6u); writer.Write(1f); writer.Write(2f); writer.Write(3f);
        byte[] sector = Packet(11, [..record.ToArray(), 0xAA]);
        byte[][] packets = [Packet(3, [1]), sector, sector, Packet(100, []), Packet(3, [2]),
            Packet(9, [7,0,0,0, 0xFF,0,0,0, 0xFE,0,0,0])];
        using var file = new MemoryStream();
        using var frames = new BinaryWriter(file, Encoding.Latin1, true);
        var incoming = new Net7GalaxyMapData([], [], [], []);
        foreach (byte[] packet in packets)
        {
            frames.Write((ushort)(packet.Length + 4)); frames.Write((ushort)0x97); frames.Write(packet);
            incoming = Net7GalaxyMapUpdates.Apply(incoming, packet);
        }
        var local = Net7GalaxyMapCodec.DecodeCurrentGeometry(file.ToArray());
        Assert.Equal(incoming.AuxiliaryBlob, local.AuxiliaryBlob);
        Assert.Single(local.Sectors); Assert.Single(local.Gates);
        Assert.Equal(11u, local.Sectors[0].CommandType);
        Assert.Equal(6u, local.Sectors[0].Subtype);
        Assert.Equal(999u, local.Sectors[0].Field2);
        Assert.Equal(incoming.RecordCount, local.RecordCount);
        Assert.Empty(Net7GalaxyMapCodec.DecodeCurrentGeometry([]).AuxiliaryBlob);
    }

    [Fact]
    public void ShortCommandHeadersUseTheInitializedCommandAndEmptyView()
    {
        // 00870FD0: Command -1 and Length 0 before bounded reads.
        var map = new Net7GalaxyMapData([], [], [], []) { RecordCount = 20 };
        Assert.Same(map, Net7GalaxyMapUpdates.Apply(map, new byte[] { 9, 0 }));
        Assert.Same(map, Net7GalaxyMapUpdates.Apply(map, ReadOnlySpan<byte>.Empty));
        Assert.Equal(new Net7GalaxyGateRecord(20, 0, 0), Assert.Single(Net7GalaxyMapUpdates.Apply(map, new byte[] { 9, 0, 0, 0 }).Gates));
        Assert.Empty(Net7GalaxyMapUpdates.Apply(map with { AuxiliaryBlob = [1, 2] }, new byte[] { 3, 0, 0, 0, 0 }).AuxiliaryBlob);
    }

    [Fact]
    public void GateShortReadsKeepTheInitializedFieldBytes()
    {
        var map = new Net7GalaxyMapData([], [], [], []) { RecordCount = 20 };
        var empty = Net7GalaxyMapUpdates.Apply(map, Packet(9, []));
        Assert.Equal(new Net7GalaxyGateRecord(20, 0, 0), Assert.Single(empty.Gates));
        var partial = Net7GalaxyMapUpdates.Apply(map, Packet(9, [7,0,0,0, 0x34,0x12]));
        Assert.Equal(new Net7GalaxyGateRecord(7, 0x1234, 0), Assert.Single(partial.Gates));
    }

    [Fact]
    public void SystemFinalFieldRetainsAllFourBytesAndItsUnreadDefault()
    {
        using var record = new MemoryStream();
        using var writer = new BinaryWriter(record, Encoding.Latin1, true);
        writer.Write(1u); writer.Write(100u); writer.Write((byte)0);
        for (int i = 0; i < 6; i++) writer.Write(0f);
        var map = new Net7GalaxyMapData([], [], [], []);
        var defaults = Net7GalaxyMapUpdates.Apply(map, Packet(5, record.ToArray()));
        Assert.Equal(1f, defaults.Systems[0].Scalar);
        Assert.Equal(3u, defaults.Systems[0].TailValue);
        writer.Write(2f); writer.Write(0x100u);
        var full = Net7GalaxyMapUpdates.Apply(map, Packet(5, record.ToArray()));
        Assert.Equal(0x100u, full.Systems[0].TailValue);
    }

    [Theory]
    [InlineData(0u)] [InlineData(1u)] [InlineData(10u)] [InlineData(uint.MaxValue)]
    public void UnknownCommandsLeaveTheMapIntact(uint command)
    {
        var map = new Net7GalaxyMapData([1], [], [], []);
        Assert.Same(map, Net7GalaxyMapUpdates.Apply(map, Packet(command, [2, 3, 4])));
        var next = Net7GalaxyMapUpdates.Apply(map, Packet(3, [5]));
        Assert.Equal(new byte[] { 5 }, next.AuxiliaryBlob);
    }

    [InstalledRetailFact]
    public void CommandThreeReplacesKnownBitsWithoutRemovingRecords()
    {
        var map = Net7LocalDataAssets.CurrentGalaxyMap;
        Assert.All(map.Sectors, s => Assert.True(map.IsKnown(s)));
        var unknown = Net7GalaxyMapUpdates.Apply(map, Packet(3, new byte[63]));
        Assert.All(unknown.Sectors, s => Assert.False(unknown.IsKnown(s)));
        var sector = map.Sectors.First(s => s.Field0 % 8 == 7);
        byte[] bits = new byte[63]; bits[sector.Field0 / 8] = 128;
        var known = Net7GalaxyMapUpdates.Apply(unknown, Packet(3,bits));
        bits.AsSpan().Clear(); // Network payload ownership must not leak into the snapshot.
        Assert.Single(known.Sectors, known.IsKnown);
        Assert.True(known.IsKnown(sector));
        Assert.All(unknown.Sectors,s=>Assert.False(unknown.IsKnown(s)));
        Assert.False(Net7GalaxyMapUpdates.Apply(known,Packet(3,[])).IsKnown(sector));
    }

    [InstalledRetailFact]
    public void RemovingAParentSuppressesItsSectorPresentationsWithoutDeletingSourceChildren()
    {
        var map = Net7LocalDataAssets.CurrentGalaxyMap;
        var parent = map.Systems.First();
        var next = Net7GalaxyMapUpdates.Apply(map,Packet(2,BitConverter.GetBytes(parent.Field0)));
        Assert.Equal(map.Sectors,next.Sectors);
        Assert.Equal(map.Systems.Count-1,next.Systems.Count);
    }

    [Theory]
    [InlineData(5u)] [InlineData(6u)] [InlineData(7u)] [InlineData(8u)] [InlineData(9u)] [InlineData(11u)]
    public void RetainedRecordsCanBeRemovedAndReadmittedAndDuplicateHashesDoNotOverwrite(uint command)
    {
        var map = new Net7GalaxyMapData([255,255,255],[],[],[]) { RecordCount=20 };
        using var stream=new MemoryStream(); using var writer=new BinaryWriter(stream,Encoding.Latin1,true);
        writer.Write(7u);
        writer.Write(100u);
        if(command!=5) writer.Write(200u);
        if(command!=9)
        {
            writer.Write(Encoding.Latin1.GetBytes("Authored name\0"));
            if(command==5) { writer.Write(.2f);writer.Write(.3f);writer.Write(.4f); }
            else writer.Write(command);
            writer.Write(1f);writer.Write(2f);writer.Write(3f);
            if(command==5) { writer.Write(1f);writer.Write((byte)2); }
        }
        byte[] payload=Packet(command,stream.ToArray());
        var added=Net7GalaxyMapUpdates.Apply(map,payload);
        Assert.Same(added,Net7GalaxyMapUpdates.Apply(added,payload));
        var removed=Net7GalaxyMapUpdates.Apply(added,Packet(2,BitConverter.GetBytes(7u)));
        Assert.Empty(removed.Systems); Assert.Empty(removed.Sectors); Assert.Empty(removed.Gates);
        var restored=Net7GalaxyMapUpdates.Apply(removed,payload);
        Assert.Single(restored.Systems.Cast<object>().Concat(restored.Sectors).Concat(restored.Gates));
        // A declared view longer than the packet is pool garbage (safety rule).
        // Shorter headers use 00870FD0's initialized Command/Length instead.
        for(int length=8;length<payload.Length;length++)
            Assert.Throws<InvalidDataException>(()=>Net7GalaxyMapUpdates.Apply(map,payload.AsSpan(0,length)));
        // Unassigned record uses the retained record count, not list length.
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(8),uint.MaxValue);
        var assigned=Net7GalaxyMapUpdates.Apply(map,payload);
        Assert.Equal(21u,assigned.RecordCount);
    }
}
