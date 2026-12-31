using System.Numerics;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

// What is sent for windows that come later, and the way out.
public sealed unsafe partial class EnbOutgoingPacketTests
{
    [Fact]
    public void TheGroupHearsOfThePlayer()
    {
        Span<byte> a = stackalloc byte[32];
        uint before = Blocks;
        Client.SendTargetsTarget(0x21222324);
        Client.SendPlayerActionByName(0xF, Text(a, "Bo"), 0x0102);
        Client.SendPlayerActionByName(0x80, Text(a, ""), 0);                           // the constructor takes a signed byte
        Client.SendGroupRequest(uint.MaxValue, 0xC);
        Client.SendOption(3, true);
        Client.SendOption(0, false);
        Assert.Equal(before, Blocks);
        Assert.Equal(["18 04030201" + "24232221", "2D 01020304" + "0000000F" + "0200426F" + "00000102", "2D 01020304" + "FFFFFF80" + "0000" + "00000000", "BC 04030201" + "FFFFFFFF" + "0C000000", "2E 04030201" + "03000000" + "01",
            "2E 04030201" + "00000000" + "00"], Sent());
    }

    [Fact]
    public void SkillsAreTrainedAndUsedAndATalkAnswered()
    {
        Client.SendTrainSkill(0x1234);
        Client.SendAbility(0x1234);
        Client.SendTalkAction(0xE6);
        Assert.Equal(["57 04030201" + "01000000" + "34120000", "58 04030201" + "00000000" + "34120000", "55 14131211" + "E6"], Sent());
    }

    [Fact]
    public void ThePersonMovesInTheStation()
    {
        Client.SendStationPlace(2, 1f, new Vector3(2f, -1f, 0.5f), 0x11);
        Client.SendStationPlace(-7, 0f, default, 0);
        Client.SendRoomChange(3, 2);
        Client.SendRoomChange(-9, -9);
        Assert.Equal(["9D 04030201" + "02000000" + "0000803F" + "00000040" + "000080BF" + "0000003F" + "11000000", "9D 04030201" + "FFFFFFFF" + new string('0', 40), "9F 04030201" + "03000000" + "02000000", "9F 04030201FFFFFFFFFFFFFFFF"], Sent());
    }

    [Fact]
    public void TheLooksOfThePersonAreChanged()
    {
        uint before = Blocks;
        var looks = Looks("sk_01");
        Client.SendAvatarLooks(looks);
        Client.SendAvatarLooks(Looks(null));
        Assert.Equal(before, Blocks);
        Assert.Equal(["84 " + Convert.ToHexString(Written(looks)) + "11121314", "84 " + Convert.ToHexString(Written(Looks(null))) + "11121314"], Sent());
    }

    [Fact]
    public void AGameMasterIsAsked()
    {
        Span<byte> a = stackalloc byte[32], b = stackalloc byte[32], c = stackalloc byte[32];
        Client.SendPetition(5, Text(a, "S"), Text(b, "Tx"), Text(c, "Bo"));
        Client.SendPetition(6, null, null, null);
        string error = Convert.ToHexString("Error\0"u8);
        Assert.Equal(["88 34333231" + "05000000" + "5300" + "547800" + "426F00", "88 34333231" + "06000000" + error + error + "00"], Sent());
    }

    [Fact]
    public void TheShipWaves()
    {
        Client.SendShipEmote(6);
        Assert.Equal(["A1 01020304" + "06000000"], Sent());
    }

    private sealed class Leaving : EnbSClient
    {
        public readonly List<string> Said = [];
        public override void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain) => Said.Add($"{kind:X} {System.Text.Encoding.ASCII.GetString(text)} {plain}");
    }

    [Fact]
    public void ThePlayerLeavesAndTheServerLetsHimGo()
    {
        var client = new Leaving { StartId1138 = 7, Connection1124 = _connection };
        IEnbInterfaceClient window = client;
        window.LogOff0074BB50(3);
        Assert.Empty(client.Said);                                              // the first time nothing is said
        Assert.Equal(3, client.LogoffKind138C);
        window.LogOff0074BB50(1);
        window.LogOff0074BB50(2);
        window.LogOff0074BB50(3);
        window.LogOff0074BB50(9);
        Assert.Equal(["13 Logging off to desktop. False", "13 Logging off to login screen. False", "13 Logging off to character selection. False"], client.Said);
        Assert.Equal(["B9 07000000", "B9 07000000", "B9 07000000", "B9 07000000", "B9 07000000"], Sent());
        client.Connection1124 = null;
        window.LogOff0074BB50(1);                                               // without a line it is kept all the same
        Assert.Equal((1, 0), (client.LogoffKind138C, Sent().Length));
        client.LogOff();                                                        // 0xBA
        Assert.Equal(EnbSClient.FrameResult.End3, client.Result);
        client.Destroy();
    }
}
