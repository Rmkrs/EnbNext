using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A small AuxData tree, made as retail makes its own: one block, the properties as fields, the array's elements beside it.
/// Numbers: 0 the root, 1 Name, 2 Hull (3 EndTime, 4 ChangePerTick, 5 StartValue), 6 Level, 7 Spots (8..10 its floats), 11 Money.</summary>
internal unsafe struct EnbTestAuxData
{
    public EnbAuxDataObject Object;
    public EnbAuxDataString Name;
    public EnbAuxDataInterpolatedFloat Hull;
    public EnbAuxDataValue<int> Level;
    public EnbAuxDataObject Spots;
    public EnbAuxDataUInt64 Money;

    private static readonly byte* s_ship = EnbInternedText.Intern("Ship"u8), s_name = EnbInternedText.Intern("Name"u8), s_hull = EnbInternedText.Intern("Hull"u8),
        s_level = EnbInternedText.Intern("Level"u8), s_spots = EnbInternedText.Intern("Spots"u8), s_money = EnbInternedText.Intern("Money"u8);

    public static EnbTestAuxData* New(uint id)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbTestAuxData>();
        EnbAuxDataObject.Construct(&self->Object, id, s_ship);
        EnbAuxDataString.Construct(&self->Name, s_name, EnbInternedText.Empty);
        EnbAuxDataInterpolatedFloat.Construct(&self->Hull, s_hull);
        EnbAuxDataValue<int>.Construct(&self->Level, s_level, 7);
        EnbAuxDataArray.Construct(&self->Spots, s_spots, 3, 0.5f);
        EnbAuxDataUInt64.Construct(&self->Money, s_money, 12);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Hull.Object.Property);
        self->Object.Register(&self->Level.Property);
        self->Object.Register(&self->Spots.Property);
        self->Object.Register(&self->Money.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
        return self;
    }

    public static void Delete(EnbTestAuxData* self) => self->Object.Property.Vt->Delete(&self->Object.Property, 1);
}

/// <summary>The properties of the AuxData tree (004A3BD0..004A3D00, 004A4D40..004A5670, 004A6110..004A8270).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAuxDataPropertyTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint File, int Line)> _reports = [];

    public EnbAuxDataPropertyTests() => EnbRetailReport.DiagnosticManager = (_, _, file, line, _, _) => _reports.Add((file, line));

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static string Text(byte* text) => new((sbyte*)text);

    private static bool Decode(EnbAuxDataProperty* property, Action<BinaryWriter> data, long now = 0)
    {
        var stream = new MemoryStream();
        data(new BinaryWriter(stream));
        fixed (byte* p = stream.ToArray())
        {
            EnbByteBuffer view = default;
            view.ConstructView(p, (int)stream.Length, 0x400, false);
            return property->Vt->Decode(property, &view, &now);
        }
    }

    [Fact]
    public void ATreeNumbersItsPropertiesDepthFirst()
    {
        var tree = EnbTestAuxData.New(0x1234);
        Assert.Equal((0x1234u, 5, 12), (tree->Object.ObjectId, tree->Object.Count, tree->Object.SubtreeCount));
        Assert.Equal((0, 1, 2, 5, 6), (tree->Object.Property.Index, tree->Name.Property.Index, tree->Hull.Object.Property.Index,
            tree->Hull.StartValue.Property.Index, tree->Level.Property.Index));
        Assert.Equal((4, 3, 4), (tree->Hull.Object.SubtreeCount, tree->Spots.Property.Place, tree->Spots.SubtreeCount));
        var last = tree->Spots.Begin[2];
        Assert.Equal((10, 2), (last->Index, last->Place));
        Assert.Equal("Ship.Spots.2", Text(last->FullName.Text));
        Assert.Equal("2", Text(last->Name.Text));
        Assert.True(last->Parent == &tree->Spots && tree->Spots.Property.Parent == &tree->Object && tree->Object.Property.Parent == null);
        Assert.Equal("Ship.Hull.EndTime", Text(tree->Hull.EndTime.Property.FullName.Text));
        Assert.Equal((0u, 0x3FFu), (last->State, last->AccessMask));
        Assert.True(last->Vt->AsObject(last) == null);
        Assert.True(tree->Spots.Property.Vt->AsObject(&tree->Spots.Property) == &tree->Spots);

        // The casts go by the tag.
        Assert.Equal(0.5f, EnbAuxDataValue<float>.From(last)->Value);
        Assert.True(EnbAuxDataValue<int>.From(last) == null && EnbAuxDataString.From(last) == null && EnbAuxDataValue<int>.From(null) == null);
        Assert.Equal(7, EnbAuxDataValue<int>.From(&tree->Level.Property)->Value);
        Assert.True(tree->Object.Property.TypeTag == tree->Hull.Object.Property.TypeTag && tree->Object.Property.TypeTag != tree->Spots.Property.TypeTag);
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void DataRaisesAPropertyAndItsParents()
    {
        var tree = EnbTestAuxData.New(1);
        Assert.True(Decode(&tree->Name.Property, w => { w.Write((ushort)3); w.Write("abcd"u8); }));
        Assert.Equal("abc", Text(tree->Name.Value));
        Assert.Equal((2u, 2u, 0u), (tree->Name.Property.State, tree->Object.Property.State, tree->Level.Property.State));
        tree->Object.Property.Vt->NormalizeUpdatedState(&tree->Object.Property);
        Assert.Equal((1u, 1u, 0u), (tree->Name.Property.State, tree->Object.Property.State, tree->Level.Property.State));

        // An array takes data for every element.
        Assert.True(Decode(&tree->Spots.Property, w => { w.Write(1f); w.Write(2f); w.Write(3f); }));
        Assert.Equal((1f, 3f), (EnbAuxDataValue<float>.From(tree->Spots.Begin[0])->Value, EnbAuxDataValue<float>.From(tree->Spots.Begin[2])->Value));
        Assert.Equal((2u, 2u, 1u), (tree->Spots.Begin[2]->State, tree->Object.Property.State, tree->Name.Property.State));

        // Changed counts on, from the property up.
        tree->Level.Property.Vt->Changed(&tree->Level.Property, &tree->Level.Property);
        Assert.Equal((1u, 3u), (tree->Level.Property.State, tree->Object.Property.State));

        Assert.True(Decode(&tree->Money.Property, w => w.Write(0x123456789AUL)));
        Assert.Equal(0x123456789AUL, tree->Money.Value);
        Assert.Empty(_reports);
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void ShortDataIsReportedAndLeavesTheValue()
    {
        var tree = EnbTestAuxData.New(1);
        Assert.False(Decode(&tree->Level.Property, w => w.Write((ushort)1)));
        Assert.False(Decode(&tree->Name.Property, w => { w.Write((ushort)3); w.Write((byte)65); }));
        Assert.False(Decode(&tree->Name.Property, w => w.Write((byte)3)));
        Assert.False(Decode(&tree->Money.Property, w => w.Write(1)));
        Assert.False(Decode(&tree->Hull.EndTime.Property, w => w.Write((byte)1)));
        Assert.False(Decode(tree->Spots.Begin[1], w => w.Write((byte)1)));
        Assert.Equal([(0x00B9432Cu, 0x6E), (0x00B732C8u, 0x82), (0x00B732C8u, 0x76), (0x00B73280u, 0x45), (0x00B73318u, 0x1F), (0x00B73240u, 0x6E)], _reports);
        Assert.Equal((7, "", 12UL, 0u), (tree->Level.Value, Text(tree->Name.Value), tree->Money.Value, tree->Object.Property.State));
        // The first element was read, the object was raised before its elements.
        _reports.Clear();
        Assert.False(Decode(&tree->Spots.Property, w => { w.Write(9f); w.Write((byte)1); }));
        Assert.Equal((9f, 0.5f, 2u, 0u), (EnbAuxDataValue<float>.From(tree->Spots.Begin[0])->Value, EnbAuxDataValue<float>.From(tree->Spots.Begin[1])->Value,
            tree->Spots.Property.State, tree->Spots.Begin[1]->State));
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void ValidAndInvalidGoDownOnlyWhereTheStateChanges()
    {
        var tree = EnbTestAuxData.New(1);
        var spots = &tree->Spots.Property;
        spots->Vt->MarkValid(spots);
        Assert.Equal((2u, 2u, 2u), (spots->State, tree->Spots.Begin[1]->State, tree->Object.Property.State));
        tree->Object.Property.Vt->NormalizeUpdatedState(&tree->Object.Property);
        // Valid already: only itself and what is above it.
        spots->Vt->MarkValid(spots);
        Assert.Equal((2u, 1u, 2u), (spots->State, tree->Spots.Begin[1]->State, tree->Object.Property.State));
        spots->Vt->MarkInvalid(spots);
        Assert.Equal((0u, 0u, 2u), (spots->State, tree->Spots.Begin[1]->State, tree->Object.Property.State));
        // Not valid already: what is under it stays.
        tree->Spots.Begin[1]->State = 1;
        spots->Vt->MarkInvalid(spots);
        Assert.Equal(1u, tree->Spots.Begin[1]->State);
        // A changed child under an object that is not changed is not reached by the reset.
        tree->Spots.Begin[1]->State = 2;
        tree->Object.Property.Vt->NormalizeUpdatedState(&tree->Object.Property);
        Assert.Equal((2u, 1u), (tree->Spots.Begin[1]->State, tree->Object.Property.State));
        tree->Level.Property.Vt->MarkInvalid(&tree->Level.Property);
        Assert.Equal((0u, 1u), (tree->Level.Property.State, tree->Object.Property.State));
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void AValidObjectThatIsNotChangedTakesWhatIsUnderItAlong()
    {
        var tree = EnbTestAuxData.New(1);
        var spots = &tree->Spots.Property;
        spots->Vt->MarkValid(spots);
        tree->Object.Property.Vt->NormalizeUpdatedState(&tree->Object.Property);
        Assert.Equal((1u, 1u), (spots->State, tree->Spots.Begin[1]->State));
        spots->Vt->MarkInvalid(spots);
        Assert.Equal((0u, 0u), (spots->State, tree->Spots.Begin[1]->State));
        EnbTestAuxData.Delete(tree);
    }

    private static readonly List<int> s_deleted = [];

    private static void* CountedDelete(EnbAuxDataProperty* property, byte flags)
    {
        s_deleted.Add(property->Index * 10 + flags);
        return property;
    }

    [Fact]
    public void ATreeDestructsItsFieldsFromTheLastOnAndDeletesItsElementsFromTheFirstOn()
    {
        var tree = EnbTestAuxData.New(1);
        var counted = stackalloc EnbAuxDataPropertyVt[1];
        *counted = *EnbAuxDataProperty.Table;
        counted->Delete = &CountedDelete;
        var first = tree->Spots.Begin[0];
        var second = tree->Spots.Begin[1];
        tree->Level.Property.Vt = tree->Money.Property.Vt = tree->Hull.EndTime.Property.Vt = first->Vt = second->Vt = counted;
        s_deleted.Clear();
        EnbTestAuxData.Delete(tree);
        // Money, the elements 8 and 9 (with the flag that frees them), Level, and the end time in Hull.
        Assert.Equal([110, 81, 91, 60, 30], s_deleted);
        EnbRetailHeap.FreeMemory(first);
        EnbRetailHeap.FreeMemory(second);
    }

    [Fact]
    public void ATimeOfZeroStaysZeroWhateverTheDifference()
    {
        var tree = EnbTestAuxData.New(1);
        Assert.True(Decode(&tree->Hull.EndTime.Property, w => w.Write(5), -1000));
        Assert.Equal(1005L, tree->Hull.EndTime.Value);
        Assert.True(Decode(&tree->Hull.EndTime.Property, w => w.Write(0), -1000));
        Assert.Equal(0L, tree->Hull.EndTime.Value);
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void ATextThatIsTooShortLeavesNoBlockBehind()
    {
        // A block of the size the text asks for is taken and given back before each round: when the round gives its own back, the heap has the
        // same one again after it. Another thread can come between, so most rounds count.
        var tree = EnbTestAuxData.New(1);
        byte* data = stackalloc byte[] { 0xFF, 0xFF, 65 };
        long now = 0;
        const int rounds = 200;
        int again = 0;
        for (int i = 0; i < rounds; i++)
        {
            var free = EnbRuntimeHeap.Malloc(0x10000);
            EnbRuntimeHeap.Free(free);
            EnbByteBuffer view = default;
            view.ConstructView(data, 3, 0x400, false);
            if (tree->Name.Property.Vt->Decode(&tree->Name.Property, &view, &now)) Assert.Fail("decoded");
            var next = EnbRuntimeHeap.Malloc(0x10000);
            if (next == free) again++;
            EnbRuntimeHeap.Free(next);
        }
        Assert.InRange(again, rounds / 2, rounds);
        Assert.Equal((rounds, ""), (_reports.Count, Text(tree->Name.Value)));
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void TheLookUpIsABalancedTreeAndKnowsWhatTheLastUpdateChanged()
    {
        var tree = EnbTestAuxData.New(1);
        var lookup = EnbAuxDataLookup.Of(&tree->Object);
        Assert.Equal((12, 12), (lookup->Count, lookup->PropertyCount));
        var root = lookup->Head->Parent;
        Assert.Equal(1, root->Colour);
        int nodes = 0;
        // The nil node has no neighbours. Every way down has the same number of black nodes, and a red one has black ones under it.
        int Blacks(nint at)
        {
            var node = (EnbAuxDataLookupNode*)at;
            if (node->Left == null) return 1;
            nodes++;
            int left = Blacks((nint)node->Left), right = Blacks((nint)node->Right);
            Assert.Equal(left, right);
            if (node->Colour == 0) Assert.Equal((1, 1), (node->Left->Colour, node->Right->Colour));
            return left + node->Colour;
        }
        Blacks((nint)root);
        Assert.Equal(12, nodes);

        EnbAuxDataName name = default;
        name.Construct(EnbInternedText.Intern("Level"u8));
        Assert.True(lookup->Find(&name) == &tree->Level.Property);
        Assert.False(lookup->IsUpdated(&name));
        Assert.True(Decode(&tree->Level.Property, w => w.Write(3)));
        Assert.True(lookup->IsUpdated(&name));
        tree->Object.Property.Vt->NormalizeUpdatedState(&tree->Object.Property);
        Assert.Equal(1u, tree->Level.Property.State);
        Assert.False(lookup->IsUpdated(&name));
        EnbTestAuxData.Delete(tree);
        // One property: the root is made black by the end of the insert alone.
        var single = EnbRetailHeap.AllocateMemory<EnbAuxDataObject>();
        EnbAuxDataObject.Construct(single, 1, EnbInternedText.Intern("Ship"u8));
        single->Property.Vt->FinalizeConstruction(single);
        Assert.Equal(1, EnbAuxDataLookup.Of(single)->Head->Parent->Colour);
        single->Property.Vt->Delete(&single->Property, 1);
    }

    [Fact]
    public void AChangeThatIsNoNumberGivesTheStartValue()
    {
        var tree = EnbTestAuxData.New(1);
        long now = 5000;
        tree->Hull.EndTime.Value = 1000;
        tree->Hull.StartValue.Value = 0.25f;
        tree->Hull.ChangePerTick.Value = float.NaN;
        Assert.Equal((0.25f, false), (tree->Hull.Evaluate(&now), tree->Hull.Ended));
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void AnInterpolatedValueRunsToItsEnd()
    {
        var tree = EnbTestAuxData.New(1);
        var hull = &tree->Hull;
        long now = 5000;
        // No change: the start value.
        Assert.True(Decode(&hull->Object.Property, w => { w.Write(0); w.Write(0f); w.Write(0.25f); }));
        Assert.Equal(0.25f, hull->Evaluate(&now));
        Assert.Equal(0L, hull->EndTime.Value);

        // Up: 1 at 9000 + 1000 (the packet's difference is -1000).
        Assert.True(Decode(&hull->Object.Property, w => { w.Write(9000); w.Write(0.0001f); w.Write(0.45f); }, -1000));
        Assert.Equal(10000L, hull->EndTime.Value);
        now = 6000;
        Assert.Equal(1f - 4000 * 0.0001f, hull->Evaluate(&now));
        Assert.Equal((6000L, false), (hull->LastTime, hull->Ended));
        now = 1000;
        Assert.Equal(0.45f, hull->Evaluate(&now));
        now = 10000;
        Assert.Equal((1f, true, 1000L), (hull->Evaluate(&now), hull->Ended, hull->LastTime));

        // Down: 0 at the end, not above the start value.
        Assert.True(Decode(&hull->Object.Property, w => { w.Write(10000); w.Write(-0.0001f); w.Write(0.45f); }));
        Assert.Equal((false, 0L, 0f), (hull->Ended, hull->LastTime, hull->LastValue));
        now = 8000;
        Assert.Equal(2000 * 0.0001f, hull->Evaluate(&now));
        now = 0;
        Assert.Equal(0.45f, hull->Evaluate(&now));
        now = 10001;
        Assert.Equal(0f, hull->Evaluate(&now));

        // New data for one of its parts ends what it had come to.
        Assert.True(hull->Ended);
        Assert.True(Decode(&hull->StartValue.Property, w => w.Write(0.75f)));
        Assert.False(hull->Ended);
        Assert.Empty(_reports);
        // An end too far away is cut, with a report.
        hull->EndTime.Value = 1L << 40;
        now = 0;
        Assert.Equal(0.75f, hull->Evaluate(&now));
        Assert.Equal([(0x00B7312Cu, 0xBE)], _reports);
        EnbTestAuxData.Delete(tree);
    }

    [Fact]
    public void WhatIsEncodedIsDecodedAgain()
    {
        EnbTestAuxData* from = EnbTestAuxData.New(1), to = EnbTestAuxData.New(2);
        Assert.True(Decode(&from->Name.Property, w => { w.Write((ushort)5); w.Write("Joe K"u8); }));
        from->Level.Value = -3;
        from->Hull.EndTime.Value = 77;
        from->Hull.StartValue.Value = 0.5f;
        from->Money.Value = ulong.MaxValue - 1;
        EnbByteBuffer buffer = default;
        buffer.Construct(8, 0x10);
        Assert.True(from->Object.Property.Vt->Encode(&from->Object.Property, &buffer));
        Assert.Equal(2 + 5 + 12 + 4 + 12 + 8, buffer.Length);
        buffer.SetPosition(0);
        long now = 0;
        Assert.True(to->Object.Property.Vt->Decode(&to->Object.Property, &buffer, &now));
        Assert.Equal(("Joe K", -3, 77L, 0.5f, ulong.MaxValue - 1), (Text(to->Name.Value), to->Level.Value, to->Hull.EndTime.Value, to->Hull.StartValue.Value, to->Money.Value));
        buffer.Destruct();
        EnbTestAuxData.Delete(from);
        EnbTestAuxData.Delete(to);
        Assert.Empty(_reports);
    }

    [Fact]
    public void MakingAndDeletingATreeMakesNoGarbage()
    {
        EnbTestAuxData.Delete(EnbTestAuxData.New(1));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 500; i++) EnbTestAuxData.Delete(EnbTestAuxData.New((uint)i));
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
