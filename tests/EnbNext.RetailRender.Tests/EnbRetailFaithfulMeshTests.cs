namespace EnbNext.RetailRender.Tests;

/// <summary>Only retail's behaviour: the recolour / variant key of 0048B220 / 0048CF90 / 0048CB40 is built on retail's
/// frame (local_30c 0x100 bytes, then local_20c 0x200 bytes). A name of 0x100 bytes runs on into local_20c and the sprintf
/// reads what it writes (the stale-frame class); a key past local_20c runs into the frame, where retail faults (the crash
/// class).</summary>
public sealed class EnbRetailFaithfulMeshTests
{
    [Fact]
    public void AShortNameGivesThePlainKey()
        => Assert.Equal("#abc!H1", EnbTableTexts.Frame("ABC", "!H1"));

    [Fact]
    public void AName0x100BytesLongRunsOnIntoTheKeyBuffer()
    {
        // The name's NUL lands on local_20c[0], which the sprintf's '#' overwrites; the %s length is then 0x101 (the
        // name and that '#'), copied byte for byte: the name, then the '#' it reads back from local_20c[0].
        string name = new('a', 0x100);
        Assert.Equal("#" + name + "#!x", EnbTableTexts.Frame(name, "!x"));
    }

    [Fact]
    public void AKeyPastTheFrameFaults()
        => Assert.Throws<IndexOutOfRangeException>(() => EnbTableTexts.Frame(new string('a', 0x200), "!x"));
}
