using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How 0x61 and 0xB4 are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAppearancePacketDecodeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbReadFiles _read = new();
    private readonly List<int> _lines = [];

    public EnbAppearancePacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse(
            "[male_terran_warrior]\nBodyType=3\nHairColor=0.5,0.25,0.125\nTattooOffset=2,3,4\nPantsSecondaryMetal=9\nSkeleton=a_male_skeleton_of_forty_characters_long\n");
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        _read.Dispose();
    }

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    // Every field holds a number of its own.
    private static EnbPacketTestFrame Description(string skeleton)
    {
        var body = new EnbPacketTestFrame().Int(77);
        body.Text("First").Byte(new byte[14]).Text("Last").Byte(new byte[15]);
        body.Int(1001).Byte(1, 0).Int(2, 1, 1, 1005);
        for (byte i = 0; i < 14; i++) body.Byte((byte)(20 + i));
        for (int i = 0; i < 27; i++) body.Float(100 + i);
        body.Int(41, 42, 43, 44).Text(skeleton);
        for (int i = 0; i < 10; i++) body.Float(200 + i);
        return body;
    }

    private static string Name(EnbAvatarData* data, int offset)
        => Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(data->Bytes + offset));

    private static float Number(EnbAvatarData* data, int offset) => *(float*)(data->Bytes + offset);

    private static int Whole(EnbAvatarData* data, int offset) => *(int*)(data->Bytes + offset);

    [Fact]
    public void ADescriptionIsReadFieldByField()
    {
        foreach (string skeleton in new[] { "", "short", new string('x', 90) })
        {
            var packet = Description(skeleton).Make<EnbAvatarDescriptionPacket>(0x61);
            var data = &packet->Avatar;
            Assert.Equal((77, "First", "Last", 1001, (byte)1, (byte)0), (packet->GameId, Name(data, 0xD4), Name(data, 0xE8), Whole(data, 8), data->Bytes[0xC], data->Bytes[0xD]));
            Assert.Equal((2, 1, 1, 1005), (Whole(data, 0x10), Whole(data, 0x14), Whole(data, 0x18), Whole(data, 0x1C)));
            for (int i = 0; i < 14; i++) Assert.Equal(20 + i, data->Bytes[0x20 + i]);
            for (int i = 0; i < 27; i++) Assert.Equal(100 + i, Number(data, 0x30 + 4 * i));
            for (int i = 0; i < 4; i++) Assert.Equal(41 + i, Whole(data, 0x9C + 4 * i));
            for (int i = 0; i < 10; i++) Assert.Equal(200 + i, Number(data, 0xAC + 4 * i));
            Assert.Equal(skeleton, data->Text.ToString());
            Assert.Equal((0x110, 0), (Size(packet), packet->Slot18));
            EnbPacket.Delete(&packet->Base);
            EnbPacketTestFrame.Dirty(0xEE);
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void WhatAShortDescriptionLeavesOutIsTheDefaultOfAMaleTerranWarrior()
    {
        var packet = Description("").Make<EnbAvatarDescriptionPacket>(0x61, 4);
        var data = &packet->Avatar;
        Assert.Equal((77, "player", "", 0, (byte)0, (byte)2), (packet->GameId, Name(data, 0xD4), Name(data, 0xE8), Whole(data, 8), data->Bytes[0xC], data->Bytes[0xD]));
        Assert.Equal((0, 0, 0, (byte)3), (Whole(data, 0x10), Whole(data, 0x14), Whole(data, 0x18), data->Bytes[0x22]));
        Assert.Equal((2f, 4f, 0.5f, 0.125f, 0.25f, 0f), (Number(data, 0x30), Number(data, 0x38), Number(data, 0x3C), Number(data, 0x44), Number(data, 0x4C), Number(data, 0x54)));
        Assert.Equal((-1, 9, 1f, 0f, 1f, 0f), (Whole(data, 0x9C), Whole(data, 0xA8), Number(data, 0xAC), Number(data, 0xB0), Number(data, 0xC0), Number(data, 0xD0)));
        // The bytes nothing sets hold what the block held.
        Assert.Equal((0, 0), (data->Bytes[0xF], data->Bytes[0x2F]));
        // The name behind the end: the reader looks for its 0 in the rest of the frame's block and reports that it cannot read it (0x82).
        Assert.Equal([0x82], _lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void EveryKeyOfTheDefinitionHasItsOwnPlace()
    {
        (string Key, int Offset)[] bytes = [("Personality", 0x20), ("NLP", 0x21), ("BodyType", 0x22), ("PantsType", 0x23), ("HeadType", 0x24), ("HairNum", 0x25),
            ("EarNum", 0x26), ("GoggleNum", 0x27), ("BeardNum", 0x28), ("HeadTextureNum", 0x2C), ("TattooTexture", 0x2D)];
        (string Key, int Offset)[] vectors = [("TattooOffset", 0x30), ("HairColor", 0x3C), ("EyeColor", 0x54), ("SkinColor", 0x60), ("ShirtPrimaryColor", 0x6C),
            ("ShirtSecondaryColor", 0x78), ("PantsPrimaryColor", 0x84), ("PantsSecondaryColor", 0x90)];
        (string Key, int Offset)[] metals = [("ShirtPrimaryMetal", 0x9C), ("ShirtSecondaryMetal", 0xA0), ("PantsPrimaryMetal", 0xA4), ("PantsSecondaryMetal", 0xA8)];
        var ini = new StringBuilder("[male_terran_warrior]\nGender=1\n");
        var expected = new byte[0xFC];
        void Put(int offset, float value) => BitConverter.GetBytes(value).CopyTo(expected, offset);
        "player"u8.CopyTo(expected.AsSpan(0xD4));
        expected[0xD] = 2;
        expected[0x18] = 1;
        Put(0xAC, 1);
        Put(0xC0, 1);
        int next = 11;
        foreach (var (key, offset) in bytes)
        {
            ini.Append($"{key}={next}\n");
            expected[offset] = (byte)next++;
        }
        foreach (var (key, offset) in vectors)
        {
            ini.Append($"{key}={next},{next + 1},{next + 2}\n");
            for (int i = 0; i < 3; i++, next++)
            {
                Put(offset + 4 * i, next);
                if (offset == 0x3C) Put(0x48 + 4 * i, next);        // the second colour of the hair is the first
            }
        }
        foreach (var (key, offset) in metals)
        {
            ini.Append($"{key}={next}\n");
            expected[offset] = (byte)next++;
        }
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse(ini.ToString());
        EnbAvatarData data = default;
        EnbAvatarData.Construct(&data);
        Assert.Equal(expected[8..], new ReadOnlySpan<byte>(data.Bytes + 8, 0xF4).ToArray());
        data.Destruct();
    }

    [Fact]
    public void WithoutTheDefinitionsTheConstructorReportsAndGoesOn()
    {
        EnbReadFiles.Looks = null;
        var files = EnbClientGameObject.Files;
        EnbClientGameObject.Files = null;
        try
        {
            var packet = Description("s").Make<EnbAvatarDescriptionPacket>(0x61);
            Assert.Equal(77, packet->GameId);
            Assert.Contains(0x26D, _lines);
            EnbPacket.Delete(&packet->Base);
        }
        finally { EnbClientGameObject.Files = files; }
    }

    [Fact]
    public void TheManagedClassTakesItsDefaultsFromTheSamePort()
    {
        EnbAvatarData native = default;
        EnbAvatarData.Construct(&native, 0, 0, 0);
        var managed = EnbClientAvatarData.CreateDefault(0, 0, 0);
        Assert.Equal(new ReadOnlySpan<byte>(native.Bytes + 8, 0xF4).ToArray(), managed.Bytes[8..]);
        Assert.Equal("a_male_skeleton_of_forty_characters_long", Encoding.Latin1.GetString(managed.Text!));
        Assert.Equal(native.Text.ToString(), Encoding.Latin1.GetString(managed.Text!));
        native.Destruct();
        Assert.Null(EnbClientAvatarData.CreateDefault(1, 0, 0).Text);
        Assert.Equal((1, 2, 1), (EnbClientAvatarData.CreateDefault(1, 2, 1).ReadInt32(0x10), EnbClientAvatarData.CreateDefault(1, 2, 1).ReadInt32(0x14),
            EnbClientAvatarData.CreateDefault(1, 2, 1).ReadInt32(0x18)));
    }

    [Fact]
    public void SubPartsAreANameAndANumberEach()
    {
        var body = new EnbPacketTestFrame().Net(5, 3).Text("hull").Net(11).Text("").Net(-12).Text(new string('w', 40)).Net(13);
        var packet = body.Make<EnbSubPartsPacket>(0xB4);
        Assert.Equal((5u, -1, 3), (packet->GameId, packet->Slot18, packet->Parts.Count));
        var parts = packet->Parts.First;
        Assert.Equal(("hull", 11u), (parts[0].Name.ToString(), parts[0].Value));
        Assert.Equal(("", unchecked((uint)-12)), (parts[1].Name.ToString(), parts[1].Value));
        Assert.Equal((new string('w', 40), 13u), (parts[2].Name.ToString(), parts[2].Value));
        Assert.Equal(0, parts[0].Name.Ptr[-1]);     // one owner each
        Assert.Equal(body.Length, Size(packet));
        Assert.Equal(4, packet->Parts.End - packet->Parts.First);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ACountOfNothingOrLessHasNoParts()
    {
        foreach (int count in new[] { 0, -1, int.MinValue })
        {
            var packet = new EnbPacketTestFrame().Net(5, count).Text("hull").Net(11).Make<EnbSubPartsPacket>(0xB4);
            Assert.Equal((0, 8, true), (packet->Parts.Count, Size(packet), packet->Parts.First == null));
            EnbPacket.Delete(&packet->Base);
        }
    }

    [Fact]
    public void ACountPastTheFrameEndsWithTheFrame()
    {
        var body = new EnbPacketTestFrame().Net(5, int.MaxValue).Text("hull").Net(11).Text("wing").Net(12);
        var packet = body.Make<EnbSubPartsPacket>(0xB4);
        Assert.Equal((2, 12u), (packet->Parts.Count, packet->Parts.First[1].Value));
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbSubPartsPacket>(0xB4, body.Length - 4);   // the last part's number is missing: 0
        Assert.Equal((2, "wing", 0u), (packet->Parts.Count, packet->Parts.First[1].Name.ToString(), packet->Parts.First[1].Value));
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbSubPartsPacket>(0xB4, 3);     // not even an id: -1 with three bytes of it, turned
        Assert.Equal((0x000000FFu, 0), (packet->GameId, packet->Parts.Count));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere()
    {
        EnbRetailReport.DiagnosticManager = null;
        Description("a skeleton with a name longer than thirty-one characters").EveryLengthLeavesBothHeapsAsTheyWere(0x61);
        var parts = new EnbPacketTestFrame().Net(5, 9);
        for (int i = 0; i < 9; i++) parts.Text(new string('p', i * 7)).Net(i);
        parts.EveryLengthLeavesBothHeapsAsTheyWere(0xB4);
    }

    [Fact]
    public void AVectorDoublesAndCopiesItsEntries()
    {
        EnbHeapVector<int> vector = default;
        var rooms = new List<long>();
        for (int i = 0; i < 9; i++)
        {
            vector.Append(&i);
            rooms.Add(vector.End - vector.First);
        }
        Assert.Equal([1, 2, 4, 4, 8, 8, 8, 8, 16], rooms);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8], new ReadOnlySpan<int>(vector.First, vector.Count).ToArray());
        vector.Destruct();
        Assert.Equal((0, true), (vector.Count, vector.First == null));
    }
}
