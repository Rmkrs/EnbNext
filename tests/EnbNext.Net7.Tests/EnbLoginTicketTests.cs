using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>0076A7B0; AuthLogin.dll 10003930: how the name and the password are written into the question for a ticket, and how the answer is read. The question itself, against a server: <see cref="EnbSecureTicketTests"/>. Every name, password and ticket is made
/// up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLoginTicketTests
{
    private static string Of(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);

    [Fact]
    public void Every_letter_goes_out_as_EnbNext_has_always_sent_it()
    {
        for (int i = 1; i < 256; i++)
        {
            byte[] letter = [(byte)'a', (byte)i, (byte)'z'];
            byte[] all = new byte[EnbSecureTicketFetch.EscapedLength(letter)];
            EnbSecureTicketFetch.WriteEscaped(letter, all);
            string expected = " !\"#$%&*+,/:;<=>?@[\\]^`{|}~".Contains((char)i) ? $"a%{i:X2}z" : $"a{(char)i}z";     // no others, though a browser would write more of them so
            Assert.Equal(expected, Encoding.Latin1.GetString(all));
        }
    }

    [Theory]
    [InlineData("Valid=FALSE\n", "Your login name or password was not accepted. Please check them and try again.")]
    [InlineData("Valid=FALSE\nreasoncode=INV-100\nreasontext=Not this one.\n", "Not this one.")]
    [InlineData("Valid=true\nTicket=not-to-be-used\n", "Your login name or password was not accepted. Please check them and try again.")]
    [InlineData("", "INV-302")]
    [InlineData("\0\u0001\u0002<html>nothing of it</html>", "INV-302")]
    [InlineData("Valid=TRUE\n", "INV-302")]
    public void An_answer_without_a_ticket_says_why(string answer, string said)
    {
        var (ticket, why) = (new byte[0x101], new byte[0x200]);
        Assert.False(EnbTicketAnswer.Read(Encoding.Latin1.GetBytes(answer), ticket, why));
        Assert.Equal("", Of(ticket));
        if (said.StartsWith("INV")) Assert.EndsWith($"({said})", Of(why));
        else Assert.Equal(said, Of(why));
    }

    [Fact]
    public void An_answer_is_read_as_EnbNext_has_always_read_it()
    {
        string[] keys = ["Valid", "Ticket", "reasontext", "valid", "Ticket ", "#Valid", "x"];
        string[] ends = ["\n", "\r\n", "\n\n", " \t\r\n", "\r"];
        char[] separators = ['=', ' ', '\t', ',', ';'];
        var random = new Random(1);
        for (int i = 0; i < 20000; i++)
        {
            var text = new StringBuilder();
            for (int n = random.Next(6); n > 0; n--)
                text.Append(" \t"[..random.Next(3)]).Append(keys[random.Next(keys.Length)]).Append(separators[random.Next(5)]).Append(new[] { "TRUE", "a b", "=c", "", "d,e\tf", " g " }[random.Next(6)]).Append(ends[random.Next(ends.Length)]);
            byte[] body = Encoding.Latin1.GetBytes(text.ToString());
            // A line for each value, trimmed; one with # says nothing. The name ends at the first '=', without one at the first space, then tab, then comma; the first of a name counts.
            var expected = new Dictionary<string, string>();
            foreach (string line in text.ToString().Split('\n').Select(static line => line.Trim(' ', '\r', '\t')))
            {
                int end = "= \t,".Select(c => line.IndexOf(c)).FirstOrDefault(static at => at >= 0, -1);
                if (end >= 0 && line[0] != '#') expected.TryAdd(line[..end].Trim(' ', '\r', '\t'), line[(end + 1)..].Trim(' ', '\r', '\t'));
            }

            foreach (string key in (string[])["Valid", "Ticket", "reasontext"])
            {
                Assert.Equal(expected.ContainsKey(key), EnbTicketAnswer.TryGet(body, Encoding.Latin1.GetBytes(key), out var value));
                Assert.Equal(expected.GetValueOrDefault(key, ""), Encoding.Latin1.GetString(value));
            }
        }
    }

    [Theory]
    [InlineData(0x100, 0x100, false)]
    [InlineData(0x101, 0x100, true)]
    [InlineData(0x900, 0x100, true)]
    public void A_ticket_has_at_most_256_letters(int given, int kept, bool reported)
    {
        var (ticket, why, said) = (new byte[0x101], new byte[0x200], new List<string>());
        var before = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => said.Add($"{line:X}");
        try { Assert.True(EnbTicketAnswer.Read(Encoding.Latin1.GetBytes("Valid=TRUE\nTicket=" + new string('t', given)), ticket, why)); }
        finally { EnbRetailReport.DiagnosticManager = before; }
        Assert.Equal(new string('t', kept), Of(ticket));
        Assert.Equal(reported ? ["47F"] : [], said);
        Assert.True(EnbTicketAnswer.Read("Valid=TRUE\nTicket=ab\0cd"u8, ticket, why));
        Assert.Equal("ab", Of(ticket));
        Assert.False(EnbTicketAnswer.Read(Encoding.Latin1.GetBytes("Valid=FALSE\nreasontext=" + new string('w', 0x900)), ticket, why));
        Assert.Equal(new string('w', 0x1FF), Of(why));
    }
}
