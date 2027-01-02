using System.Numerics;
using System.Reflection;
using EnbNext.Net7.Protocol;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Placed = EnbNext.Net7.Tests.EnbTargetReticleTests.Placed;
using Rect = EnbNext.Presentation.EnbUiRect;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The maps of the Modern UI on the ported client beside the earlier client's (EnbNavigationMapUi with Modern on): the same sector gives the same panel, texts, colours and places, the same names and icons at the same places of the map, and the same
/// clicks do the same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernMapTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly EnbKeyboardHandler? _keyboard = EnbInputHandlers.Keyboard;
    private readonly Held _keys = new();

    /// <summary>The key that is held down.</summary>
    private sealed class Held : EnbKeyboardHandler
    {
        public ushort Key;
        public override bool Query(int key, int withModifiers) => key != 0 && key == Key;
    }

    public NextModernMapTests()
    {
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window(); // each key is its letter
        EnbInputHandlers.Keyboard = _keys;
        EnbPlayerRelationship.Forget();
    }

    public void Dispose()
    {
        EnbInputHandlers.Keyboard = _keyboard;
        EnbPlayerRelationship.Forget();
        _globals.Dispose();
    }

    /// <summary>What the two maps of the other tests take of the client's own memory they give back.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void APairLeavesNothing(bool galaxy) => Rig.With(rig =>
    {
        byte[]? raw = galaxy ? NextOwnWorld.InstalledGalaxy() : null;
        uint Round()
        {
            using (var pair = new Pair(rig, 1, Sector, raw)) pair.Open();
            return EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        }

        Round();
        Round();
        uint before = Round();
        uint[] after = [Round(), Round(), Round()];
        Assert.Equal([before, before, before], after);
    });

    /// <summary>An object of the sector, as both clients are told of it.</summary>
    internal sealed record Thing(uint Id, byte Type, float X, float Y, string Name, bool Navigation = true, bool Known = true, float Radius = 5);

    internal static readonly Thing[] Sector =
    [
        new(20, 3, 40000, 30000, "Jupiter"), new(21, 0xC, -20000, 12000, "Friendship 7"), new(22, 0xB, 52000, -31000, "Gate to Aragoth"), new(23, 0xB, -48000, -29000, "Gate to Io"),
        new(24, 0x25, 8000, -9000, "Nav Alpha 1"), new(25, 0x25, -9000, 25000, "Nav Beta 2"), new(26, 1, 15000, 4000, "Glenn", Navigation: false), new(27, 0, -30000, 2000, "Red Dragon"), new(28, 0x25, 30000, -20000, "Never seen", Known: false),
    ];

    internal static readonly Net7GalaxyMapData Galaxy = new([], [new(0, 100, "Sol", [], [], 0, 0), new(1, 101, "Beta Hydri", [], [], 0, 0)],
        [.. new[] { "Saturn", "Aragoth", "Io", "Mars Beta", "Blackbeard\u00e2\u0080\u0099s Wake", "The Valkyrie Twins" }.Select((name, i) => new Net7GalaxySectorRecord(6, (uint)(10 + i), (uint)(i + 1), i < 4 ? 100u : 101u, name, 6, []))],
        [new(50, 1, 2), new(51, 2, 3), new(52, 1, 4), new(53, 3, 5), new(54, 5, 6)]);

    internal sealed class Places : IEnbOwnPlaces
    {
        public readonly Dictionary<string, EnbUiPoint> At = [], Size = [];
        public EnbUiPoint? PlaceOf(string window) => At.TryGetValue(window, out var at) ? at : null;
        public EnbUiPoint? SizeOf(string window) => Size.TryGetValue(window, out var size) ? size : null;
        public void Moved(string window, EnbUiPoint at) => At[window] = at;
        public void Resized(string window, EnbUiPoint size) => Size[window] = size;
    }

    internal sealed class Pair : IDisposable
    {
        public readonly EnbStarMapInterfaceTests.World World;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnMaps Maps;
        public readonly NextModernChatTests.Mouse Mouse = new();
        public readonly List<string> Sounds = [], Wikis = [];
        public readonly Places Kept = new();
        public uint Now = 1000;
        public int Compared, Galaxies;
        private readonly EnbTargeting _targeting;
        internal readonly EnbNextPlay Play;

        public EnbOwnSectorMap Map => Maps.Sector;

        /// <summary>The map these two are about, and the earlier client's galaxy when it is that one.</summary>
        public EnbOwnMap Shown => Data is null ? Maps.Sector : Maps.Galaxy;
        public readonly Net7GalaxyMapData? Data;
        public EnbStarMapPip Pip => World.Window.StarMapA0;
        public EnbNextRoutes Routes => Play.Routes;

        public Pair(Rig rig, double scale, Thing[] things, byte[]? galaxy = null, uint here = 1)
        {
            Data = galaxy is null ? null : Net7GalaxyMapCodec.DecodeCurrentGeometry(galaxy);
            World = new(rig, EnbStarMapPipTests.Options(), open: false);
            EnbPlayerRelationship.LoadGutterColours(rig.Files, "gutter_color.ini");
            var client = World.Client;
            client.IsLoading = false;
            client.Targeting12A4 = _targeting = new(client);
            client.MainView1354!.OrbitalSector = (int)here;
            if (galaxy is null) NextOwnWorld.PutGalaxy(client, Galaxy);
            else
            {
                NextOwnWorld.PutGalaxy(client, galaxy);
                EnbAuxDataName name = default;
                name.Construct(EnbAuxDataNames.SectorNum);
                var value = EnbAuxDataTrees.FindValue<int>(client.LocalPlayer.Player, &name);
                (value->Value, value->Property.State) = ((int)here, 1);
            }

            NextOwnWorld.Name(client.GetPlayerObject()!, "Me");
            Play = new(client);
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Clock = () => Now, Sound = Sounds.Add, Places = Kept };
            Maps = new(Desk, client) { OpenWiki = Wikis.Add };
            Map.OpenGalaxy = () => Galaxies++;
            foreach (var thing in things) Add(thing);
        }

        public void Add(Thing thing)
        {
            var obj = new Placed(World.Client, thing.Type, thing.Id, new(thing.X, thing.Y, 0), thing.Radius);
            World.Client.AddGameObject(obj);
            NextOwnWorld.Name(obj, thing.Name);
            if (thing.Type == 0x25) ((EnbDecorationAuxData*)obj.AuxDataTree)->AppearsInRadar.Value = 1;
            if (thing.Navigation) EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), 1e6f, thing.Known ? (byte)1 : (byte)0, 1, 0);
            World.Rig.Said.Clear();
        }

        public void Open()
        {
            Maps.Follow();
            if (Data is null) World.Window.Open();
            else Assert.True(Maps.ToggleGalaxy());
            NextFixed.Is(Data is not null);
            Pass(3);
        }

        /// <summary>A frame: the radar goes through the objects, Next's windows are drawn.</summary>
        public void Pass(int frames = 2)
        {
            for (int i = 0; i < frames; i++)
            {
                Maps.Follow();
                World.Pass();
                EnbOwnInterface.Draw(null!);
            }
            NextModernChatTests.NoFault();
        }

        public void Target(uint id)
        {
            World.Radar.SetTarget(id == 0 ? null : World.Client.FindClientObjectByObjectId(id));
        }

        /// <summary>A planned route, as the planner would have it (its own tests compare that one).</summary>
        public void Route(uint? to, uint[] route, string status, string restriction = "", uint? gate = null)
        {
            Maps.PlansRoutes = true;
            void Put(string name, object? value) => Routes.GetType().GetProperty(name, Own)!.SetValue(Routes, value);
            Put("Destination", to);
            Put("Route", route);
            Put("Status", status);
            Put("Restriction", restriction);
            Put("Gate", gate);
        }

        public void Dispose()
        {
            Maps.Leave();
            Play.Leave();
            Desk.Dispose();
            World.Client.Targeting12A4 = null;
            var options = World.Client.Options!;
            World.Dispose();
            options.Destroy();
        }

        public string? IdOf(int part, int index) => part switch
        {
            EnbOwnGalaxyMap.View when Data is not null => index == 0 ? "mmap/view/3d" : "mmap/view/schematic", EnbOwnGalaxyMap.Home when Data is not null => "mmap/home", EnbOwnGalaxyMap.PlanFound when Data is not null => "mmap/plotfound",
            EnbOwnWindow.Nothing or EnbOwnMap.Map => null, EnbOwnWindow.Body => "mmap/title", EnbOwnWindow.Line => "mmap/find", EnbOwnMap.Exit => "mmap/close", EnbOwnMap.Match => "mmap/match/" + index, EnbOwnMap.Wiki => "mmap/wiki/" + index,
            EnbOwnWindow.Gear => "mmap/gear", EnbOwnMap.ClearRoute => "mmap/clearroute", EnbOwnMap.Sizing => "mmap/resize", EnbOwnSectorMap.Kind => "mmap/names/" + index, EnbOwnSectorMap.Coordinates => "mmap/coords",
            EnbOwnSectorMap.ToGalaxy => "mmap/togalaxy", EnbOwnSectorMap.AddMarker => "mmap/marker", EnbOwnSectorMap.MarkerNames => "mmap/names/markers", _ => "?" + part,
        };
        private static bool IsRing(EnbInterfaceTextElement e, Rect map) => e.Texture.Width == e.Texture.Height && e.Texture.Width > 4 && e.Bounds.Center.X < map.Right;

        /// <summary>The names on the map: whose, and what they say.</summary>
        public Dictionary<uint, string> Names()
        {
            var names = new Dictionary<uint, string>();
            void Add(EnbStarMapObjectLabel? label)
            {
                if (label is { ObjectId00: not 0 } && label.Text04.PeekScene() is not null && !label.Text04.IsHidden()) Assert.True(names.TryAdd(label.ObjectId00, Rig.TextOf(label.Text04).TrimEnd()), $"two names of {label.ObjectId00}");
            }

            foreach (var label in Pip.LabelsC4.AsSpan()) Add(label);
            Add(Pip.Own!.FoundLabel);
            Add(Pip.Own.GateLabel);
            Add(Pip.TargetA0);
            Add(Pip.MouseA4);
            return names;
        }

        public void Same(string what)
        {
            NextFixed.Is(Shown.IsOpen);
            NextFixed.Is(Shown.Bounds, Shown.Content);
            var frames = Shown.Elements.OfType<EnbOwnFrame>().ToList();
            NextFixed.Window(what, Shown);
            NextFixed.Is(frames.Select(f => f.Bounds));
            NextFixed.Is(frames.Select(f => f.Kind));
            var here = Shown.Elements.OfType<EnbInterfaceTextElement>().Where(e => !IsRing(e, Shown.Content)).ToList();
            // The two lines of help of the galaxy in 3D are other ones on purpose: the earlier client's say that a drag turns it.
            if (Data is not null && !Maps.Galaxy.IsFlat)
            {
                double unit = Math.Max(.75, Desk.Size.Height / 1080);
                bool IsHelp(EnbInterfaceTextElement e) => e.Bounds.Center.X > Shown.Content.Right && e.Bounds.Width > 40 * unit && e.Bounds.Center.Y > Shown.Bounds.Bottom - 44 * unit;
                Assert.Equal((what, 2), (what, here.RemoveAll(IsHelp)));
            }

            Compared += here.Count;
            foreach (var hit in Shown.Hits)
            {
                if (hit.Part is EnbOwnWindow.Body or EnbOwnMap.Map) continue;
            }
            // The symbols of the legend.
            var models = Shown.Elements.OfType<EnbOwnModel>().ToList();
            NextFixed.Is(models.Count);
            if (Data is null) SameMap(what);
        }

        private sealed class Few(double by) : IEqualityComparer<(double, double)>
        {
            public bool Equals((double, double) a, (double, double) b) => Math.Abs(a.Item1 - b.Item1) < by && Math.Abs(a.Item2 - b.Item2) < by;
            public int GetHashCode((double, double) of) => 0;
        }

        /// <summary>The same part of the sector as large, the same things at the same places, the same names.</summary>
        public void SameMap(string what)
        {
            NextFixed.Is(Pip.Zoom58);
            NextFixed.Is(Pip.Scale5C);
            var middle = new Vector2(Pip.Eye68.X, Pip.Eye68.Y) / Pip.Scale5C;
            NextFixed.Is(middle);
            var shown = Names();
            NextFixed.Is(string.Join(' ', shown.Keys.Order()));
            // Each stands where the earlier client's does, and is all in the picture.
            foreach (var label in Pip.LabelsC4.AsSpan().ToArray().Append(Pip.TargetA0).Append(Pip.MouseA4).Append(Pip.Own!.GateLabel!).Append(Pip.Own.FoundLabel!))
            {
                if (label is null || label.Text04.PeekScene() is null || label.Text04.IsHidden()) continue;
                var box = default(EnbAABoxClass);
                label.Text04.GetObjectBox(ref box);
                label.Text04.GetTextPlace(out var place);
                var low = In((place.X + box.Center.X - Pip.Eye68.X) / Pip.Place14.Width24 + .5, .5 - (place.Y + box.Center.Y - box.Extent.Y - Pip.Eye68.Y) / Pip.Place14.Height28);
                // The letters of the client do not grow with the scale of the interface yet, so a wide name is moved less there.
                NextFixed.Is(low.X, low.Y);
            }
        }

        public void Point(EnbUiPoint at)
        {
            (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
            Pass();
        }

        public Rect At(int part, int index = 0) => Shown.Hits.Last(h => h.Part == part && h.Index == index).Bounds;

        public void Over(int part, int index = 0)
        {
            Point(part == EnbOwnWindow.Body ? new(Shown.Bounds.Right - 3, Shown.Bounds.Y + 60) : At(part, index).Center);
            Assert.Equal((part, index), Shown.Hover);
        }

        public bool Put(ushort key, ushort flags = 0)
        {
            bool taken = EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y });
            NextModernChatTests.NoFault();
            return taken;
        }

        /// <summary>The button goes down and up where the mouse is, in both.</summary>
        public void Press(bool right = false)
        {
            ushort key = (ushort)(right ? 2 : 1);
            Assert.True(Put(key));
            Pass(1);
            Assert.True(Put(key, 0x1000));
            Pass();
            // A press takes the light away until the mouse moves.
            Point(new(Desk.Pointer.X + 1, Desk.Pointer.Y));
        }

        public void Click(int part, int index = 0, bool right = false)
        {
            Over(part, index);
            Press(right);
        }

        /// <summary>From here to there with the button held, over all the places between, in both.</summary>
        public void Drag(bool right, params EnbUiPoint[] over)
        {
            Point(over[0]);
            ushort key = (ushort)(right ? 2 : 1);
            Assert.True(Put(key));
            foreach (var at in over[1..]) Point(at);
            Assert.True(Put(key, 0x1000));
            Pass();
            Point(new(Desk.Pointer.X - 1, Desk.Pointer.Y));
        }

        public EnbUiPoint In(double x, double y) => new(Shown.Content.X + Shown.Content.Width * x, Shown.Content.Y + Shown.Content.Height * y);

        /// <summary>Where a thing is on the map.</summary>
        public EnbUiPoint PlaceOf(uint id)
        {
            var data = EnbStarMapObjectPresentation.FindOrCreate(World.Client.FindClientObjectByObjectId(id)!, false)!;
            return In(data.MapPositionX, data.MapPositionY);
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
    }

    private void With(double scale, Action<Pair> body, Thing[]? things = null) => Rig.With(rig =>
    {
        using var both = new Pair(rig, scale, things ?? Sector);
        EnbInputHandlers.Keyboard = _keys;
        body(both);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheSectorMapIsAsToday(double scale) => With(scale, both =>
    {
        both.Open();
        both.Same("opened");
        foreach (var hit in both.Map.Hits.Where(h => h.Part != EnbOwnMap.Map).ToArray())
        {
            both.Over(hit.Part, hit.Index);
            both.Same("over " + both.IdOf(hit.Part, hit.Index));
        }
        Assert.True(both.Compared > 400, both.Compared.ToString());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AClickOnThePanelDoesWhatItDoesToday() => With(1.25, both =>
    {
        both.Open();
        var kept = new List<(int, bool, double)>();
        both.Map.ChoiceChanged = () => kept.Add((both.Map.ShownNames, both.Map.ShowsCoordinates, both.Map.Solid));
        void Do(string what, int part, int index = 0, bool right = false)
        {
            both.Sounds.Clear();
            both.Click(part, index, right);
            both.Same(what);
            NextFixed.Is((what, string.Join(' ', both.Sounds)));
        }

        for (int i = 0; i < 6; i++) Do("kind " + i, EnbOwnSectorMap.Kind, i, i == 3);
        Assert.Equal(56, both.Map.ShownNames);
        for (int i = 3; i < 6; i++) Do("kind off " + i, EnbOwnSectorMap.Kind, i);
        Assert.Equal((0, 0), (both.Map.ShownNames, both.Pip.LabelsC4.Count));
        Do("planets", EnbOwnSectorMap.Kind, 0);
        Do("coordinates", EnbOwnSectorMap.Coordinates);
        Do("the wiki", EnbOwnMap.Wiki, 1);
        Assert.Equal(["Saturn"], both.Wikis);
        Do("the wiki, the right button", EnbOwnMap.Wiki, 1, true);
        NextFixed.Is((object)both.Wikis);
        Do("the panel", EnbOwnWindow.Body);
        Assert.Equal((11, (1, true, .59)), (kept.Count, kept[^1]));
        both.Click(EnbOwnMap.Exit);
        Assert.Equal(["close 4 True"], both.World.Windows.Said);
    });

    /// <summary>What is drawn on a map, and the mouse on it, go to the very edges of its ground, on the same whole pixels: the sector map, the galaxy, and its plan. The name of the sector one is in is green.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.1)]
    public void AMapIsDrawnToTheEdgesOfItsGround(double scale) => Rig.With(rig =>
    {
        EnbInputHandlers.Keyboard = _keys;
        byte[] galaxy = NextModernGalaxyTests.MakeGalaxy();
        uint saturn = Net7GalaxyMapCodec.DecodeCurrentGeometry(galaxy).Sectors.First(s => s.Name == "Saturn").SectorHashId;
        foreach (bool isGalaxy in (bool[])[false, true])
        {
            using var both = isGalaxy ? new Pair(rig, scale, [], galaxy, saturn) : new Pair(rig, scale, Sector);
            both.Open();
            for (int view = 0; view < (isGalaxy ? 2 : 1); view++)
            {
                if (view == 1) both.Click(EnbOwnGalaxyMap.View, 1);
                var (shown, surface) = (both.Shown, both.Desk.Surface);
                var ground = surface.PixelsOf(shown.Content, EnbUiPlacement.Identity);
                // The ground has the same edges, but runs on under the rounded edge of the panel, where space was seen.
                var all = surface.PixelsOf(shown.Elements.OfType<EnbInterfaceTextElement>().First().Bounds, EnbUiPlacement.Identity);
                Assert.Equal((ground.X, ground.Y, ground.Height), (all.X, all.Y, all.Height));
                Assert.InRange(all.Width - ground.Width, 3 * scale, 12 * scale);
                Assert.Equal(ground, surface.PixelsOf(shown.Hits.Single(h => h.Part == EnbOwnMap.Map).Bounds, EnbUiPlacement.Identity));
                // The panel begins where the map ends.
                Assert.Equal(ground.X + ground.Width, surface.PixelsOf(shown.Elements.OfType<EnbOwnFrame>().First(static f => f.Kind == EnbOwnFrameKind.Window).Bounds, EnbUiPlacement.Identity).X);
                if (view == 0)
                {
                    Assert.Equal(shown.Content, shown.Elements.OfType<EnbOwnView>().Single().Bounds);
                    var place = (isGalaxy ? both.Maps.Galaxy.Pip! : (EnbMapPip)both.Pip).Place14;
                    float across = both.Desk.Dx8.DisplayWidth / 640f, down = both.Desk.Dx8.DisplayHeight / 480f;
                    Assert.Equal((ground.X, ground.Y, ground.X + ground.Width, ground.Y + ground.Height), ((int)MathF.Round((place.Left14 + 320) * across), (int)MathF.Round((240 - place.Top20) * down), (int)MathF.Round((place.Right1C + 320) * across), (int)MathF.Round((240 - place.Bottom18) * down)));
                }

                foreach (var (x, y) in (ReadOnlySpan<(double, double)>)[(.5, ground.Height / 2), (ground.Width - .5, ground.Height / 2), (ground.Width / 2, .5), (ground.Width / 2, ground.Height - .5)])
                {
                    both.Point(new((ground.X + x) / scale, (ground.Y + y) / scale));
                    Assert.Equal((x, y, EnbOwnMap.Map), (x, y, shown.Hover.Part));
                }
            }

            var green = both.Shown.Elements.OfType<EnbInterfaceTextElement>().Where(e => e.Bounds.X >= both.Shown.Content.Right && e.Texture.Pixels.Span.ToArray().Any(static p => p is { R: > 90 and < 115, G: > 240, B: > 105 and < 125, A: > 240 })).ToArray();
            if (isGalaxy) Assert.Empty(green);
            else Assert.True(Assert.Single(green).Bounds.Y < both.Shown.Bounds.Y + 60 * Math.Max(.75, both.Desk.Size.Height / 1080));
        }
    });

    /// <summary>The background is black and goes with the slider while that is moved, and nothing else of the map does; where the slider was not moved it is as thick as before there was one. It is kept once for each drag and each turning of the wheel, however that ends.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBackgroundGoesWithTheSlider() => With(1, both =>
    {
        both.Open();
        var kept = new List<double>();
        both.Map.ChoiceChanged = () => kept.Add(both.Map.Solid);
        // The thickness of the ground, which is black, with no frame of a window there.
        int Ground()
        {
            var map = both.Map.Content;
            bool IsIt(Rect r) => (r.X, r.Y, r.Height) == (map.X, map.Y, map.Height) && r.Right > map.Right;
            var fill = both.Map.Elements.OfType<EnbInterfaceTextElement>().Where(e => IsIt(e.Bounds)).ToList();
            Assert.DoesNotContain(both.Map.Elements.OfType<EnbOwnFrame>(), f => IsIt(f.Bounds));
            var ground = Assert.Single(fill).Texture.Pixels.Span[0];
            Assert.Equal((0, 0, 0), (ground.R, ground.G, ground.B));
            return ground.A;
        }

        Assert.Equal(150, Ground());
        var names = both.Names();
        both.Click(EnbOwnWindow.Gear);
        Assert.Equal(["Background", "Zoom out further"], both.Desk.Menu.Entries.Select(static e => e.Label)); // none for all windows: a map has its own way
        var track = both.Desk.Menu.TrackOf("Background")!.Value;
        double y = track.Center.Y;
        both.Point(track.Center);
        Assert.True(both.Put(1));
        foreach (var (x, solid, ground) in new (double, double, int)[] { (track.X + track.Width / 4, .25, 63), (track.X - 30, 0, 0), (track.Right + 30, 1, 255), (track.Center.X, .5, 127) })
        {
            both.Point(new(x, y));
            Assert.Equal((solid, ground), (both.Map.Solid, Ground()));
            Assert.Empty(kept);
            Assert.Equal(names, both.Names());
        }

        Assert.True(both.Put(1, 0x1000));
        both.Pass();
        Assert.Equal([.5], kept);
        both.Point(new(track.X + 3, y));
        Assert.Equal(.5, both.Map.Solid); // it was let go
        float zoom = both.Pip.Zoom58;
        void Turn(int times)
        {
            for (int i = 0; i < times; i++)
            {
                both.Now += 100;
                Assert.True(both.Put(0x101));
                both.Pass();
            }
        }

        Turn(7);
        Assert.Equal(.07, Math.Abs(both.Map.Solid - .5), 6);
        Assert.Equal(zoom, both.Pip.Zoom58);
        Assert.Equal([.5], kept);
        both.Desk.Menu.Close();
        Assert.Equal([.5, both.Map.Solid], kept);

        // The map closes, or the loading map comes, behind a turn of the wheel and while the button is held.
        void Ends(Action begins, Action ends)
        {
            kept.Clear();
            if (!both.Desk.Menu.IsOpen) both.Click(EnbOwnWindow.Gear);
            both.Point(new(track.X + 3, y));
            begins();
            Assert.Empty(kept);
            ends();
            Assert.Equal([both.Map.Solid], kept);
            both.Put(1, 0x1000);
            if (!both.Map.IsOpen) both.World.Window.Open();
            both.Now += 600;
            both.Pass(3);
            Assert.Single(kept);
            both.Point(new(track.X + 3, y));
        }

        void Drag()
        {
            both.Point(new(track.X + 3, y));
            Assert.True(both.Put(1));
            both.Point(new(track.X + track.Width / 3, y));
        }

        void Close()
        {
            both.World.Window.Close();
            both.Pass();
            Assert.False(both.Map.IsOpen);
        }

        void Load() => ((IEnbOwnWindow)both.Map).Rests(true);
        Ends(Drag, Close);
        Ends(() => Turn(1), Close);
        Ends(Drag, Load);
        Ends(() => Turn(1), Load);
    });

    /// <summary>Dragged, turned larger and smaller, a click on things and on nothing: the same part of the sector is seen, and never what is beside it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMouseMovesTheMapAsToday() => With(1, both =>
    {
        both.Open();
        both.Drag(false, both.In(.5, .5), both.In(.52, .5), both.In(.7, .6), both.In(.9, .9));
        both.SameMap("dragged while all of it is seen");
        for (int i = 0; i < 5; i++)
        {
            both.Point(both.In(.4, .4));
            Assert.True(both.Put(0x101));
            both.Pass();
            both.SameMap("wheel " + i);
        }
        Assert.True(both.Pip.Zoom58 > 2);
        both.Drag(false, both.In(.5, .5), both.In(.52, .5), both.In(.3, .7), both.In(.25, .65));
        both.SameMap("dragged");
        both.Drag(false, both.In(.2, .2), both.In(.22, .2), both.In(.9, .9), both.In(.2, .2), both.In(.9, .9));
        both.SameMap("to the edge");
        // Under the upper edge a name goes below its icon.
        var icon = both.PlaceOf(26);
        both.Drag(false, both.In(.5, .5), both.In(.52, .5), both.In(.52, .52), new(both.In(.52, .52).X + both.In(.5, 0).X - icon.X, both.In(.52, .52).Y + both.In(0, .02).Y - icon.Y));
        Assert.True(both.PlaceOf(26).Y < both.In(0, .04).Y && both.PlaceOf(26).Y > both.In(0, 0).Y, both.PlaceOf(26) + " of " + both.Map.Content);
        both.Click(EnbOwnSectorMap.Kind, 4);
        both.SameMap("at the upper edge");
        // What is beside the picture has no name in it.
        int beside = 0;
        foreach (var label in both.Pip.LabelsC4.AsSpan())
        {
            var place = both.PlaceOf(label.ObjectId00);
            if (place.X > both.Map.Content.X - 14 && place.X < both.Map.Content.Right + 14 && place.Y > both.Map.Content.Y - 14 && place.Y < both.Map.Content.Bottom + 14) continue;
            Assert.True(label.Text04.IsHidden(), label.ObjectId00.ToString());
            beside++;
        }

        Assert.True(beside > 0);
        both.Click(EnbOwnSectorMap.Kind, 4);
        both.Drag(true, both.In(.5, .5), both.In(.5, .48), both.In(.5, .4), both.In(.5, .45));
        both.SameMap("the right button");
        both.Point(both.In(.3, .3));
        both.Press(true);
        both.SameMap("a right click");
        both.Pip.FollowShip(true);
        for (int i = 0; i < 9; i++)
        {
            // Over the panel too.
            both.Over(EnbOwnSectorMap.Kind, 1);
            Assert.True(both.Put(0x102));
            both.Pass();
        }
        both.SameMap("small");
        Assert.Equal(1f, both.Pip.Zoom58);
        // What a click finds: an icon, its name, nothing.
        both.Point(both.PlaceOf(21));
        both.Pass();
        Assert.Equal((21u, true), (both.World.Radar.UnderMouse?.ObjectId, both.Pip.HasThingUnderMouse()));
        both.Same("over the station");
        both.Press();
        both.Press(true);
        both.SameMap("the station in the middle");
        Assert.Equal(21u, both.Pip.Followed60);
    });

    /// <summary>What was found is marked as long as something is searched for; the map opens clean.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnEmptySearchHasFoundNothing() => With(1, both =>
    {
        both.Open();
        void Search()
        {
            both.Click(EnbOwnWindow.Line);
            both.Type("ara");
            both.Click(EnbOwnMap.Match, 0);
            Assert.Equal(22u, both.Pip.Own!.Found);
        }

        Search();
        both.Click(EnbOwnWindow.Line);
        for (int i = 0; i < 3; i++) both.Put(8);
        both.Pass();
        Assert.Equal(("", 0u), (both.Map.Search.Text, both.Pip.Own!.Found));
        Search();
        both.World.Window.Close();
        both.Pass();
        Assert.False(both.Map.IsOpen);
        both.Open();
        Assert.Equal(("", 0u), (both.Map.Search.Text, both.Pip.Own!.Found));
        Search();
        both.Click(EnbOwnWindow.ClearLine);
        Assert.Equal(("", 0u, true), (both.Map.Search.Text, both.Pip.Own!.Found, both.Map.Search.IsTyping));
        Assert.Empty(both.Map.FoundNames);
        both.Type("ara");
        Assert.Equal("ara", both.Map.Search.Text);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsFoundIsShownAsToday() => With(1, both =>
    {
        both.Open();
        both.Click(EnbOwnWindow.Line);
        both.Same("the line");
        foreach (string text in (string[])["g", "a", "t", "e"])
        {
            both.Type(text);
            both.Same("typed " + text);
        }
        Assert.Equal(["Gate to Aragoth", "Gate to Io"], both.Map.FoundNames);
        both.Over(EnbOwnMap.Match, 1);
        both.Same("over a match");
        both.Click(EnbOwnMap.Match, 1);
        both.Same("found");
        Assert.True(both.Names().ContainsKey(23) && both.Pip.Own!.Found == 23);
        // Out of sight: it comes into the middle; and it has its name though its kind has none.
        for (int i = 0; i < 6; i++)
        {
            both.Point(both.In(.5, .5));
            both.Put(0x101);
        }
        both.Click(EnbOwnSectorMap.Kind, 2);
        both.Click(EnbOwnWindow.Line);
        for (int i = 0; i < 4; i++) both.Put(8);
        both.Type("ara");
        both.Same("ara");
        Assert.True(both.Put(0xD));
        both.Pass();
        both.Same("enter");
        Assert.Equal((22u, true), (both.Pip.Own!.Found, both.Names().ContainsKey(22)));
        both.Now += 500;
        both.Pass();
        Assert.Contains(both.Map.Elements.OfType<EnbInterfaceTextElement>(), e => e.Opacity < 1 && e.Texture.Width == e.Texture.Height);
        both.Now += 2300;
        both.Pass();
        both.Click(EnbOwnWindow.Line);
        both.Type("zz");
        both.Same("no match");
        Assert.True(both.Put(0x1B));
        both.Pass();
        both.Same("escape");
        Assert.True(both.Map.IsOpen);
        // Six at most, of more.
        both.Click(EnbOwnWindow.Line);
        both.Type("e");
        both.Same("six of them");
        Assert.Equal(6, both.Map.FoundNames.Count());
        // What is not known yet is not found, by its name or without one; nor the player's own ship.
        foreach (string text in (string[])["never", "unkn", "me"])
        {
            while (both.Map.Search.Text.Length > 0) both.Put(8);
            both.Type(text);
            both.Same(text);
            Assert.Empty(both.Map.FoundNames);
        }
        Assert.True(Sector.Count(t => t.Known && t.Name.Contains('e', StringComparison.OrdinalIgnoreCase)) > 6);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlannedRouteStandsThereAsToday() => With(1, both =>
    {
        both.Open();
        both.Route(null, [], "");
        both.Pass();
        both.Same("no route");
        both.Click(EnbOwnSectorMap.ToGalaxy);
        both.Same("to the galaxy");
        Assert.Equal(1, both.Galaxies);
        both.Route(2, [1, 2], "Next sector: Aragoth", gate: 22);
        both.Pass();
        both.Same("a route");
        Assert.Equal("Gate to Aragoth [Route]", both.Names()[22]);
        both.Click(EnbOwnSectorMap.Kind, 2);
        both.Same("its gate keeps the name");
        // Found as well, or found and the target: one name all the same.
        both.Pip.Own!.Found = 22;
        both.Pass();
        Assert.Equal("Gate to Aragoth [Route]", both.Names()[22]);
        both.Pip.Own.Found = 24;
        both.Target(24);
        both.Pass();
        Assert.Equal("Nav Alpha 1", both.Names()[24]);
        both.Pip.Own.Found = 0;
        both.Target(22);
        both.Pass();
        Assert.Equal("Gate to Aragoth [Route]", both.Names()[22]);
        both.Route(6, [1, 2, 3, 5, 6, 1, 2, 3, 4, 5, 6, 1, 2, 3, 6], "Next sector: Aragoth, gate not recognised", "Smuggler's Run needs a standing of 2000 with The Red Dragon.");
        both.Pass();
        both.Same("a long route");
        foreach (var hit in both.Map.Hits.Where(h => h.Part == EnbOwnMap.ClearRoute).ToArray()) both.Over(hit.Part);
        both.Same("over the button");
        both.Click(EnbOwnMap.ClearRoute);
        both.Same("cleared");
        Assert.Null(both.Routes.Destination);
    });

    /// <summary>On a name the mouse is on the thing that has it; retail's own map finds the icon alone. And what the client says of a place.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ANameIsAsGoodAsItsIcon() => With(1, both =>
    {
        both.Open();
        both.Click(EnbOwnSectorMap.Coordinates);
        for (int i = 3; i < 6; i++) both.Click(EnbOwnSectorMap.Kind, i);
        int apart = 0;
        // Its end, beside the icon, on the screen.
        EnbUiPoint EndOf(uint id)
        {
            var label = both.Pip.LabelsC4.AsSpan().ToArray().Single(l => l.ObjectId00 == id).Text04;
            var box = default(EnbAABoxClass);
            label.GetObjectBox(ref box);
            label.GetTextPlace(out var place);
            var (eye, at) = (both.Pip.Eye68, both.Pip.Place14);
            return both.In((place.X + box.Extent.X - 2 - eye.X) / at.Width24 + .5, .5 - (place.Y + box.Center.Y - eye.Y) / at.Height28);
        }

        foreach (uint id in new uint[] { 20, 21, 22, 23, 24, 25, 26, 27 })
        {
            both.Point(both.In(.02, .02));
            both.Pass();
            var end = EndOf(id);
            if (Math.Abs(end.X - both.PlaceOf(id).X) < 14) continue;
            both.Point(end);
            both.Pass();
            Assert.Equal((id, id), (id, both.World.Radar.UnderMouse?.ObjectId ?? 0));
            apart++;
        }
        Assert.True(apart > 5, apart.ToString());
        // The target is not under the mouse as well: it stays the target.
        both.Target(24);
        both.Point(both.In(.02, .02));
        both.Pass();
        both.Point(EndOf(24));
        both.Pass();
        Assert.Equal((24u, null), (both.World.Radar.Target?.ObjectId, both.World.Radar.UnderMouse));
        both.Point(both.In(.9, .1));
        both.Pass();
        var (at, colour) = both.Pip.Own!.Place!.Value;
        // Of a thing it is the same text to the letter, beside the mouse and at the edge on its other side; none while the map is dragged.
        foreach (uint id in new uint[] { 21, 22, 23, 25 })
        {
            both.Point(both.PlaceOf(id));
            both.Pass();
            both.Same("the place of " + id);
            Assert.True(both.Map.Elements.OfType<EnbInterfaceTextElement>().Any(e => both.Map.Content.Contains(e.Bounds.Center) && Math.Abs(e.Bounds.Center.Y - both.Desk.Pointer.Y) < 40), "no place of " + id);
        }
        Assert.True(both.Put(1));
        both.Pass();
        both.Same("held");
        Assert.True(both.Put(1, 0x1000));
        both.Pass();
        both.Point(new(1, 1));
        both.Pass();
        both.Same("beside it");
    });

    /// <summary>A click with a hand that is not quite still, and one whose press and release come in one long picture, right behind a way of the mouse: each takes what lay under the mouse when the button went down. A real drag takes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickIsAClickWithAnUnsteadyHandAndInALongPicture() => With(1, both =>
    {
        both.Open();
        var asked = new Asked();
        both.World.Client.OwnDeeds = asked;
        void Go(EnbUiPoint at) => (both.Mouse.X, both.Mouse.Y) = ((float)(at.X / both.Desk.Size.Width), (float)(at.Y / both.Desk.Size.Height));
        foreach (int by in new[] { 0, 1, 3 })
        {
            both.Point(both.PlaceOf(21));
            both.Pass();
            Assert.True(both.Put(1));
            both.Pass(1);
            both.Point(new(both.Desk.Pointer.X + by, both.Desk.Pointer.Y));
            Assert.True(both.Put(1, 0x1000));
            both.Pass();
            Assert.Equal((by, "21"), (by, string.Join(' ', asked.Targets)));
            asked.Targets.Clear();
        }

        // From one thing to another, down and up before the next picture.
        both.Point(both.PlaceOf(22));
        both.Pass();
        Go(both.PlaceOf(24));
        Assert.True(both.Put(1));
        Assert.True(both.Put(1, 0x1000));
        both.Pass();
        Assert.Equal([24u], asked.Targets);
        asked.Targets.Clear();
        both.Drag(false, both.PlaceOf(21), new(both.PlaceOf(21).X + 5, both.PlaceOf(21).Y), new(both.PlaceOf(21).X + 9, both.PlaceOf(21).Y));
        Assert.Empty(asked.Targets);
        both.World.Client.OwnDeeds = null;
    });

    private sealed class Asked : IEnbOwnDeeds
    {
        public readonly List<uint> Targets = [];
        public void Targeted(uint target) => Targets.Add(target);
        public void FiredAll() { }
        public bool Holds(uint target, uint verb) => false;
        public void Launched() { }
    }

    /// <summary>The keys of the client's own window, as long as one is held; and Escape, which the client's window hears of.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysMakeItLargerAndCloseIt() => With(1, both =>
    {
        both.Open();
        var host = _keys;
        EnbInputEvent Of(int id)
        {
            for (ushort key = 1; key < 0x100; key++)
                foreach (ushort flags in new ushort[] { 0, 0x100, 0x200, 0x400 })
                {
                    var e = new EnbInputEvent { Key = key, Flags = flags };
                    if (both.World.Window.Keys4C.FindId(in e) == id) return e;
                }
            throw new InvalidOperationException("no key " + id);
        }

        var (larger, smaller) = (Of(EnbStarMapWindow.ActionZoomIn), Of(EnbStarMapWindow.ActionZoomOut));
        host.Key = larger.Key;
        Assert.True(EnbOwnInterface.Take(larger));
        both.Now += 100;
        both.Pass(1);
        Assert.True(Math.Abs(1.2f - both.Pip.Zoom58) < 1e-4f, $"{both.Pip.Zoom58} {larger.Key} {larger.Flags}");
        both.Now += 100;
        both.Pass(1);
        Assert.Equal(1.44f, both.Pip.Zoom58, 1e-4f);
        host.Key = 0;
        both.Now += 100;
        both.Pass(1);
        Assert.Equal(1.44f, both.Pip.Zoom58, 1e-4f);
        host.Key = smaller.Key;
        Assert.True(EnbOwnInterface.Take(smaller));
        both.Now += 50;
        both.Pass(1);
        Assert.Equal(1.296f, both.Pip.Zoom58, 1e-4f);
        host.Key = 0;
        Assert.True(both.Put(0x1B));
        Assert.Equal(["close 4 True"], both.World.Windows.Said);
    });

    /// <summary>300 quiet frames make nothing, also with something typed, a route, the place beside the mouse and the mouse on a thing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => With(1, both =>
    {
        both.Open();
        both.Click(EnbOwnSectorMap.Coordinates);
        both.Route(6, [1, 2, 3, 5, 6], "Next sector: Aragoth", gate: 22);
        both.Click(EnbOwnWindow.Line);
        both.Type("gat");
        both.Click(EnbOwnMap.Match, 0);
        both.Same("a match");
        Assert.Empty(both.Map.FoundNames);
        both.Click(EnbOwnWindow.Line); // what is typed still stands there, and its matches come again
        both.Same("the line again");
        both.Target(24);
        both.Point(both.PlaceOf(21));
        both.Pass();
        void Frame()
        {
            both.Now += 16;
            both.Maps.Follow();
            both.World.Pass();
            EnbOwnInterface.Draw(null!);
        }

        for (int i = 0; i < 1100; i++) Frame();
        Assert.Empty(both.World.Rig.Said);
        EnbAllocations.None(300, Frame);
        NextModernChatTests.NoFault();
        Assert.Equal((2, 21u), (both.Map.FoundNames.Count(), both.World.Radar.UnderMouse?.ObjectId ?? 0));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredTimesOpenedLeavesNothing() => With(1, both =>
    {
        both.Open();
        both.Route(2, [1, 2], "Next sector: Aragoth", gate: 22);
        (uint, int, int) before = default;
        for (int round = 0; round < 104; round++)
        {
            both.Pass();
            Assert.True(both.Map.IsOpen && both.Names().Count > 3 && both.Map.Elements.OfType<EnbOwnView>().Count() == 1);
            both.Pip.Own!.Found = round % 2 == 0 ? 25u : 0;
            both.Pass();
            both.World.Window.Close();
            both.Maps.Follow();
            Assert.False(both.Map.IsOpen);
            if (round % 10 == 0) both.Maps.Leave();
            (uint, int, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread);
            if (round == 12) before = now;
            else if (round > 12 && round % 10 == 2) Assert.Equal(before, now);
            both.Maps.Follow();
            both.World.Window.Open();
        }
        // The client's own window has its map back when the Modern UI goes.
        both.Pass();
        both.Maps.Leave();
        Assert.True(both.Pip.Own is null && both.World.Window.Open7C);
        // It lies in the client's frame again, not where Next's window had it.
        var frame = both.Pip.Place14;
        Assert.Equal((both.World.Window.Frame88!.GetContainer()!.GetBoneTransform("tl").M14, both.World.Window.Frame88.GetContainer()!.GetBoneTransform("br").M24), (frame.Left14, frame.Bottom18));
        both.World.Window.StarMapA0.PlaceAgain(both.World.Window.Frame88!);
        Assert.Equal(frame, both.Pip.Place14);
        both.World.Pass();
        both.World.Pass();
        both.Pip.Zoom(-1f);
        Assert.Equal(.5f, both.Pip.Zoom58);
    });

    private sealed class Whole : EnbSClient
    {
        public readonly List<int> Told = [];
        public void Radar() => UpdateStation();
    }

    /// <summary>The ported client itself: its own key and button open the map in Next's window and close it, its radar fills it, its own picture has it, and the client's window is not seen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientsOwnKeyOpensIt()
    {
        using var around = new EnbSClientSequenceTests();
        EnbSClientSequenceTests.With(rig =>
        {
            var client = EnbSClientSequenceTests.Start(rig, new Whole());
            var mouse = new NextModernChatTests.Mouse();
            var desk = new EnbOwnDesk(rig.Assets.Dx8!);
            var chat = new EnbOwnChat(desk, new EnbModernChatStore(), client);
            try
            {
                client.IsLoading = false;
                client.SetMode(0);
                client.MainView1354!.OrbitalSector = 1;
                foreach (var thing in Sector.Prepend(new(9, 1, 0, 0, "Me")))
                {
                    var obj = EnbClientGameObject.Create(client, thing.Type, thing.Id);
                    NextOwnWorld.Place(obj, new(thing.X, thing.Y, 0));
                    NextOwnWorld.Name(obj, thing.Name);
                    if (thing.Type == 0x25) ((EnbDecorationAuxData*)obj.AuxDataTree)->AppearsInRadar.Value = 1;
                    client.AddGameObject(obj);
                    if (thing.Navigation) EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), 1e6f, 1, 1, 0);
                }

                EnbInputHandlers.Mouse = mouse;
                chat.Open();
                void Pass(int frames = 3)
                {
                    for (int i = 0; i < frames; i++)
                    {
                        chat.Step();
                        client.Radar();
                        EnbSClientSequenceTests.Run(client, rig, 1);
                    }
                    NextModernChatTests.NoFault();
                }

                Pass();
                var windows = (EnbPlayerWindows)client.Player1284!;
                var map = chat.Maps.Sector;
                foreach (int press in new[] { 0xC, 1 }) // the key "Nav Map", and the button
                {
                    Assert.True(windows.OnAction(press));
                    Assert.True(windows.StarMapA8!.Open7C && windows.Waiting is null, "at once");
                    Pass();
                    Assert.True(windows.StarMapA8!.Open7C && map.IsOpen && EnbOwnInterface.Replaces(windows.StarMapA8.Key));
                    var pip = windows.StarMapA8.StarMapA0;
                    Assert.True(pip.HasBounds50 && pip.LabelsC4.Count > 3);
                    Assert.Equal(pip.Scene08, map.Elements.OfType<EnbOwnView>().Single().Scene);
                    // The bridge turned to it, and that did not keep it waiting.
                    Assert.Null(windows.Waiting);
                    for (int i = 0; i < 400 && client.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18; i++) Pass(1);
                    Assert.True(windows.OnAction(press));
                    Pass();
                    Assert.False(windows.StarMapA8.Open7C || map.IsOpen);
                    for (int i = 0; i < 400 && client.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18; i++) Pass(1);
                }

                // The galaxy map, a sector chosen there, its button still held when the client leaves the sector; then the key, and a click, in the new one.
                var asked = new Asked();
                client.OwnDeeds = asked;
                foreach (int press in new[] { 0xC, 1 })
                {
                    Assert.True(chat.Maps.ToggleGalaxy());
                    Pass();
                    var there = chat.Maps.Galaxy.Content.Center;
                    (mouse.X, mouse.Y) = ((float)(there.X / desk.Size.Width), (float)(there.Y / desk.Size.Height));
                    Pass();
                    Assert.True(EnbOwnInterface.Take(new EnbInputEvent { Key = 1, X = mouse.X, Y = mouse.Y }));
                    client.IsLoading = true;
                    chat.Maps.Follow();
                    Assert.False(chat.Maps.Galaxy.IsOpen);
                    client.IsLoading = false;
                    EnbOwnInterface.Take(new EnbInputEvent { Key = 1, Flags = 0x1000, X = mouse.X, Y = mouse.Y });
                    for (int i = 0; i < 400 && client.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18; i++) Pass(1);
                    windows.OnAction(press);
                    Pass();
                    Assert.True(map.IsOpen);
                    var shown = EnbStarMapObjectPresentation.FindOrCreate(client.FindClientObjectByObjectId(21)!, false)!;
                    EnbUiPoint at = new(map.Content.X + shown.MapPositionX * map.Content.Width, map.Content.Y + shown.MapPositionY * map.Content.Height);
                    (mouse.X, mouse.Y) = ((float)(at.X / desk.Size.Width), (float)(at.Y / desk.Size.Height));
                    Pass();
                    asked.Targets.Clear();
                    Assert.True(EnbOwnInterface.Take(new EnbInputEvent { Key = 1, X = mouse.X, Y = mouse.Y }));
                    Pass(1);
                    Assert.True(EnbOwnInterface.Take(new EnbInputEvent { Key = 1, Flags = 0x1000, X = mouse.X, Y = mouse.Y }));
                    Pass();
                    Assert.Equal((press, "21"), (press, string.Join(' ', asked.Targets)));
                    for (int i = 0; i < 400 && client.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18; i++) Pass(1);
                    windows.OnAction(press);
                    Pass();
                    Assert.False(map.IsOpen);
                    for (int i = 0; i < 400 && client.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18; i++) Pass(1);
                }

                client.OwnDeeds = null;

                // Another sector: it is closed. And without the Modern UI it is retail's again: it waits for the bridge.
                windows.OnAction(0xC);
                Pass();
                client.IsLoading = true;
                chat.Maps.Follow();
                Assert.False(windows.StarMapA8!.Open7C || map.IsOpen);
                client.IsLoading = false;
                Pass(400);
                chat.Close();
                windows.OnAction(0xC);
                Assert.Same(windows.StarMapA8, windows.Waiting);
                Assert.Null(windows.StarMapA8.StarMapA0.Own);
            }
            finally
            {
                chat.Dispose();
                desk.Dispose();
                EnbSClientSequenceTests.End(client);
            }
        });
    }

    /// <summary>Behind a wormhole the sector map, opened with its key, takes a click. The release of an earlier press is lost, of either button, on the galaxy map and on a window that stays, with the
    /// picture of the loading between or without it; then the steps of a player, by the queue of the input as the client reads it. Which of the three clicks are heard.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AReleaseThatIsLostTakesNoClickOfTheMap()
    {
        using var around = new EnbSClientSequenceTests();
        var before = EnbInputHandlers.State;
        EnbSClientSequenceTests.With(rig =>
        {
            var client = EnbSClientSequenceTests.Start(rig, new Whole());
            var mouse = new NextModernChatTests.Mouse();
            var desk = new EnbOwnDesk(rig.Assets.Dx8!);
            var chat = new EnbOwnChat(desk, new EnbModernChatStore(), client);
            var keys = new Held();
            EnbInputHandlers.Keyboard = keys;
            EnbInputHandlers.State = new();
            try
            {
                client.IsLoading = false;
                client.SetMode(0);
                client.MainView1354!.OrbitalSector = 1;
                foreach (var thing in Sector.Prepend(new(9, 1, 0, 0, "Me")))
                {
                    var obj = EnbClientGameObject.Create(client, thing.Type, thing.Id);
                    NextOwnWorld.Place(obj, new(thing.X, thing.Y, 0));
                    NextOwnWorld.Name(obj, thing.Name);
                    if (thing.Type == 0x25) ((EnbDecorationAuxData*)obj.AuxDataTree)->AppearsInRadar.Value = 1;
                    client.AddGameObject(obj);
                    if (thing.Navigation) EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), 1e6f, 1, 1, 0);
                }

                EnbInputHandlers.Mouse = mouse;
                chat.Open();
                var asked = new Asked();
                client.OwnDeeds = asked;
                var gadgets = client.MainView1354.Gadgets2C!;
                void Pass(int frames = 3)
                {
                    for (int i = 0; i < frames; i++)
                    {
                        EnbGadget.RunInput(gadgets);
                        chat.Step();
                        client.Radar();
                        EnbSClientSequenceTests.Run(client, rig, 1);
                    }
                    NextModernChatTests.NoFault();
                }

                void Turn() { for (int i = 0; i < 400 && client.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18; i++) Pass(1); }
                void Go(EnbUiPoint at) => (mouse.X, mouse.Y) = ((float)(at.X / desk.Size.Width), (float)(at.Y / desk.Size.Height));
                void Queue(ushort button, bool down)
                {
                    keys.Key = down ? button : (ushort)0;
                    var e = new EnbInputEvent { Key = button, Flags = (ushort)(down ? 0 : 0x1000), X = mouse.X, Y = mouse.Y };
                    EnbInputHandlers.PutEvent(ref e);
                }

                Pass();
                var windows = (EnbPlayerWindows)client.Player1284!;
                var map = chat.Maps.Sector;
                string Click(bool withPause)
                {
                    var shown = EnbStarMapObjectPresentation.FindOrCreate(client.FindClientObjectByObjectId(21)!, false)!;
                    Go(new(map.Content.X + shown.MapPositionX * map.Content.Width, map.Content.Y + shown.MapPositionY * map.Content.Height));
                    Pass();
                    asked.Targets.Clear();
                    Queue(1, true);
                    if (withPause) Pass(1);
                    Queue(1, false);
                    Pass(4);
                    return asked.Targets.Count == 1 && asked.Targets[0] == 21 ? "heard" : "lost";
                }

                void Press(int id, bool opens)
                {
                    windows.OnAction(id);
                    Pass();
                    Turn();
                    Assert.Equal(opens, map.IsOpen);
                }

                var found = new List<string>();
                foreach (ushort button in new ushort[] { 1, 2 })
                    foreach (bool stays in new[] { false, true })
                        foreach (bool loads in new[] { true, false })
                            foreach (string how in new[] { "emptied", "never came", "one picture" })
                            {
                                if (stays) Go(new(chat.Windows[0].Bounds.Center.X, chat.Windows[0].Bounds.Center.Y));
                                else
                                {
                                    Assert.True(chat.Maps.ToggleGalaxy());
                                    Pass();
                                    Go(chat.Maps.Galaxy.Content.Center);
                                }

                                Pass();
                                Queue(button, true);
                                if (how != "one picture") Pass(1);
                                Queue(button, false);
                                if (how == "emptied") EnbInputHandlers.Flush();
                                else if (how == "never came") EnbInputHandlers.State.Read = EnbInputHandlers.State.Write;
                                if (loads)
                                {
                                    client.IsLoading = true;
                                    Pass(2);
                                    chat.Windows[0].Rest(true); // the picture of the loading
                                    client.IsLoading = false;
                                }
                                else if (!stays) chat.Maps.Galaxy.Close();

                                string holds = desk.Holder?.Name ?? "nobody";
                                Pass(1);
                                Turn();
                                Press(0xC, true);
                                string first = Click(true);
                                Press(0xC, false);
                                Press(0xC, true);
                                string second = Click(true);
                                Press(0xC, false);
                                Press(1, true);
                                string third = Click(true);
                                Press(1, false);
                                found.Add($"{(button == 1 ? "left" : "right")}, {(stays ? "a window that stays" : "the galaxy map")}, {(loads ? "loading" : "no loading")}, {how}: {holds}; {first} {second} {third}");
                                // The next round begins free.
                                foreach (ushort free in new ushort[] { 1, 2 })
                                {
                                    Go(new(chat.Windows[0].Bounds.Center.X, chat.Windows[0].Bounds.Center.Y));
                                    Queue(free, true);
                                    Pass(1);
                                    Queue(free, false);
                                    Pass(1);
                                }
                            }

                client.OwnDeeds = null;
                Assert.All(found, line => Assert.EndsWith("; heard heard heard", line));
            }
            finally
            {
                chat.Dispose();
                desk.Dispose();
                EnbSClientSequenceTests.End(client);
                EnbInputHandlers.State = before!;
            }
        });
    }

    /// <summary>The window that is moved, the corner it is made larger by, and the map that is dragged: with a release that is lost each stays where it was, and the mouse is free.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AReleaseThatIsLostEndsWhatIsDragged() => With(1, both =>
    {
        var before = EnbInputHandlers.State;
        EnbInputHandlers.State = new();
        try
        {
            both.Open();
            var gadgets = new EnbGadgetListManager();
            foreach (string what in new[] { "window", "corner", "map" })
            {
                (double, double, double, double, float, float) Now() => (both.Map.Bounds.X, both.Map.Bounds.Y, both.Map.Bounds.Width, both.Map.Bounds.Height, both.Pip.Eye68.X, both.Pip.Eye68.Y);
                var from = what switch { "window" => new EnbUiPoint(both.Map.Bounds.Right - 5, both.Map.Bounds.Y + 80), "corner" => both.At(EnbOwnMap.Sizing).Center, _ => both.In(.5, .5) };
                if (what == "map") both.Pip.Zoom(2f); // all of it is seen before, and there is nowhere to go
                both.Point(from);
                var start = Now();
                _keys.Key = 1;
                var e = new EnbInputEvent { Key = 1, X = both.Mouse.X, Y = both.Mouse.Y };
                EnbInputHandlers.PutEvent(ref e);
                EnbGadget.RunInput(gadgets);
                foreach (int by in new[] { 2, 10, 25 })
                {
                    both.Point(new(from.X + by, from.Y + by));
                    EnbGadget.RunInput(gadgets);
                }

                Assert.True(both.Desk.Holder == both.Map, what);
                _keys.Key = 0;
                EnbGadget.RunInput(gadgets);
                both.Pass();
                Assert.True(both.Desk.Holder is null, what);
                var end = Now();
                Assert.NotEqual((what, start), (what, end));
                both.Point(new(from.X + 60, from.Y + 40));
                EnbGadget.RunInput(gadgets);
                both.Pass();
                Assert.Equal((what, end), (what, Now()));
            }

            Assert.True(both.Kept.At.ContainsKey("Map") && both.Kept.Size.ContainsKey("Map")); // and it is kept so
        }
        finally { EnbInputHandlers.State = before!; }
    });

    /// <summary>"Zoom out further": as small as in the original window, all in its place, and back again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItGoesAsFarOutAsTheOriginal() => With(1, both =>
    {
        // What the original window shows at its smallest: twice what there is.
        both.World.Window.Open();
        both.Pass(3);
        both.Maps.Leave();
        both.World.Pass();
        for (int i = 0; i < 40; i++) both.Pip.Zoom(-.1f);
        Assert.Equal(.5f, both.Pip.Zoom58);
        var there = both.Pip.Range84;

        both.Open();
        var kept = new List<int>();
        both.Map.ChoiceChanged = () => kept.Add(both.Map.ShownNames);
        void Out()
        {
            both.Point(both.In(.03, .03)); // on nothing that would show its name
            for (int i = 0; i < 40; i++) both.Pip.Zoom(-.1f);
            both.Pass();
        }

        void Turn()
        {
            both.Click(EnbOwnWindow.Gear);
            both.Point(both.Desk.Menu.Entries.First(static e => e.Label == "Zoom out further").Bounds.Center);
            both.Press();
            // The tick turns at the click: opened again it looks the same.
            List<(Rect, object)> Seen() => [.. both.Desk.Menu.Shown.Select(static e => (e.Bounds, (object)e.Texture))];
            var here = both.Desk.Pointer;
            var clicked = Seen();
            both.Desk.Menu.Close();
            both.Click(EnbOwnWindow.Gear);
            both.Point(here);
            Assert.Equal(clicked, Seen());
            both.Desk.Menu.Close();
            both.Pass();
        }

        Out();
        Assert.Equal(1f, both.Pip.Zoom58);
        var names = both.Names();
        Turn();
        Out();
        var at = both.Pip.Place14;
        float wide = at.Width24 / both.Pip.Scale5C / there.X, high = at.Height28 / both.Pip.Scale5C / there.Y;
        Assert.Equal(2f, Math.Min(wide, high), 3);

        // All of it is there, with its names, in the middle, and cannot be drawn away.
        Assert.Equal(names, both.Names());
        foreach (var thing in Sector.Where(static t => t.Known && t.Navigation)) Assert.True(both.Map.Content.Contains(both.PlaceOf(thing.Id)), thing.Name);
        var eye = both.Pip.Eye68;
        both.Drag(false, both.In(.9, .9), both.In(.6, .6), both.In(.2, .2));
        Assert.Equal(eye, both.Pip.Eye68);
        both.Same("further out");

        Turn();
        Assert.Equal(1f, both.Pip.Zoom58);
        Assert.Equal([128 | 7, 7], kept);
        both.Map.Restore(128 | 7, false, 1);
        Assert.Equal(128 | 7, both.Map.ShownNames);
    });

    /// <summary>Made larger where it opened, before it was ever moved: its upper left corner stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void MadeLargerItKeepsItsCorner() => With(1, both =>
    {
        both.Open();
        var before = both.Map.Bounds;
        var corner = both.At(EnbOwnMap.Sizing).Center;
        both.Drag(false, corner, new(corner.X + 1, corner.Y + 1), new(corner.X + 60, corner.Y + 50));
        both.Same("larger");
        NextFixed.Is(both.Kept.Size["Map"]);
        Assert.Equal((before.X, before.Y, before.Width + 60, before.Height + 50), (both.Map.Bounds.X, both.Map.Bounds.Y, both.Map.Bounds.Width, both.Map.Bounds.Height));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsMovedAndMadeLargerAsToday() => With(1, both =>
    {
        both.Open();
        var from = new EnbUiPoint(both.Map.Bounds.Right - 5, both.Map.Bounds.Y + 80);
        both.Drag(false, from, new(from.X + 2, from.Y), new(from.X + 30, from.Y - 20), new(from.X + 55, from.Y + 40));
        both.Same("moved");
        NextFixed.Is(both.Kept.At["Map"]);
        both.Drag(false, from, new(9999, 9999));
        both.Same("into the corner");
        both.Drag(false, new(both.Map.Bounds.Right - 5, both.Map.Bounds.Y + 80), new(400, 200), new(-500, -500));
        both.Same("into the other one");
        var corner = both.At(EnbOwnMap.Sizing).Center;
        both.Drag(false, corner, new(corner.X + 1, corner.Y + 1), new(corner.X + 60, corner.Y + 50), new(corner.X + 90, corner.Y + 20));
        both.Same("larger");
        NextFixed.Is(both.Kept.Size["Map"]);
        corner = both.At(EnbOwnMap.Sizing).Center;
        both.Drag(false, corner, new(corner.X - 5, corner.Y), new(10, 10));
        both.Same("the smallest");
        corner = both.At(EnbOwnMap.Sizing).Center;
        both.Drag(false, corner, new(corner.X + 5, corner.Y), new(5000, 5000));
        both.Same("the largest");
    });
}
