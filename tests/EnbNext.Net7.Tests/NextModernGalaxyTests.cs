using System.Buffers.Binary;
using System.Reflection;
using EnbNext.Net7.Protocol;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernMapTests.Pair;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The galaxy map of the Modern UI on the ported client beside the earlier client's, with the installed galaxy: the panel, the flat plan element by element, and of the scene what the camera sees, what is under the mouse and which sector is lit.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernGalaxyTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly NextModernChatTests _globals = new();
    private readonly EnbKeyboardHandler? _keyboard = EnbInputHandlers.Keyboard;
    private readonly Held _keys = new();

    private sealed class Held : EnbKeyboardHandler
    {
        public ushort Key;
        public override bool Query(int key, int withModifiers) => key != 0 && key == Key;
    }

    public NextModernGalaxyTests()
    {
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        EnbInputHandlers.Keyboard = _keys;
        EnbPlayerRelationship.Forget();
    }

    public void Dispose()
    {
        EnbInputHandlers.Keyboard = _keyboard;
        EnbPlayerRelationship.Forget();
        _globals.Dispose();
    }

    /// <summary>The installed galaxy; the player knows two of three sectors.</summary>
    internal static byte[] MakeGalaxy()
    {
        byte[] raw = NextOwnWorld.InstalledGalaxy(), known = new byte[12 + 64];
        BinaryPrimitives.WriteUInt16LittleEndian(known, (ushort)known.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(known.AsSpan(2), 0x97);
        BinaryPrimitives.WriteInt32LittleEndian(known.AsSpan(4), 3);
        BinaryPrimitives.WriteInt32LittleEndian(known.AsSpan(8), 64);
        for (int i = 0; i < 512; i++) if (i % 3 != 0) known[12 + i / 8] |= (byte)(1 << i % 8);
        return [.. raw, .. known];
    }

    private void With(double scale, Action<Pair> body) => Rig.With(rig =>
    {
        byte[] galaxy = MakeGalaxy();
        uint here = Net7GalaxyMapCodec.DecodeCurrentGeometry(galaxy).Sectors.First(s => s.Name == "Saturn").SectorHashId;
        using var both = new Pair(rig, scale, [], galaxy, here);
        EnbInputHandlers.Keyboard = _keys;
        both.Open();
        Settle(both);
        body(both);
    });
    private static uint IdOf(Pair both, string sector) => both.Data!.Sectors.First(s => s.Name == sector).SectorHashId;

    // The cameras are at the end of their way.
    private static void Settle(Pair both)
    {
        for (int i = 0; i < 4; i++)
        {
            both.World.Rig.Pass(100_000);
            EnbOwnInterface.Draw(null!);
        }
        NextModernChatTests.NoFault();
        both.Pass();
    }

    private static void Same(Pair both, string what)
    {
        both.Same(what);
        if (both.Maps.Galaxy.IsFlat) SamePlan(both, what);
        else SameScene(both, what);
    }

    /// <summary>The same places are seen from the same side, the mouse is on the same thing, the same sectors are lit.</summary>
    private static void SameScene(Pair both, string what)
    {
        var pip = both.Maps.Galaxy.Pip!;
        ref readonly var at = ref pip.Focus58.Place00;
        NextFixed.Is(pip.Focus58.Distance30);
        NextFixed.Is(at.M11, at.M22, at.M33, at.M32);
        var under = pip.Map54!.Under;

        NextFixed.Is(what, both.Data!.Gates, what, under.System is { } system, under.Sector is { } sector, under.Gate is { } way);
        int looked = 0;
        foreach (var record in both.Data!.Sectors)
        {
            if (!EnbGalaxyMapSectorPart.Find(pip.Map54.Sectors44, record.SectorHashId, out var part)) continue;
            NextFixed.Is(what, record.Name, (what, record.Name, !part!.RenderObject!.IsHidden()));
            looked++;
            var info = part.RenderObject.GetMaterialInfo()!;
            var here = info.VertexMaterials[0]!.GetEmissive();
            info.ReleaseRef();
        }
        Assert.True(looked > 50, looked.ToString());
        SameNames(both, what);
        Assert.Single(both.Shown.Elements.OfType<EnbOwnView>());
        Assert.Empty(both.Shown.Elements.OfType<EnbOwnLine>());
    }

    /// <summary>The names of the sectors: whose come up, where, which way they run, and in which colour.</summary>
    private static void SameNames(Pair both, string what)
    {
        foreach (var record in both.Data!.Sectors)
        {
            if (!EnbGalaxyMapSectorPart.Find(both.Maps.Galaxy.Pip!.Map54!.Sectors44, record.SectorHashId, out var part)) continue;
            var name = part!.Name!;
            bool isSeen = name.PeekScene() is not null && name.Field440 != 2;
            NextFixed.Is(what, record.Name, (what, record.Name, isSeen));
            if (!isSeen) continue;
            name.ValidateTransform();
            var at = name.Transform;
        }
    }

    /// <summary>Each element of the plan in its order, on the same pixels, and the lines of the gates.</summary>
    private static void SamePlan(Pair both, string what)
    {
        var map = both.Shown.Content;
        NextFixed.Window(what, both.Shown);
        double scale = both.Desk.Scale;

        var lines = both.Shown.Elements.OfType<EnbOwnLine>().ToList();
        NextFixed.Is(what, (what, lines.Count));
        // Under all of it.
        var order = both.Shown.Elements.ToList();
        NextFixed.Is(order.FindLastIndex(e => e is EnbOwnLine));
        Assert.True(lines.Count > 50);
        double across = 640 / both.Desk.Size.Width, down = 480 / both.Desk.Size.Height;
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheGalaxyIsAsToday(double scale) => With(scale, both =>
    {
        foreach (int view in new[] { 0, 1 })
        {
            if (view == 1) both.Click(EnbOwnGalaxyMap.View, 1);
            both.Sounds.Clear();
            Same(both, "view " + view);
            foreach (var hit in both.Shown.Hits.Where(h => h.Part != EnbOwnMap.Map).ToArray())
            {
                both.Over(hit.Part, hit.Index);
                Same(both, view + " over " + both.IdOf(hit.Part, hit.Index));
            }
        }
        Assert.True(both.Maps.Galaxy.IsFlat);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AClickOnThePanelDoesWhatItDoesToday() => With(1.25, both =>
    {
        int kept = 0;
        both.Maps.Galaxy.ChoiceChanged = () => kept++;
        void Do(string what, int part, int index = 0, bool right = false)
        {
            both.Sounds.Clear();
            both.Click(part, index, right);
            Settle(both);
            Same(both, what);
            NextFixed.Is((what, string.Join(' ', both.Sounds)));
        }

        // What the help says is what the mouse does (TheMouseMovesTheGalaxyAsToday), and it is not cut.
        double small = 11 * Math.Max(.75, both.Desk.Size.Height / 1080);
        foreach (string line in new[] { "Drag to move, Ctrl and drag to turn.", "Wheel to zoom, click a sector for a route." })
        {
            var slot = new EnbModernTextSlot();
            var image = both.Desk.Font!.Render(slot, line, (float)(small * both.Desk.Scale), new(.6f, .66f, .82f))!;
            Assert.Contains(both.Shown.Elements.OfType<EnbInterfaceTextElement>(), e => e.Texture.Width == image.Width && e.Texture.Pixels.Span.SequenceEqual(image.Pixels.Span));
        }

        Do("the view it has", EnbOwnGalaxyMap.View, 0);
        Assert.Equal(0, kept);
        Do("the background", EnbOwnMap.Background);
        Do("flat", EnbOwnGalaxyMap.View, 1);
        Assert.Equal(2, kept);
        Do("flat, home", EnbOwnGalaxyMap.Home);
        Assert.True(both.Maps.Galaxy.Plan.Scale > 0);
        Do("in 3D again", EnbOwnGalaxyMap.View, 0);
        Do("home", EnbOwnGalaxyMap.Home, 0, true);
        Do("flat again: all of it", EnbOwnGalaxyMap.View, 1);
        both.Route(null, [], "");
        both.Pass();
        Same(both, "no route");
        uint to = IdOf(both, "Jupiter"), here = IdOf(both, "Saturn");
        both.Route(to, [here, to], "Next sector: Jupiter");
        both.Pass();
        Same(both, "a route");
        Do("the wiki", EnbOwnMap.Wiki, (int)to);
                Assert.Equal(["Jupiter"], both.Wikis);
        Do("in 3D with a route", EnbOwnGalaxyMap.View, 0);
        Do("cleared", EnbOwnMap.ClearRoute);
        Assert.Null(both.Routes.Destination);
        both.Click(EnbOwnMap.Exit);
        NextFixed.Is(both.Shown.IsOpen, both.Maps.Galaxy.Pip!.Active40);
    });

    /// <summary>The three sectors that nobody knows (EnbNextGalaxy) are in neither view, and in both when he is in one. The client's own map has them all.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatNobodyKnowsIsOnNeitherView() => With(1, both =>
    {
        uint[] three = [4540, 4545, 4550];
        var galaxy = both.Maps.Galaxy;
        int InSpace() => three.Count(id => EnbGalaxyMapSectorPart.Find(galaxy.Pip!.Map54!.Sectors44, id, out _));
        int Flat() => three.Count(id => galaxy.Plan.Sectors.Any(s => s.Id == id));
        Assert.Equal((0, 0), (InSpace(), Flat()));
        Assert.True(galaxy.Plan.Sectors.Length > 50);
        var retails = new EnbGalaxyMapRender(both.World.Client.Galaxy12A0);
        retails.Step(false);
        Assert.Equal(3, three.Count(id => EnbGalaxyMapSectorPart.Find(retails.Sectors44, id, out _)));
        retails.Destroy();
        both.World.Client.MainView1354!.OrbitalSector = 4545;
        Settle(both);
        Assert.Equal((1, 1), (InSpace(), Flat()));
    });

    /// <summary>The player's keys for a larger and a smaller map, though the client's own window, which has them, is closed; as long as one is held. And Escape.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysMakeItLargerAndCloseIt() => With(1, both =>
    {
        EnbInputEvent Of(int way)
        {
            for (ushort key = 1; key < 0x100; key++)
                foreach (ushort flags in new ushort[] { 0, 0x100, 0x200, 0x400 })
                {
                    var e = new EnbInputEvent { Key = key, Flags = flags };
                    if (both.Maps.ZoomOf(in e) == way) return e;
                }
            throw new InvalidOperationException("no key");
        }

        Assert.False(both.World.Window.Open7C);
        foreach (bool flat in new[] { false, true })
        {
            if (flat) both.Click(EnbOwnGalaxyMap.View, 1);
            float Size() => flat ? both.Maps.Galaxy.Plan.Scale : 1 / both.Maps.Galaxy.Pip!.Focus58.Distance30;
            var larger = Of(1);
            float before = Size();
            _keys.Key = larger.Key;
            Assert.True(EnbOwnInterface.Take(larger));
            both.Now += 100;
            both.Pass(1);
            Assert.True(Size() > before * 1.05f, $"{flat} {before} {Size()}");
            _keys.Key = 0;
            both.Now += 100;
            both.Pass(1);
            before = Size();
            both.Now += 100;
            both.Pass(1);
            Assert.Equal(before, Size());
            var smaller = Of(-1);
            _keys.Key = smaller.Key;
            Assert.True(EnbOwnInterface.Take(smaller));
            both.Now += 100;
            both.Pass(1);
            _keys.Key = 0;
            Assert.True(Size() < before * .95f, $"{flat} {before} {Size()}");
        }

        both.Pass();
        Assert.True(both.Put(0x1B));
        Assert.False(both.Shown.IsOpen);
    });

    /// <summary>Another galaxy and another shape of the picture lay the plan out anew, the shape shows all of it again. A gate sector (type 11) is on it, a planet's (5) is not; a system stands where its scale puts it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlanIsReadAndLaidOutAnew() => With(1, both =>
    {
        var plan = new EnbOwnGalaxyPlan();
        var galaxy = both.Routes.Galaxy!;
        var map = both.World.Client.Galaxy12A0;
        void Read(double width)
        {
            Assert.True(plan.Read(null, map));
            plan.LayOut(width, 600);
            Assert.Empty(plan.Boxes);
            Assert.True(plan.Read(galaxy, map));
            Assert.False(plan.Read(galaxy, map));
            plan.LayOut(width, 600);
            plan.FitOnce();
        }

        Assert.True(plan.Read(galaxy, map));
        Read(800);
        int count = plan.Boxes.Length;
        Assert.True(count > 50);
        plan.Zoom(.3f);
        float zoomed = plan.Scale;
        plan.LayOut(801, 600);
        plan.FitOnce();
        Assert.Equal(zoomed, plan.Scale);
        plan.LayOut(1600, 600);
        plan.FitOnce();
        float all = plan.Scale;
        Assert.NotEqual(zoomed, all);
        plan.Fit();
        Assert.Equal(plan.Scale, all);

        EnbGalaxyMapSector* sector = null;
        EnbGalaxyMapSystem* system = null;
        foreach (nint slot in map->Data.AllData04.Entries)
        {
            if (slot == 0) continue;
            var kind = ((EnbGalaxyMapEntry*)slot)->Vt->Kind;
            if (kind == EnbGalaxyMapKind.Sector && ((EnbGalaxyMapSector*)slot)->Type24 is 6 or 7 or 8) sector = (EnbGalaxyMapSector*)slot;
            if (kind == EnbGalaxyMapKind.System && ((EnbGalaxyMapSystem*)slot)->Position2C != default) system = (EnbGalaxyMapSystem*)slot;
        }

        Assert.True(sector != null && system != null);
        sector->Type24 = 11;
        Read(800);
        Assert.Equal(count, plan.Boxes.Length);
        sector->Type24 = 5;
        Read(800);
        Assert.Equal(count - 1, plan.Boxes.Length);
        system->Scale38 *= 2;
        Read(800);
        Assert.Equal(EnbGalaxyMapClient.PlaceOfSystem(map, system->Position2C * system->Scale38), plan.Systems.First(s => s.Id == system->HashId0C).At);
    });

    /// <summary>A line is as wide as the earlier client's: its width is one of the 480 lines of the old screen, so on a wide screen one that goes down is wider than one that goes across.</summary>
    [Fact]
    public void ALineIsAsWideAsToday()
    {
        var fill = EnbModernIcons.Fill(new(1, 1, 1), 255);
        EnbUiRect all = new(0, 0, 1920, 1080);
        var across = new EnbOwnLine().Show(new(100, 100), new(400, 100), 3, fill, all, new(1920, 1080)).Corners;
        Assert.Equal((0, 3), (Math.Round(across[0].X - across[1].X, 3), Math.Round(Math.Abs(across[0].Y - across[1].Y), 3)));
        var down = new EnbOwnLine().Show(new(100, 100), new(100, 400), 3, fill, all, new(1920, 1080)).Corners;
        Assert.Equal((4, 0), (Math.Round(Math.Abs(down[0].X - down[1].X), 3), Math.Round(down[0].Y - down[1].Y, 3)));
        Assert.Null(new EnbOwnLine().Show(new(5, 5), new(5, 5), 3, fill, all, new(1920, 1080)).Fill);
    }

    /// <summary>A sector and a system by its name, in the scene and on the plan, in sight and out of it; and the route to what was found.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatIsFoundIsShownAsToday(bool flat) => With(1, both =>
    {
        if (flat)
        {
            both.Click(EnbOwnGalaxyMap.View, 1);
            both.Click(EnbOwnGalaxyMap.Home);
        }

        both.Route(null, [], "");
        foreach (string text in new[] { "ju", "bet", "sys", "sat" })
        {
            both.Click(EnbOwnWindow.Line);
            while (both.Shown.Search.Text.Length > 0) both.Put(8);
            both.Type(text);
            Same(both, "typed " + text);
            Assert.NotEmpty(both.Shown.FoundNames);
            NextFixed.Is(both.Shown.FoundNames);
            both.Click(EnbOwnMap.Match, 0);
            Assert.Contains(both.Shown.Elements.OfType<EnbInterfaceTextElement>(), e => e.Texture.Width == e.Texture.Height && e.Texture.Width > 4 && e.Clip == both.Shown.Content);
            Settle(both);
            both.Over(EnbOwnMap.Exit);
            Same(both, "found by " + text);
            if (!flat) NextFixed.Is(both.Maps.Galaxy.Pip!.Map54!.Lit);
        }
        if (!flat)
        {
            // While the mouse is on something else, what was found is not lit.
            uint lit = both.Maps.Galaxy.Pip!.Map54!.Lit;
            bool isOnOther = false;
            for (int i = 0; i < 400 && !isOnOther; i++)
            {
                both.Point(both.In((i % 20 + .5) / 20, (i / 20 + .5) / 20));
                both.Pass(1);
                isOnOther = both.Maps.Galaxy.Pip.Map54.Under is { Sector: null, System: { } system } && system.System->HashId0C != both.Data!.Sectors.First(s => s.SectorHashId == lit).Field2;
            }

            Assert.True(isOnOther);
            Same(both, "on something else than what was found");
        }

        both.Click(EnbOwnGalaxyMap.PlanFound);
        Same(both, "planned to what was found");
        Assert.NotNull(both.Routes.Destination);
        NextFixed.Is(both.Routes.Destination);
        both.Click(EnbOwnWindow.Line);
        Assert.True(both.Put(0x1B));
        both.Pass();
        Assert.True(both.Shown.IsOpen);
        both.Now += 3000;
        both.Pass();
        Assert.DoesNotContain(both.Shown.Elements.OfType<EnbInterfaceTextElement>(), e => e.Texture.Width == e.Texture.Height && e.Texture.Width > 4 && e.Clip == both.Shown.Content);
    });

    /// <summary>What is offered for a found sector goes with the search: when its text is emptied and when the map closes. The planned route stays.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEmptySearchHasFoundNothing(bool flat) => With(1, both =>
    {
        if (flat) both.Click(EnbOwnGalaxyMap.View, 1);
        both.Route(null, [], "");
        both.Pass();
        bool Offers() => both.Shown.Hits.Any(h => h.Part == EnbOwnGalaxyMap.PlanFound || (h.Part, h.Index) == (EnbOwnMap.Wiki, 2));
        void Search()
        {
            both.Click(EnbOwnWindow.Line);
            both.Type("jupi");
            both.Click(EnbOwnMap.Match, 0);
            Assert.True(Offers());
        }

        Assert.False(Offers());
        Search();
        both.Click(EnbOwnWindow.Line);
        while (both.Shown.Search.Text.Length > 0)
        {
            Assert.True(Offers());
            both.Put(8);
            both.Pass();
        }
        Assert.False(Offers());
        if (!flat) Assert.Equal(0u, both.Maps.Galaxy.Pip!.Map54!.Lit);

        Search();
        both.Click(EnbOwnWindow.Line);
        Assert.True(both.Put(0x1B));
        both.Pass();
        Assert.False(Offers());

        Search();
        both.Click(EnbOwnGalaxyMap.PlanFound);
        uint? to = both.Routes.Destination;
        Assert.NotNull(to);
        Assert.False(both.Maps.ToggleGalaxy());
        both.Maps.Follow();
        both.Open();
        Assert.Equal(("", false, to), (both.Shown.Search.Text, Offers(), both.Routes.Destination));
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AQuietFrameMakesNothing(bool flat) => With(1, both =>
    {
        if (flat) both.Click(EnbOwnGalaxyMap.View, 1);
        uint to = IdOf(both, "Jupiter"), here = IdOf(both, "Saturn");
        both.Route(to, [here, to], "Next sector: Jupiter");
        both.Point(both.In(.5, .5));
        both.Pass();
        void Frame()
        {
            both.Now += 16;
            both.Maps.Follow();
            both.World.Rig.Pass(16);
            EnbOwnInterface.Draw(null!);
        }

        for (int i = 0; i < 900; i++) Frame();
        EnbAllocations.None(300, Frame);
        NextModernChatTests.NoFault();
        Assert.True(both.Shown.IsOpen && both.Shown.Elements.Count() > 20);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredTimesOpenedLeavesNothing() => With(1, both =>
    {
        (uint, int, int) before = default;
        for (int round = 0; round < 104; round++)
        {
            both.Click(EnbOwnGalaxyMap.View, round % 2);
            Assert.True(both.Maps.Galaxy.Pip!.Active40);
            Assert.False(both.Maps.ToggleGalaxy());
            both.Maps.Follow();
            Assert.False(both.Shown.IsOpen || both.Maps.Galaxy.Pip.Active40);
            Assert.Null(both.Maps.Galaxy.Pip.Map54!.Mark!.PeekScene());
            if (round % 10 == 0)
            {
                both.Maps.Leave();
                Assert.Null(both.Maps.Galaxy.Pip);
            }
            EnbWW3D.MeshRenderer!.DrainPendingDeletes(); // what nobody uses any more waits for the next picture
            var drawn = EnbRendererLists.Held();
            (uint, int, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks() - drawn.Blocks, EnbManagedHandles.Live - drawn.Handles, EnbMaterialBlocks.LiveOfThread);
            if (round == 12) before = now;
            else if (round > 12 && round % 10 == 2) Assert.Equal(before, now);
            both.Open();
        }
    });

    private sealed class Station : IEnbCockpitView
    {
        public IEnbCockpitObject174? Object174 => null;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
    }

    private sealed class Whole : EnbSClient
    {
        public void Radar() => UpdateStation();
    }

    /// <summary>The ported client itself: its key opens the galaxy beside the sector map and closes it, also in a station; the bridge turns home when both are closed; another sector and what closes all windows close it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientsOwnKeyOpensIt()
    {
        using var around = new EnbSClientSequenceTests();
        EnbSClientSequenceTests.With(rig =>
        {
            var client = (Whole)EnbSClientSequenceTests.Start(rig, new Whole());
            var desk = new EnbOwnDesk(rig.Assets.Dx8!);
            var chat = new EnbOwnChat(desk, new EnbModernChatStore(), client);
            try
            {
                client.IsLoading = false;
                client.SetMode(0);
                NextOwnWorld.PutGalaxy(client, MakeGalaxy());
                EnbInputHandlers.Mouse = new NextModernChatTests.Mouse();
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

                void Turned()
                {
                    for (int i = 0; i < 400 && client.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18; i++) Pass(1);
                }

                Pass();
                var windows = (EnbPlayerWindows)client.Player1284!;
                var (galaxy, sector) = (chat.Maps.Galaxy, chat.Maps.Sector);
                Assert.True(windows.OnAction(0xD));
                Assert.True(galaxy.IsOpen && windows.Waiting is null && !windows.StarMapA8!.Open7C, "at once, and without the client's window");
                Pass();
                Assert.Equal(galaxy.Pip!.Scene08, galaxy.Elements.OfType<EnbOwnView>().Single().Scene);
                Assert.True(galaxy.Pip.Map54!.Sectors44.Count > 50);
                int goal = client.Bridge128C!.CameraIndex18;
                Turned();
                Assert.True(windows.OnAction(0xC));
                Pass();
                Assert.True(galaxy.IsOpen && sector.IsOpen);
                Turned();
                Assert.True(windows.OnAction(0xC));
                Pass();
                Assert.True(galaxy.IsOpen && !sector.IsOpen && client.Bridge128C.CameraIndex18 == goal);
                Turned();
                Assert.True(windows.OnAction(0xD));
                Assert.False(galaxy.IsOpen);
                Assert.NotEqual(goal, client.Bridge128C.CameraIndex18);
                Turned();
                // The button of the sector map: it opens, and then comes to the front.
                windows.OnAction(0xC);
                Pass();
                Turned();
                sector.OpenGalaxy!();
                Pass();
                Assert.True(galaxy.IsOpen);
                sector.Open();
                Assert.Equal(sector, desk.WindowAt(new(sector.Bounds.Right - 5, sector.Bounds.Bottom - 40)));
                sector.OpenGalaxy();
                Assert.Equal(galaxy, desk.WindowAt(new(sector.Bounds.Right - 5, sector.Bounds.Bottom - 40)));
                windows.CloseAll();
                Pass();
                Assert.False(galaxy.IsOpen || sector.IsOpen);
                Turned();
                windows.OnAction(0xD);
                Pass();
                client.IsLoading = true;
                chat.Maps.Follow();
                Assert.False(galaxy.IsOpen);
                client.IsLoading = false;
                Pass();
                Turned();
                // In a station the sector map has nothing to show, and the galaxy has.
                var space = client.ActiveView1350;
                client.ActiveView1350 = client.CockpitView135C = new Station();
                Assert.True(client.IsInAvatarPresentation);
                windows.OnAction(0xD);
                chat.Maps.Follow();
                Assert.True(galaxy.IsOpen && client.Bridge128C.CameraIndex18 != goal);
                windows.OnAction(0xD);
                Assert.False(galaxy.IsOpen);
                windows.OnAction(0xC);
                Assert.False(windows.StarMapA8!.Open7C);
                (client.ActiveView1350, client.CockpitView135C) = (space, null);
                // Without the Modern UI it is retail's again.
                chat.Close();
                Assert.Null(galaxy.Pip);
                windows.OnAction(0xD);
                Assert.Same(windows.StarMapA8, windows.Waiting);
            }
            finally
            {
                chat.Dispose();
                desk.Dispose();
                EnbSClientSequenceTests.End(client);
            }
        });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMouseMovesThePlanAsToday() => With(1, both =>
    {
        both.Click(EnbOwnGalaxyMap.View, 1);
        both.Route(null, [], "");
        both.Drag(false, both.In(.5, .5), both.In(.52, .5), both.In(.7, .6), both.In(.6, .7));
        Same(both, "dragged");
        var line = both.Shown.Elements.OfType<EnbOwnLine>().First();
        void Wheel(int way, int times)
        {
            for (int i = 0; i < times; i++)
            {
                both.Point(both.In(.4, .4));
                Assert.True(both.Put((ushort)(way > 0 ? 0x101 : 0x102)));
                both.Pass();
                Same(both, $"wheel {way} {i}");
            }
        }

        // To the largest, and to the smallest, where a long way leads to the edge.
        Wheel(1, 10);
        Assert.Same(line, both.Shown.Elements.OfType<EnbOwnLine>().First());
        both.Drag(false, both.In(.2, .2), both.In(.22, .2), both.In(.9, .9), both.In(.2, .2), both.In(.9, .9));
        Same(both, "far");
        Wheel(-1, 13);
        both.Drag(false, both.In(.2, .2), both.In(.22, .2), both.In(.9, .9), both.In(.2, .2), both.In(.9, .9));
        both.Drag(false, both.In(.1, .1), both.In(.12, .1), both.In(.9, .9));
        Same(both, "at one edge");
        for (int i = 0; i < 3; i++) both.Drag(false, both.In(.9, .9), both.In(.88, .9), both.In(.1, .1));
        Same(both, "at the other edge");
        both.Drag(true, both.In(.5, .5), both.In(.5, .48), both.In(.5, .4), both.In(.5, .45));
        Same(both, "the right button");
        both.Click(EnbOwnGalaxyMap.Home);
        var box = both.Maps.Galaxy.Plan.Boxes.First(b => b.Sector.Name != "Saturn" && both.Shown.Content.Contains(both.Maps.Galaxy.Plan.On(both.Shown.Content, b.Bounds).Center));
        both.Point(both.Maps.Galaxy.Plan.On(both.Shown.Content, box.Bounds).Center);
        both.Pass();
        Same(both, "over a sector");
        // From one sector to the next, both on the map.
        foreach (var next in both.Maps.Galaxy.Plan.Boxes.Where(b => both.Shown.Content.Contains(both.Maps.Galaxy.Plan.On(both.Shown.Content, b.Bounds).Center)).Take(3).Append(box).ToArray())
        {
            both.Point(both.Maps.Galaxy.Plan.On(both.Shown.Content, next.Bounds).Center);
            both.Pass(1);
            Same(both, "over " + next.Sector.Name);
        }

        both.Sounds.Clear();
        both.Press();
        NextFixed.Is((box.Sector.Id, box.Sector.Id), both.Routes.Destination);
        NextFixed.Is((object)both.Sounds);
        Assert.Equal(["TextClick03.wav"], both.Sounds);
        both.Route(null, [], "");
        both.Point(Enumerable.Range(1, 99).Select(i => both.In(i / 100.0, .5)).First(p => both.Maps.Galaxy.Plan.Under(both.Shown.Content, p) is null));
        both.Press();
        Assert.Null(both.Routes.Destination);
        both.Press(true);
        both.Route(null, [], "");
        both.Pass();
        Same(both, "all of it");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMouseMovesTheGalaxyAsToday() => With(1, both =>
    {
        both.Drag(false, both.In(.5, .5), both.In(.52, .5), both.In(.55, .52), both.In(.56, .5));
        Same(both, "dragged");
        for (int i = 0; i < 4; i++)
        {
            both.Point(both.In(.4, .4));
            Assert.True(both.Put(0x102));
            both.Pass();
            Same(both, "wheel " + i);
        }
        both.Drag(true, both.In(.5, .5), both.In(.5, .48), both.In(.5, .4), both.In(.5, .45));
        Same(both, "the right button");
        // With control it turns, by either button.
        void Turn(bool right)
        {
            ushort button = (ushort)(right ? 2 : 1);
            both.Point(both.In(.5, .5));
            _keys.Key = 0x11;
            Assert.True(both.Put(button));
            foreach (var to in new[] { both.In(.52, .5), both.In(.6, .45), both.In(.55, .55) })
            {
                (both.Mouse.X, both.Mouse.Y) = ((float)(to.X / both.Desk.Size.Width), (float)(to.Y / both.Desk.Size.Height));
                both.Pass(1);
            }

            Assert.True(both.Put(button, 0x1000));
            _keys.Key = 0;
            both.Pass();
            both.Point(both.In(.54, .55));
            Same(both, right ? "turned with the right button" : "turned");
        }

        Turn(false);

        // Each kind of thing there is under the mouse, and a click of each button on it.
        var kinds = new HashSet<string>();
        for (int y = 1; y < 12; y++)
            for (int x = 1; x < 12; x++)
            {
                both.Point(both.In(x / 12.0, y / 12.0));
                both.Pass(1);
                Same(both, $"at {x} {y}");
                var under = both.Maps.Galaxy.Pip!.Map54!.Under;
                string kind = under.Sector is not null ? "sector" : under.System is not null ? "system" : under.Gate is not null ? "gate" : "none";
                if (!kinds.Add(kind)) continue;
                foreach (bool right in new[] { false, true })
                {
                    both.Press(right);
                    Settle(both);
                    Same(both, $"{kind}, {(right ? "right" : "left")}");
                    both.Point(both.In(x / 12.0, y / 12.0));
                }
            }
        Assert.True(kinds.Count >= 3, string.Join(' ', kinds));
        // With the planner a sector is where the player wants to go, and the camera stays.
        both.Click(EnbOwnGalaxyMap.Home);
        Settle(both);
        both.Route(null, [], "");
        var pip = both.Maps.Galaxy.Pip!;
        var home = both.Data!.Sectors.First(s => s.Name == "Saturn");
        uint jupiter = both.Data.Sectors.First(s => s.Field2 == home.Field2 && s != home && pip.PlaceInPicture(pip.FindPlace(s.SectorHashId, false)!.Value) is { X: > .05f and < .95f, Y: > .05f and < .95f }).SectorHashId;
        var at = pip.PlaceInPicture(pip.FindPlace(jupiter, false)!.Value)!.Value;
        both.Point(both.In(at.X, at.Y));
        both.Pass();
        Assert.Equal(jupiter, pip.Map54!.Under.Sector!.Sector->HashId0C);
        both.Sounds.Clear();
        both.Press();
        NextFixed.Is((jupiter, jupiter), both.Routes.Destination);
        NextFixed.Is((object)both.Sounds);
        both.Route(null, [], "");
        both.Pass();
        Same(both, "a sector for the planner");
        Turn(true);
    });
}
