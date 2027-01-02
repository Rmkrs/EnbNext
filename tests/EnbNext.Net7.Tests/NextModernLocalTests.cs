using System.Numerics;
using System.Reflection;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The window "Local" of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernLocal): the same objects round the ship give the same rows, texts, colours and places, the same clicks do the same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernLocalTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-own-local-" + Guid.NewGuid().ToString("N"));

    public NextModernLocalTests()
    {
        Directory.CreateDirectory(_folder);
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window(); // each key is its letter
        EnbPlayerRelationship.Forget();
    }

    public void Dispose()
    {
        EnbPlayerRelationship.Forget();
        _globals.Dispose();
        Directory.Delete(_folder, true);
    }

    /// <summary>An object, as both clients are told of it. <paramref name="Section"/>: its colours in gutter_color.ini while it does not attack.</summary>
    private sealed record Thing(uint Id, byte Type, float X, string Name, string Section = "Neutral", EnbReaction Reaction = EnbReaction.Shun, int Level = 0, int Tech = 0, bool Attacks = false, float? Signature = null, float Speed = 0, bool Target = false, bool Beacon = false);

    private static readonly Thing[] s_things =
    [
        new(20, 0, 900, "Red Dragon", "KOS", EnbReaction.KillOnSight, Level: 12, Speed: .25f),
        new(21, 0, 300, "abandoned hauler", "Friendly", EnbReaction.Friendly, Level: 3),
        new(22, 1, 5000, "Glenn", "Player", Level: 50, Speed: .5f),
        new(23, 0x26, 700, "Hydrocarbon Deposit of a quite long name that never fits into its column", Tech: 4),
        new(24, 0x19, 400, "Corpse of a Drone"),
        new(25, 0x19, 90000, "Far corpse"),
        new(26, 0xB, 40000, "Jupiter Gate", "Shun", Signature: 100000),
        new(27, 3, 60000, "Jupiter", Signature: 200000),
        new(28, 4, 100.4f, " "),
        new(29, 0, 350, "Attacker", "KOS", EnbReaction.KillOnSight, Level: 11, Attacks: true, Speed: .1f),
        new(30, 0x23, 2000, ""),
        new(31, 0xB, 90000, "Out of range", "Shun", Signature: 1000),
        new(32, 0x26, 700, "Asteroid", Tech: 9),
        new(33, 1, 800, "Helpless", "Player", Level: 9, Beacon: true),
    ];

    private sealed class Pair : IDisposable
    {
        public readonly NextModernChatTests.Stage? Stage;
        public readonly EnbSClient Client;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnLocal Local;
        public readonly NextModernChatTests.Mouse Mouse = new();
        public uint Now = 1000;
        public readonly List<string> Sounds = [];
        public readonly Places Kept = new();
        public int Compared;
        private Thing[] _things = [];
        /// <summary>How far the scanner reaches; null: the server has not said it.</summary>
        public int? Range = 10000;

        /// <summary>In space round a ship that stands; or, with <paramref name="client"/>, where that one is.</summary>
        public Pair(EnbInstalledInterfaceRig rig, string folder, double scale, EnbSClient? client = null)
        {
            if (client is null)
            {
                Stage = new(rig, Path.Combine(folder, "tabs.json"), 1);
                client = Stage.Panel.Client;
                EnbPlayerRelationship.LoadGutterColours(rig.Files, "gutter_color.ini");
                client.IsLoading = false;
                client.Targeting12A4 = new EnbTargeting(client);
                NextOwnWorld.Place(Stage.Panel.Add(9, 1), Vector3.Zero);
            }
            Client = client;
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Clock = () => Now, Sound = Sounds.Add, Places = Kept };
            Local = new(Desk, client);
            Local.Restore(true, 1, 0);
        }

        public EnbUiPoint Pointer => Desk.Pointer;
        public bool Put(ushort key, ushort flags = 0)
        {
            bool taken = EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y });
            NextModernChatTests.NoFault();
            return taken;
        }

        public void Dispose()
        {
            Local.Leave();
            Desk.Dispose();
            Stage?.Dispose();
        }

        /// <summary>These are there now, for both, and both look again.</summary>
        public void Put(params Thing[] things)
        {
            var before = _things;
            _things = things;
            foreach (var old in before)
                if (Client.FindClientObjectByObjectId(old.Id) is not null) Client.RemoveGameObject(old.Id);
            Stage!.Panel.Cockpit.ShownTarget = null;
            foreach (var thing in things)
            {
                var obj = Stage!.Panel.Add(thing.Id, thing.Type);
                EnbPositionState.Delete(obj.PositionState);
                var update = new EnbSimplePositionalData { Time = Client.FrameTime, Position = new(thing.X, 0, 0), Orientation = Quaternion.Identity, Velocity = new(thing.Speed, 0, 0) };
                obj.PositionState = EnbSimplePositionState.New(&update);
                bool named = thing.Name.Length > 0 && obj.FindAuxDataTextForTests() != null;
                Assert.True(named || thing.Name.Length == 0, $"type {thing.Type:X} has no name");
                if (named) NextOwnWorld.Name(obj, thing.Name);
                if (thing.Type < 2) NextOwnWorld.Set(&((EnbShipAuxData*)obj.AuxDataTree)->CombatLevel, thing.Level);
                if (thing.Tech > 0) SetTech(obj, thing.Tech);
                if (thing.Beacon) SetBeacon(obj);
                obj.SetRelationship(new() { Reaction = thing.Reaction, IsAttacking = thing.Attacks ? (byte)1 : (byte)0 });
                if (thing.Signature is { } signature) EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), signature, 0, 1, 0);
                if (thing.Target) Stage!.Panel.Cockpit.ShownTarget = obj;
            }
            NextOwnWorld.Set(&((EnbShipAuxData*)Client.GetPlayerObject()!.AuxDataTree)->CurrentStats.ScanRange, Range ?? 777777);
            if (Range is null) ((EnbShipAuxData*)Client.GetPlayerObject()!.AuxDataTree)->CurrentStats.ScanRange.Property.State = 0;
            Look();
        }

        /// <summary>Both read what is there.</summary>
        public void Look()
        {
            uint? target = _things.FirstOrDefault(t => t.Target)?.Id;
            Now += 250;
            Pass();
        }

        private static void SetTech(EnbClientGameObject obj, int level)
        {
            EnbAuxDataName name = default;
            name.Construct(EnbAuxDataNames.TechLevel);
            var value = EnbAuxDataTrees.FindValue<int>(obj.AuxDataTree, &name);
            Assert.True(value != null);
            NextOwnWorld.Set(value, level);
        }

        private static void SetBeacon(EnbClientGameObject obj)
        {
            ((EnbShipAuxData*)obj.AuxDataTree)->IsRescueBeaconActive.Value = 1;
            ((EnbShipAuxData*)obj.AuxDataTree)->IsRescueBeaconActive.Property.State = 1;
            Assert.True(obj.IsRescueBeaconActive());
        }

        public void Pass()
        {
            for (int i = 0; i < 2; i++)
            {
                Local.Follow();
                EnbOwnInterface.Draw(null!);
            }
            NextModernChatTests.NoFault();
        }

        private static bool Blinks(EnbInterfaceTextElement element) => element.Texture.Width == 1 && element.Texture.Pixels.Span[0].A == 70;

        public void Same(string what)
        {
            Assert.True(Local.IsOpen, what);
            var own = Local.Elements.OfType<EnbOwnFrame>().ToList();
            NextFixed.Window(what, Local);
            NextFixed.Is(own.Count);
            var here = Local.Elements.OfType<EnbInterfaceTextElement>().Where(static e => e.Opacity != 0 && !Blinks(e)).ToList();
            NextFixed.Is(here.Count);
            foreach (var hit in Local.Hits)
            {
                NextFixed.Is(hit.Bounds);
            }
            Compared += here.Count;
        }

        public void Point(EnbUiPoint at)
        {
            (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
            Pass();
        }

        /// <summary>The mouse goes onto that place, and both find the same there.</summary>
        public void Over(int part, int index = 0)
        {
            var hit = Local.Hits.Single(h => h.Part == part && h.Index == index);
            Point(new(1, 1));
            // What the kinds lie on is only seen above and below them, and the ground of the list below the last row.
            Point(part switch { EnbOwnLocal.KindsGround => new(hit.Bounds.Center.X, hit.Bounds.Y + 1), EnbOwnLocal.Ground => new(hit.Bounds.Center.X, hit.Bounds.Bottom - 2), EnbOwnWindow.Body => new(hit.Bounds.X + 3, hit.Bounds.Y + 3), _ => hit.Bounds.Center });
            NextFixed.Is((Local.Hover.Part, Local.Hover.Index));
        }

        public void Click(int part, int index = 0, bool right = false)
        {
            Over(part, index);
            Assert.Equal((part, index), (Local.Hover.Part, Local.Hover.Index));
            ushort key = (ushort)(right ? 2 : 1);
            Assert.True(Put(key));
            Assert.True(Put(key, 0x1000));
            Pass();
        }

        /// <summary>What the earlier client's menu has is in Next's, and this one of it is chosen in both.</summary>
        public void Choose(string label)
        {
            var menu = Desk.Menu;
            Assert.True(menu.IsOpen);
            var entries = menu.Entries.ToList();
            NextFixed.Is(entries.Select(e => e.Label));
            Assert.Contains(menu.Shown, _ => true);
            Point(entries.Single(e => e.Label == label).Bounds.Center);
            Assert.True(Put(1));
            Assert.True(Put(1, 0x1000));
            if (menu.IsOpen) menu.Close();
            Pass();
        }

        /// <summary>The background behind the gear: the mouse takes the slider in its middle and lets go far below it.</summary>
        public void Slide(double to)
        {
            Click(EnbOwnWindow.Gear);
            var track = Desk.Menu.TrackOf("Background")!.Value;
            Point(track.Center);
            Assert.True(Put(1));
            Pass();
            Assert.Equal(.5, Local.Opacity);
            Point(new(track.X + track.Width * to, track.Bottom + 90));
            Assert.Equal(to, Local.Opacity, 6);
            Assert.True(Put(1, 0x1000));
            Desk.Menu.Close();
            Pass();
        }

        public void Type(string text)
        {
            foreach (char letter in text)
            {
                Assert.True(Put(char.ToUpperInvariant(letter)));
                Assert.True(Put(char.ToUpperInvariant(letter), 0x1000));
            }
            Pass();
        }

        public void Wheel(int by)
        {
            Assert.True(Put((ushort)(by > 0 ? 0x101 : 0x102)));
            Pass();
        }
    }

    /// <summary>Next's preferences.</summary>
    private sealed class Places : IEnbOwnPlaces
    {
        public readonly Dictionary<string, EnbUiPoint> At = [], Size = [];
        public EnbUiPoint? PlaceOf(string window) => At.TryGetValue(window, out var at) ? at : null;
        public EnbUiPoint? SizeOf(string window) => Size.TryGetValue(window, out var size) ? size : null;
        public void Moved(string window, EnbUiPoint at) => At[window] = at;
        public void Resized(string window, EnbUiPoint size) => Size[window] = size;
    }

    private static void With(string folder, double scale, Action<Pair> body) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, folder, scale);
        body(both);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheObjectsRoundTheShipAreAsToday(double scale) => With(_folder, scale, both =>
    {
        both.Put();
        both.Same("nothing");
        both.Put(s_things);
        both.Same("all");
        Assert.Equal(12, both.Local.Rows.Count); // not the corpse and the gate that are too far
        foreach (var hit in both.Local.Hits.ToArray())
        {
            both.Over(hit.Part, hit.Index);
            both.Same($"over {hit.Part}/{hit.Index}");
        }
        both.Put([.. s_things.Select(t => t.Id == 25 ? t with { Target = true } : t)]);
        both.Same("a target that is far");
        Assert.Equal(13, both.Local.Rows.Count);
        both.Put([.. s_things.Select(t => t.Id == 31 ? t with { Target = true } : t)]);
        both.Same("a target out of range");
        Assert.True(both.Compared > 500, both.Compared.ToString());
    });

    /// <summary>Each click, what is typed, the wheel and the menus, one after the other: the same picture behind each.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickDoesWhatItDoesToday() => With(_folder, 1.25, both =>
    {
        both.Put(s_things);
        var (columns, opacities) = (new List<int>(), new List<double>());
        (both.Local.ColumnsChanged, both.Local.OpacityChanged) = (columns.Add, opacities.Add);
        void Do(string what, int part, int index = 0)
        {
            both.Sounds.Clear();
            both.Click(part, index);
            both.Same(what);
            NextFixed.Is((what, string.Join(' ', both.Sounds)));
        }

        foreach (int part in (int[])[EnbOwnLocal.ByDistance, EnbOwnLocal.ByName, EnbOwnLocal.ByName, EnbOwnLocal.ByDistance]) Do("sorted by " + part, part);
        // The kinds, several at once; the list stays open for the next one.
        Do("the kinds", EnbOwnLocal.Kinds);
        for (int i = 0; i < 7; i++)
        {
            both.Over(EnbOwnLocal.Kind, i);
            both.Same("over the kind " + i);
        }
        for (int i = 1; i < 7; i++) Do("with the kind " + i, EnbOwnLocal.Kind, i);
        for (int i = 1; i < 6; i++) Do("without the kind " + i, EnbOwnLocal.Kind, i);
        Do("beside the kinds", EnbOwnLocal.KindsGround);
        Do("everything", EnbOwnLocal.Kind, 0);
        Do("the kinds again", EnbOwnLocal.Kinds);
        Do("a row closes them", EnbOwnLocal.Row, 9);
        Do("the kinds once more", EnbOwnLocal.Kinds);
        Do("and shut", EnbOwnLocal.Kinds);
        Do("the kinds for the last time", EnbOwnLocal.Kinds);
        Do("the frame closes them", EnbOwnWindow.Body);
        // What is searched for.
        both.Click(EnbOwnWindow.Line);
        both.Type("a");
        both.Same("a");
        both.Type("re");
        both.Same("are");
        Assert.Empty(both.Local.Rows);
        both.Click(EnbOwnWindow.ClearLine);
        both.Pass();
        Assert.Equal(("", true), (both.Local.Search.Text, both.Local.Search.IsTyping));
        Assert.NotEmpty(both.Local.Rows);
        both.Type("are");
        both.Put(0x1B);
        both.Put(0x1B, 0x1000);
        Assert.Equal((true, "", false), (both.Local.IsOpen, both.Local.Search.Text, both.Local.Search.IsTyping));
        both.Pass();
        both.Same("nothing is searched for");
        // Next's columns, and the ground that can be seen through.
        foreach (string label in (string[])["Show speed", "Show your damage per second", "Show their damage per second", "Show your total damage", "Show their total damage"])
        {
            both.Click(EnbOwnLocal.Ground, 0, true);
            both.Choose(label);
            both.Same(label);
        }
        both.Put([.. s_things.Select(t => t.Id == 32 ? t with { X = 740 } : t)]); // two that are as far and as fast are in no order
        Do("by the speed", EnbOwnLocal.Column, 0);
        Do("the slowest first", EnbOwnLocal.Column, 0);
        Do("by a damage", EnbOwnLocal.Column, 3);
        Do("by the distance again", EnbOwnLocal.ByDistance);
        Do("by the damage again", EnbOwnLocal.Column, 3);
        Do("the least first", EnbOwnLocal.Column, 3);
        both.Click(EnbOwnLocal.ByName, 0, true);
        both.Choose("Hide your total damage"); // it was sorted by that
        both.Same("without the column");
        // The same columns behind the gear.
        both.Click(EnbOwnWindow.Gear);
        Assert.Equal(["Background", "Use for all windows", "Columns", "Hide speed", "Hide your damage per second", "Hide their damage per second", "Show your total damage", "Hide their total damage"], both.Desk.Menu.Entries.Select(static e => e.Label));
        both.Desk.Menu.Close();
        foreach (double solid in (double[])[.8, .07, 0, 1, .8])
        {
            both.Slide(solid);
            both.Same("solid by " + solid);
        }

        Do("the kinds over it", EnbOwnLocal.Kinds);
        both.Click(EnbOwnLocal.Exit, 0, true);
        Assert.DoesNotContain(both.Desk.Menu.Entries, static e => e.Label.StartsWith("Background", StringComparison.Ordinal));
        both.Desk.Menu.Close();
        both.Slide(1);
        both.Same("solid again");
        Assert.Equal((0b10111, 1d), (both.Local.ShownColumns, both.Local.Opacity));
        // Each choice goes into the preferences.
        Assert.Equal([1, 3, 7, 15, 31, 23], columns);
        Assert.Equal([.8, .07, 0, 1, .8, 1], opacities.Select(static o => Math.Round(o, 6))); // each once, not on the way
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsNowhereIsNotListed() => With(_folder, 1, both =>
    {
        // While the reach of the scanner is not known a point is seen within its own, and a corpse is never too far.
        both.Range = null;
        both.Put([.. s_things, new Thing(40, 0xB, 1500, "Buoy", "Shun", Signature: 1000), new Thing(41, 0xB, 500, "Near buoy", "Shun", Signature: 1000)]);
        both.Same("without a range");
        Assert.Contains(both.Local.Rows, r => r.Id == 25);
        Assert.DoesNotContain(both.Local.Rows, r => r.Id == 40);
        both.Range = 10000;
        // The reach of the ship's scanner is added to its own.
        both.Put([.. s_things, new Thing(40, 0xB, 1500, "Buoy", "Shun", Signature: 1000)]);
        both.Same("within the scanner");
        Assert.Contains(both.Local.Rows, r => r.Id == 40);
        // Two that the ship stands in are as near.
        both.Put(new(50, 0, .5f, "Zeppelin", "Shun"), new(51, 0, 2f, "Anchor", "Shun"), new(52, 0, 1f, "Middle", "Shun"));
        both.Same("in the ship");
        Assert.Equal(["Anchor", "Middle", "Zeppelin"], both.Local.Rows.Select(r => r.Name));

        void Read()
        {
            both.Now += 250;
            both.Pass();
        }

        // What cannot be a target, what is at no place, and what is left out because it failed.
        both.Put(s_things[..4]);
        Assert.Equal(4, both.Local.Rows.Count);
        both.Stage!.Panel.Add(60, 0x1C);
        NextOwnWorld.Place(both.Client.FindClientObjectByObjectId(60)!, new(100, 0, 0));
        Read();
        Assert.Equal(4, both.Local.Rows.Count);
        var gone = both.Client.FindClientObjectByObjectId(20)!;
        NextOwnWorld.Place(gone, new(0, float.NaN, 0));
        Read();
        Assert.Equal(3, both.Local.Rows.Count);
        NextOwnWorld.Place(gone, new(100, 0, 0));
        Read();
        Assert.Equal(4, both.Local.Rows.Count);
        gone.Fault = new();
        gone.Fault.Add(EnbObjectFaults.Step, new InvalidOperationException());
        Assert.True(gone.IsLeftOut);
        Read();
        Assert.Equal(3, both.Local.Rows.Count);
        // Another name of the same length.
        var other = both.Client.FindClientObjectByObjectId(21)!;
        NextOwnWorld.Name(other, "Abandoned Hauler");
        Read();
        Assert.Contains(both.Local.Rows, r => r.Name == "Abandoned Hauler");
    });

    /// <summary>The colours of players: in the group, in PvP, any other; and as long as the server has not said who is in the group, retail's questions about it are not asked, for each would be reported.</summary>
    [Fact]
    public void ThePlayersHaveTheirColours()
    {
        using var world = new NextOwnWorld();
        EnbPlayerRelationship.Forget();
        string[] kinds = ["Neutral", "Attacking", "Group", "PVPAttackable", "Player", "KOS", "Shun", "Friendly", "Adore"];
        EnbPlayerRelationship.LoadGutterColours(new EnbIniTestDocs.TextFiles(string.Concat(kinds.Select((kind, i) => $"[{kind}]\r\n" + string.Concat(((string[])["Target", "Mouse", "NotTarget", "JumpStart"]).Select((pair, k) => $"{pair}1={.1f * i + .02f * k},0,0\r\n{pair}2=0,0,1\r\n"))))), "gutter_color.ini");
        var other = world.AddObject(70, 1, new Vector3(100, 0, 0), "Ann");
        var contacts = new EnbOwnContacts(world.Client);
        string Kind()
        {
            contacts.Read();
            float value = contacts[0].Colour.R * 10;
            return kinds[(int)Math.Floor(value + .01f)] + (value % 1 > .5f ? "*" : "");
        }

        int reports = 0;
        EnbRetailReport.DiagnosticManager = (_, _, _, _, _, _) => reports++;
        Assert.Equal((1, "Player"), (contacts.Count + 1, Kind()));
        other.SetRelationship(new() { IsAttacking = 1 });
        Assert.Equal(("Player", true), (Kind(), contacts[0].Attacking));
        EnbShipAuxData* me = (EnbShipAuxData*)world.Client.GetPlayerObject()!.AuxDataTree, she = (EnbShipAuxData*)other.AuxDataTree;
        me->IsInPVP.Value = she->IsInPVP.Value = 1;
        me->IsInPVP.Property.State = she->IsInPVP.Property.State = 1;
        Assert.Equal("PVPAttackable", Kind());
        world.Group->Object.Property.State = 0;
        Assert.Equal(("PVPAttackable", 0), (Kind(), reports));
        world.Group->Object.Property.State = 1;
        NextOwnWorld.Set(&((EnbGroupMemberAuxData*)*world.Group->Members.Begin)->GameID, 70);
        Assert.Equal("Group", Kind());
        world.Group->Object.Property.State = 0;
        me->IsInPVP.Value = 0;
        Assert.Equal(("Player", 0), (Kind(), reports));
        she->IsRescueBeaconActive.Value = 1;
        she->IsRescueBeaconActive.Property.State = 1;
        Assert.Equal("Player*", Kind());
    }

    [Fact]
    public void EachTypeIsOfTheKindOfToday()
    {
        for (int type = 0; type < 256; type++) NextFixed.Is((type, EnbOwnLocal.KindOf(new() { Type = (byte)type })));
        Assert.Equal(5, EnbOwnLocal.KindOf(new() { Type = 0, Navigation = true })); // whatever has navigation data
    }

    /// <summary>More of them than there are rows: the wheel, the slider, and what is shown when some go.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALongListIsTurned() => With(_folder, 1, both =>
    {
        var many = Enumerable.Range(0, 40).Select(i => new Thing((uint)(100 + i), EnbOwnContact.Corpse, 200 + 37 * i, "Ship " + i)).ToArray();
        both.Put(many);
        both.Same("many");
        Assert.Single(both.Local.Bars);
        both.Over(EnbOwnLocal.Row, 3);
        foreach (int by in (int[])[-1, -1, -1, 1, -1, -1, -1, -1, -1, -1, -1, -1])
        {
            both.Wheel(by);
            both.Same("the wheel");
        }
        Assert.Equal(26, both.Local.First);
        both.Put(many[..20]);
        both.Same("fewer");
        both.Put(many);
        // A click means what was seen in the row, wherever the list stands.
        both.Click(EnbOwnLocal.Row, 2);
        Assert.Equal((uint)(100 + both.Local.First + 2), both.Local.Errand.Id);
        both.Local.Errand.Forget();
        both.Over(EnbOwnLocal.Kinds);
        int first = both.Local.First;
        Assert.True(both.Put(0x102));
        both.Pass();
        Assert.Equal(first, both.Local.First); // over the kinds it turns nothing
        // Another order begins at the first, and so does what is searched for.
        Assert.True(first > 0);
        both.Click(EnbOwnLocal.ByName);
        both.Same("by the name");
        Assert.Equal(0, both.Local.First);
        both.Over(EnbOwnLocal.Row, 3);
        both.Wheel(-1);
        Assert.Equal(3, both.Local.First);
        both.Click(EnbOwnWindow.Line);
        both.Type("ship");
        both.Same("searched");
        Assert.Equal((0, 40), (both.Local.First, both.Local.Rows.Count));
    });

    /// <summary>Its corner goes with the mouse, also when Edit mode has moved the window and made it larger.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItsCornerGoesWithTheMouseWhereverTheWindowIsPut() => With(_folder, 1, both =>
    {
        both.Put(s_things);
        both.Kept.At["Local"] = new(.1, .1); // where there is room at its right
        both.Local.PlacesChanged();
        EnbUiPlacement place = new(.05, 0, 1.5);
        NextModernSame.Put(both.Desk, Path.Combine(_folder, "layouts"), EnbUiGroup.ModernLocal, place);
        both.Pass();
        var before = both.Local.Bounds;
        var from = place.Apply(both.Local.Hits.Single(static h => h.Part == EnbOwnLocal.Sizing).Bounds.Center, both.Desk.Size);
        both.Point(from);
        Assert.Equal(EnbOwnLocal.Sizing, both.Local.Hover.Part);
        Assert.True(both.Put(1));
        both.Point(new(from.X + 60, from.Y));
        Assert.True(both.Put(1, 0x1000));
        both.Pass();
        Assert.Equal(before.Width + 40, both.Local.Bounds.Width, 0);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPlaceAndSizeAreKept() => With(_folder, 1.5, both =>
    {
        both.Put(s_things);
        both.Same("where it begins");
        var before = both.Local.Bounds;
        void Drag(int part, double x, double y)
        {
            var from = both.Local.Hits.Single(h => h.Part == part).Bounds.Center;
            both.Point(new(1, 1));
            both.Point(from);
            Assert.Equal(part, both.Local.Hover.Part);
            Assert.True(both.Put(1));
            both.Point(new(from.X + x / 2, from.Y + y / 2));
            both.Point(new(from.X + x, from.Y + y));
            Assert.True(both.Put(1, 0x1000));
            both.Pass();
        }
        void Resize(double x, double y)
        {
            Drag(EnbOwnLocal.Sizing, x, y);
            both.Point(new(1, 1));
            both.Same($"larger by {x} {y}");
            var now = both.Kept.At["Local"];
        }

        Resize(-30, 45);
        Assert.Equal((before.X, before.Y), (both.Local.Bounds.X, both.Local.Bounds.Y));
        Resize(-900, -900);
        Assert.Equal(new EnbUiPoint(280, 5), both.Kept.Size["Local"]);
        // By its ground it goes to another place.
        var ground = both.Local.Bounds;
        both.Point(new(1, 1));
        both.Point(new(ground.X + 4, ground.Y + 4));
        Assert.True(both.Put(1));
        both.Point(new(ground.X - 200, ground.Y + 60));
        Assert.True(both.Put(1, 0x1000));
        both.Pass();
        both.Point(new(1, 1));
        both.Same("elsewhere");
        Assert.True(Math.Abs(both.Local.Bounds.X - (ground.X - 204)) < 1);
        Resize(4000, 4000);                          // no farther than the screen
        Assert.True(both.Local.Bounds.Right <= both.Desk.Size.Width && both.Local.Bounds.Bottom <= both.Desk.Size.Height);
        // The other button sizes nothing; its click is for the menu.
        var size = both.Kept.Size["Local"];
        var corner = both.Local.Hits.Single(h => h.Part == EnbOwnLocal.Sizing).Bounds.Center;
        both.Point(new(1, 1));
        both.Point(corner);
        Assert.True(both.Put(2));
        both.Point(new(corner.X - 100, corner.Y - 100));
        both.Point(corner);
        Assert.True(both.Put(2, 0x1000));
        both.Pass();
        Assert.Equal(size, both.Kept.Size["Local"]);
        if (both.Desk.Menu.IsOpen) both.Desk.Menu.Close();
        both.Click(EnbOwnLocal.Sizing, 0, true);
        Assert.True(both.Desk.Menu.IsOpen);
        both.Desk.Menu.Close();
        both.Pass();
        both.Same("the menu at the corner");
        // Nor does the button that moves nothing, behind one that did.
        both.Point(new(1, 1));
        both.Point(new(both.Local.Bounds.X + 4, both.Local.Bounds.Y + 4));
        Assert.True(both.Put(1));
        Assert.True(both.Put(1, 0x1000));
        both.Pass();
        Assert.Equal(size, both.Kept.Size["Local"]);
        // The next one begins there.
        var other = new EnbOwnLocal(both.Desk, both.Client);
        other.Restore(true, 1, 0);
        other.Follow();
        EnbOwnInterface.Draw(null!);
        Assert.Equal(both.Local.Bounds, other.Bounds);
        other.Leave();
    });

    /// <summary>What the player and the objects have done to each other.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheDamageIsAsToday() => With(_folder, 1, both =>
    {
        long now = Environment.TickCount64; // counts from the start of Windows: a hit from before it would be none. And no rate changes its text within half a second.
        EnbCombatHit Hit(long sequence, uint from, uint to, float damage, long ago, int type = 1)
        {
            object hit = Activator.CreateInstance(typeof(EnbCombatHit))!;
            foreach (var (name, value) in new (string, object)[] { ("Sequence", sequence), ("Source", from), ("Victim", to), ("Local", 9u), ("Damage", damage), ("Time", now - ago), ("Type", type) })
                typeof(EnbCombatHit).GetField($"<{name}>k__BackingField", Own)!.SetValue(hit, Convert.ChangeType(value, typeof(EnbCombatHit).GetProperty(name)!.PropertyType, System.Globalization.CultureInfo.InvariantCulture));
            return (EnbCombatHit)hit;
        }

        EnbLocalCombatLedger Ledger(int pause)
        {
            var ledger = new EnbLocalCombatLedger { PauseSeconds = pause };
            ledger.Accept(new(new Guid(1, 2, 3, new byte[8]), [Hit(1, 9, 20, 880, 200000), Hit(2, 20, 9, 1200, 200000), Hit(3, 9, 22, 246912, 200000), Hit(4, 9, 20, 9000, 100000), Hit(5, 29, 9, 7, 180000), Hit(6, 9, 77, 5, 180000), Hit(7, 29, 9, 7, 175000)], 7, false));
            return ledger;
        }

        both.Local.Combat = Ledger(4000);
        both.Local.Restore(true, 1, 0b11111);
        // Two that are as far are in no order by a damage they have none of.
        both.Put([.. s_things.Select(t => t.Id == 32 ? t with { X = 740 } : t)]);
        both.Same("the damage");
        Assert.Equal(3, both.Local.Combat!.Count);   // 77 is not here any more
        for (int column = 1; column < 5; column++)
        {
            both.Click(EnbOwnLocal.Column, column);
            both.Same("by the column " + column);
            both.Click(EnbOwnLocal.Column, column);
            both.Same("the least first by " + column);
        }
        Assert.True(both.Local.Elements.OfType<EnbInterfaceTextElement>().Count() > 14 * 5);
        // The fights are over long ago, but for the one with who attacks.
        both.Local.Combat = Ledger(10);
        both.Look();
        both.Same("one fight");
        Assert.True(both.Local.Combat.TryRead(29, Environment.TickCount64, out var fight) && fight.Fighting);
        Assert.True(both.Local.Combat.TryRead(20, Environment.TickCount64, out fight) && !fight.Fighting);
        // The column it is sorted by is not shown any more, for the choices were read again.
        both.Click(EnbOwnLocal.Column, 0);
        both.Local.Restore(true, 1, 0);
        both.Look();
        both.Same("without columns");
    });

    /// <summary>Who attacks lights up every other moment, without a new layout; and quiet frames make nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoAttacksBlinksAndAQuietFrameMakesNothing() => With(_folder, 1, both =>
    {
        both.Local.Restore(true, 1, 1);
        both.Put(s_things);
        int row = both.Local.Rows.ToList().FindIndex(r => r.Id == 29);
        EnbInterfaceTextElement[] Lights() => [.. both.Local.Elements.OfType<EnbInterfaceTextElement>().Where(e => e.Texture.Width == 1 && e.Texture.Pixels.Span[0].A == 70)];
        var lights = Lights();
        Assert.Equal(12, lights.Length);
        both.Now = 450 * 10;
        both.Pass();
        lights = Lights();
        Assert.Equal((1f, 1f), (lights[row].Opacity, lights.Sum(l => l.Opacity)));
        both.Now += 449;
        both.Pass();
        Assert.Equal(1f, Lights().Sum(l => l.Opacity));
        both.Now += 1;
        both.Pass();
        Assert.Equal(0f, Lights().Sum(l => l.Opacity));
        // The mouse stays on the row of the attacker, and the list is read again several times a second.
        both.Point(new(1, 1));
        both.Over(EnbOwnLocal.Row, row);
        Assert.Contains("\nAttacking\nClick to target\n", both.Local.Tip);
        for (int i = 0; i < 400; i++)
        {
            both.Now += 16;
            both.Local.Follow();
            EnbOwnInterface.Draw(null!);
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++)
        {
            both.Now += 16;
            both.Local.Follow();
            EnbOwnInterface.Draw(null!);
        }
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        NextModernChatTests.NoFault();
    });

    /// <summary>The player wants it: it comes back by itself; and only the player's closing ends that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItComesBackUntilThePlayerClosesIt() => With(_folder, 1, both =>
    {
        var wanted = new List<bool>();
        both.Local.WantedChanged = wanted.Add;
        both.Put(s_things);
        Assert.True(both.Local.IsOpen);
        both.Local.Errand.Begin(24, false);
        both.Client.IsLoading = true;                // a jump
        both.Pass();
        Assert.Equal((false, true, 0u), (both.Local.IsOpen, both.Local.Wanted, both.Local.Errand.Id));
        both.Client.IsLoading = false;
        both.Pass();
        Assert.True(both.Local.IsOpen);
        both.Sounds.Clear();
        both.Click(EnbOwnLocal.Exit);
        both.Pass();
        Assert.Equal((false, false, "TextClick01.wav"), (both.Local.IsOpen, both.Local.Wanted, Assert.Single(both.Sounds)));
        both.Local.Toggle();
        both.Pass();
        Assert.True(both.Local.IsOpen);
        // Escape closes it, unless the player has said that it stays.
        both.Local.StaysWithEscape = true;
        Assert.False(both.Put(0x1B));
        Assert.True(both.Local.IsOpen);
        both.Local.StaysWithEscape = false;
        Assert.True(both.Put(0x1B));
        both.Pass();
        Assert.False(both.Local.IsOpen);
        both.Local.Toggle();
        both.Local.Toggle();
        both.Pass();
        Assert.False(both.Local.IsOpen);
        Assert.Equal([false, true, false, true, false], wanted);
        Assert.Equal(["TextClick01.wav", "TextClick03.wav", "TextClick03.wav", "TextClick03.wav"], both.Sounds);
    });

    /// <summary>The chat of the Modern UI brings it, so the client's own frame opens it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheChatBringsIt() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new NextModernChatTests.Stage(rig, Path.Combine(_folder, "tabs.json"), 1);
        stage.Panel.Client.IsLoading = false;
        NextOwnWorld.Place(stage.Panel.Add(9, 1), Vector3.Zero);
        stage.Chat.Local.Restore(true, 1, 0);
        void Frame()
        {
            EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
        }

        Frame();
        Assert.False(stage.Chat.Local.IsOpen);
        stage.Chat.Open();
        Frame();
        Assert.True(stage.Chat.Local.IsOpen);
        stage.Chat.Close();
        Assert.Equal((false, true), (stage.Chat.Local.IsOpen, stage.Chat.Local.Wanted));
        stage.Chat.Open();
        Frame();
        Assert.True(stage.Chat.Local.IsOpen);
    });

    /// <summary>The list is put in order again while a button is held: the click means what lay there when it went down, or nothing. And the wheel goes by itself too when it comes twice in a frame.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickMeansWhatWasPressed() => With(_folder, 1, both =>
    {
        both.Put(s_things);
        int row = both.Local.Rows.ToList().FindIndex(r => r.Id == 24);
        void Held(ushort button, Action meanwhile)
        {
            both.Over(EnbOwnLocal.Row, row);
            Assert.True(both.Put(button));
            meanwhile();
            both.Now += 250;
            both.Pass();
            Assert.True(both.Put(button, 0x1000));
            both.Pass();
        }

        var corpse = both.Client.FindClientObjectByObjectId(24)!;
        void Move(float x) => NextOwnWorld.Place(corpse, new(x, 0, 0));
        Held(1, () => { });
        Assert.Equal(24u, both.Local.Errand.Id);
        both.Local.Errand.Forget();
        both.Client.Targeting12A4!.IsPending10 = false;
        Held(1, () => Move(3000));
        Assert.NotEqual(24u, both.Local.Rows[row].Id);
        Assert.Equal((0u, false), (both.Local.Errand.Id, both.Client.Targeting12A4.IsPending10));
        Held(2, () => Move(400));
        Assert.False(both.Desk.Menu.IsOpen);
        Held(2, () => { });
        Assert.True(both.Desk.Menu.IsOpen);
        both.Desk.Menu.Close();
        // The last rows go while the button is held.
        row = both.Local.Rows.Count - 1;
        Held(1, () => both.Client.RemoveGameObject(both.Local.Rows[row].Id));
        Assert.False(both.Client.Targeting12A4.IsPending10);

        both.Put([.. Enumerable.Range(0, 40).Select(i => new Thing((uint)(100 + i), 0, 200 + 37 * i, "Ship " + i, "Shun"))]);
        both.Over(EnbOwnLocal.Row, 3);
        Assert.True(both.Put(0x101));                // up, where nothing is above
        Assert.True(both.Put(0x102));
        both.Pass();
        Assert.Equal(3, both.Local.First);
        for (int i = 0; i < 20; i++) Assert.True(both.Put(0x102));
        Assert.True(both.Put(0x101));
        both.Pass();
        Assert.Equal(26 - 3, both.Local.First);
    });

    /// <summary>In a station it has a place and a size of its own, and begins at the first again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void SpaceAndAStationHaveTheirOwnPlaces() => With(_folder, 1, both =>
    {
        EnbUiPoint at = new(.5, .1), there = new(.1, .2), size = new(400, 6), other = new(300, 8);
        (both.Kept.At["Local"], both.Kept.At["LocalStation"], both.Kept.Size["Local"], both.Kept.Size["LocalStation"]) = (at, there, size, other);
        both.Put(s_things);
        both.Same("in space");
        both.Over(EnbOwnLocal.Row, 2);
        both.Wheel(-1);
        both.Click(EnbOwnLocal.Kinds);
        Assert.Equal(3, both.Local.First);
        // A press on the corner alone leaves the place as the player left it.
        both.Over(EnbOwnLocal.Sizing);
        Assert.True(both.Put(1));
        Assert.True(both.Put(1, 0x1000));
        both.Pass();
        Assert.Equal(at, both.Kept.At["Local"]);
        void Dock(bool on)
        {
            both.Stage!.Panel.Dock(on);
            Assert.Equal(on, both.Client.IsInAvatarPresentation);
            both.Now += 250;
            both.Pass();
        }

        Dock(true);
        both.Same("nobody is there");
        Assert.Equal(0, both.Local.First);
        Dock(false);
        both.Look();
        both.Same("in space again");
    });

    // ---- in a station

    /// <summary>In a whole station of the ported client: who and what is there, in its words and colours.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InAStationItListsTheRooms()
    {
        using var around = new EnbSClientSequenceTests();
        EnbStationRoomTests.With((rig, client) =>
        {
            EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
            EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
            EnbStationTestWorld.Dock(client);
            // The server's 2 is the bazaar.
            EnbStationRoomTests.TellAll(client, 0, [], [(1, 0, 3), (2, 1, 0), (2, 2, 9)], [new(1, 0, 20, 0, "Megan", "Megan", ""), new(2, 3, 4, 0, "Fine Weapons", "A", "B"), new(3, 1, -1, 1, "abel", "Abel", ""), new(0, 2, 3, 2, "Patrol", "C", ""), new(3, 5, -1, 0, " ", "", "")]);
            EnbStationRoomTests.Run(client, rig, 1);
            EnbStationRoomTests.Enter(rig, client, 1);
            EnbStationTestWorld.Packet(client, 0x9E, new EnbPacketTestFrame().Int(77).Float(0.5f, 10f, 20f, 3f).Int(1, 1));
            EnbStationRoomTests.Run(client, rig, 1);
            using var both = new Pair(rig, _folder, 1, client);
            void Tell(uint here, bool loric)
            {
                both.Now += 250;
                both.Pass();
            }

            // The columns are those of space.
            both.Local.Restore(true, 1, 0b11111);
            Tell(1, true);
            both.Same("on the main deck");
            Assert.Equal((7, "LocalStation"), (both.Local.StationRows.Count, both.Local.Name));
            foreach (var hit in both.Local.Hits.ToArray())
            {
                both.Over(hit.Part, hit.Index);
                both.Same($"over {hit.Part}/{hit.Index}");
            }
            foreach (int part in (int[])[EnbOwnLocal.ByName, EnbOwnLocal.ByName, EnbOwnLocal.ByDistance, EnbOwnLocal.ByDistance, EnbOwnLocal.ByDistance])
            {
                both.Click(part);
                both.Same("sorted by " + part);
            }
            both.Click(EnbOwnLocal.Kinds);
            for (int i = 1; i < 5; i++)
            {
                both.Click(EnbOwnLocal.Kind, i);
                both.Same("with the kind " + i);
            }
            both.Click(EnbOwnLocal.Kind, 0);
            both.Same("everything");
            // A click walks there; nothing else is asked for.
            var walks = new List<string>();
            both.Local.Walk = to => walks.Add($"{to.Name} {to.Room} {to.InRoom}");
            for (int i = 0; i < 7; i++) both.Click(EnbOwnLocal.Row, i);
            Assert.Equal(7, walks.Count);
            NextFixed.Is((object)walks);
            both.Click(EnbOwnLocal.Row, 0, true);
            Assert.False(both.Desk.Menu.IsOpen); // there are no columns in a station
            both.Slide(.8);
            both.Same("seen through");
            // Its size and place there are its own.
            Assert.Empty(both.Kept.At);

            // Somebody else stands in the row when the button goes up.
            both.Local.Walk = to => walks.Add(to.Name);
            walks.Clear();
            both.Over(EnbOwnLocal.Row, 0);
            Assert.True(both.Put(1));
            both.Local.Search.Editor.Text = both.Local.StationRows[1].Name;
            both.Local.Dirty();
            both.Pass();
            Assert.True(both.Put(1, 0x1000));
            both.Pass();
            Assert.Empty(walks);
            both.Local.Search.Editor.Text = "";
            both.Local.Dirty();
            both.Pass();

            // Another room: nobody of this one is seen any more.
            EnbStationRoomTests.Enter(rig, client, 0);
            Tell(0, false);
            both.Same("in the hangar");
            Assert.Equal(6, both.Local.StationRows.Count);
            both.Now += 250;
            both.Pass();
            var elements = both.Local.Elements.ToArray();
            both.Now += 250;
            both.Pass();
            Assert.Equal(elements, both.Local.Elements);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++)
            {
                both.Now += 16;
                both.Local.Follow();
                EnbOwnInterface.Draw(null!);
            }
            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());

            // The wheel comes before the click in one frame: it walks to whom the player saw there.
            var corner = both.Local.Hits.Single(static h => h.Part == EnbOwnLocal.Sizing).Bounds.Center;
            both.Over(EnbOwnLocal.Sizing);
            Assert.True(both.Put(1));
            both.Point(new(corner.X, corner.Y - 200));
            both.Point(new(corner.X, corner.Y - 2000));
            Assert.True(both.Put(1, 0x1000));
            both.Pass();
            Assert.Equal((5, 6, 0), (both.Local.Hits.Count(static h => h.Part == EnbOwnLocal.Row), both.Local.StationRows.Count, both.Local.First));
            both.Over(EnbOwnLocal.Row, 0);
            string seen = both.Local.StationRows[0].Name;
            Assert.True(both.Put(0x102));
            Assert.True(both.Put(1));
            Assert.True(both.Put(1, 0x1000));
            both.Pass();
            Assert.Equal((1, seen), (both.Local.First, Assert.Single(walks)));
        });
    }

    /// <summary>It says that something changed only when it did; and whoever stands in the place of somebody else has a name of his own.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AStationIsReadAnewOnlyWhenItChanged()
    {
        using var around = new EnbSClientSequenceTests();
        EnbStationRoomTests.With((rig, client) =>
        {
            EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
            EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
            EnbStationTestWorld.Dock(client);
            void Tell(params EnbStationRoomTests.Who[] people)
            {
                EnbStationRoomTests.TellAll(client, 0, [], [], people);
                EnbStationRoomTests.Run(client, rig, 1);
            }

            Tell();
            EnbStationRoomTests.Enter(rig, client, 1);
            var things = new EnbOwnStationThings(client);
            things.Read();
            Assert.Equal((false, 0), (things.Read(), things.Count));
            // The only one who is there comes and goes.
            EnbStationTestWorld.Packet(client, 0x9E, new EnbPacketTestFrame().Int(77).Float(0.5f, 10f, 20f, 3f).Int(1, 1));
            EnbStationRoomTests.Run(client, rig, 1);
            Assert.Equal((true, 1, "Loric"), (things.Read(), things.Count, things[0].Name));
            Assert.False(things.Read());
            EnbStationTestWorld.Packet(client, 0xA0, new EnbPacketTestFrame().Int(77, 0, 1));
            for (int i = 0; i < 200 && client.Room.OthersD4.Count > 0; i++)
            {
                rig.Pass(100);
                client.Room.StepLeavers();
            }
            Assert.Equal((true, 0), (things.Read(), things.Count));

            Tell(new EnbStationRoomTests.Who(0, 2, 3, 0, "Patrol", "C", ""), new(2, 2, 3, 0, "Trader", "C", ""));
            Assert.Equal((true, 2), (things.Read(), things.Count));
            Assert.False(things.Read());
            // The same people from another room of the player's.
            EnbStationRoomTests.Enter(rig, client, 2);
            Assert.True(things.Read());
            Assert.Equal([true, false], ((int[])[0, 1]).Select(i => things[i].InRoom).OrderDescending());
            Tell(new EnbStationRoomTests.Who(0, 2, 3, 0, "Sentry", "C", ""), new(2, 2, 3, 0, "Trader", "C", ""));
            Assert.True(things.Read());
            Assert.Equal(["Sentry", "Trader"], ((int[])[0, 1]).Select(i => things[i].Name).Order());
        });
    }

    // ---- what a click begins

    private static uint Verb(uint kind, uint why = 0) => kind | why;

    /// <summary>The target is asked for, the buttons of the scanner are pressed when the server has them on, each once; the packets are those of the client itself.</summary>
    [Fact]
    public void ALootWaitsForItsButton()
    {
        using var world = new NextOwnWorld();
        var corpse = world.AddObject(50, 0x19, new Vector3(100, 0, 0));
        var ship = world.AddObject(51, 0, new Vector3(200, 0, 0));
        uint now = 100000;
        var pressed = new List<uint>();
        world.Client.Pressed = pressed.Add;
        var errand = new EnbOwnErrand(world.Client) { Clock = () => now };
        errand.Target(51);
        string asked = Assert.Single(world.TakeSent());
        Assert.Equal((0u, null), (errand.Id, errand.StatusOf(51)));
        errand.Target(999);
        Assert.Empty(world.TakeSent());

        errand.Begin(50, false);
        string same = Assert.Single(world.TakeSent());
        Assert.Equal(asked.Length, same.Length);
        Assert.NotEqual(asked, same);
        Assert.Equal((50u, "Opening", null), (errand.Id, errand.StatusOf(50), errand.StatusOf(51)));
        // The verbs of the one before are not its own.
        world.Shown.ShownTarget = ship;
        world.Client.VerbsNow = [Verb(EnbVerbs.Loot)];
        errand.Step();
        Assert.Empty(pressed);
        world.Shown.ShownTarget = corpse;
        foreach (var (why, says) in new[] { (1u, "In a group"), (2u, "Too far"), (7u, "Unavailable") })
        {
            world.Client.VerbsNow = [Verb(EnbVerbs.Scan), Verb(EnbVerbs.Loot, why)];
            errand.Step();
            Assert.Equal((says, 0), (errand.StatusOf(50), pressed.Count));
        }
        world.Client.VerbsNow = [Verb(EnbVerbs.Loot)];
        errand.Step();
        errand.Step();
        Assert.Equal([EnbVerbs.Loot], pressed);
        Assert.Equal("Opening", errand.StatusOf(50));
        // Off and on again: once more.
        world.Client.VerbsNow = [Verb(EnbVerbs.Loot, 2)];
        errand.Step();
        world.Client.VerbsNow = [Verb(EnbVerbs.Loot)];
        errand.Step();
        Assert.Equal(2, pressed.Count);
        Assert.False(errand.WasOpened(50));
        world.Client.Hulk = 50;
        errand.Step();
        Assert.Equal((0u, true), (errand.Id, errand.WasOpened(50)));
        // Another one stays open for long: the first is known all the same.
        world.AddObject(52, 0x19, new Vector3(100, 0, 0));
        world.Client.Hulk = 52;
        for (int i = 0; i < 200; i++) errand.Step();
        Assert.True(errand.WasOpened(50) && errand.WasOpened(52));
        // It goes: a later one with its number is new.
        world.Client.Hulk = 0;
        world.Remove(50);
        now += 1999;
        errand.Step();
        Assert.True(errand.WasOpened(50));
        now += 1;
        errand.Step();
        Assert.False(errand.WasOpened(50));

        // Not longer than twenty seconds, and not when the player looks at something else.
        corpse = world.AddObject(50, 0x19, new Vector3(100, 0, 0));
        world.Client.VerbsNow = [];
        world.Shown.ShownTarget = ship;
        errand.Begin(50, false);
        now += 3000;
        errand.Step();
        Assert.Equal(50u, errand.Id);
        now += 1;
        errand.Step();
        Assert.Equal(0u, errand.Id);
        errand.Begin(50, false);
        world.Shown.ShownTarget = null;
        now += 20000;
        errand.Step();
        Assert.Equal(50u, errand.Id);
        now += 1;
        errand.Step();
        Assert.Equal(0u, errand.Id);
        errand.Begin(51, false);                    // no corpse: only the target
        Assert.Equal(0u, errand.Id);
    }

    [Fact]
    public void AnApproachFollowsOrWarps()
    {
        using var world = new NextOwnWorld();
        var ship = (EnbShipAuxData*)world.Client.GetPlayerObject()!.AuxDataTree;
        void Warp(int state, int available)
        {
            NextOwnWorld.Set(&ship->PrivateWarpState, state);
            NextOwnWorld.Set(&ship->WarpAvailable, available);
        }

        var rock = world.AddObject(60, 0x26, new Vector3(9000, 0, 0));
        var corpse = world.AddObject(61, 0x19, new Vector3(9000, 0, 0));
        uint now = 100000;
        var pressed = new List<uint>();
        world.Client.Pressed = pressed.Add;
        int warps = 0;
        bool? goes = null;
        world.Client.Warps = () =>
        {
            warps++;
            return goes;
        };
        var errand = new EnbOwnErrand(world.Client) { Clock = () => now };

        // Follow is there and on.
        errand.Begin(60, true);
        Assert.Equal("Approaching", errand.StatusOf(60));
        world.Shown.ShownTarget = rock;
        world.Client.VerbsNow = [Verb(EnbVerbs.Follow)];
        Assert.Equal("Approaching", errand.StatusOf(60));
        errand.Step();
        Assert.Equal((0u, EnbVerbs.Follow, 0), (errand.Id, Assert.Single(pressed), warps));

        // It is too far, and the ship cannot warp yet; then it can, once the server has named the target.
        Warp(0, 0);
        errand.Begin(60, true);
        world.Client.VerbsNow = [Verb(EnbVerbs.Follow, 2)];
        errand.Step();
        Assert.Equal(("Cannot warp yet", 0), (errand.StatusOf(60), warps));
        world.Client.VerbsNow = [Verb(EnbVerbs.Follow, 3)];
        Assert.Equal("Cannot follow", errand.StatusOf(60));
        world.Client.VerbsNow = [];
        Assert.Equal("Cannot warp yet", errand.StatusOf(60));
        Warp(0, 2);
        Assert.Equal("Approaching", errand.StatusOf(60));
        world.Client.VerbsNow = [Verb(EnbVerbs.Follow, 2)];
        Assert.Equal("Too far", errand.StatusOf(60));
        errand.Step();
        Assert.Equal((1, "Too far"), (warps, errand.StatusOf(60)));
        goes = true;
        now += 80000;                               // the time counts anew from the warp
        errand.Step();
        errand.Step();
        Assert.Equal((2, "Warping"), (warps, errand.StatusOf(60)));
        // On the way another target does not end it; behind the way Follow is on.
        Warp(2, 0);
        now += 50000;
        world.Shown.ShownTarget = corpse;
        errand.Step();
        Assert.Equal(60u, errand.Id);
        world.Shown.ShownTarget = rock;
        Warp(0, 2);
        world.Client.VerbsNow = [Verb(EnbVerbs.Follow)];
        errand.Step();
        Assert.Equal((0u, 2, 2), (errand.Id, pressed.Count, warps));

        // Behind the way there is nothing to follow: it is done.
        errand.Begin(60, true);
        world.Client.VerbsNow = [];
        errand.Step();
        Warp(1, 0);
        errand.Step();
        Assert.Equal("Warping", errand.StatusOf(60));
        Warp(0, 0);
        errand.Step();
        Assert.Equal((0u, 3), (errand.Id, warps));

        // While the player still looks at something else there is no warp, for it would go there.
        world.Shown.ShownTarget = corpse;
        Warp(0, 2);
        errand.Begin(60, true);
        errand.Step();
        Assert.Equal((60u, 3), (errand.Id, warps));
        world.Shown.ShownTarget = rock;

        // A warp of the player's own that ends meanwhile is not the one that was begun for it.
        Warp(2, 0);
        errand.Begin(60, true);
        errand.Step();
        Warp(0, 0);
        errand.Step();
        Assert.Equal((60u, 3), (errand.Id, warps));

        // The server did not begin the warp.
        Warp(0, 2);
        errand.Begin(60, true);
        errand.Step();
        now += 10000;
        errand.Step();
        Assert.Equal(60u, errand.Id);
        now += 1;
        errand.Step();
        Assert.Equal(0u, errand.Id);

        // A corpse: there, and then its loot; longer than a loot alone, but not for good.
        errand.Begin(61, true);
        world.Shown.ShownTarget = corpse;
        Assert.Equal("Approaching", errand.StatusOf(61));
        errand.Step();
        Warp(2, 0);
        errand.Step();
        Warp(0, 0);
        errand.Step();
        Assert.Equal(61u, errand.Id);
        world.Client.VerbsNow = [Verb(EnbVerbs.Loot, 2)];
        Assert.Equal("Too far", errand.StatusOf(61));
        world.Client.VerbsNow = [Verb(EnbVerbs.Loot, 2), Verb(EnbVerbs.Follow)];
        pressed.Clear();
        errand.Step();
        Assert.Equal((61u, "Approaching"), (errand.Id, errand.StatusOf(61)));
        world.Client.VerbsNow = [Verb(EnbVerbs.Loot)];
        errand.Step();
        Assert.Equal([EnbVerbs.Follow, EnbVerbs.Loot], pressed);
        now += 90000;
        errand.Step();
        Assert.Equal(61u, errand.Id);
        now += 1;
        errand.Step();
        Assert.Equal(0u, errand.Id);
    }

    /// <summary>The whole ported client: the buttons are those of its scanner, and the hold is the one of its cockpit.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonsAndTheHoldAreTheClients()
    {
        using var rig = new EnbChatCommandTests();
        rig.With(client =>
        {
            var cockpit = (EnbCockpitWindow)client.MainView1354!.Interface1D0!;
            var hulk = EnbClientGameObject.Create(client, 0x19, 81);
            NextOwnWorld.Place(hulk, new Vector3(500f, 0f, 0f));
            client.AddGameObject(hulk);
            Assert.Null(client.FindVerb(81, EnbVerbs.Loot));
            client.CloseHulk();                      // there is none
            cockpit.ScannerD4!.SetTarget(hulk);
            EnbChatCommandTests.Frame(client);
            Assert.Null(client.FindVerb(81, EnbVerbs.Loot));
            var packet = new EnbPacketTestFrame().Net(81, 2).Int(unchecked((int)EnbVerbs.Scan), unchecked((int)(EnbVerbs.Loot | 2))).Make(0x5B);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            EnbPacket.Delete(packet);
            Assert.Equal((EnbVerbs.Loot | 2, null, null), (client.FindVerb(81, EnbVerbs.Loot), client.FindVerb(80, EnbVerbs.Loot), client.FindVerb(81, EnbVerbs.Dock)));
            Assert.Equal(0u, client.OpenHulk);
            cockpit.AllowLoot(hulk);
            Assert.Equal(81u, client.OpenHulk);
            client.CloseHulk();
            Assert.Equal(0u, client.OpenHulk);
            EnbChatCommandTests.s_sent.Clear();
            client.CloseHulk();                      // and nothing is asked for again
            Assert.Empty(EnbChatCommandTests.s_sent);
        });
    }

    /// <summary>The rows say what is waited for, and the clicks on them and their menus begin it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ARowBeginsItAndSaysSo() => With(_folder, 1, both =>
    {
        both.Put(s_things);
        string? waits = null;
        uint about = 0;
        int RowOf(uint id) => both.Local.Rows.ToList().FindIndex(r => r.Id == id);
        both.Click(EnbOwnLocal.Row, RowOf(24));
        Assert.Equal(24u, both.Local.Errand.Id);
        (about, waits) = (24, "Opening");
        both.Look();
        both.Same("it opens");
        both.Client.Targeting12A4!.IsPending10 = false;
        both.Click(EnbOwnLocal.Row, RowOf(21));
        Assert.True(both.Client.Targeting12A4.IsPending10); // the client has asked the server for it
        Assert.Equal(0u, both.Local.Errand.Id);
        about = 0;
        both.Look();
        both.Same("only the target");
        both.Click(EnbOwnLocal.Row, RowOf(23), true);
        both.Choose("Approach");
        Assert.Equal(23u, both.Local.Errand.Id);
        (about, waits) = (23, both.Local.Errand.StatusOf(23));
        both.Look();
        both.Same("on the way");
        foreach (var (label, errand, asked) in new[] { ("Open loot", 24u, "loot 24"), ("Target", 0u, "target 24"), ("Approach and open loot", 24u, "approach 24") })
        {
            both.Click(EnbOwnLocal.Row, RowOf(24), true);
            both.Choose(label);
            Assert.Equal(errand, both.Local.Errand.Id);
        }
        // One whose hold is open is closed by the click.
        var client = (EnbChatPanelTests.Client)both.Client;
        both.Local.Errand.Forget();
        client.Hulk = 24;
        both.Look();
        both.Over(EnbOwnLocal.Row, RowOf(24));
        Assert.Contains("\nClick to close its loot", both.Local.Tip);
        Assert.True(both.Put(1));
        Assert.True(both.Put(1, 0x1000));
        both.Pass();
        Assert.Equal((0u, 0u), (client.Hulk, both.Local.Errand.Id));
        about = 0;
        both.Look();
        both.Over(EnbOwnLocal.Row, RowOf(24));
        both.Same("it was opened");
        Assert.Contains("\nOpened\n", both.Local.Tip);
        // A corpse that is far stays in the list while something is to be done with it.
        both.Local.Errand.Begin(25, true);
        (about, waits) = (25, both.Local.Errand.StatusOf(25));
        both.Look();
        both.Same("a far one");
        Assert.True(RowOf(25) >= 0);
        both.Local.Errand.Forget();
        about = 0;
        both.Look();
        both.Same("it is forgotten");
        Assert.True(RowOf(25) < 0);
    });
}
