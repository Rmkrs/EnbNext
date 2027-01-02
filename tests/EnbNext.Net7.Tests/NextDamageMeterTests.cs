using System.Reflection;
using EnbNext.Engine.Packets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernMapTests.Pair;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>The damage meter on the ported client beside the earlier client's panel (EnbDamageMeterPanel), in both looks, and over three clients.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextDamageMeterTests : IDisposable
{
    private readonly NextModernMapTests _around = new();        // with the letters of the Modern UI
    public void Dispose() => _around.Dispose();

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const uint Me = 9, Foe = 4, Other = 5;
    private static readonly EnbMultiboxOptions s_on = new(ShowDamageMeter: true, EnableDamageMeter: true);

    private static void Hit(EnbSClient client, uint source, uint victim, float damage, int type = 0)
    {
        EnbDamagePacket hit = default;
        (hit.Source, hit.Victim, hit.Damage, hit.Type) = ((int)source, (int)victim, damage, type);
        client.HearHit(&hit);
    }

    // The player's other clients.
    private sealed class Crew : IEnbNextFighters
    {
        public readonly List<(Guid Id, string Name, List<EnbCombatHit> Hits)> All = [];
        public readonly Guid Journal = Guid.NewGuid();
        public int Asked;
        public bool Silent;
        public Func<Guid, long, long, EnbCombatBatch>? Reads;
        public Func<long> Clock = () => 0;
        public int Count => All.Count;
        public Guid IdOf(int place) => All[place].Id;
        public void Answer(Func<Guid, long, long, EnbCombatBatch>? read, Func<uint, EnbCombatTarget>? target) => Reads = read;
        public void Ask(EnbCombatMeter meter, uint target, uint sector)
        {
            Asked++;
            if (Silent) return;
            foreach (var (id, name, hits) in All)
            {
                meter.Accept(id, name, new(Journal, [.. hits.Where(h => h.Sequence > meter.Cursor(id, Journal))], Clock(), false, hits.Count));
                meter.SetTarget(id, target == Foe ? 77u : 0);
            }
        }
    }

    private sealed class Both : IDisposable
    {
        public readonly Pair Pair;
        public long Now = 5_000_000;
        public EnbNextDamage Damage => Pair.Play.Damage;
        public EnbSClient Client => Pair.World.Client;
        public readonly EnbOwnDamageMeter Window;
        private readonly NextOwnWorld.Cockpit _cockpit = new();

        public Both(Rig rig, double scale)
        {
            Pair = new(rig, scale, NextModernMapTests.Sector);
            Damage.Combat.Clock = () => Now;
            Window = Damage.Show(Pair.Desk);
            Client.MainView1354!.Interface1D0 = _cockpit;
            foreach (uint id in new[] { Foe, Other }) if (Client.FindClientObjectByObjectId(id) is null) Pair.Add(new(id, 0, 900 + id, 700, "Thing " + id));
            Pair.Point(new(1, 1));
        }

        public void Target(uint id) => _cockpit.ShownTarget = id == 0 ? null : Client.FindClientObjectByObjectId(id);

        public void Frame(long passed = 250)
        {
            Now += passed;
            Damage.Step();
            Pair.Pass();
        }

        public void Move(EnbUiPoint at)
        {
            Pair.Point(at);
            Pair.Pass();
        }

        public void Click(EnbUiPoint at, ushort button = 1)
        {
            Move(at);
            Assert.True(Pair.Put(button));
            Pair.Pass();
            Assert.True(Pair.Put(button, 0x1000));
            Pair.Pass();
            Frame(0);
        }

        public void Dispose()
        {
            Pair.Play.Leave();
            Client.MainView1354!.Interface1D0 = null;
            Pair.Dispose();
        }
    }

    private static void With(double scale, Action<Both> body) => Rig.With(rig =>
    {
        using var both = new Both(rig, scale);
        body(both);
    });

    private static readonly Dictionary<int, string> s_parts = new() { [EnbOwnDamageMeter.Period] = "period", [EnbOwnDamageMeter.Direction] = "direction", [EnbOwnDamageMeter.Scope] = "scope", [EnbOwnWindow.Body] = "title", [EnbOwnWindow.Gear] = "gear" };

    // The same place, the same places to click, the same frames, and in the Modern UI the same pictures and texts.
    private static void Same(Both both, string what)
    {
        both.Frame(0);
        var pointer = both.Pair.Desk.Pointer;
        var window = both.Window;
        Assert.True(window.IsOpen);
        NextFixed.Is(window.Bounds);
        int rows = both.Damage.Meter.Members.Count;
        NextFixed.Window(what, window);
        foreach (var hit in window.Hits.Where(h => h.Part is not EnbOwnDamageMeter.Panel))
        {
            string key = hit.Part == EnbOwnDamageMeter.Row ? hit.Index == rows ? "total" : both.Damage.Meter.Members[hit.Index].Key.ToString() : s_parts[hit.Part];
            NextFixed.Is(hit.Bounds);
        }

        NextFixed.Is(window.Hits.Count(h => h.Part is not EnbOwnDamageMeter.Panel));
        if (window.Hover.Part == EnbOwnDamageMeter.Row)
            for (int i = 0; i < 7; i++) NextFixed.Is((i, (object)window.Colour(i)));
        if (!both.Damage.IsModern) return;
        var ours = window.Elements.OfType<EnbInterfaceTextElement>().ToList();
        NextFixed.Is((what, ours.Count));
        foreach (var element in ours)
        {
            NextFixed.Is(element.Bounds);
        }
    }

    /// <summary>Nobody, one, and a crew; what it shows and the kinds beside a row; moved in the Modern UI.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1.0, false)]
    [InlineData(1.0, true)]
    [InlineData(1.5, true)]
    public void ItLooksAsTodays(double scale, bool modern) => With(scale, both =>
    {
        both.Pair.Play.Take(new(ModernUi: modern));
        both.Frame();
        Assert.False(both.Window.IsOpen);
        both.Damage.Options = s_on;
        both.Frame();
        Same(both, "empty");
        Hit(both.Client, Me, Foe, 1234.5f);
        Hit(both.Client, Me, Other, 200, 2);
        Hit(both.Client, Me, Foe, 77, 4);
        Hit(both.Client, Foe, Me, 50, 5);
        both.Frame();
        both.Frame(3000);
        Same(both, "one");
        var crew = new Crew { Clock = () => both.Now };
        for (int i = 0; i < 3; i++)
        {
            var hits = new List<EnbCombatHit>();
            for (int k = 0; k < 4 * i; k++) hits.Add(new(k + 1, both.Now, 1, 30, k % 2 == 0 ? Foe : Other, 0, k % 2 == 0 ? 77u : 78, 30, 100 * (i + k), (uint)k));
            crew.All.Add((Guid.NewGuid(), new[] { "Ann", "Bo the second of that long name", "Cy" }[i], hits));
        }

        both.Damage.Fighters = crew;
        both.Frame();
        both.Frame(700);
        Same(both, "crew");
        void Choose(int part, int entry)
        {
            if (!modern) both.Click(both.Window.Hits.First(h => h.Part == part).Bounds.Center);
            else
            {
                var at = both.Window.Hits.First(h => h.Part == EnbOwnWindow.Body).Bounds.Center;
                both.Click(at, 2);
                var entries = both.Pair.Desk.Menu.Entries.ToList();
                Assert.True(both.Pair.Desk.Menu.IsOpen);
                string label = entries.Select(e => e.Label).Where(l => l.Length > 0 && l != "Damage meter").ElementAt(entry);
                NextFixed.Is(entries.Select(e => e.Label));
                both.Pair.Point(entries.Single(e => e.Label == label).Bounds.Center);
                both.Pair.Put(1);
                both.Pair.Put(1, 0x1000);
                both.Move(new(1, 1));
            }
        }

        Choose(EnbOwnDamageMeter.Direction, 0);
        Assert.Equal((true, false, false), both.Window.Shows);
        Same(both, "taken");
        Choose(EnbOwnDamageMeter.Direction, 0);
        Choose(EnbOwnDamageMeter.Period, 1);
        Assert.Equal((false, true, false), both.Window.Shows);
        Same(both, "session");
        both.Target(Foe);
        both.Frame();
        Choose(EnbOwnDamageMeter.Scope, 2);
        Assert.Equal((false, true, true), both.Window.Shows);
        both.Frame();
        Same(both, "target");
        Choose(EnbOwnDamageMeter.Scope, 2);

        // The kinds, of each and of all; one hit with EMP too.
        for (int i = 0; i <= 4; i++)
        {
            both.Move(both.Window.Hits.Single(h => h.Part == EnbOwnDamageMeter.Row && h.Index == i).Bounds.Center);
            both.Frame(0);
            Assert.Equal((EnbOwnDamageMeter.Row, i), both.Window.Hover);
            Same(both, "kinds of " + i);
            Assert.Equal(modern, both.Window.Hits.Any(static h => h.Part == EnbOwnWindow.Gear)); // only while the mouse is on it
            Assert.Equal(modern ? 2 : 3, both.Window.Elements.OfType<EnbOwnFrame>().Count());
            Assert.Equal(modern ? 0 : 1, both.Window.Elements.OfType<EnbOwnFrame>().Count(f => f.Shines));
        }

        both.Move(new(1, 1));
        both.Frame();
        if (modern)
        {
            var title = both.Window.Hits.First(h => h.Part == EnbOwnWindow.Body).Bounds.Center;
            both.Move(title);
            both.Pair.Put(1);
            both.Move(new(title.X + 90, title.Y + 40));
            both.Pair.Put(1, 0x1000);
            both.Move(new(1, 1));
            Same(both, "moved");
            Assert.DoesNotContain(both.Window.Hits, static h => h.Part == EnbOwnWindow.Gear);
            both.Move(both.Window.Hits.First(static h => h.Part == EnbOwnWindow.Body).Bounds.Center);
            both.Click(both.Window.Hits.Single(static h => h.Part == EnbOwnWindow.Gear).Bounds.Center);
            Assert.NotNull(both.Pair.Desk.Menu.TrackOf("Background"));
            both.Pair.Desk.Menu.Close();
            both.Move(new(1, 1));
            Assert.True(both.Pair.Kept.At.ContainsKey("Meter"));
        }

        // Everything from the beginning.
        Assert.NotEqual(0, both.Damage.Meter.LastDamage);
        if (modern) Choose(0, 3);
        else
        {
            var at = both.Window.Bounds.Center;
            both.Click(at, 2);
            var reset = both.Window.Hits.Single(h => h.Part == EnbOwnDamageMeter.Reset).Bounds;
            NextFixed.Is(reset);
            both.Click(new(3, 3));          // beside it: it goes, and nothing else hears of the click
            Assert.DoesNotContain(both.Window.Hits, h => h.Part == EnbOwnDamageMeter.Reset);
            Assert.NotEqual(0, both.Damage.Meter.LastDamage);
            both.Click(at, 2);
            var there = both.Window.Hits.Single(h => h.Part == EnbOwnDamageMeter.Reset).Bounds.Center;
            both.Move(there);
            both.Pair.Put(1);
            both.Pair.Put(1, 0x1000);
            Assert.Equal(0, both.Damage.Meter.LastDamage);
        }

        Assert.Equal(0, both.Damage.Meter.LastDamage);
        both.Move(new(1, 1));
        Same(both, "from the beginning");
        both.Damage.Toggle();
        both.Frame();
        Assert.False(both.Window.IsOpen);
    });

    /// <summary>Whose hits count, which fight they are of, and that another thing under the same number is another one; when it is over.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsCounted() => With(1, both =>
    {
        var (damage, client) = (both.Damage, both.Client);
        Assert.Null(client.HitListener);
        Hit(client, Me, Foe, 1);
        damage.Options = s_on;
        both.Frame();
        Assert.Same(damage.Combat, client.HitListener);
        double Dealt(bool session = false, bool target = false) => damage.Meter.Members[0].Value is var m ? m.Read(false, session, target ? damage.Sector : null, target ? m.TargetLife : null, target ? m.TargetEpoch : null).Total : 0;
        Hit(client, Foe, Other, 500);           // none of his
        Hit(client, Me, Foe, 100);
        Hit(client, Me, Other, 20);
        Hit(client, Foe, Me, 7);
        Assert.Equal(3, damage.Combat.Read(damage.Combat.Journal, 0, long.MinValue).Hits.Length);
        both.Frame();
        Assert.Equal(("Me", 120.0, 7.0, 1u), (damage.Meter.Members[0].Value.Name, Dealt(), damage.Meter.Members[0].Value.Read(true, false).Total, damage.Sector));
        both.Target(Foe);
        both.Frame();
        Assert.Equal(100, Dealt(target: true));
        both.Target(Other);
        both.Frame();
        Assert.Equal(20, Dealt(target: true));

        // It dies, and another one gets its number.
        both.Target(0);
        client.RemoveGameObject(Foe);
        both.Pair.Add(new(Foe, 0, 100, 100, "Another"));
        both.Target(Foe);
        both.Frame();
        Assert.Equal(0, Dealt(target: true));
        Hit(client, Me, Foe, 3);
        both.Frame();
        Assert.Equal((3.0, 123.0), (Dealt(target: true), Dealt()));

        // As long as something attacks him the fight goes on; the pause is the player's.
        client.FindClientObjectByObjectId(Foe)!.SetRelationship(new() { Reaction = EnbReaction.KillOnSight, IsAttacking = 1 });
        both.Frame(60000);
        both.Frame();
        Assert.True(damage.Meter.Active);
        client.FindClientObjectByObjectId(Foe)!.SetRelationship(new() { Reaction = EnbReaction.KillOnSight, IsAttacking = 0 });
        damage.Options = s_on with { EncounterPauseSeconds = 100 };
        both.Frame();
        Assert.True(damage.Meter.Active);
        damage.Options = s_on;
        both.Frame();
        Assert.False(damage.Meter.Active);
        Hit(client, Me, Foe, 5);
        both.Frame();
        Assert.Equal((5.0, 128.0), (Dealt(), Dealt(session: true)));

        // More at once than one look takes.
        for (int i = 0; i < 300; i++) Hit(client, Me, Foe, 1);
        for (int i = 0; i < 3; i++) both.Frame();
        Assert.Equal(305, Dealt());

        // One that does not answer has no target until he does; and it asks four times a second.
        var crew = new Crew { Clock = () => both.Now };
        crew.All.Add((Guid.NewGuid(), "Ann", []));
        damage.Fighters = crew;
        both.Target(Foe);
        both.Frame();
        Assert.Equal(77u, damage.Meter.Members[1].Value.TargetLife);
        crew.Silent = true;
        both.Target(Other);
        both.Frame();
        Assert.Equal(0u, damage.Meter.Members[1].Value.TargetLife);
        int asked = crew.Asked;
        for (int i = 0; i < 30; i++) both.Frame(20);
        Assert.Equal(asked + 2, crew.Asked);
        damage.Fighters = null;
        both.Frame();

        // Off: what he has counted stays, and it goes on counting.
        damage.Toggle();
        both.Frame();
        Hit(client, Me, Foe, 10);
        both.Frame();
        Assert.Equal((false, 315.0), (both.Window.IsOpen, Dealt()));
        both.Pair.Play.Leave();
        Assert.Null(client.HitListener);
    });

    /// <summary>The numbers of "Local", which nobody needs the meter for.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheNumbersOfLocal() => With(1, both =>
    {
        both.Damage.WantsLedger = true;
        both.Frame();
        for (int i = 0; i < 200; i++) Hit(both.Client, Me, Foe, 2);
        Hit(both.Client, Foe, Me, 9);
        both.Frame(1000);
        Assert.True(both.Damage.Ledger.TryRead(Foe, both.Now, out var row));
        Assert.Equal((400.0, 9.0, true), (row.Dealt, row.Taken, row.Fighting));
        Assert.Equal(EnbNextDamage.LocalPause, both.Damage.Ledger.PauseSeconds);
        Assert.Empty(both.Damage.Meter.Members);
        Assert.False(both.Window.IsOpen);

        // Off and on again it begins anew; and what was before the meter was shown is not in it.
        both.Damage.WantsLedger = false;
        both.Frame();
        Assert.Null(both.Client.HitListener);
        both.Damage.WantsLedger = true;
        both.Frame();
        Hit(both.Client, Me, Foe, 5);
        both.Frame();
        Assert.True(both.Damage.Ledger.TryRead(Foe, both.Now, out row));
        Assert.Equal(5, row.Dealt);
        both.Damage.Options = s_on;
        both.Frame();
        Hit(both.Client, Me, Foe, 6);
        both.Frame();
        Assert.Equal(6, both.Damage.Meter.Members[0].Value.Read(false, true).Total);
    });

    /// <summary>A frame in which nothing changes makes nothing, with a fight going on too; and nothing stays.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AQuietFrameMakesNothing(bool modern) => With(1, both =>
    {
        both.Pair.Play.Take(new(ModernUi: modern));
        both.Damage.Options = s_on;
        both.Frame();
        Hit(both.Client, Me, Foe, 1000);
        for (int i = 0; i < 6; i++) both.Frame(1000);
        EnbAllocations.None(100, () =>
        {
            both.Damage.Step();
            EnbOwnInterface.Draw(null!);
        });
        int layouts = both.Window.Layouts;
        both.Now += 1;
        both.Damage.Step();
        EnbOwnInterface.Draw(null!);
        Assert.Equal(layouts, both.Window.Layouts);
        both.Now += 1000;
        both.Damage.Step();
        EnbOwnInterface.Draw(null!);
        Assert.Equal(layouts + 1, both.Window.Layouts);         // the time and what it is by the second
    });

    /// <summary>One whose own meter is off tells the others all the same whether something attacks him, and that the number of an object means another one now.</summary>
    [Fact]
    public void TheOneWithoutAMeter()
    {
        using var t = new Table();
        const uint Rock = 80, Ann = 21;
        long now = 5_000_000;
        foreach (var seat in t.Seats)
        {
            seat.Box.Play = new(seat.World.Client);
            seat.Box.Play.Damage.Combat.Clock = () => Volatile.Read(ref now);
            seat.Box.Options = seat == t.Leader ? new(true, ShowDamageMeter: true, EnableDamageMeter: true) : new(true);
        }

        var damage = t.Leader.Box.Play!.Damage;
        var ann = t.Seats[1];
        var foe = ann.World.Client.FindClientObjectByObjectId(Rock)!;
        void Pass(Func<bool> there) => t.Until(() => { Volatile.Write(ref now, now + EnbNextDamage.Pace); return there(); });
        Pass(() => t.Leader.Box.Own.Count == 2 && damage.Meter.Members.Count == 3);
        Assert.False(ann.Box.Play!.Damage.Options.DamageMeterVisible);

        foe.SetRelationship(new() { Reaction = EnbReaction.KillOnSight, IsAttacking = 1 });
        int frames = 0;
        Pass(() => ++frames > 3);
        Hit(ann.World.Client, Ann, Rock, 30);
        Pass(() => damage.Meter.Active);

        // Several times as long as the pause.
        Pass(() => ++frames > 300);
        Assert.True(damage.Meter.Active);
        foe.SetRelationship(new() { Reaction = EnbReaction.KillOnSight, IsAttacking = 0 });
        Pass(() => !damage.Meter.Active);

        // What she fought is gone, and another object has its number.
        double AtTarget() => damage.Meter.Members.Single(m => m.Value.Name == "Ann").Value is var m ? m.Read(false, true, damage.Sector, m.TargetLife, m.TargetEpoch).Total : -1;
        Table.Answer(t.Leader, Rock);
        Pass(() => AtTarget() == 30);
        ann.World.Remove(Rock);
        ann.World.AddObject(Rock, 0x26, default);
        Pass(() => AtTarget() == 0);
        foreach (var seat in t.Seats) seat.Box.Play!.Leave();
    }

    /// <summary>Three clients over the real pipe: each counts for himself, and the one with the meter sees all of them.</summary>
    [Fact]
    public void TheWholeCrew()
    {
        using var t = new Table();
        const uint Rock = 80, Ann = 21, Bo = 22;
        foreach (var seat in t.Seats)
        {
            seat.Box.Play = new(seat.World.Client);
            seat.Box.Options = seat == t.Leader ? new(true, ShowDamageMeter: true, EnableDamageMeter: true) : new(true);
        }

        var damage = t.Leader.Box.Play!.Damage;
        damage.Changed = now => t.Leader.Box.Options = now; // as who keeps them does
        t.Step(1);
        Assert.Equal((true, true), (damage.Options.DamageMeterVisible, damage.Fighters == t.Leader.Box));
        t.Until(() => t.Leader.Box.Own.Count == 2 && damage.Meter.Members.Count == 3);
        foreach (var (seat, id, much) in new[] { (t.Leader, 9u, 100f), (t.Seats[1], Ann, 30f), (t.Seats[2], Bo, 7f) })
        {
            Hit(seat.World.Client, id, Rock, much);
            Hit(seat.World.Client, id == Ann ? Bo : Ann, Rock, 1000);
        }

        double Dealt(string name) => damage.Meter.Members.Single(m => m.Value.Name == name).Value.Read(false, false).Total;
        t.Until(() => Dealt("Ann") == 30 && Dealt("Bo") == 7);
        Assert.Contains(damage.Meter.Members, m => m.Value.Read(false, false).Total == 100);

        // His target is theirs too, by its number.
        Table.Answer(t.Leader, Rock);
        t.Until(() => damage.Meter.Members.All(m => m.Value.TargetLife != 0));

        // The button of the head-up display is an option of this character.
        damage.Toggle();
        Assert.False(t.Leader.Box.Options.ShowDamageMeter);
        Assert.True(t.Leader.Box.Options.Enabled);

        // One that plays alone again tells nobody anything.
        t.Seats[1].Box.Options = new();
        t.Step(1);
        Assert.Null(t.Seats[1].Box.Bus!.CombatRead);
        foreach (var seat in t.Seats) seat.Box.Play!.Leave();
    }
}
