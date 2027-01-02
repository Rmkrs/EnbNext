using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Presentation;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The keys and the mouse in the window of the options as Windows sends them, through the whole ported client as the program makes it (<see cref="NextTypingTests.Hands"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextOptionKeysTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-option-keys-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>A control that waits takes the next key, and nothing else in the game hears it; shift alone is refused; Escape goes to the control or the question while there is one, and else it closes the window and nothing opens behind it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AControlTakesTheNextKey(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, station);
        var hands = new NextTypingTests.Hands(client);
        client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
        var (window, pages, chat) = (client.Own.Things!.Options, client.Own.Things.OptionPages, (EnbChatPanel)session.ChatPanel!);
        var player = (EnbPlayerWindows)session.Player1284!;
        chat.SetNextOptionsPage(1);
        client.Until(() => window.IsOpen && window.Hits.Count > 0, "the options");
        hands.Click(window, window.Hits.Single(h => (h.Part, h.Index) == (EnbOwnOptions.Category, pages.Categories.Select(static c => c.Key).ToList().IndexOf("controls"))));
        Assert.Equal("controls", pages.Category);
        hands.Turns(3);

        // The first key of the first control that can be changed.
        var cell = window.Hits.First(static h => h.Part == EnbOwnOptions.KeyOf && h.Index % 2 == 0);
        int row = cell.Index / 2 + window.First;
        string Shown() => pages.Rows[row].Choices![0];
        string before = Shown();
        hands.Click(window, cell);
        Assert.Equal("Press a key", Shown());
        string opens = Letter(session, "Cargo");
        hands.Press(NextTypingTests.Hands.PlaceOf(opens[0]), opens[0], opens[0], () => Assert.Equal(opens.ToUpperInvariant(), Shown()));
        Assert.False(player.IsOpen(EnbPlayerWindows.Cargo));
        Assert.False(pages.Question!.Value.Notice); // that key has something to do
        hands.Escape();
        Assert.True(pages.Question is null && window.IsOpen);
        Assert.Equal(before, Shown());

        hands.Click(window, cell);
        hands.Press(SDL_Scancode.SDL_SCANCODE_LSHIFT, (uint)SDL_Keycode.SDLK_LSHIFT);
        Assert.True(pages.Question!.Value.Notice);
        hands.Enter();
        Assert.True(pages.Question is null && window.IsOpen);
        Assert.Equal(before, Shown());

        hands.Click(window, cell);
        hands.Escape();
        Assert.True(pages.Question is not null && window.IsOpen);
        hands.Enter();
        Assert.True(pages.Question is null && window.IsOpen);

        hands.Escape();
        hands.Turns(3);
        Assert.False(window.IsOpen);
        Assert.Null(chat.Page104);
        Assert.False(player.IsOpen(EnbPlayerWindows.Cargo));
        Assert.Empty(client.Told);
    });

    /// <summary>Each kind of place with the mouse: a category, a tick and the one beside it, a slider that is dragged, a list and what is in it, a button, OK, Cancel and the cross; and a button of the mouse that is let go beside the place it was pressed on does nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeChangesThemWithTheMouse() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true, AlwaysShowLabels: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        var hands = new NextTypingTests.Hands(client);
        client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
        var (window, pages, chat, own) = (client.Own.Things!.Options, client.Own.Things.OptionPages, (EnbChatPanel)session.ChatPanel!, client.Own.Options);
        EnbOwnWindow.Hit Place(int part, int index = 0) => window.Hits.Single(h => (h.Part, h.Index) == (part, index));
        int Row(string label) => pages.Rows.Select(static (r, i) => (r.Label, i)).Single(r => r.Label == label).i - window.First;
        void Click(int part, int index = 0)
        {
            hands.Click(window, Place(part, index));
            hands.Turns(3);
        }

        void Open(string category)
        {
            chat.SetNextOptionsPage(1);
            client.Until(() => window.IsOpen && window.Hits.Count > 0, "the options");
            Click(EnbOwnOptions.Category, pages.Categories.Select(static c => c.Key).ToList().IndexOf(category));
            Assert.Equal(category, pages.Category);
        }

        void Gone() => client.Until(() => !window.IsOpen && chat.Page104 is null, "the game");

        Open("quality");
        int tick = Row("Auto form up");
        hands.Move(window.Desk, Place(EnbOwnOptions.Check, tick).Bounds.Center);
        hands.Button(true);
        hands.Move(window.Desk, Place(EnbOwnOptions.Check, tick + 1).Bounds.Center);
        hands.Button(false);
        hands.Turns(3);
        Assert.False(own.Now.AutoFormUp || pages.Rows[tick + 1].On);
        Click(EnbOwnOptions.Check, tick);
        Assert.True(own.Now.AutoFormUp && !own.Kept.Quality.AutoFormUp);
        Click(EnbOwnOptions.Check, Row("Enable damage meter"));
        int slider = Row("Encounter pause");
        var track = Place(EnbOwnOptions.Slider, slider).Bounds;
        hands.Move(window.Desk, track.Center);
        hands.Button(true);
        hands.Move(window.Desk, new(track.Right + 40, track.Center.Y)); // farther than it goes
        hands.Button(false);
        hands.Turns(3);
        Assert.Equal("60 s", pages.Rows[slider + window.First].ValueText);
        hands.Move(window.Desk, track.Center);
        Assert.Equal("60 s", pages.Rows[slider + window.First].ValueText); // let go
        Click(EnbOwnOptions.Cancel);
        Gone();
        Assert.False(own.Now.AutoFormUp || own.Kept.Multibox.EnableDamageMeter);

        Open("quality");
        Click(EnbOwnOptions.Check, tick);
        Click(EnbOwnOptions.Ok);
        Gone();
        Assert.True(own.Kept.Quality.AutoFormUp);

        Open("labels");
        Click(EnbOwnOptions.Side, 1);
        Assert.Equal(1, own.Now.HiddenIconKinds);
        Click(EnbOwnWindow.CloseButton);
        Gone();
        Assert.Equal(0, own.Now.HiddenIconKinds);

        Open("controls");
        string first = pages.Rows[3].Label;
        Click(EnbOwnOptions.Choice, 0);
        Click(EnbOwnOptions.Pick, 1);
        Assert.NotEqual(first, pages.Rows[3].Label);
        Assert.Equal(1, pages.Rows[0].Value);
        string[] Keys() => [.. pages.Rows.Where(static r => r.Kind == EnbModernOptionKind.Keys).Select(static r => string.Join('|', r.Choices!))];
        Click(EnbOwnOptions.Press, EnbOwnOptions.Buttons); // the first button of the second line
        string[] point = Keys();
        Click(EnbOwnOptions.Press, EnbOwnOptions.Buttons + 1);
        Assert.NotEqual(point, Keys());
        Click(EnbOwnOptions.Cancel);
        Gone();
        Assert.Empty(client.Told);
    });

    /// <summary>"Open chat logs folder" with the mouse: his logs are shown, also while he has switched the Modern UI off in this window and the button is dim; pressed and left it does nothing. The program that shows a folder is made up.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFolderOfTheLogsOpensAlsoWhileItIsDim() => EnbHostLoopTests.Alone(server =>
    {
        List<string> shown = [];
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }) { OnShowFolder = shown.Add };
        var session = NextTypingTests.Enters(client, false);
        var hands = new NextTypingTests.Hands(client);
        client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
        var (window, pages, chat) = (client.Own.Things!.Options, client.Own.Things.OptionPages, (EnbChatPanel)session.ChatPanel!);
        chat.SetNextOptionsPage(1);
        client.Until(() => window.IsOpen && window.Hits.Count > 0, "the options");
        EnbOwnWindow.Hit Place(int part, int index) => window.Hits.Single(h => (h.Part, h.Index) == (part, index));
        hands.Click(window, Place(EnbOwnOptions.Category, pages.Categories.Select(static c => c.Key).ToList().IndexOf("modern")));
        hands.Turns(3);
        int button = pages.Rows.Select(static (r, i) => (r, i)).Single(static x => x.r.Kind == EnbModernOptionKind.Button).i, modern = pages.Rows.Select(static (r, i) => (r, i)).Single(static x => x.r.Label == "Enable Modern UI").i;
        void Press()
        {
            See(client, hands, window, button, EnbOwnOptions.Press, EnbOwnOptions.Buttons);
            hands.Click(window, Place(EnbOwnOptions.Press, (button - window.First) * EnbOwnOptions.Buttons));
            hands.Turns(3);
        }

        Assert.True(pages.Rows[button].Enabled);
        Press();
        string logs = Assert.Single(shown);
        Assert.StartsWith(client.Folder, logs, StringComparison.OrdinalIgnoreCase);
        See(client, hands, window, modern, EnbOwnOptions.Check);
        hands.Click(window, Place(EnbOwnOptions.Check, modern - window.First));
        client.Until(() => client.Own.Things.Modern is null, "retail's interface behind the window");
        Assert.True(window.IsOpen && !pages.Rows[button].Enabled);
        Press();
        Assert.Equal([logs, logs], shown);
        See(client, hands, window, button, EnbOwnOptions.Press, EnbOwnOptions.Buttons);
        hands.Move(window.Desk, Place(EnbOwnOptions.Press, (button - window.First) * EnbOwnOptions.Buttons).Bounds.Center);
        hands.Button(true);
        hands.Move(window.Desk, new(2, 2));
        hands.Button(false);
        hands.Turns(3);
        Assert.Equal(2, shown.Count);
        Assert.True(window.IsOpen);
        hands.Escape();
        client.Until(() => !window.IsOpen && client.Own.Things.Modern is not null, "the Modern UI again");
        Assert.Empty(client.Told);
    });

    /// <summary>He gives the hold another key and leaves with OK: the new key opens it in the game and the old one does not, a key that he took from another control works here and not there any more, and the next session has both.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void OkKeepsAChangedKey(bool taken) => EnbHostLoopTests.Alone(server =>
    {
        string old, next, folder, kept = Path.Combine(_root, "his files");
        using (var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }))
        {
            var session = NextTypingTests.Enters(client, false);
            var hands = new NextTypingTests.Hands(client);
            client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
            var (window, pages, chat) = (client.Own.Things!.Options, client.Own.Things.OptionPages, (EnbChatPanel)session.ChatPanel!);
            var player = (EnbPlayerWindows)session.Player1284!;
            old = Letter(session, "Cargo");
            next = taken ? Letter(session, "Equipment") : Free(session);
            hands.Type(old);
            hands.Turns(3);
            Assert.True(player.IsOpen(EnbPlayerWindows.Cargo));
            hands.Type(old);
            hands.Turns(3);
            Assert.False(player.IsOpen(EnbPlayerWindows.Cargo));

            chat.SetNextOptionsPage(1);
            client.Until(() => window.IsOpen && window.Hits.Count > 0, "the options");
            EnbOwnWindow.Hit Place(int part, int index) => window.Hits.Single(h => (h.Part, h.Index) == (part, index));
            void Click(int part, int index = 0)
            {
                hands.Click(window, Place(part, index));
                hands.Turns(3);
            }

            Click(EnbOwnOptions.Category, pages.Categories.Select(static c => c.Key).ToList().IndexOf("controls"));
            Assert.Equal("controls", pages.Category);
            int Row() => pages.Rows.Select(static (r, i) => (r, i)).FirstOrDefault(x => x.r.Kind == EnbModernOptionKind.Keys && x.r.Enabled && x.r.Choices![0] == old.ToUpperInvariant(), (null!, -1)).i;
            for (int group = 1; Row() < 0; group++)
            {
                See(client, hands, window, 0, EnbOwnOptions.Choice);
                Click(EnbOwnOptions.Choice);
                Click(EnbOwnOptions.Pick, group);
            }

            int row = Row();
            See(client, hands, window, row, EnbOwnOptions.KeyOf, 2);
            Click(EnbOwnOptions.KeyOf, (row - window.First) * 2);
            hands.Type(next);
            Assert.Equal(taken, pages.Question is not null);
            if (taken) hands.Click(window, window.Hits.Single(static h => h.Part == EnbOwnOptions.Yes));
            hands.Turns(3);
            Assert.Null(pages.Question);
            Assert.Equal(next.ToUpperInvariant(), pages.Rows[row].Choices![0]);
            Assert.False(player.IsOpen(EnbPlayerWindows.Cargo));
            Click(EnbOwnOptions.Ok);
            client.Until(() => !window.IsOpen && chat.Page104 is null, "the game");
            Assert.Null(pages.Question);
            Plays(hands, player);
            Assert.Empty(client.Told);
            folder = client.Folder;
        }

        Copy(Path.Combine(folder, "output"), kept); // not before it has ended: it writes them behind the game

        using (var client = new Whole(_root, server, before: c => Copy(kept, Path.Combine(c.Folder, "output")), choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }))
        {
            var session = NextTypingTests.Enters(client, false);
            client.Until(() => client.Own.Things?.Modern is not null, "the windows of the next session");
            Assert.Equal(next, Letter(session, "Cargo"));
            Plays(new NextTypingTests.Hands(client), (EnbPlayerWindows)session.Player1284!);
        }

        // Each made-up client has a folder of its own; the next session finds what this one has left.
        static void Copy(string from, string to)
        {
            foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                string there = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(there)!);
                File.Copy(file, there, true);
            }
        }

        void Plays(NextTypingTests.Hands hands, EnbPlayerWindows player)
        {
            hands.Type(old);
            hands.Turns(3);
            Assert.False(player.IsOpen(EnbPlayerWindows.Cargo));
            hands.Type(next);
            hands.Turns(3);
            Assert.True(player.IsOpen(EnbPlayerWindows.Cargo));
            Assert.False(player.IsOpen(EnbPlayerWindows.Equipment));
            hands.Type(next);
            hands.Turns(3);
            Assert.False(player.IsOpen(EnbPlayerWindows.Cargo));
        }
    });

    /// <summary>The slider "Tool Tip Delay" with the mouse: as it is at first 600 ms, at the left end none, kept as 0 in his file; and the original interface of the next session has it from there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTooltipsWaitAsTheSliderSays() => EnbHostLoopTests.Alone(server =>
    {
        string folder, kept = Path.Combine(_root, "his files");
        using (var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }))
        {
            var session = NextTypingTests.Enters(client, false);
            var hands = new NextTypingTests.Hands(client);
            client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
            hands.Turns(5);
            var (window, pages, desk) = (client.Own.Things!.Options, client.Own.Things.OptionPages, client.Own.Things.Desk);
            var at = PlaceWithTip(hands, desk);
            (float, float) place = ((float)(at.X / desk.Size.Width), (float)(at.Y / desk.Size.Height));
            var (_, first) = Wait(client, hands, place, () => desk.Tooltip.Shown is not null);
            Assert.InRange(first, 590, 1000);

            ((EnbChatPanel)session.ChatPanel!).SetNextOptionsPage(1);
            client.Until(() => window.IsOpen && window.Hits.Count > 0, "the options");
            EnbOwnWindow.Hit Place(int part, int index = 0) => window.Hits.Single(h => (h.Part, h.Index) == (part, index));
            hands.Click(window, Place(EnbOwnOptions.Category, pages.Categories.Select(static c => c.Key).ToList().IndexOf("interface")));
            hands.Turns(3);
            Assert.Equal("50", Assert.Single(pages.Rows, static r => r.Kind == EnbModernOptionKind.Slider).ValueText);
            var track = window.Hits.Single(static h => h.Part == EnbOwnOptions.Slider).Bounds;
            hands.Move(desk, track.Center);
            hands.Button(true);
            hands.Move(desk, new(track.X - 40, track.Center.Y)); // farther than it goes
            hands.Button(false);
            hands.Turns(3);
            Assert.Equal("0", Assert.Single(pages.Rows, static r => r.Kind == EnbModernOptionKind.Slider).ValueText);
            hands.Click(window, Place(EnbOwnOptions.Ok));
            client.Until(() => !window.IsOpen, "the game");
            hands.Turns(3);
            Assert.Equal(0f, session.Options!.GetFloat("Interface_Tooltip_Delay"u8));
            var (pictures, _) = Wait(client, hands, place, () => desk.Tooltip.Shown is not null);
            Assert.InRange(pictures, 1, 4);
            Assert.Empty(client.Told);
            folder = client.Folder;
        }

        foreach (string file in Directory.EnumerateFiles(Path.Combine(folder, "output"), "*", SearchOption.AllDirectories))
        {
            string there = Path.Combine(kept, Path.GetRelativePath(Path.Combine(folder, "output"), file));
            Directory.CreateDirectory(Path.GetDirectoryName(there)!);
            File.Copy(file, there, true);
        }

        Assert.Matches(@"OptionName=Interface_Tooltip_Delay\s+OptionValue=0\.0+\s", string.Concat(Directory.GetFiles(kept, "player*_options.ini").Select(File.ReadAllText)));
        using (var client = new Whole(_root, server, before: c => { Directory.CreateDirectory(Path.Combine(c.Folder, "output")); foreach (string file in Directory.GetFiles(kept)) File.Copy(file, Path.Combine(c.Folder, "output", Path.GetFileName(file)), true); }, options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }))
        {
            var session = NextTypingTests.Enters(client, false);
            var hands = new NextTypingTests.Hands(client);
            hands.Turns(20);
            var play = new NextHideInterfaceTests.Play(client, session, server);
            var at = play.PlaceWithTooltip();
            (float, float) place = ((at.X + 320f) / 640f, (240f - at.Y) / 480f);
            var (pictures, _) = Wait(client, hands, place, () => play.Tooltip.IsShown);
            Assert.InRange(pictures, 1, 4);
            Set(session, 50f);
            var (_, then) = Wait(client, hands, place, () => play.Tooltip.IsShown);
            Assert.InRange(then, 590, 1000);
        }

        static unsafe void Set(EnbSClient session, float value) => session.Options!.FindFloat("Interface_Tooltip_Delay"u8)->Value = value;
    });

    // From the event of the mouse on: the pictures, and the milliseconds.
    private static (int Pictures, double Milliseconds) Wait(Whole client, NextTypingTests.Hands hands, (float X, float Y) place, Func<bool> shown)
    {
        hands.Move(.5f, .42f);
        hands.Turns(3);
        Assert.False(shown());
        (client.Surface.X, client.Surface.Y) = (place.X * client.Surface.PixelWidth, place.Y * client.Surface.PixelHeight);
        SDL_Event e = default;
        e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
        client.Surface.Events.Enqueue(e);
        int before = client.Surface.Presented;
        var time = System.Diagnostics.Stopwatch.StartNew();
        client.Until(shown, "the tooltip");
        return (client.Surface.Presented - before, time.Elapsed.TotalMilliseconds);
    }

    // The middle of a place of one of Next's windows that says something.
    private static EnbUiPoint PlaceWithTip(NextTypingTests.Hands hands, EnbOwnDesk desk)
    {
        var windows = new HashSet<EnbOwnWindow>();
        for (double y = 5; y < desk.Size.Height; y += 10)
            for (double x = 5; x < desk.Size.Width; x += 10)
                if (desk.WindowAt(new(x, y)) is { } window) windows.Add(window);
        foreach (var at in windows.SelectMany(static w => w.Hits).Where(static h => h.Part != EnbOwnWindow.Body).Select(static h => h.Bounds.Center).ToArray())
        {
            hands.Move(desk, at);
            if (desk.Hovered is { Hover.Part: not EnbOwnWindow.Nothing } window && !string.IsNullOrEmpty(window.Tip)) return at;
        }

        throw new InvalidOperationException("nothing says anything");
    }

    // The wheel over the lines, as Windows sends it, until that line is there.
    private static void See(Whole client, NextTypingTests.Hands hands, EnbOwnOptions window, int row, int part, int each = 1)
    {
        var pane = window.Hits.Single(static h => h.Part == EnbOwnPage.ListPart).Bounds;
        hands.Move(window.Desk, new(pane.X + 2, pane.Y + 2));
        bool There() => window.Hits.Any(h => (h.Part, h.Index) == (part, (row - window.First) * each));
        for (int i = 0; i < 60 && !There(); i++)
        {
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
            e.wheel.y = row < window.First ? 1 : -1;
            (e.wheel.mouse_x, e.wheel.mouse_y) = (client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            hands.Heard();
        }

        hands.Turns(3);
        Assert.True(There(), $"line {row} is not seen from {window.First}");
    }

    // A letter that nothing has: the original's own keys leave one, which an action of Next's has; it gives it up.
    private static unsafe string Free(EnbSClient session)
    {
        var keys = EnbControlKeysManager.Find(session)!.Keys;
        for (char c = 'A'; c <= 'Z'; c++)
        {
            bool used = false;
            foreach (ref var mapping in keys[..EnbControlKeysManager.RetailCount]) used |= mapping.First.Key == c || mapping.Second.Key == c;
            if (used) continue;
            foreach (ref var mapping in keys[EnbControlKeysManager.RetailCount..])
                for (int set = 0; set < 2; set++)
                    if (mapping[set].Key == c) mapping[set] = default;
            return ((char)(c + 32)).ToString();
        }

        throw new InvalidOperationException("no free letter");
    }

    // The letter that opens one of the player's windows, by the keys he has.
    private static unsafe string Letter(EnbSClient session, string name)
    {
        foreach (ref var mapping in EnbControlKeysManager.Find(session)!.Keys)
            if (mapping.Definition->Name.ToString() == name && mapping.First is { Flags: 0, Key: >= 'A' and <= 'Z' } key) return ((char)(key.Key + 32)).ToString();
        throw new InvalidOperationException("no letter for " + name);
    }
}
