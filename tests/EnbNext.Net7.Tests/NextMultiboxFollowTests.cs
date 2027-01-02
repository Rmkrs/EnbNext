using System.Diagnostics;
using System.Numerics;
using EnbNext.App;
using EnbNext.Engine;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;

namespace EnbNext.Net7.Tests;

/// <summary>What the leader does with his ship is done by his own clients that follow, each with its own buttons; three ported clients over the real pipe. The clocks of the clients are the test's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextMultiboxFollowTests
{
    private const uint Ann = 21, Bo = 22, Rock = 80, Base = 81;
    private const string Gone = "the clients did not come together";

    /// <summary>The leader (9), Ann and Bo, in the same sector with two things to look at.</summary>
    internal sealed class Table : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-multibox-" + Guid.NewGuid().ToString("N"));
        public string Folder => _folder;
        public readonly Seat[] Seats;
        public readonly List<string> Pressed = [];
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        public Seat Leader => Seats[0];

        /// <summary>With as many others as it says, five at most.</summary>
        public Table(int others = 2)
        {
            string[] names = ["Ann", "Bo", "Cy", "Dan", "Eve"];
            Seats = [new(), .. names.Take(others).Select(static (name, i) => new Seat(name, 8 + 2 * (uint)i))];
            uint[] ids = [NextOwnWorld.Player, .. Enumerable.Range(0, others).Select(static i => Ann + (uint)i)];
            for (int i = 0; i < Seats.Length; i++)
            {
                var seat = Seats[i];
                var client = seat.World.Client;
                if (i > 0) seat.World.AddObject(ids[i], 1, default);
                client.PlayerObjectId = client.ShipObjectId = ids[i];
                seat.World.AddObject(Rock, 0x26, new Vector3(100f, 0f, 0f));
                seat.World.AddObject(Base, 0xC, new Vector3(200f, 0f, 0f));
                string name = seat.Box.Pilot.Name;
                client.Pressed = verb =>
                {
                    Pressed.Add(name + " " + verb.ToString("X"));
                    Assert.Null(client.PlayersDeeds); // it is none of the player's, so it is not held again
                };
                client.OwnDeeds = seat.Box;
                seat.Box.Options = new(true, FollowLeaderTarget: true, FollowLeaderFire: true, FollowLeaderDock: true);
                seat.Group(i == 0, 6, [.. ids.Where(id => id != ids[i])]);
                seat.World.TakeSent();
            }
            foreach (var seat in Seats) seat.Box.Bus = new(_folder, seat.Box.Capture()!);
            Until(() => Seats.All(s => s.Box.Bus!.Peers.Length == others));
        }

        public void Dispose()
        {
            foreach (var seat in Seats) seat.Box.Bus?.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));
            for (int i = Seats.Length - 1; i >= 0; i--) Seats[i].Dispose();
            try { Directory.Delete(_folder, true); }
            catch (IOException) { }
        }

        public void Until(Func<bool> there)
        {
            while (!there())
            {
                Assert.True(_clock.Elapsed < TimeSpan.FromSeconds(60), Gone);
                Step(1);
                Thread.Sleep(5);
            }
        }

        public void Step(uint time)
        {
            foreach (var seat in Seats)
            {
                seat.World.Client.FrameTime += time;
                seat.Box.Play?.Step();
                seat.Box.Step();
            }
        }

        /// <summary>What a client says of itself is with the others.</summary>
        public void Publish(Func<bool> seen)
        {
            foreach (var seat in Seats) seat.Box.Bus!.Publish(seat.Box.Capture()!);
            Until(seen);
        }

        /// <summary>The server names the target that was asked for.</summary>
        public static void Answer(Seat seat, uint target)
        {
            var client = seat.World.Client;
            seat.World.Shown.ShownTarget = target == 0 ? null : client.FindClientObjectByObjectId(target);
            client.Targeting12A4!.IsPending10 = false;
        }

        /// <summary>A deed that nobody follows, and then one that all follow: when that has come, nothing of the first came.</summary>
        public void Nothing()
        {
            Until(() => Seats[1..].All(static s => s.World.Sent.Count > 0));
        }
    }

    private static string TargetPacket(uint pilot, uint target) => "17 " + Convert.ToHexString(BitConverter.GetBytes(pilot)) + Convert.ToHexString(BitConverter.GetBytes(target));

    [Fact]
    public void TheTargetAndTheWeapons()
    {
        using var t = new Table();
        var leader = t.Leader.World.Client;
        leader.Targeting12A4!.Select(leader.FindClientObjectByObjectId(Rock));
        t.Until(() => t.Seats[1].World.Sent.Count > 0 && t.Seats[2].World.Sent.Count > 0);
        Assert.Equal([TargetPacket(Ann, Rock)], t.Seats[1].World.TakeSent());
        Assert.Equal([TargetPacket(Bo, Rock)], t.Seats[2].World.TakeSent());
        Table.Answer(t.Leader, Rock);

        // The weapons: at once too, before the server has named the target there; as the key does it.
        t.Leader.World.TakeSent();
        ((IEnbInterfaceClient)leader).SendPlayerAction(EnbSClient.FireAllAction, leader.PlayerObjectId, 0);
        string pressed = Assert.Single(t.Leader.World.TakeSent());
        t.Until(() => t.Seats[1].World.Sent.Count > 0 && t.Seats[2].World.Sent.Count > 0);
        Assert.Equal("2C 09000000090000000900000000000000", pressed); // who, the action 9, at whom, nothing
        Assert.Equal(["2C 15000000090000001500000000000000"], t.Seats[1].World.TakeSent());
        Assert.Single(t.Seats[2].World.TakeSent());

        // Ann looks at something else: she does not fire at that; Bo does. The order of the deeds stays.
        Table.Answer(t.Seats[1], Base);
        Table.Answer(t.Seats[2], Rock);
        ((IEnbInterfaceClient)leader).SendPlayerAction(EnbSClient.FireAllAction, leader.PlayerObjectId, 0);
        leader.Targeting12A4.Select(null);
        t.Until(() => t.Seats[1].World.Sent.Count > 0 && t.Seats[2].World.Sent.Count > 1);
        Assert.Equal([TargetPacket(Ann, 0)], t.Seats[1].World.TakeSent());
        Assert.Equal(TargetPacket(Bo, 0), t.Seats[2].World.TakeSent()[1]);

        // What Next does for him is not his deed, nor is what a follower does told on.
        leader.FireAllQuietly();
        leader.SelectQuietly(leader.FindClientObjectByObjectId(Base));
        foreach (var seat in t.Seats) Table.Answer(seat, 0);
        leader.Targeting12A4.Select(leader.FindClientObjectByObjectId(Rock));
        t.Nothing();
        Assert.Equal([TargetPacket(Ann, Rock)], t.Seats[1].World.TakeSent());

        // What her client does not know yet is nothing to look at: she keeps what she has.
        foreach (var seat in t.Seats) Table.Answer(seat, Rock);
        t.Seats[2].World.TakeSent();
        ((IEnbInterfaceClient)leader).SendPlayerAction(0x1E, leader.PlayerObjectId, 0); // the scanner's button, which nobody follows
        t.Leader.World.AddObject(82, 0xC, new Vector3(300f, 0f, 0f));
        leader.Targeting12A4.Select(leader.FindClientObjectByObjectId(82));
        Table.Answer(t.Leader, 82);
        leader.Targeting12A4.Select(leader.FindClientObjectByObjectId(Base));
        t.Nothing();
        Assert.Equal([TargetPacket(Ann, Base)], t.Seats[1].World.TakeSent());
        Assert.Equal([TargetPacket(Bo, Base)], t.Seats[2].World.TakeSent());
    }

    [Fact]
    public void OnlyThoseWhoFollowAndOnlyTheLeader()
    {
        using var t = new Table();
        var leader = t.Leader.World.Client;
        // Ann follows no target.
        t.Seats[1].Box.Options = new(true, FollowLeaderFire: true);
        t.Publish(() => t.Leader.Box.Bus!.Peers.Any(static p => p.Name == "Ann" && !p.FollowTarget));
        leader.Targeting12A4!.Select(leader.FindClientObjectByObjectId(Rock));
        t.Until(() => t.Seats[2].World.Sent.Count > 0);
        Table.Answer(t.Leader, Rock);
        ((IEnbInterfaceClient)leader).SendPlayerAction(EnbSClient.FireAllAction, leader.PlayerObjectId, 0); // she fires at what she looks at
        t.Until(() => t.Seats[1].World.Sent.Count > 0 && t.Seats[2].World.Sent.Count > 1);
        Assert.StartsWith("2C ", Assert.Single(t.Seats[1].World.TakeSent()));

        // Bo does something: nobody follows him.
        t.Seats[2].World.TakeSent();
        var bo = t.Seats[2].World.Client;
        Table.Answer(t.Seats[2], 0);
        bo.Targeting12A4!.Select(bo.FindClientObjectByObjectId(Base));
        t.Leader.World.TakeSent();
        for (int i = 0; i < 20; i++) t.Step(16);
        Assert.Empty(t.Leader.World.TakeSent());
        Assert.Empty(t.Seats[1].World.TakeSent());

        // Without the formation nobody follows; the order of a leader of before finds nobody either.
        t.Leader.Group(true, 0, Ann, Bo);
        leader.Targeting12A4.Select(null);
        t.Leader.Group(true, 6, Ann, Bo);
        t.Seats[2].World.TakeSent();
        Table.Answer(t.Leader, 0);
        leader.Targeting12A4.Select(leader.FindClientObjectByObjectId(Base));
        t.Until(() => t.Seats[2].World.Sent.Count > 0);
        Assert.Equal([TargetPacket(Bo, Base)], t.Seats[2].World.TakeSent());

        // Her own client says that she does not fly in it: she does nothing, whatever the leader's says.
        t.Seats[1].Box.Options = new(true, FollowLeaderTarget: true);
        t.Publish(() => t.Leader.Box.Bus!.Peers.All(static p => p.FollowTarget));
        foreach (var seat in t.Seats) Table.Answer(seat, 0);
        t.Seats[1].Group(false, 0, NextOwnWorld.Player, Bo);
        leader.Targeting12A4.Select(leader.FindClientObjectByObjectId(Rock));
        t.Until(() => t.Seats[2].World.Sent.Count > 0);
        for (int i = 0; i < 40; i++) { t.Step(1); Thread.Sleep(5); }
        Assert.Empty(t.Seats[1].World.TakeSent());

        // Switched off, nothing goes out and nothing is held.
        t.Leader.Box.Options = new(false);
        leader.VerbsNow = [EnbVerbs.Dock];
        Table.Answer(t.Leader, Base);
        Assert.False(((IEnbOwnDeeds)t.Leader.Box).Holds(Base, EnbVerbs.Dock));
    }

    /// <summary>Dock and land: the others first, one after the other with 400 ms between them, the leader last.</summary>
    [Theory]
    [InlineData(EnbVerbs.Dock)]
    [InlineData(EnbVerbs.Land)]
    public void TheOthersGoInFirst(uint verb)
    {
        using var t = new Table();
        foreach (var seat in t.Seats)
        {
            seat.World.Client.VerbsNow = [EnbVerbs.Scan, verb];
            Table.Answer(seat, Base);
        }
        IEnbOwnDeeds his = t.Leader.Box;
        Assert.False(his.Holds(Rock, verb) || his.Holds(Base, EnbVerbs.Register) || t.Leader.Box.IsLeadingIn);
        Assert.True(his.Holds(Base, verb));
        t.Until(() => t.Pressed.Count == 1);
        Assert.True(his.Holds(Base, verb));                 // he presses again: it does not begin anew
        string first = t.Pressed[0];
        // The clock stands: the next one waits however long it takes.
        for (int i = 0; i < 40; i++) { t.Step(0); Thread.Sleep(5); }
        Assert.Single(t.Pressed);
        t.Step(NextMultibox.DockStagger);
        t.Until(() => t.Pressed.Count == 2);
        Assert.Equal(new[] { "Ann", "Bo" }.Select(name => name + " " + verb.ToString("X")).Order(), t.Pressed.Order());
        Assert.True(t.Leader.Box.IsLeadingIn);
        t.Step(NextMultibox.DockStagger);
        t.Until(() => t.Pressed.Count == 3);
        Assert.Equal(("Jenna " + verb.ToString("X"), false), (t.Pressed[2], t.Leader.Box.IsLeadingIn));
        Assert.NotEqual(first, t.Pressed[1]);

        // One who has another target, or whose button is off, does not go in; the leader does.
        t.Pressed.Clear();
        Table.Answer(t.Seats[1], Rock);
        t.Seats[2].World.Client.VerbsNow = [verb | 3];
        Assert.True(his.Holds(Base, verb));
        for (int i = 0; i < 400 && t.Pressed.Count == 0; i++) { t.Step(NextMultibox.DockStagger); Thread.Sleep(5); }
        Assert.Equal(["Jenna " + verb.ToString("X")], t.Pressed);

        // He turns to something else while the others go: his own press falls away.
        t.Pressed.Clear();
        Assert.True(his.Holds(Base, verb));
        Table.Answer(t.Leader, Rock);
        for (int i = 0; i < 400 && t.Leader.Box.IsLeadingIn; i++) { t.Step(NextMultibox.DockStagger); Thread.Sleep(5); }
        Assert.Equal((false, 0), (t.Leader.Box.IsLeadingIn, t.Pressed.Count));
    }

    [Fact]
    public void AloneNothingIsHeldAndAQuietFrameMakesNothing()
    {
        using var t = new Table();
        t.Leader.Group(true, 6);
        t.Leader.World.Client.VerbsNow = [EnbVerbs.Dock];
        Table.Answer(t.Leader, Base);
        Assert.False(((IEnbOwnDeeds)t.Leader.Box).Holds(Base, EnbVerbs.Dock));
        for (int i = 0; i < 50; i++) t.Leader.Box.Step();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => t.Leader.Box.Step());
    }
}
