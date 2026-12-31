using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The look-up (004AC250..004AD330) and the two delta codecs (004A3FA0, 004A8FD0, 004A9350..004A9710) The tree is the one of <see
/// cref="EnbTestAuxData"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAuxDataCodecTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAuxDataCodecTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static EnbAuxDataName Name(string text)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbInternedText.Intern(System.Text.Encoding.Latin1.GetBytes(text)));
        return name;
    }

    private static byte[] Bytes(Action<BinaryWriter> data)
    {
        var stream = new MemoryStream();
        data(new BinaryWriter(stream));
        return stream.ToArray();
    }

    private static bool Apply(EnbTestAuxData* tree, byte[] data, long now = 0)
    {
        fixed (byte* p = data)
        {
            EnbByteBuffer view = default;
            view.ConstructView(p, data.Length, 0x400, false);
            bool applied = EnbAuxDataDelta.Apply(&tree->Object, &view, &now);
            if (applied) Assert.Equal(data.Length, view.Position);
            return applied;
        }
    }

    private static uint[] States(EnbTestAuxData* tree)
    {
        var lookup = EnbAuxDataLookup.Of(&tree->Object);
        var states = new uint[lookup->PropertyCount];
        for (int i = 0; i < states.Length; i++) states[i] = lookup->Resolve(i)->State;
        return states;
    }

    [Fact]
    public void TheLookUpFindsByNumberAndByName()
    {
        var tree = EnbTestAuxData.New(1);
        Assert.True(tree->Object.Lookup == null);
        var lookup = EnbAuxDataLookup.Of(&tree->Object);
        Assert.True(lookup == EnbAuxDataLookup.Of(&tree->Object));
        Assert.Equal((12, 12), (lookup->PropertyCount, lookup->Count));
        for (int i = 0; i < 12; i++) Assert.Equal(i, lookup->Resolve(i)->Index);
        EnbAuxDataName level = Name("Level"), end = Name("Hull.EndTime"), spot = Name("Spots.1"), root = Name(""), none = Name("Ship.Level"), any = Name("Spots.*");
        Assert.True(lookup->Find(&level) == &tree->Level.Property);
        Assert.True(lookup->Find(&end) == &tree->Hull.EndTime.Property);
        Assert.True(lookup->Find(&spot) == tree->Spots.Begin[1]);
        // The root has the empty name; a name with the root's part is not there.
        Assert.True(lookup->Find(&root) == &tree->Object.Property);
        Assert.True(lookup->Find(&none) == null);
        Assert.False(lookup->IsUpdated(&level));
        tree->Level.Property.State = 2;
        Assert.True(lookup->IsUpdated(&level));
        Assert.False(lookup->IsUpdated(&none));
        Assert.Empty(_lines);
        Assert.True(lookup->Find(&any) == null);
        Assert.False(lookup->IsUpdated(&any));
        Assert.True(lookup->Resolve(12) == null && lookup->Resolve(-1) == null);
        Assert.Equal([0x68, 0x78, 0x43, 0x43], _lines);
        EnbTestAuxData.Delete(tree);
    }

    // The black nodes on every way down, or -1.
    private static int Check(EnbAuxDataLookupNode* node, EnbAuxDataLookupNode* nil, ref nint previous, ref int count)
    {
        if (node == nil) return 1;
        if (node->Colour == 0 && (node->Left->Colour == 0 || node->Right->Colour == 0)) return -1;
        int left = Check(node->Left, nil, ref previous, ref count);
        if ((nint)node->Key <= previous) return -1;
        previous = (nint)node->Key;
        count++;
        int right = Check(node->Right, nil, ref previous, ref count);
        return left < 0 || left != right ? -1 : left + node->Colour;
    }

    [Fact]
    public void TheTreeOfNamesStaysBalanced()
    {
        // The names of an array are interned in another order than they are registered in, so that all the turns of the tree are used.
        var random = new Random(5);
        int[] order = [.. Enumerable.Range(0, 700)];
        random.Shuffle(order);
        foreach (int i in order) EnbInternedText.Intern(System.Text.Encoding.Latin1.GetBytes($"Mixed.{i}"));
        var root = EnbRetailHeap.AllocateMemory<EnbAuxDataObject>();
        EnbAuxDataObject.Construct(root, 1, EnbInternedText.Intern("Root"u8));
        var array = EnbRetailHeap.AllocateMemory<EnbAuxDataObject>();
        EnbAuxDataArray.Construct(array, EnbInternedText.Intern("Mixed"u8), 700, 1);
        root->Register(&array->Property);
        root->Property.Vt->FinalizeConstruction(root);
        var lookup = EnbAuxDataLookup.Of(root);
        var top = lookup->Head->Parent;
        // Any leaf's child is the nil node.
        var nil = top;
        while (nil->Left != null) nil = nil->Left;
        nint previous = 0;
        int count = 0;
        Assert.True(Check(top, nil, ref previous, ref count) > 0);
        Assert.Equal((702, 702, 1), (count, lookup->Count, top->Colour));
        for (int i = 0; i < 700; i++)
        {
            var name = Name($"Mixed.{i}");
            Assert.True(lookup->Find(&name) == array->Begin[i]);
        }
        root->Property.Vt->Delete(&root->Property, 1);
        EnbRetailHeap.FreeMemory(array);
    }

    [Fact]
    public void AnUpdateByNumbersHasThreeLists()
    {
        var tree = EnbTestAuxData.New(1);
        Assert.True(Apply(tree, Bytes(w =>
        {
            w.Write((byte)0);
            w.Write(3);
            w.Write(1); w.Write((ushort)2); w.Write("Jo"u8);
            w.Write(9); w.Write(0.75f);
            w.Write(3); w.Write(5000);
            w.Write(1); w.Write(11);
            w.Write(0);
        }), 1000));
        Assert.Equal("Jo", new string((sbyte*)tree->Name.Value));
        Assert.Equal((0.75f, 4000L), (EnbAuxDataValue<float>.From(tree->Spots.Begin[1])->Value, tree->Hull.EndTime.Value));
        Assert.Equal([2, 2, 2, 2, 0, 0, 0, 2, 0, 2, 0, 2], States(tree));
        tree->Object.Property.Vt->NormalizeUpdatedState(&tree->Object.Property);
        Assert.True(Apply(tree, Bytes(w => { w.Write((byte)0); w.Write(0); w.Write(0); w.Write(1); w.Write(7); })));
        Assert.Equal([1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 1], States(tree));
        // It ends in the second list: the first one counts.
        Assert.False(Apply(tree, Bytes(w => { w.Write((byte)0); w.Write(1); w.Write(6); w.Write(42); w.Write(2); w.Write(11); })));
        Assert.Equal((42, 2u), (tree->Level.Value, tree->Money.Property.State));
        Assert.Empty(_lines);
        // A property that cannot read its data ends it.
        Assert.False(Apply(tree, Bytes(w => { w.Write((byte)0); w.Write(1); w.Write(11); w.Write(1); })));
        Assert.Equal([0x45], _lines);
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void AnUpdateInBitsNamesThePropertiesOfEachObject()
    {
        var tree = EnbTestAuxData.New(1);
        // The root: not the whole, data and valid and not valid (4 bits), then 5 bits for each list: 19 bits in 3 bytes.
        // Data for Name, Spots; valid Level; not valid Money. Bits from the lowest up.
        int bits = 0b1110 | 0b01001 << 4 | 0b00100 << 9 | 0b10000 << 14;
        tree->Money.Property.State = 1;
        Assert.True(Apply(tree, Bytes(w =>
        {
            w.Write((byte)1);
            w.Write((byte)bits); w.Write((byte)(bits >> 8)); w.Write((byte)(bits >> 16));
            w.Write((ushort)1); w.Write((byte)'Q');
            // Spots: data only, 3 bits, for the first and the last: 7 bits in one byte.
            w.Write((byte)(0b0010 | 0b101 << 4)); w.Write(1.5f); w.Write(2.5f);
        })));
        Assert.Equal("Q", new string((sbyte*)tree->Name.Value));
        Assert.Equal((1.5f, 0.5f, 2.5f), (EnbAuxDataValue<float>.From(tree->Spots.Begin[0])->Value, EnbAuxDataValue<float>.From(tree->Spots.Begin[1])->Value,
            EnbAuxDataValue<float>.From(tree->Spots.Begin[2])->Value));
        Assert.Equal([2, 2, 0, 0, 0, 0, 2, 2, 2, 0, 2, 0], States(tree));

        // The whole of an object: with data, valid, not valid; the four bits have a byte of their own.
        tree->Object.Property.Vt->NormalizeUpdatedState(&tree->Object.Property);
        int hull = 0b0010 | 0b00010 << 4;
        Assert.True(Apply(tree, Bytes(w => { w.Write((byte)1); w.Write((ushort)hull); w.Write((byte)0b0011); w.Write(9); w.Write(1f); w.Write(2f); })));
        Assert.Equal((9L, 1f, 2f), (tree->Hull.EndTime.Value, tree->Hull.ChangePerTick.Value, tree->Hull.StartValue.Value));
        Assert.Equal([2, 1, 2, 2, 2, 2, 1, 1, 1, 0, 1, 0], States(tree));
        Assert.True(Apply(tree, Bytes(w => { w.Write((byte)1); w.Write((byte)0b1001); })));
        Assert.All(States(tree), s => Assert.Equal(0u, s));
        Assert.True(Apply(tree, Bytes(w => { w.Write((byte)1); w.Write((byte)0b0101); })));
        Assert.All(States(tree), s => Assert.Equal(2u, s));
        Assert.Empty(_lines);
        Assert.True(Apply(tree, Bytes(w => { w.Write((byte)1); w.Write((byte)0b0001); })));
        Assert.Equal([0x191], _lines);
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void APropertyInMoreThanOneListTakesTheFirst()
    {
        // 004A9400: data before valid before not valid. Level is in all three lists, Money in the last two.
        var tree = EnbTestAuxData.New(1);
        int bits = 0b1110 | 0b00100 << 4 | 0b10100 << 9 | 0b10100 << 14;
        Assert.True(Apply(tree, Bytes(w => { w.Write((byte)1); w.Write((byte)bits); w.Write((byte)(bits >> 8)); w.Write((byte)(bits >> 16)); w.Write(42); })));
        Assert.Equal((42, 2u, 2u), (tree->Level.Value, tree->Level.Property.State, tree->Money.Property.State));
        Assert.Empty(_lines);
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void AnUpdateInBitsThatEndsTooEarlyStops()
    {
        var tree = EnbTestAuxData.New(1);
        Assert.False(Apply(tree, [1]));
        // 4 + 5 bits need two bytes.
        Assert.False(Apply(tree, [1, 0b0010]));
        // Name without its text: Level, behind it, is not read.
        int bits = 0b0010 | 0b00101 << 4;
        Assert.False(Apply(tree, Bytes(w => { w.Write((byte)1); w.Write((ushort)bits); w.Write((ushort)9); w.Write(5); })));
        Assert.Equal((7, 0u), (tree->Level.Value, tree->Object.Property.State));
        Assert.Equal([0x82], _lines);
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void AnUpdateMakesNoGarbage()
    {
        var tree = EnbTestAuxData.New(1);
        byte[] numbers = Bytes(w => { w.Write((byte)0); w.Write(1); w.Write(1); w.Write((ushort)2); w.Write("Jo"u8); w.Write(1); w.Write(7); w.Write(0); });
        int root = 0b0010 | 0b01101 << 4;
        byte[] bits = Bytes(w => { w.Write((byte)1); w.Write((ushort)root); w.Write((ushort)1); w.Write((byte)65); w.Write(3); w.Write((byte)0b0011); w.Write(1f); w.Write(2f); w.Write(3f); });
        var level = Name("Level");
        fixed (byte* n = numbers, b = bits)
        {
            long before = 0;
            for (int i = 0; i < 1050; i++)
            {
                if (i == 50) before = GC.GetAllocatedBytesForCurrentThread();
                long now = i;
                EnbByteBuffer view = default;
                view.ConstructView(n, numbers.Length, 0x400, false);
                bool applied = EnbAuxDataDelta.Apply(&tree->Object, &view, &now);
                view.ConstructView(b, bits.Length, 0x400, false);
                applied &= EnbAuxDataDelta.Apply(&tree->Object, &view, &now);
                applied &= EnbAuxDataLookup.Of(&tree->Object)->IsUpdated(&level);
                tree->Object.Property.Vt->NormalizeUpdatedState(&tree->Object.Property);
                if (!applied) throw new InvalidOperationException();
            }
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        EnbTestAuxData.Delete(tree);
    }
}
