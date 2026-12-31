namespace EnbNext.Net7.Tests;

// The laboratory and the missions; 13j: the guild and the lists of a game master.
public sealed unsafe partial class EnbOutgoingPacketTests
{
    [Fact]
    public void TheLaboratoryHearsOfThePlayer()
    {
        Client.SendManufacturingMode(4);
        Client.SendManufactureAction(2);
        Client.SendRefineryItem(0x01020304);
        Client.SendManufacturingCategory(0x0506);
        Client.SendManufactureItem(0x0708);
        Client.SendTechLevelFilter(true, 0x1FF);
        Client.SendTechLevelFilter(false, 4);
        Assert.Equal(["79 1112131400000004", "7E 1112131400000002", "7C 1413121104030201", "7A 1112131400000506", "7B 1112131400000708", "80 1112131401000001FF", "80 111213140000000004"], Sent());
    }

    [Fact]
    public void AMissionIsGivenUpOrTakenOffTheList()
    {
        Client.SendMissionForfeit(0x01020304);
        Client.SendMissionDismissal(-1);
        Assert.Equal(["86 1112131401020304", "87 11121314FFFFFFFF"], Sent());
    }

    [Fact]
    public void TheGuildIsAnswered()
    {
        Span<byte> a = stackalloc byte[32];
        uint before = Blocks;
        Client.SendGuildLeaderAnswer(Text(a, "Bo"), true);
        Client.SendGuildLeaderAnswer(Text(a, ""), false);
        Client.SendGuildAction(0x15, Text(a, "Bo"));
        Client.SendGuildAction(0xF, Text(a, ""));
        Client.SendGuildRecruitAnswer(true);
        Client.SendGuildRecruitAnswer(false);
        Client.SendGuildRanksRequest();
        Client.SendBonusPoints(0x0102);
        Assert.Equal(before, Blocks);
        Assert.Equal(["C5 11121314" + "0200426F" + "01", "C5 11121314" + "0000" + "00", "CD 15000000" + "11121314" + "0200426F", "CD 0F000000" + "11121314" + "0000", "C9 1112131401", "C9 1112131400", "D4 01020304", "E8 00000102"], Sent());
    }

    [Fact]
    public void ALineLeavesTheListOfAGameMaster()
    {
        Span<byte> a = stackalloc byte[32];
        uint before = Blocks;
        Client.SendMasterList(false, 0x0A0B0C0D, Text(a, "Bo"), false);
        Client.SendMasterList(true, 7, Text(a, "Bo"), false);
        Client.SendMasterList(false, 7, null, true);
        Assert.Equal(before, Blocks);
        Assert.Equal(["EC 0A0B0C0D" + "00000000" + "426F00", "ED 00000007" + "00000000" + "426F00", "EC 00000007" + "00000001" + "00"], Sent());
    }
}
