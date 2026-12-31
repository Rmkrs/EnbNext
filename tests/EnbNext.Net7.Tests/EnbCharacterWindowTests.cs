using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Stage = EnbNext.Net7.Tests.EnbSkillPageTests.Stage;

namespace EnbNext.Net7.Tests;

/// <summary>The window of the character with its pages (ui_cinfo.cpp) and the bars of what the player has learned (ui_experience.cpp), on the installed models TSI15A, TSI14A and TSI12A. The client makes both in
/// EnbSClientSequenceTests.TheWindowOfTheCharacterOpensInTheClient.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCharacterWindowTests
{
    private sealed class Windows : IEnbPlayerWindows
    {
        public readonly List<string> Calls = [];
        public EnbCharacterWindow? Character;
        public void Toggle(int window) { }
        public void Close(int window, bool bridge)
        {
            Calls.Add($"close {window}{(bridge ? " bridge" : "")}");
            Character?.Close();
        }
        public bool Open(int window) => false;
        public bool IsOpen(int window) => false;
        public bool IsAnyOpen => false;
        public void ChooseInHold(bool on) { }
        public EnbInventoryWindow? Hold => null;
    }

    private static EnbCharacterWindow Make(Stage t)
    {
        var window = new EnbCharacterWindow(t.World);
        t.World.MakeShortcuts = section => new EnbSlotShortcuts(window.SkillsB4!, Encoding.ASCII.GetBytes(section), t.World);
        window.Load();
        window.SetView(t.S.View, false);
        t.Page = window.SkillsB4!;
        t.Rig.Said.Clear();
        return window;
    }

    private static void Free(EnbCharacterWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    internal static void On(Action<Stage> body) => EnbSkillPageTests.On(t =>
    {
        t.World.HasBars = true;
        try { body(t); }
        finally { t.World.HasBars = false; }
    }, make: false);

    private static EnbInterfaceTextElementRenderObj Label(EnbCharacterWindow window, string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), window.Mesh84.Model1C);

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPagesOpenOneAtATime() => On(t =>
    {
        var windows = new Windows();
        t.World.PlayerWindows1284 = windows;
        var window = windows.Character = Make(t);
        var model = window.Mesh84.Model1C!;
        Assert.Equal("TSI15A", model.GetName()!.ToUpperInvariant());
        string[] parts = ["TSI15A.BUTTON00", "TSI15A.BUTTON01", "TSI15A.BUTTON02", "TSI15A.EXIT"];
        for (int i = 0; i < 4; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            Assert.NotNull(part);
            Assert.Same(part, window.GetButton(i + 1).Object30);
            part.ReleaseRef();
            Assert.Equal((0x55u, 3u), (window.GetButton(i + 1).EventMask10, window.GetButton(i + 1).Looks60));
        }
        Assert.Equal(4, Enumerable.Range(1, 4).Select(i => Encoding.Latin1.GetString(EnbGadget.TextOf(window.GetButton(i).GetTooltip()))).Where(x => x.Length > 0).Distinct().Count());
        Assert.Same(window, window.SkillsB4!.Local78);
        Assert.Same(window, window.MissionsB8!.Local78);
        Assert.Same(window, window.FactionsBC!.Local78);
        bool[] Opened() => [window.SkillsB4.Open7C, window.MissionsB8.Open7C, window.FactionsBC.Open7C];
        void Is(int tab)
        {
            Assert.Equal(tab, window.TabAC);
            Assert.Equal([tab == 1, tab == 2, tab == 3], Opened());
            foreach (var (name, i) in new[] { ("ATTRIBUTES_MENU", 1), ("MISSIONS_MENU", 2), ("FACTION_MENU", 3) })
                Assert.Equal((i, i == tab ? (byte)1 : (byte)0, i == tab ? 0 : 1), (i, Label(window, name).Byte301, Label(window, name).Field440));
        }
        Assert.Equal((false, 0), (window.Open7C, window.TabAC));
        Assert.True(window.Shows(0));
        Assert.False(window.Shows(1));
        t.World.Triggers.Clear();
        window.Open();
        Is(1);
        Assert.Equal([4], t.World.Triggers);
        t.S.Sounds.Clear();
        t.Click(window.GetButton(2));
        Is(2);
        // The missions say what is beside their list too (9), before the page is told.
        Assert.Equal(5, t.World.Triggers[^1]);
        t.World.Triggers.Clear();
        t.Click(window.GetButton(3));
        Is(3);
        Assert.Equal(6, t.World.Triggers[^1]);
        t.Click(window.GetButton(1));
        Is(1);
        Assert.Equal((4, "Roll_Select02b.wav,Roll_Select02b.wav,Roll_Select02b.wav"), (t.World.Triggers[^1], string.Join(",", t.S.Sounds)));
        // The one that is there already is not opened again.
        window.SkillsB4.OnAction(EnbSkillPage.FirstSkillId);
        t.World.Triggers.Clear();
        window.OnAction(1);
        Assert.Equal((0, 0), (window.SkillsB4.ChosenEC, t.World.Triggers.Count));
        Assert.True(window.OnAction(5) && window.OnAction(6));
        Assert.False(window.OnAction(7) || window.OnAction(0));
        t.Frame();

        // Closed on a page it opens with it.
        window.ShowPage(1);
        Is(2);
        Assert.True(window.Shows(1));
        window.ShowPage(1);
        t.S.Sounds.Clear();
        t.Click(window.GetButton(4));
        Assert.Equal("close 2 bridge, Roll_Select02b.wav", string.Join(", ", windows.Calls.Concat(t.S.Sounds)));
        Assert.Equal((false, 0, 2), (window.Open7C, window.TabAC, window.NextB0));
        Assert.Equal([false, false, false], Opened());
        Assert.Null(EnbAttachedTexts.Instance!.Peek(model));
        window.Close();
        Assert.Equal(2, window.NextB0);
        Assert.True(window.Shows(1));
        Assert.False(window.Shows(0));
        window.Open();
        Is(2);
        Assert.True(window.GetButton(4).IsEnabled());
        window.Open();
        window.Close();
        window.ShowPage(0);
        Assert.Equal((false, 1), (window.Open7C, window.NextB0));
        window.Open();
        Is(1);
        window.Close();
        t.Rig.Said.Clear();
        window.ShowPage(3);
        Assert.Equal([$"{0x150}", $"{0x173}"], t.Rig.Said);
        Assert.False(window.Shows(-1));
        t.Rig.Said.Clear();
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPagesAndPartsGoWithIt() => On(t =>
    {
        bool Has(string file) => EnbInterfaceLayoutMap.Instance!.Files.Find(file) is not null;
        Assert.False(Has("fa_cinfo.ini"));
        var window = Make(t);
        Assert.True(Has("fa_cinfo.ini"));
        Assert.Equal(5, window.Gadgets64.Count); // four buttons and the back
        int inMesh = 0;
        for (var node = window.Mesh84.Chain20.Head4; node is not null; node = node.Next0) inMesh++;
        Assert.Equal(4, inMesh);
        var model = window.Mesh84.Model1C!;
        model.AddRef();
        window.Open();
        Assert.NotNull(model.PeekScene());
        // Each page has its own model in the view while it is open.
        var (list, missions, factions) = (window.SkillsB4!.ModelBC!, window.MissionsB8!.Mesh84.Model1C!, window.FactionsBC!.Mesh84.Model1C!);
        foreach (var page in new[] { list, missions, factions }) page.AddRef();
        for (int tab = 1; tab <= 3; tab++)
        {
            window.OnAction(tab);
            Assert.Equal((tab == 1, tab == 2, tab == 3), (list.PeekScene() is not null, missions.PeekScene() is not null, factions.PeekScene() is not null));
        }
        Assert.True(window.MissionsB8.Gadgets64.Count > 0 && window.FactionsBC.Gadgets64.Count > 0);
        Assert.NotNull(EnbAttachedTexts.Instance!.Peek(factions));
        // Opened once more it stays where it is.
        window.Open();
        Assert.Equal(3, window.TabAC);
        // Closed it tells the server nothing.
        t.World.Triggers.Clear();
        window.Close();
        Assert.Empty(t.World.Triggers);
        window.GetButton(4).SetEnabled(false);
        window.Open();
        Assert.True(window.GetButton(4).IsEnabled());
        window.Close();
        Assert.Null(model.PeekScene());
        var sheet = window.SkillsB4.SheetC0!;
        Assert.NotNull(sheet.Bars8C);
        Free(window);
        Assert.Null(sheet.Bars8C);
        Assert.Equal((null, null, null), (window.SkillsB4, window.MissionsB8, window.FactionsBC));
        Assert.False(Has("fa_cinfo.ini"));
        Assert.Equal((1, 1, 1, 1), (model.RefCount, list.RefCount, missions.RefCount, factions.RefCount));
        foreach (var part in new[] { model, list, missions, factions }) part.ReleaseRef();
        t.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAClientItIsReported() => On(t =>
    {
        var window = new EnbCharacterWindow(null);
        t.Rig.Said.Clear();
        window.Open();
        Assert.Equal([$"{0xFA}"], t.Rig.Said);
        window.Close();
        window.Release();
        t.Rig.Said.Clear();
    });

    // How far the texture of a bar is pushed on.
    private static float Offset(EnbExperienceBarGadget bar)
    {
        var info = bar.Object30!.GetMaterialInfo();
        float v = ((EnbLinearOffsetMapperClass)info.VertexMaterials[0]!.Mappers[0]!).VCurrent;
        info.ReleaseRef();
        return v;
    }

    private static string Tip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));

    /// <summary>A window with a model that has the bars.</summary>
    private sealed class Owner(IEnbInterfaceClient? client) : EnbInterfaceWindow(client, 0x84);

    [InstalledRetailFact(windowsOnly: true)]
    public void TheBarsSayHowFarHeIs() => On(t =>
    {
        foreach (string name in new[] { "TSI14A", "TSI12A" })
        {
            var model = t.Rig.Assets.CreateRenderObj(name)!;
            var owner = new Owner(t.World);
            var bars = new EnbExperienceBars(model, owner);
            Assert.True(bars.Combat1C.Exists60 && bars.Trade20.Exists60 && bars.Explore24.Exists60, name);
            Assert.Equal(3, new[] { Tip(bars.Combat1C), Tip(bars.Trade20), Tip(bars.Explore24) }.Where(x => x.Length > 0).Distinct().Count());
            Assert.Equal((-1, 0u, 0f, 0f), (bars.Combat1C.Sort0C, bars.Combat1C.EventMask10, bars.Combat1C.Value68, Offset(bars.Combat1C)));
            var rpg = t.World.Rpg;
            EnbItemsTestWorld.Set(&rpg->CombatExp, 0.25f);
            EnbItemsTestWorld.Set(&rpg->TradeExp, 1f);
            EnbItemsTestWorld.Set(&rpg->ExploreExp, 0.123456f);
            bars.Step(); // of nobody
            Assert.Equal(0f, bars.Combat1C.Value68);
            var player = t.World.GetPlayerObject()!;
            bars.SetObject(player);
            Assert.Same(player, bars.Object04);
            bars.Step();
            Assert.Equal((0.25f, 1f, 0.123456f), (bars.Combat1C.Value68, bars.Trade20.Value68, bars.Explore24.Value68));
            Assert.Equal(((float)(0.25f * 0.46), (float)(1f * 0.46), (float)(0.123456f * 0.46)), (Offset(bars.Combat1C), Offset(bars.Trade20), Offset(bars.Explore24)));
            Assert.Equal(("Progress: 25.00%", "Progress: 100.00%", "Progress: 12.35%"), (Tip(bars.Combat1C), Tip(bars.Trade20), Tip(bars.Explore24)));
            // Not told of yet: nothing.
            rpg->TradeExp.Property.State = 0;
            bars.Step();
            Assert.Equal((0f, 0f, "Progress: 0.00%"), (bars.Trade20.Value68, Offset(bars.Trade20), Tip(bars.Trade20)));
            // Only an arrow points at it.
            var (at, frame) = (default(System.Numerics.Vector3), 0f);
            Assert.Null(bars.Combat1C.GetFlashObject(ref at, ref frame, false));
            // Another object: empty until the next step; and one that goes is forgotten.
            Assert.Empty(t.Rig.Said);
            EnbItemsTestWorld.Set(&rpg->TradeExp, 1f);
            bars.Step();
            var other = t.World.NewShip();
            t.Rig.Said.Clear(); // what the ship says about its own data
            bars.SetObject(other);
            Assert.Equal((0f, 0f, 0f, 0f, 0f, 0f), (bars.Combat1C.Value68, Offset(bars.Combat1C), bars.Trade20.Value68, Offset(bars.Trade20), bars.Explore24.Value68, Offset(bars.Explore24)));
            bars.Step();
            Assert.Equal(0.25f, bars.Combat1C.Value68);
            Assert.Empty(t.Rig.Said);
            other.Destroy();
            t.Rig.Said.Clear();
            Assert.Null(bars.Object04);
            Assert.Equal((0f, 0f), (bars.Combat1C.Value68, Offset(bars.Combat1C)));
            Assert.Equal(3, owner.Gadgets64.Count);
            // The texture is each model's own: the bars of another one stay empty.
            var twin = t.Rig.Assets.CreateRenderObj(name)!;
            var others = new EnbExperienceBars(twin, owner);
            bars.SetObject(player);
            bars.Step();
            Assert.Equal((0.25f, 0f), (bars.Combat1C.Value68, others.Combat1C.Value68));
            Assert.Equal(((float)(0.25f * 0.46), 0f), (Offset(bars.Combat1C), Offset(others.Combat1C)));
            others.Destroy();
            twin.ReleaseRef();
            // Gone, it hears of nobody.
            bars.SetObject(null);
            var heard = player.FirstListener;
            bars.SetObject(player);
            Assert.NotSame(heard, player.FirstListener);
            bars.Destroy();
            Assert.Same(heard, player.FirstListener);
            Assert.Null(bars.Object04);
            Assert.Equal(0, owner.Gadgets64.Count);
            owner.Release();
            model.ReleaseRef();
        }
        Assert.Empty(t.Rig.Said);
        // A model without them.
        var none = t.Rig.Assets.CreateRenderObj("TSI12C")!;
        var window = new Owner(t.World);
        var empty = new EnbExperienceBars(none, window);
        Assert.Equal([$"{0x55}", $"{0x55}", $"{0x55}"], t.Rig.Said);
        Assert.Equal((false, 0), (empty.Trade20.Exists60, window.Gadgets64.Count));
        empty.SetObject(t.World.GetPlayerObject());
        t.Rig.Said.Clear();
        empty.Step();
        Assert.Empty(t.Rig.Said);
        empty.Trade20.SetValue(1f);
        Assert.Equal([$"{0x6A}"], t.Rig.Said);
        empty.Destroy();
        window.Release();
        none.ReleaseRef();
        t.Rig.Said.Clear();
    });

    internal sealed class WithoutSClient : EnbSClient, IEnbInterfaceClient
    {
        IEnbInterfaceClient? IEnbInterfaceClient.GetSClient() => null;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void BarsWithoutAClientAreReported() => On(t =>
    {
        var client = new WithoutSClient();
        foreach (var (whose, line) in new (IEnbInterfaceClient?, int)[] { (null, 0xC3), (client, 0xC5) })
        {
            var model = t.Rig.Assets.CreateRenderObj("TSI14A")!;
            var owner = new Owner(whose);
            var bars = new EnbExperienceBars(model, owner);
            bars.SetObject(t.World.GetPlayerObject());
            t.Rig.Said.Clear();
            bars.Step();
            Assert.Equal([$"{line}"], t.Rig.Said);
            Assert.Equal(0f, bars.Combat1C.Value68);
            t.Rig.Said.Clear();
            bars.Destroy();
            owner.Release();
            model.ReleaseRef();
        }
        client.Destroy();
        t.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheBarsAreOnTheSheet() => On(t =>
    {
        var window = Make(t);
        var bars = Assert.IsType<EnbExperienceBars>(window.SkillsB4!.SheetC0!.Bars8C);
        Assert.Same(t.World.GetPlayerObject(), bars.Object04);
        EnbItemsTestWorld.Set(&t.World.Rpg->CombatExp, 0.5f);
        window.Open();
        Assert.Equal(0.5f, bars.Combat1C.Value68);
        t.Known();
        EnbItemsTestWorld.Set(&t.World.Rpg->CombatExp, 0.75f);
        t.Frame();
        Assert.Equal(0.75f, bars.Combat1C.Value68);
        // Another object of the player's.
        bars.SetObject(null);
        t.Frame();
        Assert.Equal((t.World.GetPlayerObject(), 0.75f), (bars.Object04, bars.Combat1C.Value68));
        window.Close();
        t.Rig.Said.Clear();
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingAndAFrameMakesNoGarbage() => On(t =>
    {
        void Round(int i)
        {
            var window = Make(t);
            window.Open();
            Assert.True(window.SkillsB4!.Open7C && window.SkillsB4.List.Length == 10);
            t.Frame();
            for (int tab = 1; tab <= 3; tab++) if ((i >> tab & 1) != 0) window.OnAction(tab);
            t.Frame();
            if (i % 2 == 0) window.Close();
            Free(window);
            t.Rig.Said.Clear();
            t.S.Sounds.Clear();
            t.World.Triggers.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 32; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, t.S.View.Gadgets2C!.GroupCount, t.Person.RefCount);
        for (int i = 0; i < 64; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, t.S.View.Gadgets2C.GroupCount, t.Person.RefCount));

        var shown = Make(t);
        shown.Open();
        for (int tab = 1; tab <= 3; tab++)
        {
            shown.OnAction(tab);
            for (int i = 0; i < 60; i++) t.Frame();
            t.Known();
            t.World.GetPlayerObject()!.NormalizeAuxData();
            t.Rig.Said.Clear();
            EnbAllocations.None(200, () => t.Frame());
        }
        shown.Close();
        t.Rig.Said.Clear();
        Free(shown);
    });
}
