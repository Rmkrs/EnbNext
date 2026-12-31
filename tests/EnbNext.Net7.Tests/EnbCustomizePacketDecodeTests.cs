using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the looks of a ship and a pilot changed in a station, and the details of a pilot who calls for help, are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCustomizePacketDecodeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbReadFiles _read = new();
    private readonly List<int> _lines = [];

    public EnbCustomizePacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse("");
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        _read.Dispose();
    }

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    internal static EnbPacketTestFrame Avatar(EnbPacketTestFrame body, int first, string skeleton)
    {
        body.Text("First").Byte(new byte[14]).Text("Last").Byte(new byte[15]);
        body.Int(first).Byte(1, 0).Int(2, 1, 1, 1005).Byte(new byte[14]);
        for (int i = 0; i < 27; i++) body.Float(first + i);
        body.Int(41, 42, 43, 44).Text(skeleton);
        for (int i = 0; i < 10; i++) body.Float(200 + i);
        return body;
    }

    private static EnbPacketTestFrame ShipStart()
    {
        var body = new EnbPacketTestFrame().Int(2, 1, 11, 12, 13).Chars("a ship".PadRight(0x1A, '!')).Float(1, 2, 3);
        for (int i = 0; i < 8; i++) body.Float(10 * i, 10 * i + 1, 10 * i + 2).Byte((byte)(100 + i)).Int(-i);
        for (int i = 0; i < 12; i++) body.Int(500 + i);
        return body.Net(71, 72, 73, 74, 75);
    }

    [Fact]
    public void AShipIsItsLooksTwelveNumbersAndFive()
    {
        var body = ShipStart();
        var packet = body.Make<EnbRecustomizeShipStartPacket>(0x81);
        ref var ship = ref packet->Ship;
        Assert.Equal((2, 1, 11, 12, 13, 0), (ship.Race, ship.Profession, ship.Hull, ship.Wing, ship.Field44, ship.Field08));
        Assert.Equal("a ship".PadRight(0x1A, '!'), Encoding.Latin1.GetString(packet->Ship.Name, 0x1A));
        Assert.Equal((1f, 2f, 3f, 0.5f), (packet->Ship.NameColour[0], packet->Ship.NameColour[1], packet->Ship.NameColour[2], ship.NameU));
        for (int i = 0; i < 8; i++)
        {
            var paint = ship.Parts[i];
            Assert.Equal((10f * i, 10f * i + 1, 10f * i + 2, (byte)(100 + i), -i), (paint.Colour[0], paint.Colour[1], paint.Colour[2], paint.Field18, paint.Field1C));
        }
        for (int i = 0; i < 12; i++) Assert.Equal(500 + i, packet->Customize.Values[i]);
        Assert.Equal((71u, 72u, 73u, 74u, 75u, body.Length), (packet->Field1A0, packet->Field1A4, packet->Field1A8, packet->Field1AC, packet->Field1B0, Size(packet)));
        Assert.Equal(0xC2 + 0x30 + 0x14, body.Length);
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void WhatAShortFrameLeavesOutIsATerranWarriorsShip()
    {
        var packet = ShipStart().Make<EnbRecustomizeShipStartPacket>(0x81, 0);
        ref var ship = ref packet->Ship;
        Assert.Equal((0, 0, 1, 1, 0x07FFFFFF), (ship.Race, ship.Profession, ship.Hull, ship.Wing, ship.Field44));
        Assert.Equal((0, 0, 1f, 1f), (packet->Ship.Name[0], packet->Ship.Name[1], packet->Ship.NameColour[0], packet->Ship.NameColour[2]));
        for (int i = 0; i < 8; i += 2)
        {
            EnbShipPaint first = ship.Parts[i], second = ship.Parts[i + 1];
            Assert.Equal((0f, 0f, 0f, 0.5f, 0.5f, 0), (first.Colour[0], first.Colour[1], first.Colour[2], first.U, first.V, first.Field1C));
            Assert.Equal((0.055f, 0.192f, 0.471f, 0.44f, 0.5540f, -1, (byte)0),
                (second.Colour[0], MathF.Round(second.Colour[1], 3), MathF.Round(second.Colour[2], 3), second.U, MathF.Round(second.V, 4), second.Field1C, second.Field18));
        }
        Assert.Equal((0, 0, 0u, 0u), (packet->Customize.Values[0], packet->Customize.Values[11], packet->Field1A0, packet->Field1A4));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AShipOfEachRaceAndProfessionHasItsOwnColoursAndParts()
    {
        EnbShipData ship;
        EnbShipData.Construct(&ship);
        ship.SetRace(1);
        ship.SetProfession(2);
        ship.ResetPaints();
        Assert.Equal((2, 2, 1, 2), (ship.Hull, ship.Wing, ship.Race, ship.Profession));
        var (paint, other) = (ship.Parts[6], ship.Parts[7]);
        Assert.Equal((0f, 0.26f, 0.086f, 0.154f, 0.242f, -1), (paint.Colour[0], paint.Colour[1], MathF.Round(paint.Colour[2], 3), MathF.Round(paint.U, 3), MathF.Round(paint.V, 3), paint.Field1C));
        Assert.Equal((0f, 0f, 0f, 0.5f, 0), (other.Colour[0], other.Colour[1], other.Colour[2], other.U, other.Field1C));
        ship.SetRace(2);
        ship.SetProfession(1);
        ship.ResetPaints();
        Assert.Equal((0, 0), (ship.Hull, ship.Wing));
        (paint, other) = (ship.Parts[0], ship.Parts[1]);
        Assert.Equal((0.47f, 0.025f, 0.025f, 0.577f, 0.526f, -1), (paint.Colour[0], paint.Colour[1], paint.Colour[2], MathF.Round(paint.U, 3), MathF.Round(paint.V, 3), paint.Field1C));
        Assert.Equal((0f, 0), (other.Colour[0], other.Field1C));
    }

    private static EnbPacketTestFrame AvatarStart()
    {
        var body = new EnbPacketTestFrame();
        for (int i = 0; i < 14; i++) body.Int(600 + i);
        return body.Net(77);
    }

    [Fact]
    public void AnAvatarsStartIsFourteenNumbersAndOne()
    {
        var body = AvatarStart();
        var packet = body.Make<EnbRecustomizeAvatarStartPacket>(0x83);
        for (int i = 0; i < 14; i++) Assert.Equal(600 + i, packet->Customize.Values[i]);
        Assert.Equal((77u, body.Length, 0x3C), (packet->Field48, Size(packet), body.Length));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbRecustomizeAvatarStartPacket>(0x83, 0);
        Assert.Equal((0, 0, 0u), (packet->Customize.Values[0], packet->Customize.Values[13], packet->Field48));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnAvatarsUpdateIsItsLooksAndANumber()
    {
        var body = Avatar(new EnbPacketTestFrame(), 1001, "a skeleton with a name longer than the first room").Net(77);
        var packet = body.Make<EnbRecustomizeAvatarUpdatePacket>(0x85);
        Assert.Equal((1001, "a skeleton with a name longer than the first room", 209f, 77u, body.Length),
            (*(int*)(packet->Avatar.Bytes + 8), packet->Avatar.Text.ToString(), *(float*)(packet->Avatar.Bytes + 0xD0), packet->Field118, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbRecustomizeAvatarUpdatePacket>(0x85, 0x2C);
        Assert.Equal((1001, 1f, 0u), (*(int*)(packet->Avatar.Bytes + 8), *(float*)(packet->Avatar.Bytes + 0x38), packet->Field118));
        EnbPacket.Delete(&packet->Base);
    }

    private static EnbPacketTestFrame Details()
    {
        var body = Avatar(new EnbPacketTestFrame().Text("one"), 1001, "bones");
        foreach (string text in new[] { "two", "", "the fourth, which is longer than the first room", "5", "six", "seven", "eight" }) body.Text(text);
        return body;
    }

    [Fact]
    public void TheDetailsAreATextTheLooksAndSevenTexts()
    {
        var body = Details();
        var packet = body.Make<EnbIncapacitanceDetailsPacket>(0x90);
        Assert.Equal(("one", 1001, "bones", "two", "", "the fourth, which is longer than the first room"),
            (packet->Text0C.ToString(), *(int*)(packet->Avatar.Bytes + 8), packet->Avatar.Text.ToString(), packet->Text128.ToString(), packet->Text138.ToString(), packet->Text148.ToString()));
        Assert.Equal(("5", "six", "seven", "eight", body.Length),
            (packet->Text158.ToString(), packet->Text168.ToString(), packet->Text178.ToString(), packet->Text188.ToString(), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(0x81)]
    [InlineData(0x83)]
    [InlineData(0x85)]
    [InlineData(0x90)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode switch
        {
            0x81 => ShipStart(),
            0x83 => AvatarStart(),
            0x85 => Avatar(new EnbPacketTestFrame(), 1001, "a skeleton with a name longer than the first room").Net(77),
            _ => Details(),
        };
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
