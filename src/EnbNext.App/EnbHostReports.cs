using System.Text;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>What the reports about lag want to know of the client, asked on the client's thread.</summary>
internal interface IEnbReportedClient
{
    /// <summary>The player is in a sector or a station and nothing of it is being loaded.</summary>
    bool IsPlaying { get; }
    /// <summary>The game is the window in front and no film plays.</summary>
    bool IsInFront { get; }
    /// <summary>The station the player is in, 0 in space.</summary>
    int Station { get; }
    int FrameRateCap { get; }
    /// <summary>"Tell me about lag", and send it without asking.</summary>
    bool WantsReports { get; }
    bool SendsUnasked { get; }
    /// <summary>The black box is on; and it goes with those that are sent without asking.</summary>
    bool KeepsLast { get; }
    bool SendsLastUnasked { get; }
    /// <summary>With the Modern UI a line of the chat can be clicked.</summary>
    bool HasLinks { get; }
    /// <summary>There is a chat to say something in.</summary>
    bool CanSay { get; }
    void Say(string text);
    void SayWithLink(string text, Action clicked);
    /// <summary>For the log of the session (--logs); from any thread.</summary>
    void Log(string text);
    /// <summary>The report's own parts, the files that go with it, and every name that is taken out of all of them.</summary>
    (JsonObject Summary, List<(string Name, string Text)> Files, List<string?> Names) Gather(EnbLagMonitor monitor, EnbLagDetection found, bool unasked);
}

/// <summary>The reports about lag, on the turns of the kernel. When <see cref="EnbLagMonitor"/> finds a freeze, stutter or a low frame rate the chat says so and offers a report, or sends it at once when the player chose that; "/report" sends
/// the one that was offered, or records thirty more seconds first. One that cannot be sent waits in the temporary folder and goes at the next start. <para>Everything but the packing and the sending is on the client's thread: the answers come
/// back in <see cref="Turn"/>.</para></summary>
internal sealed class EnbHostReports(IEnbReportedClient client, HttpClient http, string address, string waitingFolder, Func<long> milliseconds, Func<DateTime> utcNow, NextBlackBox? box = null, NextRecordingUpload? upload = null)
{
    internal const long RecordMilliseconds = 30000;
    internal const int MostWaiting = 5, MostLines = 8, MostTries = 5;
    internal static readonly TimeSpan OldestWaiting = TimeSpan.FromDays(14);

    /// <summary>The place for the reports that wait.</summary>
    internal static string WaitingFolder => Path.Combine(Path.GetTempPath(), "EnbNext", "Reports");

    private readonly EnbLagMonitor _monitor = new();
    private readonly List<string> _lines = [];
    private bool _playing, _front, _asked;
    private int _station;
    private long _recordedAt = -1;
    private (EnbLagDetection Found, bool Recording)? _offered; // Recording: the line that offered it said that one goes with it
    private bool _recordingToo; // the same of the one that is recorded now
    private bool _toldOfTheBox;
    private Task<Sent>? _sending, _keeping;
    private Task<(List<long> Sent, (string Path, string Hash, long Number)? Recording)>? _waiting;
    private Task<NextRecordingUpload.Result>? _uploading;
    private (long Number, bool Last) _uploads;
    private readonly Dictionary<string, long> _numbers = []; // of the reports that waited, by the hash of each; the thread that sends them alone

    // Recording: the file that follows, and the hash of the package it belongs to.
    private readonly record struct Sent(long? Number, bool Waits, string? Fault, (string Path, string Hash)? Recording = null);

    internal EnbLagMonitor Monitor => _monitor;
    internal bool IsSending => _sending is not null;
    internal bool IsUploading => _uploading is not null;

    /// <summary>The game ends: a recording that is on its way goes with the next start.</summary>
    internal void End() => upload?.End();

    private bool HasRecording => upload is not null && box is { HasAny: true } && client.KeepsLast;

    private const string WithTheBox = " with the black box";

    /// <summary>Behind each turn of the kernel, with the moments its parts ended (<see cref="EnbTurnMarks"/>). A turn in which nothing is found and nothing is said makes nothing.</summary>
    internal void Turn(EnbTurnMarks marks, bool measured = true)
    {
        bool playing = client.IsPlaying, front = playing && client.IsInFront;
        int station = client.Station;
        // A world, a sector or a station that was entered loads for a while; the game that comes to the front again settles soon. The other changes of the player's are in the marks (EnbHostClient.SeeChanges).
        if (playing && (!_playing || station != _station)) _monitor.Hold(EnbTurnMarks.LengthOf(EnbOwnChange.Place), EnbOwnChange.Place);
        if (front && !_front) _monitor.Hold(EnbTurnMarks.LengthOf(EnbOwnChange.Front), EnbOwnChange.Front);
        (_playing, _front, _station) = (playing, front, station);
        _monitor.FrameRateCap = client.FrameRateCap;
        marks.Tell(_monitor, !playing ? "the world was not there, or it was loading" : !front ? "another window was in front" : !measured ? "it was not measured" : null);
        if (_monitor.TakeStop() is { } stop) client.Log(TextOf(in stop, marks.PartsOfStop));
        Answers();
        if (!client.CanSay) return;
        if (_lines.Count > 0)
        {
            foreach (string line in _lines) client.Say(line);
            _lines.Clear();
        }
        if (!_asked)
        {
            _asked = true;
            _waiting = Begin();
        }
        if (_recordedAt >= 0 && milliseconds() - _recordedAt >= 0)
        {
            _recordedAt = -1;
            Send(new EnbLagDetection(EnbLagKind.Manual, "a report sent from the game", utcNow()), unasked: false, _recordingToo && HasRecording);
        }
        if (_monitor.TakeDetection() is { } found) Found(found);
    }

    /// <summary>A picture of a second or more, for the log alone: how long, where the time went, and why it is not taken for lag.</summary>
    internal static string TextOf(in EnbLagStop stop, ReadOnlySpan<long> parts)
    {
        var text = new StringBuilder();
        float rest = stop.Total - stop.Input - stop.Queued - stop.Ticks - stop.Render;
        text.Append(CultureInfo.InvariantCulture, $"STOP: one picture took {stop.Total / 1000:0.0} s (input {stop.Input:0} ms, queue {stop.Queued:0} ms, ticks {stop.Ticks:0} ms, render {stop.Render:0} ms, rest {rest:0} ms); ");
        List<(double Milliseconds, EnbTurnParts.Part Part)> most = [];
        for (int i = 0; i < parts.Length; i++)
            if (parts[i] * 1000.0 / Stopwatch.Frequency is var spent and >= 10) most.Add((spent, (EnbTurnParts.Part)i));
        most.Sort(static (a, b) => b.Milliseconds.CompareTo(a.Milliseconds));
        foreach (var (spent, part) in most) text.Append(CultureInfo.InvariantCulture, $"{part} {spent:0} ms, ");
        return text.Append(stop.Excuse is null ? "nothing excuses it" : "excused: " + stop.Excuse).ToString();
    }

    // Apart from Turn, as Found is.
    private Task<(List<long> Sent, (string Path, string Hash, long Number)? Recording)> Begin()
    {
        string from = NameNow();
        return Task.Run(async () =>
        {
            var sent = await SendWaiting(from).ConfigureAwait(false);
            try { return (sent, upload?.Waiting(_numbers)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (sent, null); }
        });
    }

    // Apart from Turn, for its closure is made only here.
    private void Found(EnbLagDetection found)
    {
        client.Log("LAG: " + found.Kind + ", " + found.Summary);
        if (!client.WantsReports) return;
        if (client.SendsUnasked)
        {
            bool sends = client.SendsLastUnasked && HasRecording;
            Say("EnbNext noticed " + found.Summary + " and is sending a report to the developer" + (sends ? WithTheBox : "") + ".");
            TellOfTheBox();
            Send(found, unasked: true, sends);
            return;
        }
        var offer = (Found: found, Recording: HasRecording);
        _offered = offer;
        string with = offer.Recording ? WithTheBox : "";
        if (client.HasLinks) client.SayWithLink("EnbNext noticed " + found.Summary + ". Click here to send a report to the developer" + with + ".", () => SendOffered(offer));
        else Say("EnbNext noticed " + found.Summary + ". Type /report to send a report to the developer" + with + ".");
        if (with.Length > 0) Say(NextBlackBoxSaver.Holds);
        TellOfTheBox();
    }

    // Only what the player was told of goes: a box that he has turned on since then stays here.
    private void SendOffered((EnbLagDetection Found, bool Recording) offer)
    {
        if (_sending is not null) return;
        _offered = null;
        Send(offer.Found, unasked: false, offer.Recording && HasRecording);
    }

    /// <summary>"/report", or Help and "Send a report to the developer".</summary>
    internal void Ask()
    {
        if (_sending is not null || _recordedAt >= 0) Say("A report to the developer is already on its way.");
        else if (_offered is { } offered) SendOffered(offered);
        else
        {
            _recordedAt = milliseconds() + RecordMilliseconds;
            Say("Recording 30 seconds for a report to the developer. Keep playing as usual.");
            _recordingToo = HasRecording;
            TellOfTheBox();
            if (_recordingToo) Say("The black box goes with it. " + NextBlackBoxSaver.Holds);
        }
    }

    // It is off: he is told once that there is such a thing, so that a recording can go along the next time. Not when he wants to hear nothing of lag.
    private void TellOfTheBox()
    {
        if (_toldOfTheBox || box is null || upload is null || client.KeepsLast || !client.WantsReports) return;
        _toldOfTheBox = true;
        Say(NextBlackBoxSaver.IsOff);
    }

    private void Say(string text)
    {
        if (client.CanSay) client.Say(text);
        else if (_lines.Count < MostLines) _lines.Add(text);
    }

    private void Send(EnbLagDetection found, bool unasked, bool recording)
    {
        if (_sending is not null && unasked) return;
        try
        {
            var (summary, files, names) = client.Gather(_monitor, found, unasked);
            if (_sending is null) _sending = Task.Run(() => PackAndSend(summary, files, names, recording));
            else _keeping = Task.Run(() => PackAndKeep(summary, files, names, recording));    // the player asked for this one: it is not lost behind the other
        }
        catch (Exception e) { NotMade(e.ToString()); } // a report is a help: whatever fails here, the game goes on
    }

    private void NotMade(string why)
    {
        client.Log("LAG REPORT: could not be prepared: " + why);
        Say("The report could not be prepared.");
    }

    // What the threads have done, said here.
    private void Answers()
    {
        if (_sending is { IsCompleted: true } sending)
        {
            _sending = null;
            var sent = sending.Result;
            if (sent.Fault is { } fault) NotMade(fault);
            else if (sent.Number is long number)
            {
                client.Log("LAG REPORT: sent as report " + number.ToString(CultureInfo.InvariantCulture));
                Say("Report #" + number.ToString(CultureInfo.InvariantCulture) + " was sent to the developer. Thank you!");
                if (sent.Recording is { } recording && _uploading is null)
                {
                    Say("The black box follows in the background.");
                    Follow(recording.Path, recording.Hash, number, last: false);
                }
            }
            else Say(sent.Waits ? "The report could not be sent right now. EnbNext sends it the next time it starts." : "The report could not be sent.");
        }
        if (_keeping is { IsCompleted: true } keeping)
        {
            _keeping = null;
            var kept = keeping.Result;
            if (kept.Fault is { } fault) NotMade(fault);
            else Say(kept.Waits ? "Another report is on its way. EnbNext sends yours the next time it starts." : "The report could not be sent.");
        }
        if (_waiting is { IsCompleted: true } waiting)
        {
            _waiting = null;
            var (numbers, left) = waiting.Result;
            foreach (long number in numbers) Say("An earlier report was sent to the developer as report #" + number.ToString(CultureInfo.InvariantCulture) + ". Thank you!");
            if (left is { } one && _uploading is null) Follow(one.Path, one.Hash, one.Number, last: true);
        }
        if (_uploading is { IsCompleted: true } uploading)
        {
            _uploading = null;
            string of = "The black box of report #" + _uploads.Number.ToString(CultureInfo.InvariantCulture);
            if (uploading.IsFaulted) client.Log("LAG REPORT: the recording: " + uploading.Exception);
            Say(of + (uploading.IsFaulted ? " could not be sent." : uploading.Result switch
            {
                NextRecordingUpload.Result.Arrived => " was sent too. Thank you!",
                NextRecordingUpload.Result.Refused => " was not accepted.",
                _ => _uploads.Last ? " could not be sent." : " could not be sent right now. EnbNext tries again the next time it starts.",
            }));
        }
    }

    // The report has arrived; its recording takes minutes, and nothing waits for it.
    private void Follow(string path, string hash, long number, bool last)
    {
        _uploads = (number, last);
        _uploading = Task.Run(() => upload!.Send(path, hash, number, last));
    }

    private Sent PackAndKeep(JsonObject summary, List<(string Name, string Text)> files, List<string?> names, bool recording)
    {
        string? file = null;
        try
        {
            file = recording ? upload!.Make(box!) : null;
            byte[] package = EnbLagReport.Package(summary, files, names);
            bool kept = Keep(package);
            Settle(file, kept, package, null);
            return new(null, kept, null);
        }
        catch (Exception e) { return Broken(e, file); }
    }

    private async Task<Sent> PackAndSend(JsonObject summary, List<(string Name, string Text)> files, List<string?> names, bool recording)
    {
        string? file = null;
        try
        {
            file = recording ? upload!.Make(box!) : null; // at once: what it was about is in it, and more goes the longer this takes
            byte[] package = EnbLagReport.Package(summary, files, names);
            var (number, again) = await Upload(package).ConfigureAwait(false);
            bool kept = number is null && again && Keep(package);
            return new(number, kept, null, Settle(file, kept || number is not null, package, number));
        }
        catch (Exception e) { return Broken(e, file); }
    }

    // The recording waits with its report or follows it; without one it goes.
    private (string Path, string Hash)? Settle(string? file, bool stays, byte[] package, long? number)
    {
        if (file is null) return null;
        string hash = NextRecordingUpload.HashOf(package);
        if (stays) return upload!.Keep(file, hash, number) is { } path ? (path, hash) : null;
        NextRecordingUpload.Delete(file);
        return null;
    }

    private static Sent Broken(Exception fault, string? file)
    {
        if (file is not null) NextRecordingUpload.Delete(file);
        return new(null, false, fault.ToString());
    }

    /// <summary>Those of a session before, the oldest first. Several clients of one player start at once: each report is one client's while it is being sent (<see cref="Hold"/>), and the others leave it alone. One that the server will never take
    /// (<see cref="Upload"/>) has its number of tries in its name; the fifth time it is put aside ("aside-..."), where nothing looks for it any more. One that only did not get there waits on, two weeks at most, as everything here.</summary>
    private async Task<List<long>> SendWaiting(string from)
    {
        var sent = new List<long>();
        string[] over, waiting;
        try
        {
            if (!Directory.Exists(waitingFolder)) return sent;
            over = [.. Directory.GetFiles(waitingFolder, "aside-report-*.zip"), .. Directory.GetFiles(waitingFolder, "report-*.tmp")];
            waiting = [.. Directory.GetFiles(waitingFolder, "report-*.zip").Order(StringComparer.Ordinal)];
        }
        catch (Exception e) { return NotSent(e); }
        foreach (string path in over)
        {
            try { if (IsOver(path)) File.Delete(path); }
            catch (Exception e) { NotSent(e); }
        }
        foreach (string path in waiting)
        {
            if (string.CompareOrdinal(Path.GetFileName(path), from) >= 0) continue;     // of this session, when this thread comes late: it is for the next one
            try
            {
                using var file = Hold(path);
                if (file is null) continue;
                if (IsOver(path)) { File.Delete(path); continue; }
                byte[] package = new byte[file.Length];
                await file.ReadExactlyAsync(package).ConfigureAwait(false);
                var (number, again) = await Upload(package).ConfigureAwait(false);
                if (number is long one)
                {
                    File.Delete(path);
                    sent.Add(one);
                    _numbers[NextRecordingUpload.HashOf(package)] = one;
                }
                else if (!again) Refused(path);
            }
            catch (Exception e) { NotSent(e); } // whatever it is, the next one is sent, and the game goes on
        }
        return sent;

        List<long> NotSent(Exception e)
        {
            client.Log("LAG REPORT: one that waits could not be sent: " + e.GetType().Name);
            return sent;
        }
    }

    private bool IsOver(string path) => utcNow() - File.GetLastWriteTimeUtc(path) > OldestWaiting;

    // The report for this client alone until it lets go, also when the client dies. Null: another client has it, or has sent it. On Windows a file that is held can be taken away and renamed by who holds it when the sharing says so, and by nobody read; elsewhere
    // both always go, and only a file that is not shared at all is locked.
    private static FileStream? Hold(string path)
    {
        try
        {
            var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, OperatingSystem.IsWindows() ? FileShare.Delete : FileShare.None);
            if (File.Exists(path)) return file;
            file.Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }

    // report-20261224-100000-000.zip, then report-20261224-100000-000.try1.zip and on.
    private static void Refused(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path), folder = Path.GetDirectoryName(path)!;
        int at = name.IndexOf(".try", StringComparison.Ordinal), tries = 0;
        if (at >= 0)
        {
            _ = int.TryParse(name.AsSpan(at + 4), NumberStyles.None, CultureInfo.InvariantCulture, out tries);
            name = name[..at];
        }
        tries++;
        File.Move(path, Path.Combine(folder, tries >= MostTries ? "aside-" + name + ".zip" : name + ".try" + tries.ToString(CultureInfo.InvariantCulture) + ".zip"), overwrite: true);
    }

    /// <summary>The number the Forge gave it. Again false: it will never take it (4xx, but 408 and 429); true: it could not be reached, wants to be asked later, or has answered something nobody understands.</summary>
    private async Task<(long? Number, bool Again)> Upload(byte[] package)
    {
        try
        {
            using var content = new ByteArrayContent(package);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            using var response = await http.PostAsync(address, content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return (null, (int)response.StatusCode is 408 or 429 or >= 500);
            long? number = null;
            string answer = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            try { number = EnbLagReport.ReportNumber(answer); }
            catch (InvalidOperationException) { } // a number that is a text, null or a list
            return (number, number is null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException) { return (null, true); }
    }

    // Its time is in its name, so names are in the order of their time.
    private string NameNow(int later = 0) => "report-" + utcNow().AddMilliseconds(later).ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".zip";

    private bool Keep(byte[] package)
    {
        try
        {
            Directory.CreateDirectory(waitingFolder);
            string[] there = [.. Directory.GetFiles(waitingFolder, "report-*.zip").Order(StringComparer.Ordinal)];
            for (int i = 0; i <= there.Length - MostWaiting; i++)
            {
                using var file = Hold(there[i]);       // not one that is being sent
                if (file is not null) File.Delete(there[i]);
            }
            // Whole, or not there: another client may look just now. One that has kept its own in the same millisecond keeps the name.
            string made = Path.Combine(waitingFolder, "report-" + Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllBytes(made, package);
            for (int later = 0; ; later++)
            {
                try
                {
                    File.Move(made, Path.Combine(waitingFolder, NameNow(later)));
                    return true;
                }
                catch (IOException) when (later < 100) { }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
