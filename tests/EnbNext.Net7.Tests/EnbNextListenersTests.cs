using System.Text;

namespace EnbNext.Net7.Tests;

/// <summary>What Next's own things hear of the ported client: hits, the server's questions, and what it is doing now.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbNextListenersTests : IDisposable
{
    private readonly EnbSClientChatLineTests _client = new();
    public void Dispose() => _client.Dispose();

    private sealed class Hits : IEnbHitListener
    {
        public readonly List<string> All = [];
        public int Count;
        public void Hit(uint source, uint victim, float damage, float modifier, int type, int inflicted, uint time)
        {
            Count++;
            All.Add(FormattableString.Invariant($"{source} {victim} {damage} {modifier} {type} {inflicted} {time}"));
        }
    }

    private sealed class Questions(Func<uint, bool?> answer) : IEnbQuestionListener
    {
        public readonly List<string> All = [];
        public bool? Answer(uint id, int type, ReadOnlySpan<byte> text)
        {
            All.Add($"{id} {type} {Encoding.Latin1.GetString(text)}");
            return answer(id);
        }
        public void Over(uint id, int type) => All.Add($"over {id} {type}");
    }

    private static void Hit(EnbSClient client, float damage, int source, int victim) => EnbSClientChatLineTests.Packet(client, 0x64, new EnbPacketTestFrame().Float(damage, -2f).Int(4, 3, source, victim));

    [InstalledRetailFact(windowsOnly: true)]
    public void EveryHitIsHeardWhoeverHitsWhom() => _client.With(client =>
    {
        var hits = new Hits();
        Hit(client, 1f, 9, 10);
        client.HitListener = hits;
        Hit(client, 12.5f, 9, 10);
        Hit(client, 3f, 10, 9);
        Hit(client, 4f, 77, 78);        // others: retail makes nothing of it
        Assert.Equal([$"9 10 12.5 -2 4 3 {client.FrameTime}", $"10 9 3 -2 4 3 {client.FrameTime}", $"77 78 4 -2 4 3 {client.FrameTime}"], hits.All);
        client.HitListener = null;
        Hit(client, 1f, 9, 10);
        Assert.Equal(3, hits.Count);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuestionCanBeAnsweredBeforeThePlayerSeesIt() => _client.With(client =>
    {
        var questions = new Questions(id => id switch { 5 => true, 6 => false, _ => null });
        client.QuestionListener = questions;
        EnbSClientChatLineTests.Offer(client, 0, 5, "Join?");
        EnbSClientChatLineTests.Offer(client, 1, 6, "And this?");
        EnbSClientChatLineTests.Frame(client);
        Assert.Equal(["action 5 True", "action 6 False"], client.Sent);
        Assert.Equal("", EnbSClientChatLineTests.Says(client));
        Assert.False(((EnbChatPanel)client.ChatPanel!).IsAsking264);
        EnbSClientChatLineTests.Offer(client, 0, 7, "Me?");
        Assert.Equal("CONFIRMED_ACTION_DIALOG open", EnbSClientChatLineTests.Says(client));
        EnbSClientChatLineTests.End(client, 0, 7);
        Assert.Equal("", EnbSClientChatLineTests.Says(client));
        Assert.Equal(["5 0 Join?", "6 1 And this?", "7 0 Me?", "over 7 0"], questions.All);
        Assert.Equal(2, client.Sent.Count);
        client.QuestionListener = null;
        EnbSClientChatLineTests.Offer(client, 0, 5, "Join?");
        Assert.Equal("CONFIRMED_ACTION_DIALOG open", EnbSClientChatLineTests.Says(client));
        EnbSClientChatLineTests.End(client, 0, 5);
    });

    private sealed class Faulty : IEnbHitListener, IEnbQuestionListener
    {
        public int Asked;
        public bool Throws = true;
        private void Ask() { Asked++; if (Throws) throw new InvalidOperationException("own"); }
        public void Hit(uint source, uint victim, float damage, float modifier, int type, int inflicted, uint time) => Ask();
        public bool? Answer(uint id, int type, ReadOnlySpan<byte> text) { Ask(); return true; }
        public void Over(uint id, int type) => Ask();
    }

    /// <summary>The packet goes on, the fault is told once, and after three in a row the listener is off until the next sector.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AListenerThatThrowsCostsNoPacketAndIsOffAfterThree() => _client.With(client =>
    {
        var (hits, questions) = (new Faulty(), new Faulty());
        var told = new List<(object, string)>();
        client.HitListener = hits;
        client.QuestionListener = questions;
        client.ListenerFailed = (listener, fault) => { told.Add((listener, fault.Message)); throw new InvalidOperationException("the log is full"); };
        // Two, then one that goes well: they are not in a row.
        Hit(client, 1f, 9, 10);
        Hit(client, 1f, 9, 10);
        hits.Throws = false;
        Hit(client, 1f, 9, 10);
        hits.Throws = true;
        for (int i = 0; i < 5; i++) Hit(client, 1f, 9, 10);
        Assert.Equal((6, 0), (hits.Asked, questions.Asked)); // each has its own count
        Assert.Equal([(hits, "own")], told);
        // The player is asked, and the question ends, as without it.
        EnbSClientChatLineTests.Offer(client, 0, 7, "Me?");
        Assert.Equal("CONFIRMED_ACTION_DIALOG open", EnbSClientChatLineTests.Says(client));
        EnbSClientChatLineTests.End(client, 0, 7);
        Assert.Equal("", EnbSClientChatLineTests.Says(client));
        questions.Throws = false;
        EnbSClientChatLineTests.End(client, 0, 7);
        questions.Throws = true;
        for (int i = 0; i < 5; i++) EnbSClientChatLineTests.End(client, 0, 7);
        Assert.Equal(6, questions.Asked);
        questions.Throws = false;
        EnbSClientChatLineTests.Offer(client, 0, 8, "Me?");
        Assert.Equal("CONFIRMED_ACTION_DIALOG open", EnbSClientChatLineTests.Says(client)); // it is off
        EnbSClientChatLineTests.End(client, 0, 8);
        Assert.Equal((6, 2), (questions.Asked, told.Count));
        Assert.Empty(client.Sent);
        var window = new EnbNextHooksTests.Own { Throws = new InvalidOperationException() };
        for (int i = 0; i < EnbOwnInterface.Openings; i++)
        {
            Assert.True(EnbOwnInterface.Open(window));
            Assert.False(EnbOwnInterface.HasMouse);
        }
        Assert.False(EnbOwnInterface.Open(window));
        client.PrepareMainViewForStart();
        Assert.True(EnbOwnInterface.Open(window));      // the windows too
        EnbOwnInterface.CloseAll();
        Hit(client, 1f, 9, 10);
        EnbSClientChatLineTests.Offer(client, 0, 9, "Me?");
        Assert.Equal((7, 7, 3), (hits.Asked, questions.Asked, told.Count));
        Assert.Equal(["action 9 True"], client.Sent);
        // An answer that goes well breaks the row too.
        foreach (int id in (int[])[10, 12])
        {
            questions.Throws = true;
            EnbSClientChatLineTests.Offer(client, 0, id, "Me?");
            EnbSClientChatLineTests.End(client, 0, id);
            questions.Throws = false;
            EnbSClientChatLineTests.Offer(client, 0, id + 1, "Me?");
        }
        Assert.Equal(["action 9 True", "action 11 True", "action 13 True"], client.Sent);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheClientIsDoingStandsOnTheBoardAfterEachFrame() => _client.With(client =>
    {
        var board = new EnbClientNowBoard();
        client.AvatarId = 0x1_0000_0007;
        client.StartId1138 = 1011;
        EnbSClientChatLineTests.Frame(client);
        Assert.Equal((0, default), (board.Frames, board.Read()));
        client.NowBoard = board;
        EnbSClientChatLineTests.Frame(client);
        Assert.Equal((1, new EnbClientNow(0x1_0000_0007, 9, 1011, client.GetMainViewTarget()?.ObjectId ?? 0, client.FrameTime, false, client.IsInAvatarPresentation, false)), (board.Frames, board.Read()));
        client.IsLoading = true;
        EnbSClientChatLineTests.Frame(client);
        Assert.Equal((2, true, 0u), (board.Frames, board.Read().Loading, board.Read().Target));
        client.IsLoading = false;
        client.Lose();
        EnbSClientChatLineTests.Frame(client);
        Assert.True(board.Read().ConnectionLost);
        client.NowBoard = null;
    });

    [Fact]
    public void AnotherThreadNeverReadsHalfOfIt()
    {
        var board = new EnbClientNowBoard();
        bool ends = false;
        int wrong = 0, reads = 0;
        var readers = Enumerable.Range(0, 3).Select(_ => new Thread(() =>
        {
            while (!Volatile.Read(ref ends))
            {
                var now = board.Read();
                Interlocked.Increment(ref reads);
                uint t = now.Time;
                if (now != new EnbClientNow(t, t, (int)t, t, t, (t & 1) != 0, (t & 1) != 0, (t & 1) != 0)) Interlocked.Increment(ref wrong);
            }
        })).ToArray();
        foreach (var reader in readers) reader.Start();
        for (uint t = 1; t <= 3_000_000; t++) board.Write(new(t, t, (int)t, t, t, (t & 1) != 0, (t & 1) != 0, (t & 1) != 0));
        Volatile.Write(ref ends, true);
        foreach (var reader in readers) reader.Join();
        Assert.Equal((0, 3_000_000), (wrong, board.Frames));
        Assert.True(reads > 0);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheBoardAndTheListenersMakeNothing() => _client.With(client =>
    {
        var board = new EnbClientNowBoard();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) board.Write(new(1, 2, 3, 4, (uint)i, false, false, false));
        for (int i = 0; i < 1000; i++) board.Read();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        for (int i = 0; i < 40; i++) EnbSClientChatLineTests.Frame(client);
        long without = Frames(client);
        client.NowBoard = board;
        EnbSClientChatLineTests.Frame(client);
        Assert.Equal(without, Frames(client));
        client.NowBoard = null;
    });

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static long Frames(EnbSClient client)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++) EnbSClientChatLineTests.Frame(client);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
