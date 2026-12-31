using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using Xunit.Abstractions;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The parts of the Modern UI that always stand on the screen (<see cref="EnbOwnScreen"/>), in the whole client as the program makes it, with the mouse and the keys as Windows sends them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextOwnScreenTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-screen-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private Whole Start(Server server, bool modern = true) => new(_root, server, choices: new(ModernUi: modern), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });

    private static bool Is(EnbOwnScreen screen, Func<EnbOwnHud, bool> so) => new EnbOwnHud[] { screen.Player, screen.Target, screen.TargetButtons, screen.Experience, screen.Bar, screen.Engine, screen.Group, screen.Buttons }.All(so);

    /// <summary>Each small button opens its window with a press, and closes it with the next one.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EachSmallButtonOpensItsWindow(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, station);
        var hands = new Hands(client);
        hands.Heard();
        var modern = client.Own.Things!.Modern!;
        var (chat, screen, windows, panel) = (modern.Chat, modern.Screen, (EnbPlayerWindows)session.Player1284!, (EnbChatPanel)session.ChatPanel!);
        Assert.True(Is(screen, static part => part.IsOpen));
        // The client's own four are gone from under them.
        Assert.True(EnbOwnInterface.Replaces(session.Player1284!.Key));
        List<string> pressed = [];
        foreach (var place in screen.Buttons.Hits.Where(static h => h.Part == EnbOwnButtons.Small).ToArray())
        {
            var button = (EnbOwnButton)place.Index;
            Func<bool> open = button switch
            {
                EnbOwnButton.Inventory => () => modern.Hold.IsOpen,
                EnbOwnButton.Vault => () => windows.IsOpen(EnbPlayerWindows.Vault),
                EnbOwnButton.Equipment => () => windows.IsOpen(EnbPlayerWindows.Equipment),
                EnbOwnButton.Skills => () => chat.Person.Skills.IsOpen,
                EnbOwnButton.Missions => () => chat.Person.Missions.IsOpen,
                EnbOwnButton.Factions => () => chat.Person.Factions.IsOpen,
                EnbOwnButton.Map => () => station ? chat.Maps.Station.IsOpen : chat.Maps.Sector.IsOpen,
                EnbOwnButton.Galaxy => () => chat.Maps.Galaxy.IsOpen,
                EnbOwnButton.Local => () => chat.Local.IsOpen,
                EnbOwnButton.Music => () => modern.Music.IsOpen,
                EnbOwnButton.Items => () => modern.Items.IsOpen,
                EnbOwnButton.Log => () => panel.PageF8 is EnbCaptainsLogWindow { Open7C: true },
                EnbOwnButton.Social or EnbOwnButton.Help => () => client.Own.Things.Desk.Menu.IsOpen,
                EnbOwnButton.Options => () => panel.Page104 is { Open7C: true },
                _ => throw new InvalidOperationException(button.ToString()),
            };
            Assert.False(open(), button + " is open before");
            hands.Click(screen.Buttons, place);
            hands.UntilHeard(open, button + " opens");
            pressed.Add(button.ToString());
            if (button == EnbOwnButton.Options) panel.CloseOptionsPage();
            else if (button is EnbOwnButton.Social or EnbOwnButton.Help) hands.Escape();
            else hands.Click(screen.Buttons, place);
            hands.UntilHeard(() => !open(), button + " closes");
            hands.Heard();
        }

        output.WriteLine(string.Join(' ', pressed));
        Assert.Equal(station ? "Inventory Vault Equipment Skills Missions Factions Map Galaxy Local Music Items Social Log Help Options" : "Inventory Equipment Skills Missions Factions Map Galaxy Local Music Items Social Log Help Options", string.Join(' ', pressed));
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>The round button beside the engine shows the damage meter and takes it away, when the player has the meter switched on; without that it is not there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonOfTheDamageMeterShowsIt() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var (own, engine) = (client.Own, client.Own.Things!.Modern!.Screen.Engine);
        var damage = own.Things!.Play.Damage;
        Assert.DoesNotContain(engine.Hits, static h => h.Part == EnbOwnEngine.Meter);
        own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { EnableDamageMeter = true, ShowDamageMeter = false } });
        hands.UntilHeard(() => engine.Hits.Any(static h => h.Part == EnbOwnEngine.Meter), "the button of the meter");
        foreach (bool shown in new[] { true, false, true })
        {
            hands.Click(engine, engine.Hits.Single(static h => h.Part == EnbOwnEngine.Meter));
            hands.UntilHeard(() => own.Options.Kept.Multibox.ShowDamageMeter == shown && damage.Options.DamageMeterVisible == shown, "the meter " + shown);
        }

        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>With multibox switched on there is a button for its menu: a press opens it, the next one or Escape closes it, and it goes with the button and with the interface.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonOfMultiboxOpensItsMenu() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var (own, menu, buttons) = (client.Own, client.Own.Things!.Multibox, client.Own.Things.Modern!.Screen.Buttons);
        static bool Is(EnbOwnWindow.Hit hit) => hit.Part == EnbOwnButtons.Small && hit.Index == (int)EnbOwnButton.Multibox;
        void Switch(bool on)
        {
            own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { Enabled = on } });
            hands.UntilHeard(() => buttons.Hits.Any(Is) == on, "the button " + on);
        }

        Assert.DoesNotContain(buttons.Hits, Is);
        Switch(true);
        for (int round = 0; round < 2; round++)
        {
            hands.Click(buttons, buttons.Hits.Single(Is));
            Assert.True(menu.IsOpen);
            if (round == 0) hands.Click(buttons, buttons.Hits.Single(Is));
            else hands.Escape();
            Assert.False(menu.IsOpen);
        }

        hands.Click(buttons, buttons.Hits.Single(Is));
        Assert.True(menu.IsOpen);
        Switch(false);
        Assert.False(menu.IsOpen);
        Switch(true);
        hands.Click(buttons, buttons.Hits.Single(Is));
        Assert.True(menu.IsOpen);
        client.Host.Window.Change(static p => p with { QualityOfLife = new(ModernUi: false) });
        hands.Heard();
        Assert.False(menu.IsOpen);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>He holds a button of the engine when the client begins to load, or takes retail's interface: the ship is let go of at once, and not only when he lets go of the mouse.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void TheEngineIsLetGoOfWhenTheClientLoads(bool loads) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var (desk, engine) = (client.Own.Things!.Desk, client.Own.Things.Modern!.Screen.Engine);
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        hands.Move(desk, engine.Hits.Single(static h => h.Part == EnbOwnEngine.Ahead).Bounds.Center);
        // With the option that a click goes on by itself nothing is held: without it.
        typeof(EnbCockpitWindow).GetProperty(nameof(EnbCockpitWindow.ClickLocks13C))!.SetValue(cockpit, false);
        hands.Button(true);
        hands.Heard();
        Assert.Equal(EnbCockpitWindow.Ahead, cockpit.Way144);
        if (loads)
        {
            session.LoadingView!.BeginWithoutNames();
            session.IsLoading = true;
        }
        else client.Host.Window.Change(static p => p with { QualityOfLife = new(ModernUi: false) });
        hands.Heard();
        // At once: the cockpit has heard it, whether or not it is stepped while the client loads.
        Assert.True(cockpit.Way144 == EnbCockpitWindow.Still || cockpit.AheadB8!.Released66);
        if (loads) ((EnbLoadingView)session.LoadingView!).End();
        session.IsLoading = false;
        hands.Heard();
        Assert.Equal(EnbCockpitWindow.Still, cockpit.Way144);
        hands.Button(false);
        Assert.Equal(EnbCockpitWindow.Still, cockpit.Way144);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>The buffs the server gives him stand under his frame, and retail's panel of them, its dark frame and its pictures, is not in the picture and takes no mouse, though it has them too: with one and with all fifteen, when one comes or goes, behind a station, in the next sector. With retail's interface it is
    /// there as retail has it, at once, there and back.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void RetailsPanelOfTheBuffsIsNotThereInTheModernUi() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, false);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        EnbBuffWindow Row() => (EnbBuffWindow)session.MainView1354!.Interface1D4!;
        var (good, bad) = EnbBuffWindowTests.Kinds();
        void Tell(int place, bool there)
        {
            var list = &((EnbShipAuxData*)session.GetPlayerObject()!.AuxDataTree)->BuffArray;
            var buff = (EnbBuffAuxData*)list->Begin[place];
            NextOwnWorld.Set(&buff->BuffType, there ? place % 2 == 0 ? good : bad : "");
            buff->IsPermanent.Value = 1;
            buff->Object.Property.State = list->Property.State = 2;
            hands.UntilHeard(() => Row().Buffs[place] is not null == there, $"buff {place} {there}");
        }

        void Take(bool modern) => client.Host.Window.Change(p => p with { QualityOfLife = new(ModernUi: modern) });
        // Where the picture of the first one is, in retail's interface.
        (float X, float Y) at = default;
        void Click()
        {
            (client.Surface.X, client.Surface.Y) = (at.X * client.Surface.PixelWidth, at.Y * client.Surface.PixelHeight);
            client.Surface.Events.Enqueue(new SDL.SDL_Event { motion = new() { type = SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION, x = client.Surface.X, y = client.Surface.Y } });
            hands.Heard();
            hands.Button(true);
            hands.Button(false);
        }

        void Is(bool modern, int many, string what)
        {
            hands.Heard();
            var row = Row();
            Assert.Equal(many, row.Buffs.ToArray().Count(static b => b is not null));
            Assert.True(modern == row.Mesh84.Model1C!.PeekScene() is null, what);
            Assert.Equal(modern ? many : 0, client.Own.Things!.Modern?.Screen.Player.Hits.Count(static h => h.Part == EnbOwnUnit.Buff) ?? 0);
        }

        Tell(0, true);
        Is(false, 1, "retail's");
        for (float y = .002f; y < 1 && at == default; y += .004f)
            for (float x = .002f; x < 1 && at == default; x += .004f)
                if (Row().Buffs[0]!.HitTest(x, y)) at = (x + .004f, y + .004f);
        Assert.NotEqual(default, at);
        Click();
        Assert.True(Row().Buffs[0]!.LongText84); // retail's answers there with the long text
        hands.Move(client.Own.Things!.Desk, new(client.Own.Things.Desk.Size.Width / 2, client.Own.Things.Desk.Size.Height / 2));
        hands.UntilHeard(() => !Row().Buffs[0]!.LongText84, "the long text goes");
        Take(true);
        Is(true, 1, "Modern");
        Click();
        Assert.False(Row().Buffs[0]!.LongText84 || Row().Buffs[0]!.Pressed64);
        for (int i = 1; i < 15; i++) Tell(i, true);
        Is(true, 15, "all of them");
        Take(false);
        Is(false, 15, "retail's with all");
        Take(true);
        Is(true, 15, "and back");
        for (int i = 14; i > 0; i--) Tell(i, false);
        Is(true, 1, "they went");
        Tell(0, false);
        Is(true, 0, "none");
        Tell(3, true);
        Is(true, 1, "a new one");
        session.OpenStation(false, 0x1234);
        hands.Heard();
        // In a station nothing of them is seen; retail's interface has its row there, at once, there and back.
        EnbBuffWindow Docked() => ((EnbStationView)((IEnbInterfaceClient)session).View1350!).Buffs1AC!;
        void IsDocked(bool modern)
        {
            hands.Heard();
            Assert.Equal(1, Docked().Buffs.ToArray().Count(static b => b is not null));
            Assert.Equal(modern, Docked().Mesh84.Model1C!.PeekScene() is null);
        }

        IsDocked(true);
        Take(false);
        IsDocked(false);
        Take(true);
        IsDocked(true);
        session.SetMode(0);
        hands.UntilHeard(() => !session.IsInAvatarPresentation && Row().Open7C, "out of the station");
        Is(true, 1, "behind a station");
        session.LoadingView!.BeginWithoutNames();
        session.IsLoading = true;
        EnbOwnInterface.NewSector();
        hands.Heard();
        ((EnbLoadingView)session.LoadingView!).End();
        session.IsLoading = false;
        Is(true, 1, "in the next sector");
        Take(false);
        Is(false, 1, "retail's at the end");
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>What the server says can be done with a wreck, with Loot among it, comes behind the Modern UI too, and Loot under the target's frame does it (the first Loot button flashes, and its model is in no scene there). With retail's
    /// interface it flashes; that ends when he goes over to the Modern UI.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWreckHasItsLootButton() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, false);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        var hulk = EnbClientGameObject.Create(session, 0x19, 81);
        session.AddGameObject(hulk);
        EnbVerbButton Loot()
        {
            cockpit.ScannerD4!.SetTarget(null);
            cockpit.ScannerD4.SetTarget(hulk);
            hands.Heard();
            var packet = new EnbPacketTestFrame().Net(81, 2).Int(unchecked((int)EnbVerbs.Scan), unchecked((int)EnbVerbs.Loot)).Make(0x5B);
            Assert.True(packet->Vt->ProcessPacket(packet, session));
            EnbPacket.Delete(packet);
            return Assert.Single(cockpit.ScannerD4.Verbs19C!.Buttons.ToArray(), static b => b.Verb64 == EnbVerbs.Loot);
        }

        void Take(bool modern) => client.Host.Window.Change(p => p with { QualityOfLife = new(ModernUi: modern) });
        var button = Loot();
        Assert.True(button.Flash20.Present);
        Take(true);
        hands.UntilHeard(() => client.Own.Things!.Modern?.Screen.Target.Hits.Any(static h => h.Part == EnbOwnUnit.Verb) == true, "the verbs");
        hands.Heard();
        Assert.False(button.Flash20.Present);
        button = Loot();
        Assert.False(button.Flash20.Present);
        var target = client.Own.Things!.Modern!.Screen.Target;
        hands.UntilHeard(() => target.Hits.Count(static h => h.Part == EnbOwnUnit.Verb) == 2, "Scan and Loot");
        cockpit.AllowLoot(hulk);
        Assert.Equal(81u, session.OpenHulk);
        // Loot at an open wreck shuts it. The second of the two is Loot, or the first: only one of them does that.
        foreach (var hit in target.Hits.Where(static h => h.Part == EnbOwnUnit.Verb).ToArray())
        {
            hands.Move(client.Own.Things.Desk, hit.Bounds.Center);
            hands.Button(true);
            hands.Button(false);
        }

        Assert.Equal(0u, session.OpenHulk);
        cockpit.ScannerD4!.SetTarget(null);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>The client's cockpit works on behind the parts and nobody sees it: its keys still fly the ship. With retail's interface it is seen, there and back while he plays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientsCockpitWorksOnBehindThem() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, false);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        string Flies()
        {
            string flies = "";
            var still = cockpit.Way144;
            for (char c = 'a'; c <= 'z'; c++)
            {
                bool moved = false;
                hands.Press(Hands.PlaceOf(c), c, c, () => moved = cockpit.Way144 != still);
                if (moved) flies += c;
                cockpit.OnAction(EnbCockpitWindow.Stop);
                if (((EnbChatPanel)session.ChatPanel!).Input140 is { Active3C: true }) hands.Escape();
            }

            return flies;
        }

        void Take(bool modern)
        {
            client.Host.Window.Change(p => p with { QualityOfLife = new(ModernUi: modern) });
            hands.Heard();
        }

        Assert.False(cockpit.IsUnseen);
        string flies = Flies();
        Assert.True(flies.Length > 0);
        for (int round = 0; round < 2; round++)
        {
            Take(true);
            Assert.True(cockpit.IsUnseen && cockpit.Open7C);
            var screen = client.Own.Things!.Modern!.Screen;
            Assert.True(Is(screen, static part => part.IsOpen));
            if (round == 0) Assert.Equal(flies, Flies());
            Take(false);
            Assert.False(cockpit.IsUnseen);
            Assert.True(Is(screen, static part => !part.IsOpen));
            Assert.Null(client.Own.Things.Desk.ButtonsAt);
        }

        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>One that fails each time stays shut until the next sector, it alone; what it stood for of the client's is there again.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatAFaultBringsBack(bool engine) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var screen = client.Own.Things!.Modern!.Screen;
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        nuint four = session.Player1284!.Key;
        Assert.True(cockpit.IsUnseen && EnbOwnInterface.Replaces(four));
        if (engine) screen.Engine.HasMeter = static () => throw new InvalidOperationException("made up");
        else screen.Buttons.Connection = static () => throw new InvalidOperationException("made up");
        if (!engine) client.Host.Window.Change(static p => p with { QualityOfLife = new(ModernUi: true, ConnectionIndicator: true) });
        EnbOwnHud broken = engine ? screen.Engine : screen.Buttons;
        hands.UntilHeard(() => EnbOwnInterface.IsShut(broken), "it is shut");
        hands.Heard();
        Assert.True(Is(screen, part => part.IsOpen == (part != broken)));
        Assert.Equal((!engine, engine), (cockpit.IsUnseen, EnbOwnInterface.Replaces(four)));
        Assert.Single(client.Told, static text => text.Contains("made up", StringComparison.Ordinal));
        // The next sector tries again.
        if (engine) screen.Engine.HasMeter = null;
        else screen.Buttons.Connection = static () => null;
        EnbOwnInterface.NewSector();
        hands.Heard();
        Assert.True(Is(screen, static part => part.IsOpen) && cockpit.IsUnseen && EnbOwnInterface.Replaces(four));
    });

    /// <summary>A window comes to the front with a press on it and goes behind with a press on another one, each of them; the mouse finds the one in front; what stands on the screen stays behind all of them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWindowComesToTheFrontWithAPress() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var modern = client.Own.Things!.Modern!;
        var desk = client.Own.Things.Desk;
        hands.Press(Hands.PlaceOf('o'), 'o', 'o');
        hands.Press(Hands.PlaceOf('g'), 'g', 'g');
        modern.Chat.Person.Toggle(modern.Chat.Person.Factions);
        modern.Chat.Local.Toggle();
        hands.Heard();
        EnbOwnWindow[] all = [modern.Hold, modern.Chat.Maps.Galaxy, modern.Chat.Person.Factions, modern.Chat.Local];
        Assert.All(all, static w => Assert.True(w.IsOpen, w.Name));
        // All over each other, each with an edge that no other one covers.
        EnbUiPoint[] places = [new(.05, .05), new(.07, .11), new(.02, .2), new(.11, .23)];
        for (int i = 0; i < all.Length; i++)
        {
            desk.Places!.Moved(all[i].Name, places[i]);
            all[i].PlacesChanged();
        }

        hands.Heard();
        var shared = all.Aggregate(new EnbUiRect(0, 0, desk.Size.Width, desk.Size.Height), static (r, w) => { double x = Math.Max(r.X, w.Bounds.X), y = Math.Max(r.Y, w.Bounds.Y); return new(x, y, Math.Min(r.Right, w.Bounds.Right) - x, Math.Min(r.Bottom, w.Bounds.Bottom) - y); });
        Assert.True(shared.Width > 20 && shared.Height > 20, string.Join("\n", all.Select(static w => w.Name + " " + w.Bounds)));
        for (int round = 0; round < 2; round++)
            foreach (var window in all)
            {
                // A place of its frame that no other one covers.
                List<EnbUiPoint> free = [];
                for (double y = window.Bounds.Y + 2; y < window.Bounds.Bottom && free.Count == 0; y += 3)
                    for (double x = window.Bounds.X + 2; x < window.Bounds.Right && free.Count == 0; x += 3)
                        if (desk.WindowAt(new(x, y)) == window && window.Hits.Last(h => h.Bounds.Contains(new EnbUiPoint(x, y))).Part == EnbOwnWindow.Body) free.Add(new(x, y));
                Assert.True(free.Count > 0, $"{window.Name} cannot be reached: {string.Join(", ", all.Select(static w => w.Name + " " + w.Bounds))}");
                hands.Click(window, new(EnbOwnWindow.Body, 0, new(free[0].X - .5, free[0].Y - .5, 1, 1), default, null));
                Assert.Same(window, desk.WindowAt(shared.Center));
                Assert.All(all, static w => Assert.True(w.IsOpen, w.Name));
            }

        Assert.All(modern.Chat.Windows, w => Assert.NotSame(w, desk.WindowAt(shared.Center)));
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });
}
