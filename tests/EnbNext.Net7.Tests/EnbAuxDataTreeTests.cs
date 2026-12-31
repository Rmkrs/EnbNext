using System.Security.Cryptography;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The trees of the game objects (006F6000), of the local player and of the player variables (007518A0, 00755600, 007555B0), and
/// the look-ups by class (00514B60, 007079B0, 00705450).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAuxDataTreeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAuxDataTreeTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static readonly Dictionary<nint, (string Name, int Words)> s_kinds = new()
    {
        [(nint)EnbAuxDataValue<int>.Tag] = ("int", 1), [(nint)EnbAuxDataValue<uint>.Tag] = ("uint", 1), [(nint)EnbAuxDataValue<float>.Tag] = ("float", 1), [(nint)EnbAuxDataValue<byte>.Tag] = ("byte", 0),
        [(nint)EnbAuxDataValue<EnbGuildRank>.Tag] = ("EnbGuildRank", 1), [(nint)EnbAuxDataValue<EnbAuxColour>.Tag] = ("EnbAuxColour", 3), [(nint)EnbAuxDataValue<EnbInterruptState>.Tag] = ("EnbInterruptState", 1),
        [(nint)EnbAuxDataValue<EnbShipMount>.Tag] = ("EnbShipMount", 3), [(nint)EnbAuxDataValue<EnbDamageVisual>.Tag] = ("EnbDamageVisual", 5), [(nint)EnbAuxDataValue<EnbItemState>.Tag] = ("EnbItemState", 1),
        [(nint)EnbAuxDataValue<EnbAbilityUsage>.Tag] = ("EnbAbilityUsage", 1), [(nint)EnbAuxDataValue<EnbAbilityTargets>.Tag] = ("EnbAbilityTargets", 1), [(nint)EnbAuxDataValue<EnbAbilityValidity>.Tag] = ("EnbAbilityValidity", 1),
        [(nint)EnbAuxDataValue<EnbLightAttenuation>.Tag] = ("EnbLightAttenuation", 1), [(nint)EnbAuxDataValue<EnbManufactureMode>.Tag] = ("EnbManufactureMode", 1), [(nint)EnbAuxDataValue<EnbManufactureValidity>.Tag] = ("EnbManufactureValidity", 1),
        [(nint)EnbAuxDataValue<EnbManufactureDifficulty>.Tag] = ("EnbManufactureDifficulty", 1), [(nint)EnbAuxDataValue<EnbItemCategory>.Tag] = ("EnbItemCategory", 1), [(nint)EnbAuxDataValue<EnbPlayerRace>.Tag] = ("EnbPlayerRace", 1),
        [(nint)EnbAuxDataValue<EnbPlayerProfession>.Tag] = ("EnbPlayerProfession", 1), [(nint)EnbAuxDataValue<EnbSkillAvailability>.Tag] = ("EnbSkillAvailability", 4), [(nint)EnbAuxDataValue<EnbGroupFormation>.Tag] = ("EnbGroupFormation", 1),
        [(nint)EnbAuxDataValue<EnbPlayerVarStatus>.Tag] = ("EnbPlayerVarStatus", 1),
    };

    private static string Text(byte* text) => new((sbyte*)text);

    // A line per property in the order of the numbers: number, full name, class, value or how many there are under it, access mask.
    private static List<string> Lines(EnbAuxDataObject* tree)
    {
        var lines = new List<string>();
        var lookup = EnbAuxDataLookup.Of(tree);
        for (int i = 0; i < lookup->PropertyCount; i++)
        {
            var p = lookup->Resolve(i);
            string kind, value;
            if (p->Vt->AsObject(p) is var o && o != null) (kind, value) = p->TypeTag == EnbAuxDataObject.Tag ? ("object", $"{{{o->Count}}}") : ("array", $"[{o->Count}]");
            else if (EnbAuxDataString.From(p) is var s && s != null) (kind, value) = ("string", $"\"{Text(s->Value)}\"");
            else if (EnbAuxDataUInt64.From(p) is var u && u != null) (kind, value) = ("ulong", u->Value.ToString("x"));
            else if (EnbAuxDataTime.From(p) is var t && t != null) (kind, value) = ("time", t->Value.ToString("x"));
            else
            {
                var (name, words) = s_kinds[(nint)p->TypeTag];
                byte* at = (byte*)&((EnbAuxDataValue<byte>*)p)->Value;
                // The value of a wider type starts where its alignment puts it.
                if (words > 0) at = (byte*)&((EnbAuxDataValue<int>*)p)->Value;
                kind = name;
                value = name == "EnbAuxColour" ? "-" : words == 0 ? at[0].ToString() : string.Join(':', Enumerable.Range(0, words).Select(w => ((uint*)at)[w].ToString("x")));
            }
            lines.Add($"{i}\t{Text(p->FullName.Text)}\t{kind}\t{value}\t{p->AccessMask:x}");
        }
        return lines;
    }

    // The same lines were made of the trees retail's own constructors build.
    private static void Check(EnbAuxDataObject* tree, int count, string hash)
    {
        var lines = Lines(tree);
        Assert.Equal(count, lines.Count);
        Assert.Equal(count, tree->SubtreeCount);
        Assert.Equal(hash, Convert.ToHexStringLower(SHA256.HashData(Encoding.Latin1.GetBytes(string.Join('\n', lines) + "\n")))[..16]);
    }

    [Theory]
    [InlineData(0x0u, 1933, "e5042dd264822c92")]
    [InlineData(0x3u, 2, "42c7eca87054925d")]
    [InlineData(0x4u, 2, "c4e7056d7ed299b0")]
    [InlineData(0x8u, 8, "fd0dd4271d461003")]
    [InlineData(0xBu, 2, "388d2129f63ea4b5")]
    [InlineData(0xCu, 2, "c0a3c32859f307cf")]
    [InlineData(0x19u, 703, "3474d097ea6d1b87")]
    [InlineData(0x22u, 4, "b985f906187a6663")]
    [InlineData(0x26u, 445, "cd3f6afb5b2a0968")]
    [InlineData(0x27u, 2427, "7a9e970516c43810")]
    public void ATreeOfATypeIsTheOneRetailBuilds(uint type, int count, string hash)
    {
        var tree = EnbAuxDataTrees.CreateByType(type, 0x4711);
        Check(tree, count, hash);
        Assert.Equal((0x4711u, 0u), (tree->ObjectId, tree->Property.State));
        EnbAuxDataTrees.Delete(tree);
        Assert.Empty(_lines);
    }

    [Fact]
    public void OtherTypesHaveNoTree()
    {
        foreach (uint type in (uint[])[2, 5, 6, 7, 9, 0xA, 0xD, 0x18, 0x1A, 0x21, 0x23, 0x24, 0x28, 0x2A, uint.MaxValue]) Assert.True(EnbAuxDataTrees.CreateByType(type, 1) == null);
        foreach (uint type in (uint[])[1, 0x25, 0x29])
        {
            var tree = EnbAuxDataTrees.CreateByType(type, 1);
            Assert.Equal(type == 1 ? "Ship" : "Decoration", Text(tree->Property.Name.Text));
            EnbAuxDataTrees.Delete(tree);
        }
        EnbAuxDataTrees.Delete(null);
    }

    private static EnbAuxDataName Name(string text)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbInternedText.Intern(Encoding.Latin1.GetBytes(text)));
        return name;
    }

    [Fact]
    public void AReaderGetsAPropertyOfItsClassOnly()
    {
        var ship = (EnbShipAuxData*)EnbAuxDataTrees.CreateByType(0, 1);
        EnbAuxDataName state = Name("GlobalWarpState"), cloaked = Name("IsCloaked"), title = Name("Title"), trade = Name("TradeMoney"), ready = Name("Inventory.Equipped.19.ReadyTime"),
            spot = Name("DamageSpot.14"), none = Name("Nothing");
        Assert.True(EnbAuxDataTrees.FindValue<int>(&ship->Object, &state) == &ship->GlobalWarpState);
        Assert.True(EnbAuxDataTrees.FindValue<byte>(&ship->Object, &cloaked) == &ship->IsCloaked);
        Assert.True(EnbAuxDataTrees.FindString(&ship->Object, &title) == &ship->Title);
        Assert.True(EnbAuxDataTrees.FindUInt64(&ship->Object, &trade) == &ship->TradeMoney);
        Assert.True(EnbAuxDataTrees.FindTime(&ship->Object, &ready) == &((EnbEquippedItemAuxData*)ship->Inventory.Equipped.Begin[19])->ReadyTime);
        Assert.Equal(1f, EnbAuxDataTrees.FindValue<EnbDamageVisual>(&ship->Object, &spot)->Value.Direction.X);
        Assert.True(EnbAuxDataTrees.FindValue<int>(&ship->Object, &none) == null && EnbAuxDataTrees.FindValue<int>(null, &state) == null);
        // Not valid yet.
        Assert.True(EnbAuxDataTrees.FindValidValue<byte>(&ship->Object, &cloaked) == null);
        ship->IsCloaked.Property.State = 1;
        Assert.True(EnbAuxDataTrees.FindValidValue<byte>(&ship->Object, &cloaked) == &ship->IsCloaked);
        Assert.Empty(_lines);
        Assert.True(EnbAuxDataTrees.FindValue<int>(&ship->Object, &cloaked) == null);
        Assert.True(EnbAuxDataTrees.FindString(&ship->Object, &state) == null);
        Assert.Equal([0x9B, 0x9B], _lines);
        // The access masks retail's constructor sets, and one it leaves.
        Assert.Equal((0xCFu, 0xCFu, 0x3FFu, 0x3FFu), (ship->Owner.Property.AccessMask, ship->Inventory.Object.Property.AccessMask, ship->Name.Property.AccessMask, ship->AutoLevel.Property.AccessMask));
        EnbAuxDataTrees.Delete(&ship->Object);
    }

    [Fact]
    public void ThePlayersTreesGoBackToTheirDefaultsInPlace()
    {
        EnbLocalPlayerTrees trees = default;
        trees.Initialize(0x77);
        Check(trees.Player, 5596, "fe4ada79adb568dc");
        Check(trees.PlayerVar, 1176, "c3d71eb4f3fed0cb");
        Assert.Equal((0u, 0x77u), (trees.Player->ObjectId, trees.PlayerVar->ObjectId));
        Assert.Equal("Hull", Text(trees.Player->Property.Name.Text));
        Assert.Empty(_lines);

        var player = (EnbLocalPlayerAuxData*)trees.Player;
        var hull = (EnbPlayerVarAuxData*)trees.PlayerVar;
        long now = 0;
        byte* data = stackalloc byte[] { 3, 0, 65, 66, 67 };
        EnbByteBuffer view = default;
        view.ConstructView(data, 5, 0x400, false);
        Assert.True(hull->Name.Property.Vt->Decode(&hull->Name.Property, &view, &now));
        player->Money.Value = 5;
        player->Money.Property.State = 2;
        trees.Rebuild(0x78);
        Assert.True(player == trees.Player && hull == trees.PlayerVar);
        Assert.Equal((0UL, "", 0x77u), (player->Money.Value, Text(hull->Name.Value), hull->Object.ObjectId));
        Check(trees.Player, 5596, "fe4ada79adb568dc");
        Check(trees.PlayerVar, 1176, "c3d71eb4f3fed0cb");
        for (int i = 0; i < trees.Player->SubtreeCount; i++) Assert.Equal(0u, trees.Player->Lookup->Resolve(i)->State);
        Assert.Equal(0u, hull->Name.Property.State);

        EnbAuxDataObject* first = trees.Player, second = trees.PlayerVar;
        trees.Initialize(1);
        Assert.Equal([0x1553, 0x155A], _lines);
        EnbAuxDataTrees.Delete(first);
        EnbAuxDataTrees.Delete(second);
        trees.Destroy();
        Assert.True(trees.Player == null && trees.PlayerVar == null);
        trees.Destroy();
    }

    private static readonly List<nint> s_deleted = [];

    private static void* Remember(EnbAuxDataProperty* property, byte flags)
    {
        s_deleted.Add((nint)property);
        return property;
    }

    [Fact]
    public void TheFieldsAreDestructedFromTheLastOneMade()
    {
        // 006F8D30 goes down the offsets; TradeMoney is registered after BuffArray and made before it.
        var ship = (EnbShipAuxData*)EnbAuxDataTrees.CreateByType(0, 1);
        EnbAuxDataPropertyVt table = *ship->Name.Property.Vt;
        table.Delete = &Remember;
        int count = ship->Object.Count;
        for (int i = 0; i < count; i++) ship->Object.Begin[i]->Vt = &table;
        s_deleted.Clear();
        EnbAuxDataTrees.Delete(&ship->Object);
        Assert.Equal(58, s_deleted.Count);
        Assert.Equal(s_deleted.OrderDescending(), s_deleted);
        Assert.True(s_deleted.IndexOf((nint)(&ship->BuffArray)) < s_deleted.IndexOf((nint)(&ship->TradeMoney)));
    }

    [Fact]
    public void ARebuildLeavesNoBlockBehind()
    {
        // Other tests use the heap at the same time, so the middle one of many rounds counts: one block too many shows in each.
        EnbLocalPlayerTrees trees = default;
        trees.Initialize(1);
        trees.Rebuild(1);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        long[] left = new long[41];
        for (int i = 0; i < left.Length; i++)
        {
            long before = heap->GetUsedBlocks();
            trees.Rebuild(1);
            left[i] = heap->GetUsedBlocks() - before;
        }
        Array.Sort(left);
        Assert.Equal(0, left[left.Length / 2]);
        trees.Destroy();
    }

    [Fact]
    public void MakingAndDeletingAShipMakesNoGarbage()
    {
        long before = 0;
        for (uint i = 0; i < 21; i++)
        {
            if (i == 1) before = GC.GetAllocatedBytesForCurrentThread(); // the first one makes the tables of all
            var ship = EnbAuxDataTrees.CreateByType(0, i);
            EnbAuxDataLookup.Of(ship);
            EnbAuxDataTrees.Delete(ship);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
