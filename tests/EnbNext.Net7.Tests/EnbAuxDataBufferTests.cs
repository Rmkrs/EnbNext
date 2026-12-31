using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The byte buffer (004AAB60..004AB580), the bit set (004A47B0..004A4C90), the interned texts (004ADC50..004AE490) and the AuxData names
/// (004AD380..004ADC50)</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAuxDataBufferTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAuxDataBufferTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static string Text(byte* text) => new((sbyte*)text);

    [Fact]
    public void AViewReadsUpToItsEndAndNoFurther()
    {
        byte* bytes = stackalloc byte[] { 1, 2, 3, 4, 5, 6 };
        byte* into = stackalloc byte[8];
        EnbByteBuffer view = default;
        view.ConstructView(bytes, 5, 0x400, false);
        Assert.True(view.Data == bytes && !view.Owns);
        Assert.Equal((5, 5, 0x400, 0), (view.Length, view.Capacity, view.Growth, view.Position));
        Assert.Equal(4, view.Read(into, 4));
        Assert.Equal(0x04030201, *(int*)into);
        // Only one is left; then none.
        into[1] = 0x77;
        Assert.Equal(1, view.Read(into, 4));
        Assert.Equal((5, 0x77, 5), (into[0], into[1], view.Position));
        Assert.Equal(0, view.Read(into, 4));
        Assert.Equal(9, view.SetPosition(9));
        Assert.Equal(0, view.Read(into, 4));
        Assert.Empty(_lines);
        Assert.Equal(-1, view.Read(null, 1));
        Assert.Equal(-1, view.Read(into, -1));
        Assert.Equal(-1, view.SetPosition(-1));
        Assert.Equal(9, view.Position);
        Assert.Equal(4, view.MovePosition(-5));
        Assert.Equal(4, view.MovePosition(-5));
        Assert.Equal([0x4B, 0x4B, 0xDF, 0xDF], _lines);
        view.SetSize(3);
        Assert.Equal((3, 3, 2), (view.Length, view.Capacity, view.Position));
        // A position at the new end goes back too.
        view.SetSize(2);
        Assert.Equal(1, view.Position);
        view.SetSize(2);
        Assert.Equal(1, view.Position);
        view.Destruct();

        _lines.Clear();
        view.ConstructView(bytes, 0, 0x400, false);
        Assert.Equal([0x2A], _lines);
        Assert.True(view.Data == null);
        view.ConstructView(bytes, 6, 0x400, true);
        Assert.True(view.Data != bytes && view.Owns && view.Data[5] == 6);
        view.Destruct();
    }

    [Fact]
    public void ABufferGrowsInStepsAndWritesOverWhatIsThere()
    {
        EnbByteBuffer buffer = default;
        buffer.Construct(4, 5);
        Assert.Equal((0, 4, true), (buffer.Length, buffer.Capacity, buffer.Owns));
        int word = 0x04030201;
        Assert.Equal(4, buffer.Append(&word, 4));
        Assert.Equal(4, buffer.Capacity);
        // 4 + 7 does not fit in 4 + 5, but in 4 + 5 + 5.
        fixed (byte* text = "abcdef\0"u8) buffer.AppendCString(text);
        Assert.Equal((11, 14, 11), (buffer.Length, buffer.Capacity, buffer.Position));
        buffer.SetPosition(1);
        byte b = 9;
        Assert.Equal(1, buffer.Append(&b, 1));
        Assert.Equal((11, 2), (buffer.Length, buffer.Position));
        Assert.Equal(0x04030901, *(int*)buffer.Data);
        buffer.SetPosition(4);
        byte* read = buffer.ReadCString();
        Assert.Equal("abcdef", Text(read));
        EnbRetailHeap.FreeMemory(read);
        Assert.Equal(11, buffer.Position);
        Assert.Equal(0, buffer.Append(&b, 0));
        // Smaller: the size and the position go with it.
        Assert.Equal(6, buffer.Resize(6));
        Assert.Equal((6, 6, 6), (buffer.Length, buffer.Capacity, buffer.Position));
        // A text without an end: reported, and all its bytes are kept.
        buffer.SetPosition(4);
        Assert.Empty(_lines);
        read = buffer.ReadCString();
        Assert.Equal("ab", Text(read));
        EnbRetailHeap.FreeMemory(read);
        Assert.Equal(-1, buffer.Append(null, 1));
        Assert.Equal(-1, buffer.Resize(-1));
        Assert.Equal([0x76, 0x8E, 299], _lines);
        Assert.Equal(0, buffer.Resize(0));
        Assert.True(buffer.Data == null && !buffer.Owns);
        buffer.Destruct();
    }

    [Fact]
    public void TheBitSetCountsItsBytesAndReportsABitThatIsNotThere()
    {
        EnbBitSet bits = default;
        bits.Construct(9);
        Assert.Equal((2u, 9u, false), (bits.ByteCount, bits.BitCount, bits.Any()));
        bits.Set(8);
        bits.Set(3);
        Assert.Equal((0x08, 0x01), (bits.Bytes[0], bits.Bytes[1]));
        Assert.True(bits.IsSet(8) && bits.IsSet(3) && !bits.IsSet(2) && bits.Any());
        bits.SetAll();
        Assert.Equal((0xFF, 0xFF), (bits.Bytes[0], bits.Bytes[1]));
        Assert.Empty(_lines);
        Assert.True(bits.IsSet(9));
        bits.Set(15);
        Assert.Equal([0x5C, 100], _lines);
        bits.Destruct();
        byte* from = stackalloc byte[] { 0x80, 0 };
        bits.Construct(from, 2);
        Assert.Equal((2u, 16u), (bits.ByteCount, bits.BitCount));
        Assert.True(bits.IsSet(7));
        bits.Destruct();
        // Whole bytes need no byte more.
        bits.Construct(16);
        Assert.Equal((2u, 16u), (bits.ByteCount, bits.BitCount));
        bits.Destruct();
        _lines.Clear();
        bits.Construct(null, 0);
        Assert.Equal([0x1C, 0x1D], _lines);
        Assert.Equal((1u, 8u, false), (bits.ByteCount, bits.BitCount, bits.Any()));
        bits.Destruct();
    }

    [Fact]
    public void EqualTextsAreOneText()
    {
        Assert.Equal(1511, EnbInternedText.BucketCount);
        byte* copy = stackalloc byte[] { (byte)'H', (byte)'u', (byte)'l', (byte)'l', 0 };
        byte* hull = EnbInternedText.Intern("Hull"u8);
        Assert.True(hull != copy && EnbInternedText.Intern(copy) == hull);
        Assert.Equal("Hull", Text(hull));
        Assert.True(EnbInternedText.Intern("hull"u8) != hull);
        Assert.True(EnbInternedText.Intern("Hul"u8) != hull);
        Assert.True(EnbInternedText.Intern(""u8) == EnbInternedText.Empty);
        // More texts than buckets: every one is still found.
        var made = new nint[4000];
        for (int i = 0; i < made.Length; i++) made[i] = (nint)EnbInternedText.Intern(System.Text.Encoding.Latin1.GetBytes("text\u00E9" + i));
        for (int i = 0; i < made.Length; i++) Assert.Equal(made[i], (nint)EnbInternedText.Intern(System.Text.Encoding.Latin1.GetBytes("text\u00E9" + i)));
        Assert.Equal(made.Length, made.Distinct().Count());
        EnbAllocations.None(1000, () => EnbInternedText.Intern(copy));
    }

    [Fact]
    public void TheHashOfATextTakesItsCharactersSigned()
    {
        // Worked out apart from the port, by h = (h + c) * 0x401, h ^= h >> 6.
        fixed (byte* hull = "Hull\0"u8) Assert.Equal((0x4AB87AA4u, 4u), (EnbInternedText.Hash(hull, out uint length), length));
        byte* high = stackalloc byte[] { 0x41, 0xE9, 0x80, 0 };
        Assert.Equal((0x4AB0FD35u, 3u), (EnbInternedText.Hash(high, out uint bytes), bytes));
        Assert.Equal(0xFC005D66u, EnbInternedText.Hash(EnbInternedText.Intern([0xE9]), out _));
    }

    [Fact]
    public void AJoinOfSplitNamesAddsTheCountOncePerPart()
    {
        // 004ADAE1..004ADB02: with three parts behind one, they come to 1, 5 and 9 and the count to 10.
        EnbAuxDataName one = Name("a"), three = Name("b.c.d");
        one.Split();
        three.Split();
        one.Join(&three);
        Assert.Equal((10, "a", "b", "c", "d"), (one.Count, Text(one.Part(0)), Text(one.Part(1)), Text(one.Part(5)), Text(one.Part(9))));
        Assert.True(one.Part(2) == null && one.Part(6) == null);
        Assert.Empty(_lines);
    }

    private static EnbAuxDataName Name(string text)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbInternedText.Intern(System.Text.Encoding.Latin1.GetBytes(text)));
        return name;
    }

    [Fact]
    public void NamesAreJoinedSplitAndMatched()
    {
        var ship = Name("Ship");
        var hull = Name("Hull.Points");
        Assert.Equal((-1, false), (ship.Count, ship.HasWildcard));
        ship.Join(&hull);
        Assert.Equal("Ship.Hull.Points", Text(ship.Text));
        Assert.True(ship.Text == EnbInternedText.Intern("Ship.Hull.Points"u8));
        Assert.True(ship.WithoutFirstPart() == EnbInternedText.Intern("Hull.Points"u8));
        Assert.Equal(-1, ship.Count);
        ship.Split();
        Assert.Equal(3, ship.Count);
        Assert.Equal(("Ship", "Hull", "Points"), (Text(ship.Part(0)), Text(ship.Part(1)), Text(ship.Part(2))));
        Assert.True(Name("Ship").WithoutFirstPart() == EnbInternedText.Empty);

        // Both split: the one part comes behind the others.
        var last = Name("Max");
        last.Split();
        ship.Join(&last);
        Assert.Equal((4, "Max", "Ship.Hull.Points.Max"), (ship.Count, Text(ship.Part(3)), Text(ship.Text)));

        var any = Name("Ship.*.Points");
        Assert.True(any.HasWildcard);
        Assert.True(any.Matches(&ship));
        // It is the start that counts: the shorter one matches the longer, not the other way round.
        Assert.False(ship.Matches(&any));
        var other = Name("Ship.Hull.Max");
        Assert.False(any.Matches(&other));
        EnbAuxDataName copy = default;
        copy.ConstructCopy(&any);
        Assert.True(copy.Text == any.Text && copy.HasWildcard && copy.Count == 3 && copy.Part(1) == any.Part(1));
        var unsplit = Name("*");
        ship.Join(&unsplit);
        Assert.Equal((true, -1), (ship.HasWildcard, ship.Count));
        Assert.Empty(_lines);

        var wrong = Name(".a.");
        wrong.Split();
        Assert.Equal((2, "", "a"), (wrong.Count, Text(wrong.Part(0)), Text(wrong.Part(1))));
        var empty = Name("");
        empty.Split();
        Assert.Equal([0x8A, 0x9E], _lines);
    }

    [Fact]
    public void ANameHasRoomForTenPartsAndReportsWhatIsMore()
    {
        var ten = Name("a.b.c.d.e.f.g.h.i.j");
        ten.Split();
        Assert.Equal((10, "j"), (ten.Count, Text(ten.Part(9))));
        Assert.Empty(_lines);
        var twelve = Name("a.b.c.d.e.f.g.h.i.j.k.l");
        twelve.Split();
        Assert.Equal((10, "j"), (twelve.Count, Text(twelve.Part(9))));
        Assert.Equal([0x8C, 0x99], _lines);
        _lines.Clear();
        ten.Join(&twelve);
        Assert.Equal((10, "j", "a.b.c.d.e.f.g.h.i.j.a.b.c.d.e.f.g.h.i.j.k.l"), (ten.Count, Text(ten.Part(9)), Text(ten.Text)));
        Assert.Equal([0xB1], _lines);
    }

    [Fact]
    public void TheRuntimeHeapCopiesATextWithItsEnd()
    {
        byte* text = stackalloc byte[] { 65, 66, 0, 67 };
        byte* copy = EnbRuntimeHeap.StrDup(text);
        Assert.True(copy != text);
        Assert.Equal("AB", Text(copy));
        EnbRuntimeHeap.Free(copy);
        EnbRuntimeHeap.Free(null);
        Assert.True(EnbRuntimeHeap.StrDup(null) == null);
    }
}
