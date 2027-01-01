using System.Globalization;
using System.Net;
using System.Text;

namespace EnbNext.App;

/// <summary>A file of one of the lists of Net-7: its path below the target, with "/", its CRC-32 and its length.</summary>
internal sealed record EnbUpdateFile(string Path, uint Crc, long Length)
{
    /// <summary>The list as LaunchNet7 reads it: a file a line, "./path", eight hexadecimal digits and the length, with a tab between. Null: something else. One line that is not so, or a path that leads out of the folder, and the whole list counts for nothing:
    /// who knows what else is wrong with it.</summary>
    internal static List<EnbUpdateFile>? Parse(byte[] text)
    {
        var files = new List<EnbUpdateFile>();
        var at = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in Encoding.Latin1.GetString(text).Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0) continue;
            string[] fields = line.Split('\t');
            if (fields.Length != 3 || Plain(fields[0]) is not { } path || fields[1].Length != 8 || !uint.TryParse(fields[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint crc)
                || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out long length)) return null;
            if (path.EndsWith("Thumbs.db", StringComparison.OrdinalIgnoreCase)) continue;
            // One that stands there twice: the launcher writes both, and the later one stays.
            if (at.TryAdd(path, files.Count)) files.Add(new(path, crc, length));
            else files[at[path]] = new(path, crc, length);
        }
        return files.Count > 0 ? files : null;
    }

    /// <summary>A page for a browser: nothing that the game needs.</summary>
    internal bool IsPage => Path.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) || Path.EndsWith(".html", StringComparison.OrdinalIgnoreCase);

    private static readonly string[] s_devices = ["CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$"];

    /// <summary>The path without "./"; null for one that Windows could take for another place than the one below the folder that it names.</summary>
    internal static string? Plain(string path)
    {
        if (path.StartsWith("./", StringComparison.Ordinal)) path = path[2..];
        foreach (string part in path.Split('/'))
        {
            if (part.Length == 0 || part.AsSpan().IndexOfAny("\\:*?\"<>|") >= 0 || part[^1] is '.' or ' ' || part[0] == ' ') return null; // ".." and "." end with a point
            foreach (char c in part) if (c < ' ') return null;
            string name = part.Split('.')[0].TrimEnd(' ');
            if (s_devices.Contains(name, StringComparer.OrdinalIgnoreCase) || name.Length == 4 && (name.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || name.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) && !char.IsAsciiLetter(name[3])) return null;
        }
        return path;
    }

    private static readonly uint[] s_table = Table();

    private static uint[] Table()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ c >> 1 : c >> 1;
            table[i] = c;
        }
        return table;
    }

    /// <summary>Begins and ends with all bits turned round; <paramref name="crc"/> is what came out for the bytes before.</summary>
    internal static uint CrcOf(ReadOnlySpan<byte> bytes, uint crc = 0)
    {
        crc = ~crc;
        foreach (byte b in bytes) crc = s_table[(byte)(crc ^ b)] ^ crc >> 8;
        return ~crc;
    }
}

/// <summary>What is asked of the server that LaunchNet7 asks. Nothing of the player goes there.</summary>
/// <param name="addresses">In the order they are tried; the first one that answers with a version stays for this start. <see cref="Addresses"/>; a server of their own in tests.</param>
/// <param name="answer">How long it may take until an answer begins, and between two pieces of one.</param>
internal sealed class EnbUpdateServer(Uri[] addresses, HttpMessageHandler handler, Func<TimeSpan> answer, Action<string> log) : IDisposable
{
    /// <summary>The one place of the choice: with a certificate that is right first; where the server does not answer so, or its certificate is wrong or old, as the launcher does. Refusing would make nothing safer, for the launcher fetches the same files over http,
    /// and the player would only stay with old ones.</summary>
    internal static readonly Uri[] Addresses = [new("https://patch.net-7.org/"), new("http://patch.net-7.org/")];

    private const int MostText = 4 << 20;
    // What something between may have put into a page.
    private const int MostAdded = 64 << 10;
    /// <summary>Ends the questions for the versions and the lists, and not the fetching of a file.</summary>
    internal CancellationToken Enough { get; set; }

    private readonly HttpClient _http = new(handler) { Timeout = Timeout.InfiniteTimeSpan };
    private Uri? _chosen;

    /// <summary>One that gives up on a computer that does not answer at all before the other address has no time left.</summary>
    internal static HttpMessageHandler Handler() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(4), UseCookies = false };

    public void Dispose() => _http.Dispose();

    /// <summary>The text of Version.txt as it came; null: no answer, or one that is no version.</summary>
    internal byte[]? Version(string list, CancellationToken stop)
    {
        foreach (var address in _chosen is { } chosen ? [chosen] : addresses)
            try
            {
                byte[] text = Text(address, list + "/Version.txt", stop);
                if (!IsVersion(text)) throw new HttpRequestException("What it answers is no version.");
                if (_chosen is null) log($"Updates: the server is asked over {address.Scheme}.");
                _chosen = address;
                return text;
            }
            catch (Exception ex) when (IsOfTheLine(ex, stop)) { log($"Updates: {address.Scheme} gives no version of {list}: {Why(ex)}"); }
        return null;
    }

    // Any page of a hotel's network is an answer too.
    private static bool IsVersion(byte[] text)
    {
        if (text.Length is 0 or > 32) return false;
        foreach (byte b in text.AsSpan().TrimEnd("\r\n "u8)) if (!char.IsAsciiLetterOrDigit((char)b) && b is not ((byte)'.' or (byte)'-' or (byte)'_')) return false;
        return char.IsAsciiLetterOrDigit((char)text[0]);
    }

    /// <summary>The list as it came, with what it says; null: no answer, or one that is no list.</summary>
    internal (byte[] Text, List<EnbUpdateFile> Files)? Files(string list, CancellationToken stop)
    {
        try
        {
            byte[] text = Text(_chosen!, list + "/Files.txt", stop);
            if (EnbUpdateFile.Parse(text) is { } files) return (text, files);
            log($"Updates: what the server answers for the files of {list} is no list.");
        }
        catch (Exception ex) when (IsOfTheLine(ex, stop)) { log($"Updates: the list of the files of {list} did not come: {Why(ex)}"); }
        return null;
    }

    private byte[] Text(Uri address, string path, CancellationToken stop)
    {
        using var ends = CancellationTokenSource.CreateLinkedTokenSource(stop, Enough);
        using var got = new MemoryStream();
        Get(new Uri(address, path), ends.Token, (bytes, count) =>
        {
            if (got.Length + count > MostText) throw new HttpRequestException("The answer is too long.");
            got.Write(bytes, 0, count);
        });
        return got.ToArray();
    }

    /// <summary>One file into <paramref name="into"/>, no byte more than the list says. Null: it is there, whole; else why not, and whether the server has answered: another file than its list says, or none.</summary>
    /// <param name="came">Hears of each piece.</param>
    internal (string Why, bool IsWrong)? Fetch(string list, EnbUpdateFile file, Stream into, Action<int> came, CancellationToken stop)
    {
        long length = 0;
        uint crc = 0;
        // A page is held until all of it is there.
        MemoryStream? page = null;
        try
        {
            Get(new Uri(_chosen!, list + "/Files/" + string.Join('/', file.Path.Split('/').Select(Uri.EscapeDataString))), stop, (bytes, count) =>
            {
                if ((length += count) > file.Length + (page is null ? 0 : MostAdded)) throw new WrongFile("It is longer than the list says.");
                (page ?? into).Write(bytes, 0, count);
                if (page is null) crc = EnbUpdateFile.CrcOf(bytes.AsSpan(0, count), crc);
                came(count);
            }, said =>
            {
                if (file.IsPage && file.Length < MostText && "text/html".Equals(said.Content.Headers.ContentType?.MediaType, StringComparison.OrdinalIgnoreCase)) page = new();
            });
        }
        catch (WrongFile ex) { return (ex.Message, true); }
        catch (Exception ex) when (IsOfTheLine(ex, stop)) { return (Why(ex), ex is HttpRequestException { StatusCode: HttpStatusCode.NotFound or HttpStatusCode.Gone }); }

        if (page is not null)
        {
            var bytes = page.GetBuffer().AsMemory(0, (int)length);
            int added = (int)(length - file.Length);
            crc = EnbUpdateFile.CrcOf(bytes.Span);
            if (added == 0 && crc == file.Crc) into.Write(bytes.Span);
            // A proxy before the server puts a script of its own into every page that goes through it: right before the end of the body, or behind all of it where there is no such end. What is too much there is left out; whether the rest is the file, the checksum says.
            if (added > 0)
                foreach (int end in new[] { Encoding.Latin1.GetString(bytes.Span).LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase), bytes.Length })
                {
                    if (end < added || EnbUpdateFile.CrcOf(bytes.Span[end..], EnbUpdateFile.CrcOf(bytes.Span[..(end - added)])) != file.Crc) continue;
                    into.Write(bytes.Span[..(end - added)]);
                    into.Write(bytes.Span[end..]);
                    log($"Updates: {file.Path}: something between has put {added} bytes into it; without them it is as in the list.");
                    return null;
                }
        }

        return length != file.Length ? ($"It is {(length > file.Length ? "longer" : "shorter")} than the list says.", true) : crc != file.Crc ? ("Its checksum is another one than the list says.", true) : null;
    }

    private sealed class WrongFile(string why) : Exception(why);

    // Each wait has the limit anew: a slow line may take as long as it needs, one that stands still may not.
    private void Get(Uri uri, CancellationToken stop, Action<byte[], int> take, Action<HttpResponseMessage>? begins = null)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(answer());
        using var asked = new HttpRequestMessage(HttpMethod.Get, uri);
        using var said = _http.Send(asked, HttpCompletionOption.ResponseHeadersRead, limit.Token);
        if (said.StatusCode != HttpStatusCode.OK) throw new HttpRequestException($"The server says {(int)said.StatusCode}.", null, said.StatusCode);
        begins?.Invoke(said);
        using var body = said.Content.ReadAsStream(limit.Token);
        var bytes = new byte[1 << 16];
        while (true)
        {
            limit.CancelAfter(answer());
            int count = body.ReadAsync(bytes, limit.Token).AsTask().GetAwaiter().GetResult();
            if (count == 0) return;
            take(bytes, count);
        }
    }

    // The end of the client is no fault of the line. What the disk says while a file is written goes to the caller: it is an IOException too, but not one of HttpIOException's, and none that a socket has caused (a connection that is broken off in the middle of a file).
    private static bool IsOfTheLine(Exception ex, CancellationToken stop) =>
        !stop.IsCancellationRequested && (ex is HttpRequestException or HttpIOException or OperationCanceledException or System.Net.Sockets.SocketException or IOException { InnerException: System.Net.Sockets.SocketException } or System.Security.Authentication.AuthenticationException);

    private static string Why(Exception ex) => ex is OperationCanceledException ? "The server does not answer." : ex.InnerException?.Message ?? ex.Message;
}
