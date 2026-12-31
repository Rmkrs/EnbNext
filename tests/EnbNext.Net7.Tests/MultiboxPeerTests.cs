using System.IO.Pipes;
using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>The way between the player's clients on a PC that has too much to do: who hangs up, does not answer in time or cannot be asked once is heard again, and nobody is deaf or blind for the rest of the game.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed class MultiboxPeerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-peers-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_folder, true); }
        catch (IOException) { }
    }

    private static MultiboxState State(string name) => new(Guid.NewGuid(), "Sunrise", Guid.Empty, 1, name, 0, null, false, false, [], "", null, false);
    private static string Pipe(Guid id) => "EnbNext-multibox-" + id.ToString("N");
    private string FileOf(Guid id) => Path.Combine(_folder, id.ToString("N") + ".peer");

    // It goes by what happens; the time is only so that a fault ends the test.
    private static async Task Until(Func<bool> there)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        while (!there())
        {
            Assert.True(since.Elapsed < TimeSpan.FromSeconds(60), "it never came");
            await Task.Delay(5);
        }
    }

    /// <summary>One that asked, had no answer in its half second and hung up before this client came to wait for the next one: that ended the listening for good, and no other client ever saw this one again.</summary>
    [Fact]
    public async Task WhoHangsUpAtOnceMakesNobodyDeaf()
    {
        await using var ann = new MultiboxPeer(_folder, State("Ann"));
        await Until(() => File.Exists(FileOf(ann.Instance)));
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() =>
        {
            for (int i = 0; i < 500; i++)
            {
                using var pipe = new NamedPipeClientStream(".", Pipe(ann.Instance), PipeDirection.InOut, PipeOptions.CurrentUserOnly);
                try { pipe.Connect(50); }
                catch (Exception fault) when (fault is TimeoutException or IOException) { }
            }
        })));
        await using var bo = new MultiboxPeer(_folder, State("Bo"));
        await Until(() => bo.Peers.Length == 1 && ann.Peers.Length == 1);
        Assert.True(File.Exists(FileOf(ann.Instance)));
    }

    /// <summary>One round that fails as a whole is one round: who comes later is found.</summary>
    [Fact]
    public async Task ARoundThatFailsMakesNobodyBlind()
    {
        await using var ann = new MultiboxPeer(_folder, State("Ann"));
        await using (var first = new MultiboxPeer(_folder, State("Cid"))) await Until(() => ann.Peers.Length == 1);
        await Until(() => ann.Peers.Length == 0); // a round has gone by: the next one is a second away
        await Until(() =>
        {
            try { Directory.Delete(_folder, true); }
            catch (IOException) { }
            return !Directory.Exists(_folder);
        });
        await Task.Delay(1500);
        await using var bo = new MultiboxPeer(_folder, State("Bo"));
        await Until(() => ann.Peers.Length == 1);
        Assert.Equal("Bo", ann.Peers[0].Name);
    }

    // A client that answers only when the test wants it to.
    private sealed class Slow : IDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly MultiboxState _state = State("Bo");
        private readonly Task _serves;
        public volatile bool Answers = true;
        public int Asked;

        /// <param name="process">Whose client it is.</param>
        public Slow(string folder, System.Diagnostics.Process process)
        {
            File.WriteAllText(Path.Combine(folder, _state.Instance.ToString("N") + ".peer"), process.Id + ":" + process.StartTime.ToUniversalTime().Ticks);
            _serves = Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(Serve)));
        }

        private async Task Serve()
        {
            while (!_stop.IsCancellationRequested)
                try
                {
                    await using var pipe = new NamedPipeServerStream(Pipe(_state.Instance), PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await pipe.WaitForConnectionAsync(_stop.Token);
                    while (true)
                    {
                        await MultiboxPeer.ReadAsync(pipe, _stop.Token);
                        Interlocked.Increment(ref Asked);
                        if (Answers) await MultiboxPeer.WriteAsync(pipe, new(MultiboxPeer.Version, "state", _state.Instance, Guid.Empty, "", _state), _stop.Token);
                    }
                }
                catch (Exception fault) when (fault is IOException or OperationCanceledException) { }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _serves.Wait(TimeSpan.FromSeconds(30));
        }
    }

    /// <summary>One that is late with its answer is still there; one that is silent for longer is gone, and comes back with its next answer.</summary>
    [Fact]
    public async Task WhoIsLateIsNotGone()
    {
        await using var ann = new MultiboxPeer(_folder, State("Ann"));
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        using var bo = new Slow(_folder, self);
        await Until(() => ann.Peers.Length == 1);
        var known = ann.Peers[0];
        bo.Answers = false;
        int from = Volatile.Read(ref bo.Asked);
        // The kept way and a new one in the first round, then one question a round: the third is still allowed.
        await Until(() =>
        {
            int asked = Volatile.Read(ref bo.Asked) - from;
            if (asked < 2 + MultiboxPeer.Silences) Assert.Same(known, Assert.Single(ann.Peers));
            return asked >= 1 + MultiboxPeer.Silences;
        });
        bo.Answers = true;
        from = Volatile.Read(ref bo.Asked);
        await Until(() => Volatile.Read(ref bo.Asked) > from + 1);
        Assert.Single(ann.Peers);

        // It counts anew after an answer.
        bo.Answers = false;
        from = Volatile.Read(ref bo.Asked);
        await Until(() =>
        {
            int asked = Volatile.Read(ref bo.Asked) - from;
            if (asked < 2 + MultiboxPeer.Silences) Assert.Single(ann.Peers);
            return asked >= 1 + MultiboxPeer.Silences;
        });
        await Until(() => ann.Peers.Length == 0);
        bo.Answers = true;
        await Until(() => ann.Peers.Length == 1);
    }

    /// <summary>One that this client may not talk to (it was started as administrator, say) does not cost it the others.</summary>
    [Fact]
    public async Task WhoMayNotBeAskedHidesNobody()
    {
        if (!OperatingSystem.IsWindows()) return;
        Directory.CreateDirectory(_folder);
        var first = new Guid("00000000-0000-0000-0000-000000000001"); // it is asked before the others
        var nobody = new PipeSecurity();
        nobody.AddAccessRule(new(new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.WorldSid, null), PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Deny));
        await using var closed = NamedPipeServerStreamAcl.Create(Pipe(first), PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, nobody);
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        File.WriteAllText(FileOf(first), self.Id + ":" + self.StartTime.ToUniversalTime().Ticks);
        await using var ann = new MultiboxPeer(_folder, State("Ann"));
        using var bo = new Slow(_folder, self);
        await Until(() => ann.Peers.Length == 1);
        Assert.Equal("Bo", ann.Peers[0].Name);
    }

    /// <summary>One whose process is killed takes nothing away behind it: it is gone with the next round, not after the time that is given to one who is late.</summary>
    [Fact]
    public async Task WhoIsKilledIsGoneAtOnce()
    {
        await using var ann = new MultiboxPeer(_folder, State("Ann"));
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        using var stays = new Slow(_folder, self);
        using var his = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c pause") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true })!;
        try
        {
            using var killed = new Slow(_folder, his);
            await Until(() => ann.Peers.Length == 2);
            int from = Volatile.Read(ref stays.Asked);
            killed.Answers = false; // as when it hangs before
            his.Kill();
            his.WaitForExit();
            await Until(() => ann.Peers.Length == 1);
            Assert.InRange(Volatile.Read(ref stays.Asked) - from, 0, 2); // each round asks the other one once
        }
        finally
        {
            if (!his.HasExited) his.Kill();
        }
    }

    /// <summary>Six clients started at once on a PC that has no time for them, so that each answers late: in the end all see each other, and stay together.</summary>
    [Fact]
    public async Task SixAtOnceOnAFullPc()
    {
        // Much more work than threads, which never ends: whatever a client wants to do next stands in line for about a second, and nobody waits so long for an answer.
        bool full = true;
        int works = 0, inWork = 10 * Environment.ProcessorCount;
        using var over = new CountdownEvent(inWork);
        void Work(int _)
        {
            Interlocked.Increment(ref works);
            Thread.Sleep(150);
            if (Volatile.Read(ref full)) ThreadPool.UnsafeQueueUserWorkItem(Work, 0, false); // at the end of the line
            else over.Signal();
        }

        for (int i = 0; i < inWork; i++) ThreadPool.UnsafeQueueUserWorkItem(Work, 0, false);
        var six = new List<MultiboxPeer>();
        try
        {
            while (Volatile.Read(ref works) < Environment.ProcessorCount) Thread.Sleep(1); // now all threads are taken
            for (int i = 0; i < 6; i++) six.Add(new(_folder, State("Pilot " + i)));
            // Six times to the end of the line and through it.
            var waited = new List<long>();
            using var through = new ManualResetEventSlim();
            for (int i = 0; i < 6; i++)
            {
                var since = System.Diagnostics.Stopwatch.StartNew();
                through.Reset();
                ThreadPool.UnsafeQueueUserWorkItem(static its => ((ManualResetEventSlim)its!).Set(), through, false);
                through.Wait();
                waited.Add(since.ElapsedMilliseconds);
            }

            Volatile.Write(ref full, false);
            Assert.True(waited[0] > 500, "the PC was not full: " + string.Join(" ", waited));
            await Until(() => six.All(static s => s.Peers.Length == 5));
            for (int i = 0; i < 400; i++)
            {
                Assert.All(six, static s => Assert.Equal(5, s.Peers.Length));
                await Task.Delay(10);
            }
        }
        finally
        {
            Volatile.Write(ref full, false);
            foreach (var one in six) await one.DisposeAsync();
            over.Wait(TimeSpan.FromSeconds(60));
        }
    }

    /// <summary>What is said over the pipe has the form it had: an older build asks and answers the same.</summary>
    [Fact]
    public async Task ItSpeaksAsBefore()
    {
        var state = State("Ann");
        var bo = Guid.NewGuid();
        string asks = "{\"Version\":4,\"Kind\":\"state\",\"Origin\":\"" + bo + "\",\"Input\":\"00000000-0000-0000-0000-000000000000\",\"Action\":\"\",\"State\":null,\"Command\":null,\"Recipient\":null,\"CombatSince\":-9223372036854775808,\"CombatJournal\":\"00000000-0000-0000-0000-000000000000\",\"CombatCursor\":0,\"CombatTarget\":0,\"CombatSector\":0,\"CombatTargetLife\":{\"Epoch\":0,\"Life\":0},\"Combat\":null}";
        await using var ann = new MultiboxPeer(_folder, state);
        await Until(() => File.Exists(FileOf(ann.Instance)));
        using var enough = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        async Task Say(Stream pipe, string text)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
            await pipe.WriteAsync((byte[])[.. BitConverter.GetBytes(bytes.Length), .. bytes], enough.Token);
        }
        async Task<string> Hear(Stream pipe)
        {
            byte[] length = new byte[4];
            await pipe.ReadExactlyAsync(length, enough.Token);
            byte[] bytes = new byte[BitConverter.ToInt32(length)];
            await pipe.ReadExactlyAsync(bytes, enough.Token);
            return System.Text.Encoding.UTF8.GetString(bytes);
        }

        // It is asked, and asks.
        string his = asks.Replace(bo.ToString(), ann.Instance.ToString());
        await using (var pipe = new NamedPipeClientStream(".", Pipe(ann.Instance), PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
        {
            await pipe.ConnectAsync(enough.Token);
            await Say(pipe, asks);
            Assert.Equal(his.Replace("\"State\":null", "\"State\":" + System.Text.Json.JsonSerializer.Serialize(state)), await Hear(pipe));
        }

        await using var server = new NamedPipeServerStream(Pipe(bo), PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using (var self = System.Diagnostics.Process.GetCurrentProcess()) File.WriteAllText(FileOf(bo), self.Id + ":" + self.StartTime.ToUniversalTime().Ticks);
        await server.WaitForConnectionAsync(enough.Token);
        Assert.Equal(his, await Hear(server));
    }
}
