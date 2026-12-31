using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace EnbNext.App;

/// <summary>A black box file on its way to the developer, behind the report it belongs to: POST reports/{number}/recording, the file as it is. That this client sent the report is shown by the SHA-256 of the report's package, which only the two of them have. <para>It must not be felt: read from the disk piece
/// by piece, and never faster than <see cref="PerSecond"/>, so that the line of the game stays free.</para> <para>It lies in the folder of the reports that wait, from before it is sent until it has arrived: "recording-{hash}.enbrec" while its report waits too, "recording-{hash}-{number}.enbrec" behind that. So
/// one that the end of the game cuts off goes with the next start; it is tried once more then, and is gone. One at most waits, two weeks at most. This is Next's own copy; what the player has saved is never touched.</para></summary>
internal sealed class NextRecordingUpload(HttpClient http, string address, string folder, Func<DateTime> utcNow, Action<string> log)
{
    internal const int PerSecond = 256 * 1024;
    internal static readonly TimeSpan Longest = TimeSpan.FromMinutes(30), OldestWaiting = EnbHostReports.OldestWaiting;
    private const string Before = "recording-", Behind = ".enbrec";

    internal enum Result { Arrived, Later, Refused }

    private readonly CancellationTokenSource _end = new();
    /// <summary>The tests do not wait minutes.</summary>
    internal int Speed { get; init; } = PerSecond;

    /// <summary>The game ends: what is on its way stays for the next start.</summary>
    public void End() => _end.Cancel();

    // ---- where they lie

    /// <summary>The last minutes into a file of their own, for a report that is about to be sent; null: there is nothing.</summary>
    public string? Make(NextBlackBox box)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, Before + Guid.NewGuid().ToString("N") + ".tmp");
        var before = Thread.CurrentThread.Priority;
        Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
        try
        {
            bool made;
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) made = box.Write(file) is not null;
            if (made) return path;
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or InvalidDataException) { log("LAG REPORT: no recording with it: " + fault.Message); }
        finally { Thread.CurrentThread.Priority = before; }
        Delete(path);
        return null;
    }

    internal static string HashOf(ReadOnlySpan<byte> package) => Convert.ToHexStringLower(SHA256.HashData(package));

    /// <summary>It waits, with its report or alone when that has its number; the one that waited before goes. Null: it could not be kept.</summary>
    public string? Keep(string file, string hash, long? number)
    {
        string path = Path.Combine(folder, Before + hash + (number is long one ? "-" + one.ToString(CultureInfo.InvariantCulture) : "") + Behind);
        try
        {
            foreach (string other in Directory.GetFiles(folder, Before + "*" + Behind)) if (other != file) Delete(other); // one that another client is sending now is held, and stays
            File.Move(file, path, overwrite: true);
            return path;
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException)
        {
            log("LAG REPORT: its recording could not be kept: " + fault.GetType().Name);
            Delete(file);
            return null;
        }
    }

    internal static void Delete(string path)
    {
        try { File.Delete(path); }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>At a start, when the reports that waited have gone: the recording to send now. <paramref name="numbers"/>: what they were given, by the hash of each.</summary>
    public (string Path, string Hash, long Number)? Waiting(IReadOnlyDictionary<string, long> numbers)
    {
        if (!Directory.Exists(folder)) return null;
        foreach (string path in Directory.GetFiles(folder, Before + "*")) if (utcNow() - File.GetLastWriteTimeUtc(path) > OldestWaiting) Delete(path);
        foreach (string path in Directory.GetFiles(folder, Before + "*" + Behind))
        {
            string[] name = Path.GetFileNameWithoutExtension(path)[Before.Length..].Split('-');
            if (name.Length == 2 && long.TryParse(name[1], NumberStyles.None, CultureInfo.InvariantCulture, out long number)) return (path, name[0], number);
            if (name.Length == 1 && numbers.TryGetValue(name[0], out number) && Keep(path, name[0], number) is { } kept) return (kept, name[0], number);
        }

        return null;
    }

    // ---- the way

    /// <summary>Sends it. When it has arrived, will never be taken, or this was its last try, the file goes.</summary>
    public async Task<Result> Send(string path, string hash, long number, bool last)
    {
        Result result;
        try
        {
            // Nobody else reads it or takes it away as long as it is sent: several clients of one player have one folder.
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
            result = await Post(file, hash, number).ConfigureAwait(false);
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException)
        {
            log("LAG REPORT: the recording is not there: " + fault.GetType().Name);
            if (_end.IsCancellationRequested) return Result.Later; // the end of the game is no try
            result = Result.Later;
        }

        if (result != Result.Later || last) Delete(path);
        return result;
    }

    private async Task<Result> Post(FileStream file, string hash, long number)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        limit.CancelAfter(Longest);
        using var content = new Slow(file, Speed);
        using var request = new HttpRequestMessage(HttpMethod.Post, string.Create(CultureInfo.InvariantCulture, $"{address}/{number}/recording")) { Content = content };
        request.Headers.Add("X-EnbNext-Report-Sha256", hash);
        request.Headers.ExpectContinue = true; // a refusal comes before the megabytes, where what stands between passes it on
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
        string answer = await response.Content.ReadAsStringAsync(limit.Token).ConfigureAwait(false);
        int code = (int)response.StatusCode;
        log(string.Create(CultureInfo.InvariantCulture, $"LAG REPORT: the recording of report {number}: {code}"));
        return code switch
        {
            // Not what was sent, or an answer nobody understands: with the next try it is either there already (409) or comes anew.
            >= 200 and < 300 => content.Hash is { } its && Says(answer, "sha256") is { } theirs && its.Equals(theirs, StringComparison.OrdinalIgnoreCase) ? Result.Arrived : Result.Later,
            (int)HttpStatusCode.Conflict => Result.Arrived, // it is there, and an answer was lost
            429 or 500 or 502 or 503 or 504 => Result.Later,
            _ => Result.Refused, // also a Forge that does not know of recordings yet: 404
        };
    }

    private static string? Says(string answer, string name)
    {
        try
        {
            using var document = JsonDocument.Parse(answer);
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
        catch (JsonException) { return null; }
    }

    // The file as it is, no faster than that, and its hash as it was sent.
    private sealed class Slow : HttpContent
    {
        private const int Part = 16 * 1024;
        private readonly FileStream _file;
        private readonly int _perSecond;
        public string? Hash;

        public Slow(FileStream file, int perSecond)
        {
            (_file, _perSecond) = (file, perSecond);
            Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _file.Length;
            return true;
        }

        protected override Task SerializeToStreamAsync(Stream to, TransportContext? context) => SerializeToStreamAsync(to, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream to, TransportContext? context, CancellationToken stop)
        {
            _file.Position = 0; // it can be asked for twice, with another connection
            Hash = null;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] part = new byte[Part];
            long sent = 0, began = Stopwatch.GetTimestamp();
            int length;
            while ((length = await _file.ReadAsync(part, stop).ConfigureAwait(false)) > 0)
            {
                hash.AppendData(part, 0, length);
                await to.WriteAsync(part.AsMemory(0, length), stop).ConfigureAwait(false);
                sent += length;
                var early = TimeSpan.FromSeconds(sent / (double)_perSecond) - Stopwatch.GetElapsedTime(began);
                if (early > TimeSpan.FromMilliseconds(15)) await Task.Delay(early, stop).ConfigureAwait(false);
            }

            Hash = Convert.ToHexStringLower(hash.GetHashAndReset());
        }
    }
}
