using System.Diagnostics;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>What a ported client says of itself to the player's other clients, and whom of them it leads or follows. The pipe is in (<see cref="MultiboxPeer"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextMultiboxStateTests
{
    private const uint Me = NextOwnWorld.Player, Ann = 21, Bo = 22;

    internal sealed class Seat : IDisposable
    {
        public readonly NextOwnWorld World = new();
        public readonly NextMultibox Box;

        public Seat(string name = "Jenna", uint character = 7, string server = "Sunrise")
        {
            Box = new(World.Client, NextMultiboxPilot.Of(server, "somebody", character, name), Guid.NewGuid());
            World.SetSector(3);
            World.SetPlace("Far", "Beta");
        }

        public void Dispose() => World.Dispose();

        /// <summary>The group as the server tells it: the others in it, who leads, and its formation.</summary>
        public unsafe void Group(bool leads, int formation, params uint[] members)
        {
            var group = World.Group;
            group->Object.Property.State = 1;
            NextOwnWorld.Set(&group->IsGroupLeader, leads ? (byte)1 : (byte)0);
            NextOwnWorld.Set(&group->Formation, (EnbGroupFormation)formation);
            for (int i = 0; i < 5; i++)
            {
                var member = (EnbGroupMemberAuxData*)group->Members.Begin[i];
                NextOwnWorld.Set(&member->GameID, i < members.Length ? (int)members[i] : 0);
                NextOwnWorld.Set(&member->Name, i < members.Length ? "Pilot " + members[i] : "");
            }
        }

        public void Station(int number)
        {
            World.SetDocked(number != 0);
            typeof(EnbSClient).GetProperty(nameof(EnbSClient.StationId1324))!.SetValue(World.Client, number);
        }
    }

    private static MultiboxState Other(string name, uint avatar, string server = "Sunrise") => new(Guid.NewGuid(), server, Guid.Empty, 1, name, avatar, null, false, false, [], "", null, false);

    [Fact]
    public void ItSaysWhoAndWhereItIs()
    {
        using var s = new Seat();
        s.World.Client.PlayerObjectId = 0;
        Assert.Null(s.Box.Capture());
        s.World.Client.PlayerObjectId = Me;
        s.Box.Options = new(true, CombinePresence: true, FollowLeaderTarget: true, FollowLeaderDock: true, FollowLeaderWormhole: true);
        s.Group(true, 6, Ann, Bo);
        var state = s.Box.Capture()!;
        var context = state.Context!;
        Assert.Equal((s.Box.Instance, "Sunrise", 7u, "Jenna", Me, true, "Beta", true, null), (state.Instance, state.Server, state.Character, state.Name, state.Avatar, state.Leader, state.Sector, state.InFormation, state.StationContext));
        Assert.Equal([Ann, Bo], state.GroupMembers);
        Assert.Equal((true, false, true, false, true, true), (state.FollowTarget, state.FollowFire, state.FollowDock, state.FollowLaunch, state.FollowWormhole, state.CombinePresence));
        Assert.Equal((7u, Me, Me, (ulong)s.World.Client.GetShipObject()!.Address, 3u), (context.Character, context.Avatar, context.Ship, context.Owner, context.Sector));
        Assert.NotEqual(Guid.Empty, context.Session);
        Assert.Equal((null, 0, 0), (state.RedDragon, state.CreateWormhole, state.ExtendedWormhole));
        // The account as the earlier clients work it out (SdlApplication.TickMultiboxSecond), so that both know each other; its name is not told.
        Assert.Equal(new Guid(System.Security.Cryptography.SHA256.HashData("SUNRISE/SOMEBODY"u8).AsSpan(0, 16)), state.Account);
        Assert.DoesNotContain("somebody", System.Text.Json.JsonSerializer.Serialize(state), StringComparison.OrdinalIgnoreCase);

        s.Station(21);
        state = s.Box.Capture()!;
        Assert.Null(state.Context);
        Assert.Equal((7u, Me, 0u, 0ul, 21u, context.Session), (state.StationContext!.Character, state.StationContext.Avatar, state.StationContext.Ship, state.StationContext.Owner, state.StationContext.Sector, state.StationContext.Session));
        s.World.Client.IsLoading = true;
        state = s.Box.Capture()!;
        Assert.Equal((null, null), (state.Context, state.StationContext));
        s.World.Client.IsLoading = false;
        s.Station(0);
        Assert.Equal(context, s.Box.Capture()!.Context);
        s.World.Client.Lose();
        Assert.Null(s.Box.Capture()!.Context);
        using var another = new Seat();
        Assert.NotEqual(context.Session, another.Box.Context!.Session);
    }

    [Fact]
    public void TheSameStateIsTheSameObject()
    {
        using var s = new Seat();
        s.Group(false, 4, Ann, Bo);
        MultiboxState[] peers = [Other("Bo", Bo), Other("ann", Ann)];
        var last = s.Box.Capture()!;
        s.Box.LookAt(peers);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            s.Box.LookAt(peers);
            if (!ReferenceEquals(last, s.Box.Capture())) throw new InvalidOperationException();
        }
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());

        var changes = new (string Name, Action Do)[]
        {
            ("leads", () => s.Group(true, 4, Ann, Bo)), ("another member", () => s.Group(true, 4, Ann, 23)), ("one less", () => s.Group(true, 4, Ann)), ("no formation", () => s.Group(true, 0, Ann)),
            ("sector", () => s.World.SetSector(4)), ("its name", () => s.World.SetPlace("Far", "Gamma")), ("options", () => s.Box.Options = new(true, FollowLeaderFire: true)), ("station", () => s.Station(5)), ("another station", () => s.Station(6)), ("space", () => s.Station(0)),
            ("what the friends see", () => s.Box.Presence = new("Beta", "Jenna", 1)),
            ("launch", () => s.Box.LaunchGroup = Guid.NewGuid()), ("host", () => s.Box.IsHost = true), ("another avatar", () => s.World.Client.PlayerObjectId = 10),
        };
        foreach (var (name, change) in changes)
        {
            change();
            var now = s.Box.Capture()!;
            Assert.False(ReferenceEquals(last, now), name);
            Assert.NotEqual(last, now);
            Assert.Same(now, s.Box.Capture());
            last = now;
        }
    }

    private static void End(MultiboxPeer bus) => bus.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));

    /// <summary>What it says of itself anew does not take the layout of focus mode away, which another one tells (<see cref="NextMultiboxFocus"/>).</summary>
    [Fact]
    public void TheLayoutOfFocusModeStays()
    {
        using var s = new Seat();
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-multibox-" + Guid.NewGuid().ToString("N"));
        var bus = new MultiboxPeer(folder, s.Box.Capture()!);
        s.Box.Bus = bus;
        s.Box.Options = new(true);
        var layout = new MultiboxFocusLayout(5, true, s.Box.Instance, 0, 0, 800, 600);
        bus.PublishFocus(layout);
        s.Box.Step();
        s.World.SetSector(4);
        s.World.Client.FrameTime += 1000;
        s.Box.Step();
        Assert.Equal((4u, layout), (bus.Current.Context!.Sector, bus.Current.Focus));
        End(bus);
        s.Box.Bus = null;
        try { Directory.Delete(folder, true); }
        catch (IOException) { }
    }

    [Fact]
    public void ItsOwnClientsAreThoseInItsGroupByName()
    {
        using var s = new Seat();
        MultiboxState[] peers = [Other("Bo", Bo), Other("ann", Ann), Other("Cy", 23), Other("Dee", Ann, "PTR"), Other("Jenna", Me), Other("Jenna", Ann) with { Instance = s.Box.Instance }];
        s.Box.LookAt(peers);
        Assert.Empty(s.Box.Own);
        s.Group(true, 0, Me, Ann, Bo, 40);
        s.Box.LookAt(peers);
        Assert.Equal(["ann", "Bo"], s.Box.Own.Select(static p => p.Name));
        s.Group(true, 0, Bo);
        s.Box.LookAt(peers);
        Assert.Equal(["Bo"], s.Box.Own.Select(static p => p.Name));
    }

    [Fact]
    public void WhoLeadsAndWhoFollows()
    {
        using var leader = new Seat();
        leader.Group(true, 6, Ann);
        var his = leader.Box.Context!;
        Assert.True(leader.Box.CanLead(his, Ann));
        Assert.False(leader.Box.CanLead(his, Bo) || leader.Box.CanLead(his, Me) || leader.Box.CanLead(his with { Sector = 4 }, Ann));
        leader.Group(true, 6, Me, Ann); // the server names him too
        Assert.False(leader.Box.CanLead(his, Me));
        leader.Group(true, 0, Ann);
        Assert.Equal((false, true), (leader.Box.CanLead(his, Ann), leader.Box.CanLead(his, Ann, false)));
        leader.Group(false, 6, Ann);
        Assert.False(leader.Box.CanLead(his, Ann, false));
        leader.Group(true, 6, Ann);
        foreach (var (mode, may) in new[] { (0, true), (1, true), (2, false), (5, true) })
        {
            leader.World.Client.PutMode(mode);
            Assert.Equal((mode, may), (mode, leader.Box.CanLead(his, Ann)));
        }
        leader.World.Client.PutMode(0);
        leader.Station(5);
        leader.Group(true, 0, Ann);     // inside there is no formation
        Assert.Equal((false, true), (leader.Box.CanLead(his, Ann), leader.Box.CanLead(leader.Box.StationContext!, Ann)));

        using var follower = new Seat("Ann", 8);
        follower.Group(false, 6, 100);
        var mine = follower.Box.Context!;
        var leaders = his with { Avatar = 100, Ship = 100 };
        var input = new EnbMultiboxInput(Guid.NewGuid(), "target", 80, leaders);
        Assert.True(follower.Box.CanFollow(input, mine));
        Assert.False(follower.Box.CanFollow(input with { Id = Guid.Empty }, mine));
        Assert.False(follower.Box.CanFollow(input, mine with { Owner = 1 }));
        Assert.False(follower.Box.CanFollow(input with { Context = leaders with { Sector = 4 } }, mine));
        Assert.False(follower.Box.CanFollow(input with { Context = leaders with { Avatar = 101 } }, mine));
        Assert.False(follower.Box.CanFollow(input with { Context = leaders with { Avatar = Me } }, mine));
        follower.World.Client.PutMode(3);
        Assert.False(follower.Box.CanFollow(input, mine));
        follower.World.Client.PutMode(0);
        follower.Group(false, 0, 100);
        Assert.False(follower.Box.CanFollow(input, mine));
        follower.Group(true, 6, 100);
        Assert.False(follower.Box.CanFollow(input, mine));
        follower.Station(5);
        follower.Group(false, 0, 100);
        var inside = follower.Box.StationContext!;
        var launch = new EnbMultiboxInput(Guid.NewGuid(), "launch", 5, new(1, 100, 0, 0, 5));
        Assert.True(follower.Box.CanFollow(launch, inside));
        Assert.False(follower.Box.CanFollow(launch with { Action = "target" }, inside) || follower.Box.CanFollow(launch with { Target = 6 }, inside) || follower.Box.CanFollow(launch with { Context = launch.Context with { Ship = 3 } }, inside));
    }

    /// <summary>Two ported clients over the real pipe: each finds the other, and what the leader does is allowed at the follower by the earlier client's rules (<see cref="MultiboxMessage.Allows"/>).</summary>
    [Fact]
    public async Task TwoClientsFindEachOther()
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-multibox-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (his, mine) = Two();
            await using var leader = new MultiboxPeer(folder, his);
            await using var follower = new MultiboxPeer(folder, mine);
            var clock = Stopwatch.StartNew();
            while (leader.Peers.Length == 0 || follower.Peers.Length == 0)
            {
                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), "the two did not find each other");
                await Task.Delay(50);
            }
            var seen = follower.Peers[0];
            Assert.Equal((his.Name, his.Context, his.Leader, his.InFormation), (seen.Name, seen.Context, seen.Leader, seen.InFormation));
            Assert.Equal(his.GroupMembers, seen.GroupMembers);
            var input = new EnbMultiboxInput(Guid.NewGuid(), "target", 80, his.Context!);
            await leader.SendAsync(mine.Instance, "command", input.Id, input.Action, command: input, recipient: leader.Peers[0].Context);
            MultiboxMessage? message;
            while (!follower.TryReceive(out message))
            {
                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(90), "the command did not come");
                await Task.Delay(20);
            }
            Assert.True(message!.Allows(seen, mine.Context, "Sunrise", new(true, FollowLeaderTarget: true)));
            Assert.False(message.Allows(seen, mine.Context, "Sunrise", new(true)));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        static (MultiboxState, MultiboxState) Two()
        {
            using var a = new Seat();
            a.World.Client.PlayerObjectId = a.World.Client.ShipObjectId = 9;
            a.Group(true, 6, Ann);
            var his = a.Box.Capture()!;
            using var b = new Seat("Ann", 8);
            b.World.AddObject(Ann, 1, default);
            b.World.Client.PlayerObjectId = b.World.Client.ShipObjectId = Ann;
            b.Group(false, 6, Me);
            return (his, b.Box.Capture()!);
        }
    }
}
