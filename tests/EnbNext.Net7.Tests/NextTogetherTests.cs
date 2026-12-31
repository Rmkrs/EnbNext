using System.Numerics;
using EnbNext.App;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>The player's clients on a route and in a formation, against a made-up server that does what the real one does: who asks to join is taken at once when he is near, whoever comes into a sector in a formation is put in his place once more three
/// and a half seconds later, and that is refused when the leader warps by then; he is in the formation all the same, and flies alone.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextTogetherTests
{
    private const uint Me = NextOwnWorld.Player, Ann = 21, Bo = 22;
    private const int Alpha = 3, Beta = 4, Gamma = 5, Delta = 6;

    private sealed class NoWindow : INextFocusWindow
    {
        public EnbFocusModePlacement.Area WorkArea => new(0, 0, 1920, 1080);
        public void Place(EnbFocusModePlacement.Area area, bool isThumbnail) { }
        public void Restore() { }
        public void Raise() { }
    }

    private sealed class Sky : IDisposable
    {
        private sealed class Ship(Seat seat, uint id)
        {
            public readonly Seat Seat = seat;
            public readonly uint Id = id;
            public int Formation, Sector = Alpha, To;
            public string Name = "";
            public uint Entered, Due, Loads;
            public bool Placed, Warps;
            public Vector3 At;
        }

        private readonly Ship[] _ships;
        public readonly Table Table = new();
        public readonly NextMultiboxFocus[] Focus;
        public readonly List<string> Said = [];
        /// <summary>How long each takes to load (milliseconds); and what happens in the middle of a jump.</summary>
        public uint[] LoadTime = [1000, 1000, 1000];
        public Action? InTheJump;
        public int Jumps, Warps;
        private uint _warpEnds;
        private bool _jumping;

        public Seat Leader => Table.Leader;
        public EnbNextAutopilot Pilot => Leader.Box.Play!.Autopilot;
        public uint Now => Leader.World.Client.FrameTime;
        private static string Named(int formation) => formation switch { 4 => "Slot", 5 => "Block", 6 => "Pipe", _ => "" };

        /// <param name="logsIn">They have just logged in; else that is over, and nothing is made by itself any more.</param>
        public Sky(int formation = 5, bool logsIn = false)
        {
            uint[] ids = [Me, Ann, Bo];
            _ships = [.. Table.Seats.Select((seat, i) => new Ship(seat, ids[i]))];
            foreach (var ship in _ships)
            {
                var world = ship.Seat.World;
                world.SetPlace("", "");
                world.AddSystem(100, "Far");
                foreach (var (sector, name) in new[] { (Alpha, "Alpha"), (Beta, "Beta"), (Gamma, "Gamma"), (Delta, "Delta") }) world.AddSector((uint)sector, 100, name);
                world.AddWay(Alpha, Beta);
                world.AddWay(Beta, Gamma);
                world.AddWay(Gamma, Delta);
                world.SetPilot((0, 0));
                ship.Seat.Box.Play = new(world.Client);
                ship.Seat.Box.Options = new(true, FollowLeaderWormhole: true) { AutoFormation = formation == 0 && !logsIn ? 0 : 3 };
                ship.Seat.Box.Play.Take(new(AutoFormUp: true));
                ship.At = new Vector3(100f * ship.Id, 0f, 0f);
                (ship.Formation, ship.Name) = (formation, Named(formation));
                Enter(ship, Alpha);
                (ship.Entered, ship.Due) = (0, 0);
                world.Client.Pressed = verb => { if (verb == EnbVerbs.Gate && ship.Id == Me) Jump(); };
                world.Client.OwnPilot = ship.Seat.Box.Play.Autopilot;
            }
            Leader.World.Client.Warps = () => { Warp(); return true; };
            Focus = [.. Table.Seats.Select(static s => new NextMultiboxFocus(s.Box.Instance, s.Box.Pilot.Name, new NoWindow()) { Bus = s.Box.Bus })];
            if (formation != 0) foreach (var ship in _ships[1..]) Put(ship);
            Sync();
            if (logsIn) return;
            Pass(formation == 0 ? 6000u : 1100u);
            foreach (var ship in _ships)
            {
                ship.Seat.Box.Options = ship.Seat.Box.Options with { AutoFormation = 3 };
                ship.Seat.World.TakeSent();
            }
        }

        public void Dispose() => Table.Dispose();

        private void Tell(Ship ship)
        {
            ship.Seat.Group(ship.Id == Me, ship.Formation, [.. _ships.Where(s => s != ship).Select(static s => s.Id)]);
            NextOwnWorld.Set(&ship.Seat.World.Group->FormationName, ship.Name);
        }

        private void State(Ship ship, int warp)
        {
            ship.Warps = warp != 0;
            foreach (var one in _ships)
                if (one != ship && one.Seat.World.Client.FindClientObjectByObjectId(ship.Id) is { } seen) NextOwnWorld.Set(&((EnbShipAuxData*)seen.AuxDataTree)->PrivateWarpState, warp);
            var data = (EnbShipAuxData*)ship.Seat.World.Client.GetPlayerObject()!.AuxDataTree;
            NextOwnWorld.Set(&data->PrivateWarpState, warp);
            NextOwnWorld.Set(&data->WarpAvailable, 2);
            NextOwnWorld.Set(&data->IsIncapacitated, (byte)0);
            NextOwnWorld.Set(&data->LockSpeed, (byte)0);
            NextOwnWorld.Set(&data->MaxSpeed, 100f);
        }

        // Every ship is seen by every client in its sector.
        private void Enter(Ship ship, int sector)
        {
            var world = ship.Seat.World;
            if (world.Sector != 0) world.Remove(80 + world.Sector);
            (ship.Sector, ship.Entered, ship.Due, ship.Placed) = (sector, Now, ship.Formation != 0 ? Now + 3500 : 0, false);
            world.SetSector(sector);
            world.Client.IsLoading = false;
            if (sector != Delta) world.AddGate(80 + (uint)sector, "Gate to " + sector switch { Alpha => "Beta", Beta => "Gamma", _ => "Delta" }, new Vector3(50000f, 0f, 0f));
            world.Shown.ShownTarget = null;
            world.Client.VerbsNow = [];
            State(ship, 0);
            Tell(ship);
            foreach (var one in _ships)
                foreach (var other in _ships)
                    if (one != other) See(one, other);
            Move(ship, ship.At);
        }

        private static void See(Ship one, Ship other)
        {
            bool here = one.Sector == other.Sector, seen = one.Seat.World.Client.FindClientObjectByObjectId(other.Id) is not null;
            if (seen && !here) one.Seat.World.Remove(other.Id);
            else if (here && !seen) one.Seat.World.AddObject(other.Id, 1, other.At);
        }

        private void Move(Ship ship, Vector3 at)
        {
            ship.At = at;
            foreach (var one in _ships)
                if (one.Seat.World.Client.FindClientObjectByObjectId(ship.Id) is { } seen) NextOwnWorld.Place(seen, at);
            ship.Placed = false;
        }

        // 0x1D, as in the recordings.
        private static void Say(Ship ship, string text)
        {
            var packet = new EnbPacketTestFrame().Short((short)(text.Length + 1)).Byte(5).Text(text).Make(0x1D);
            Assert.True(packet->Vt->ProcessPacket(packet, ship.Seat.World.Client));
            EnbPacket.Delete(packet);
            if (ship.Name.Length == 0 && EnbGadget.TextOf(ship.Seat.World.Group->FormationName.Value).Length != 0) ship.Name = Named(4 + Array.IndexOf(["Slot", "Block", "Pipe"], text.Split(' ')[0]));
        }

        public void Warp(uint who, bool warps)
        {
            State(_ships.First(s => s.Id == who), warps ? 2 : 0);
            Sync();
        }

        /// <summary>He goes into that sector by himself: his client empties what it knows of the group, and the server tells it again.</summary>
        public void Travel(uint who, int sector)
        {
            var ship = _ships.First(s => s.Id == who);
            ship.Seat.World.Client.LocalPlayer.Rebuild(who);
            ship.At = new Vector3(30000f, 0f, 0f);
            Enter(ship, sector);
            Sync();
        }

        public void PutAll()
        {
            foreach (var ship in _ships[1..]) Put(ship);
        }

        public void Move(uint who, float away) => Move(_ships.First(s => s.Id == who), new Vector3(away, 0f, 0f));

        // 0x41 in every client that sees him.
        private void Put(Ship ship)
        {
            (ship.Placed, ship.Due) = (true, 0);
            foreach (var one in _ships)
            {
                if (one.Sector != ship.Sector || one.Seat.World.Client.FindClientObjectByObjectId(ship.Id) is null) continue;
                var packet = new EnbPacketTestFrame().Int((int)ship.Id, (int)Me).Float(1, 2, 3).Make(0x41);
                Assert.True(packet->Vt->ProcessPacket(packet, one.Seat.World.Client));
                EnbPacket.Delete(packet);
            }
        }

        private void Warp()
        {
            Warps++;
            _warpEnds = Now + 3000;
            State(_ships[0], 2);
            foreach (var ship in _ships[1..])
            {
                if (ship.Formation == 0 || ship.Sector != _ships[0].Sector) Said.Add($"{ship.Id} stays behind");
                else if (ship.Due != 0)
                {
                    Said.Add($"{ship.Id} is refused");
                    ship.Due = 0;
                    Move(ship, ship.At + new Vector3(0f, 500f, 0f));
                }
                else if (!ship.Placed) Said.Add($"{ship.Id} flies alone");
                else State(ship, 2);
            }
        }

        public void EndWarp()
        {
            _warpEnds = 0;
            foreach (var ship in _ships) State(ship, 0);
        }

        private void Jump()
        {
            Jumps++;
            int to = _ships[0].Sector + 1;
            foreach (var (ship, i) in _ships.Select(static (s, i) => (s, i)))
            {
                if (ship.Id != Me && ship.Formation == 0) continue;
                ship.Seat.World.Client.IsLoading = true;
                (ship.To, ship.Loads) = (to, Now + LoadTime[i]);
            }
            _jumping = true;
        }

        private void Hear(Ship ship)
        {
            foreach (string sent in ship.Seat.World.TakeSent())
            {
                if (sent.StartsWith("17 ") && ship.Id == Me)
                {
                    uint target = BitConverter.ToUInt32(Convert.FromHexString(sent[11..19]));
                    Table.Answer(ship.Seat, target);
                }
                else if (sent.StartsWith("9B ") && ship.Id == Me && _warpEnds != 0) EndWarp();
                else if (sent.StartsWith("BC "))
                {
                    int what = BitConverter.ToInt32(Convert.FromHexString(sent[3..])[8..]);
                    Said.Add($"{ship.Id} asks {what}");
                    if (what is 4 or 5 or 6 && ship.Id == Me)
                    {
                        (ship.Formation, ship.Name) = (what, Named(what));
                        foreach (var other in _ships[1..]) if (other.Sector == ship.Sector && !other.Seat.World.Client.IsLoading) Say(other, Named(what) + " formation initiated.");
                        foreach (var other in _ships[1..])
                        {
                            if (other.Formation != 0) other.Formation = what;
                            if (other.Formation != 0 || Offers && IsNear(other)) other.Name = Named(what);
                        }
                    }
                    else if (what == 9 && ship.Id == Me) foreach (var one in _ships) (one.Formation, one.Name, one.Placed, one.Due) = (0, "", false, 0);
                    else if (what == 7 && _ships[0].Formation != 0 && IsNear(ship))
                    {
                        (ship.Formation, ship.Name) = (_ships[0].Formation, _ships[0].Name);
                        uint due = ship.Entered != 0 && Now - ship.Entered < 3500 ? ship.Entered + 3500 : 0;
                        Put(ship);
                        ship.Due = due;
                    }
                    foreach (var one in _ships) if (!one.Seat.World.Client.IsLoading) Tell(one);
                    Sync();
                }
            }
        }

        /// <summary>The server names the leader's formation to the others in the data of the group too, and not only in its line.</summary>
        public bool Offers = true;

        private bool IsNear(Ship ship) => ship.Sector == _ships[0].Sector && !ship.Seat.World.Client.IsLoading && !ship.Warps && !_ships[0].Warps && Vector3.Distance(ship.At, _ships[0].At) < 5000f;

        /// <summary>What each says of itself is with the others at once.</summary>
        public void Sync()
        {
            foreach (var seat in Table.Seats)
            {
                seat.Box.Bus!.Publish(seat.Box.Capture()!);
                Assert.True(seat.Box.Bus.AnnounceAsync().Wait(TimeSpan.FromSeconds(30)));
            }
            // An announcement has no answer: until it is read there.
            Assert.True(SpinWait.SpinUntil(() => Table.Seats.All(s => s.Box.Bus!.Peers.All(p => Table.Seats.First(o => o.Box.Instance == p.Instance).Box.Capture() is { } now &&
                (p.Context, p.InFormation, p.Leader, p.OnRoute, p.Warps) == (now.Context, now.InFormation, now.Leader, now.OnRoute, now.Warps))), TimeSpan.FromSeconds(30)), "the clients do not know each other's state");
        }

        public void Frame(uint time = 100)
        {
            bool changed = false;
            foreach (var (ship, i) in _ships.Select(static (s, i) => (s, i)))
            {
                if (ship.Loads != 0 && Now >= ship.Loads)
                {
                    ship.Loads = 0;
                    Enter(ship, ship.To);
                    changed = true;
                }
                if (ship.Due != 0 && Now >= ship.Due && ship.Id != Me) Put(ship);
                ship.Seat.Box.Play!.Routes.Step();
            }
            if (_jumping)
            {
                InTheJump?.Invoke();
                _jumping = false;
                changed = true;
            }
            if (_warpEnds != 0 && Now >= _warpEnds)
            {
                EndWarp();
                Leader.World.Client.VerbsNow = [EnbVerbs.Gate];
            }
            Table.Step(time);
            if (changed) Sync(); // behind the frame, as in the game: a new sector and the end of the route are told together
            TakeTheWormhole();
            bool on = Table.Seats[1].Box.Bus!.Peers.First(p => p.Avatar == Me) is var known && Leader.Box.Capture()! is var own && known.InFormation == own.InFormation;
            if (!on) Sync();
            foreach (var focus in Focus) focus.Step();
            foreach (var ship in _ships) Hear(ship);
        }

        public void Pass(uint time)
        {
            for (uint done = 0; done < time; done += 100) Frame();
        }

        /// <summary>Everybody expects the wormhole, which leads farther than the gate: it takes them all, and the formation ends as the server ends it.</summary>
        private void TakeTheWormhole()
        {
            if (_ships[0].Sector != Alpha || _ships[0].Loads != 0 || !_ships.All(static s => s.Seat.Box.Play!.Wormholes.Expects)) return;
            Said.Add("wormhole");
            Jump();
            foreach (var (ship, i) in _ships.Select(static (s, i) => (s, i)))
            {
                (ship.Formation, ship.Name, ship.Placed, ship.Due) = (0, "", false, 0);
                ship.Seat.World.Client.IsLoading = true;
                (ship.To, ship.Loads) = (Gamma, Now + LoadTime[i]);
            }
        }

        public void Start(string? caster = null, int to = Delta)
        {
            Pilot.IsAllowed = true;
            var play = Leader.Box.Play!;
            play.Routes.Choose((uint)to);
            if (caster != null) Pass(2200); // the others are known, and their wormholes looked at
            if (caster != null) play.Routes.Travel = new(false, [new("Gamma", 77, caster)]);
            play.Routes.Step();
            Assert.True(Pilot.Start());
            Sync();
        }

        /// <summary>The orders go over real pipes: little of the game's time, and as much of ours as they need. False: more than that much of the game's time has gone by.</summary>
        public bool Leaves(uint within)
        {
            uint from = Now;
            int before = Jumps;
            while (Jumps == before && Now - from <= within)
            {
                Frame(5);
                Thread.Sleep(2);
            }
            return Jumps != before;
        }

        /// <summary>The leader's client is not to be reached any more.</summary>
        public void Hang()
        {
            Assert.True(Leader.Box.Bus!.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30)));
            Leader.Box.Bus = null;
        }

        /// <summary>The player clicks on the small picture of that client.</summary>
        public void Look(int seat) => Focus[seat].Takes(NextFocusEvent.ButtonDown, 0);

        public string Lost => string.Join(", ", Said.Where(static s => s.Contains("refused") || s.Contains("alone") || s.Contains("behind")));
        public List<string> Lines(int seat) => Table.Seats[seat].World.Client.Lines;
    }

    /// <summary>Who started the route goes on leading. Three gates, whoever has loaded first and whichever client is in front; and it is made again when the formation did not survive the jump.</summary>
    [Theory]
    [InlineData("nobody", 0), InlineData("nobody", 1), InlineData("before", 0), InlineData("before", 1), InlineData("during", 0), InlineData("during", 1), InlineData("after", 0), InlineData("after", 1)]
    public void ARouteOverThreeGatesTogether(string looks, int first)
    {
        using var sky = new Sky();
        sky.LoadTime = first == 0 ? [1000, 4000, 2000] : [4000, 1000, 2000];
        sky.Focus[0].Set(true);
        int at = 0;
        void Look() => sky.Look(++at % 3);
        if (looks == "during") sky.InTheJump = Look;
        sky.Start();
        int jumps = 0;
        for (int i = 0; i < 1500 && sky.Pilot.IsOn; i++)
        {
            if (looks == "before" && sky.Pilot.IsInWarpNow() && at == jumps) Look();
            sky.Frame();
            if (sky.Jumps != jumps)
            {
                jumps = sky.Jumps;
                if (looks == "after") Look();
            }
        }
        Assert.Equal((3, "", "Destination reached"), (sky.Jumps, sky.Lost, sky.Pilot.StopReason));
        Assert.Equal(3, sky.Warps);
    }

    /// <summary>While the group flies by the autopilot, "Warp" and "Stop" stop all, whichever client they are pressed in. That client sends nothing itself: the leader ends his warp once, as if it had been pressed there. Without a route it is as in Retail:
    /// only the one ship stops.</summary>
    [Theory]
    [InlineData("leader"), InlineData("alt warp"), InlineData("alt stop"), InlineData("no route"), InlineData("gone")]
    public void WhoStopsTheWarpEndsTheRoute(string who)
    {
        using var sky = new Sky();
        IEnbOwnPilot leader = sky.Pilot, ann = sky.Table.Seats[1].Box.Play!.Autopilot;
        int Ends(int seat) => sky.Table.Seats[seat].World.TakeSent().Count(static s => s.StartsWith("9B "));
        if (who == "no route")
        {
            sky.Warp(Me, true);
            sky.Warp(Ann, true);
            Assert.False(ann.WarpPressed());                    // the button does what it does
            Assert.False(ann.StopPressed());
            for (int i = 0; i < 30; i++) sky.Table.Step(100);
            Assert.Equal((0, 0), (Ends(0), Ends(1)));
            return;
        }
        sky.Start();
        for (int i = 0; i < 100 && sky.Warps == 0; i++) sky.Frame();
        Assert.Equal((1, true), (sky.Warps, sky.Pilot.IsOn));
        sky.Frame();
        Assert.Equal(0, Ends(1));
        if (who == "leader")
        {
            Assert.False(leader.WarpPressed());
            Assert.Equal((false, "Manual warp stop"), (sky.Pilot.IsOn, sky.Pilot.StopReason));
            Assert.Single(sky.Lines(0), static l => l.EndsWith("Autopilot stopped: the warp was stopped."));
            return;
        }
        if (who == "gone")
        {
            sky.Hang();
            Assert.True(ann.WarpPressed());
            sky.Table.Until(() => sky.Table.Seats[1].World.Sent.Any(static s => s.StartsWith("9B ")));
            for (int i = 0; i < 30; i++) sky.Table.Step(100);
            Assert.Equal(1, Ends(1));                           // then he stops himself
            return;
        }
        Assert.True(who == "alt warp" ? ann.WarpPressed() : ann.StopPressed());
        Assert.True(ann.WarpPressed());                         // once more changes nothing
        sky.Table.Until(() => sky.Lines(1).Any(static l => l.EndsWith("Autopilot stopped.")));
        Assert.Equal((false, who == "alt warp" ? "Manual warp stop" : "Manual engine stop"), (sky.Pilot.IsOn, sky.Pilot.StopReason));
        Assert.Single(sky.Lines(0), static l => l.Contains("Autopilot stopped: "));
        for (int i = 0; i < 40; i++) sky.Table.Step(100);
        Assert.Equal((1, 0), (Ends(0), Ends(1)));
        Assert.DoesNotContain(sky.Lines(2), static l => l.Contains("Autopilot"));
    }

    /// <summary>As long as the route is on, and nobody warps: the press ends it for all, is used up by that, and begins no warp. Who does not fly in the formation keeps his button: he may need it to come near.</summary>
    [Theory]
    [InlineData("leader"), InlineData("alt"), InlineData("not in it")]
    public void WarpPressedWhileNobodyWarps(string who)
    {
        using var sky = new Sky();
        sky.LoadTime[2] = 60000;                                // Bo is still on the way behind the first gate: all wait
        sky.Start();
        for (int i = 0; i < 300 && (sky.Jumps == 0 || sky.Leader.World.Client.IsLoading); i++) sky.Frame();
        sky.Pass(5000);
        Assert.Equal((1, 1, true, false), (sky.Jumps, sky.Warps, sky.Pilot.IsOn, sky.Pilot.IsInWarp));
        IEnbOwnPilot leader = sky.Pilot, ann = sky.Table.Seats[1].Box.Play!.Autopilot;
        foreach (var seat in sky.Table.Seats) seat.World.TakeSent();
        if (who == "not in it")
        {
            NextOwnWorld.Set(&sky.Table.Seats[1].World.Group->Formation, default(EnbGroupFormation));
            Assert.False(ann.WarpPressed());
            for (int i = 0; i < 30; i++) sky.Table.Step(100);
            Assert.True(sky.Pilot.IsOn);
            return;
        }
        Assert.True(who == "leader" ? leader.WarpPressed() : ann.WarpPressed());
        sky.Table.Until(() => !sky.Pilot.IsOn);
        Assert.Equal("Manual warp stop", sky.Pilot.StopReason);
        Assert.Single(sky.Lines(0), static l => l.EndsWith("Autopilot stopped: \"Warp\" was pressed."));
        for (int i = 0; i < 40; i++) sky.Table.Step(100);
        Assert.All(sky.Table.Seats, static s => Assert.DoesNotContain(s.World.TakeSent(), static p => p.StartsWith("9B ")));
        Assert.False(leader.WarpPressed());                     // now it is the player's again
    }

    /// <summary>The leader makes a formation of the same name again, or the server does not name it here; the other one joins when his client says so. On a planet as in space.</summary>
    [Theory]
    [InlineData(0, true), InlineData(1, true), InlineData(5, true), InlineData(0, false), InlineData(1, false)]
    public void TheOthersJoinWhatTheLeaderMakes(int mode, bool offers)
    {
        using var sky = new Sky(0) { Offers = offers };
        foreach (var seat in sky.Table.Seats) seat.World.Client.PutMode(mode);
        void Make(int what)
        {
            sky.Leader.Box.Play!.Formation.Ask(what);
            sky.Pass(3000);
        }
        Make(5);
        Assert.True(sky.Table.Seats.All(static s => s.Box.Capture()!.InFormation), string.Join(", ", sky.Said));
        Make(4);
        Make(9);
        Assert.True(sky.Table.Seats.All(static s => !s.Box.Capture()!.InFormation));
        sky.Said.Clear();
        Make(5);
        Assert.True(sky.Table.Seats.All(static s => s.Box.Capture()!.InFormation), string.Join(", ", sky.Said));
        Assert.Equal(2, sky.Said.Count(static s => s.EndsWith("asks 7")));
        // Nobody asks who flies in it.
        sky.Said.Clear();
        sky.Pass(20000);
        Assert.Empty(sky.Said);
    }

    /// <summary>The leader made a formation. The server says "Block formation initiated.", but its name does not come into the data of the group, from which the button goes.</summary>
    [Fact]
    public void TheLineOfTheServerIsTheOffer()
    {
        using var world = new NextOwnWorld();
        var group = world.Group;
        group->Object.Property.State = 1;
        NextOwnWorld.Set(&((EnbGroupMemberAuxData*)group->Members.Begin[0])->Name, "Ann");
        void Say(string text)
        {
            var packet = new EnbPacketTestFrame().Short((short)(text.Length + 1)).Byte(5).Text(text).Make(0x1D);
            Assert.True(packet->Vt->ProcessPacket(packet, world.Client));
            EnbPacket.Delete(packet);
        }
        string Name() => System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(group->FormationName.Value));
        foreach (string text in (string[])["Something formation initiated.", "Block formation", "Ann: Block formation initiated."]) Say(text);
        Assert.Equal(("", 0), (Name(), world.Client.FormationOffers));
        Say("Slot Back formation initiated.");
        Assert.Equal(("Slot Back", 1, true), (Name(), world.Client.FormationOffers, world.Client.IsFormationNamedByTheLine));
        var frame = new EnbPacketTestFrame().Int(0).Short(13);
        foreach (byte b in Convert.FromHexString("0102002002080500426C6F636B")) frame.Byte(b);  // 0x1B, as in the recordings
        var named = frame.Make(0x1B);
        Assert.True(named->Vt->ProcessPacket(named, world.Client));
        EnbPacket.Delete(named);
        Assert.False(world.Client.IsFormationNamedByTheLine);
        Say("Block formation initiated.");                                              // what the server names itself counts
        Assert.Equal(("Block", 2), (Name(), world.Client.FormationOffers));
        NextOwnWorld.Set(&group->FormationName, "");
        NextOwnWorld.Set(&group->IsGroupLeader, (byte)1);
        Say("Block formation initiated.");
        Assert.Equal(("", 2), (Name(), world.Client.FormationOffers));
    }

    /// <summary>Five orders in which nothing came of an offer, with the bytes of the recordings: the reader takes each of the server's messages about the group, also the same name again and behind a change of the sector, and what "Form up" goes by
    /// (00597E40: a name, and no formation of one's own) is right behind each.</summary>
    [Theory]
    [InlineData("join make"), InlineData("join make make"), InlineData("join make fly leave make"), InlineData("join make fly leave end make"), InlineData("join make fly leave sector join make"), InlineData("make join"), InlineData("join make fly end sector join make")]
    public void TheDataOfTheGroupAreRead(string order)
    {
        using var world = new NextOwnWorld();
        world.Client.LeaveSector();
        const string name = "0500426C6F636B";
        void Tell(string data)
        {
            byte[] body = Convert.FromHexString("0102002002" + data);
            var frame = new EnbPacketTestFrame().Int(0).Short((short)body.Length);
            foreach (byte b in body) frame.Byte(b);
            var packet = frame.Make(0x1B);
            Assert.True(packet->Vt->ProcessPacket(packet, world.Client));
            EnbPacket.Delete(packet);
        }
        foreach (string step in order.Split(' '))
        {
            var before = world.Group;
            switch (step)
            {
                case "join": Tell("30" + "00000000" + "FFFFFFFF"); break;       // no formation of his own
                case "make": Tell("08" + name); break;                          // as in the recordings, 19 bytes with its head
                case "fly": Tell("38" + name + "05000000" + "02000000"); break; // 27 bytes
                case "leave": Tell("30" + "00000000" + "FFFFFFFF"); break;
                case "end": Tell("38" + "0000" + "00000000" + "FFFFFFFF"); break;
                case "sector": world.Client.LeaveSector(); break;
            }
            var group = world.Group;
            string now = System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(group->FormationName.Value));
            var (named, flies) = step switch { "make" => ("Block", 0), "fly" => ("Block", 5), "end" or "sector" => ("", 0), "leave" => ("Block", 0), _ => (now, 0) };
            Assert.Equal((step, named, flies, step != "sector"), (step, now, (int)group->Formation.Value, group->Object.Property.State != 0));
            Assert.True(before == group);
        }
        Assert.Equal("Block", System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(world.Group->FormationName.Value)));
    }

    /// <summary>Two orders in which the other one did not join, and "Form up" was grey. Both log in in different sectors, Ann comes through a wormhole into the leader's sector, flies to him, and only then he makes the formation; and the same on a planet.
    /// The server says that it is initiated, and does not name it in the data of the group.</summary>
    [Theory]
    [InlineData(0, true), InlineData(0, false), InlineData(1, true), InlineData(1, false)]
    public void AnnComesFromAnotherSectorAndThenHeMakesTheFormation(int mode, bool auto)
    {
        using var sky = new Sky(0) { Offers = false };
        var ann = sky.Table.Seats[1];
        ann.Box.Play!.Take(new(AutoFormUp: auto));
        foreach (var seat in sky.Table.Seats) seat.World.Client.PutMode(mode);
        sky.Travel(Ann, Beta);
        sky.Pass(20000);
        sky.Travel(Ann, Alpha);
        sky.Pass(2000);
        sky.Warp(Ann, true);
        sky.Pass(8000);
        sky.Move(Ann, 1000f);
        sky.Warp(Ann, false);
        sky.Pass(12000);
        Assert.Empty(sky.Said);
        sky.Leader.Box.Play!.Formation.Ask(5);
        sky.Pass(1000);
        Assert.Equal("Block", System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(ann.World.Group->FormationName.Value)));   // what "Form up" goes by
        Assert.Equal(auto, ann.Box.Capture()!.InFormation);
        Assert.Equal(auto ? 1 : 0, sky.Said.Count(static s => s == "21 asks 7"));
        sky.Pass(20000);
        Assert.Equal(auto ? 1 : 0, sky.Said.Count(static s => s == "21 asks 7"));
    }

    /// <summary>Both log in, the group is made by itself, and nobody presses anything. With a kind chosen in "Formation after launch" the leader makes it, once, and the others join.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(5)]
    public void AfterTheLoginTheLeaderMakesTheFormation(int mode)
    {
        using var sky = new Sky(0, true);
        foreach (var seat in sky.Table.Seats) seat.World.Client.PutMode(mode);
        sky.Pass(8000);
        Assert.Equal("9 asks 5", sky.Said[0]);
        Assert.True(sky.Table.Seats.All(static s => s.Box.Capture()!.InFormation), string.Join(", ", sky.Said));
        // The player ends it: it is not made again.
        sky.Leader.Box.Play!.Formation.Ask(9);
        sky.Pass(30000);
        Assert.Single(sky.Said, static s => s == "9 asks 5");
        Assert.True(sky.Table.Seats.All(static s => !s.Box.Capture()!.InFormation));
    }

    /// <summary>Who still loads is waited for, and who warps; who is in another sector is not, and when nobody is here none is made, then or later.</summary>
    [Theory]
    [InlineData("loads"), InlineData("warps"), InlineData("leader warps"), InlineData("one elsewhere"), InlineData("all elsewhere"), InlineData("no kind")]
    public void WhomTheLeaderWaitsForAfterTheLogin(string what)
    {
        using var sky = new Sky(0, true);
        var ann = sky.Table.Seats[1];
        bool waits = what is "loads" or "warps" or "leader warps";
        if (what == "loads") ann.World.Client.IsLoading = true;
        if (what == "warps") sky.Warp(Ann, true);
        if (what == "leader warps") sky.Warp(Me, true);
        if (what.EndsWith("elsewhere")) sky.Travel(Ann, Beta);
        if (what == "all elsewhere") sky.Travel(Bo, Gamma);
        if (what == "no kind") sky.Leader.Box.Options = sky.Leader.Box.Options with { AutoFormation = 0 };
        sky.Sync();
        sky.Pass(10000);
        Assert.Equal(what == "one elsewhere" ? 1 : 0, sky.Said.Count(static s => s == "9 asks 5"));
        ann.World.Client.IsLoading = false;
        if (what == "warps") sky.Warp(Ann, false);
        if (what == "leader warps") sky.Warp(Me, false);
        if (what == "all elsewhere") sky.Travel(Ann, Alpha);
        if (what == "no kind") sky.Leader.Box.Options = sky.Leader.Box.Options with { AutoFormation = 3 };
        sky.Sync();
        sky.Pass(10000);
        Assert.Equal(waits || what == "one elsewhere" ? 1 : 0, sky.Said.Count(static s => s == "9 asks 5"));
        if (waits) Assert.True(ann.Box.Capture()!.InFormation, string.Join(", ", sky.Said));
    }

    /// <summary>A ship that warps cannot join. He asks once when the warp has ended, his own or the leader's, and not all the time.</summary>
    [Theory]
    [InlineData(Ann), InlineData(Me)]
    public void WhoWarpsAsksWhenItHasEnded(uint who)
    {
        using var sky = new Sky(0);
        sky.Warp(who, true);
        sky.Leader.Box.Play!.Formation.Ask(5);
        sky.Pass(10000);
        Assert.DoesNotContain("21 asks 7", sky.Said);
        sky.Warp(who, false);
        sky.Pass(1000);
        Assert.Single(sky.Said, static s => s == "21 asks 7");
        Assert.True(sky.Table.Seats[1].Box.Capture()!.InFormation);
    }

    /// <summary>The server did not take him: one question for one offer, until a warp has changed something.</summary>
    [Fact]
    public void WhoIsRefusedDoesNotGoOnAsking()
    {
        using var sky = new Sky(0);
        sky.Move(Ann, 20000f);
        sky.Leader.Box.Play!.Formation.Ask(5);
        sky.Pass(30000);
        Assert.Single(sky.Said, static s => s == "21 asks 7");
        sky.Warp(Ann, true);
        sky.Pass(5000);
        sky.Move(Ann, 1000f);
        sky.Warp(Ann, false);
        sky.Pass(10000);
        Assert.Equal(2, sky.Said.Count(static s => s == "21 asks 7"));
        Assert.True(sky.Table.Seats[1].Box.Capture()!.InFormation);
    }

    /// <summary>Both just logged in, near each other in one sector and in a group, no formation, and the first step is the other one's wormhole. The autopilot stopped without a word. A wormhole needs no formation, in space or on a planet, and nobody
    /// waits for one; behind it the next step is flown, so there the leader makes it.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(5)]
    public void AnothersWormholeNeedsNoFormation(int mode)
    {
        using var sky = new Sky(0);
        foreach (var seat in sky.Table.Seats) seat.World.Client.PutMode(mode);
        sky.InTheJump = () => { foreach (var seat in sky.Table.Seats) seat.World.Client.PutMode(0); };
        sky.Move(Ann, 1000f);
        sky.Move(Bo, 800f);
        sky.Start("Ann");
        Assert.True(sky.Leaves(2500), string.Join(", ", sky.Said) + sky.Pilot.StopReason);
        Assert.Equal((1, true, "wormhole"), (sky.Jumps, sky.Pilot.IsOn, sky.Said[0]));
        for (int i = 0; i < 1500 && sky.Pilot.IsOn; i++) sky.Frame();
        Assert.Equal((2, "", "Destination reached"), (sky.Jumps, sky.Lost, sky.Pilot.StopReason));
        Assert.Contains("9 asks 5", sky.Said);          // behind it, the kind from his option
        Assert.DoesNotContain(sky.Lines(0), static l => l.Contains("Autopilot") && !l.EndsWith(" is still on the way."));
    }

    /// <summary>One is too far away for the wormhole: he waits for him, says so at once and once, and goes on as soon as he is near. There is no limit.</summary>
    [Theory]
    [InlineData(0), InlineData(1)]
    public void WhoIsTooFarForTheWormholeIsWaitedFor(int mode)
    {
        using var sky = new Sky(0);
        foreach (var seat in sky.Table.Seats) seat.World.Client.PutMode(mode);
        sky.Move(Ann, 20000f);
        sky.Move(Bo, 800f);
        sky.Start("Ann");
        sky.Pass(300);
        Assert.Single(sky.Lines(0), static l => l.EndsWith("Autopilot waits: Ann is too far away."));
        sky.Pass(180000);
        Assert.Equal((0, true), (sky.Jumps, sky.Pilot.IsOn));
        Assert.Single(sky.Lines(0), static l => l.Contains("Autopilot"));
        sky.Move(Ann, 1000f);
        Assert.True(sky.Leaves(2500));
    }

    /// <summary>A gate in space, the group together and no formation: the leader makes one, and flies when all are placed. Who has not taken his place after ten seconds is named, and the route ends.</summary>
    [Theory]
    [InlineData(1000f), InlineData(20000f)]
    public void ARouteThatBeginsWithAGateBeginsWithTheFormation(float away)
    {
        using var sky = new Sky(0);
        sky.Move(Ann, away);
        sky.Start();
        uint began = sky.Now;
        for (int i = 0; i < 1500 && sky.Pilot.IsOn; i++) sky.Frame();
        Assert.Equal("9 asks 5", sky.Said[0]);
        if (away < 5000f)
        {
            Assert.Equal((3, "", "Destination reached"), (sky.Jumps, sky.Lost, sky.Pilot.StopReason));
            Assert.DoesNotContain(sky.Lines(0), static l => l.Contains("Autopilot") && !l.EndsWith(" is still on the way."));
            return;
        }
        Assert.Equal((0, 0), (sky.Jumps, sky.Warps));
        Assert.InRange(sky.Now - began, 10000u, 11000u);
        Assert.EndsWith("Autopilot stopped: Ann did not take a place in the formation.", Assert.Single(sky.Lines(0), static l => l.Contains("Autopilot")));
    }

    /// <summary>A wormhole of somebody who is in another sector is no way from here, and he does not hinder the others.</summary>
    [Fact]
    public void WhoIsElsewhereOpensNothingHere()
    {
        using var sky = new Sky(0);
        IEnbNextCrew crew = sky.Leader.Box;
        Assert.True(crew[0].IsHere && crew[1].IsHere);
        sky.Move(Bo, 800f);
        sky.Table.Seats[1].World.SetSector(Gamma);
        sky.Sync();
        sky.Pass(1100);
        Assert.Equal([("Ann", false), ("Bo", true)], Enumerable.Range(0, crew.Count).Select(i => (crew[i].Name, crew[i].IsHere)));
        // Nor while the leader himself is between two sectors.
        sky.Leader.World.Client.IsLoading = true;
        Assert.False(crew[0].IsHere);
        sky.Leader.World.Client.IsLoading = false;
        sky.Start("Ann");
        sky.Pass(12000);
        Assert.Equal("Command refused", sky.Pilot.StopReason);
        Assert.Single(sky.Lines(0), static l => l.EndsWith("Autopilot stopped: Ann is not in this sector."));
    }

    /// <summary>What the server says while he waits behind a gate does not end the route.</summary>
    [Fact]
    public void ALineOfTheServerDoesNotEndTheWait()
    {
        using var sky = new Sky();
        sky.LoadTime[1] = 20000;
        sky.Start();
        for (int i = 0; i < 300 && (sky.Jumps == 0 || sky.Leader.World.Client.IsLoading); i++) sky.Frame();
        sky.Pass(500);
        ((IEnbOwnPilot)sky.Pilot).ServerSaid(21, "Something else"u8);
        sky.Pass(500);
        Assert.Equal((1, true), (sky.Jumps, sky.Pilot.IsOn));
        for (int i = 0; i < 1500 && sky.Pilot.IsOn; i++) sky.Frame();
        Assert.Equal((3, "Destination reached"), (sky.Jumps, sky.Pilot.StopReason));
    }

    /// <summary>The route ended behind the wormhole, he pressed "Warp" there, and the press only stopped the autopilot. The route is over at the first moment there, also while the others still load; the button is the player's in each client. The formation
    /// that went with the jump is made once more beside it, unless he warps.</summary>
    [Theory]
    [InlineData(true, "leader"), InlineData(true, "alt"), InlineData(true, "nobody"), InlineData(false, "leader"), InlineData(false, "alt"), InlineData(false, "nobody")]
    public void InTheDestinationTheRouteIsOver(bool wormhole, string who)
    {
        using var sky = new Sky(wormhole ? 0 : 5);
        sky.Move(Ann, 1000f);
        sky.Move(Bo, 800f);
        if (!wormhole) sky.PutAll();
        sky.LoadTime = who == "alt" ? [1000, 1000, 6000] : [1000, 6000, 1000];
        sky.Start(wormhole ? "Ann" : null, wormhole ? Gamma : Beta);
        if (wormhole) Assert.True(sky.Leaves(2500));
        for (int i = 0; i < 3000 && sky.Jumps == 0; i++) sky.Frame(20);
        for (int i = 0; i < 300 && sky.Leader.World.Client.IsLoading; i++) sky.Frame(20);
        sky.Frame(20);
        IEnbOwnPilot leader = sky.Pilot, ann = sky.Table.Seats[1].Box.Play!.Autopilot;
        Assert.Equal((1, false, "Destination reached"), (sky.Jumps, sky.Pilot.IsOn, sky.Pilot.StopReason));
        Assert.Equal(who != "alt", sky.Table.Seats[1].World.Client.IsLoading);
        if (who != "nobody") Assert.False(who == "leader" ? leader.WarpPressed() : ann.WarpPressed());  // the cockpit warps
        if (who == "leader") sky.Warp(Me, true);
        sky.Said.Clear();
        sky.Pass(15000);
        Assert.Equal(wormhole && who != "leader" ? 1 : 0, sky.Said.Count(static s => s == "9 asks 5"));
        if (who != "leader") Assert.True(sky.Table.Seats.All(static s => s.Box.Capture()!.InFormation), string.Join(", ", sky.Said));
        Assert.All(sky.Table.Seats, static s => Assert.DoesNotContain(s.World.Client.Lines, static l => l.Contains("Autopilot")));
    }

    /// <summary>The leader ended the route by his button a moment ago, and the other client does not know it yet: the press there is not lost.</summary>
    [Fact]
    public void APressBehindTheEndOfTheRouteIsNotLost()
    {
        using var sky = new Sky();
        sky.LoadTime[2] = 60000;
        sky.Start();
        for (int i = 0; i < 300 && (sky.Jumps == 0 || sky.Leader.World.Client.IsLoading); i++) sky.Frame();
        sky.Pass(5000);
        var ann = sky.Table.Seats[1];
        ann.World.TakeSent();
        sky.Pilot.Stop();
        Assert.True(((IEnbOwnPilot)ann.Box.Play!.Autopilot).WarpPressed());
        sky.Table.Until(() => ann.World.Sent.Any(static s => s.StartsWith("9B ")));
        Assert.DoesNotContain(ann.World.Client.Lines, static l => l.Contains("Autopilot"));
    }

    /// <summary>One takes long to load: the leader says so at once, waits as long as it takes, makes no other formation in that time, and then all fly on.</summary>
    [Fact]
    public void WhoIsStillOnTheWayIsWaitedFor()
    {
        using var sky = new Sky();
        sky.LoadTime[1] = 150000;
        sky.Start();
        for (int i = 0; i < 1000 && sky.Jumps == 0; i++) sky.Frame();
        sky.Pass(3000);
        Assert.Single(sky.Lines(0), static l => l.EndsWith("Autopilot waits: Ann is still on the way."));
        sky.Pass(140000);
        Assert.Equal((1, 1, true), (sky.Jumps, sky.Warps, sky.Pilot.IsOn));
        sky.LoadTime[1] = 1000;
        for (int i = 0; i < 1500 && sky.Pilot.IsOn; i++) sky.Frame();
        Assert.Equal((3, "", "Destination reached"), (sky.Jumps, sky.Lost, sky.Pilot.StopReason));
        Assert.DoesNotContain(sky.Said, static s => s.StartsWith("9 asks"));    // it came along through the gates
    }
}

file static class Pilots
{
    // The old one has no word for it.
    public static bool IsInWarpNow(this EnbNextAutopilot pilot) => pilot.GetType().GetField("_phase", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(pilot)!.ToString() == "Warp";
}
