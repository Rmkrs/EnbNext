using System.Numerics;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>What Next does for a formation by itself, on the ported client. The first half is held against the earlier client's own class (<see cref="Net7AutomaticActions"/>), the mending against what SdlApplication.FormationRepair says of itself.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextFormationTests
{
    private const uint Me = NextOwnWorld.Player, Ann = 21;

    private static void Group(NextOwnWorld world, bool isIn, bool leads, int formation, string name)
    {
        var group = world.Group;
        group->Object.Property.State = isIn ? 1u : 0u;
        NextOwnWorld.Set(&group->IsGroupLeader, leads ? (byte)1 : (byte)0);
        NextOwnWorld.Set(&group->Formation, (EnbGroupFormation)formation);
        NextOwnWorld.Set(&group->FormationName, name);
        for (int i = 0; i < 5; i++)
        {
            var member = (EnbGroupMemberAuxData*)group->Members.Begin[i];
            NextOwnWorld.Set(&member->GameID, isIn && i == 0 ? (int)Ann : 0);
            NextOwnWorld.Set(&member->Name, isIn && i == 0 ? "Ann" : "");
        }
    }

    // 0xBC: who asks, for whom (0: himself), and what.
    private static string Packet(int what)
    {
        byte[] body = new byte[12];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(body, Me);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), what);
        return "BC " + Convert.ToHexString(body);
    }

    [Fact]
    public void ThousandsOfMadeUpEveningsAsToday()
    {
        using var world = new NextOwnWorld();
        var random = new Random(292);
        string[] names = ["", "Alpha", "Bravo"];
        var seen = new Dictionary<string, int>();
        for (int evening = 0; evening < 400; evening++)
        {
            var now = new EnbNextFormation(world.Client);
            bool docked = random.Next(2) == 0, loading = false, isIn = false, leads = false, members = false, joins = random.Next(3) > 0;
            int formation = 0, after = random.Next(4);
            string name = "";
            for (int step = 0; step < 60; step++)
            {
                switch (random.Next(10))
                {
                    case 0: docked = !docked; break;
                    case 1: loading = !loading; break;
                    case 2: isIn = !isIn; break;
                    case 3: leads = !leads; break;
                    case 4 or 5: formation = random.Next(3) == 0 ? 0 : random.Next(4, 7); break;
                    case 6: name = names[random.Next(3)]; break;
                    case 7: members = !members; break;
                    case 8:
                        now.OfferAgain();
                        break;
                    case 9: (joins, after) = (random.Next(3) > 0, random.Next(4)); break;
                }
                bool flies = isIn && formation != 0;
                Group(world, isIn, isIn && leads, flies ? formation : 0, isIn ? name : "");
                world.SetDocked(docked);
                world.Client.IsLoading = loading;
                (now.JoinsByItself, now.AfterLaunch, now.MembersAreDocked) = (joins, after, members);
                now.Step();

                string[] sent = world.TakeSent();
                NextFixed.Is((object)sent);
                foreach (string packet in sent) seen[packet] = seen.GetValueOrDefault(packet) + 1;
            }
        }
        Assert.All((int[])[4, 5, 6, 7, 9], what => Assert.True(seen.GetValueOrDefault(Packet(what)) > 5, what.ToString()));
    }

    /// <summary>A leader in space in a formation, and Ann, who says that she flies in it.</summary>
    private sealed class Flight : IDisposable
    {
        public readonly NextOwnWorld World = new();
        public readonly EnbNextFormation Formation;
        public bool Out = true, Leads = true;
        public int Now = 4;
        public string All = "";

        public Flight(uint clock = 100000)
        {
            World.Client.FrameTime = clock;
            Formation = new(World.Client) { IsOneLeftOut = () => Out };
            World.TakeSent();
        }

        public void Dispose() => World.Dispose();

        /// <summary>So many frames of 100 ms; what was asked for, with the time of it.</summary>
        public string Fly(int milliseconds)
        {
            string asked = "";
            for (int time = 0; time < milliseconds; time += 100)
            {
                Group(World, true, Leads, Now, "Alpha");
                World.Client.FrameTime += 100;
                Formation.Step();
                foreach (string packet in World.TakeSent())
                    foreach (int what in (int[])[4, 5, 6, 7, 9])
                        if (what is not 7 && packet == Packet(what)) asked += $"{what}@{time + 100} ";
            }
            return asked.TrimEnd();
        }
    }

    [Theory]
    [InlineData(4, 6), InlineData(5, 6), InlineData(6, 4)]
    public void OneThatIsLeftOutIsMended(int formation, int other)
    {
        using var f = new Flight { Now = formation };
        Assert.Equal("", f.Fly(6000));
        Assert.False(f.Formation.IsMending);
        Assert.Equal(other + "@100", f.Fly(100));
        Assert.True(f.Formation.IsMending);
        Assert.Equal("", f.Fly(300));                       // until the server says so
        f.Now = other;
        Assert.Equal(formation + "@100", f.Fly(1000));
        Assert.True(f.Formation.IsMending);
        f.Now = formation;
        f.Out = false;
        Assert.Equal("", f.Fly(100));
        Assert.False(f.Formation.IsMending);

        // The next one not before twenty seconds, counted from the second question.
        f.Out = true;
        Assert.Equal(other + "@19000", f.Fly(20000));
    }

    [Fact]
    public void AServerThatDoesNotAnswer()
    {
        // The first question refused: after five seconds it is given up, and tried again twenty later.
        using var f = new Flight();
        Assert.Equal("6@6100", f.Fly(6100));
        Assert.Equal("", f.Fly(5000));
        Assert.True(f.Formation.IsMending);
        Assert.Equal("", f.Fly(100));
        Assert.False(f.Formation.IsMending);
        Assert.Equal("6@20000", f.Fly(20000));
        f.Now = 6;
        Assert.Equal("4@100", f.Fly(100));
        // The way back is asked for until it is there.
        Assert.Equal("4@5100 4@10200", f.Fly(11000));
        f.Now = 0;                                          // somebody ended it
        Assert.Equal("", f.Fly(100));
        Assert.False(f.Formation.IsMending);
        Assert.Equal("", f.Fly(30000));
    }

    [Fact]
    public void ItWaitsForAWarpAndForgetsWhatIsOver()
    {
        using var f = new Flight();
        var ship = (EnbShipAuxData*)f.World.Client.GetPlayerObject()!.AuxDataTree;
        foreach (int state in (int[])[1, 2])
        {
            NextOwnWorld.Set(&ship->PrivateWarpState, state);
            Assert.Equal("", f.Fly(30000));
            Assert.True(f.Formation.IsMending);             // the autopilot waits with its next step
        }
        NextOwnWorld.Set(&ship->PrivateWarpState, 0);
        NextOwnWorld.Set(&ship->IsIncapacitated, (byte)1);
        Assert.Equal("", f.Fly(1000));
        NextOwnWorld.Set(&ship->IsIncapacitated, (byte)0);
        f.World.Client.PutMode(3);
        Assert.Equal("", f.Fly(1000));
        f.World.Client.PutMode(0);

        // Each of these ends it, and the six seconds begin anew.
        foreach (var (over, back) in new (Action, Action)[]
        {
            (() => f.Out = false, () => f.Out = true), (() => f.Leads = false, () => f.Leads = true), (() => f.Now = 0, () => f.Now = 4),
            (() => f.World.Client.IsLoading = true, () => f.World.Client.IsLoading = false), (() => f.World.SetDocked(true), () => f.World.SetDocked(false)),
        })
        {
            over();
            Assert.Equal("", f.Fly(100));
            Assert.False(f.Formation.IsMending);
            back();
            Assert.Equal("", f.Fly(5900));
        }
        Assert.Equal("6@200", f.Fly(1000));

        // In the middle of it the ship warps: the way back waits.
        f.Now = 6;
        NextOwnWorld.Set(&ship->PrivateWarpState, 2);
        Assert.Equal("", f.Fly(8000));
        NextOwnWorld.Set(&ship->PrivateWarpState, 0);
        Assert.Equal("4@100", f.Fly(100));
        NextOwnWorld.Set(&ship->PrivateWarpState, 2);
        Assert.Equal("", f.Fly(8000));
        NextOwnWorld.Set(&ship->PrivateWarpState, 0);
        Assert.Equal("4@100", f.Fly(100));

        // Nobody else of his plays: nothing is mended.
        f.Formation.IsOneLeftOut = null;
        Assert.Equal("", f.Fly(100));
        Assert.False(f.Formation.IsMending);
        Assert.Equal("", f.Fly(60000));
    }

    [Fact]
    public void TheClockGoesRound()
    {
        using var f = new Flight(uint.MaxValue - 3000);
        Assert.Equal("6@6100", f.Fly(6100));
        f.Now = 6;
        Assert.Equal("4@100", f.Fly(100));
        // And right after the start of the clock nothing has to rest first.
        using var g = new Flight(0);
        Assert.Equal("6@6100", g.Fly(6100));
    }

    [Fact]
    public void WhoseShipKeepsWhosePlace()
    {
        using var world = new NextOwnWorld();
        var ann = world.AddObject(Ann, 1, new Vector3(100f, 0f, 0f));
        Assert.Null(EnbNextFormation.LeaderOf(ann));
        void Tell(uint ship, uint leader)
        {
            var packet = new EnbPacketTestFrame().Int((int)ship, (int)leader).Float(11, 12, 13).Make(0x41);
            Assert.True(packet->Vt->ProcessPacket(packet, world.Client));
            EnbPacket.Delete(packet);
        }
        Tell(Ann, Me);
        Assert.Equal(Me, EnbNextFormation.LeaderOf(ann));
        world.AddObject(22, 1, new Vector3(300f, 0f, 0f));
        Tell(Ann, 22);                                      // another leader, over some time
        Assert.Equal(22u, EnbNextFormation.LeaderOf(ann));
        world.Client.FrameTime += 100;
        Tell(Ann, Me);
        Assert.Equal(Me, EnbNextFormation.LeaderOf(ann));
        Assert.Null(EnbNextFormation.LeaderOf(world.Client.GetPlayerObject()!));
    }

    /// <summary>The three of the player's options that do something for him in a group or a trade, each by itself.</summary>
    [Fact]
    public void TheOptionsDoWhatTheySay()
    {
        using var world = new NextOwnWorld();
        var play = new EnbNextPlay(world.Client);
        Assert.Same(play.Answers, world.Client.OwnAnswers);
        (bool, bool, bool) Now() => (play.Answers.TakesInvitations, play.Answers.TakesTrades, play.Formation.JoinsByItself);
        Assert.Equal((false, false, false), Now());
        play.Take(new(AutoAcceptGroupInvites: true));
        Assert.Equal((true, false, false), Now());
        play.Take(new(AutoAcceptTrade: true));
        Assert.Equal((false, true, false), Now());
        play.Take(new(AutoFormUp: true));
        Assert.Equal((false, false, true), Now());

        // An invitation, there and away again.
        void Invite(int kind)
        {
            var packet = new EnbPacketTestFrame().Short(17).Byte((byte)kind).Text("Dax invites you.").Make(0x1E);
            Assert.True(packet->Vt->ProcessPacket(packet, world.Client));
            EnbPacket.Delete(packet);
        }
        world.TakeSent();
        play.Take(new(AutoAcceptTrade: true, AutoFormUp: true));
        Invite(1);
        Assert.Empty(world.TakeSent());
        play.Take(new(AutoAcceptGroupInvites: true));
        Invite(2);
        Assert.Empty(world.TakeSent());
        Invite(1);
        string sent = Assert.Single(world.TakeSent());
        ((IEnbInterfaceClient)world.Client).SendPlayerAction(0xB, Me, 0); // the button of the question
        Assert.Equal(sent, Assert.Single(world.TakeSent()));
        play.Leave();
        Assert.Null(world.Client.OwnAnswers);
    }

    /// <summary>When a trade is agreed to: thousands of made-up trades as the earlier client's class answers them.</summary>
    [Fact]
    public void TradesAsToday()
    {
        var random = new Random(304);
        var now = new EnbNextAnswers();
        ulong trade = 1;
        bool mine = false, other = false, agreed = false;
        uint partner = 0;
        int yes = 0;
        for (int i = 0; i < 20000; i++)
        {
            if (random.Next(20) == 0) agreed = !agreed;
            now.TakesTrades = agreed;
            byte told = (byte)random.Next(7);
            if (told is 0) (partner, mine, other, trade) = (77, false, false, trade + 1);
            else if (told is 1 or 2) (partner, mine, other) = (0, false, false);
            else if (partner != 0 && told is 3 or 4) mine = told == 3;
            else if (partner != 0) other = told == 5;
            bool agrees = now.AgreesTo(told, partner);
            NextFixed.Is(agrees);
            if (agrees) yes++;
        }
        Assert.True(yes > 200, yes.ToString());
    }

    [Fact]
    public void AFrameMakesNothing()
    {
        using var f = new Flight { Out = false };
        f.Formation.JoinsByItself = true;
        f.Fly(1000);
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => f.Formation.Step());
    }
}
