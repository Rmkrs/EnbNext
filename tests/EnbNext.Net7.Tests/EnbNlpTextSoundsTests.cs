using EnbNext.Engine;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The text sound parse 00791400 with the group lookup 007917B0 and the letter cases 00791880 / 00791970 /
/// 00791B00 / 00791BF0 / 00791E50 / 00791F80.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbNlpTextSoundsTests : IDisposable
{
    private readonly int[] _savedIndex = (int[])EnbNlpLetterGroups.Index.Clone();

    public EnbNlpTextSoundsTests() => Array.Clear(EnbNlpLetterGroups.Index);

    public void Dispose() => _savedIndex.CopyTo(EnbNlpLetterGroups.Index, 0);

    private static int[] Parse(string text, int max = 0xFF)
    {
        Span<int> output = stackalloc int[0x100];
        int n = EnbNlpTextSounds.Parse(System.Text.Encoding.Latin1.GetBytes(text + "\0"), output, max);
        return output[..n].ToArray();
    }

    [Fact]
    public void EmptyTextHasNoCodes() => Assert.Empty(Parse(""));

    [Fact]
    public void LettersGiveTheirCodesWithoutRepeats()
    {
        Assert.Equal([9, 3, 9], Parse("Bob"));
        Assert.Equal([9], Parse("mm"));
        Assert.Equal([12, 14], Parse("x"));
        Assert.Equal([11], Parse("1"));
        Assert.Equal([9, 3], Parse("bob", 2));
    }

    [Fact]
    public void DigraphsStepOverTheirLetters()
    {
        Assert.Equal([10, 1], Parse("the"));
        Assert.Equal([12, 11, 1, 6], Parse("chair"));
        Assert.Equal([8, 11, 1], Parse("SHE"));
        Assert.Equal([10, 6, 4, 12, 11], Parse("through"));
        Assert.Equal([10, 5], Parse("thought"));
    }

    [InstalledRetailFact]
    public void AGroupMatchGivesTheCodeBytes()
    {
        EnbNlpLetterGroups.Build();
        foreach (var (text, _) in EnbNlpLetterGroups.Table)
        {
            // The scan runs down from the letter's last entry: of equal texts the later one answers.
            int code = EnbNlpLetterGroups.Table.Last(e => e.Text.AsSpan().SequenceEqual(text)).Code;
            int c0 = (sbyte)code, c1 = (sbyte)(code >> 8);
            var expected = new List<int>();
            if (c0 >= 0) expected.Add(c0);
            if (c1 >= 0 && c1 != (expected.Count > 0 ? expected[^1] : -1)) expected.Add(c1);
            var parsed = Parse(System.Text.Encoding.Latin1.GetString(text));
            Assert.Equal(expected, parsed.Take(expected.Count));
        }
    }
}
