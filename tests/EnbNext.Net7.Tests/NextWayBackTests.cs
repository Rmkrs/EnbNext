using System.Net.Sockets;
using System.Reflection;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.Net7.Transport;
using EnbNext.RetailMath;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Stage = EnbNext.Net7.Tests.NextReconnectTests.Stage;

namespace EnbNext.Net7.Tests;

/// <summary>A server that goes away ends no client. The ported login, game, kernel and the network's host against a server of the test's own on this PC (127.0.0.1): it ends in space, in a station, at the characters and in the middle of a login, and each
/// time the player logs in again. Names, passwords and tickets are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe partial class NextWayBackTests : IDisposable
{
    private const int Avatar = 0x01020304;
    private const string Lost = "Lost connection to the global server.", LostInPlay = "The connection to the server was lost. Please try logging in again.";
    private readonly EnbLoginTaskTests _globals = new();

    public void Dispose()
    {
        EnbKernel.Instance?.Destroy();
        _globals.Dispose();
    }

    private void With(Action<Stage> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        using var stage = new Stage();
        body(stage);
    });

    private static byte[] Little(params int[] numbers) => [.. numbers.SelectMany(BitConverter.GetBytes)];

    /// <summary>He is at the login window, the connection is there, and he is asked nothing.</summary>
    private static void AtTheLogin(Stage s) => s.Until(() => s.Login is { Mode24: EnbLoginTask.ModeLogin, Connected30: true } && s.Asked == "", "the login window");

    /// <summary>The server stops, and its connections with it; what comes to it is not answered. Else only the proxy part hears of it, and the lines to the server stand.</summary>
    private static void Stop(Stage s, string how = "stops")
    {
        var session = s.World.Network.Session!;
        if (how == "another login") Server.Send(s.Server.Control, s.Server.ControlClient!, Avatar, 0x100A, Little(Avatar));
        else Server.Send(s.Server.Control, s.Server.ControlClient!, 0, 0x100B, []);
        for (int i = 0; i < 10000 && !session.Over; i++) Thread.Sleep(1);
        Assert.True(session.Over);
        if (how == "stops") s.Server.Drop();
    }

    private static void Give(EnbLoginTask login)
    {
        fixed (byte* name = "ann\0"u8, password = "notreal1\0"u8)
        {
            login.SetUserName(name);
            login.SetPassword(password);
        }
    }

    /// <summary>The player at the login window: the name and the password, and Enter.</summary>
    private static void LogsIn(Stage s)
    {
        Assert.Equal(EnbLoginTask.ModeLogin, s.Login!.Mode24);
        Give(s.Login);
        s.Login.SetMode(EnbLoginTask.ModeLogsIn);
    }

    private static EnbGameTask Enter(Stage s)
    {
        LogsIn(s);
        s.Until(() => s.Login is { Mode24: EnbLoginTask.ModeCharacters }, "the characters");
        s.Login!.Slot1080 = 3;
        s.Login.Enter();
        return s.InTheSector();
    }

    /// <summary>The client goes on until the server has that frame of the login.</summary>
    private static byte[] Asks(Stage s, ushort opcode)
    {
        byte[] body = [];
        s.Until(() =>
        {
            if (!s.Server.Frames.TryTake(out var one) || one.Opcode != opcode) return false;
            body = one.Body;
            return true;
        }, $"0x{opcode:X}");
        return body;
    }

    private static void Answer(Stage s)
    {
        var question = (EnbQuestionWindow)(s.Login?.Question34 ?? s.Game!.Client78!.ShownQuestion)!;
        s.Until(() => question.Open7C, "the question");
        // As a click on the answer: its gadget's number comes to the view.
        var e = new EnbInputEvent { Key = (ushort)question.AnswerGadget(0)!.Number04 };
        if (s.Game is { } game) game.Client78!.HandleEvent(ref e);
        else EnbInputHandlers.PutEvent(ref e);
        s.Turn();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhoReconnectsIsNotToldThatHeHasLeft() => With(s =>
    {
        var first = s.Enter();
        Assert.True(s.Reconnect.Run("/reconnect"u8));
        bool told = false, login = false;
        s.Until(() =>
        {
            login |= s.Login is not null;
            told |= s.Reason != "";
            return s.Game is { } game && game != first;
        }, "the second time");
        Assert.True(login && !told);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("stops")]
    [InlineData("another login")]
    [InlineData("puts him out")]
    public void InSpaceHeIsToldAndIsAtTheLogin(string how) => With(s =>
    {
        var client = s.Enter().Client78!;
        s.World.Said.Clear();
        if (how == "puts him out") Server.Send(s.Server.Place, s.Server.Client!, Avatar, 0x2010, [8, 0, 0xBA, 0, 1, 0, 0, 0]);
        else Stop(s, how);
        s.Until(() => client.IsConnectionLost, "the end");
        Assert.Equal(["19 SYSTEM: Lost connection to server."], s.World.Said);
        for (int i = 0; i < 20; i++) s.Turn();
        Assert.NotNull(s.Game);                      // until he has read it
        Answer(s);
        s.Until(() => s.Login is not null, "the login");
        for (int i = 0; i < 60; i++) s.Turn();
        AtTheLogin(s);
        Assert.Equal((EnbLoginTask.ModeLogin, "", false), (s.Login!.Mode24, s.Asked, s.Kernel.Ends0C));       // told once
        Enter(s);
        Assert.False(s.Kernel.Ends0C);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void InAStationTheSame() => With(s =>
    {
        var client = s.Enter().Client78!;
        client.OpenStation(false, 10150);
        Assert.True(client.IsInAvatarPresentation);
        Stop(s);
        s.Until(() => client.IsConnectionLost, "the end");
        Answer(s);
        s.Until(() => s.Login is not null, "the login");
        for (int i = 0; i < 20; i++) s.Turn();
        AtTheLogin(s);
        Assert.Equal((EnbLoginTask.ModeLogin, ""), (s.Login!.Mode24, s.Asked));
        Enter(s);
    });

    /// <summary>On the way from one sector into the next, or while the first one loads, retail says nothing.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("loads")]
    [InlineData("asks the master")]
    public void OnTheWayIntoASectorHeIsToldAtTheLogin(string where) => With(s =>
    {
        var game = s.Enter();
        if (where == "asks the master")
        {
            s.Server.Answers.TryRemove(0x2008, out _);
            byte* frame = new EnbPacketTestFrame().Net(1, 2, 3, 4, Avatar, 78, 0, 0, 0, 0, 0, 0).Int(0, 0, 0, 0, 0).Frame(0x3A);
            byte[] handoff = new ReadOnlySpan<byte>(frame, *(short*)frame).ToArray();
            EnbRetailHeap.FreeMemory(frame);
            Server.Send(s.Server.Place, s.Server.Client!, Avatar, 0x2010, handoff);
            s.Until(() => game.Mode68 == EnbGameTask.Mode.WaitForRedirect, "the next sector");
        }
        else game.Client78!.IsLoading = true;
        Stop(s);
        s.Until(() => s.Login is not null, "the login");
        s.Until(() => s.Reason != "", "the reason");
        for (int i = 0; i < 20; i++) s.Turn();
        Assert.Equal((EnbLoginTask.ModeLogin, LostInPlay, false), (s.Login!.Mode24, s.Asked, s.Kernel.Ends0C));
        s.Login.Question34!.Close();
        for (int i = 0; i < 20; i++) s.Turn();
        Assert.False(s.Login.Question34 is { Open7C: true }); // told once
        s.Server.Answers[0x2008] = _ => (0x2009, [.. Little(77), .. BitConverter.GetBytes((ushort)Server.PortOf(s.Server.Place))]);
        Enter(s);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("characters", Lost)]
    [InlineData("waits for the list", Lost)]
    [InlineData("enters", Lost)]
    [InlineData("waits for the ticket", "Unable to reach the server.")]
    public void InTheMiddleOfALoginHeIsToldAndCanTryAgain(string where, string why) => With(s =>
    {
        s.Until(() => !s.World.Network.IsOver, "the network");
        var login = new EnbLoginTask(s.World, EnbLoginTask.ModeLogin);
        s.Kernel.Add(login);
        for (int i = 0; i < 5; i++) s.Turn();
        ushort silent = where switch { "waits for the list" => 0x2002, "enters" => 0x2004, "waits for the ticket" => 0x2000, _ => 0 };
        s.Server.Answers.TryRemove(silent, out var answer);
        Give(login);
        login.SetMode(EnbLoginTask.ModeLogsIn);
        if (where is "characters" or "enters")
        {
            s.Until(() => login.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
            login.Slot1080 = 3;
            if (where == "enters") login.Enter();
        }

        if (silent != 0) Asks(s, silent);
        Stop(s);
        s.Until(() => s.Reason != "", "the reason");
        Assert.StartsWith(why, s.Asked, StringComparison.Ordinal);
        for (int i = 0; i < 20; i++) s.Turn();
        Answer(s);
        for (int i = 0; i < 20; i++) s.Turn();
        AtTheLogin(s);
        Assert.Equal((EnbLoginTask.ModeLogin, "", false, 1), (s.Login!.Mode24, s.Asked, s.Kernel.Ends0C, s.Kernel.Count18));
        Assert.Equal("ann", new string((sbyte*)s.Login.UserName1084));       // the name is still there, the password is typed again
        Assert.Equal(where == "waits for the ticket", ReferenceEquals(login, s.Login));
        if (answer is not null) s.Server.Answers[silent] = answer;
        Enter(s);
    });

    /// <summary>While nobody logs in he does not hear of it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AtTheLoginWindowNothingIsSaid() => With(s =>
    {
        s.Until(() => !s.World.Network.IsOver, "the network");
        var login = new EnbLoginTask(s.World, EnbLoginTask.ModeLogin);
        s.Kernel.Add(login);
        for (int i = 0; i < 5; i++) s.Turn();
        for (int round = 0; round < 2; round++)
        {
            Stop(s);
            s.Until(() => !s.World.Network.IsOver, "the next network");
            for (int i = 0; i < 20; i++) s.Turn();
            AtTheLogin(s);
            Assert.Equal((login, EnbLoginTask.ModeLogin, "", true), (s.Login, login.Mode24, s.Asked, login.Connected30));
        }

        Enter(s);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AServerThatCannotBeReachedIsToldAndTriedAgain() => With(s =>
    {
        s.Until(() => !s.World.Network.IsOver, "the network");
        s.Server.Answers[0x1000] = _ => (0x100B, []);
        Stop(s);
        s.Kernel.Add(new EnbLoginTask(s.World, EnbLoginTask.ModeLogin));
        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < 5; i++) s.Turn();
            LogsIn(s);
            s.Until(() => s.Reason != "", "the reason");
            Assert.StartsWith("Server is still starting up", s.Asked, StringComparison.Ordinal);
            Answer(s);
            for (int i = 0; i < 5; i++) s.Turn();
            Assert.Equal((EnbLoginTask.ModeLogin, "", false), (s.Login!.Mode24, s.Asked, s.Kernel.Ends0C));
        }

        s.Server.Answers[0x1000] = _ => (0x1001, new byte[4]);
        Enter(s);
    });

    /// <summary>What the launch arguments began ends the client with the answer; and who quits quits.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoWantsToEndEnds(bool byArguments) => With(s =>
    {
        s.Until(() => !s.World.Network.IsOver, "the network");
        s.ByArguments = byArguments;
        var login = new EnbLoginTask(s.World, EnbLoginTask.ModeLogsIn);
        Give(login);
        s.Kernel.Add(login);
        s.Until(() => login.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
        if (byArguments)
        {
            Stop(s);
            s.Until(() => s.Reason != "", "the reason");
            Answer(s);
        }
        else login.Quit();
        for (int i = 0; i < 3; i++) s.Turn();
        Assert.True(s.Kernel.Ends0C);
        Assert.Same(login, s.Login);
    });

    /// <summary>What the server had still to say to the one before does not come to the next one: neither over its ports nor over its link.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALateAnswerIsNobodys() => With(s =>
    {
        s.Until(() => !s.World.Network.IsOver, "the network");
        var login = new EnbLoginTask(s.World, EnbLoginTask.ModeLogin);
        s.Kernel.Add(login);
        s.Turn();
        s.Server.Answers.TryRemove(0x2000, out _);
        Give(login);
        login.SetMode(EnbLoginTask.ModeLogsIn);
        Asks(s, 0x2000);
        var (asked, control, before) = (s.Server.Asked, s.Server.ControlClient!, s.World.Network.Session!);
        Stop(s);
        s.Until(() => s.Reason != "", "the reason");
        Answer(s);
        AtTheLogin(s);
        LogsIn(s);
        Asks(s, 0x2000);
        Assert.True(before.Threads == 0 && before.Proxy.IsFreed);
        Assert.NotEqual(control, s.Server.ControlClient);
        byte[] ticket = Encoding.Latin1.GetBytes("Valid=TRUE\r\nTicket=the-one-before\r\n");
        Server.Send(s.Server.Control, control, 0, 0x2001, ticket);
        Assert.ThrowsAny<Exception>(() => Server.SendTicket(asked, ticket));         // its line has been closed
        for (int i = 0; i < 200; i++)
        {
            Thread.Sleep(1);
            s.Turn();
        }

        Assert.Equal((EnbLoginTask.ModeLogsIn, ""), (s.Login!.Mode24, s.Asked));
        Server.SendTicket(s.Server.Asked, Encoding.Latin1.GetBytes("Valid=TRUE\r\nTicket=its-own\r\n"));
        byte[] shown = Asks(s, 0x2002);
        Assert.Equal("its-own", Encoding.Latin1.GetString(shown));
        s.Until(() => s.Login!.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
    });

    /// <summary>A connection that waits for a server is over with the network; behind that there is none.</summary>
    [Fact]
    public void AConnectionThatWaitsGoesWithTheNetwork()
    {
        using var server = new Server();
        server.Answers.TryRemove(0x1000, out _);
        using var network = new EnbHostNetwork(server.Options);
        static bool Waits(EnbConnection* one) => !one->Vt->Connect(one, false);
        var first = network.ConnectToGlobal();
        var second = network.ConnectToGlobal();
        Assert.True(Waits(first) && Waits(second));
        network.Dispose();
        for (var since = System.Diagnostics.Stopwatch.StartNew(); Waits(first) || Waits(second); Thread.Sleep(2)) Assert.True(since.Elapsed.TotalSeconds < 30, "one of them waits on");
        Assert.False(first->Vt->IsConnected(first) || second->Vt->IsConnected(second));
        Assert.True(network.ConnectToGlobal() == null);
        EnbConnection.Delete(first);
        EnbConnection.Delete(second);
    }

    /// <summary>Every socket that hangs on it, whatever object has it.</summary>
    private static List<Socket> SocketsOf(EnbNetworkSession session)
    {
        List<Socket> found = [];
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance);
        void Look(object? at)
        {
            if (at is null or string or Delegate or Thread or Pointer || at.GetType().IsPrimitive || !seen.Add(at)) return;
            if (at is Socket socket)
            {
                found.Add(socket);
                return;
            }

            if (at is Array { Rank: 1 } many)
            {
                if (!many.GetType().GetElementType()!.IsPointer && !many.GetType().GetElementType()!.IsPrimitive) foreach (object? one in many) Look(one);
                return;
            }

            if (at.GetType().Namespace?.StartsWith("EnbNext.Net7", StringComparison.Ordinal) != true) return;
            for (var type = at.GetType(); type is not null && type != typeof(object); type = type.BaseType)
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!field.FieldType.IsPointer && !field.FieldType.IsFunctionPointer && !field.FieldType.IsPrimitive && !field.FieldType.IsEnum && !field.FieldType.IsByRefLike) Look(field.GetValue(at));
        }

        Look(session);
        return found;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TwentyTimesInARowLeavesNothingBehind() => With(s =>
    {
        s.Enter();
        List<EnbNetworkSession> all = [];
        List<Socket> sockets = [];
        uint held = 0;
        for (int round = 0; round < 20; round++)
        {
            all.Add(s.World.Network.Session!);
            var own = SocketsOf(s.World.Network.Session!);
            Assert.True(own.Count >= 2 && own.TrueForAll(static socket => !socket.SafeHandle.IsClosed), $"{own.Count} sockets"); // the control's and the sector's at least
            sockets.AddRange(own);
            if (round % 2 == 0)
            {
                Stop(s);
                s.Until(() => s.Game!.Client78!.IsConnectionLost, "the end");
                Answer(s);
                s.Until(() => s.Login is not null, "the login");
            }
            else
            {
                Server.Send(s.Server.Place, s.Server.Client!, Avatar, 0x2010, [8, 0, 0xBA, 0, 1, 0, 0, 0]);
                s.Until(() => s.Game!.Client78!.IsConnectionLost, "the end");
                Answer(s);
                s.Until(() => s.Login is not null, "the login");
                LogsIn(s);
                s.Until(() => s.Login is { Mode24: EnbLoginTask.ModeCharacters }, "the characters");
                Stop(s);
                s.Until(() => s.Reason != "", "the reason");
                Answer(s);
                s.Until(() => s.Login is { Mode24: EnbLoginTask.ModeLogin }, "the login");
            }

            Enter(s);
            all.RemoveAll(one => one != s.World.Network.Session && one.Threads == 0 && one.Proxy.IsFreed && one.Lines == 0);
            Assert.Empty(all);
            Assert.All(sockets, static socket => Assert.True(socket.SafeHandle.IsClosed));
            Assert.Equal((0, 1, false), (EnbTicketErrands.Live, s.Kernel.Count18, s.Kernel.Ends0C));
            s.Until(() => s.World.Network.Session!.Lines <= 2, "the login's line has gone");      // the master's and the sector's are left
            uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 5) held = blocks;
            else if (round > 5 && round % 2 == 1) Assert.InRange(blocks, 0u, held + 8);       // frames that are on their way
        }

        Assert.Empty(s.Told);
    });
}
