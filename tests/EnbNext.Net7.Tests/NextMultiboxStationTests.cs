using System.Diagnostics;
using System.Numerics;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.NextStationWalkTests;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>The player's own clients in a station: they walk behind the leader, launch with him and stand where he does when they arrive. The one that follows is in a real station; the leader is another client over the real pipe.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextMultiboxStationTests(Xunit.Abstractions.ITestOutputHelper output) : IDisposable
{
    private readonly NextStationWalkTests _around = new(output);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-station-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _around.Dispose();
        try { Directory.Delete(_folder, true); }
        catch (IOException) { }
    }

    private static bool Goes(EnbClientAvatarObject person) => (person.F2F8 & 1) != 0;

    /// <summary>He comes up to the leader as near as the option says and stands; the leader in another room: through the doors behind him; in another station or without one: he stays. The player's own steps end it for two seconds. With free movement the same.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void HeWalksBehindTheLeader(bool free) => _around.Station((rig, client, play) =>
    {
        play.Walk.FreeMovement = free;
        Go(rig, client, play, 1);
        uint station = (uint)client.StationId1324;
        var from = At(client.Room.PlayerCC!.Person04!);
        Assert.Equal((station, 1, from), (play.Walk.Place!.Value.Station, play.Walk.Place.Value.Room, play.Walk.Place.Value.Place));
        float Away(Vector3 place) => Vector2.Distance(new(place.X, place.Y), new(At(client.Room.PlayerCC!.Person04!).X, At(client.Room.PlayerCC!.Person04!).Y));
        Assert.True(play.Walk.WalkTo("room/2", 2));
        for (int i = 0; i < 3000 && Away(from) < 30f && client.Room.RoomAC == 1; i++) Step(rig, client, play, 1);
        play.Walk.End();
        Step(rig, client, play, 5);
        float before = Away(from);
        Assert.True(before >= 30f && client.Room.RoomAC == 1 && !Goes(client.Room.PlayerCC!.Person04!), $"{before} {client.Room.RoomAC}");

        play.Walk.FollowDistance = 12f;
        play.Walk.Leader = (station + 1, 1, from, false);
        Step(rig, client, play, 20);
        Assert.False(play.Walk.IsFollowing);
        play.Walk.Leader = (station, 1, from, false);
        for (int i = 0; i < 200 && !Goes(client.Room.PlayerCC!.Person04!); i++) Step(rig, client, play, 1); // he turns first
        Assert.Equal((true, true), (play.Walk.IsFollowing, Goes(client.Room.PlayerCC!.Person04!)));

        // He walks; far away or when the leader runs, he runs.
        Assert.Equal(0, client.Room.PlayerCC!.Person04!.F2F4);
        play.Walk.Leader = (station, 1, from, true);
        Step(rig, client, play, 1);
        Assert.NotEqual(0, client.Room.PlayerCC!.Person04!.F2F4);
        play.Walk.Leader = (station, 1, from, false);
        Step(rig, client, play, 1);
        Assert.Equal(0, client.Room.PlayerCC!.Person04!.F2F4);
        var on = Vector2.Normalize(new Vector2(from.X, from.Y) - new Vector2(At(client.Room.PlayerCC.Person04).X, At(client.Room.PlayerCC.Person04).Y)) * 41f;
        play.Walk.Leader = (station, 1, At(client.Room.PlayerCC.Person04) + new Vector3(on, 0f), false);
        Step(rig, client, play, 1);
        Assert.NotEqual(0, client.Room.PlayerCC!.Person04!.F2F4);
        play.Walk.Leader = (station, 1, from, false);
        Step(rig, client, play, 1);

        // Something else has him (he was sent somewhere, a window): he stands at once, and goes on behind it.
        client.Room.Byte1FE = true;
        Step(rig, client, play, 1);
        Assert.Equal((false, 0), (play.Walk.IsFollowing, client.Room.PlayerCC!.Person04!.F2F8 & 0xF));
        client.Room.Byte1FE = false;
        for (int i = 0; i < 200 && !Goes(client.Room.PlayerCC!.Person04!); i++) Step(rig, client, play, 1);
        Assert.True(play.Walk.IsFollowing);

        // While he types he stands, at once.
        Assert.True(play.Walk.Steer(client.Room, client.Room.PlayerCC!.Person04!, false, false, true));
        Assert.Equal((false, 0), (play.Walk.IsFollowing, client.Room.PlayerCC!.Person04!.F2F8 & 0xF));
        for (int i = 0; i < 200 && !Goes(client.Room.PlayerCC!.Person04!); i++) Step(rig, client, play, 1);
        Assert.True(play.Walk.IsFollowing);

        // He takes a step himself.
        client.Room.Key214 = true;
        Step(rig, client, play, 2);
        Assert.False(play.Walk.IsFollowing);
        client.Room.Key214 = false;
        uint left = client.FrameTime;
        Step(rig, client, play, 1);
        Assert.False(play.Walk.IsFollowing);
        while (client.FrameTime - left < 1900) Step(rig, client, play, 1);
        Assert.False(play.Walk.IsFollowing);
        while (client.FrameTime - left < 2200) Step(rig, client, play, 1);
        Assert.True(play.Walk.IsFollowing);
        for (int i = 0; i < 1500 && play.Walk.IsFollowing; i++) Step(rig, client, play, 1);
        Assert.InRange(Away(from), 5f, 12f);
        Step(rig, client, play, 5);
        Assert.False(play.Walk.IsFollowing || Goes(client.Room.PlayerCC!.Person04!));

        play.Walk.Leader = (station, 0, default, true);
        for (int i = 0; i < 3000 && client.Room.RoomAC != 0; i++) Step(rig, client, play, 1);
        Assert.Equal(0, client.Room.RoomAC);
        play.Walk.Leader = null;
        Step(rig, client, play, 5);
        Assert.False(play.Walk.IsFollowing);
    });

    private sealed class Deeds : IEnbOwnDeeds
    {
        public int Launches;
        public void Targeted(uint target) { }
        public void FiredAll() { }
        public bool Holds(uint target, uint verb) => false;
        public void Launched() => Launches++;
    }

    /// <summary>Over the pipe: the leader's place in the station is where his clients walk to, his launch is theirs when they are in the hangar and want that, and theirs is told to nobody.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheyGoWithTheLeader()
    {
        const uint Boss = 21;
        using var leader = new Seat();      // before the station: what it sets for all is the station's then
        _around.Station((rig, client, play) =>
        {
            leader.World.Client.PlayerObjectId = Boss;
            int station = client.StationId1324;
            leader.Station(station);
            leader.Group(true, 0, client.PlayerObjectId);
            EnbStationRoomNameTests.Join(client, (int)Boss);
            var box = new NextMultibox(client, NextMultiboxPilot.Of("Sunrise", "somebody", 8, "Ann"), Guid.NewGuid()) { Play = play, Options = new(true, StationFollowDistance: 9) };
            leader.Box.Options = new(true);
            client.OwnDeeds = box;
            (leader.Box.Bus, box.Bus) = (new(_folder, leader.Box.Capture()!), new(_folder, box.Capture()!));
            var clock = Stopwatch.StartNew();
            // There is no room round this leader: where he stands is said for him, also when something else of him has changed.
            (MultiboxStationPose? At, MultiboxStationSpawn? Spawn)? told = null;
            void Tell(MultiboxStationPose? at, MultiboxStationSpawn? spawn)
            {
                told = (at, spawn);
                leader.Box.Bus!.Publish(leader.Box.Capture()! with { StationPose = at, StationSpawn = spawn });
            }

            void Until(Func<bool> there, string what)
            {
                while (!there())
                {
                    Assert.True(clock.Elapsed < TimeSpan.FromSeconds(90), what);
                    leader.World.Client.FrameTime += 100;
                    leader.Box.Step();
                    if (told is { } t && box.Bus!.Peers is [var last] && last.StationPose != t.At) Tell(t.At, t.Spawn);
                    Step(rig, client, play, 1);
                    box.Step();
                    if (box.Capture() is { } now) box.Bus!.Publish(now); // as the program does
                    Thread.Sleep(2);
                }
            }

            try
            {
                Until(() => leader.Box.Bus!.Peers.Length == 1 && box.Bus!.Peers.Length == 1 && leader.Box.Bus.Peers[0].StationPose is not null, "they find each other");
                var pose = leader.Box.Bus!.Peers[0].StationPose!;
                Assert.Equal(((uint)station, (uint)client.Room.RoomAC), (pose.Starbase, pose.Room));
                // Each step and each other place is told, though nothing else of him changes.
                Go(rig, client, play, pose.Room == 1 ? 2 : 1);
                Until(() => leader.Box.Bus.Peers[0].StationPose is { } now && now.Room == client.Room.RoomAC && now.Room != pose.Room, "he is in another room");
                Until(() => !Goes(client.Room.PlayerCC!.Person04!), "he stands");
                for (int i = 0; i < 20; i++) Step(rig, client, play, 1);
                Until(() => leader.Box.Bus.Peers[0].StationPose is { } now && new Vector3(now.X, now.Y, now.Z) == At(client.Room.PlayerCC!.Person04!), "where he stands");
                play.Walk.PickSpawn(9);
                Until(() => leader.Box.Bus.Peers[0].StationSpawn is { Max: 9 }, "his new place");
                // Only with the option.
                Tell(new((uint)station, 1, 1f, 2f, 3f, true), new((uint)station, 3, 4));
                Until(() => box.Bus!.Peers[0].StationPose is { X: 1f } && box.Own.Count == 1, "the leader's place");
                uint since = client.FrameTime;
                Until(() => client.FrameTime - since > 1500, "it looks once a second");
                Assert.Null(play.Walk.Leader);
                Assert.Null(play.Walk.SharedSpawn!((uint)station, 4));
                box.Options = box.Options with { FollowLeaderStation = true, SharedStationSpawn = true };
                Until(() => play.Walk.Leader is not null, "he follows");
                Assert.Equal(((uint)station, 1, new Vector3(1f, 2f, 3f), true), play.Walk.Leader!.Value);
                Assert.Equal(9f, play.Walk.FollowDistance);
                Assert.Equal((3, null, null), (play.Walk.SharedSpawn((uint)station, 4), play.Walk.SharedSpawn((uint)station, 17), play.Walk.SharedSpawn((uint)station + 1, 4)));
                Assert.Equal(3, play.Walk.PickSpawn(4));
                Assert.Equal(((uint)station, 3, 4), play.Walk.Spawn!.Value);
                Until(() => leader.Box.Bus.Peers[0].StationSpawn is { Index: 3, Max: 4 }, "which place he got");
                // Who leads himself follows nobody, and nobody follows one who does not lead.
                var group = client.FindGroup();
                NextOwnWorld.Set(&group->IsGroupLeader, (byte)1);
                Until(() => play.Walk.Leader is null, "he leads himself");
                NextOwnWorld.Set(&group->IsGroupLeader, (byte)0);
                Until(() => play.Walk.Leader is not null, "he follows again");
                // Multibox switched off: at once.
                var with = box.Options;
                box.Options = with with { Enabled = false };
                box.Step();
                Assert.Null(play.Walk.Leader);
                box.Options = with;
                Until(() => play.Walk.Leader is not null, "it is on again");
                leader.Group(false, 0, client.PlayerObjectId);
                Tell(new((uint)station, 1, 1f, 2f, 3f, true), new((uint)station, 3, 4));
                Until(() => leader.Box.Bus.Peers.Length == 1 && box.Bus!.Peers[0] is { Leader: false, StationPose: not null }, "it is heard");
                since = client.FrameTime;
                Until(() => client.FrameTime - since > 1500, "it looks once a second");
                Assert.Null(play.Walk.Leader); // the other one does not lead
                leader.Group(true, 0, client.PlayerObjectId);
                Tell(new((uint)station + 1, 1, 1f, 2f, 3f, true), null);
                Until(() => play.Walk.Leader is null, "the leader is in another station");

                // The launch.
                Go(rig, client, play, 0);
                ((IEnbOwnDeeds)leader.Box).Launched();
                box.Options = box.Options with { FollowLeaderLaunch = true };
                Until(() => leader.Box.Bus.Peers[0].FollowLaunch, "he wants to launch with him");
                Assert.False(client.Room.Byte201); // the one before was nobody's
                var deeds = new Deeds();
                client.OwnDeeds = deeds;
                // From another station nobody is told, though each would look at it again when he hears it.
                var telling = (System.Collections.ICollection)typeof(NextMultibox).GetField("_telling", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(leader.Box)!;
                leader.Station(station + 5);
                ((IEnbOwnDeeds)leader.Box).Launched();
                Assert.Empty(telling);
                leader.Station(station);
                ((IEnbOwnDeeds)leader.Box).Launched();
                leader.Station(0); // and he is gone
                Until(() => client.Room.Byte201, "he launches");
                Assert.Equal(0, deeds.Launches);
                Until(() => leader.Box.Bus.Peers[0].StationPose is null, "he has no place any more");
            }
            finally
            {
                foreach (var bus in new[] { leader.Box.Bus!, box.Bus! }) bus.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));
                box.Play = null;
                client.OwnDeeds = null;
            }

            Assert.Null(play.Walk.SharedSpawn);
        });
    }

    /// <summary>The player's click on his ship is told once; the same for him by Next is told to nobody, and elsewhere than in the hangar it does nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLaunchIsToldOnce() => _around.Station((rig, client, play) =>
    {
        var deeds = new Deeds();
        client.OwnDeeds = deeds;
        Go(rig, client, play, 1);
        Assert.False(client.LaunchQuietly());
        Go(rig, client, play, 0);
        Assert.True(client.Room.OnAction(EnbStationRoom.ActionShip));
        Assert.True(client.Room.Byte201 && deeds.Launches == 1);
        Assert.False(client.LaunchQuietly()); // he is on his way
        client.OwnDeeds = null;
    });

    /// <summary>Who docks with the leader gets the place that the leader gets, out of as many as that hangar has; it counts once, and not after two minutes; who does not want that gets one by lot.</summary>
    [Fact]
    public void WhoDocksTogetherStandsTogether()
    {
        const uint Base = 81;
        using var t = new Table();
        var plays = t.Seats.Select(static s => new EnbNextPlay(s.World.Client)).ToArray();
        for (int i = 0; i < 3; i++)
        {
            t.Seats[i].Box.Play = plays[i];
            t.Seats[i].Box.Options = new(true, FollowLeaderDock: true, SharedStationSpawn: i != 2);
            t.Seats[i].World.Client.VerbsNow = [EnbVerbs.Dock];
            Table.Answer(t.Seats[i], Base);
        }

        t.Publish(() => t.Leader.Box.Bus!.Peers.All(static p => p.FollowDock));
        void Dock()
        {
            t.Pressed.Clear();
            Assert.True(((IEnbOwnDeeds)t.Leader.Box).Holds(Base, EnbVerbs.Dock));
            for (int i = 0; i < 400 && t.Pressed.Count < 3; i++) { t.Step(NextMultibox.DockStagger); Thread.Sleep(5); }
            Assert.Equal(3, t.Pressed.Count);
        }

        Dock();
        int?[] got = [.. plays.Select(static p => p.Walk.SharedSpawn!(5, 17))];
        Assert.InRange(got[0]!.Value, 0, 17);
        Assert.Equal((got[0], (int?)null), (got[1], got[2]));
        Assert.All(plays, static p => Assert.Null(p.Walk.SharedSpawn!(5, 17)));
        Dock();
        foreach (var seat in t.Seats) seat.World.Client.FrameTime += NextMultibox.DrawHolds;
        Assert.All(plays, static p => Assert.Null(p.Walk.SharedSpawn!(5, 17)));
        // Which one it is: both may be led together.
        foreach (var (draw, last, place) in new[] { (.01, 17, 0), (.5, 4, 2), (.999, 17, 17), (.5, 17, 9) })
        {
            typeof(NextMultibox).GetField("_draw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(t.Seats[1].Box, ((double, uint)?)(draw, t.Seats[1].World.Client.FrameTime));
            Assert.Equal((draw, (int?)place), (draw, plays[1].Walk.SharedSpawn!(5, last)));
        }

        for (int i = 0; i < 3; i++)
        {
            t.Seats[i].Box.Play = null;
            plays[i].Leave();
        }
    }
}
