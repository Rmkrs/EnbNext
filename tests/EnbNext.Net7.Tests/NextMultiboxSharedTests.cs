using System.Text;
using EnbNext.App;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>Shared harvesting and shared reactors, three ported clients over the real pipe.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed class NextMultiboxSharedTests
{
    private const uint Ann = 21, Rock = 80, Base = 81, Other = 83, Prospect = 0x90000, OutOfRange = 0x90003;

    // ---- the world

    private static unsafe EnbItemDefinition Kind(Seat seat, uint id, string name, string description)
    {
        EnbHeapString a = default, b = default, none = default;
        fixed (byte* text = Encoding.Latin1.GetBytes(name + "\0")) a.Construct(text);
        fixed (byte* text = Encoding.Latin1.GetBytes(description + "\0")) b.Construct(text);
        none.Construct();
        var kind = new EnbItemDefinition(id, 1, 2, null, 3, -1, 4, 5, 6, 7, 8, 9, in a, in b, in none);
        a.Destruct();
        b.Destruct();
        none.Destruct();
        seat.World.Client.Items.Insert(kind, id);
        return kind;
    }

    private static unsafe EnbHarvestableAuxData* Tree(Seat seat, uint rock = Rock) => (EnbHarvestableAuxData*)seat.World.Client.FindClientObjectByObjectId(rock)!.AuxDataTree;

    private static unsafe void Put(Seat seat, int slot, int id, int count)
    {
        var list = &Tree(seat)->HarvestableResources;
        list->Property.State = 1;
        var item = (EnbItemAuxData*)list->Begin[slot];
        item->Object.Property.State = 1;
        NextOwnWorld.Set(&item->ItemTemplateID, id);
        NextOwnWorld.Set(&item->StackCount, count);
    }

    private static unsafe void Level(Seat seat, int level) => NextOwnWorld.Set(&Tree(seat)->TechLevel, level);

    private static unsafe void Reactor(Seat seat, float part)
    {
        var energy = &((EnbShipAuxData*)seat.World.Client.GetShipObject()!.AuxDataTree)->EnergyPercent;
        energy->Object.Property.State = 1;
        (energy->LastValue, energy->LastTime, energy->Ended) = (part, 0, true);
    }

    private static void Look(Seat seat, uint target) => Table.Answer(seat, target);

    /// <summary>All share; Ann can prospect and looks at the rock, and the leader does.</summary>
    private static Table Miners()
    {
        var t = new Table();
        foreach (var seat in t.Seats)
        {
            seat.Box.Options = new(true, SharedHarvest: true, SharedReactor: true);
            seat.World.Client.OwnEars = seat.Box;
        }
        var ann = t.Seats[1];
        ann.World.SetPilot((0, 0));
        ann.World.SetSkill(NextMultibox.ProspectSkill, 3);
        ann.World.Client.VerbsNow = [EnbVerbs.Scan, Prospect];
        Look(ann, Rock);
        Look(t.Leader, Rock);
        return t;
    }

    private static MultiboxHarvest? AnnsAt(Table t, uint target = Rock)
    {
        var all = t.Leader.Box.HarvestsAt(target);
        return all.Count == 0 ? null : all.Single(static p => p.Name == "Ann").Harvest;
    }

    private static MultiboxHarvest Wait(Table t, Func<MultiboxHarvest, bool> there)
    {
        t.Until(() => AnnsAt(t) is { } harvest && there(harvest));
        return AnnsAt(t)!;
    }

    private static string Action(uint pilot, uint action, uint target) => "2C " + Convert.ToHexString([.. BitConverter.GetBytes(pilot), .. BitConverter.GetBytes(action), .. BitConverter.GetBytes(target), 0, 0, 0, 0]);

    private static string Hex(uint pilot, uint target) => "17 " + Convert.ToHexString([.. BitConverter.GetBytes(pilot), .. BitConverter.GetBytes(target)]);

    // ---- harvesting

    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void TheSkillIsTheOneOfThatName() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var world = new NextOwnWorld(rig.Files);
        fixed (byte* name = "Prospect\0"u8) Assert.Equal(NextMultibox.ProspectSkill, EnbSkillNames.Find(name));
    });

    [Fact]
    public void TheLeaderSeesWhatAnotherKnowsOfTheAsteroid()
    {
        using var t = Miners();
        var ann = t.Seats[1];
        var harvest = Wait(t, static h => h.Verb == Prospect);
        Assert.Equal((Rock, Prospect, null, 0), (harvest.Target, harvest.Verb, harvest.Open, harvest.TechLevel));
        Assert.Equal(["Contents not yet scanned."], harvest.Contents);
        Assert.Null(t.Leader.Box.HarvestWindow);

        // Scanned, and nothing in it.
        Put(ann, 0, -1, 0);
        Assert.Equal(["Empty"], Wait(t, static h => h.Contents[0] != "Contents not yet scanned.").Contents);

        // As the scanner lists it. A slot without a thing, or with none of it, is no line.
        Kind(ann, 500, "Iron Ore", "Rusty.");
        Put(ann, 0, 500, 5);
        Put(ann, 2, 501, 2);
        Put(ann, 3, 500, 0);
        Put(ann, 4, -1, 6);
        Level(ann, 4);
        harvest = Wait(t, static h => h.TechLevel == 4);
        Assert.Equal(["Iron Ore (5)", "Null Item (2)"], harvest.Contents);
        Assert.Empty(harvest.Items);
        Level(ann, 5);
        Wait(t, static h => h.TechLevel == 5);

        // Its kind comes later than the thing; and what stands in the way of the button.
        Kind(ann, 501, "Ice", "");
        ann.World.Client.VerbsNow = [EnbVerbs.Scan, OutOfRange];
        harvest = Wait(t, static h => h.Verb == OutOfRange && h.Contents[1] != "Null Item (2)");
        Assert.Equal(["Iron Ore (5)", "Ice (2)"], harvest.Contents);

        // The window.
        ann.World.Client.MinedNow = ann.World.Client.FindClientObjectByObjectId(Rock);
        harvest = Wait(t, static h => h.Open == Rock);
        Assert.Equal([new(0, 500, "Iron Ore", 1, 2, 4, 5, -1, 5, "Rusty."), new(2, 501, "Ice", 1, 2, 4, 5, -1, 2, "")], harvest.Items);
        Assert.Equal("Ann", t.Leader.Box.HarvestWindow!.Name);
        Put(ann, 0, 500, 0);
        harvest = Wait(t, static h => h.Items.Length == 1);
        Assert.Equal(["Ice (2)"], harvest.Contents);
        Put(ann, 2, -1, 0);
        Assert.Equal(["Empty"], Wait(t, static h => h.Items.Length == 0).Contents);

        // She looks at something else while the window is still open: only the window is told of.
        Look(ann, Base);
        t.Until(() => t.Leader.Box.HarvestWindow is { Harvest: { Contents.Length: 0, Verb: 0 } });
        Assert.Equal((Rock, Rock, 0), (t.Leader.Box.HarvestWindow!.Harvest!.Target, t.Leader.Box.HarvestWindow.Harvest.Open, t.Leader.Box.HarvestWindow.Harvest.TechLevel));
        Assert.Empty(t.Leader.Box.HarvestsAt(Rock));
        Look(t.Leader, Base);
        Assert.Null(t.Leader.Box.HarvestWindow);
        ann.World.Client.MinedNow = null;
        t.Until(() => t.Leader.Box.Own.All(static p => p.Harvest == null));
    }

    /// <summary>The same for the window of the loot.</summary>
    [Fact]
    public void TheWindowOfTheLootHasWhatAnotherMines()
    {
        using var t = Miners();
        var ann = t.Seats[1];
        IEnbOwnFarHarvests far = t.Leader.Box;
        Wait(t, static h => h.Verb == Prospect);
        Assert.Null(far.Open);
        // And for the frame of the target: the same as long as nothing is new, and her button.
        var pilots = far.At(Rock);
        Assert.Equal(("Ann", Prospect, ann.Box.Instance), (pilots.Single().Name, pilots[0].Verb, pilots[0].Client));
        Assert.Equal(["Contents not yet scanned."], pilots[0].Contents);
        for (int i = 0; i < 20; i++) t.Step(1);
        Assert.Same(pilots, far.At(Rock));
        EnbAllocations.None(300, () =>
        {
            if (!ReferenceEquals(pilots, far.At(Rock))) throw new InvalidOperationException();
        });
        Level(ann, 4);
        t.Until(() => far.At(Rock) is [{ Level: 4 }]);
        ann.World.TakeSent();
        far.Prospect(far.At(Rock)[0], Rock);
        t.Until(() => ann.World.Sent.Count > 0);
        Assert.Equal([Action(Ann, 0x11, Rock)], ann.World.TakeSent());
        Kind(ann, 500, "Iron Ore", "Rusty.");
        Put(ann, 0, -1, 0);
        Put(ann, 2, 500, 5);
        ann.World.Client.MinedNow = ann.World.Client.FindClientObjectByObjectId(Rock);
        t.Until(() => far.Open is { Items.Length: 1 });
        var open = far.Open!;
        Assert.Equal(("Ann", Rock, new EnbOwnFarItem(2, 500, "Iron Ore", 1, 2, 4, 5, -1, 5)), (open.Pilot, open.Target, open.Items[0]));
        // The same one as long as nothing is new, and a frame that asks makes nothing.
        for (int i = 0; i < 20; i++) t.Step(1);
        Assert.Same(open, far.Open);
        EnbAllocations.None(300, () =>
        {
            if (!ReferenceEquals(open, far.Open)) throw new InvalidOperationException();
        });
        // Taken there by her own client.
        ann.World.TakeSent();
        far.Take(open, 2);
        t.Until(() => ann.World.Sent.Count > 0);
        Assert.StartsWith("27 ", Assert.Single(ann.World.TakeSent()));
        Put(ann, 2, 500, 4);
        t.Until(() => far.Open is { Items: [{ Count: 4 }] });
        // What is not shown any more is nothing to ask for.
        far.Take(open, 2);
        far.Close(open);
        for (int i = 0; i < 40; i++)
        {
            t.Step(1);
            Thread.Sleep(5);
        }
        Assert.Empty(ann.World.TakeSent());
        Assert.NotNull(ann.World.Client.MinedNow);
        // The leader looks at something else.
        var now = far.Open!;
        Look(t.Leader, Base);
        Assert.Null(far.Open);
        Look(t.Leader, Rock);
        Assert.Equal(now.Items, far.Open!.Items);
        far.Close(far.Open);
        t.Until(() => ann.World.Client.MinedNow is null);
        t.Until(() => far.Open is null);
    }

    [Fact]
    public void OnlyWhoCanProspectAndOnlyForTheLeader()
    {
        using var t = Miners();
        Look(t.Seats[2], Rock); // Bo cannot
        Wait(t, static _ => true);
        Assert.Equal(["Ann"], t.Leader.Box.HarvestsAt(Rock).Select(static p => p.Name));
        Assert.Empty(t.Leader.Box.HarvestsAt(Base));
        Assert.Empty(t.Seats[2].Box.HarvestsAt(Rock)); // he leads nobody

        // By name, when both can.
        t.Seats[2].World.SetPilot((0, 0));
        t.Seats[2].World.SetSkill(NextMultibox.ProspectSkill, 1);
        t.Until(() => t.Leader.Box.HarvestsAt(Rock).Count == 2);
        Assert.Equal(["Ann", "Bo"], t.Leader.Box.HarvestsAt(Rock).Select(static p => p.Name));
        Assert.False(t.Leader.Box.AskToProspect(t.Seats[2].Box.Instance, Rock)); // his scanner has no such button
        Assert.True(t.Leader.Box.AskToProspect(t.Seats[1].Box.Instance, Rock));

        // Another sector, the option of the leader, and that of the other.
        t.Leader.World.SetSector(4);
        Assert.Empty(t.Leader.Box.HarvestsAt(Rock));
        t.Leader.World.SetSector(3);
        Assert.Equal(2, t.Leader.Box.HarvestsAt(Rock).Count);
        t.Leader.Box.Options = new(true);
        Assert.Empty(t.Leader.Box.HarvestsAt(Rock));
        t.Leader.Box.Options = new(true, SharedHarvest: true);
        t.Seats[2].Box.Options = new(true);
        t.Until(() => t.Leader.Box.HarvestsAt(Rock).Count == 1);
        Assert.Equal("Ann", t.Leader.Box.HarvestsAt(Rock)[0].Name);

        // In a station nobody mines.
        t.Seats[1].World.SetDocked(true);
        t.Until(() => t.Leader.Box.HarvestsAt(Rock).Count == 0);
        t.Until(() => t.Seats[1].Box.Capture()!.Harvest == null);
    }

    [Fact]
    public void WhatTheLeaderAsksForIsDoneThereWithItsOwnButtons()
    {
        using var t = Miners();
        var (box, ann) = (t.Leader.Box, t.Seats[1]);
        Wait(t, static h => h.Verb == Prospect);
        t.Leader.World.TakeSent();
        ann.World.TakeSent();

        // Not in a formation, for this needs none; his own client does nothing. The packet is the button's.
        t.Leader.Group(true, 0, 21, 22);
        Assert.False(box.AskToProspect(ann.Box.Instance, Base));
        Assert.False(box.AskToProspect(t.Seats[2].Box.Instance, Rock));
        Assert.False(box.AskToTake(ann.Box.Instance, Rock, 0));
        Assert.False(box.AskToClose(ann.Box.Instance, Rock));
        Assert.True(box.AskToProspect(ann.Box.Instance, Rock));
        t.Until(() => ann.World.Sent.Count > 0);
        Assert.Equal([Action(Ann, 0x11, Rock)], ann.World.TakeSent());
        Assert.Empty(t.Seats[2].World.Sent);
        Assert.Empty(t.Leader.World.Sent);

        // She looks at something else by the time it comes: the asteroid is her target first.
        Look(ann, Base);
        Assert.True(box.AskToProspect(ann.Box.Instance, Rock));
        t.Until(() => ann.World.Sent.Count > 1);
        Assert.Equal([Hex(Ann, Rock), Action(Ann, 0x11, Rock)], ann.World.TakeSent());
        Look(ann, Rock);

        // A thing; an empty slot is none.
        Put(ann, 2, 500, 3);
        ann.World.Client.MinedNow = ann.World.Client.FindClientObjectByObjectId(Rock);
        Wait(t, static h => h.Open == Rock && h.Items.Length == 1);
        Assert.True(box.AskToTake(ann.Box.Instance, Rock, 1));
        Assert.True(box.AskToTake(ann.Box.Instance, Rock, 40));
        Assert.True(box.AskToTake(ann.Box.Instance, Rock, 2));
        t.Until(() => ann.World.Sent.Count > 0);
        NextFixed.Is(ann.World.TakeSent());

        // She looks at something else, though the window is still open: nothing is taken.
        Look(ann, Base);
        Assert.True(box.AskToTake(ann.Box.Instance, Rock, 2));
        for (int i = 0; i < 40; i++)
        {
            t.Step(1);
            Thread.Sleep(5);
        }
        Assert.Empty(ann.World.TakeSent());
        Look(ann, Rock);
        Wait(t, static h => h.Verb == Prospect);

        // The window closes with its button; "Prospect" does the same while it is open.
        Assert.True(box.AskToClose(ann.Box.Instance, Rock));
        t.Until(() => ann.World.Client.Ended == 1);
        ann.World.Client.MinedNow = ann.World.Client.FindClientObjectByObjectId(Rock);
        Assert.True(box.AskToProspect(ann.Box.Instance, Rock));
        t.Until(() => ann.World.Client.Ended == 2);
        Assert.Empty(ann.World.TakeSent());
    }

    // So many slots can be used: a kind and how many, or free.
    private static unsafe void Hold(Seat seat, params (int Id, int Count)[] slots)
    {
        var cargo = &((EnbShipAuxData*)seat.World.Client.GetShipObject()!.AuxDataTree)->Inventory.Cargo;
        cargo->Property.State = 1;
        for (int i = 0; i < cargo->End - cargo->Begin; i++)
        {
            var item = (EnbItemAuxData*)cargo->Begin[i];
            var (id, count) = i < slots.Length ? slots[i] : (-2, 0);
            NextOwnWorld.Set(&item->ItemTemplateID, id);
            NextOwnWorld.Set(&item->StackCount, count);
        }
    }

    /// <summary>Who has room in his hold stands first, then the better one, then by name; one of an older version, that tells neither, behind those that do and before the full ones.</summary>
    [Fact]
    public void TheBestStandsFirst()
    {
        static MultiboxHarvest Of(int skill, bool? room) => new(Rock, [], Prospect, null, [], 1, skill, room);
        MultiboxHarvest best = Of(6, true), good = Of(3, true), unknown = Of(3, null), old = Of(0, null), full = Of(7, false), fuller = Of(2, false);
        MultiboxHarvest[] order = [best, good, old, full, fuller];
        for (int i = 0; i < order.Length; i++)
            for (int j = 0; j < order.Length; j++) Assert.Equal(i < j, NextMultibox.IsBetter(order[i], order[j]));
        Assert.False(NextMultibox.IsBetter(good, unknown) || NextMultibox.IsBetter(unknown, good));
    }

    /// <summary>Each tells its level and whether something of the asteroid goes into its hold, also when that fills up; and its window for as long as the server has not closed it.</summary>
    [Fact]
    public void EachTellsHowWellItMinesAndWhetherItHasRoom()
    {
        using var t = Miners();
        var (ann, bo) = (t.Seats[1], t.Seats[2]);
        IEnbOwnFarHarvests far = t.Leader.Box;
        string Order() => string.Join(" ", far.At(Rock).Select(static p => p.Name + (p.HasRoom switch { true => "+", false => "-", _ => "" })));
        bo.World.SetPilot((0, 0));
        bo.World.SetSkill(NextMultibox.ProspectSkill, 5);
        bo.World.Client.VerbsNow = [EnbVerbs.Scan, Prospect];
        Look(bo, Rock);
        t.Until(() => Order() == "Bo Ann"); // the server has not told of a hold
        bo.World.SetSkill(NextMultibox.ProspectSkill, 3);
        t.Until(() => Order() == "Ann Bo");
        bo.World.SetSkill(NextMultibox.ProspectSkill, 5);
        foreach (var seat in new[] { ann, bo })
        {
            Kind(seat, 500, "Iron Ore", "");
            Kind(seat, 501, "Ice", "");
            Put(seat, 0, 500, 5);
            Put(seat, 1, 501, 2);
            Hold(seat, (900, 1), (-1, 0));
        }

        t.Until(() => Order() == "Bo+ Ann+");
        // No free slot, and a stack of seven at most: five more go onto two, and not onto three.
        Hold(bo, (900, 1), (500, 2));
        for (int i = 0; i < 20; i++) t.Step(20);
        Assert.Equal("Bo+ Ann+", Order());
        Hold(bo, (900, 1), (500, 3));
        t.Until(() => Order() == "Ann+ Bo-");
        Hold(bo, (501, 6), (500, 3), (501, 6));
        t.Until(() => Order() == "Bo+ Ann+"); // the ice goes onto two of them

        // He mines, and fills up half way.
        bo.World.Client.MinedNow = bo.World.Client.FindClientObjectByObjectId(Rock);
        t.Until(() => far.Open is { Pilot: "Bo", Items: [{ Id: 500, Fits: false }, { Id: 501, Fits: true }] });
        Assert.True(far.IsHeld(Rock));
        Assert.False(far.IsHeld(Base));
        Hold(bo, (501, 7), (500, 3), (501, 7));
        t.Until(() => far.Open is { Items: [{ Fits: false }, { Fits: false }] });
        Assert.Equal("Ann+ Bo-", Order());

        // The button lets go of it at once, the server later.
        bo.World.Client.Holding = true;
        far.Close(far.Open!);
        t.Until(() => far.Open is null);
        for (int i = 0; i < 20; i++) t.Step(20);
        Assert.True(far.IsHeld(Rock));
        bo.World.Client.Holding = false;
        t.Until(() => !far.IsHeld(Rock));

        // Asked once more: a window that has come by then stays open.
        ann.World.TakeSent();
        far.ProspectAgain(far.At(Rock)[0], Rock);
        t.Until(() => ann.World.Sent.Count > 0);
        Assert.Equal([Action(Ann, 0x11, Rock)], ann.World.TakeSent());
        ann.World.Client.MinedNow = ann.World.Client.FindClientObjectByObjectId(Rock);
        t.Until(() => far.Open is { Pilot: "Ann" });
        far.ProspectAgain(far.At(Rock)[0], Rock);
        for (int i = 0; i < 40; i++)
        {
            t.Step(1);
            Thread.Sleep(5);
        }

        Assert.Empty(ann.World.TakeSent());
        Assert.Equal(0, ann.World.Client.Ended);
    }

    [Fact]
    public void WhoDoesNotShareAnyMoreDoesNothing()
    {
        using var t = Miners();
        var ann = t.Seats[1];
        Wait(t, static h => h.Verb == Prospect);
        ann.World.TakeSent();
        // The leader does not know yet; the target that comes after it does come.
        ann.Box.Options = new(true, FollowLeaderTarget: true);
        Assert.True(t.Leader.Box.AskToProspect(ann.Box.Instance, Rock));
        ann.Box.Bus!.Publish(ann.Box.Capture()!);
        t.Until(() => t.Leader.Box.Bus!.Peers.Any(static p => p.Name == "Ann" && p.FollowTarget));
        var leader = t.Leader.World.Client;
        leader.Targeting12A4!.Select(leader.FindClientObjectByObjectId(Base));
        t.Until(() => ann.World.Sent.Count > 0);
        Assert.Equal([Hex(Ann, Base)], ann.World.TakeSent());
    }

    [Fact]
    public void WhatTheServerAnswersThereComesIntoTheLeadersChat()
    {
        using var t = Miners();
        var (leader, ann) = (t.Leader, t.Seats[1]);
        Wait(t, static h => h.Verb == Prospect);
        ann.World.Client.HearServer(17, "Before."u8); // nothing was asked for yet
        Assert.True(leader.Box.AskToProspect(ann.Box.Instance, Rock));
        t.Until(() => ann.World.Sent.Count > 0);
        uint asked = ann.World.Client.FrameTime; // it came with this very step
        leader.World.Client.Lines.Clear();
        ann.World.Client.HearServer(5, "A word."u8);
        ann.World.Client.HearServer(17, "COMPUTER: Your hold is full."u8);
        ann.World.Client.HearServer(9, ""u8);
        ann.World.Client.HearServer(9, new byte[513]);
        ann.World.Client.HearServer(9, "Out of range."u8);
        ann.World.Client.HearServer(19, "C"u8);
        ann.World.Client.HearServer(21, "D"u8);
        t.Until(() => leader.World.Client.Lines.Count >= 4);
        Assert.Equal(["17 Ann: Your hold is full.", "9 Ann: Out of range.", "19 Ann: C", "21 Ann: D"], leader.World.Client.Lines);
        Assert.True(leader.World.Client.WasPlain);
        Assert.Empty(t.Seats[2].World.Client.Lines);

        // Up to 15 seconds after the last command.
        ann.World.Client.FrameTime = asked + NextMultibox.NotesLast - 1;
        ann.World.Client.HearServer(9, "Just."u8);
        ann.World.Client.FrameTime = asked + NextMultibox.NotesLast;
        ann.World.Client.HearServer(9, "Late."u8);
        Assert.True(leader.Box.AskToProspect(ann.Box.Instance, Rock));
        t.Until(() => ann.World.Sent.Count > 1);
        ann.World.Client.HearServer(9, "In time."u8);
        t.Until(() => leader.World.Client.Lines.Count >= 6);
        Assert.Equal(["9 Ann: Just.", "9 Ann: In time."], leader.World.Client.Lines[4..]);

        // A leader who shares no more shows none.
        leader.Box.Options = new(true, FollowLeaderTarget: true);
        ann.World.Client.HearServer(9, "Nobody listens."u8);
        t.Step(1);
        for (int i = 0; i < 40; i++)
        {
            t.Step(1);
            Thread.Sleep(5);
        }
        Assert.Equal(6, leader.World.Client.Lines.Count);
    }

    // ---- reactors

    [Fact]
    public void TheReactorsOfHisOwn()
    {
        using var t = Miners();
        var (leader, ann) = (t.Leader, t.Seats[1]);
        Assert.Null(leader.Box.ReactorOf(Ann));
        Reactor(ann, 0.504f);
        t.Until(() => leader.Box.ReactorOf(Ann) == 50);
        Reactor(ann, 1.5f);
        t.Until(() => leader.Box.ReactorOf(Ann) == 100);
        Reactor(ann, float.NaN);
        t.Until(() => leader.Box.ReactorOf(Ann) == null);
        Reactor(ann, 0f);
        t.Until(() => leader.Box.ReactorOf(Ann) == 0);
        Assert.Null(leader.Box.ReactorOf(22));
        Assert.Null(leader.Box.ReactorOf(77));
        t.Until(() => t.Seats[2].Box.ReactorOf(Ann) == 0); // not the leader alone
        leader.Box.Options = new(true, SharedHarvest: true);
        Assert.Null(leader.Box.ReactorOf(Ann));
        leader.Box.Options = new(true, SharedReactor: true);
        Assert.Equal(0, leader.Box.ReactorOf(Ann));
        ann.World.SetDocked(true);
        t.Until(() => leader.Box.ReactorOf(Ann) == null);
        ann.World.SetDocked(false);
        t.Until(() => leader.Box.ReactorOf(Ann) == 0);
        ann.Box.Options = new(true, SharedHarvest: true);
        t.Until(() => leader.Box.ReactorOf(Ann) == null);
    }

    /// <summary>What another tells between two looks of the leader, which come once a second, is seen before the next one.</summary>
    [Fact]
    public void TheLeaderSeesItAtOnce()
    {
        using var t = Miners();
        Wait(t, static h => h.Verb == Prospect);
        var leader = t.Leader.World.Client;
        leader.FrameTime += 1000;
        t.Leader.Box.Step();
        uint looked = leader.FrameTime;
        t.Seats[1].World.Client.VerbsNow = [OutOfRange];
        for (int i = 0; i < 2000 && AnnsAt(t)?.Verb != OutOfRange; i++)
        {
            t.Seats[1].World.Client.FrameTime += 10;
            t.Seats[1].Box.Step();
            t.Leader.Box.Step(); // no time passes for him
            Thread.Sleep(5);
        }
        Assert.Equal((OutOfRange, looked), (AnnsAt(t)!.Verb, leader.FrameTime));
    }

    [Fact]
    public void ItLooksFiveAndFourTimesASecond()
    {
        using var t = Miners();
        var ann = t.Seats[1];
        Reactor(ann, 0.5f);
        Wait(t, static h => h.Verb == Prospect);
        t.Until(() => t.Leader.Box.ReactorOf(Ann) == 50);
        ann.World.Client.FrameTime += 1000;
        ann.Box.Step(); // the look of the second too
        var before = ann.Box.Capture()!;
        ann.World.Client.VerbsNow = [OutOfRange];
        Reactor(ann, 0.25f);
        ann.World.Client.FrameTime += NextMultibox.HarvestEvery - 1;
        ann.Box.Step();
        Assert.Same(before, ann.Box.Capture());
        ann.World.Client.FrameTime += 1;
        ann.Box.Step();
        Assert.Equal((OutOfRange, 50), (ann.Box.Capture()!.Harvest!.Verb, ann.Box.Capture()!.Reactor));
        Assert.Same(ann.Box.Capture()!.Harvest, ann.Box.Bus!.Current.Harvest); // the others are told at once
        ann.World.Client.FrameTime += NextMultibox.ReactorEvery - NextMultibox.HarvestEvery;
        ann.Box.Step();
        Assert.Equal(25, ann.Box.Bus.Current.Reactor);
    }

    [Fact]
    public void SwitchedOffItForgetsAll()
    {
        using var t = Miners();
        var ann = t.Seats[1];
        Reactor(ann, 0.5f);
        Wait(t, static h => h.Verb == Prospect);
        t.Until(() => t.Leader.Box.ReactorOf(Ann) == 50);
        t.Leader.Box.Options = new(SharedHarvest: true, SharedReactor: true);
        t.Leader.Box.Step();
        Assert.Empty(t.Leader.Box.HarvestsAt(Rock));
        Assert.Null(t.Leader.Box.HarvestWindow);
        Assert.Null(t.Leader.Box.ReactorOf(Ann));
        ann.Box.Options = new(SharedHarvest: true, SharedReactor: true);
        ann.Box.Step();
        Assert.Equal((null, null), (ann.Box.Capture()!.Harvest, ann.Box.Capture()!.Reactor));
    }

    [Fact]
    public void AQuietFrameTakesNoMemory()
    {
        using var t = Miners();
        var ann = t.Seats[1];
        Kind(ann, 500, "Iron Ore", "Rusty.");
        Put(ann, 0, 500, 5);
        Hold(ann, (500, 1), (900, 1));
        ann.World.Client.MinedNow = ann.World.Client.FindClientObjectByObjectId(Rock);
        Reactor(ann, 0.5f);
        t.Until(() => t.Leader.Box.HarvestWindow != null && t.Leader.Box.ReactorOf(Ann) == 50);
        void Round()
        {
            ann.World.Client.FrameTime += 50;
            ann.Box.Step();
            t.Leader.Box.Step();
            if (t.Leader.Box.HarvestsAt(Rock).Count != 1 || t.Leader.Box.HarvestWindow == null || t.Leader.Box.ReactorOf(Ann) != 50) throw new InvalidOperationException();
        }
        // What the reactor did last is announced half a second later.
        for (int i = 0; i < 20; i++)
        {
            Round();
            Thread.Sleep(5);
        }
        EnbAllocations.None(1000, Round);
    }
}
