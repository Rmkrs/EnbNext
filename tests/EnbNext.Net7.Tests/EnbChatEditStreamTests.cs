using System.Text;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

public sealed unsafe class EnbChatEditStreamTests
{
    /// <summary>004C48C0: each text comes behind what is there with its 0, whatever stood in the place before.</summary>
    [Fact]
    public void The_texts_come_one_behind_the_other_and_end_with_a_0()
    {
        byte[] entries = [1, 0, 3, 0, (byte)'a', (byte)'b', 0, 5, 7, 0, 0, 1, 0, 2, 0, (byte)'c', 0, 8, 0, 0, 0];
        var stream = new EnbChatEditStream();
        fixed (byte* p = entries) stream.Set(p, entries.Length);
        byte* to = stackalloc byte[16];
        new Span<byte>(to, 16).Fill(0xCC);
        *to = 0;
        stream.AppendTexts(to);
        Assert.Equal("abc\0\u00CC", Encoding.Latin1.GetString(to, 5));
        stream.AppendTexts(to);
        Assert.Equal("abcabc\0\u00CC", Encoding.Latin1.GetString(to, 8));
        stream.Clear();
    }
}
