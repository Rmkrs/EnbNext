using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>What became of a ticket that was asked for.</summary>
public enum EnbTicketState
{
    Waits,
    Given,
    Refused,
}

/// <summary>Who fetches the ticket of the login (0076A7B0): the one place that knows how the server is asked. A name and a password go in, a ticket or a refusal comes out; the game's thread never waits for the network.</summary>
public unsafe interface IEnbTicketSource
{
    /// <summary>Asks for a ticket. The two C texts are copied before it returns; the copies are cleared. What was asked before is forgotten.</summary>
    void Ask(byte* name, byte* password);
    /// <summary>What has become of it. Given: the ticket, a C text of at most 0x100 letters; refused: why, as a C text. It is told once, and nothing of it is kept.</summary>
    EnbTicketState Take(Span<byte> ticket, Span<byte> why);
    /// <summary>The answer is not wanted any more.</summary>
    void Forget();
}

/// <summary>There is no server to ask, and why, for the player.</summary>
internal sealed class EnbServerRefusedException(string why) : Exception(why);

/// <summary>What the server's answer to the question for a ticket says (<see cref="EnbSecureTicketFetch"/>), and what the player reads when it says none.</summary>
internal static class EnbTicketAnswer
{
    /// <summary>The server cannot be reached, or does not answer. Next's own words for 10014630 of AuthLogin.dll, which names EA.com.</summary>
    internal static ReadOnlySpan<byte> NotThere => "Unable to reach the server. Please check your connection and try again shortly. (INV-300)\0"u8;
    /// <summary>100142B0: an answer that is none.</summary>
    internal static ReadOnlySpan<byte> Senseless => "The game has experienced an internal error. Please try again or click on \"Help\" for information on how to resolve this problem. (INV-302)\0"u8;
    /// <summary>EnbNext's own, for a refusal without a reason; retail shows nothing then.</summary>
    internal static ReadOnlySpan<byte> NotAccepted => "Your login name or password was not accepted. Please check them and try again.\0"u8;

    /// <summary>What the answer says: "Valid=TRUE" and "Ticket=..." is one. A ticket ends at its first 0; one of more than 0x100 letters is reported (line 0x47F) and cut, as in 0076A7B0.</summary>
    internal static bool Read(ReadOnlySpan<byte> answer, Span<byte> ticket, Span<byte> why)
    {
        ticket.Clear();
        why.Clear();
        if (!TryGet(answer, "Valid"u8, out var valid))
        {
            EnbSecretBytes.Copy(Senseless, why);
            return false;
        }
        if (!EnbSecretBytes.Same(valid, "TRUE"u8))
        {
            TryGet(answer, "reasontext"u8, out var reason);
            reason = Cut(reason);
            if (reason.IsEmpty) EnbSecretBytes.Copy(NotAccepted, why);
            else EnbSecretBytes.Copy(reason[..Math.Min(reason.Length, why.Length - 1)], why);
            return false;
        }
        TryGet(answer, "Ticket"u8, out var given);
        given = Cut(given);
        if (given.IsEmpty) // retail goes on with an empty one, which no server answers
        {
            EnbSecretBytes.Copy(Senseless, why);
            return false;
        }
        if (given.Length > ticket.Length - 1)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B9BFE0, 0x00B9BA44, 0x47F);
            given = given[..(ticket.Length - 1)];
        }
        EnbSecretBytes.Copy(given, ticket);
        return true;

        static ReadOnlySpan<byte> Cut(ReadOnlySpan<byte> text)
        {
            int end = EnbSecretBytes.IndexOf(text, 0);
            return end < 0 ? text : text[..end];
        }
    }

    /// <summary>10003930 of AuthLogin.dll: a line for each value, the first one of a name counts, the name's end is the first '=' of the line, else its first space, tab
    /// or comma; a line that begins with '#' is none.</summary>
    internal static bool TryGet(ReadOnlySpan<byte> answer, ReadOnlySpan<byte> name, out ReadOnlySpan<byte> value)
    {
        while (!answer.IsEmpty)
        {
            int end = EnbSecretBytes.IndexOf(answer, (byte)'\n');
            var line = (end < 0 ? answer : answer[..end]).Trim(" \r\t\n"u8);
            answer = end < 0 ? default : answer[(end + 1)..];
            if (line.IsEmpty || line[0] == (byte)'#') continue;
            int at = EnbSecretBytes.IndexOf(line, (byte)'=');
            if (at < 0) at = EnbSecretBytes.IndexOf(line, (byte)' ');
            if (at < 0) at = EnbSecretBytes.IndexOf(line, (byte)'\t');
            if (at < 0) at = EnbSecretBytes.IndexOf(line, (byte)',');
            if (at < 0 || !EnbSecretBytes.Same(line[..at].Trim(" \r\t\n"u8), name)) continue;
            value = line[(at + 1)..].Trim(" \r\t\n"u8);
            return true;
        }
        value = default;
        return false;
    }
}
