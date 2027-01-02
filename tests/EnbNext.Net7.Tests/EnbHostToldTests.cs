using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Presentation;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The reports about lag and what Discord shows, in the whole ported client as the program plugs them in. Neither the Forge nor Discord is reached. What the two do with it is NextReportsTests' and NextPresenceTests'.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostToldTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-told-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    internal sealed class Forge : HttpMessageHandler
    {
        public readonly List<(string Address, byte[] Package)> Came = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            byte[] package = await request.Content!.ReadAsByteArrayAsync(stop);
            lock (Came) Came.Add((request.RequestUri!.ToString(), package));
            return new(HttpStatusCode.OK) { Content = new StringContent("{\"report\":77}") };
        }
        protected override void Dispose(bool disposing) { }
    }

    /// <summary>A Discord that is not there.</summary>
    internal sealed class Friends
    {
        public int Made;
        public DiscordPresenceClient Connect()
        {
            Made++;
            return new(static _ => Task.FromResult<Stream?>(null));
        }
    }

    private static readonly EnbQualityOfLifeOptions s_modern = new(ModernUi: true);

    private static string TextOf(byte[] package, string name)
    {
        using var zip = new ZipArchive(new MemoryStream(package));
        using var reader = new StreamReader(zip.Entries.Single(e => e.Name == name).Open());
        return reader.ReadToEnd();
    }

    private static string[] Lines(Whole client)
    {
        var lines = client.Own.Lines;
        var all = new List<string>();
        for (long i = lines.First; i < lines.End; i++) all.Add(lines[i].Text.ToString().Replace("SYSTEM: ", ""));
        return [.. all];
    }

    /// <summary>"/report" records, says so and sends; what is sent says where the player is and on what, and names nobody.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void AReportIsAskedForAndSent() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        Assert.Empty(client.Forge.Came);
        var session = EnbOwnThingsTests.Enters(client);
        EnbStarMapInterfaceTests.World.Say(&session.Galaxy12A0->SectorAC, "Titan");
        session.Galaxy12A0->Place7C++;
        var report = client.Report;
        string name = client.Host.CharacterName;
        Assert.True(session.OwnCommands!.Run("  /REPORT "u8));
        Assert.False(report.Run("/reports"u8));
        Assert.Contains("Recording 30 seconds for a report to the developer. Keep playing as usual.", Lines(client));

        report.Log(name + " and madeup were here; CONTAINED FAULT (made up)");
        var (summary, files, names) = report.Gather(new EnbLagMonitor(), new(EnbLagKind.Stutter, "a stutter", new(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc)), unasked: true);
        string all = TextOf(EnbLagReport.Package(summary, files, names), "session.log"), said = summary.ToJsonString();
        Assert.Contains("were here", all);
        Assert.DoesNotContain(name, all);
        Assert.DoesNotContain("madeup", all);
        Assert.Contains("FAULT", files.Single(static f => f.Name == "issues.txt").Text);
        Assert.DoesNotContain(files.Single(static f => f.Name == "issues.txt").Text.Split('\n'), static l => !l.Contains("FAULT"));
        Assert.Equal(["timeline.csv", "frames.csv", "session.log", "issues.txt"], files.Select(static f => f.Name));
        Assert.Equal(("stutter", true), ((string)summary["trigger"]!["kind"]!, (bool)summary["trigger"]!["automatic"]!));
        var game = summary["game"]!;
        Assert.Equal(("Titan", false, "Enforcer", 12, "modern", 1), ((string)game["sector"]!, (bool)game["docked"]!, (string)game["profession"]!, (int)game["level"]!, (string)game["interface"]!, (int)game["multiboxClients"]!));
        Assert.True((int)summary["performance"]!["frameRateCap"]! > 0);
        var system = summary["system"]!;
        Assert.Equal((client.Surface.PixelWidth, client.Surface.PixelHeight), ((int)system["window"]!["width"]!, (int)system["window"]!["height"]!));
        Assert.Equal(["The card", "Another"], system["adapters"]!.AsArray().Select(static a => (string)a!["name"]!));
        Assert.Equal([true, false], system["adapters"]!.AsArray().Select(static a => (bool)a!["used"]!));
        Assert.False(string.IsNullOrWhiteSpace((string)system["cpu"]!));
        Assert.True((bool)Assert.Single(system["displays"]!.AsArray())!["game"]!);
        Assert.DoesNotContain("SoundSettingsOwner\":1", said);
    });

    /// <summary>What the monitor finds is offered in the chat, with the Modern UI as a line that can be clicked, and goes at once when the player chose that; not at all when he does not want it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    public void WhatIsFoundIsOffered(bool modern, bool wants, bool unasked) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern, LagReports: wants, LagReportsAutomatic: unasked));
        EnbOwnThingsTests.Enters(client);
        var asked = (IEnbReportedClient)client.Report;
        Assert.Equal((true, true, 0, wants, unasked, modern, true), (asked.IsPlaying, asked.IsInFront, asked.Station, asked.WantsReports, asked.SendsUnasked, asked.HasLinks, asked.CanSay));
        Assert.Equal((false, false), (asked.KeepsLast, asked.SendsLastUnasked));
        client.Surface.IsFront = false;
        Assert.False(asked.IsInFront);
        Assert.Equal(client.Host.PerSecond, asked.FrameRateCap);
        client.Host.Session!.IsLoading = true;
        Assert.False(asked.IsPlaying);
        client.Host.Session.IsLoading = false;
        int clicked = 0;
        if (modern)
        {
            asked.SayWithLink("Click me", () => clicked++);
            var options = client.Own.Options;
            foreach (bool on in new[] { false, true })
            {
                options.Keep(options.Kept with { Quality = options.Kept.Quality with { ModernUi = on } }); // the original interface for a while
                for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
                Assert.Equal(on, client.Own.Things!.Modern is not null);
            }

            Assert.Equal("Click me", client.Own.Things!.Modern!.Chat.LinkOf("Click me"));
            client.Own.Things!.Modern!.Chat.FollowLink("Click me");
            Assert.Equal(1, clicked);
        }
        else asked.Say("Click me");
        Assert.Contains("Click me", Lines(client));
        client.Report.AskForReport();
        Assert.Contains(Lines(client), static l => l.StartsWith("Recording 30 seconds", StringComparison.Ordinal));
        client.Host.End();
        Assert.False(asked.CanSay || asked.IsPlaying);
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>A turn that stands still because of the player is no freeze: he moves the window or holds it, changes the picture or the interface, or the browser starts. Behind it one is found again.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("moved")]
    [InlineData("sized")]
    [InlineData("held")]
    [InlineData("focus")]
    [InlineData("picture")]
    [InlineData("detail")]
    [InlineData("interface")]
    [InlineData("browser")]
    public void WhatThePlayerDoesHimselfIsNoFreeze(string what) => EnbHostLoopTests.Alone(server =>
    {
        const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        using var client = new Whole(_root, server, choices: new(ModernUi: true));
        var session = EnbOwnThingsTests.Enters(client);
        var monitor = ((EnbHostReports)typeof(EnbHostTold).GetField("_reports", Own)!.GetValue(client.Report)!).Monitor;
        void Turns(int milliseconds)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.ElapsedMilliseconds < milliseconds;) Assert.True(client.Host.Turn());
        }
        // Once, in the question for the messages of the next turn.
        void Stands(Action? also)
        {
            client.Surface.OnPoll = () =>
            {
                client.Surface.OnPoll = null;
                also?.Invoke();
                Thread.Sleep(1100);
                if (what == "held" && also is not null) client.Surface.Held!();
            };
            while (client.Surface.OnPoll is not null) Assert.True(client.Host.Turn());
            Turns(200); // it is as long as the next one begins
        }
        void Event(SDL.SDL_EventType type) => client.Surface.Events.Enqueue(new() { type = (uint)type });

        Turns(200);
        typeof(EnbLagMonitor).GetField("_holdUntil", Own)!.SetValue(monitor, 0L); // the world has settled
        Turns(200);
        Stands(what switch
        {
            "moved" => () => Event(SDL.SDL_EventType.SDL_EVENT_WINDOW_MOVED),
            "sized" => () => Event(SDL.SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED),
            "focus" => () => ((INextFocusWindow)client.Host.Window).Place(new(0, 0, 1024, 768), false),
            "picture" => () => client.Host.Window.Change(static p => p with { EnhancedGraphics = new(true, false) }),
            "detail" => () => ((IEnbInterfaceClient)session).TakeGraphicsOptions(),
            "interface" => () => client.Host.Window.Change(static p => p with { QualityOfLife = p.QualityOfLife! with { ModernUi = false } }),
            "browser" => () => client.Browser.Any = true,
            _ => static () => { },
        });
        Assert.Null(monitor.Detected);
        Turns(what == "browser" ? 5200 : 2200);
        Assert.Null(monitor.Detected);
        Stands(null);
        Assert.Equal(EnbLagKind.Freeze, monitor.Detected?.Kind);
    });

    private static void Press(Whole client, SDL.SDL_Keymod held, bool again = false)
    {
        SDL.SDL_Event e = default;
        e.type = (uint)SDL.SDL_EventType.SDL_EVENT_KEY_DOWN;
        (e.key.scancode, e.key.key, e.key.mod, e.key.repeat) = (SDL.SDL_Scancode.SDL_SCANCODE_F12, SDL.SDL_Keycode.SDLK_F12, held, again);
        client.Surface.Events.Enqueue(e);
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
    }

    /// <summary>The last minutes are saved with Ctrl+F12 and with "/blackbox", and never by themselves. The chat says where, and nothing else; with the Modern UI a click shows the folder. Turned off, nothing is kept, and turned on again in the middle it goes on from there.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLastMinutesAreSaved(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        const SDL.SDL_Keymod Control = SDL.SDL_Keymod.SDL_KMOD_LCTRL;
        using var box = new NextBlackBox(static text => throw new InvalidOperationException(text));
        using var client = new Whole(_root, server, choices: new(ModernUi: modern, BlackBox: true), box: box);
        List<string> shown = [];
        client.OnShowFolder = shown.Add;
        var session = EnbOwnThingsTests.Enters(client);
        string folder = Path.Combine(client.Folder, "recordings");
        string[] Files() => Directory.Exists(folder) ? [.. Directory.GetFiles(folder).Order(StringComparer.Ordinal)] : [];
        string[] Saved() => [.. Lines(client).Where(static l => l.StartsWith("Black box saved: ", StringComparison.Ordinal))];
        client.Surface.Events.Enqueue(new() { type = (uint)SDL.SDL_EventType.SDL_EVENT_WINDOW_MOVED });
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.5);) Assert.True(client.Host.Turn());
        Press(client, 0);
        Press(client, Control | SDL.SDL_Keymod.SDL_KMOD_LSHIFT);
        Press(client, Control, again: true);
        Assert.Empty(Files());

        Press(client, Control);
        client.Until(() => Saved().Length == 1, "the file");
        string file = Assert.Single(Files());
        Assert.EndsWith(".enbrec", file, StringComparison.Ordinal);
        Assert.Equal("Black box saved: " + file, Saved()[0].Replace("\n", "", StringComparison.Ordinal)); // and not a word more
        Assert.DoesNotContain(NextBlackBoxSaver.Holds, Lines(client));
        byte[] bytes = File.ReadAllBytes(file);
        Assert.Equal(NextBlackBox.CanBePlayed, BitConverter.ToInt32(bytes, 16));
        var all = NextBlackBoxTests.Read(bytes);
        Assert.Contains(all, static x => x.Kind == NextRecording.Kind.Picture);
        Assert.Contains(all, static x => x.Kind == NextRecording.Kind.Picture && System.Runtime.InteropServices.MemoryMarshal.Read<NextRecording.Of>(x.What).Flags >> 4 == 1); // the window was moved
        string who = client.Host.CharacterName;
        Assert.DoesNotContain(all, x => x.What.AsSpan().IndexOf(Encoding.Latin1.GetBytes(who)) >= 0);
        if (modern)
        {
            client.Own.Things!.Modern!.Chat.FollowLink(Saved()[0]);
            Assert.Equal([folder], shown);
        }

        Assert.True(session.OwnCommands!.Run(" /BLACKBOX "u8));
        client.Until(() => Saved().Length == 2, "another one");
        Assert.Equal(2, Files().Length); // the first one is still there
        if (modern)
        {
            client.OnShowFolder = static _ => throw new IOException("madeup");
            client.Own.Things!.Modern!.Chat.FollowLink(Saved()[1]);
            Assert.Contains("The folder could not be opened.", Lines(client));
        }

        client.Host.Window.Change(static p => p with { QualityOfLife = p.QualityOfLife! with { BlackBox = false } });
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.False(box.HasAny || EnbTurnParts.On);
        Assert.Equal((0, false), Of(box));
        Press(client, Control);
        Assert.Contains(Lines(client), static l => l.StartsWith("The black box is off.", StringComparison.Ordinal));
        session.AddGameObject(EnbClientGameObject.Create(session, 0, 0x40123456)); // somebody who came while the box was off
        client.Host.Window.Change(static p => p with { QualityOfLife = p.QualityOfLife! with { BlackBox = true } });
        Assert.True(client.Host.Turn());
        byte[] number = BitConverter.GetBytes(0x40123456);
        EnbNext.Net7.Retail.EnbFrameTexts.Players(number);
        Assert.NotEqual(BitConverter.GetBytes(0x40123456), number);
        NextBlackBoxTests.Frame(0x07, new EnbPacketTestFrame().Int(1)); // a message of a sector whose beginning is not there
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.5);) Assert.True(client.Host.Turn());
        Press(client, Control);
        client.Until(() => Saved().Length == 3, "one from the middle on");
        Assert.Equal(3, Files().Length);
        Assert.Equal(1, Files().Count(static f => BitConverter.ToInt32(File.ReadAllBytes(f), 16) == 0)); // it has no beginning
        client.Host.End();
        Assert.Equal(3, Files().Length);
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });

    // Its bytes with the blocks of the recorder, and whether there is a thread that writes.
    private static (long Bytes, bool Writes) Of(NextBlackBox box)
    {
        object? Get(string name) => typeof(NextRecording).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(box.Recording);
        return (box.Bytes + (int)Get("_blocks")!, Get("_writer") is not null);
    }

    /// <summary>Until the player turns it on there is no black box: no memory, no thread, nothing is measured, and nobody listens to what is read. Ctrl+F12 and "/blackbox" say that it is off, and save nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OffThereIsNothingOfTheBox() => EnbHostLoopTests.Alone(server =>
    {
        using var box = new NextBlackBox(static text => throw new InvalidOperationException(text));
        using var client = new Whole(_root, server, box: box);
        var session = EnbOwnThingsTests.Enters(client);
        for (int i = 0; i < 100; i++) Assert.True(client.Host.Turn());
        Assert.False(client.Host.Window.Preferences.QualityOfLife?.BlackBox == true || box.HasAny || EnbTurnParts.On);
        Assert.Equal((0, false), Of(box));
        Assert.Null(client.Host.Network.Wire);
        Assert.Null(typeof(EnbNext.Net7.Retail.EnbFrameTexts).GetField("s_to", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null));
        int Told() => Lines(client).Count(static l => l == NextBlackBoxSaver.IsOff);
        Press(client, SDL.SDL_Keymod.SDL_KMOD_LCTRL);
        client.Until(() => Told() == 1, "that it is off");
        Assert.True(session.OwnCommands!.Run("/blackbox"u8));
        client.Until(() => Told() == 2, "and again");
        Assert.False(Directory.Exists(Path.Combine(client.Folder, "recordings")));
        client.Host.End();
    });

    /// <summary>One of a session before goes with the first turn in the game.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OneThatWaitsGoesWithTheNextStart() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before: static client =>
        {
            string folder = Directory.CreateDirectory(Path.Combine(client.Folder, "reports")).FullName;
            File.WriteAllText(Path.Combine(folder, "report-20261224-100000-000.zip"), "a report");
        });
        EnbOwnThingsTests.Enters(client);
        client.Until(() => Lines(client).Contains("An earlier report was sent to the developer as report #77. Thank you!"), "its number");
        var (address, package) = Assert.Single(client.Forge.Came);
        Assert.Equal(("http://forge.invalid/reports", "a report"), (address, Encoding.UTF8.GetString(package)));
    });

    /// <summary>Discord is looked for when the player wants that and there is something to show, and with the end of the session nothing is shown.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void WhatTheFriendsSee() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        IEnbPresentClient shown = client.Report;
        Assert.Equal((false, false, null), (shown.IsPlaying, shown.IsThere, shown.Place));
        var session = EnbOwnThingsTests.Enters(client);
        EnbStarMapInterfaceTests.World.Say(&session.Galaxy12A0->SectorAC, "Titan");
        session.Galaxy12A0->Place7C++;
        Assert.Equal((true, true, "Titan", false, 12, "Enforcer", client.Host.CharacterName), (shown.IsPlaying, shown.IsThere, shown.Place, shown.IsDocked, shown.Level, shown.Class, shown.Name));
        Assert.Same(shown.Place, shown.Place);
        EnbStarMapInterfaceTests.World.Say(&session.Galaxy12A0->SectorAC, "Luna");
        session.Galaxy12A0->Place7C++;
        Assert.Equal("Luna", shown.Place);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.5);) Assert.True(client.Host.Turn()); // it looks once a second
        Assert.Equal(0, client.Friends.Made); // he has not chosen it
        client.Host.Window.Change(static p => p with { DiscordPresence = new(true, true) });
        client.Until(() => client.Friends.Made == 1, "the way to Discord");
        session.IsLoading = true;
        Assert.Equal((true, false), (shown.IsPlaying, shown.IsThere));
        // The server is lost: he is at the login, and nothing is shown.
        client.Host.Network.Session!.Dispose();
        client.Until(() => client.Host.Kernel!.Front04 is EnbLoginTask, "the login");
        Assert.False(shown.IsPlaying);
        client.Host.End();
        Assert.False(shown.IsPlaying);
        Assert.Equal(1, client.Friends.Made);
    });

    /// <summary>As long as another client of the player shows them all, this one looks for no Discord; then it does it, and at the end the next one may.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void SeveralShowThemselvesAsOne() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        Directory.CreateDirectory(client.Own.Others);
        using (var another = MultiboxPeer.TryAcquirePresenceLease(client.Own.Others))
        {
            Assert.NotNull(another);
            var session = EnbOwnThingsTests.Enters(client);
            EnbStarMapInterfaceTests.World.Say(&session.Galaxy12A0->SectorAC, "Titan");
            session.Galaxy12A0->Place7C++;
            var box = client.Own.Box!;
            client.Own.Options.Keep(client.Own.Options.Kept with { Multibox = new(true, CombinePresence: true) });
            client.Until(() => box.Bus is not null, "the way to the others");
            client.Host.Window.Change(static p => p with { DiscordPresence = new(true, false) });
            client.Until(() => box.Bus!.Current.Presence is not null, "what the others hear");
            Assert.Equal("Titan", box.Bus!.Current.Presence!.Details);
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.5);) Assert.True(client.Host.Turn());
            Assert.Equal(0, client.Friends.Made);
        }

        client.Until(() => client.Friends.Made == 1, "its turn to show them");
        Assert.Null(MultiboxPeer.TryAcquirePresenceLease(client.Own.Others));
        // Each for itself again: another way to Discord, for the one before has ended with the lease.
        client.Own.Options.Keep(client.Own.Options.Kept with { Multibox = new(true) });
        client.Until(() => client.Friends.Made == 2, "its own again");
        client.Host.End();
        using var next = MultiboxPeer.TryAcquirePresenceLease(client.Own.Others);
        Assert.NotNull(next);
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });
}
