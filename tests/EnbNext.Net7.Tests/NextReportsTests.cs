using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The reports about lag on the turns of the kernel. Nothing is sent: the way out is a handler of the test's own.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed class NextReportsTests : IDisposable
{
    // A Forge of the test's own.
    private sealed class Forge : HttpMessageHandler
    {
        public readonly List<(string Address, string? Kind, byte[] Package)> Came = [];
        public readonly List<(string Address, string Proof, byte[] File)> Recordings = [];
        public bool TakesRecordings = true;
        public Func<int, (HttpStatusCode Code, string Text)?> Answer = i => (HttpStatusCode.OK, "{\"report\":" + (100 + i) + "}");
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            byte[] package = await request.Content!.ReadAsByteArrayAsync(stop);
            if (request.RequestUri!.ToString().EndsWith("/recording", StringComparison.Ordinal))
            {
                lock (Recordings) Recordings.Add((request.RequestUri.ToString(), request.Headers.GetValues("X-EnbNext-Report-Sha256").Single(), package));
                if (!TakesRecordings) throw new HttpRequestException("nobody there");
                return new(HttpStatusCode.OK) { Content = new StringContent("{\"sha256\":\"" + NextRecordingUpload.HashOf(package) + "\"}") };
            }

            int i;
            lock (Came) { i = Came.Count; Came.Add((request.RequestUri!.ToString(), request.Content.Headers.ContentType?.ToString(), package)); }
            return Answer(i) is { } answer ? new(answer.Code) { Content = new StringContent(answer.Text) } : throw new HttpRequestException("nobody there");
        }
    }

    private sealed class Client : IEnbReportedClient
    {
        public bool IsPlaying { get; set; } = true;
        public bool IsInFront { get; set; } = true;
        public int Station { get; set; }
        public int FrameRateCap { get; set; } = 144;
        public bool WantsReports { get; set; } = true;
        public bool SendsUnasked { get; set; }
        public bool KeepsLast { get; set; } = true;
        public bool SendsLastUnasked { get; set; }
        public bool HasLinks { get; set; }
        public bool CanSay { get; set; } = true;
        public readonly List<string> Said = [], Logged = [];
        public Action? Clicked;
        public bool Breaks;
        public EnbLagDetection? Asked;
        public bool AskedUnasked;
        public void Say(string text) { Assert.True(CanSay); Said.Add(text); }
        public void SayWithLink(string text, Action clicked) { Say(text); Clicked = clicked; }
        public void Log(string text) { lock (Logged) Logged.Add(text); }
        public (JsonObject, List<(string, string)>, List<string?>) Gather(EnbLagMonitor monitor, EnbLagDetection found, bool unasked)
        {
            if (Breaks) throw new InvalidOperationException("no report");
            (Asked, AskedUnasked) = (found, unasked);
            return (new JsonObject { ["who"] = "Somebody Invented" }, [("session.log", "SOMEBODY did this on HOMEBOX\n")], ["Somebody", "Homebox", null, "x"]);
        }
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-tests", "reports-" + Guid.NewGuid().ToString("N"));
    private readonly Client _client = new();
    private readonly Forge _forge = new();
    private readonly EnbTurnMarks _marks;
    private EnbHostReports _reports;
    private NextBlackBox? _box;
    // An hour ahead: the monitor's holds count from now.
    private long _ticks = Stopwatch.GetTimestamp() + 3600 * Stopwatch.Frequency;
    private long _milliseconds = 5;
    private DateTime _utc = new(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);
    private const string Address = "http://forge.invalid/reports";

    public NextReportsTests()
    {
        _marks = new EnbTurnMarks(() => _ticks);
        _reports = New();
    }
    private EnbHostReports New() => new(_client, new HttpClient(_forge), Address, _folder, () => _milliseconds, () => _utc, _box, new(new HttpClient(_forge), Address, _folder, () => _utc, _client.Log) { Speed = 1 << 30 });

    public void Dispose() { _box?.Dispose(); if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    private void Pass(double milliseconds) => _ticks += (long)(milliseconds * Stopwatch.Frequency / 1000);

    private void Turn(double length = 10)
    {
        _marks.Begin();
        _marks.Messages();
        _marks.Host();
        _marks.Slept();
        _marks.Ran();
        Pass(length);
        _marks.Drawn();
        _reports.Turn(_marks);
    }

    private void Freeze() { Turn(); Turn(1500); Turn(); }

    // Turns until what the threads do has come back.
    private void Until(Func<bool> what)
    {
        var patience = Stopwatch.StartNew();
        while (!what())
        {
            Assert.True(patience.Elapsed < TimeSpan.FromSeconds(60), string.Join(" | ", _client.Said));
            Thread.Sleep(1);
            _reports.Turn(_marks);
        }
    }

    private static Dictionary<string, string> Read(byte[] package)
    {
        using var zip = new ZipArchive(new MemoryStream(package));
        return zip.Entries.ToDictionary(e => e.FullName, e => { using var r = new StreamReader(e.Open()); return r.ReadToEnd(); });
    }

    [Fact]
    public void AFreezeIsOfferedAndSentWhenThePlayerSaysSo()
    {
        Freeze();
        Assert.Equal(["EnbNext noticed the game stopped for 1.5 seconds. Type /report to send a report to the developer."], _client.Said);
        Assert.Equal("STOP: one picture took 1.5 s (input 0 ms, queue 0 ms, ticks 0 ms, render 1500 ms, rest 0 ms); nothing excuses it", _client.Logged[0]);
        Assert.StartsWith("LAG: Freeze, ", _client.Logged[1], StringComparison.Ordinal);
        Assert.Empty(_forge.Came);
        _reports.Ask();
        Assert.True(_reports.IsSending);
        _reports.Ask();
        Assert.Equal("A report to the developer is already on its way.", _client.Said[^1]);
        Until(() => !_reports.IsSending);
        Assert.Equal("Report #100 was sent to the developer. Thank you!", _client.Said[^1]);
        Assert.Contains("LAG REPORT: sent as report 100", _client.Logged);
        Assert.Equal((EnbLagKind.Freeze, false), (_client.Asked!.Value.Kind, _client.AskedUnasked));
        var (address, kind, package) = Assert.Single(_forge.Came);
        Assert.Equal((Address, "application/zip"), (address, kind));
        // No name goes out, in no file and however it is written.
        var files = Read(package);
        Assert.Equal(["report.json", "session.log"], files.Keys.Order());
        Assert.Equal("<name> did this on <name>\n", files["session.log"]);
        Assert.DoesNotContain("Somebody", files["report.json"], StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(_folder));
        // The offer is taken: the next one records first.
        _reports.Ask();
        Assert.StartsWith("Recording 30 seconds", _client.Said[^1], StringComparison.Ordinal);
    }

    // With the last minutes in a box: what the mouse did, for a second.
    private void WithABox()
    {
        _box = new NextBlackBox(static text => throw new InvalidOperationException(text));
        ((IEnbHostFeature)_box.Recording).Session(null!);
        for (int i = 0; i < 2; i++)
        {
            SDL.SDL_Event e = default;
            e.type = (uint)SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION;
            _box.Recording.Heard(in e);
            Thread.Sleep(1300);
        }

        _reports = New();
    }

    private void Arrived(int number)
    {
        var (address, proof, file) = Assert.Single(_forge.Recordings);
        Assert.Equal((Address + "/" + number + "/recording", NextRecordingUpload.HashOf(_forge.Came[^1].Package)), (address, proof));
        Assert.Equal(2, NextBlackBoxTests.Read(file).Count(static x => x.Kind == NextRecording.Kind.Event));
        Assert.Equal("The black box of report #" + number + " was sent too. Thank you!", _client.Said[^1]);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    /// <summary>One click sends both, the report first; the words say that the black box goes along and what is in it.</summary>
    [Fact]
    public void TheRecordingGoesWithTheReport()
    {
        WithABox();
        _client.HasLinks = true;
        Freeze();
        Assert.Equal("EnbNext noticed the game stopped for 1.5 seconds. Click here to send a report to the developer with the black box.", _client.Said[0]);
        Assert.Equal(NextBlackBoxSaver.Holds, _client.Said[1]);
        _client.Clicked!();
        Until(() => !_reports.IsSending && !_reports.IsUploading && _forge.Recordings.Count > 0);
        Assert.Equal(["Report #100 was sent to the developer. Thank you!", "The black box follows in the background."], _client.Said[2..4]);
        Arrived(100);
    }

    /// <summary>The line that offered the report said nothing of a recording: when the player turns the box on before he clicks, or in the thirty seconds behind "/report", the report goes alone.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARecordingThatWasNotNamedStaysHere(bool offered)
    {
        WithABox();
        (_client.HasLinks, _client.KeepsLast) = (true, false);
        if (offered) Freeze();
        else
        {
            Turn();
            _reports.Ask();
        }

        Assert.DoesNotContain(_client.Said, static l => l.Contains("with the black box", StringComparison.Ordinal) || l == NextBlackBoxSaver.Holds);
        _client.KeepsLast = true;
        if (offered) _client.Clicked!();
        else
        {
            _milliseconds += 30000;
            Turn();
        }

        Until(() => !_reports.IsSending && _forge.Came.Count > 0);
        Turn();
        Assert.False(_reports.IsUploading);
        Assert.Single(_forge.Came);
        Assert.Empty(_forge.Recordings);
        Assert.False(Directory.Exists(_folder) && Directory.GetFiles(_folder).Length > 0);
    }

    /// <summary>The box is off: once the chat says that there is one, with the first freeze or "/report", and not again; and never to who wants to hear nothing of lag.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void ItIsToldOnceThatTheBoxIsOff(bool wants, bool unasked)
    {
        WithABox();
        (_client.WantsReports, _client.KeepsLast, _client.SendsUnasked) = (wants, false, unasked);
        Freeze();
        Assert.Equal(wants ? 1 : 0, _client.Said.Count(static l => l == NextBlackBoxSaver.IsOff));
        Until(() => !_reports.IsSending);
        if (!unasked && wants)
        {
            _reports.Ask(); // the one that was offered
            Until(() => !_reports.IsSending && _forge.Came.Count > 0);
        }

        _reports.Ask();
        Assert.Contains(_client.Said, static l => l.StartsWith("Recording 30 seconds", StringComparison.Ordinal));
        Assert.Equal(wants ? 1 : 0, _client.Said.Count(static l => l == NextBlackBoxSaver.IsOff));
    }

    /// <summary>Without asking the report alone goes, as it was agreed to, until the player ticks the recording too; and with the box turned off there is none.</summary>
    [Theory]
    [InlineData(false, true, 0)]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    public void UnaskedOnlyWithItsOwnTick(bool ticked, bool keeps, int sent)
    {
        WithABox();
        (_client.SendsUnasked, _client.SendsLastUnasked, _client.KeepsLast) = (true, ticked, keeps);
        Freeze();
        Assert.Equal(sent == 1, _client.Said[0].Contains("with the black box", StringComparison.Ordinal));
        Until(() => !_reports.IsSending && !_reports.IsUploading && _forge.Came.Count > 0 && _client.Said.Count >= 2 + 2 * sent);
        Assert.Single(_forge.Came);
        Assert.Equal(sent, _forge.Recordings.Count);
        if (sent == 1) Arrived(100);
    }

    /// <summary>The report did not get there: its recording waits with it, and the next start sends both.</summary>
    [Fact]
    public void BothWaitForTheNextStart()
    {
        WithABox();
        _utc = DateTime.UtcNow; // the age of a file is by the clock of the PC
        _forge.Answer = static _ => null;
        Freeze();
        _reports.Ask();
        Until(() => !_reports.IsSending);
        Assert.Equal(2, Directory.GetFiles(_folder).Length);
        Assert.Empty(_forge.Recordings);
        _utc += TimeSpan.FromMinutes(1);
        _forge.Answer = static _ => (HttpStatusCode.OK, "{\"report\":55}");
        _reports = New();
        Until(() => _forge.Recordings.Count > 0 && !_reports.IsUploading && _client.Said[^1].StartsWith("The black box of", StringComparison.Ordinal));
        Assert.Contains("An earlier report was sent to the developer as report #55. Thank you!", _client.Said);
        Arrived(55);
    }

    /// <summary>The report is there and the recording is not: that alone is tried once more with the next start, and is gone then.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheRecordingAloneIsTriedOnceMore(bool arrives)
    {
        WithABox();
        _utc = DateTime.UtcNow;
        _forge.TakesRecordings = false;
        Freeze();
        _reports.Ask();
        Until(() => !_reports.IsSending && !_reports.IsUploading && _forge.Recordings.Count > 0);
        Assert.Equal("The black box of report #100 could not be sent right now. EnbNext tries again the next time it starts.", _client.Said[^1]);
        string proof = _forge.Recordings[0].Proof;
        Assert.Equal("recording-" + proof + "-100.enbrec", Path.GetFileName(Assert.Single(Directory.GetFiles(_folder))));
        _forge.Recordings.Clear();
        _forge.TakesRecordings = arrives;
        _reports = New();
        int said = _client.Said.Count;
        Until(() => _client.Said.Count > said);
        Assert.Equal(proof, Assert.Single(_forge.Recordings).Proof);
        Assert.Equal("The black box of report #100 " + (arrives ? "was sent too. Thank you!" : "could not be sent."), _client.Said[^1]);
        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Single(_forge.Came);
    }

    [Fact]
    public void WithLinksAClickSendsItOnce()
    {
        _client.HasLinks = true;
        Freeze();
        Assert.Equal(["EnbNext noticed the game stopped for 1.5 seconds. Click here to send a report to the developer."], _client.Said);
        _client.Clicked!();
        _client.Clicked();
        Until(() => !_reports.IsSending);
        Assert.Single(_forge.Came);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void UnaskedOnlyWhenThePlayerChoseThat(bool wants, int sent)
    {
        (_client.WantsReports, _client.SendsUnasked) = (wants, true);
        Freeze();
        Until(() => !_reports.IsSending);
        Assert.Equal(sent, _forge.Came.Count);
        Assert.Equal(2 * sent, _client.Said.Count);
        Assert.Single(_client.Logged, l => l.StartsWith("LAG: ", StringComparison.Ordinal));
        if (wants) Assert.Equal((true, "EnbNext noticed the game stopped for 1.5 seconds and is sending a report to the developer."), (_client.AskedUnasked, _client.Said[0]));
    }

    [Fact]
    public void AskedForItRecordsThirtySecondsFirst()
    {
        Turn();
        _reports.Ask();
        _milliseconds += 29999;
        Turn();
        Assert.Null(_client.Asked);
        _reports.Ask();
        Assert.Equal("A report to the developer is already on its way.", _client.Said[^1]);
        _milliseconds++;
        Turn();
        Assert.Equal(new EnbLagDetection(EnbLagKind.Manual, "a report sent from the game", _utc), _client.Asked);
        Until(() => !_reports.IsSending);
        Turn();
        Assert.Single(_forge.Came);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(500, true)]
    [InlineData(429, true)]
    [InlineData(408, true)]
    [InlineData(400, false)]
    [InlineData(200, true)] // an answer without a number
    [InlineData(200, true, "{\"report\":\"12\"}")]
    [InlineData(200, true, "{\"report\":null}")]
    [InlineData(200, true, "{\"report\":[1]}")]
    [InlineData(200, true, "{\"report\":1.5}")]
    [InlineData(200, true, "<html>")]
    [InlineData(200, true, "")]
    public async Task WhatCannotBeSentWaitsForTheNextStart(int code, bool waits, string text = "{}")
    {
        _forge.Answer = _ => code == 0 ? null : ((HttpStatusCode)code, text);
        Freeze();
        _reports.Ask();
        Until(() => !_reports.IsSending);
        Assert.Equal(waits ? "The report could not be sent right now. EnbNext sends it the next time it starts." : "The report could not be sent.", _client.Said[^1]);
        Assert.Equal(waits ? ["report-20261224-100000-000.zip"] : [], Directory.Exists(_folder) ? Directory.GetFiles(_folder).Select(f => Path.GetFileName(f)!) : []);
        if (!waits) return;
        // What waits has no name in it either.
        Assert.Equal("<name> did this on <name>\n", Read(File.ReadAllBytes(Directory.GetFiles(_folder)[0]))["session.log"]);
        // This session does not try again; the next one does, once there is a chat.
        for (int i = 0; i < 20; i++) { Turn(); Thread.Sleep(1); }
        // Also when the thread that sends those of the sessions before comes late.
        var late = typeof(EnbHostReports).GetMethod("SendWaiting", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.Empty(await (Task<List<long>>)late.Invoke(_reports, ["report-20261224-100000-000.zip"])!);
        Assert.Single(_forge.Came);
        _forge.Answer = _ => (HttpStatusCode.OK, "{\"report\":7}");
        _utc = _utc.AddMinutes(1);
        var next = New();
        _client.CanSay = false;
        next.Turn(_marks);
        Thread.Sleep(20);
        Assert.Single(_forge.Came);
        _client.CanSay = true;
        var patience = Stopwatch.StartNew();
        while (_client.Said[^1] != "An earlier report was sent to the developer as report #7. Thank you!") { Assert.True(patience.Elapsed < TimeSpan.FromSeconds(60)); next.Turn(_marks); Thread.Sleep(1); }
        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Equal(_forge.Came[0].Package, _forge.Came[1].Package);
    }

    [Fact]
    public void FiveWaitTheOldestGoFirstAndNoneForMoreThanTwoWeeks()
    {
        Directory.CreateDirectory(_folder);
        for (int i = 1; i <= 7; i++)
        {
            string path = Path.Combine(_folder, $"report-2026120{i}-000000-000.zip");
            File.WriteAllBytes(path, [(byte)i]);
            File.SetLastWriteTimeUtc(path, _utc.AddDays(i == 1 ? -15 : -1));
        }
        File.WriteAllText(Path.Combine(_folder, "other.txt"), "not ours");
        // The third cannot be sent and waits on; those behind it are tried all the same.
        _forge.Answer = i => i == 1 ? null : (HttpStatusCode.OK, "{\"report\":" + i + "}");
        Turn();
        Until(() => _client.Said.Count > 0);
        Assert.Equal(new[] { 0, 2, 3, 4, 5 }.Select(i => $"An earlier report was sent to the developer as report #{i}. Thank you!"), _client.Said);
        Turn();
        Assert.Equal(5, _client.Said.Count);       // each once
        Assert.Equal([2, 3, 4, 5, 6, 7], _forge.Came.Select(c => (int)c.Package[0]));
        Assert.Equal(["other.txt", "report-20261203-000000-000.zip"], Names());
        for (int i = 4; i <= 7; i++) File.WriteAllBytes(Path.Combine(_folder, $"report-2026120{i}-000000-000.zip"), [(byte)i]);
        // A sixth takes the place of the oldest.
        _forge.Answer = _ => null;
        Freeze();
        _reports.Ask();
        Until(() => !_reports.IsSending);
        Assert.Equal(["other.txt", .. Enumerable.Range(4, 4).Select(i => $"report-2026120{i}-000000-000.zip"), "report-20261224-100000-000.zip"], Names());
    }

    private string[] Names() => [.. Directory.GetFiles(_folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)];

    // The server says that it will never take this one: five times, then it is put aside.
    [Fact]
    public void WhatIsRefusedFiveTimesIsPutAsideAndHoldsUpNothing()
    {
        Put("report-20261220-000000-000.zip", 1);
        Put("aside-report-20261210-000000-000.zip", 13);
        Put("aside-report-20261201-000000-000.zip", 15);
        Put("report-left.tmp", 15);
        _forge.Answer = _ => (HttpStatusCode.NotFound, "{}");
        for (int start = 1; start <= 7; start++)
        {
            Start();
            Assert.Equal(new[] { "aside-report-20261210-000000-000.zip", start < 5 ? $"report-20261220-000000-000.try{start}.zip" : "aside-report-20261220-000000-000.zip" }.Order(StringComparer.Ordinal), Names());
        }
        Assert.Equal(5, _forge.Came.Count);
        Assert.Empty(_client.Said);
        Assert.Empty(_client.Logged);
    }

    // The server was away, or busy, or said something nobody understands: that is no try, however often; two weeks are the end.
    [Theory]
    [InlineData(0, "")]
    [InlineData(408, "{}")]
    [InlineData(429, "{}")]
    [InlineData(500, "{}")]
    [InlineData(200, "{\"report\":\"12\"}")]
    public void WhatOnlyDidNotGetThereWaitsOn(int code, string answer)
    {
        Put("report-20261220-000000-000.zip", 1);
        _forge.Answer = _ => code == 0 ? null : ((HttpStatusCode)code, answer);
        for (int start = 1; start <= 7; start++)
        {
            Start();
            Assert.Equal(["report-20261220-000000-000.zip"], Names());
        }
        Assert.Equal(7, _forge.Came.Count);
        _utc = _utc.AddDays(14);
        Start();
        Assert.Empty(Names());
        Assert.Equal(7, _forge.Came.Count);
        Assert.Empty(_client.Said);
        Assert.Empty(_client.Logged);
    }

    // One that cannot be read holds up none of the others.
    [Fact]
    public void AFaultWithOneIsNotTheOthers()
    {
        Put("report-20261219-000000-000.zip", 1);
        Put("report-20261220-000000-000.zip", 1);
        _forge.Answer = i => i == 0 ? throw new InvalidOperationException("made up") : (HttpStatusCode.OK, "{\"report\":8}");
        Start();
        Assert.Equal(["report-20261219-000000-000.zip"], Names());
        Assert.Contains("InvalidOperationException", Assert.Single(_client.Logged));
        Assert.Equal(["An earlier report was sent to the developer as report #8. Thank you!"], _client.Said);
    }

    // The player has six clients, and they start together.
    [Fact]
    public async Task SixClientsAtOnceSendEachReportOnce()
    {
        Put("report-20261219-000000-000.zip", 1, 1);
        Put("report-20261220-000000-000.zip", 1, 2);
        // The server is away: all are there still, under their names, and no round ended early.
        _forge.Answer = _ => null;
        await Six();
        Assert.Equal(["report-20261219-000000-000.zip", "report-20261220-000000-000.zip"], Names());
        Assert.Empty(_client.Logged);
        _forge.Came.Clear();
        // One is being sent, and five come and go meanwhile: nobody else sends it.
        using var arrived = new SemaphoreSlim(0);
        using var goOn = new ManualResetEventSlim();
        _forge.Answer = i => { arrived.Release(); goOn.Wait(TimeSpan.FromSeconds(60)); return (HttpStatusCode.OK, "{\"report\":" + (20 + i) + "}"); };
        var all = Enumerable.Range(0, 6).Select(_ => Task.Run(Round)).ToArray();
        Assert.True(await arrived.WaitAsync(TimeSpan.FromSeconds(60)) && await arrived.WaitAsync(TimeSpan.FromSeconds(60)));   // two reports, two clients that have one each
        for (int i = 0; i < 4; i++) await (await Task.WhenAny(all)).ContinueWith(t => all = [.. all.Where(a => a != t)], TaskScheduler.Default);
        goOn.Set();
        await Task.WhenAll(all).WaitAsync(TimeSpan.FromSeconds(60));
        await Six();
        Assert.Equal([1, 2], _forge.Came.Select(c => (int)c.Package[0]).Order());
        Assert.Empty(Names());
        Assert.Empty(_client.Logged);
    }

    private Task<List<long>> Round() => (Task<List<long>>)typeof(EnbHostReports).GetMethod("SendWaiting", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(New(), ["report-20261224-100000-000.zip"])!;
    private Task Six() => Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(Round))).WaitAsync(TimeSpan.FromSeconds(60));

    // One thank you for each, from the client that sent it.
    [Fact]
    public void SixClientsThankOnce()
    {
        Put("report-20261219-000000-000.zip", 1);
        Put("report-20261220-000000-000.zip", 1);
        _forge.Answer = i => (HttpStatusCode.OK, "{\"report\":" + (20 + i) + "}");
        EnbHostReports[] six = [.. Enumerable.Range(0, 6).Select(_ => New())];
        var patience = Stopwatch.StartNew();
        while (_client.Said.Count < 2)
        {
            Assert.True(patience.Elapsed < TimeSpan.FromSeconds(60));
            foreach (var one in six) one.Turn(_marks);
            Thread.Sleep(1);
        }
        foreach (var one in six) Finish(one);
        Assert.Equal(["An earlier report was sent to the developer as report #20. Thank you!", "An earlier report was sent to the developer as report #21. Thank you!"], _client.Said.Order());
        Assert.Equal(2, _forge.Came.Count);
        Assert.Empty(Names());
    }

    // Two clients keep a report in the same moment.
    [Fact]
    public void TwoOfOneMomentAreTwo()
    {
        _forge.Answer = _ => null;
        foreach (var one in new[] { New(), New() })
        {
            _reports = one;
            Freeze();
            _reports.Ask();
            Until(() => !_reports.IsSending);
        }
        Assert.Equal(["report-20261224-100000-000.zip", "report-20261224-100000-001.zip"], Names());
    }

    // The thirty seconds of "/report" end while one that was sent unasked is on its way.
    [Fact]
    public void WhatThePlayerAskedForWaitsBehindTheOther()
    {
        using var goOn = new ManualResetEventSlim();
        _forge.Answer = _ => { goOn.Wait(TimeSpan.FromSeconds(60)); return (HttpStatusCode.OK, "{\"report\":5}"); };
        _client.SendsUnasked = true;
        Turn();
        _reports.Ask();
        Freeze();
        Assert.True(_reports.IsSending);
        _milliseconds += 30000;
        Turn();
        Until(() => _client.Said[^1] == "Another report is on its way. EnbNext sends yours the next time it starts.");
        Assert.Equal(["report-20261224-100000-000.zip"], Names());
        goOn.Set();
        Until(() => !_reports.IsSending);
        Assert.Equal("Report #5 was sent to the developer. Thank you!", _client.Said[^1]);
        Assert.Single(_forge.Came);
        Assert.Equal(["report-20261224-100000-000.zip"], Names());
    }

    private void Put(string name, int days, byte what = 1)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(Path.Combine(_folder, name), [what]);
        File.SetLastWriteTimeUtc(Path.Combine(_folder, name), _utc.AddDays(-days));
    }

    // A start of the client, until the waiting ones have been looked at and what came of it is said.
    private void Start() => Finish(New());

    private void Finish(EnbHostReports one)
    {
        var waiting = typeof(EnbHostReports).GetField("_waiting", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var patience = Stopwatch.StartNew();
        do
        {
            one.Turn(_marks);
            Assert.True(patience.Elapsed < TimeSpan.FromSeconds(60));
            Thread.Sleep(1);
        }
        while (waiting.GetValue(one) is not null);
    }

    [Fact]
    public void OneAtATime()
    {
        _client.SendsUnasked = true;
        Turn();
        _reports.Ask();
        Turn(1500);
        _milliseconds += 30000;
        Turn(); // the thirty seconds are over, and the freeze is found
        Assert.Equal(EnbLagKind.Manual, _client.Asked!.Value.Kind);
        Until(() => !_reports.IsSending);
        for (int i = 0; i < 20; i++) { Turn(); Thread.Sleep(1); }
        Assert.Single(_forge.Came);
    }

    [Fact]
    public void AReportThatCannotBeMadeCostsTheGameNothing()
    {
        _client.Breaks = true;
        Freeze();
        _reports.Ask();
        Assert.Equal("The report could not be prepared.", _client.Said[^1]);
        Assert.False(_reports.IsSending);
        Assert.Contains(_client.Logged, l => l.Contains("no report", StringComparison.Ordinal));
    }

    [Fact]
    public void WhatIsSaidWithoutAChatWaitsForOne()
    {
        _client.CanSay = false;
        for (int i = 0; i < 12; i++) _reports.Ask();
        Assert.Empty(_client.Said);
        _client.CanSay = true;
        Turn();
        Assert.Equal(EnbHostReports.MostLines, _client.Said.Count);
        Turn();
        Assert.Equal(EnbHostReports.MostLines, _client.Said.Count);
    }

    // Entering, another station and coming back to the game are loading, not lag. The monitor counts that by the real clock.
    [Theory]
    [InlineData("in front", 5)]
    [InlineData("a station", 20)]
    [InlineData("a world", 20)]
    [InlineData("nothing", 0)]
    [InlineData("behind", 0)]
    [InlineData("a station behind a film", 0)]
    public void WhatIsLoadedIsNotJudged(string what, int seconds)
    {
        var held = typeof(EnbLagMonitor).GetField("_holdUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Turn();
        if (what == "in front") { _client.IsInFront = false; Turn(); }
        if (what == "a world") { _client.IsPlaying = false; Turn(); }
        if (what == "a station behind a film") { _client.IsPlaying = false; Turn(); }
        held.SetValue(_reports.Monitor, 0L);
        if (what == "in front") _client.IsInFront = true;
        if (what is "a station" or "a station behind a film") _client.Station = 7;
        if (what == "a world") _client.IsPlaying = true;
        if (what == "behind") _client.IsInFront = false;
        long before = Stopwatch.GetTimestamp();
        Turn();
        long after = Stopwatch.GetTimestamp(), until = (long)held.GetValue(_reports.Monitor)!;
        if (seconds == 0) Assert.Equal(0, until);
        else Assert.InRange(until, before + seconds * Stopwatch.Frequency, after + seconds * Stopwatch.Frequency);
        // It holds once.
        held.SetValue(_reports.Monitor, 0L);
        Turn();
        Assert.Equal(0L, held.GetValue(_reports.Monitor));
    }

    /// <summary>Pushing the window about with Windows and the arrows is no hitch.</summary>
    [Theory]
    [InlineData((int)EnbOwnChange.Window)]
    [InlineData((int)EnbOwnChange.Picture)]
    [InlineData((int)EnbOwnChange.Interface)]
    [InlineData((int)EnbOwnChange.Browser)]
    public void WhatThePlayerChangesIsNoLag(int which)
    {
        var change = (EnbOwnChange)which;
        double behind = EnbTurnMarks.LengthOf(change).TotalMilliseconds;
        void Steady(double milliseconds) { for (double t = 0; t < milliseconds; t += 5) Turn(5); }
        void Changes(double length)
        {
            _marks.Begin();
            _marks.Changed(change);
            _marks.Messages();
            Pass(length);
            _marks.Drawn();
            _reports.Turn(_marks);
        }

        Steady(3000);
        for (int i = 0; i < 8; i++)
        {
            Changes(71);
            Turn(5);
        }
        Changes(1500);
        Assert.Equal(change, _marks.Change);
        // What takes long only in the turn behind it, and the rest of its time, which begins there.
        Turn(1500);
        Steady(behind - 200);
        Turn(1200);
        Turn(5);
        Assert.Equal((EnbOwnChange.None, null), (_marks.Change, _reports.Monitor.Detected));
        Assert.Empty(_client.Said);
        // From here on it is the game's again.
        Steady(3000);
        for (int i = 0; i < 5; i++)
        {
            Assert.Null(_reports.Monitor.Detected);
            Turn(71);
            Turn(5);
        }
        Assert.Equal(EnbLagKind.Stutter, _reports.Monitor.Detected?.Kind);
    }

    /// <summary>A picture of a second or more is one line in the log, whatever excuses it: then nothing is said and no report is offered.</summary>
    [Theory]
    [InlineData("nothing", "nothing excuses it")]
    [InlineData("a shorter one", null)]
    [InlineData("the limit for the background", null)]
    [InlineData("behind", "excused: another window was in front")]
    [InlineData("clicked away", "excused: in the next picture another window was in front")]
    [InlineData("in front again", "excused: the game had just come to the front")]
    [InlineData("a station", "excused: a world, a sector or a station had just been entered")]
    [InlineData("loading", "excused: the world was not there, or it was loading")]
    [InlineData("the browser", "excused: the browser was starting")]
    [InlineData("the window", "excused: the window was moved, sized or switched")]
    public void AStopIsInTheLog(string what, string? why)
    {
        typeof(EnbLagMonitor).GetField("_holdUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(_reports.Monitor, 0L);
        // The holds count from the real clock.
        _ticks = Stopwatch.GetTimestamp();
        Turn();
        typeof(EnbLagMonitor).GetField("_holdUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(_reports.Monitor, 0L);
        if (what == "in front again") { _client.IsInFront = false; Turn(); _client.IsInFront = true; }
        if (what is "behind" or "the limit for the background") _client.IsInFront = false;
        if (what == "the limit for the background") _client.FrameRateCap = 1;
        if (what == "a station") _client.Station = 7;
        if (what == "loading") _client.IsPlaying = false;
        _marks.Begin();
        if (what == "the browser") _marks.Changed(EnbOwnChange.Browser);
        if (what == "the window") _marks.Changed(EnbOwnChange.Window);
        Pass(1);
        _marks.Messages();
        Pass(2);
        _marks.Host();
        _marks.Slept();
        Pass(what == "a shorter one" ? 900 : 1100);
        _marks.Ran();
        Pass(3);
        _marks.Drawn();
        EnbTurnParts.To(EnbTurnParts.Part.Packets);
        Thread.Sleep(30);
        EnbTurnParts.To(EnbTurnParts.Part.Host);
        _reports.Turn(_marks);
        Pass(4);
        if (what == "clicked away") _client.IsInFront = false;
        Turn();
        Turn();
        string[] stops = [.. _client.Logged.Where(static l => l.StartsWith("STOP", StringComparison.Ordinal))];
        if (why is null)
        {
            Assert.Empty(stops);
            return;
        }

        string line = Assert.Single(stops);
        Assert.StartsWith("STOP: one picture took 1.1 s (input 1 ms, queue 2 ms, ticks 1100 ms, render 3 ms, rest 4 ms); Packets ", line, StringComparison.Ordinal);
        Assert.EndsWith(" ms, " + why, line, StringComparison.Ordinal);
        Assert.Equal(what == "nothing", _client.Said.Count > 0);
    }

    /// <summary>A turn without a stop makes nothing for it.</summary>
    [Fact]
    public void WithoutAStopNothingIsMade()
    {
        for (int i = 0; i < 200; i++) Turn();
        RetailRender.Tests.EnbAllocations.None(300, () => Turn());
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void NotInTheWorldBehindAnotherWindowAndInABenchmarkNothingIsJudged(bool playing, bool front, bool measured)
    {
        (_client.IsPlaying, _client.IsInFront) = (playing, front);
        for (int i = 0; i < 3; i++) { _marks.Begin(); Pass(1500); _reports.Turn(_marks, measured); }
        Assert.Null(_reports.Monitor.Detected);
    }

    [Fact]
    public void ALowLimitOfThePlayersIsNoLowFrameRate()
    {
        _client.FrameRateCap = 30;
        for (int i = 0; i < 1000; i++) Turn(40);
        Assert.Null(_reports.Monitor.Detected);
        _client.FrameRateCap = 144;
        for (int i = 0; i < 1000; i++) Turn(40);
        Assert.Equal(EnbLagKind.LowFrameRate, _reports.Monitor.Detected?.Kind);
    }

    [Fact]
    public void AQuietTurnMakesNothing()
    {
        for (int i = 0; i < 50; i++) Turn();
        Until(() => true);
        Thread.Sleep(50);
        for (int i = 0; i < 50; i++) Turn();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => Turn());
    }
}

/// <summary>The marks the kernel makes in a turn.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextReportsKernelTests
{
    [Fact]
    public void TheKernelSaysWhatATurnWasMadeOf()
    {
        long at = Stopwatch.Frequency * 1000;
        void Pass1(int milliseconds) => at += Stopwatch.Frequency / 1000 * milliseconds;
        var marks = new EnbTurnMarks(() => at);
        var state = EnbInputHandlers.State;
        EnbInputHandlers.State = new EnbInputState();
        var system = new KernelSystem { OnMessages = () => Pass1(3), OnSleep = _ => Pass1(50) };
        var kernel = new EnbKernel(system) { Draws0D = true, Marks = marks };
        try
        {
            var task = new KernelTask { OnRun = () => Pass1(7) };
            Assert.True(kernel.Add(task));
            system.Now = 1000;
            task.Every = 1001; // one millisecond to wait
            var monitor = new EnbLagMonitor();
            marks.Begin();
            kernel.ProcessMessages();
            Pass1(2);
            marks.Host();
            kernel.Tick();
            marks.Tell(monitor, null);
            Pass1(5);
            marks.Begin();
            marks.Tell(monitor, null);
            string line = monitor.FramesCsv().Split('\n')[1];
            // From one beginning to the next 67 ms: 3 of messages, 2 of the host, 7 of the task; the 50 of waiting are in no part.
            Assert.Equal(["67.00", "3.00", "2.00", "7.00", "0.00"], line.Split(',')[1..6]);
        }
        finally
        {
            kernel.Destroy();
            EnbInputHandlers.State = state;
        }
    }

    // The kernel draws only with a card.
    [Fact]
    public void TheTaskAndItsPictureAreTwoParts()
    {
        long at = Stopwatch.Frequency * 1000;
        void Pass1(int milliseconds) => at += Stopwatch.Frequency / 1000 * milliseconds;
        var marks = new EnbTurnMarks(() => at);
        var monitor = new EnbLagMonitor();
        marks.Begin();
        marks.Slept();
        Pass1(7);
        marks.Ran();
        Pass1(4);
        marks.Drawn();
        marks.Tell(monitor, null);
        Pass1(9);
        marks.Begin();
        marks.Tell(monitor, null);
        string line = monitor.FramesCsv().Split('\n')[1];
        Assert.Equal(["20.00", "0.00", "0.00", "7.00", "4.00"], line.Split(',')[1..6]);
    }

    private sealed class KernelSystem : IEnbKernelSystem
    {
        public Action OnMessages = () => { };
        public Action<int> OnSleep = _ => { };
        public int Now;
        public bool DealWithMessages() { OnMessages(); return false; }
        public int Milliseconds => Now;
        public void Sleep(int milliseconds) { Now += milliseconds; OnSleep(milliseconds); }
    }

    private sealed class KernelTask : EnbKernelTask
    {
        public int Every;
        public Action OnRun = () => { };
        public override bool ComeToFront() => true;
        public override void Run() => OnRun();
        public override int Interval => Every;
        public override bool IsKernels => false;
    }
}
