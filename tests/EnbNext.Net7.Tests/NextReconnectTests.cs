using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using EnbNext.App;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;

namespace EnbNext.Net7.Tests;

/// <summary>"/reconnect" and the transfer that never came, with the ported login, the ported game, the kernel and the network's host as the client has them. The server is the test's own on this PC (127.0.0.1). Names, passwords and tickets are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextReconnectTests : IDisposable
{
    private const int Avatar = 0x01020304;
    private readonly EnbLoginTaskTests _globals = new();        // the packets, the keys, the arguments; and puts them back

    public void Dispose()
    {
        EnbKernel.Instance?.Destroy();
        _globals.Dispose();
    }

    /// <summary>What lies around the tasks, as the loop of the host will have it: the network, the options' file, the system.</summary>
    internal sealed class World : IEnbLoginWorld, IEnbGameTaskWorld, IEnbKernelSystem, IEnbChatListener
    {
        IEnbNextLogin? IEnbLoginWorld.NextLogin => null;
        public required EnbHostNetwork Network;
        public readonly List<string> Said = [];
        public int Now = 1000, Logins;

        public bool DealWithMessages() => false;
        public int Milliseconds => Now;
        public void Sleep(int milliseconds) => Now += milliseconds;

        public EnbConnection* CreateConnection(ReadOnlySpan<byte> name, bool waits) => Network.ConnectToGlobal();
        public IEnbTicketSource Tickets => Network.Tickets;
        public bool ConnectsMeanwhile => true;
        public ReadOnlySpan<byte> WhyNotConnected => Network.WhyNotConnected is { Length: > 0 } why ? Encoding.Latin1.GetBytes(why + "\0") : default;
        public void TakeScreenshot() { }
        public bool TutorialCompleted { get; set; } = true;
        public void OpenAccountPage() { }

        public EnbKernelTask MakeSession(byte* name, byte* password, EnbSectorJoinData* join, EnbHeapString* text10D0, int sector)
        {
            var game = new EnbGameTask(this, name, password);
            game.Start(join, (uint)sector);
            game.Client78!.ChatListener = this;
            return game;
        }

        public EnbConnection* ConnectToMaster(uint address) => Network.ConnectToMaster();
        public EnbConnection* ConnectTo(uint address, ushort port) => Network.ConnectToSector();
        public EnbOptionsManager LoadOptions(long avatar) => EnbSClientSequenceTests.OwnOptions();
        public void SessionEnds(EnbSClient client) { }
        public void SaveOptions(EnbOptionsManager options) => options.Destroy();
        public int Connections => Network.Connections;

        public EnbKernelTask? MakeLogin(byte* name, byte* password, bool again)
        {
            Logins++;
            return EnbLoginTask.MakeAgain(this, name, password, again);
        }

        void IEnbChatListener.Add(int kind, ref readonly EnbHeapString line) => Said.Add(kind + " " + Encoding.Latin1.GetString(line.Span).TrimEnd('\0'));
    }

    internal static void Trust(EnbHostNetwork network) => network.SecureTickets.TrustForTests = static how =>
    {
        how.CertificateChainPolicy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        how.CertificateChainPolicy.CustomTrustStore.Add(Server.Certificate);
    };

    /// <summary>A client and its server.</summary>
    internal sealed class Stage : IDisposable
    {
        public readonly Server Server;
        public readonly World World;
        public readonly EnbKernel Kernel;
        public readonly EnbHostReconnect Reconnect;
        public readonly EnbHostWayBack WayBack;
        public bool ByArguments;
        public readonly List<string> Log = [];
        public readonly List<Exception> Told = [];
        public long Clock = 1_000_000;
        public (int, int, string, int, int, int)[] People = [(0, 11, "Aaa", 0, 0, 0), (3, 12, "Bbb", 2, 1, 1)];

        public Stage()
        {
            Server = new Server();
            Server.Answers[0x2000] = _ => (0x2001, Encoding.Latin1.GetBytes("Valid=TRUE\r\nTicket=some-made-up-ticket\r\n"));
            Server.Answers[0x200F] = _ => null;
            Server.Answers[0x2002] = _ => (0x70, List());
            Server.Answers[0x2004] = _ => (0x6F, [.. new byte[0x14], 1, 2, 3, 4]);
            Server.Answers[0x2008] = _ => (0x2009, [.. BitConverter.GetBytes(77), .. BitConverter.GetBytes((ushort)Server.PortOf(Server.Place))]);
            Server.Answers[0x2026] = _ => (0x2027, BitConverter.GetBytes((ushort)Server.PortOf(Server.Place)));
            World = new World { Network = new EnbHostNetwork(Server.Options) { GlobalRest = 0, Failed = ex => { lock (Told) Told.Add(ex); }, Clock = () => Interlocked.Read(ref Clock) } };
            Trusts(true);
            World.Network.Begin();
            Reconnect = new EnbHostReconnect(World.Network, Log.Add, () => Clock);
            WayBack = new EnbHostWayBack(name =>
            {
                var login = new EnbLoginTask(World, EnbLoginTask.ModeLogin);
                if (name != null) login.SetUserName(name);
                return login;
            }, Reconnect, () => ByArguments);
            Kernel = new EnbKernel(World);
        }

        /// <summary>The client takes the certificate of the test's server, which no Windows knows.</summary>
        public void Trusts(bool it)
        {
            if (it) Trust(World.Network);
            else World.Network.SecureTickets.TrustForTests = null;
        }

        /// <summary>What he is told; "Connecting to server..." goes by itself.</summary>
        public string Reason => Asked.StartsWith("Connecting to server", StringComparison.Ordinal) ? "" : Asked;

        private byte[] List()
        {
            var body = EnbLoginTaskTests.List(People);
            byte* frame = body.Frame(0x70);
            byte[] all = new ReadOnlySpan<byte>(frame + 4, body.Length).ToArray();
            EnbRetailHeap.FreeMemory(frame);
            Array.Resize(ref all, Server.ListBytes);
            return all;
        }

        public EnbLoginTask? Login => Kernel.Front04 as EnbLoginTask;
        public EnbGameTask? Game => Kernel.Front04 as EnbGameTask;

        /// <summary>What happens in a turn behind the look of the host at the line and before the tasks have theirs.</summary>
        public Action? Between;

        public void Turn()
        {
            World.Now += 16;
            WayBack.Before(Kernel);
            Between?.Invoke();
            Kernel.Tick();
            Reconnect.Turn(Kernel);
            WayBack.Behind(Kernel);
        }

        public void Until(Func<bool> done, string what)
        {
            for (var since = Stopwatch.StartNew(); !done(); Thread.Sleep(1))
            {
                Assert.True(since.Elapsed < TimeSpan.FromSeconds(30), $"it never comes: {what}; {Kernel.Front04?.GetType().Name}, mode {Login?.Mode24}, connected {Login?.Connected30}, lines {Server.Globals} ({string.Join(" ", Server.OverGlobal.Select(o => o.ToString("X")))}), asked {Asked}, said {string.Join(" / ", World.Said)}, told {string.Join(" / ", Told.Select(t => t.Message))}");
                Turn();
            }
        }

        public string Asked => (Login?.Question34 as EnbQuestionWindow) is { Open7C: true } question
            ? string.Join(" ", Enumerable.Range(0, 16).Select(i => question.Line(i)?.RenderObject08 as EnbInterfaceTextElementRenderObj).Where(t => t is not null).Select(t => EnbInstalledInterfaceRig.TextOf(t!).Trim('\0', ' '))).Trim() : "";

        /// <summary>From the start of the client into the sector, the character of that place chosen by the player.</summary>
        public EnbGameTask Enter(int slot = 3)
        {
            Until(() => !World.Network.IsOver, "the network");
            var login = new EnbLoginTask(World, EnbLoginTask.ModeLogsIn);
            fixed (byte* name = "ann\0"u8, password = "notreal1\0"u8)
            {
                login.SetUserName(name);
                login.SetPassword(password);
            }

            Kernel.Add(login);
            Until(() => login.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
            login.Slot1080 = slot;
            login.Enter();
            return InTheSector();
        }

        public EnbGameTask InTheSector()
        {
            Until(() => Game is { Mode68: EnbGameTask.Mode.Sector }, "the sector");
            Assert.Equal(Avatar, (int)Server.Next(0x02).Id);
            // As the sector's first packets leave it.
            Game!.Client78!.IsLoading = false;
            Game.Client78.ResetLoadedMap();
            Game.Client78.SetMode(0);
            // As the client's 0x06 behind the first packets does it: else the proxy part gives the login up after a while.
            World.Network.Session!.Proxy.Control.LoginComplete = World.Network.Session.Proxy.Sector.LoginComplete = true;
            return Game;
        }

        public void Type(string line)
        {
            Game!.Client78!.OwnCommands = Reconnect;
            fixed (byte* text = Encoding.Latin1.GetBytes(line + "\0")) Assert.True(Game.Client78.RunCommand34(text));
        }

        public void Dispose()
        {
            if (Kernel.Front04 is EnbLoginTask login) login.Quit();
            Turn();
            Kernel.Shutdown();
            Kernel.Destroy();
            World.Network.Dispose();
            Server.Dispose();
        }
    }

    private void With(Action<Stage> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        using var stage = new Stage();
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameCharacterComesInAgain() => With(s =>
    {
        var game = s.Enter();
        Assert.False(s.Reconnect.Active);
        var before = s.World.Network.Session!;
        s.World.Said.Clear();
        s.Type(" /Reconnect ");
        Assert.True(s.Reconnect.Active);
        Assert.Same(game, s.Game);                   // the command is typed in the middle of a frame
        s.Until(() => s.Login is not null, "the login");
        Assert.Equal(["19 SYSTEM: Reconnecting Bbb..."], s.World.Said);
        Assert.Null(game.Client78);
        Assert.NotSame(before, s.World.Network.Session);
        // The server hears that the player has gone before his name comes again.
        Assert.Equal(Avatar, BitConverter.ToInt32(s.Server.Next(0x1008).Body));
        Assert.Equal(0, s.Server.Seen.Count(d => d.Opcode == 0x1008));
        int asked = 0;
        while (s.Server.Frames.TryTake(out var one)) if (one.Opcode == 0x2004) asked = one.Body[3];
        Assert.Equal(3, asked);
        var again = s.InTheSector();
        Assert.NotSame(game, again);
        Assert.Equal((1, false), (s.World.Logins, s.Reconnect.Active));
        s.Until(() => before.Threads == 0 && before.Proxy.IsFreed, "the old one has ended");
        while (s.Server.Frames.TryTake(out var one)) if (one.Opcode == 0x2004) asked = 10 + one.Body[3];
        Assert.Equal(13, asked);
        // And a second time, by the name it has now.
        s.Type("/reconnect");
        s.Until(() => s.World.Logins == 2, "the login");
        s.InTheSector();
        Assert.Empty(s.Told);
        Assert.DoesNotContain(s.Log, l => l.Contains("Bbb", StringComparison.Ordinal) || l.Contains("ann", StringComparison.Ordinal));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAServerThePlayerStaysAndIsTold() => With(s =>
    {
        var game = s.Enter();
        s.World.Said.Clear();
        s.Server.Answers[0x1000] = _ => (0x100B, []);
        s.Type("/reconnect");
        s.Until(() => !s.Reconnect.Active, "the answer");
        Assert.Equal(["19 SYSTEM: Reconnecting Bbb...", "19 SYSTEM: Server is still starting up - should be online within 5 minutes. Type /reconnect to try again."], s.World.Said);
        Assert.Equal((game, false, 0), (s.Game, s.Kernel.Ends0C, s.World.Logins));
        // It is there now.
        s.Server.Answers[0x1000] = _ => (0x1001, new byte[4]);
        s.Type("/reconnect");
        s.Until(() => s.World.Logins == 1, "the login");
        s.InTheSector();
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("gone", "Bbb was not found on the account; choose a character.", EnbLoginTask.ModeCharacters)]
    [InlineData("twice", "Bbb was not found on the account; choose a character.", EnbLoginTask.ModeCharacters)]
    [InlineData("no galaxy", "The galaxy this character resides on is currently unavailable. Please try again later.", EnbLoginTask.ModeCharacters)]
    [InlineData("refused", "No.", EnbLoginTask.ModeLogin)]
    [InlineData("refused without a word", "Your login name or password was not accepted", EnbLoginTask.ModeLogin)]
    public void WhatGoesWrongEndsAtTheLoginOrTheCharacters(string what, string why, int mode) => With(s =>
    {
        s.Enter();
        switch (what)
        {
            case "gone": s.People = [(0, 11, "Aaa", 0, 0, 0)]; break;
            case "twice": s.People = [(0, 11, "BBB", 0, 0, 0), (3, 12, "Bbb", 2, 1, 1)]; break;
            case "no galaxy": s.People = [(3, 13, "Bbb", 2, 1, 1)]; break;
            case "refused": s.Server.Answers[0x2000] = _ => (0x2001, "Valid=FALSE\nreasontext=No.\n"u8.ToArray()); break;
            default: s.Server.Answers[0x2000] = _ => (0x2001, "Valid=FALSE\n"u8.ToArray()); break;
        }

        s.Type("/reconnect");
        s.Until(() => s.Login is not null && !s.Reconnect.Active, "the end of it");
        s.Until(() => s.Reason != "", "the reason");
        for (int i = 0; i < 40; i++) s.Turn();
        Assert.StartsWith(why, s.Asked.Replace("  ", " ", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal((mode, false), (s.Login!.Mode24, s.Kernel.Ends0C));
        // He reads it, and the client goes on.
        s.Login.Question34!.Close();
        for (int i = 0; i < 40; i++) s.Turn();
        Assert.Equal((mode, false, 1), (s.Login.Mode24, s.Kernel.Ends0C, s.World.Logins));
    });

    /// <summary>The login ends where it began and has asked nothing itself: the player is told all the same.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALoginThatEndsWithoutAQuestionIsTold() => With(s =>
    {
        s.Enter();
        s.Server.Answers[0x2000] = _ => null;
        s.Type("/reconnect");
        s.Until(() => s.Login is { Mode24: EnbLoginTask.ModeLogsIn, Question34: not null }, "the login");
        Assert.True(s.Reconnect.Active);
        s.Login!.SetMode(EnbLoginTask.ModeLogin);
        s.Until(() => !s.Reconnect.Active, "the end of it");
        for (int i = 0; i < 40; i++) s.Turn();
        Assert.Equal((EnbLoginTask.ModeLogin, "The login was refused.", false, 1), (s.Login!.Mode24, s.Asked, s.Kernel.Ends0C, s.World.Logins));
    });

    /// <summary>What is still looked for, or was not found, is not gone over to: the one there is stays.</summary>
    [Fact]
    public void OnlyWhatWasFoundIsGoneOverTo()
    {
        using var server = new Server();
        using var network = new EnbHostNetwork(server.Options);
        void Until(Func<bool> done, string what)
        {
            for (var since = Stopwatch.StartNew(); !done(); Thread.Sleep(2)) Assert.True(since.Elapsed.TotalSeconds < 30, what);
        }

        network.Begin();
        Until(() => !network.IsOver, "the first one");
        var first = network.Session!;
        server.Answers.TryRemove(0x1000, out _);
        network.Renew();
        network.Change();
        Assert.Equal((first, EnbHostNetwork.Renewal.Looks), (network.Session, network.Renewed));
        server.Answers[0x1000] = _ => (0x100B, []);
        Until(() => network.Renewed == EnbHostNetwork.Renewal.NotFound, "it is not found");
        network.Change();
        Assert.Equal((first, EnbHostNetwork.Renewal.NotFound), (network.Session, network.Renewed));
        Assert.True(first.Threads > 0);
        network.ForgetRenewed();
        server.Answers[0x1000] = _ => (0x1001, new byte[4]);
        network.Renew();
        Until(() => network.Renewed == EnbHostNetwork.Renewal.Found, "it is found");
        network.Change();
        Assert.True(network.Session is { } now && now != first);
    }

    /// <summary>The server hears of the end of the session before the name comes again, however long that end takes.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheNewLoginWaitsForTheEndOfTheOne() => With(s =>
    {
        s.Enter();
        while (s.Server.Frames.TryTake(out _)) { }
        using var goes = new ManualResetEventSlim();
        s.World.Network.Session!.Looking = () => goes.Wait(TimeSpan.FromSeconds(60));
        try
        {
            s.Type("/reconnect");
            s.Until(() => s.Login is not null, "the login");
            for (int i = 0; i < 200; i++)
            {
                Thread.Sleep(1);
                s.Turn();
            }

            Assert.Empty(s.Server.Frames);
        }
        finally { goes.Set(); }

        s.InTheSector();
        Assert.Contains(s.Server.Frames, f => f.Opcode == 0x2000);
    });

    [Fact]
    public void ANetworkThatHasEndedAgainIsNotFound()
    {
        using var server = new Server();
        using var network = new EnbHostNetwork(server.Options);
        void Until(EnbHostNetwork.Renewal what)
        {
            for (var since = Stopwatch.StartNew(); network.Renewed != what; Thread.Sleep(2)) Assert.True(since.Elapsed.TotalSeconds < 30, what.ToString());
        }

        network.Change();                            // nothing was looked for
        Assert.True(network.IsOver);
        network.Renew();
        Until(EnbHostNetwork.Renewal.Found);
        Server.Send(server.Control, server.ControlClient!, 0, 0x100B, []);
        Until(EnbHostNetwork.Renewal.NotFound);
        network.ForgetRenewed();
        Assert.Equal(EnbHostNetwork.Renewal.None, network.Renewed);
        network.Renew();
        Until(EnbHostNetwork.Renewal.Found);
        var forgotten = network.Next!;
        network.ForgetRenewed();
        network.Renew();
        Until(EnbHostNetwork.Renewal.Found);
        var first = network.Next!;
        network.Renew();                             // it has one already
        Assert.Same(first, network.Next);
        network.Change();
        Assert.Equal((false, EnbHostNetwork.Renewal.None), (network.IsOver, network.Renewed));
        network.Renew();
        Until(EnbHostNetwork.Renewal.Found);
        // The one before the last goes on another thread, and the end waits for it.
        var goes = new ManualResetEventSlim();
        first.Looking = () => goes.Wait(TimeSpan.FromSeconds(60));
        try
        {
            network.Change();
            Assert.True(first.Threads > 0);
            new Thread(() => { Thread.Sleep(200); goes.Set(); }) { IsBackground = true }.Start();
            network.Dispose();
            Assert.True(first.Threads == 0 && first.Proxy.IsFreed);
        }
        finally { goes.Set(); }
        // One that was found and never taken goes with the end too.
        using var other = new EnbHostNetwork(server.Options);
        other.Renew();
        for (var since = Stopwatch.StartNew(); other.Renewed != EnbHostNetwork.Renewal.Found; Thread.Sleep(2)) Assert.True(since.Elapsed.TotalSeconds < 30, "the other");
        var last = other.Next!;
        other.Dispose();
        for (var since = Stopwatch.StartNew(); forgotten.Threads != 0 || last.Threads != 0; Thread.Sleep(2)) Assert.True(since.Elapsed.TotalSeconds < 30, "one of them runs on");
    }

    /// <summary>What begins a wait and what ends it.</summary>
    [Fact]
    public void WhatWaitsForTheServer()
    {
        var meter = new Net7ConnectionMeter();
        Net7AwaitedAnswer After(ushort opcode, params byte[] body)
        {
            meter.HandoffArrived();
            meter.Asked(opcode, body);
            return meter.Sample().Awaited;
        }

        Assert.Equal([Net7AwaitedAnswer.Dock, Net7AwaitedAnswer.Landing, Net7AwaitedAnswer.Gate, Net7AwaitedAnswer.None, Net7AwaitedAnswer.None],
            ((int[])[7, 8, 0x13, 0x12, 0x1C]).Select(action => After(0x2C, [.. new byte[4], .. BitConverter.GetBytes(action), .. new byte[8]])));
        Assert.Equal((Net7AwaitedAnswer.Launch, Net7AwaitedAnswer.None, Net7AwaitedAnswer.None), (After(0x4E, [.. new byte[8], 1]), After(0x4E, [.. new byte[8], 4]), After(0x4E, new byte[8])));
        Assert.Equal((Net7AwaitedAnswer.None, Net7AwaitedAnswer.None), (After(0x2C, 1, 2, 3, 4, 7), After(0x33, new byte[16])));
        Assert.Equal(Net7AwaitedAnswer.Conversation, After(0x55, 1));
        meter.Passed(0x1D, []);
        Assert.Equal(Net7AwaitedAnswer.Conversation, meter.Sample().Awaited);
        meter.Passed(0x54, []);
        Assert.Equal(Net7AwaitedAnswer.None, meter.Sample().Awaited);
        After(0x2C, [.. new byte[4], 7, 0, 0, 0]);
        meter.Passed(0x54, []);
        Assert.Equal(Net7AwaitedAnswer.Dock, meter.Sample().Awaited);
        meter.Passed(0x3A, []);
        Assert.Equal(Net7AwaitedAnswer.None, meter.Sample().Awaited);
    }

    /// <summary>Only an answer to the client's last question about the time is measured, and once.</summary>
    [Fact]
    public void WhatTheTimeIsAskedForIsMeasuredOnce()
    {
        long now = 1000;
        var meter = new Net7ConnectionMeter(() => now);
        meter.Sent(0x44, [5, 0, 0, 0], 8);
        now = 1030;
        meter.Passed(0x34, [6, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0]);
        Assert.Equal((null, 30L), (meter.Sample().LatencyMilliseconds, meter.Sample().PendingMilliseconds));
        now = 1050;
        meter.Passed(0x34, [5, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0]);
        now = 1090;
        meter.Passed(0x34, [5, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0]);
        Assert.Equal((50L, 40L, null), (meter.Sample().LatencyMilliseconds, meter.Sample().LatencyAgeMilliseconds, meter.Sample().PendingMilliseconds));
    }

    /// <summary>What comes in the stream of the sector is heard too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheStreamOfTheSectorIsHeard() => With(s =>
    {
        var client = s.Enter().Client78!;
        client.SendRequestTime();
        byte[] time = s.Server.Next(0x44).Body;
        var sector = s.World.Network.Session!.Proxy.Sector;
        if (sector.Cursor < 0) sector.Cursor = 0;
        Server.Send(s.Server.Place, s.Server.Client!, Avatar, 0x2016, [16, 0, 0x34, 0, .. time[..4], 1, 0, 0, 0, 2, 0, 0, 0], sector.Cursor);
        s.Until(() => s.World.Network.Connection!.Value.LatencyMilliseconds is not null, "the answer");
    });

    /// <summary>Without the name of the character nothing is begun.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoCameInUnseenStays() => With(s =>
    {
        var game = s.Enter();
        s.World.Said.Clear();
        var late = new EnbHostReconnect(s.World.Network);
        Assert.True(late.Run("/reconnect"u8));
        late.Turn(s.Kernel);
        Assert.Equal((false, EnbHostNetwork.Renewal.None, game), (late.Active, s.World.Network.Renewed, s.Game));
        Assert.Equal(["19 SYSTEM: Reconnect is not available for this session."], s.World.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhoLeavesWhileTheServerIsLookedForIsNotBroughtBack() => With(s =>
    {
        var game = s.Enter();
        s.Server.Answers.TryRemove(0x1000, out _);
        s.Type("/reconnect");
        s.Turn();
        Assert.Equal(EnbHostNetwork.Renewal.Looks, s.World.Network.Renewed);
        s.Type("/reconnect");                        // twice is once
        s.Turn();
        game.Client78!.LogoffKind138C = 3;
        Server.Send(s.Server.Place, s.Server.Client!, Avatar, 0x2010, [8, 0, 0xBA, 0, 1, 0, 0, 0]);
        s.Until(() => s.Login is { Mode24: EnbLoginTask.ModeCharacters }, "the characters");
        Assert.Equal((false, EnbHostNetwork.Renewal.None), (s.Reconnect.Active, s.World.Network.Renewed));
        for (int i = 0; i < 40; i++) s.Turn();
        Assert.Equal((EnbLoginTask.ModeCharacters, ""), (s.Login!.Mode24, s.Asked));
        Assert.Single(s.World.Said, l => l.Contains("Reconnecting", StringComparison.Ordinal));
    });

    // ---- the transfer that never came

    private static byte[] Little(params int[] numbers) => [.. numbers.SelectMany(BitConverter.GetBytes)];

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("dock", null, "docked you", "")]
    [InlineData("land", true, "landed you", " It still answers otherwise, so the problem is on the server's side.")]
    [InlineData("gate", false, "taken you through the gate", " It does not answer at all: your internet connection or the server may be down.")]
    [InlineData("launch", null, "launched you from the station", "")]
    public void AServerThatDoesNotComeIsToldAfterTwentySeconds(string how, bool? answers, string what, string cause) => With(s =>
    {
        var game = s.Enter();
        var client = game.Client78!;
        IEnbInterfaceClient windows = client;
        while (s.Server.Seen.TryTake(out _)) { }
        s.World.Said.Clear();
        client.LoadingView!.BeginWithoutNames();     // as 007992F0 does before it asks
        if (how == "launch") client.SendStationAction(1, 5);
        else windows.SendPlayerAction(how switch { "dock" => 7, "land" => 8, _ => 0x13 }, 5, 0);
        ushort opcode = how == "launch" ? (ushort)0x4E : (ushort)0x2C;
        s.Server.Next(opcode);
        s.Until(() => s.World.Network.Connection is { Awaited: not Net7AwaitedAnswer.None }, "the wait");

        // Five seconds: one request of the time, and no second one.
        void To(long milliseconds, long from) { Interlocked.Exchange(ref s.Clock, from + milliseconds); s.Turn(); s.Turn(); }
        long start = Interlocked.Read(ref s.Clock);
        To(4999, start);
        Assert.False(s.World.Network.Connection!.Value.PendingMilliseconds is not null);
        To(5000, start);
        byte[] time = s.Server.Next(0x44).Body;
        s.Until(() => s.World.Network.Connection!.Value.PendingMilliseconds is not null, "it is measured");
        if (answers == true)
        {
            Interlocked.Exchange(ref s.Clock, start + 5120);
            Server.Send(s.Server.Place, s.Server.Client!, Avatar, 0x2010, [16, 0, 0x34, 0, .. time[..4], .. Little(1, 2)]);
            s.Until(() => s.World.Network.Connection!.Value.LatencyMilliseconds is not null, "the answer");
            Assert.Equal(120, s.World.Network.Connection!.Value.LatencyMilliseconds);
        }

        To(answers == false ? 10000 : 9000, start);
        Assert.Empty(s.World.Said);
        Assert.True(client.LoadingView is { Byte68: true });
        if (answers is null) return;                 // the rest is the same for all
        To(19999, start);
        Assert.Empty(s.World.Said);
        To(21000, start);
        Assert.Equal([$"19 SYSTEM: The server has not {what} after 21 seconds.{cause} Type /reconnect to log in again."], s.World.Said);
        Assert.False(client.LoadingView is { Byte68: true });       // he can read it, and type
        for (int i = 22; i < 60; i++) To(i * 1000, start);
        Assert.Single(s.World.Said);
        Assert.DoesNotContain(s.Server.Seen, d => d.Opcode == 0x44);

        // The next one is a wait of its own.
        windows.SendPlayerAction(7, 6, 0);
        s.Until(() => s.World.Network.Connection is { Awaited: Net7AwaitedAnswer.Dock }, "the next wait");
        start = Interlocked.Read(ref s.Clock);
        To(20000, start);
        To(21000, start);
        Assert.Equal(2, s.World.Said.Count);
        Assert.StartsWith("19 SYSTEM: The server has not docked you", s.World.Said[1], StringComparison.Ordinal);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("dock", "docked you")]
    [InlineData("launch", "launched you from the station")]
    public void WithoutAWordOfTheServerNothingIsSaidOfIt(string how, string what) => With(s =>
    {
        var client = s.Enter().Client78!;
        s.World.Said.Clear();
        if (how == "launch") client.SendStationAction(1, 5);
        else ((IEnbInterfaceClient)client).SendPlayerAction(7, 5, 0);
        s.Until(() => s.World.Network.Connection is { Awaited: not Net7AwaitedAnswer.None }, "the wait");
        s.Clock += 20500;                            // the request of the time goes out in the same turn
        s.Turn();
        Assert.Equal([$"19 SYSTEM: The server has not {what} after 20 seconds. Type /reconnect to log in again."], s.World.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHandoffEndsTheWaitAndATalkIsNone() => With(s =>
    {
        var game = s.Enter();
        var client = game.Client78!;
        s.World.Said.Clear();
        ((IEnbInterfaceClient)client).SendTalkAction(1);
        s.Until(() => s.World.Network.Connection is { Awaited: Net7AwaitedAnswer.Conversation }, "the wait");
        s.Clock += 30000;
        s.Turn();
        Assert.Empty(s.World.Said);
        client.SendStationAction(4, 5);              // no launch
        ((IEnbInterfaceClient)client).SendPlayerAction(0x12, 5, 0);
        client.SendRequestTime();
        s.Server.Next(0x44);
        Assert.Equal(Net7AwaitedAnswer.Conversation, s.World.Network.Connection!.Value.Awaited);
        ((IEnbInterfaceClient)client).SendPlayerAction(0x13, 5, 0);
        s.Until(() => s.World.Network.Connection is { Awaited: Net7AwaitedAnswer.Gate }, "the wait");
        s.Clock += 3000;
        var body = new EnbPacketTestFrame().Net(1, 2, 3, 4, Avatar, 78, 0, 0, 0, 0, 0, 0).Int(0, 0, 0, 0, 0);
        byte* frame = body.Frame(0x3A);
        byte[] handoff = new ReadOnlySpan<byte>(frame, body.Length + 4).ToArray();
        EnbRetailHeap.FreeMemory(frame);
        Server.Send(s.Server.Place, s.Server.Client!, Avatar, 0x2010, handoff);
        s.Until(() => s.World.Network.Connection is { Awaited: Net7AwaitedAnswer.None }, "the handoff");
        s.Clock += 30000;
        s.Turn();
        Assert.Empty(s.World.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ATurnInWhichNothingIsLateMakesNothing() => With(s =>
    {
        s.Enter();
        for (int i = 0; i < 50; i++) { s.Clock += 500; s.Reconnect.Turn(s.Kernel); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++) { s.Clock += 500; s.Reconnect.Turn(s.Kernel); }
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        var sample = s.World.Network.Connection!.Value;
        Assert.True(sample.BytesReceived > 12 && sample.BytesSent > 12 && sample.LastReceivedAgeMilliseconds is not null);
    });

    [Fact]
    public void OtherLinesAreNotItsOwn()
    {
        using var network = new EnbHostNetwork(new Net7ServerOptions { Host = "127.0.0.1" });
        var reconnect = new EnbHostReconnect(network);
        foreach (string line in (string[])["/reconnec", "/reconnect now", "reconnect", "", "/reconnected"]) Assert.False(reconnect.Run(Encoding.Latin1.GetBytes(line)));
        Assert.False(reconnect.Active);
        Assert.True(reconnect.Run("\t/RECONNECT\r\n"u8));
    }

    /// <summary>On the way to another sector there is nobody to tell.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClientBetweenTwoSectorsSaysNothing() => With(s =>
    {
        var client = s.Enter().Client78!;
        while (s.Server.Seen.TryTake(out _)) { }
        var proxy = s.World.Network.Session!.Proxy;
        proxy.Control.Forwards = false;
        proxy.TellClientEnded();
        proxy.Control.Forwards = true;
        client.SendRequestTime();
        while (s.Server.Seen.TryTake(out var frame, 30000) && frame.Opcode != 0x44) Assert.NotEqual(0x1008, frame.Opcode);
    });

    /// <summary>Who ends the client in a sector tells the server, as the earlier client's does; at the login there is nothing to tell.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClientThatEndsInASectorSaysSo() => With(s =>
    {
        s.Enter();
        while (s.Server.Seen.TryTake(out _)) { }
        s.World.Network.Dispose();
        Assert.Equal(Avatar, BitConverter.ToInt32(s.Server.Next(0x1008).Body));
    });
}
