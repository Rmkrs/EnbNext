using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace EnbNext.Setup;

/// <summary>Something that can happen on a PC, by its kind.</summary>
internal sealed class SetupException(SetupFault fault, string why, Exception? inner = null) : Exception(why, inner)
{
    public SetupFault Fault => fault;
    /// <summary>The name of the file that is not right.</summary>
    public string? File { get; init; }
}

/// <summary>A file from the net whose length and SHA-256 are known before. What has come so far stays beside it (.part) and is gone on with, when the server does that; whether it was the same file shows at the end, by the checksum.</summary>
internal sealed class Download(HttpClient http, TimeSpan answer, TimeSpan again, Action<string> log)
{
    // In a row in which nothing more came: of a line that has brought something already, and of one that has not.
    private const int Tries = 10, AtFirst = 4;
    private const string Part = ".part";

    /// <param name="progress">The work, what is done of it, and whether the server goes on with a part.</param>
    /// <exception cref="SetupException"><see cref="SetupFault.OtherFile"/>: the server has another file, which is not kept.</exception>
    public async Task FetchAsync(Uri address, string target, long length, string sha256, Action<SetupWork, long, bool> progress, CancellationToken stop)
    {
        if (IsThere(target, length) && await HashAsync(target, progress, stop).ConfigureAwait(false) == sha256) return;
        string part = target + Part;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string? before = null;
        while (true)
        {
            bool isOld = File.Exists(part); // what another day has left may be of another file
            await GetAsync(address, part, length, progress, stop).ConfigureAwait(false);
            string hash = await HashAsync(part, progress, stop).ConfigureAwait(false);
            if (hash == sha256)
            {
                File.Move(part, target, true);
                return;
            }

            File.Delete(part);
            log($"{Path.GetFileName(target)}: the checksum is {hash}, and {sha256} is expected.");
            // The same twice is what the server has; two different ones came wrong over the line.
            if (before is not null) throw new SetupException(hash == before ? SetupFault.OtherFile : SetupFault.Damaged, "What came does not have the right checksum.");
            if (!isOld) before = hash;
        }
    }

    /// <summary>What is still to come of a file, with what was kept of it taken off.</summary>
    public static long Rest(string target, long length) => File.Exists(target) ? 0 : Math.Max(0, length - LengthOf(target + Part));

    private static long LengthOf(string path) => new FileInfo(path) is { Exists: true } file ? file.Length : 0;

    private static bool IsThere(string path, long length) => new FileInfo(path) is { Exists: true } file && file.Length == length;

    private async Task GetAsync(Uri address, string part, long length, Action<SetupWork, long, bool> progress, CancellationToken stop)
    {
        long began = LengthOf(part), best = began;
        for (int i = 0; ; i++)
            try
            {
                await GetOnceAsync(address, part, length, progress, stop).ConfigureAwait(false);
                return;
            }
            catch (Exception fault) when (!stop.IsCancellationRequested && IsOfTheLine(fault))
            {
                log($"{address.Host}: {fault.GetType().Name}: {fault.Message}");
                if (LengthOf(part) is var has && has > best) (best, i) = (has, 0);
                if (i + 1 >= (best > began ? Tries : AtFirst)) throw new SetupException(SetupFault.Line, "The server does not answer.", fault);
                await Task.Delay(again * Math.Min(i + 1, 5), stop).ConfigureAwait(false);
            }
    }

    private async Task GetOnceAsync(Uri address, string part, long length, Action<SetupWork, long, bool> progress, CancellationToken stop)
    {
        long has = LengthOf(part);
        if (has == length) return;
        if (has > length) (has, _) = (0, Delete(part));
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(answer);
        using var asks = new HttpRequestMessage(HttpMethod.Get, address);
        if (has > 0) asks.Headers.Range = new RangeHeaderValue(has, null);
        using var says = await http.SendAsync(asks, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
        bool goesOn = says.StatusCode == HttpStatusCode.PartialContent && says.Content.Headers.ContentRange is { From: { } from } && from == has;
        if (!goesOn && says.StatusCode != HttpStatusCode.OK)
        {
            if (has > 0 && says.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable) Delete(part);
            throw new HttpRequestException($"The server says {(int)says.StatusCode}.");
        }

        long? all = goesOn ? says.Content.Headers.ContentRange!.Length : says.Content.Headers.ContentLength;
        if (all is { } said && said != length)
        {
            Delete(part);
            throw new SetupException(SetupFault.OtherFile, $"The server has a file of {said} bytes, and {length} are expected.");
        }

        bool keeps = goesOn || says.Headers.AcceptRanges.Contains("bytes");
        if (!goesOn) has = 0;
        await using var into = new FileStream(part, goesOn ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20);
        await using var body = await says.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
        byte[] bytes = new byte[1 << 17];
        while (true)
        {
            progress(SetupWork.Downloading, has, keeps);
            limit.CancelAfter(answer);
            int read = await body.ReadAsync(bytes, limit.Token).ConfigureAwait(false);
            if (read == 0) break;
            if ((has += read) > length)
            {
                into.Close();
                Delete(part);
                throw new SetupException(SetupFault.OtherFile, "The server sends more than is expected.");
            }

            await into.WriteAsync(bytes.AsMemory(0, read), stop).ConfigureAwait(false);
        }

        if (has < length) throw new HttpRequestException("The line broke off.");
    }

    private static bool Delete(string path)
    {
        File.Delete(path);
        return true;
    }

    public static async Task<string> HashAsync(string path, Action<SetupWork, long, bool> progress, CancellationToken stop)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, true);
        byte[] bytes = new byte[1 << 20];
        long done = 0;
        for (int read; (read = await file.ReadAsync(bytes, stop).ConfigureAwait(false)) > 0;)
        {
            hash.AppendData(bytes, 0, read);
            progress(SetupWork.Checking, done += read, false);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>What the disk says is an IOException too, and none of the line.</summary>
    public static bool IsOfTheLine(Exception fault) => fault is HttpRequestException or HttpIOException or OperationCanceledException or IOException { InnerException: System.Net.Sockets.SocketException };
}

/// <param name="Version">Without the "v" of the tag.</param>
/// <param name="Sha256">As GitHub has reckoned it when the file was put there.</param>
internal sealed record NextRelease(string Version, string Name, Uri Address, long Length, string Sha256)
{
    /// <summary>The newest release that is no trial, with its package for Windows.</summary>
    public static async Task<NextRelease> AskAsync(HttpClient http, Uri address, TimeSpan answer, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(answer);
        using var asks = new HttpRequestMessage(HttpMethod.Get, address);
        asks.Headers.UserAgent.ParseAdd("EnbNext");
        asks.Headers.Accept.ParseAdd("application/vnd.github+json");
        try
        {
            using var says = await http.SendAsync(asks, limit.Token).ConfigureAwait(false);
            if (says.StatusCode != HttpStatusCode.OK) throw new HttpRequestException($"The server says {(int)says.StatusCode}.");
            return Parse(await says.Content.ReadAsStringAsync(limit.Token).ConfigureAwait(false));
        }
        catch (Exception fault) when (!stop.IsCancellationRequested && Download.IsOfTheLine(fault)) { throw new SetupException(SetupFault.Line, "The releases could not be asked for.", fault); }
    }

    internal static NextRelease Parse(string json)
    {
        try
        {
            using var all = JsonDocument.Parse(json);
            string version = all.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v');
            foreach (var asset in all.RootElement.GetProperty("assets").EnumerateArray())
            {
                string name = asset.GetProperty("name").GetString()!;
                if (!name.EndsWith("-win-x64.zip", StringComparison.OrdinalIgnoreCase) || name.AsSpan().IndexOfAny("/\\:") >= 0) continue;
                string digest = asset.GetProperty("digest").GetString()!;
                var address = new Uri(asset.GetProperty("browser_download_url").GetString()!);
                if (!digest.StartsWith("sha256:", StringComparison.Ordinal) || digest.Length != 71 || address.Scheme != Uri.UriSchemeHttps) break;
                return new(version, name, address, asset.GetProperty("size").GetInt64(), digest[7..].ToLowerInvariant());
            }
        }
        catch (Exception fault) when (fault is JsonException or KeyNotFoundException or InvalidOperationException or NullReferenceException or UriFormatException or FormatException) { throw new SetupException(SetupFault.Other, "The answer about the releases could not be read.", fault); }
        throw new SetupException(SetupFault.Other, "The newest release has no package for Windows with a checksum.");
    }

    /// <summary>Another number, not only a newer one: the release that counts is the one that is offered.</summary>
    public static bool IsOther(string? here, string offered) => here is not null && !string.Equals(here, offered, StringComparison.OrdinalIgnoreCase);
}
