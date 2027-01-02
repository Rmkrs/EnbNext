using System.Text;
using SDL;
using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What goes from one window of the Modern UI to another, in the whole client as the program makes it: an ability dragged from the skills onto the action bar, "Show faction" in the menu of the target, and the wiki in the menu Help.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe partial class NextSkillDragTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-drag-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private Whole Start(Server server) => new(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });

    private static EnbLocalPlayerAuxData* Tree(EnbSClient session) => (EnbLocalPlayerAuxData*)((IEnbInterfaceClient)session).PlayerTree12C0;

    // What a Terran warrior can use of a skill one day, the first level first.
    private static EnbSkillAbility[] Of(int skill)
    {
        List<EnbSkillAbility> all = [];
        foreach (var ability in EnbSkillAbilities.OfSkill(skill).Abilities) if (ability.IsActivated1C && ability.MinLevel18 <= (uint)EnbSkillNames.GetMostLevel(skill, 0)) all.Add(ability);
        return [.. all.OrderBy(static a => a.MinLevel18)];
    }

    /// <summary>An ability he has becomes a shortcut where it is let go, that one and no other of the skill; one of a later level does not go; beside the bar nothing comes of it. The window stays where it is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnAbilityIsDraggedOntoTheActionBar() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var modern = client.Own.Things!.Modern!;
        var (desk, bar, skills) = (client.Own.Things.Desk, modern.Screen.Bar, modern.Chat.Person.Skills);
        // A skill with several abilities, of which the last needs more than he has.
        int number = Enumerable.Range(0, EnbSkillNames.Count).First(static i => Of(i).Select(static a => a.MinLevel18).Distinct().Count() > 2);
        var abilities = Of(number);
        var (first, second, last) = (abilities[0], abilities.First(a => a.MinLevel18 > abilities[0].MinLevel18), abilities[^1]);
        var rpg = &Tree(session)->RPGInfo;
        EnbItemsTestWorld.Set(&rpg->Race, (EnbPlayerRace)0);
        EnbItemsTestWorld.Set(&rpg->Profession, (EnbPlayerProfession)0);
        var skill = (EnbSkillAuxData*)rpg->Skills.Begin[number];
        EnbItemsTestWorld.Set(&skill->Availability, new EnbSkillAvailability { Value0 = 2 });
        EnbItemsTestWorld.Set(&skill->Level, (int)second.MinLevel18);
        EnbItemsTestWorld.Set(&skill->MaxSkillLevels, 9);
        hands.Heard();
        hands.Click(modern.Screen.Buttons, modern.Screen.Buttons.Hits.Single(static h => h.Index == (int)EnbOwnButton.Skills));
        hands.UntilHeard(() => skills.IsOpen && skills.Hits.Any(static h => h.Part == EnbOwnSkills.Ability), "the skills");
        hands.Heard();
        var window = skills.Bounds;
        EnbSkillRender? In(int place) => bar.ContentsOf(place)?.Render64 as EnbSkillRender;
        void Pull(int part, int ability, EnbUiPoint to, bool goes)
        {
            hands.Move(desk, skills.Hits.Last(h => h.Part == part && h.Index == ability).Bounds.Center);
            hands.Button(true);
            hands.Move(desk, new(to.X, to.Y - 1));
            Assert.Equal(goes, desk.DraggedShortcut.IsOpen);
            if (goes)
            {
                // As large as a place of the bar, around the mouse.
                var icon = Assert.Single(desk.DraggedShortcut.Elements.OfType<EnbOwnIcon>());
                var slot = bar.SlotBounds(0);
                Assert.True(Math.Abs(icon.Bounds.Width - Math.Min(slot.Width, slot.Height)) < 1.01 && Math.Abs(icon.Bounds.Center.X - to.X) < 2, $"{icon.Bounds} {slot} {to}");
            }

            hands.Move(desk, to);
            hands.Button(false);
            Assert.False(desk.DraggedShortcut.IsOpen);
            Assert.Equal(window, skills.Bounds);
        }

        Assert.All(Enumerable.Range(0, 12), i => Assert.Null(In(i)));
        Pull(EnbOwnSkills.Ability, second.Id10, bar.SlotBounds(4).Center, true);
        Assert.Equal((number, second.Id10), (In(4)?.Slot20, In(4)?.Ability34));
        // Of the other bank as well, and over another one.
        Pull(EnbOwnSkills.Ability, first.Id10, bar.SlotBounds(9).Center, true);
        Assert.Equal((first.Id10, second.Id10), (In(9)?.Ability34, In(4)?.Ability34));
        // It is kept with this ability at once, not with the one the client takes for the skill (the best he has).
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        string[] kept = [.. Directory.GetFiles(Path.Combine(client.Folder, "output"), "shortcut*.ini", SearchOption.AllDirectories).SelectMany(File.ReadAllLines).Where(static l => l.Contains("_Key", StringComparison.Ordinal)).Select(static l => l[l.LastIndexOf('<')..].TrimEnd(' ', '"')).Order(StringComparer.Ordinal)];
        Assert.Equal(new[] { first, second }.Select(static x => "<" + Encoding.Latin1.GetString(EnbSkillAbilities.Get(x.Id10).Name00.Span) + "/>").Order(StringComparer.Ordinal), kept);
        Pull(EnbOwnSkills.Ability, first.Id10, bar.SlotBounds(4).Center, true);
        Assert.Equal(first.Id10, In(4)?.Ability34);
        // Beside the bar, and what he has not learned yet.
        Pull(EnbOwnSkills.Ability, second.Id10, new(desk.Size.Width / 2, 30), true);
        if (last.MinLevel18 > second.MinLevel18) Pull(EnbOwnSkills.Locked, last.Id10, bar.SlotBounds(2).Center, false);
        Assert.Equal([4, 9], Enumerable.Range(0, 12).Where(i => In(i) is not null));
        // The window goes while he holds one.
        hands.Move(desk, skills.Hits.Last(h => h.Part == EnbOwnSkills.Ability && h.Index == second.Id10).Bounds.Center);
        hands.Button(true);
        hands.Move(desk, bar.SlotBounds(1).Center);
        Assert.True(desk.DraggedShortcut.IsOpen);
        hands.Escape();
        Assert.False(skills.IsOpen || desk.DraggedShortcut.IsOpen);
        hands.Button(false);
        Assert.Null(In(1));
        // Another sector begins to load while he holds one: it is not let go onto the bar.
        hands.Click(modern.Screen.Buttons, modern.Screen.Buttons.Hits.Single(static h => h.Index == (int)EnbOwnButton.Skills));
        hands.UntilHeard(() => skills.IsOpen && skills.Hits.Any(static h => h.Part == EnbOwnSkills.Ability), "the skills again");
        hands.Heard();
        hands.Move(desk, skills.Hits.Last(h => h.Part == EnbOwnSkills.Ability && h.Index == second.Id10).Bounds.Center);
        hands.Button(true);
        hands.Move(desk, bar.SlotBounds(1).Center);
        Assert.True(desk.DraggedShortcut.IsOpen);
        session.LoadingView!.BeginWithoutNames();
        session.IsLoading = true;
        hands.Heard();
        Assert.False(desk.DraggedShortcut.IsOpen);
        ((EnbLoadingView)session.LoadingView!).End();
        session.IsLoading = false;
        hands.Heard();
        hands.Button(false);
        Assert.Null(In(1));
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>Each of the twelve places has its key, 7 to 12 with Alt or what the player has chosen, and each press uses what lies there once and nothing else; the label says it. With retail's interface Alt shows the other bank, as ever, and the keys are the client's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachOfTheTwelvePlacesHasItsKey()
    {
        EnbControlKeysManager.Forget(); // as at the start of the program: another test may have read control_keys.ini without Next's
        try { EnbHostLoopTests.Alone(UsesEachByItsKey); }
        finally { EnbControlKeysManager.Forget(); }
    }

    private void UsesEachByItsKey(Server server)
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var bar = client.Own.Things!.Modern!.Screen.Bar;
        int number = Enumerable.Range(0, EnbSkillNames.Count).First(static i => Of(i).Length > 1);
        var abilities = Of(number);
        var rpg = &Tree(session)->RPGInfo;
        var skill = (EnbSkillAuxData*)rpg->Skills.Begin[number];
        EnbItemsTestWorld.Set(&skill->Availability, new EnbSkillAvailability { Value0 = 2 });
        EnbItemsTestWorld.Set(&skill->Level, 9);
        EnbItemsTestWorld.Set(&skill->MaxSkillLevels, 9);
        hands.Heard();
        var from = ((EnbCharacterWindow)((EnbPlayerWindows)session.Player1284!).CharacterA4!).SkillsB4!;
        foreach (int place in new[] { 0, 6, 11 }) Assert.True(bar.TakeAbility(from, abilities[place == 0 ? 0 : 1].Id10, bar.SlotBounds(place).Center));
        hands.Heard();
        var window = ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).ShortcutsDC!;
        List<object> used = [];
        foreach (var its in window.BarsAC) its.Used = used.Add;
        int bank = -1; // that was shown while Alt was held
        object[] Uses(SDL_Scancode key, uint sign, bool alt)
        {
            used.Clear();
            if (alt)
                hands.WithAlt(() =>
                {
                    hands.Press(key, sign);
                    bank = window.BarsAC[0].Group4C;
                });
            else hands.Press(key, sign, (char)sign);
            return [.. used];
        }
        object In(int place) => bar.ContentsOf(place)!;
        Assert.Equal(["1", "A1", "A6"], new[] { 0, 6, 11 }.Select(bar.LabelAt));
        Assert.Equal([In(0)], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', false));
        Assert.Equal([In(6)], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', true));
        Assert.Equal(0, bank);
        Assert.Equal([In(11)], Uses(SDL_Scancode.SDL_SCANCODE_6, '6', true));
        Assert.Empty(Uses(SDL_Scancode.SDL_SCANCODE_2, '2', true)); // nothing lies there
        Assert.All(window.BarsAC, static b => Assert.Equal(0, b.Group4C));

        // While he cannot act nothing is used.
        var cannot = &((EnbShipAuxData*)session.GetPlayerObject()!.AuxDataTree)->IsIncapacitated;
        EnbItemsTestWorld.Set(cannot, (byte)1);
        Assert.Empty(Uses(SDL_Scancode.SDL_SCANCODE_1, '1', false));
        Assert.Empty(Uses(SDL_Scancode.SDL_SCANCODE_1, '1', true));
        EnbItemsTestWorld.Set(cannot, (byte)0);

        // Another key for the seventh.
        var keys = EnbControlKeysManager.Find(session)!;
        fixed (byte* text = "Use Slot 7"u8)
        fixed (EnbKeyMapping* all = keys.Keys)
        {
            var mapping = all + EnbControlKeysManager.FindDefinition(new(text, 10))->Index;
            Assert.True(keys.SetKey(mapping, 0, EnbControlKeysManager.ChordOf("9"), false) == null);
        }
        keys.Save(EnbGameFiles.Factory, EnbIniClass.WritingFiles!);
        hands.Heard();
        Assert.Equal("9", bar.LabelAt(6));
        Assert.Equal([In(6)], Uses(SDL_Scancode.SDL_SCANCODE_9, '9', false));
        Assert.Empty(Uses(SDL_Scancode.SDL_SCANCODE_1, '1', true));

        // Retail's again: Alt with the key of the first is the other bank.
        client.Host.Window.Change(static p => p with { QualityOfLife = new(ModernUi: false) });
        hands.Heard();
        foreach (var its in window.BarsAC) its.Used = used.Add; // Next's bar has let go of it
        object first = window.BarsAC[0].GetContents(0, 0)!, second = window.BarsAC[0].GetContents(1, 0)!;
        Assert.Equal([first], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', false));
        Assert.Equal([second], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', true));
        Assert.Equal(1, bank);

        // The bank he has chosen there is there again behind the Modern UI, where the first key is that of the first place.
        window.BarsAC[0].SetGroup(1);
        client.Host.Window.Change(static p => p with { QualityOfLife = new(ModernUi: true) });
        hands.Heard();
        Assert.Equal(0, window.BarsAC[0].Group4C);
        foreach (var its in window.BarsAC) its.Used = used.Add;
        Assert.Equal([first], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', false));
        client.Host.Window.Change(static p => p with { QualityOfLife = new(ModernUi: false) });
        hands.Heard();
        Assert.Equal(1, window.BarsAC[0].Group4C);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    }

    /// <summary>"Show faction" in the menu of the target opens the factions at the target's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenuOfTheTargetShowsItsFaction() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var modern = client.Own.Things!.Modern!;
        var desk = client.Own.Things.Desk;
        var factions = modern.Chat.Person.Factions;
        var place = (EnbFactionAuxData*)Tree(session)->Reputation.Faction.Begin[2];
        EnbAnalyzeWindowTests.SetText(&place->Name, "TW");
        EnbItemsTestWorld.Set(&place->Order, 1);
        EnbItemsTestWorld.Set(&place->Reaction, 100f);
        var target = EnbClientGameObject.Create(session, 1, 77);
        session.AddGameObject(target);
        EnbAnalyzeWindowTests.SetText(&((EnbShipAuxData*)target.AuxDataTree)->FactionIdentifier, "TW");
        var scanner = ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).ScannerD4!;
        scanner.SetTarget(target);
        hands.UntilHeard(() => modern.Screen.Target.Hits.Any(static h => h.Part == EnbOwnUnit.Portrait), "the target");
        hands.Move(desk, modern.Screen.Target.Hits.Last(static h => h.Part == EnbOwnUnit.Portrait).Bounds.Center);
        hands.Button(true, 3);
        hands.Button(false, 3);
        string name = modern.Chat.Person.FactionName("TW")!;
        var entry = Assert.Single(desk.Menu.Entries, e => e.Label == "Show faction: " + name);
        Assert.False(factions.IsOpen);
        hands.Move(desk, entry.Bounds.Center);
        hands.Button(true);
        hands.Button(false);
        hands.UntilHeard(() => factions.IsOpen, "the factions");
        scanner.SetTarget(null);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    private sealed class Commands : IEnbOwnCommands
    {
        public readonly List<string> Run_ = [];
        public bool Run(ReadOnlySpan<byte> line)
        {
            Run_.Add(Encoding.Latin1.GetString(line));
            return true;
        }
    }

    /// <summary>"Send a report to the developer" in the menu Help is the command "/report", and the line below it is "/blackbox".</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("Send a report to the developer", "/report")]
    [InlineData("Save the last minutes (black box)", "/blackbox")]
    public void TheMenuHelpSendsAReport(string label, string command) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var (desk, buttons) = (client.Own.Things!.Desk, client.Own.Things.Modern!.Screen.Buttons);
        var (before, heard) = (session.OwnCommands, new Commands());
        session.OwnCommands = heard;
        hands.Click(buttons, buttons.Hits.Single(static h => h.Index == (int)EnbOwnButton.Help));
        Assert.Empty(heard.Run_);
        hands.Move(desk, Assert.Single(desk.Menu.Entries, e => e.Label == label).Bounds.Center);
        hands.Button(true);
        hands.Button(false);
        session.OwnCommands = before;
        Assert.Equal([command], heard.Run_);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>"Net-7 Wiki" in the menu Help opens the wiki at its first page, "Net-7 Database" the items of the database.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("Net-7 Wiki", "https://net7wiki.bmsite.net/")]
    [InlineData("Net-7 Database", "https://www.net-7.org/#database/items")]
    public void TheMenuHelpOpensThePagesOfNet7(string label, string first) => EnbHostLoopTests.Alone(server =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(Path.Combine(Path.GetTempPath(), "enbnext-wiki")); // the pages of the browser have a folder there
        using var client = Start(server);
        NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var modern = client.Own.Things!.Modern!;
        var desk = client.Own.Things.Desk;
        List<Uri> pages = [];
        EnbOwnSite site = label == "Net-7 Wiki" ? modern.Wiki : modern.Database;
        site.Browser = (address, profile, query) =>
        {
            pages.Add(address);
            return new EnbBrowserLinksTests.Page(address, profile, query);
        };
        hands.Heard();
        hands.Click(modern.Screen.Buttons, modern.Screen.Buttons.Hits.Single(static h => h.Index == (int)EnbOwnButton.Help));
        var entry = Assert.Single(desk.Menu.Entries, e => e.Label == label);
        hands.Move(desk, entry.Bounds.Center);
        hands.Button(true);
        hands.Button(false);
        hands.UntilHeard(() => site.IsOpen, label);
        Assert.Equal(first, Assert.Single(pages).AbsoluteUri);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });
}
