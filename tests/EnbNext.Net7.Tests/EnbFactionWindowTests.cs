using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Station = EnbNext.Net7.Tests.EnbAnalyzeWindowTests.Station;

namespace EnbNext.Net7.Tests;

/// <summary>What the factions think of the player (ui_faction.cpp) and what one of them is about (ui_faction_panel.cpp), on the installed models tsi30a and TSI30B with the installed names of cfaction_t.ini. The client makes the window with that of the
/// character: EnbSClientSequenceTests.TheWindowOfTheCharacterOpensInTheClient.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbFactionWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbFactionWindowTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, _) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    private static void With(Action<Rig, EnbItemsTestWorld, Station> body) => EnbAnalyzeWindowTests.With((rig, world, station, _) =>
    {
        world.AddPlayer();
        s_sounds.Clear();
        body(rig, world, station);
        Assert.Empty(rig.Said);
    });

    private static EnbReputationAuxData* Reputation(EnbItemsTestWorld world) => &((EnbLocalPlayerAuxData*)world.Tree)->Reputation;

    private static void Give(EnbItemsTestWorld world, int place, string key, int order, float reaction)
    {
        var faction = (EnbFactionAuxData*)Reputation(world)->Faction.Begin[place];
        EnbAnalyzeWindowTests.SetText(&faction->Name, key);
        EnbItemsTestWorld.Set(&faction->Order, order);
        EnbItemsTestWorld.Set(&faction->Reaction, reaction);
    }

    // None of them has a number that is asked for.
    private static void Empty(EnbItemsTestWorld world)
    {
        for (int i = 0; i < Reputation(world)->Faction.Count; i++) Give(world, i, "", 99, 0f);
        EnbAnalyzeWindowTests.SetText(&Reputation(world)->Affiliation, "Enforcers");
    }

    private static EnbFactionWindow Make(EnbItemsTestWorld world, Station station)
    {
        var window = new EnbFactionWindow(world);
        window.Load();
        window.SetView(station, false);
        return window;
    }

    private static void Free(EnbFactionWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Known(EnbItemsTestWorld world) => world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);

    private static void Frame(Rig rig, EnbItemsTestWorld world, EnbUiView view)
    {
        rig.Pass(20);
        world.Now += 20;
        view.UpdateView();
    }

    private static string Tip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));
    private static string Rows(EnbFactionWindow window) => string.Join(" | ", Enumerable.Range(0, 6).Select(i => window.GetRow(i)!).Where(r => r.IsEnabled()).Select(r => Rig.TextOf(r.Text34!).TrimEnd()));
    private static string Lines(EnbFactionWindow window, string name)
    {
        var set = EnbAttachedTexts.Instance!.Peek(window.PanelAC!.Mesh84.Model1C)!;
        var lines = new List<string>();
        while (set.Find(Encoding.ASCII.GetBytes($"{name}_{lines.Count}\0")) is { } line) lines.Add(Rig.TextOf(line).Trim());
        return string.Join(" ", lines).Trim();
    }
    private static string Flat(string text) => string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string NameOf(string key, bool about = false)
    {
        EnbHeapString text = default;
        text.Construct();
        text.AssignManaged(key);
        var found = about ? EnbFactionNames.FindDescription(&text) : EnbFactionNames.FindName(&text);
        string said = Encoding.Latin1.GetString(found->Span);
        text.Destruct();
        return said;
    }

    // The installed keys, as the server sends them.
    private static string[] Keys(Rig rig)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(rig.Files, "cfaction_t.ini");
        var keys = new List<string>();
        for (var node = ini.FirstSection; node is { } section; node = section.Next)
            if (Encoding.Latin1.GetString(section.Name) is { Length: > 0 } key && NameOf(key).Length > 0) keys.Add(key);
        return [.. keys];
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreInTheInstalledModels() => With((rig, world, station) =>
    {
        Empty(world);
        var window = Make(world, station);
        var (model, panel) = (window.Mesh84.Model1C!, window.PanelAC!.Mesh84.Model1C!);
        Assert.Equal(("TSI30A", "TSI30B"), (model.GetName()!.ToUpperInvariant(), panel.GetName()!.ToUpperInvariant()));
        for (int i = 0; i < 6; i++)
        {
            var part = model.GetSubObjectByName($"HIGHLIGHT{i:00}");
            Assert.NotNull(part);
            var row = window.GetRow(i)!;
            Assert.Same(part, row.Object30);
            part.ReleaseRef();
            Assert.True(row.Love74!.Present60 && row.Hate78!.Present60, $"{i}");
            Assert.Same(EnbAttachedTexts.Instance!.Peek(model)!.Find(Encoding.ASCII.GetBytes($"NAME{i:00}_TSI30A")), row.Text34);
            Assert.Equal((5u, 5u), (row.EventMask10, row.Looks60));
            Assert.Equal((0f, 0f), (row.Love74!.Value68, row.Hate78!.Value68));
            Assert.EndsWith($"LOVE_BAR{i:00}", row.Love74.Object30!.GetName()!.ToUpperInvariant());
            Assert.EndsWith($"HATE_BAR{i:00}", row.Hate78.Object30!.GetName()!.ToUpperInvariant());
        }
        Assert.NotNull(EnbAttachedTexts.Instance!.Peek(model)!.Find("AFFILIATED_TSI30A"u8));
        foreach (string name in new[] { "WRAP_NAME_TSI30B", "WRAP_DESC_TSI30B" }) Assert.NotNull(EnbAttachedTexts.Instance.Peek(panel)!.Find(Encoding.ASCII.GetBytes(name)));
        foreach (var (robj, name) in new[] { (model, "new_frame"), (panel, "EXIT01") })
        {
            var part = robj.GetSubObjectByName(name);
            Assert.True(part is not null, name);
            part!.ReleaseRef();
        }
        Assert.Equal((0x55u, 3u), (window.PanelAC.ExitC0!.EventMask10, window.PanelAC.ExitC0.Looks60));
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheyStandInTheServersOrder() => With((rig, world, station) =>
    {
        string[] keys = Keys(rig);
        Assert.True(keys.Length >= 9, string.Join(",", keys));
        Empty(world);
        // Nine of them, not in the order of the tree, one number without a name and one that two have.
        int[] order = [7, 2, 0, 9, 4, 5, 1, 8, 3];
        for (int i = 0; i < 9; i++) Give(world, i * 3, keys[i], order[i], 100f * i);
        Give(world, 1, "", 6, 0f);
        Give(world, 31, keys[0], 2, 0f);
        var window = Make(world, station);
        window.Open();
        string Named(int from, int count) => string.Join(" | ", Enumerable.Range(0, 9).OrderBy(i => order[i]).Skip(from).Take(count).Select(i => NameOf(keys[i])));
        Assert.True(window.Open7C);
        Assert.Equal(Named(0, 6), Rows(window));
        Assert.Equal((9f, 6f, 0f), (window.SliderBC!.Count_C0, window.SliderBC.Seen_C8, window.SliderBC.Value_D4));
        Assert.Equal("Enforcers", Rig.TextOf(EnbAttachedTexts.Instance!.Get("AFFILIATED_TSI30A\0"u8, window.Mesh84.Model1C)).TrimEnd());
        Known(world);

        // The bar.
        window.SliderBC.SetValue(2f, false);
        Assert.False(window.OnAction(8));
        Assert.Equal((2, Named(2, 6)), (window.FirstC0, Rows(window)));
        window.SliderBC.SetValue(3f, false);
        window.OnAction(8);
        // The number without a name is counted where the first one is looked for, as in retail.
        Assert.Equal((3, Named(3, 6)), (window.FirstC0, Rows(window)));
        Assert.True(window.OnAction(9));
        Assert.False(window.OnAction(7) || window.OnAction(0) || window.OnAction(10));

        // Only an update is looked at.
        string Tips() => string.Join(" | ", Enumerable.Range(0, 6).Select(i => Tip(window.GetRow(i)!)));
        string tips = Tips();
        for (int i = 0; i < 9; i++) ((EnbFactionAuxData*)Reputation(world)->Faction.Begin[i * 3])->Reaction.Value = 9999f;
        Frame(rig, world, station);
        Assert.Equal((Named(3, 6), tips), (Rows(window), Tips()));
        EnbAnalyzeWindowTests.SetText(&Reputation(world)->Affiliation, "Nobody");
        Frame(rig, world, station);
        Assert.Equal("Nobody", Rig.TextOf(EnbAttachedTexts.Instance.Get("AFFILIATED_TSI30A\0"u8, window.Mesh84.Model1C)).TrimEnd());

        // Fewer than the bar stands at: from the first one again, the other rows off with their gauges.
        for (int i = 4; i < 9; i++) Give(world, i * 3, "", 99, 0f);
        Frame(rig, world, station);
        Assert.Equal((0, 0f), (window.FirstC0, window.SliderBC.Value_D4));
        int left = Enumerable.Range(0, 6).Count(i => window.GetRow(i)!.IsEnabled());
        Assert.Equal(4, left);
        for (int i = 0; i < 6; i++) Assert.Equal((i, i >= 4, i >= 4), (i, window.GetRow(i)!.Love74!.Object30!.IsHidden(), window.GetRow(i)!.Hate78!.Object30!.IsHidden()));
        // Their buttons and names stay as they are.
        for (int i = 4; i < 6; i++) Assert.Equal((i, false, false), (i, window.GetRow(i)!.Object30!.IsHidden(), window.GetRow(i)!.Text34!.IsHidden()));
        // The highest number that is asked for is 21.
        Give(world, 20, keys[8], 21, 0f);
        Give(world, 21, keys[7], 22, 0f);
        Frame(rig, world, station);
        Assert.Equal(5, Enumerable.Range(0, 6).Count(i => window.GetRow(i)!.IsEnabled()));
        Assert.Equal(NameOf(keys[8]), Rig.TextOf(window.GetRow(4)!.Text34!).TrimEnd());
        window.Close();
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheGaugesSayLoveAndHate() => With((rig, world, station) =>
    {
        string key = Keys(rig)[0];
        Empty(world);
        var window = Make(world, station);
        window.Open();
        var row = window.GetRow(0)!;
        foreach (var (reaction, love, hate) in new[]
        {
            (0f, 0.05f, 0.05f), (500f, 500f * 0.0001f + 0.05f, 0.05f - 500f * 0.0001f), (-500f, -500f * 0.0001f + 0.05f, 0.05f + 500f * 0.0001f), (1500f, 1500f * 0.0001f, 0f), (-1500f, 0f, 1500f * 0.0001f),
            (10000f, 1f, 0f), (-10000f, 0f, 1f), (25000f, 1f, 0f), (-25000f, 0f, 1f), (1001f, 1001f * 0.0001f, 0f), (-1001f, 0f, 1001f * 0.0001f), (999f, 999f * 0.0001f + 0.05f, 0f), (-999f, 0f, 0.05f + 999f * 0.0001f),
        })
        {
            Give(world, 0, key, 0, reaction);
            Frame(rig, world, station);
            Assert.Equal((reaction, love, hate), (reaction, row.Love74!.Value68, row.Hate78!.Value68));
            Assert.Equal("Reaction : " + reaction.ToString("F1", System.Globalization.CultureInfo.InvariantCulture), Tip(row));
        }
        window.Close();
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void BesideItStandsWhatAFactionIsAbout() => With((rig, world, station) =>
    {
        string[] keys = Keys(rig);
        Empty(world);
        for (int i = 0; i < 3; i++) Give(world, i, keys[i], i, 0f);
        var window = Make(world, station);
        window.Open();
        var panel = window.PanelAC!;
        Assert.False(panel.Open7C);
        for (int i = 0; i < 3; i++)
        {
            Assert.True(window.OnAction(1 + i));
            Assert.Equal((i, true), (window.ChosenC4, panel.Open7C));
            Assert.Equal((Flat(NameOf(keys[i])), Flat(NameOf(keys[i], true))), (Flat(Lines(window, "WRAP_NAME_TSI30B")), Flat(Lines(window, "WRAP_DESC_TSI30B"))));
        }
        window.OnAction(3);
        Assert.Equal((-1, false), (window.ChosenC4, panel.Open7C));
        window.OnAction(1);
        Assert.Empty(s_sounds);
        Assert.False(panel.OnAction(2));
        Assert.True(panel.OnAction(1));
        Assert.Equal((false, "Roll_Select02b.wav"), (panel.Open7C, string.Join(",", s_sounds)));
        // As in retail: the row is chosen still, so the first press forgets it and the second opens it.
        window.OnAction(1);
        Assert.False(panel.Open7C);
        window.OnAction(1);
        Assert.True(panel.Open7C);
        window.Close();
        Assert.Equal((false, 0), (panel.Open7C, window.ChosenC4));
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAPlayerItIsReported() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        var tree = world.Tree;
        world.Tree = null;
        window.Step();
        window.Open();
        Assert.Equal([$"{0xB9}", $"{0xEE}"], rig.Said);
        rig.Said.Clear();
        world.Tree = tree;
        window.Close();
        // The server has not told of them.
        Reputation(world)->Object.Property.State = 0;
        window.Open();
        Assert.Equal("", Rig.TextOf(EnbAttachedTexts.Instance!.Get("AFFILIATED_TSI30A\0"u8, window.Mesh84.Model1C)).Trim() is "Enforcers" ? "x" : "");
        window.Close();
        Free(window);
    });

    /// <summary>One less than the bar stands at: it goes back to the first one with the list, though it could stand at the last six.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBarGoesBackWithTheList() => With((rig, world, station) =>
    {
        string[] keys = Keys(rig);
        Empty(world);
        for (int i = 0; i < 9; i++) Give(world, i, keys[i], i, 0f);
        var window = Make(world, station);
        window.Open();
        window.SliderBC!.SetValue(3f, false);
        window.OnAction(8);
        Assert.Equal((3, 3f), (window.FirstC0, window.SliderBC.Value_D4));
        Give(world, 8, "", 99, 0f);
        Frame(rig, world, station);
        Assert.Equal((0, 0f, 8f), (window.FirstC0, window.SliderBC.Value_D4, window.SliderBC.Count_C0));
        window.Close();
        Free(window);
    });

    /// <summary>A number without a name takes none of the rows, but one of the places the bar goes over, as in retail.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ANumberWithoutANameIsCounted() => With((rig, world, station) =>
    {
        string[] keys = Keys(rig);
        Empty(world);
        for (int i = 0; i < 9; i++) Give(world, i, keys[i], i == 0 ? 0 : i + 1, 0f);
        Give(world, 20, "", 1, 0f);
        var window = Make(world, station);
        window.Open();
        string Named(int from) => string.Join(" | ", Enumerable.Range(from, 6).Select(i => NameOf(keys[i])));
        Assert.Equal(Named(0), Rows(window));
        window.SliderBC!.SetValue(3f, false);
        window.OnAction(8);
        Assert.Equal((3, Named(2)), (window.FirstC0, Rows(window)));
        window.Close();
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPicturesAreCountedRight() => With((rig, world, station) =>
    {
        var chosen = rig.Assets.GetTexture("I_blank_SEL.tga", 1, 0, true)!;
        var first = Make(world, station);
        var plain = first.GetRow(5)!.GetTexture()!;
        plain.AddRef();
        Free(first);
        var before = (chosen.RefCount, plain.RefCount);
        for (int i = 0; i < 3; i++) Free(Make(world, station));
        Assert.Equal(before, (chosen.RefCount, plain.RefCount));
        chosen.ReleaseRef();
        plain.ReleaseRef();
        // A row of a model that has none.
        rig.Said.Clear();
        var mesh = new EnbBridgeInterfaceMesh("TSI12C", 1);
        var row = new EnbFactionRowGadget(mesh, 0);
        Assert.Equal([$"{0x157}"], rig.Said);
        Assert.Equal((null, null, null), (row.Object30, row.Love74, row.Hate78));
        row.SetEnabled(false);
        EnbGadget.Destroy(row);
        mesh.Destroy();
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsGoWithIt() => With((rig, world, station) =>
    {
        bool Has() => EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsi30a.ini") is not null;
        static int InMesh(EnbMeshWindow window)
        {
            int count = 0;
            for (var node = window.Mesh84.Chain20.Head4; node is not null; node = node.Next0) count++;
            return count;
        }
        string[] keys = Keys(rig);
        Empty(world);
        for (int i = 0; i < 9; i++) Give(world, i, keys[i], i, 0f);
        Assert.False(Has());
        var alone = new EnbFactionPanelWindow(world);
        Assert.True(Has());
        alone.Release();
        Assert.False(Has());
        var window = Make(world, station);
        var panel = window.PanelAC!;
        Assert.True(Has());
        // Six rows, the bar and the back; the exit and the back.
        Assert.Equal((8, 6, 2), (window.Gadgets64.Count, InMesh(window), panel.Gadgets64.Count));
        var (model, about) = (window.Mesh84.Model1C!, panel.Mesh84.Model1C!);
        var texture = window.GetRow(5)!.GetTexture();
        model.AddRef();
        about.AddRef();
        texture?.AddRef();
        int held = texture?.RefCount ?? 0;
        var row = window.GetRow(0)!;
        window.Open();
        Assert.NotNull(model.PeekScene());
        window.OnAction(1);
        Assert.Same(model.PeekScene(), about.PeekScene());
        // Opened once more nothing is done anew.
        Known(world);
        window.SliderBC!.SetValue(2f, false);
        window.Open();
        Assert.Equal((0, 2f, true), (window.FirstC0, window.SliderBC.Value_D4, panel.Open7C));
        window.Close();
        Assert.Equal((null, null), (model.PeekScene(), about.PeekScene()));
        window.Close();
        Free(window);
        Assert.False(Has());
        Assert.Equal((null, null, null), (window.PanelAC, row.Love74, row.Hate78));
        Assert.Equal((1, 1), (model.RefCount, about.RefCount));
        Assert.Equal((null, null), (EnbAttachedTexts.Instance!.Peek(model), EnbAttachedTexts.Instance.Peek(about)));
        model.ReleaseRef();
        about.ReleaseRef();
        Assert.True(texture is null || texture.RefCount < held);
        texture?.ReleaseRef();
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAClientItIsReported() => With((rig, world, station) =>
    {
        // Without a view, which would give it its client.
        var client = new EnbCharacterWindowTests.WithoutSClient();
        foreach (var (whose, line) in new (IEnbInterfaceClient?, int)[] { (null, 0xE9), (client, 0xEB) })
        {
            var window = new EnbFactionWindow(whose);
            window.Load();
            window.SliderBC!.SetRange(20f, 6f, true);
            window.SliderBC.SetValue(3f, false);
            rig.Said.Clear();
            window.Step();
            Assert.False(window.OnAction(8));
            Assert.Equal([$"{0xB6}", $"{line}"], rig.Said);
            Assert.Equal(3, window.FirstC0);
            window.Release();
        }
        client.Destroy();
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingAndAFrameMakesNoGarbage() => With((rig, world, station) =>
    {
        string[] keys = Keys(rig);
        Empty(world);
        for (int i = 0; i < 9; i++) Give(world, i, keys[i], i, 700f * (i - 4));
        void Round(int i)
        {
            var window = Make(world, station);
            window.Open();
            Assert.Equal(6, Enumerable.Range(0, 6).Count(k => window.GetRow(k)!.IsEnabled()));
            window.OnAction(1 + i % 6);
            Assert.True(window.PanelAC!.Open7C);
            Frame(rig, world, station);
            if (i % 2 == 0) window.Close();
            Free(window);
            s_sounds.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 24; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C!.GroupCount);
        for (int i = 0; i < 100; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C.GroupCount));
        var open = Make(world, station);
        open.Open();
        open.OnAction(2);
        Known(world);
        for (int i = 0; i < 60; i++) Frame(rig, world, station);
        EnbAllocations.None(300, () => Frame(rig, world, station));
        // An update too: the names are written anew.
        EnbAllocations.None(100, () =>
        {
            EnbItemsTestWorld.Set(&((EnbFactionAuxData*)Reputation(world)->Faction.Begin[1])->Reaction, 42f);
            Frame(rig, world, station);
            Known(world);
        });
        open.Close();
        Free(open);
    });
}
