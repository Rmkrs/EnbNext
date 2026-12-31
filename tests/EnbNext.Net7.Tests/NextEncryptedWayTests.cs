using System.Diagnostics;
using EnbNext.Net7.Retail;
using Stage = EnbNext.Net7.Tests.NextReconnectTests.Stage;

namespace EnbNext.Net7.Tests;

/// <summary>The two encrypted lines of the login (443 and 3805) that do not come, go or answer slowly. The server is the test's own on this PC, with a certificate of its own; names, passwords and tickets are made up.</summary>
public sealed unsafe partial class NextWayBackTests
{
    private static EnbLoginTask AtTheWindow(Stage s)
    {
        var login = new EnbLoginTask(s.World, EnbLoginTask.ModeLogin);
        s.Kernel.Add(login);
        return login;
    }

    /// <summary>The player is told within the time limit, his password goes nowhere, and he can try again.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("nobody gives tickets", "Unable to reach the server. Please check your connection and try again shortly. (INV-300)")]
    [InlineData("tickets silent", "Unable to reach the server. Please check your connection and try again shortly. (INV-300)")]
    [InlineData("another certificate", "The login server could not prove that it is the right one")]
    [InlineData("no global server", "Unable to reach the server. Please check your connection and try again shortly.")]
    [InlineData("global server silent", "Unable to reach the server. Please check your connection and try again shortly.")]
    public void WhatDoesNotAnswerIsToldAndHeCanTryAgain(string what, string why) => With(s =>
    {
        var network = s.World.Network;
        bool tickets = what is not ("no global server" or "global server silent");
        s.Until(() => !network.IsOver, "the network");
        if (tickets) network.SecureTickets!.Time = 1500;
        else network.GlobalTime = 1500;
        Put(false);
        var login = AtTheWindow(s);
        for (int round = 0; round < 2; round++)
        {
            var since = Stopwatch.StartNew();
            // While he only looks at the window nothing is said, and he can do there what he likes.
            if (tickets) AtTheLogin(s);
            else
                for (int i = 0; i < 300; i++)
                {
                    Thread.Sleep(1);
                    s.Turn();
                    Assert.Equal((login, EnbLoginTask.ModeLogin, "", false), (s.Login, login.Mode24, s.Asked, login.Connected30));
                }

            LogsIn(s);
            s.Until(() => s.Reason != "", "the reason");
            Assert.StartsWith(why, s.Asked, StringComparison.Ordinal);
            Assert.InRange(since.Elapsed.TotalSeconds, 0, 12);
            Assert.DoesNotContain(s.Server.Frames, f => f.Opcode == 0x2000);
            if (round == 1) Put(true);
            Answer(s);
            for (int i = 0; i < 5; i++) s.Turn();
            Assert.Equal((login, EnbLoginTask.ModeLogin, "", false), (s.Login, login.Mode24, s.Asked, s.Kernel.Ends0C));
        }

        AtTheLogin(s);
        Enter(s);
        Assert.DoesNotContain(s.Told, t => t.Message.Contains("notreal1", StringComparison.Ordinal) || t.Message.Contains("ann", StringComparison.Ordinal));

        void Put(bool right)
        {
            if (right) network.GlobalTime = network.SecureTickets!.Time = 20000;
            switch (what)
            {
                case "nobody gives tickets" when right: s.Server.OpenTickets(); break;
                case "nobody gives tickets": s.Server.ShutTickets(); break;
                case "tickets silent": s.Server.SilentTickets = !right; break;
                case "another certificate": s.Trusts(right); break;
                case "no global server" when right: s.Server.OpenGlobal(); break;
                case "no global server": s.Server.ShutGlobal(); break;
                default: s.Server.SilentGlobal = !right; break;
            }
        }
    });

    /// <summary>First the server says why, then there is another reason: that one is told.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheServerSaidIsToldOnce() => With(s =>
    {
        s.Until(() => !s.World.Network.IsOver, "the network");
        s.Server.Answers[0x1000] = _ => (0x100B, []);
        Stop(s);
        AtTheWindow(s);
        LogsIn(s);
        s.Until(() => s.Reason != "", "the reason");
        Assert.StartsWith("Server is still starting up", s.Asked, StringComparison.Ordinal);
        s.Server.ShutGlobal();
        s.Server.Answers[0x1000] = _ => (0x1001, new byte[4]);
        Answer(s);
        s.Until(() => !s.World.Network.IsOver, "the network");
        LogsIn(s);
        s.Until(() => s.Reason != "", "the reason");
        Assert.StartsWith("Unable to reach the server. Please check your connection and try again shortly.", s.Asked, StringComparison.Ordinal);
    });

    /// <summary>He only looks at the login window, and the server comes: the line is there by itself.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AServerThatComesLaterIsFound() => With(s =>
    {
        s.World.Network.GlobalTime = 500;
        s.Server.SilentGlobal = true;
        AtTheWindow(s);
        s.Until(() => s.Server.Globals >= 3, "the third line");
        Assert.Equal("", s.Asked);
        s.World.Network.GlobalTime = 20000;
        s.Server.SilentGlobal = false;
        AtTheLogin(s);
        Enter(s);
    });

    /// <summary>A server that is far away or says all in single bytes: into the game, and with "/reconnect" once more.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(300, false)]
    [InlineData(1500, false)]
    [InlineData(0, true)]
    [InlineData(300, true)]
    public void HoweverItAnswers(int delay, bool single) => With(s =>
    {
        (s.Server.Delay, s.Server.Single) = (delay, single);
        s.Enter();
        s.Server.OverGlobal.Clear();
        Assert.True(s.Reconnect.Run("/reconnect"u8));
        s.Until(() => s.Login is not null, "the login");
        s.InTheSector();
        Assert.Equal<ushort>([0x00, 0x6D, 0x6E], s.Server.OverGlobal);
        Assert.Empty(s.Told);
    });

    /// <summary>The server closes the line once, at each step of a login: the player is told or it goes on by itself; within five logins he is in the game, and the client never ends.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)] // before it says anything
    [InlineData(1)] // in the middle of its numbers
    [InlineData(2)] // behind the key
    [InlineData(3)] // behind the version
    [InlineData(4)] // the ticket has come
    [InlineData(5)] // half the list
    [InlineData(6)] // behind the list
    [InlineData(7)] // a character is chosen
    [InlineData(8)] // half the answer to that
    public void ItClosesOnceAtAStep(int step) => With(s =>
    {
        s.Until(() => !s.World.Network.IsOver, "the network");
        s.Server.ClosesAt = step;
        AtTheWindow(s);
        int logins = 0;
        s.Until(() =>
        {
            Assert.False(s.Kernel.Ends0C);
            if (s.Game is not null) return true;
            if (s.Reason != "") Answer(s);
            else if (s.Asked == "" && s.Login is { Mode24: EnbLoginTask.ModeLogin })
            {
                Assert.True(logins++ < 5);
                LogsIn(s);
            }
            else if (s.Login is { Mode24: EnbLoginTask.ModeCharacters } login)
            {
                login.Slot1080 = 3;
                login.Enter();
            }

            return false;
        }, "the game");
        s.InTheSector();
        Assert.Equal(-1, s.Server.ClosesAt);
        Assert.InRange(logins, 1, 3);
    });

    /// <summary>As the button of the login window does it: it asks the task once a frame, which stays in its mode. The password goes nowhere before the line to the global server stands.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowLogsInTheSameWay() => With(s =>
    {
        s.World.Network.GlobalTime = 1500;
        s.Server.SilentGlobal = true;
        var login = AtTheWindow(s);
        for (int i = 0; i < 5; i++) s.Turn();
        bool? answer = null;
        void LogIn() => s.Until(() => (answer = login.LogIn()) is not null, "the answer");
        Give(login);
        Assert.Null(login.LogIn());
        Assert.Equal("Connecting to server...", s.Asked);
        LogIn();
        Assert.True(answer);
        Assert.Equal((EnbLoginTask.ModeLogin, "Unable to reach the server. Please check your connection and try again shortly."), (login.Mode24, s.Asked));
        Answer(s);

        // He does not wait: the window is there again, and the client goes on.
        Assert.Null(login.LogIn());
        Answer(s);
        for (int i = 0; i < 20; i++) s.Turn();
        // Longer than the limit: that this line fails, too, is not told to who waits no more.
        for (var since = Stopwatch.StartNew(); since.ElapsedMilliseconds < 2500; Thread.Sleep(2))
        {
            s.Turn();
            Assert.Equal((login, EnbLoginTask.ModeLogin, "", false), (s.Login, login.Mode24, s.Asked, s.Kernel.Ends0C));
        }

        Assert.DoesNotContain(s.Server.Frames, f => f.Opcode == 0x2000);

        s.World.Network.GlobalTime = 20000;
        s.Server.SilentGlobal = false;
        Give(login);
        answer = null;
        for (int i = 0; i < 3 && answer is not false; i++) // the line that was silent may still be there the first time
        {
            LogIn();
            if (answer is true) Answer(s);
        }

        Assert.False(answer);
        Asks(s, 0x2002);
        Assert.Equal("", s.Asked);
    });

    /// <summary>The version goes first, always, as in retail, also when the line stands before the client has looked at it once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheVersionGoesFirst() => With(s =>
    {
        s.Enter();
        Assert.Equal<ushort>([0x00, 0x6D, 0x6E], s.Server.OverGlobal);
        for (int round = 0; round < 3; round++)
        {
            s.Server.OverGlobal.Clear();
            Assert.True(s.Reconnect.Run("/reconnect"u8));
            s.Until(() => s.Login is not null, "the login");
            s.InTheSector();
            Assert.Equal<ushort>([0x00, 0x6D, 0x6E], s.Server.OverGlobal);
        }
    });

    /// <summary>The same by the connection alone: it stands already, and is not there before Connect has said so.</summary>
    [Fact]
    public void AConnectionIsThereWhenConnectHasSaidSo()
    {
        var line = EnbClientLine.Create(1, connects: true);
        var c = EnbTcpConnection.Create(line);
        Assert.False(c->Vt->Connect(c, false) || c->Vt->IsConnected(c));
        line->Connected();
        Assert.False(c->Vt->IsConnected(c));
        Assert.True(c->Vt->Connect(c, false) && c->Vt->IsConnected(c));
        EnbConnection.Delete(c);
        EnbClientLine.Release(line);
        // It has failed between two looks, and the packets were asked for first: that lets go of the line, and it is known all the same.
        line = EnbClientLine.Create(1, connects: true);
        c = EnbTcpConnection.Create(line);
        line->Close();
        line->Connected();
        Assert.True(c->Vt->Receive(c) == null);
        Assert.True(((EnbTcpConnection*)c)->Line == null);
        Assert.Equal((true, false), (c->Vt->Connect(c, false), c->Vt->IsConnected(c)));
        EnbConnection.Delete(c);
        EnbClientLine.Release(line);
        line = EnbClientLine.Create(1);
        c = EnbTcpConnection.Create(line);
        Assert.True(c->Vt->IsConnected(c)); // a line to the proxy part is there from the start
        EnbConnection.Delete(c);
        EnbClientLine.Release(line);
    }

    /// <summary>The limits of the client as it is.</summary>
    [Fact]
    public void TheLimitsAreTwentySeconds()
    {
        using var network = new EnbHostNetwork(new Net7ServerOptions { Host = "localhost" });
        Assert.Equal((20000, 20000, 3000), (network.SecureTickets!.Time, network.GlobalTime, network.GlobalRest));
        Assert.Null(network.SecureTickets.TrustForTests);
    }

    /// <summary>The proxy part has ended and the line to the global server still stands: it goes too, for the way into the game leads over both.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLineGoesWithTheProxyPart(bool atTheCharacters) => With(s =>
    {
        var network = s.World.Network;
        s.Until(() => !network.IsOver, "the network");
        var login = AtTheWindow(s);
        AtTheLogin(s);
        if (atTheCharacters)
        {
            LogsIn(s);
            s.Until(() => login.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
        }

        var before = network.Session;
        Stop(s, "only the proxy part");
        if (atTheCharacters)
        {
            s.Until(() => s.Reason != "", "the reason");
            Assert.StartsWith("Lost connection to the global server.", s.Asked, StringComparison.Ordinal);
            Answer(s);
        }

        s.Until(() => network.Session is { } now && now != before && s.Login!.Connected30, "the next one");
        AtTheLogin(s);
        Assert.Equal(!atTheCharacters, ReferenceEquals(login, s.Login));
        Enter(s);
        Assert.Empty(s.Told);
    });

    /// <summary>Only the line to the global server goes, at the characters: he is told, and the proxy part that is there serves the next login.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyTheLineGoes() => With(s =>
    {
        AtTheWindow(s);
        AtTheLogin(s);
        LogsIn(s);
        s.Until(() => s.Login!.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
        var before = s.World.Network.Session!;
        s.Server.Drop();
        s.Until(() => s.Reason != "", "the reason");
        Answer(s);
        AtTheLogin(s);
        Assert.Same(before, s.World.Network.Session);
        Enter(s);
    });

    /// <summary>The line can go at any moment of a turn. Here it goes behind the look of the host and before that of the task: at the login window he hears nothing, and who logs in waits for the next one and is logged in by it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLineGoesWithinATurn(bool logsIn) => With(s =>
    {
        AtTheWindow(s);
        AtTheLogin(s);
        if (logsIn)
        {
            s.Server.SilentTickets = true;
            LogsIn(s);
            for (int i = 0; i < 5; i++) s.Turn();
        }

        var login = s.Login!;
        Assert.Equal((true, logsIn ? EnbLoginTask.ModeLogsIn : EnbLoginTask.ModeLogin), (login.Connected30, login.Mode24));
        int went = 0;
        s.Between = () =>
        {
            s.Between = null;
            s.Server.Drop();
            for (var since = Stopwatch.StartNew(); login.Connection2C->Vt->IsConnected(login.Connection2C); Thread.Sleep(1)) Assert.True(since.Elapsed.TotalSeconds < 30, "it does not go");
            went++;
        };
        s.Turn();
        Assert.Equal((1, "", false), (went, s.Reason, login.Connected30));
        s.Server.SilentTickets = false;
        s.Until(() => login.Connected30, "the next one");
        Assert.Same(login, s.Login);
        Assert.DoesNotContain("Lost", s.Reason, StringComparison.Ordinal);      // his ticket was asked for over a line that this server has closed as well
        if (!logsIn) Enter(s);
    });

    /// <summary>A server that takes the line and closes it soon is not asked again and again while the login window stands there.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void AServerThatClosesAtOnceIsLeftAlone(bool rests) => With(s =>
    {
        // A rest that is over soon, or one that no test waits for: how long anything takes is the business of the machine.
        s.World.Network.GlobalRest = rests ? 3_600_000 : 1;
        s.Server.ShortGlobal = true;
        AtTheWindow(s);
        int told = rests ? 1 : 3;
        s.Until(() => { Assert.Equal("", s.Reason); return s.Server.Globals >= told; }, "the line");
        if (rests)
        {
            for (int i = 0; i < 300; i++)
            {
                s.Turn();
                Thread.Sleep(1);
                Assert.Equal("", s.Reason);
            }

            Assert.InRange(s.Server.Globals, 1, 2); // the one that stood before the rest was set, and one more
            return;
        }

        s.Server.ShortGlobal = false;
        Enter(s);
    });

    /// <summary>After which line the next one waits: one that did not come, or that the server let go of soon; not one that the client has let go of, or that stood long enough.</summary>
    [Fact]
    public void ALineThatStoodIsNoReasonToWait()
    {
        using var server = new EnbHostNetworkTests.Server();
        var options = server.Options;
        void Until(Func<bool> done, string what)
        {
            for (var since = Stopwatch.StartNew(); !done(); Thread.Sleep(1)) Assert.True(since.Elapsed.TotalSeconds < 30, what);
        }

        bool Rests(string what)
        {
            using var link = new EnbGlobalServerLink("127.0.0.1", options.GlobalTcpPort, null, static _ => { }) { Rest = what == "long" ? 1 : 60000 };
            var line = link.Begin();
            if (what != "nobody")
            {
                Until(() => !line->Connects, "it stands");
                Assert.True(line->IsOpen);
            }

            Thread.Sleep(20);
            if (what == "the client") line->Close();
            else if (what == "ended") link.Dispose();
            else if (what != "nobody") server.Drop();
            Until(() => link.Over, "it is over");
            EnbClientLine.Release(line);
            return link.RestsUntil != 0;
        }

        Assert.Equal((true, false, false, false), (Rests("the server"), Rests("the client"), Rests("ended"), Rests("long")));
        server.ShutGlobal();
        Assert.True(Rests("nobody"));
    }

    /// <summary>The end of the network does not wait for a line that rests.</summary>
    [Fact]
    public void ALineThatRestsEndsAtOnce()
    {
        bool asks = false;
        using var link = new EnbGlobalServerLink("localhost", 9, () => asks = true, static _ => { }) { Rests = 60000 };
        var line = link.Begin();
        var since = Stopwatch.StartNew();
        link.Dispose();
        Assert.True(link.Over && !line->IsOpen && !asks);
        Assert.InRange(since.Elapsed.TotalSeconds, 0, 20);
        EnbClientLine.Release(line);
    }
}
