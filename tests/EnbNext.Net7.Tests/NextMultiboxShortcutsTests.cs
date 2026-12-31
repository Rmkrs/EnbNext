using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender.Tests;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>The shortcuts of the player's other clients, three ported clients over the real pipe. What lies in the places is the test's (<see cref="NextShortcutLookTests"/> has the real bars).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextMultiboxShortcutsTests
{
    private const uint Ann = 21, Bo = 22;
    private static readonly EnbNextShortcutState Good = new(true, false, false, 15);

    /// <summary>All three have seen the others once.</summary>
    private static Table Together()
    {
        var t = new Table();
        t.Until(() => t.Seats.All(static s => s.Box.Own.Count == 2));
        return t;
    }

    // On a busy computer one can be away for a second: its answer came too late for the others.
    private static MultiboxState Of(Table t, string name)
    {
        MultiboxState? found = null;
        t.Until(() => (found = t.Leader.Box.Own.FirstOrDefault(p => p.Name == name)) != null);
        return found!;
    }

    [Fact]
    public void TheLeaderHearsWhatLiesThereAndHowItIs()
    {
        using var t = Together();
        var ann = t.Seats[1].World.Client;
        ann.Places[0] = (80, Good);
        ann.Places[7] = (-5, Good with { Cooling = true, Ring = -1 });
        t.Until(() => Of(t, "Ann").Shortcuts.Length == 2);
        Assert.Equal([new EnbRemoteShortcut(0, "Thing 80", "About it", "thing.tga", 1f, 0.5f, 0f, true, false, false) { RangeFrame = 15 }, new EnbRemoteShortcut(7, "Thing -5", "About it", "thing.tga", 1f, 0.5f, 0f, true, true, false)], Of(t, "Ann").Shortcuts);
        Assert.Empty(Of(t, "Bo").Shortcuts);
        Assert.Equal(2, ann.Described);

        // How it is goes on without being described again; another thing there is.
        foreach (var (state, there) in new (EnbNextShortcutState, Func<EnbRemoteShortcut, bool>)[]
        {
            (Good with { CanPress = false }, static s => !s.Usable), (Good with { Cooling = true }, static s => s is { Usable: true, Cooling: true }), (Good with { Active = true }, static s => s is { Cooling: false, Active: true }),
            (Good with { Ring = 0 }, static s => s is { Active: false, RangeFrame: 0 }), (Good with { Ring = -1 }, static s => s.RangeFrame == -1),
        })
        {
            ann.Places[0] = (80, state);
            t.Until(() => there(Of(t, "Ann").Shortcuts[0]));
        }
        Assert.Equal(2, ann.Described);
        ann.Places[0] = (81, Good);
        t.Until(() => Of(t, "Ann").Shortcuts[0].Name == "Thing 81");
        Assert.Equal((3, 2), (ann.Described, Of(t, "Ann").Shortcuts.Length));

        // The first goes, and the state that goes out once a second keeps the rest.
        ann.Places[0] = null;
        t.Until(() => Of(t, "Ann").Shortcuts is [{ Slot: 7 }]);
        long told = t.Seats[1].Box.Bus!.Current.ShortcutRevision;
        t.Seats[1].Group(false, 6, 9);
        t.Until(() => Of(t, "Ann").GroupMembers.Length == 1);
        Assert.Equal(told, t.Seats[1].Box.Bus!.Current.ShortcutRevision); // so nothing of them goes out again
        Assert.Equal(7, Assert.Single(Of(t, "Ann").Shortcuts).Slot);
        Assert.Equal(7, Assert.Single(t.Seats[1].Box.Bus!.Current.Shortcuts).Slot);

        // In a station there are none.
        t.Seats[1].World.SetDocked(true);
        t.Until(() => Of(t, "Ann").Shortcuts.Length == 0);
    }

    [Fact]
    public void OnlyWhenOneOfHisOwnLeads()
    {
        using var t = Together();
        var (leader, ann) = (t.Leader.World.Client, t.Seats[1].World.Client);
        leader.Places[0] = (80, Good);
        ann.Places[0] = (80, Good);
        t.Until(() => Of(t, "Ann").Shortcuts.Length == 1);
        Assert.Equal((0, 1), (leader.Described, ann.Described)); // nobody asks for the leader's
        // 20 times a second.
        void Stand() // no time passes for her, but what she still tells comes to its end
        {
            for (int i = 0; i < 40; i++)
            {
                t.Seats[1].Box.Step();
                Thread.Sleep(5);
            }
        }
        ann.FrameTime += 1000;
        Stand();
        ann.Places[0] = (81, Good);
        ann.FrameTime += NextMultibox.ShortcutsEvery - 1;
        Stand();
        Assert.Equal(1, ann.Described);
        ann.FrameTime += 1;
        Stand();
        Assert.Equal(2, ann.Described);
    }

    [Fact]
    public void APressIsMadeThere()
    {
        using var t = Together();
        var (box, ann, bo) = (t.Leader.Box, t.Seats[1], t.Seats[2]);
        Assert.False(box.AskForShortcut(ann.Box.Instance, 12));
        Assert.False(box.AskForShortcut(ann.Box.Instance, -1));
        Assert.False(box.AskForShortcut(Guid.NewGuid(), 1));
        Assert.False(ann.Box.AskForShortcut(bo.Box.Instance, 1)); // she does not lead
        t.Leader.Group(true, 0, Ann, Bo); // it needs no formation
        Assert.True(box.AskForShortcut(ann.Box.Instance, 11));
        Assert.True(box.AskForShortcut(ann.Box.Instance, 0));
        t.Until(() => ann.World.Client.PressedPlaces.Count == 2);
        Assert.Equal([11, 0], ann.World.Client.PressedPlaces);
        Assert.Empty(bo.World.Client.PressedPlaces);
        Assert.Empty(t.Leader.World.Client.PressedPlaces);

        // Not while she leads herself or lands (another mode); the next one counts.
        ann.World.Client.PutMode(3);
        Assert.True(box.AskForShortcut(ann.Box.Instance, 1));
        Assert.True(box.AskForShortcut(bo.Box.Instance, 1));
        t.Until(() => bo.World.Client.PressedPlaces.Count == 1);
        for (int i = 0; i < 20; i++) t.Step(1);
        ann.World.Client.PutMode(5);
        ann.Group(true, 0, 9);
        Assert.True(box.AskForShortcut(ann.Box.Instance, 2));
        Assert.True(box.AskForShortcut(bo.Box.Instance, 2));
        t.Until(() => bo.World.Client.PressedPlaces.Count == 2);
        for (int i = 0; i < 20; i++) t.Step(1);
        ann.Group(false, 0, 9);
        Assert.True(box.AskForShortcut(ann.Box.Instance, 3));
        t.Until(() => ann.World.Client.PressedPlaces.Count == 3);
        Assert.Equal([11, 0, 3], ann.World.Client.PressedPlaces);

        // In another sector.
        t.Leader.World.SetSector(4);
        Assert.False(box.AskForShortcut(ann.Box.Instance, 3));
    }

    /// <summary>What the windows of the group ask for the circles.</summary>
    [Fact]
    public void TheWindowsOfTheGroupHaveTheCirclesFromHere()
    {
        using var t = Together();
        var ann = t.Seats[1];
        (ann.World.Client.Places[4], ann.World.Client.Places[6]) = ((80, Good), (81, Good));
        string path = Path.Combine(Path.GetTempPath(), "enbnext-circles-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var circles = new NextCircles(t.Leader.Box, new(path));
            t.Until(() =>
            {
                circles.Step();
                return circles.Members.Any(static m => m.Avatar == Ann && m.Slots.Length == 2);
            });
            Assert.Equal(2, circles.Members.Length);
            string key = circles.Members.Single(static m => m.Avatar == Ann).Key;
            circles.Bind(key, 1, 4);
            Assert.Equal(4, circles.Members.Single(static m => m.Avatar == Ann).Bindings[1]);
            circles.Ask(12345, 6); // nobody
            circles.Ask(Ann, 4);
            t.Until(() => ann.World.Client.PressedPlaces.Contains(4));
            Assert.Equal([4], ann.World.Client.PressedPlaces);
            foreach (var (enabled, buttons, count) in new[] { (true, 5, 5), (true, 99, 12), (false, 5, 0) })
            {
                t.Leader.Box.Options = t.Leader.Box.Options with { Enabled = enabled, ShortcutButtons = buttons };
                Assert.Equal(count, circles.Count);
            }
        }
        finally { File.Delete(path); }
    }

    /// <summary>What another client sends and is no place, or one it has said already, is left out.</summary>
    [Fact]
    public void WhatIsNoPlaceIsLeftOut()
    {
        static EnbRemoteShortcut At(int slot, string name) => new(slot, name, "", null, 1, 1, 1, true, false, false);
        var circles = new NextRemoteShortcuts(Path.Combine(Path.GetTempPath(), "no-such-file-" + Guid.NewGuid().ToString("N")));
        var bo = Pilot("Bo", 5, 9, 4, null!, At(3, "Beam"), At(12, "None"), At(-1, "None"), At(3, "Again"), At(0, "Shield"));
        circles.Refresh([bo], [5], 4);
        Assert.Equal(["3 Beam", "0 Shield"], circles.Members.Single().Slots.Select(s => s.Slot + " " + s.Name));
        var before = circles.Members;
        circles.Refresh([bo], [5], 4);
        Assert.Same(before, circles.Members);
        circles.Refresh([bo with { Shortcuts = [At(3, "Beam")] }], [5], 4);
        Assert.Equal([3], circles.Members.Single().Slots.Select(s => s.Slot));
        circles.Refresh([bo with { Shortcuts = [At(3, "Beam"), null!, At(3, "Beam"), At(1, "More")] }], [5], 4);
        Assert.Equal([3, 1], circles.Members.Single().Slots.Select(s => s.Slot));
    }

    [Fact]
    public void AQuietFrameTakesNoMemory()
    {
        using var t = Together();
        var ann = t.Seats[1];
        for (int i = 0; i < 12; i++) ann.World.Client.Places[i] = (80 + i, Good);
        t.Until(() => Of(t, "Ann").Shortcuts.Length == 12);
        var circles = new NextRemoteShortcuts(Path.Combine(Path.GetTempPath(), "no-such-file-" + Guid.NewGuid().ToString("N")));
        uint[] members = t.Leader.Box.Capture()!.GroupMembers;
        void Round()
        {
            ann.World.Client.FrameTime += 50;
            ann.Box.Step();
            t.Leader.Box.Step();
            circles.Refresh(t.Leader.Box.Own, members, 3);
        }
        for (int i = 0; i < 20; i++)
        {
            Round();
            Thread.Sleep(5);
        }
        var before = circles.Members;
        EnbAllocations.None(1000, Round);
        Assert.Same(before, circles.Members);
        Assert.Equal(12, ann.World.Client.Described);
    }

    // ---- the circles beside the names

    private static MultiboxState Pilot(string name, uint avatar, uint character, uint? sector, params EnbRemoteShortcut[] shortcuts)
        => new(Guid.NewGuid(), "Sunrise", new Guid(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11), character, name, avatar, null, false, false, [], "", null, false) { Context = sector is { } s ? new(character, avatar, avatar, 1, s) : null, Shortcuts = shortcuts };

    [Fact]
    public void TheCirclesArePutAndKept()
    {
        string path = Path.Combine(Path.GetTempPath(), "enbnext-circles-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            NextRemoteShortcuts circles = new(path), another = new(path); // of two clients of the player
            var beam = new EnbRemoteShortcut(4, "Beam", "", null, 1f, 1f, 1f, true, false, false);
            var ann = Pilot("Ann", Ann, 8, 3, beam);
            string key = NextRemoteShortcuts.KeyOf(ann);
            Assert.Equal("00000001000200030405060708090a0b/8", key); // the earlier client's
            Assert.False(circles.Bind(key, 0, 4)); // she is not there
            circles.Refresh([ann, Pilot("Bo", Bo, 9, 4)], [Ann, Bo], 3);
            Assert.Equal([("Ann", true, true, 1), ("Bo", false, true, 0)], circles.Members.Select(static m => (m.Name, m.Here, m.Online, m.Slots.Length)));
            Assert.All(circles.Members, static m => Assert.Equal(Enumerable.Repeat(-1, 12), m.Bindings));
            foreach (var (circle, place) in new[] { (-1, 0), (12, 0), (0, -2), (0, 12) }) Assert.False(circles.Bind(key, circle, place));
            Assert.True(circles.Bind(key, 2, 4));
            Assert.True(circles.Bind(key, 0, 11));
            Assert.Equal([11, -1, 4, -1, -1, -1, -1, -1, -1, -1, -1, -1], circles.Members[0].Bindings);
            Assert.All(circles.Members[1].Bindings, static b => Assert.Equal(-1, b));
            Assert.True(circles.Bind(NextRemoteShortcuts.KeyOf(Pilot("Bo", Bo, 9, 4)), 1, 1));
            Assert.Equal([Path.GetFileName(path)], Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*").Select(Path.GetFileName));

            // The other client read the file when there was nothing in it; what this one has put stays.
            another.Refresh([ann, Pilot("Bo", Bo, 9, 4)], [Ann, Bo], 3);
            Assert.True(another.Bind(key, 5, 6));
            Assert.Equal([11, -1, 4, -1, -1, 6, -1, -1, -1, -1, -1, -1], another.Members[0].Bindings);
            another = new(path);
            another.Refresh([ann, Pilot("Bo", Bo, 9, 4)], [Ann, Bo], 3);
            Assert.Equal((11, 6, 1), (another.Members[0].Bindings[0], another.Members[0].Bindings[5], another.Members[1].Bindings[1]));

            // She is away and stays in the list; when she is back, it is as before; out of the group she goes.
            var last = circles.Members;
            circles.Refresh([Pilot("Bo", Bo, 9, 3)], [Ann, Bo], 3);
            Assert.Equal([("Ann", false, false, 1), ("Bo", true, true, 0)], circles.Members.Select(static m => (m.Name, m.Here, m.Online, m.Slots.Length)));
            Assert.Equal(last[0].Bindings, circles.Members[0].Bindings);
            circles.Refresh([Pilot("Bo", Bo, 9, 3), Pilot("Ann", Ann, 8, 3)], [Ann, Bo], 3);
            Assert.Equal([("Ann", true, true, 0), ("Bo", true, true, 0)], circles.Members.Select(static m => (m.Name, m.Here, m.Online, m.Slots.Length)));
            circles.Refresh([], [Bo], 3);
            Assert.Equal([("Bo", false, false)], circles.Members.Select(static m => (m.Name, m.Here, m.Online)));

            // Another start reads them; what is no place is none.
            circles = new(path);
            circles.Refresh([ann, Pilot("Bo", Bo, 9, 4)], [Ann, Bo], 3);
            Assert.Equal((11, 4, 1), (circles.Members[0].Bindings[0], circles.Members[0].Bindings[2], circles.Members[1].Bindings[1]));
            Assert.True(circles.Bind(key, 0, -1));
            Assert.Equal(-1, circles.Members[0].Bindings[0]);
            File.WriteAllText(path, "[null,{\"Key\":\"" + key + "\",\"Slots\":[3,99,-7]},{\"Key\":\"x\"}]");
            circles = new(path);
            circles.Refresh([ann], [Ann], 3);
            Assert.Equal([3, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1], circles.Members[0].Bindings);
            File.WriteAllText(path, "no list");
            circles = new(path);
            circles.Refresh([ann], [Ann], 3);
            Assert.All(circles.Members[0].Bindings, static b => Assert.Equal(-1, b));

            // It cannot be written: nothing changes.
            circles = new(Path.Combine(path, "below a file"));
            circles.Refresh([ann], [Ann], 3);
            Assert.False(circles.Bind(key, 0, 1));
            Assert.Equal(-1, circles.Members[0].Bindings[0]);
        }
        finally { File.Delete(path); }
    }
}
