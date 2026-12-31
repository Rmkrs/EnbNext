using EnbNext.RetailMath;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>Std::string of client.exe on the retail heap (0042A820, 0042A970, 0042AB30, 0042CAB0, 0042D050, 0042CD30, 004B5740,
/// 0042DB80, 004E2C00; raw and decompile). The count is the byte before the characters.</summary>
[Collection(LoadSensitiveCollection.Name)]
public unsafe class EnbHeapStringTests
{
    private static EnbHeapString Make(string text)
    {
        EnbHeapString s = default;
        s.AssignManaged(text);
        return s;   // moved, not copied: the local is not used again
    }

    private static byte Count(in EnbHeapString s) => s.Ptr[-1];

    [Fact]
    public void AnEmptyStringHasNoBlockAndGivesOneZero()
    {
        EnbHeapString s = default;
        Assert.True(s.Ptr == null);
        Assert.Equal(0, *s.CStr());
        s.AssignManaged("");
        Assert.True(s.Ptr == null);
        Assert.Equal(0, *s.At(0));
        Assert.Equal("", s.ToString());
    }

    [Theory]
    [InlineData(1, 0x1Fu)]
    [InlineData(0x1F, 0x1Fu)]
    [InlineData(0x20, 0x3Fu)]
    [InlineData(0x40, 0x5Fu)]
    public void TheRoomIsTheLengthWithItsLowFiveBitsSet(int length, uint capacity)
    {
        var s = Make(new string('x', length));
        Assert.Equal(capacity, s.Capacity);
        Assert.Equal((uint)length, s.Length);
        Assert.Equal(0, s.Ptr[length]);
        Assert.Equal(0, Count(s));
        // The block: the count, the room, the closing 0; the heap's header is 4 bytes before it.
        Assert.Equal(capacity + 2 + 4, *(uint*)(s.Ptr - 1 - 4));
        s.Destruct();
        Assert.True(s.Ptr == null);
    }

    [Fact]
    public void AWholeCopySharesTheCharactersAndTheLastOwnerFreesThem()
    {
        var a = Make("Alpha");
        EnbHeapString b = default;
        b.ConstructCopy(in a);
        EnbHeapString c = Make("other");
        c.Assign(in b);
        Assert.True(a.Ptr == b.Ptr && b.Ptr == c.Ptr);
        Assert.Equal(2, Count(a));
        Assert.Equal(a.Capacity, c.Capacity);
        a.Destruct();
        c.Destruct();
        Assert.Equal(0, Count(b));
        Assert.Equal("Alpha", b.ToString());
        b.Destruct();
    }

    [Fact]
    public void ACountOf0xFEIsFullAndTheNextCopyGetsItsOwn()
    {
        var a = Make("full");
        a.Ptr[-1] = 0xFD;
        EnbHeapString b = default, c = default;
        b.ConstructCopy(in a);
        Assert.True(b.Ptr == a.Ptr);
        Assert.Equal(0xFE, Count(a));
        c.ConstructCopy(in a);
        Assert.True(c.Ptr != a.Ptr);
        Assert.Equal(0xFE, Count(a));
        Assert.Equal(0, Count(c));
        Assert.Equal("full", c.ToString());
        b.Destruct();
        Assert.Equal(0xFD, Count(a));
        a.Ptr[-1] = 0;
        a.Destruct();
        c.Destruct();
    }

    [Fact]
    public void AFrozenStringIsNeverSharedAndIsFreedByItsOneOwner()
    {
        var a = Make("abc");
        EnbHeapString b = default;
        b.ConstructCopy(in a);
        *a.At(1) = (byte)'X';           // operator[] takes its own characters and freezes them
        Assert.Equal(0xFF, Count(a));
        Assert.Equal(0, Count(b));
        Assert.Equal("aXc", a.ToString());
        Assert.Equal("abc", b.ToString());
        EnbHeapString c = default;
        c.ConstructCopy(in a);
        Assert.True(c.Ptr != a.Ptr);
        Assert.Equal(0, Count(c));
        Assert.Equal("aXc", c.ToString());
        byte* block = a.Ptr;
        a.Destruct();
        var again = Make("reuse");      // the same class of the heap: the last freed block, unless another test took it
        Assert.True(again.Ptr != null && block != null);
        again.Destruct(); b.Destruct(); c.Destruct();
    }

    [Fact]
    public void AChangeOfASharedStringLeavesTheOtherOwnersAlone()
    {
        var a = Make("base");
        EnbHeapString b = default, c = default, d = default;
        b.ConstructCopy(in a);
        c.ConstructCopy(in a);
        d.ConstructCopy(in a);
        Assert.Equal(3, Count(a));
        fixed (byte* more = "+more\0"u8) b.Append(more);
        c.Erase(1, 2);
        d.AssignManaged("");
        Assert.Equal("base+more", b.ToString());
        Assert.Equal("be", c.ToString());
        Assert.True(d.Ptr == null);
        Assert.Equal("base", a.ToString());
        Assert.Equal(0, Count(a));
        a.Destruct(); b.Destruct(); c.Destruct();
    }

    [Fact]
    public void AssignKeepsABlockOf0x1FAndLetsALargerOneGo()
    {
        var s = Make("short");
        byte* small = s.Ptr;
        s.AssignManaged(new string('y', 0x1F));
        Assert.True(s.Ptr == small);
        s.AssignManaged(new string('z', 0x30));
        Assert.Equal(0x3Fu, s.Capacity);
        s.AssignManaged("tiny");
        Assert.Equal(0x1Fu, s.Capacity);    // 0042AA1B: more than 0x1F of room is not kept
        Assert.Equal("tiny", s.ToString());
        s.AssignManaged("");
        Assert.True(s.Ptr == null);         // 0042A9C9: an empty text gives the block back
        s.Destruct();
    }

    [Fact]
    public void AppendAndEraseKeepTheirBlockAndAnEmptiedStringKeepsItToo()
    {
        var s = Make(new string('a', 0x30));
        byte* block = s.Ptr;
        fixed (byte* b = "bcd"u8) s.Append(b, 3);
        s.Append(2, (byte)'e');
        Assert.Equal(new string('a', 0x30) + "bcdee", s.ToString());
        s.Erase(4, 0x2C);
        Assert.Equal("aaaabcdee", s.ToString());
        s.Erase(0, EnbHeapString.Npos);
        Assert.True(s.Ptr == block);
        Assert.Equal(0u, s.Length);
        Assert.Equal(0x3Fu, s.Capacity);
        Assert.Equal(0, *s.Ptr);
        s.Destruct();
    }

    [Fact]
    public void DetachTakesTheCharactersUpToTheFirstZero()
    {
        var a = Make("ab\0cd");
        EnbHeapString b = default;
        b.ConstructCopy(in a);
        Assert.Equal(5u, b.Length);
        b.Erase(5, 0);                  // 004B5740 makes its own characters first, with strlen
        Assert.Equal("ab", b.ToString());
        Assert.Equal(5u, a.Length);
        a.Destruct(); b.Destruct();
    }

    [Fact]
    public void APartOfItselfIsWhatTwoErasesLeave()
    {
        var s = Make("0123456789");
        s.Assign(in s, 3, 4);
        Assert.Equal("3456", s.ToString());
        s.Append(in s);
        Assert.Equal("34563456", s.ToString());
        s.Assign(in s);
        Assert.Equal("34563456", s.ToString());
        EnbHeapString part = default;
        part.Assign(in s, 6, EnbHeapString.Npos);
        Assert.Equal("56", part.ToString());
        Assert.True(part.Ptr != s.Ptr);
        s.Destruct(); part.Destruct();
    }

    [Fact]
    public void ASourceInsideItsOwnFreedCharactersReadsWhatRetailReads()
    {
        const string text = "abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJ";    // above 0x1F of room, so the block goes
        for (uint from = 1; from < 4; from++)
        {
            var s = Make(text);
            s.Assign(s.Ptr + from, s.Length - from);
            Assert.Equal(text[(int)from..], s.ToString());
            s.Destruct();
        }
        var t = Make(new string('q', 0x1D) + "rs");
        t.Append(t.Ptr, t.Length);
        Assert.Equal(new string('q', 0x1D) + "rs" + new string('q', 0x1D) + "rs", t.ToString());
        t.Destruct();
    }

    [Theory]
    [InlineData("abc", "abc", 0)]
    [InlineData("abc", "abd", -1)]
    [InlineData("abc", "ab", 1)]
    [InlineData("ab", "abc", -1)]
    [InlineData("\u00E9", "z", 1)]     // bytes without a sign
    [InlineData("", "", 0)]
    [InlineData("", "a", -1)]
    public void CompareGoesByUnsignedBytesThenLength(string left, string right, int expected)
    {
        var a = Make(left);
        var b = Make(right);
        Assert.Equal(expected, a.Compare(in b));
        Assert.Equal(expected, a.Compare(b.CStr()));
        a.Destruct(); b.Destruct();
    }

    [Fact]
    public void FindAnswersThePlaceOrNpos()
    {
        var s = Make("one two one");
        fixed (byte* one = "one"u8, x = "x"u8)
        {
            Assert.Equal(0u, s.Find(one, 0, 3));
            Assert.Equal(8u, s.Find(one, 1, 3));
            Assert.Equal(EnbHeapString.Npos, s.Find(one, 9, 3));
            Assert.Equal(EnbHeapString.Npos, s.Find(x, 0, 1));
            Assert.Equal(11u, s.Find(x, 11, 0));
            Assert.Equal(EnbHeapString.Npos, s.Find(x, 12, 0));
        }
        s.Destruct();
    }

    [Fact]
    public void ConcatHashAndRepeat()
    {
        var a = Make("ab");
        EnbHeapString sum = default, all = default, dots = default;
        fixed (byte* c = "c\0"u8) EnbHeapString.ConstructConcat(&sum, in a, c);
        EnbHeapString.ConstructConcat(&all, in sum, in a);
        dots.Construct(3, (byte)'.');
        Assert.Equal("abc", sum.ToString());
        Assert.Equal(0, Count(sum));
        Assert.Equal("abcab", all.ToString());
        Assert.Equal("...", dots.ToString());
        Assert.Equal(((97 * 5) + 98) * 5 + 99, sum.HashTimesFive());
        var high = Make("\u00FF");
        Assert.Equal(-1, high.HashTimesFive());
        a.Destruct(); sum.Destruct(); all.Destruct(); dots.Destruct(); high.Destruct();
    }

    [Fact]
    public void APositionPastTheEndIsAnError()
    {
        var s = Make("abc");
        bool erase = false, assign = false;
        try { s.Erase(4, 1); } catch (ArgumentOutOfRangeException) { erase = true; }
        try { s.Assign(in s, 4, 1); } catch (ArgumentOutOfRangeException) { assign = true; }
        Assert.True(erase && assign);
        s.Destruct();
    }

    // The next three read the heap's rule "the last freed block is the next one given": the collection runs alone.

    [Fact]
    public void AFrozenBlockGoesBackToTheHeap()
    {
        var s = Make("frozen");
        s.At(0);
        byte* block = s.Ptr - 1;
        Assert.Equal(0xFF, *block);
        s.Destruct();
        void* next = EnbRetailHeap.AllocateMemory(0x1F + 2);
        Assert.True(next == block);
        EnbRetailHeap.FreeMemory(next);
    }

    [Fact]
    public void ASourceAtTheStartOfItsOwnFreedBlockLosesItsFirstCharacter()
    {
        const string text = "0123456789012345678901234567890123456789abcdefgh";      // room 0x3F
        var s = Make(text);
        byte* before = s.Ptr;
        s.Assign(s.Ptr, 0x28);          // again room 0x3F: the block just freed, with the empty string's 0 on it (0042AC22)
        Assert.True(s.Ptr == before);
        Assert.Equal("\0" + text[1..0x28], s.ToString());
        s.Destruct();
    }

    [Fact]
    public void ALengthThatCannotBeIsAnErrorAndTheLargestRoomIsNotRoundedUp()
    {
        var s = Make("abc");
        bool reserve = false, append = false;
        try { s.Reserve(0xFFFFFFFE, true); } catch (ArgumentException) { reserve = true; }
        try { s.Append(EnbHeapString.Npos - 3, (byte)'x'); } catch (ArgumentException) { append = true; }
        Assert.True(reserve && append);
        Assert.Equal("abc", s.ToString());
        s.Destruct();
        // 0xFFFFFFFD | 0x1F is above max_size, so the room is the length; the byte count is negative then and becomes 0 (0042AB75).
        Assert.True(s.Reserve(0xFFFFFFFD, false));
        Assert.Equal(0xFFFFFFFDu, s.Capacity);
        Assert.Equal(0u, s.Length);
        Assert.Equal(4u, *(uint*)(s.Ptr - 1 - 4));
        s.Destruct();
    }

    [Fact]
    public void TheEndOfAStringIsAPlaceInIt()
    {
        var s = Make("whole");
        byte* end = s.At(5);
        Assert.True(end == s.Ptr + 5 && s.Ptr[-1] == 0xFF);
        Assert.True(s.At(6) != s.Ptr + 6);
        fixed (byte* text = "whole"u8, last = "le"u8)
        {
            Assert.Equal(0u, s.Find(text, 0, 5));
            Assert.Equal(3u, s.Find(last, 3, 2));
        }
        s.Destruct();
    }

    private static void Round(byte* text, byte* longer)
    {
        EnbHeapString a = default, b = default;
        a.Allocator = 0;
        a.Construct(text);
        b.ConstructCopy(in a);
        b.Append(longer);
        a.Assign(in b);
        *a.At(0) = (byte)'#';
        a.Assign(longer);
        a.Erase(0, 3);
        a.Destruct();
        b.Destruct();
    }

    [Fact]
    public void ARoundOfAssignShareChangeAndFreeAllocatesNothingOnTheGcHeap()
    {
        fixed (byte* text = "name\0"u8, longer = "a text that is longer than thirty-one characters\0"u8)
        {
            for (int i = 0; i < 100; i++) Round(text, longer);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) Round(text, longer);
            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        }
    }
}
