using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What is in a station, who was found, a talk and the verbs of an object.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationPacketTests : EnbEffectPacketTestBase
{
    private List<string> Heard => Client.Heard;

    private sealed class Station(List<string> log) : IEnbServerStation, IEnbServerRoom, IEnbServerJobs, IEnbServerShipLooks, IEnbServerAvatarLooks
    {
        public bool HasLooks = true;
        public IEnbServerShipLooks? ShipLooks1A0 => HasLooks ? this : null;
        public IEnbServerAvatarLooks? AvatarLooks19C => HasLooks ? this : null;
        void IEnbServerShipLooks.Start(EnbRecustomizeShipStartPacket* packet) => log.Add("ship");
        void IEnbServerAvatarLooks.Start(EnbAvatarCustomizeData* prices) => log.Add("avatar " + prices->Values[0]);
        public void ReplaceAvatar(uint id, EnbAvatarData* looks) => log.Add("looks " + id);
        public bool HasJobs = true;
        public bool Open7C { get; set; } = true;
        public int RoomAC => 2;
        public IEnbServerJobs? Jobs194 => HasJobs ? this : null;
        public void PutAvatar(uint id, float orient, Vector3 position, int action) => log.Add($"put {id} {orient} {position.X} {position.Y} {position.Z} {action}");
        public void MoveAvatar(uint id, int room) => log.Add($"move {id} {room}");
        public void Add(EnbJobListPacket* packet) => log.Add("jobs " + packet->Count);
        public void Describe(EnbJobDescriptionPacket* packet) => log.Add($"job {packet->JobId} {packet->StillAvail}");
        public void Remove(int id) => log.Add("job- " + id);
        public void Answer(EnbJobAcceptReplyPacket* packet) => log.Add($"answer {packet->JobId} {packet->AcceptStatus}");
        public bool HasRoom = true;
        public IEnbServerRoom? Room60 => HasRoom ? this : null;
        public void SetLounge(EnbLoungeNpcPacket* packet) => log.Add($"lounge {packet->Field0C} {packet->List10.Count} {packet->List20.Count} {packet->Npcs.Count}");
    }

    private sealed class Found(List<string> log) : IEnbServerFound
    {
        public bool Open7C { get; set; } = true;
        public void Show(EnbFindMemberPacket* packet) => log.Add($"found {packet->Count} {packet->Head->Next->Member->Field00}");
    }

    private sealed class Talk(List<string> log) : IEnbServerTalk
    {
        public void Show(EnbTalkTreePacket* packet) => log.Add($"says {packet->NpcSay.ToString()} {packet->Responses.Count}");
        public void Do(int action) => log.Add("do " + action);
    }

    [Fact]
    public void WhatIsInAStationGoesToItsView()
    {
        var body = new EnbPacketTestFrame().Int(9, 0, 1).Int(1, 2, 3, 4).Int(0);
        Run(0x52, body);
        Client.ServerStation135C = new Station(Heard);
        Run(0x52, body);
        Assert.Equal(["lounge 9 0 1 0"], Heard);
    }

    [Fact]
    public void WhoWasFoundIsShownWhileTheWindowIsOpen()
    {
        var body = new EnbPacketTestFrame().Int(2).Net(11, 12, 13, 14, 21, 22, 23, 24);
        Run(0x53, body);
        var found = new Found(Heard);
        Client.Found = found;
        Run(0x53, body);
        found.Open7C = false;
        Run(0x53, body);
        found.Open7C = true;
        Client.HasChat = false;
        Run(0x53, body);
        Assert.Equal(["found 2 11"], Heard);
    }

    [Fact]
    public void ATalkIsShownAndChanged()
    {
        var says = new EnbPacketTestFrame().Text("Hello").Text("").Byte(1).Int(4).Text("Bye");
        Run(0x54, says);
        Run(0x56, new EnbPacketTestFrame().Int(3));
        Client.ServerTalk1298 = new Talk(Heard);
        Run(0x54, says);
        Run(0x56, new EnbPacketTestFrame().Int(-30));
        Assert.Equal(["says Hello 1", "do -30"], Heard);
    }

    private sealed class Cockpit(List<string> log) : IEnbServerCockpit
    {
        public void ShowHarvest(bool on) => log.Add("harvest " + on);
        public void AllowLoot(EnbClientGameObject hulk) => log.Add("loot " + hulk.ObjectId);
        public void ShowIncapacitated(EnbIncapacitanceDetailsPacket* packet) => log.Add("wreck");
    }

    [Fact]
    public void TheCockpitHearsWhatCanBeMinedAndLooted()
    {
        Add(5);
        Run(0x66, new EnbPacketTestFrame().Int(0, 1));                  // without a cockpit nothing
        Run(0x8C, new EnbPacketTestFrame().Net(5));
        Assert.Equal((0, 0), (Heard.Count, Lines.Count));
        Client.ServerCockpit1D0 = new Cockpit(Heard);
        Run(0x66, new EnbPacketTestFrame().Int(0, 0));
        Run(0x66, new EnbPacketTestFrame().Int(1, 0));
        Run(0x66, new EnbPacketTestFrame().Int(-1, 0));
        Run(0x8C, new EnbPacketTestFrame().Net(5));
        Run(0x8C, new EnbPacketTestFrame().Net(6));                     // no such wreck
        Assert.Equal(["harvest True", "harvest False", "harvest False", "loot 5"], Heard);
        Assert.Empty(Lines);
        Run(0x66, new EnbPacketTestFrame().Int(0, 1));
        Assert.Equal([0x7CA], Lines);
        Assert.Equal(4, Heard.Count);
    }

    [Fact]
    public void ALaboratoryIsKeptAndARescueIsALine()
    {
        Run(0x7F, new EnbPacketTestFrame().Net(77));
        Assert.Equal(77u, Client.ManufacturingLabObjectId);
        Run(0x91, new EnbPacketTestFrame().Text("Help is on its way %s"));
        Assert.Equal([(5, "Help is on its way %s", false)], Client.Chat);
    }

    [Fact]
    public void TheWindowOfTheJobsHearsOfThem()
    {
        void All()
        {
            Run(0x93, new EnbPacketTestFrame().Int(1).Int(1, 2, 3, 4).Text("a").Text("b").Text("c"));
            Run(0x94, new EnbPacketTestFrame().Int(7).Byte(1).Text("t").Text("d"));
            Run(0x95, new EnbPacketTestFrame().Int(8));
            Run(0x96, new EnbPacketTestFrame().Int(9, 1, 30));
        }
        All();
        var station = new Station(Heard) { HasJobs = false };
        Client.ServerStation135C = station;
        All();
        Assert.Empty(Heard);
        station.HasJobs = true;
        All();
        Assert.Equal(["jobs 1", "job 7 1", "job- 8", "answer 9 1"], Heard);
        Assert.Empty(Lines);
    }

    [Fact]
    public void TheOthersInTheRoomComeAndGo()
    {
        void Both(int room)
        {
            Run(0x9E, new EnbPacketTestFrame().Int(5).Float(0.5f, 1, 2, 3).Int(4, room));
            Run(0xA0, new EnbPacketTestFrame().Int(5, 3, 2));
        }
        Both(2);
        var station = new Station(Heard) { HasRoom = false };
        Client.ServerStation135C = station;
        Both(2);
        (station.HasRoom, station.Open7C) = (true, false);
        Both(2);
        Assert.Empty(Heard);
        station.Open7C = true;
        Both(2);
        Assert.Equal([$"put 5 {0.5f} 1 2 3 4", "move 5 3"], Heard);
        Heard.Clear();
        Both(1);                                                        // of another room only who goes
        Assert.Equal(["move 5 3"], Heard);
    }

    private void WithRewards(string ini, Action act)
    {
        var assets = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = new EnbIniTestDocs.TextFiles(ini) };
        EnbReferralRewards.Forget();
        try { act(); }
        finally
        {
            EnbReferralRewards.Forget();
            EnbW3DAssetManager.Instance = assets;
        }
    }

    private const string Rewards = "[RewardLevel0]\nRewardLevel=2\nSkillBoost=1\nCreditBoost=10\n[RewardLevel3]\nRewardLevel=5\nSkillBoost=3\nCreditBoost=100\n[RewardLevel4]\nSkillBoost=7\n[RewardLevel9]\nRewardLevel=9\nSkillBoost=20\nCreditBoost=1000\n[RewardLevel10]\nRewardLevel=99\nSkillBoost=5\n";

    [Theory]
    [InlineData(0, 1, 1, 10)]
    [InlineData(0, 2, 2, 20)]
    [InlineData(0, 3, 5, 120)]
    [InlineData(1, 5, 1 + 9 + 20, 10 + 300 + 1000)]
    [InlineData(5, 2, 40, 2000)]
    [InlineData(20, 3, 60, 3000)]                                       // past the last row
    [InlineData(4, 0, 0, 0)]
    [InlineData(4, -3, 0, 0)]
    public void TheNextPointsBringWhatTheirRowsSay(int spent, int more, int skill, int credits)
        => WithRewards(Rewards, () => Assert.Equal((skill, credits), EnbReferralRewards.Of(spent, more)));

    [Fact]
    public void ARowWithoutItsNumberIsNone()
        => WithRewards("[RewardLevel1]\nRewardLevel=2\nSkillBoost=1\n[RewardLevel9]\nSkillBoost=50\n", () => Assert.Equal((4, 0), EnbReferralRewards.Of(0, 4)));

    [Fact]
    public void WithoutRowsPointsBringNothing() => WithRewards("", () => Assert.Equal((0, 0), EnbReferralRewards.Of(0, int.MaxValue)));

    [Fact]
    public void ThePointsForFriendsAreAskedAbout() => WithRewards(Rewards, () =>
    {
        var body = new EnbPacketTestFrame().Net(3, 1);
        Run(0xE9, body);
        Client.ShowsCockpit = true;
        Run(0xE9, body);
        Client.TheCockpit.Base = (IEnbClientViewBase)RuntimeHelpers.GetUninitializedObject(typeof(EnbMainView));
        Client.HasView = false;
        Run(0xE9, body);
        Assert.Equal([0x14F3, 0x14F6, 0x14F9], Lines);
        Assert.Equal((0, 0), (Client.BonusPoints14F4, Client.Asked.Count));
        Client.HasView = true;
        Run(0xE9, body);
        Run(0xE9, new EnbPacketTestFrame().Net(3, 2));
        Assert.Equal(1, Client.BonusPoints14F4);
        Assert.Equal([("SPEND_BUDDY_POINTS", false, "You have 2 Bonus Points to spend!\nSpending them now will earn you:\n\n+4 Skill Points & +110 Credits\n\nDo you wish to spend them now?", 0x140, false, false),
            ("SPEND_BUDDY_POINTS", false, "You have 1 Bonus Point to spend!\nSpending it now will earn you:\n\n+3 Skill Points & +100 Credits\n\nDo you wish to spend it now?", 0x140, false, false)], Client.Asked);
    });

    // The packet as it is made, with nothing read into it but this.
    private delegate void Fill(EnbPacket* packet);
    private void RunEmpty(short opcode, Fill? fill = null)
    {
        var packet = new EnbPacketTestFrame().Make(opcode);
        Lines.Clear();                                                  // what an empty frame lacks
        fill?.Invoke(packet);
        Assert.True(packet->Vt->ProcessPacket(packet, Client));
        EnbPacket.Delete(packet);
    }

    [Fact]
    public void ANewLookGoesToItsScreenOrIsReported()
    {
        List<int> said = [];
        void All()
        {
            RunEmpty(0x81);
            said.AddRange(Lines);
            RunEmpty(0x83, static packet => ((EnbRecustomizeAvatarStartPacket*)packet)->Customize.Values[0] = 70);
            said.AddRange(Lines);
            RunEmpty(0x85, static packet => ((EnbRecustomizeAvatarUpdatePacket*)packet)->Field118 = 9);
            said.AddRange(Lines);
        }
        All();
        Assert.Equal(3, said.Count);                                    // no station
        said.Clear();
        var station = new Station(Heard) { HasLooks = false, HasRoom = false };
        Client.ServerStation135C = station;
        All();
        Assert.Equal((0xD61, 0xD6E, 3), (said[0], said[1], said.Count));
        said.Clear();
        (station.HasLooks, station.HasRoom) = (true, true);
        All();
        Assert.Equal(["ship", "avatar 70", "looks 9"], Heard);
        Assert.Empty(said);
    }

    [Fact]
    public void AroundAWreckGoesTheCamera()
    {
        RunEmpty(0x90);
        Assert.Equal(("camera 25 None 0", 1), (Assert.Single(Heard), Lines.Count));
        Client.ServerCockpit1D0 = new Cockpit(Heard);
        RunEmpty(0x90);
        Assert.Equal(["camera 25 None 0", "camera 25 None 0", "wreck"], Heard);
        Assert.Empty(Lines);
    }

    [Fact]
    public void ABetterHullIsNoNewsAndWithoutAManagerNobodyWaitsForVerbs()
    {
        Run(0x59, new EnbPacketTestFrame().Int(1, 2));
        Run(0x5B, new EnbPacketTestFrame().Net(77, 1).Int(5));
        Run(0x5C, new EnbPacketTestFrame().Net(77, 1).Int(5).Net(1).Int(6));
        Assert.Equal((0, 0), (Heard.Count, Lines.Count));
    }
}
