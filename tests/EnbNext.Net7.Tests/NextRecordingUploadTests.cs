using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>J4: a black box file on its way behind its report. The Forge is a handler of the test's own; nothing goes out.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed class NextRecordingUploadTests : IDisposable
{
    private sealed class Forge : HttpMessageHandler
    {
        public readonly List<(string Address, string? Proof, string? Kind, long? Length, bool? Waits, byte[] Body)> Came = [];
        public Func<byte[], (int Code, string Text)?> Answer = static body => (200, "{\"report\":7,\"size\":" + body.Length + ",\"sha256\":\"" + Convert.ToHexString(SHA256.HashData(body)) + "\"}");
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            var content = request.Content!;
            using var body = new MemoryStream();
            await content.CopyToAsync(body, stop);
            Came.Add((request.Method + " " + request.RequestUri, request.Headers.TryGetValues("X-EnbNext-Report-Sha256", out var proof) ? proof.Single() : null, content.Headers.ContentType?.ToString(), content.Headers.ContentLength, request.Headers.ExpectContinue, body.ToArray()));
            return Answer(body.ToArray()) is { } answer ? new((HttpStatusCode)answer.Code) { Content = new StringContent(answer.Text) } : throw new HttpRequestException("nobody there");
        }
    }

    private const string Hash = "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff";
    private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enbnext-tests", "recordings-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly Forge _forge = new();
    private readonly List<string> _log = [];
    private DateTime _utc = DateTime.UtcNow;

    private NextRecordingUpload New(int speed = 1 << 30) => new(new HttpClient(_forge) { Timeout = Timeout.InfiniteTimeSpan }, "http://forge.invalid/reports", _folder, () => _utc, _log.Add) { Speed = speed };

    public void Dispose() => Directory.Delete(_folder, true);

    private string File_(string name, int length = 50_000)
    {
        string path = Path.Combine(_folder, name);
        byte[] bytes = new byte[length];
        new Random(length).NextBytes(bytes);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private string[] There => [.. Directory.GetFiles(_folder).Select(static f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)];

    /// <summary>As it is and to the number of its report, with its length and the proof; when it has arrived it goes.</summary>
    [Fact]
    public async Task ItIsSentAsItIs()
    {
        string path = File_("recording-" + Hash + "-7.enbrec");
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(NextRecordingUpload.Result.Arrived, await New().Send(path, Hash, 7, last: false));
        var (address, proof, kind, length, waits, body) = Assert.Single(_forge.Came);
        Assert.Equal(("POST http://forge.invalid/reports/7/recording", Hash, "application/octet-stream", (long?)bytes.Length, (bool?)true), (address, proof, kind, length, waits));
        Assert.Equal(bytes, body);
        Assert.Empty(There);
    }

    /// <summary>What an answer means: what can go better is kept for one more try, what never will is not.</summary>
    [Theory]
    [InlineData(409, "Arrived")]
    [InlineData(400, "Refused")]
    [InlineData(404, "Refused")]
    [InlineData(408, "Refused")]
    [InlineData(410, "Refused")]
    [InlineData(411, "Refused")]
    [InlineData(413, "Refused")]
    [InlineData(507, "Refused")]
    [InlineData(429, "Later")]
    [InlineData(500, "Later")]
    [InlineData(503, "Later")]
    [InlineData(0, "Later")]
    [InlineData(200, "Later", "{\"report\":7,\"sha256\":\"00\"}")] // not what was sent
    [InlineData(200, "Later", "<html>")]
    public async Task WhatTheAnswersMean(int code, string result, string text = "{\"error\":\"madeup\"}")
    {
        _forge.Answer = _ => code == 0 ? null : (code, text);
        string name = "recording-" + Hash + "-7.enbrec", path = File_(name);
        Assert.Equal(result, (await New().Send(path, Hash, 7, last: false)).ToString());
        Assert.Equal(result == "Later" ? [name] : [], There);
        if (result != "Later") return;
        Assert.Equal(NextRecordingUpload.Result.Later, await New().Send(path, Hash, 7, last: true));
        Assert.Empty(There);
    }

    /// <summary>The line of the game stays free.</summary>
    [Fact]
    public async Task ItIsNoFasterThanItMay()
    {
        string path = File_("recording-" + Hash + "-7.enbrec", 100_000);
        long since = Stopwatch.GetTimestamp();
        Assert.Equal(NextRecordingUpload.Result.Arrived, await New(200_000).Send(path, Hash, 7, last: false));
        Assert.InRange(Stopwatch.GetElapsedTime(since).TotalSeconds, .45, 30);
        Assert.Equal(256 * 1024, NextRecordingUpload.PerSecond);
    }

    /// <summary>The game ends in the middle: that was no try, and it stays, also when it was the last one.</summary>
    [Fact]
    public async Task TheEndOfTheGameIsNoTry()
    {
        string name = "recording-" + Hash + "-7.enbrec", path = File_(name, 1_000_000);
        var upload = New(100_000);
        long since = Stopwatch.GetTimestamp();
        var sends = Task.Run(() => upload.Send(path, Hash, 7, last: true));
        await Task.Delay(200);
        upload.End();
        Assert.Equal(NextRecordingUpload.Result.Later, await sends);
        Assert.True(Stopwatch.GetElapsedTime(since).TotalSeconds < 8);
        Assert.Equal([name], There);
    }

    /// <summary>One waits at most, two weeks at most, and what the player has saved is not touched, wherever it lies.</summary>
    [Fact]
    public void OneWaitsAtMost()
    {
        var upload = New();
        string his = File_("blackbox-20261230-100000.enbrec");
        File_("recording-11-5.enbrec");
        string made = File_("recording-madeup.tmp");
        string kept = upload.Keep(made, Hash, null)!;
        Assert.Equal([Path.GetFileName(his), "recording-" + Hash + ".enbrec"], There);

        Assert.Null(upload.Waiting(new Dictionary<string, long>())); // its report waits still, or never came there
        Assert.Null(upload.Waiting(new Dictionary<string, long> { ["22"] = 9 }));
        Assert.Equal((Path.Combine(_folder, "recording-" + Hash + "-9.enbrec"), Hash, 9L), upload.Waiting(new Dictionary<string, long> { [Hash] = 9 })!.Value);
        Assert.Equal(9, upload.Waiting(new Dictionary<string, long>())!.Value.Number); // with the next start by its name
        Assert.False(File.Exists(kept));

        File_("recording-left.tmp");
        _utc += TimeSpan.FromDays(14.1);
        Assert.Null(upload.Waiting(new Dictionary<string, long>()));
        Assert.Equal([Path.GetFileName(his)], There);
    }

    /// <summary>What another client of the player is sending just now is nobody else's.</summary>
    [Fact]
    public async Task WhatIsBeingSentIsHeld()
    {
        if (!OperatingSystem.IsWindows()) return;
        string name = "recording-" + Hash + "-7.enbrec", path = File_(name, 1_000_000);
        var first = New(100_000);
        var sends = Task.Run(() => first.Send(path, Hash, 7, last: false));
        await Task.Delay(200);
        var second = New();
        Assert.NotNull(second.Keep(File_("recording-madeup.tmp"), "33", 8));
        Assert.Equal(NextRecordingUpload.Result.Later, await second.Send(path, Hash, 7, last: true));
        Assert.Equal([name, "recording-33-8.enbrec"], There.Order(StringComparer.Ordinal));
        first.End();
        await sends;
    }
}
