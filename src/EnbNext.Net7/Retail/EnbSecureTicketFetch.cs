using System.Buffers;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using EnbNext.Net7.Transport;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

/// <summary>The ticket as retail's client gets it (AuthLogin.dll 10002100, 10008120): one question over TLS to the port 443 of the server, "GET /AuthLogin?username=...", and its answer (<see cref="EnbTicketAnswer"/>).
/// Name, password and ticket cannot be read on their way. <para>Not as in the dll: the certificate must be good in every way (the dll takes one of another name or one that has run out), a server that sends the question
/// elsewhere is not followed, and there is a limit of twenty seconds for everything (the dll has none, and the client would stand still for good). When this way fails the player is told; there is no way that is not
/// encrypted.</para> <para>The address has the password in it: it is written into a block outside the GC heap and nowhere else.</para></summary>
internal sealed class EnbSecureTicketFetch(string host, int port = EnbSecureTicketFetch.Port) : EnbTicketErrands
{
    public const int Port = 443;
    private const int AnswerBytes = 0x4000;

    /// <summary>The server has an answer, but not one to this question. Next's own words for 10014470 of AuthLogin.dll, which names EA.com.</summary>
    internal static ReadOnlySpan<byte> OtherStatus => "The login server is not available at the moment. Please try again later. (INV-301)\0"u8;
    /// <summary>EnbNext's own: nothing was sent.</summary>
    internal static ReadOnlySpan<byte> NotTrusted => "The login server could not prove that it is the right one: Windows does not accept its certificate, or it has shown none. Your name and password were NOT sent.\0"u8;

    /// <summary>How long everything may take, in ms.</summary>
    internal int Time = 20000;
    /// <summary>For tests, whose server has a certificate that no Windows knows. Nothing in the product sets it (held by a test).</summary>
    internal Action<SslClientAuthenticationOptions>? TrustForTests;

    protected override bool Fetch(Errand errand)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(errand.Forgets);
        limit.CancelAfter(Time);
        IPAddress address = Net7AddressResolver.ResolveIpv4Async(host, limit.Token).WaitAsync(limit.Token).GetAwaiter().GetResult();
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        // At the limit, and when the errand is forgotten, the socket goes, and with it whatever waits for it.
        using var end = limit.Token.Register(static s => ((Socket)s!).Dispose(), socket);
        var question = EnbNativeBlock.TryMake(QuestionLength(errand)) ?? throw new IOException();
        var answer = EnbNativeBlock.TryMake(AnswerBytes);
        try
        {
            if (answer is null) throw new IOException();
            socket.Connect(new IPEndPoint(address, port));
            int count;
            using (var line = new SslStream(new Wire(socket)))
            {
                var how = new SslClientAuthenticationOptions { TargetHost = host };
                TrustForTests?.Invoke(how);
                line.AuthenticateAsClientAsync(how, limit.Token).GetAwaiter().GetResult();
                WriteQuestion(errand, question.GetSpan());
                line.WriteAsync(question.Memory, limit.Token).AsTask().GetAwaiter().GetResult();
                question.GetSpan().Clear();
                errand.Password.Clear();
                count = ReadAnswer(line, answer.Memory, limit.Token);
            }
            return Understand(answer.GetSpan()[..count], errand);
        }
        catch (AuthenticationException)
        {
            EnbSecretBytes.Copy(NotTrusted, errand.Why);
            return false;
        }
        finally
        {
            Free(question);
            Free(answer);
            ClearLentBuffers();
        }

        static void Free(EnbNativeBlock? block)
        {
            block?.GetSpan().Clear();
            block?.Free();
        }
    }

    // ---- the question ----

    // 2184 is what the client gives the dll (00B9B9CC); "AuthLogin" is the name the dll asks under. WinINet's own header lines are not known from the dll; these are the ones a server needs.
    private static ReadOnlySpan<byte> Name => "GET /AuthLogin?username="u8;
    private static ReadOnlySpan<byte> Password => "&password="u8;
    private static ReadOnlySpan<byte> Service => "&serviceID=2184&version=2.5 HTTP/1.0\r\nUser-Agent: AuthLogin\r\nConnection: close\r\nHost: "u8;
    private static ReadOnlySpan<byte> End => "\r\n\r\n"u8;

    private int QuestionLength(Errand errand)
        => Name.Length + EscapedLength(errand.Name) + (errand.Password.IsEmpty ? 0 : Password.Length + EscapedLength(errand.Password)) + Service.Length + host.Length + End.Length;

    private void WriteQuestion(Errand errand, Span<byte> to)
    {
        Put(Name, ref to);
        PutEscaped(errand.Name, ref to);
        if (!errand.Password.IsEmpty)
        {
            Put(Password, ref to);
            PutEscaped(errand.Password, ref to);
        }
        Put(Service, ref to);
        System.Text.Encoding.Latin1.GetBytes(host, to);
        to = to[host.Length..];
        Put(End, ref to);

        static void Put(ReadOnlySpan<byte> text, ref Span<byte> to)
        {
            EnbSecretBytes.Copy(text, to);
            to = to[text.Length..];
        }

        static void PutEscaped(ReadOnlySpan<byte> text, ref Span<byte> to)
        {
            WriteEscaped(text, to);
            to = to[EscapedLength(text)..];
        }
    }

    /// <summary>What AuthLogin.dll writes as % and two digits.</summary>
    private static ReadOnlySpan<byte> Escaped => " !\"#$%&*+,/:;<=>?@[\\]^`{|}~"u8;

    /// <summary>How long a text is with its %-signs.</summary>
    internal static int EscapedLength(ReadOnlySpan<byte> value)
    {
        int length = value.Length;
        foreach (byte b in value)
            if (Escaped.Contains(b)) length += 2;
        return length;
    }

    /// <summary>The text with its %-signs, straight into its place.</summary>
    internal static void WriteEscaped(ReadOnlySpan<byte> value, Span<byte> encoded)
    {
        int at = 0;
        foreach (byte b in value)
        {
            if (!Escaped.Contains(b))
            {
                encoded[at++] = b;
                continue;
            }
            encoded[at++] = (byte)'%';
            encoded[at++] = "0123456789ABCDEF"u8[b >> 4];
            encoded[at++] = "0123456789ABCDEF"u8[b & 0xF];
        }
    }

    // ---- the answer ----

    // To the length the server has said, else to its end. One that is longer than the block is none.
    private static int ReadAnswer(SslStream line, Memory<byte> answer, CancellationToken limit)
    {
        int count = 0;
        while (count < answer.Length)
        {
            int got = line.ReadAsync(answer[count..], limit).AsTask().GetAwaiter().GetResult();
            count += got;
            bool whole = Split(answer.Span[..count], out var head, out var body) && LengthOf(head) is >= 0 and var length && body.Length >= length;
            if (whole || got == 0) return count;
        }
        throw new IOException();
    }

    private static bool Split(ReadOnlySpan<byte> answer, out ReadOnlySpan<byte> head, out ReadOnlySpan<byte> body)
    {
        int at = 0; // one letter at a time (EnbSecretBytes): the ticket is in it
        while (at + 4 <= answer.Length && !EnbSecretBytes.Same(answer.Slice(at, 4), "\r\n\r\n"u8)) at++;
        if (at + 4 > answer.Length) at = -1;
        head = at < 0 ? default : answer[..at];
        body = at < 0 ? default : answer[(at + 4)..];
        return at >= 0;
    }

    /// <summary>"Content-Length"; -1 without one.</summary>
    private static int LengthOf(ReadOnlySpan<byte> head)
    {
        while (head.IndexOf("\r\n"u8) is >= 0 and var end)
        {
            head = head[(end + 2)..];
            var line = head.IndexOf("\r\n"u8) is >= 0 and var next ? head[..next] : head;
            int colon = line.IndexOf((byte)':');
            if (colon < 0 || !System.Text.Ascii.EqualsIgnoreCase(line[..colon], "Content-Length"u8)) continue;
            return int.TryParse(line[(colon + 1)..].Trim((byte)' '), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int length) ? length : -1;
        }
        return -1;
    }

    /// <summary>10008120 behind the answer: a status of 200 to 299, then the lines. By half: as when the server goes.</summary>
    private static bool Understand(ReadOnlySpan<byte> answer, Errand errand)
    {
        if (!Split(answer, out var head, out var body) || LengthOf(head) > body.Length)
        {
            EnbSecretBytes.Copy(EnbTicketAnswer.NotThere, errand.Why);
            return false;
        }
        // "HTTP/1.1 200 OK"
        if (head.Length < 12 || !EnbSecretBytes.Same(head[..7], "HTTP/1."u8))
        {
            EnbSecretBytes.Copy(EnbTicketAnswer.Senseless, errand.Why);
            return false;
        }
        if (head[9] != (byte)'2')
        {
            EnbSecretBytes.Copy(OtherStatus, errand.Why);
            return false;
        }
        return EnbTicketAnswer.Read(LengthOf(head) is >= 0 and var length ? body[..length] : body, errand.Ticket, errand.Why);
    }

    // SslStream deciphers in arrays it borrows and gives back as they are: the answer with the ticket would stay in one. What it has given back on this thread is what this thread is lent next.
    private static void ClearLentBuffers()
    {
        for (int size = 0x1000; size <= 0x10000; size *= 2)
        {
            byte[] first = ArrayPool<byte>.Shared.Rent(size), second = ArrayPool<byte>.Shared.Rent(size);
            ArrayPool<byte>.Shared.Return(first, clearArray: true);
            ArrayPool<byte>.Shared.Return(second, clearArray: true);
        }
    }

    /// <summary>The socket as SslStream wants it. Every call waits here, so all of it stays on the errand's thread.</summary>
    private sealed class Wire(Socket socket) : Stream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> to, CancellationToken cancellationToken = default) => new(socket.Receive(to.Span));

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> from, CancellationToken cancellationToken = default)
        {
            Write(from.Span);
            return default;
        }

        public override int Read(Span<byte> to) => socket.Receive(to);
        public override int Read(byte[] buffer, int offset, int count) => socket.Receive(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> from)
        {
            while (!from.IsEmpty) from = from[socket.Send(from)..];
        }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public override void Flush() { }
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
