using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Gameplay;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Which properties an item has (item\client_item_property_builder.cpp), and whether the player can use it, with the installed kinds of items.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbItemPropertyBuilderTests
{
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private readonly struct Lines(List<string> to) : IEnbItemPropertyVisitor
    {
        public void Take(EnbItemProperty* p) => to.Add(p == null ? "-" : p->Kind switch
        {
            EnbItemPropertyKind.Attribute => $"{p->Order08} {p->Text}: {EnbItemPropertyTests.Say(p)} {p->Units} {p->Grade40} {p->Mark08}",
            EnbItemPropertyKind.Special => $"{p->Order08} {EnbItemPropertyTests.Say(p)} {EnbItemProperty.IsMet(p)}",
            EnbItemPropertyKind.Level => $"Level {p->Order08} {p->Field0C} {p->Category10}",
            _ => $"{p->Kind} {p->Order08} {p->Text}",
        });
    }

    private readonly struct Tips(List<string> to) : IEnbItemPropertyVisitor
    {
        public void Take(EnbItemProperty* p) => to.Add(EnbItemPropertyTests.Tooltip(p));
    }

    private struct Count : IEnbItemPropertyVisitor
    {
        public int Properties;
        public bool Met;

        public void Take(EnbItemProperty* p)
        {
            if (p == null) return;
            Properties++;
            if (p->Kind == EnbItemPropertyKind.Special && !EnbItemProperty.IsMet(p)) Met = false;
        }
    }

    /// <summary>The kind of item of a packet 0x25, as the client makes it.</summary>
    internal static EnbItemDefinition Insert(EnbItemsTestWorld world, EnbItemBasePacket* packet)
    {
        var item = new EnbItemDefinition(packet->ItemId, packet->Field14, packet->Field18, packet->Info, packet->Field58, packet->Field5A, packet->ItemType, packet->Field5C, packet->Field50, packet->Field54, packet->Field60, packet->Field64,
            in packet->Name, in packet->Text30, in packet->Text40);
        world.World.Items.Insert(item, packet->ItemId);
        EnbPacket.Delete(&packet->Base);
        return item;
    }

    private sealed class Kind(uint id)
    {
        private readonly EnbPacketTestFrame _fields = new(), _effects = new();
        private byte _count;
        public int TechLevel = 3, Flags;
        public string Builder = "";

        public Kind Number(int field, params int[] value) { _fields.Int(field).Int(value); _count++; return this; }
        public Kind Real(int field, float value) { _fields.Int(field).Float(value); _count++; return this; }
        public Kind Text(int field, string value) { _fields.Int(field).Shared(value); _count++; return this; }

        public static EnbPacketTestFrame Effect(string text, string tooltip, float[] a, float[] b) => new EnbPacketTestFrame().Shared("n").Shared(text).Shared(tooltip).Net(a.Length).NetFloat(a).Net(b.Length).NetFloat(b).Int(0, 0);

        public Kind Effects(params EnbPacketTestFrame[] effects)
        {
            _effects.Net(effects.Length);
            foreach (var effect in effects) _effects.Append(effect);
            if (effects.Length != 0) _effects.Net(0).NetFloat(0f).Net(0, 0);
            return this;
        }

        public EnbItemDefinition In(EnbItemsTestWorld world)
        {
            if (_effects.Length == 0) _effects.Net(0, 0);
            return Insert(world, new EnbPacketTestFrame().Net((int)id).Int(100, 7, 0xB).Byte(_count).Append(_fields).Append(_effects).NetShort(0, (short)world.Icon1, (short)TechLevel).Net(5, 1, 0).Int(Flags).Shared("Thing").Shared("About it").Shared(Builder)
                .Make<EnbItemBasePacket>(0x25));
        }
    }

    private static List<string> Read(EnbItemsTestWorld world, EnbItemDefinition item, EnbInventoryData data, int slot)
    {
        List<string> lines = [];
        var visitor = new Lines(lines);
        new EnbItemPropertyBuilder(world, item, data, slot).Enumerate(ref visitor);
        return lines;
    }

    private static readonly string[] s_head = ["Name 0 Thing", "Category 7 ", "Icon 0 ", "Level 3 9 7", "Description 0 About it"];

    // Those behind the head; the slot has no quality.
    private static string[] Fields(EnbItemsTestWorld world, EnbItemDefinition item, EnbInventoryData data, int slot = 0)
    {
        var all = Read(world, item, data, slot);
        int six = 9; // without the field 6
        EnbItemInfo.TryGetNumber(item.Info5C, 6, ref six);
        Assert.Equal(["Name 0 Thing", "Category 7 ", "Icon 0 ", $"Level {item.TechLevel48} {six} 7", "Description 0 About it"], all[..5]);
        return [.. all[5..]];
    }

    private static void Put(EnbAuxDataString* to, string text)
    {
        EnbRuntimeHeap.Free(to->Value);
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0")) to->Value = EnbRuntimeHeap.StrDup(p);
        to->Property.Vt->FinalizeIncomingUpdate(&to->Property, &to->Property);
    }

    private static EnbInventoryData Cargo(EnbItemsTestWorld world)
    {
        for (int i = 0; i < 3; i++) EnbItemsTestWorld.Set(&world.Cargo(i)->Quality, -1f);
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        data.Step();
        return data;
    }

    private enum Better { Larger, Same, Smaller }

    [InstalledRetailFact(windowsOnly: true)]
    public void EachNumberOfAKindIsAPropertyGradedByThisOne() => EnbItemPropertyTests.With((rig, world) =>
    {
        // Its place, its name, how it is written, its unit, its mark, which one is better.
        (int Field, int Order, string Name, string Format, string Units, int Mark, Better Better)[] all =
        [
            (5, 5, "Damage", "i", "units", 0, Better.Larger), (7, 10, "Effect Range", "k", "units", 1, Better.Same), (8, 10, "Effect Radius", "k", "units", 1, Better.Same), (9, 6, "Energy Use", "f", "units", 0, Better.Smaller),
            (0xA, 6, "Energy Drain", "f", "units/sec", 0, Better.Smaller), (0xF, 6, "Maneuverability", "f", "units", 0, Better.Larger), (0x10, 6, "Max Power", "f", "units", 0, Better.Larger), (0x13, 6, "Range", "k", "units", 0, Better.Same),
            (0x14, 6, "Recharge", "f", "units/sec", 0, Better.Same), (0x15, 6, "Reload Time", "f", "seconds", 0, Better.Same), (0x16, 6, "Rounds Fired", "i", "rounds", 1, Better.Same), (0x17, 6, "Shield Use", "f", "units", 0, Better.Smaller),
            (0x18, 6, "Capacity", "i", "units", 0, Better.Larger), (0x19, 6, "Shield Drain", "f", "units/sec", 0, Better.Smaller), (0x1A, 6, "Recharge", "f", "units/sec", 0, Better.Same), (0x1D, 6, "Signature", "k", "units", 0, Better.Smaller),
            (0x1F, 6, "Thrust", "i", "units", 0, Better.Larger), (0x21, 6, "Warp", "i", "", 0, Better.Larger), (0x22, 6, "Warp Drain", "f", "units/sec", 0, Better.Larger), (0x24, 7, "Build Value", "f", "levels", 0, Better.Larger),
            (0x25, 8, "Critical", "%", "", 0, Better.Larger),
        ];
        var data = Cargo(world);
        foreach (var (field, order, name, format, units, mark, better) in all)
        {
            bool real = EnbItemInfo.FieldTypes[field] == EnbItemInfo.Real;
            var kind = new Kind((uint)(100 + field));
            var item = (real ? kind.Real(field, 2000f) : kind.Number(field, 2000)).In(world);
            string Line(int value, EnbItemGrade grade)
                => $"{order} {name}: {(format switch { "i" => value.ToString(), "k" => value / 1000 + ".0K", "%" => value + "00%", _ => value + ".0" })} {units} {grade} {mark}";
            Put(&world.Cargo(0)->InstanceInfo, "");
            Assert.Equal([Line(2000, EnbItemGrade.Same)], Fields(world, item, data));
            foreach (int own in (int[])[1000, 2000, 3000])
            {
                Put(&world.Cargo(0)->InstanceInfo, $"{field}:{own}");
                var grade = own == 2000 ? better == Better.Same ? EnbItemGrade.Better : EnbItemGrade.Same : own > 2000 == (better != Better.Smaller) ? EnbItemGrade.Better : EnbItemGrade.Worse;
                Assert.Equal([Line(own, grade)], Fields(world, item, data));
            }
        }
        Assert.Empty(rig.Said);
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheOtherFieldsAreRequirementsAndTexts() => EnbItemPropertyTests.With((rig, world) =>
    {
        world.AddPlayer();
        EnbItemsTestWorld.Set(&world.Rpg->Race, (EnbPlayerRace)1);
        EnbItemsTestWorld.Set(&world.Rpg->Profession, (EnbPlayerProfession)2);
        EnbItemsTestWorld.Set(&world.Rpg->CombatLevel, 10);
        EnbItemsTestWorld.Set(&world.Rpg->ExploreLevel, 20);
        EnbItemsTestWorld.Set(&world.Rpg->TradeLevel, 30);
        var data = Cargo(world);
        uint id = 100;
        Kind New() => new(id++);
        string[] Of(Kind kind) => Fields(world, kind.In(world), data);

        Assert.Equal(["10 Ammo: Rounds  Same 0"], Of(New().Text(1, "Rounds")));
        Assert.Equal(["4 Warriors Restricted True"], Of(New().Number(3, 1)));
        Assert.Equal(["4 Explorers Restricted False"], Of(New().Number(3, 4)));
        Assert.Equal(["4 Requires *Combat* level *11* False", "4 Requires *Explore* level *20* True", "4 Requires level *50* True", "4 Requires *Trade* level *30* True"], Of(New().Number(4, 11).Number(0xC, 20).Number(0xE, 50).Number(0x20, 30)));
        var skill = New().Text(0xB, "Beam Weapon").Text(0x1B, "Shield Tech").Number(0x1C, 2);
        skill.TechLevel = 6;
        // The level to put it on the ship is that of the item.
        Assert.Equal(["0 Requires *Beam Weapon* level *6* False", "1 Requires *Shield Tech* level *2* False"], Of(skill));
        Assert.Equal(["4 Jenquai Restricted False"], Of(New().Number(0x12, 2)));
        Assert.Equal(["4 Jenquai Only True"], Of(New().Number(0x11, 1).Number(0x12, 1)));
        Assert.Equal(["6 Mode: Manufacturing, Dismantle, Refining  Same 0"], Of(New().Number(0x23, 0x1D)));
        Assert.Equal(["6 Mode: Analyze  Same 0"], Of(New().Number(0x23, 2)));
        // Said elsewhere, or not at all; a bar on nobody is none.
        Assert.Empty(Of(New().Number(2, 1).Number(3, 0).Number(6, 4).Text(0xD, "x").Number(0x11, 2).Number(0x12, 0).Text(0x1B, "Shield Tech").Number(0x1E, 5)));
        Assert.Empty(rig.Said);

        // Without sense: said, and left out.
        Assert.Empty(Of(New().Real(0, 1f)));
        Assert.Equal([$"{0xA8}"], rig.Said);
        rig.Said.Clear();
        Assert.Empty(Of(New().Number(4, 0).Number(0xC, -3).Number(0xE, 0).Number(0x20, 0).Number(0x23, 0)));
        Assert.Equal([$"{0xD2}", $"{0x15A}", $"{0x16A}", $"{0x2A8}", $"{0x2E1}"], rig.Said);
        rig.Said.Clear();

        // Ammunition without its text: said, and the line is there without it.
        var silent = New().Text(1, "Rounds").In(world);
        ref var text = ref silent.Info5C->Fields[0].Text;
        EnbRetailHeap.FreeMemory(text);
        text = null;
        Assert.Equal(["10 Ammo:   Same 0"], Fields(world, silent, data));
        Assert.Equal([$"{0xAF}"], rig.Said);
        rig.Said.Clear();

        // A weapon of the ship can fire by itself.
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        EnbItemsTestWorld.Set(&world.Equipped(3)->Item.Quality, -1f);
        var equipped = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        equipped.Step();
        Assert.Equal(["Option 1 Auto Fire"], Fields(world, New().Number(2, 1).In(world), equipped, 3));
        Assert.Empty(rig.Said);
        equipped.ReleaseRef();
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatThisOneHasOfItsOwn() => EnbItemPropertyTests.With((rig, world) =>
    {
        var data = Cargo(world);
        var kind = new Kind(70) { Flags = 0x9F, Builder = "Acme" };
        var item = kind.Number(5, 10).Real(9, 4f).Effects(Kind.Effect("Heals %value0.0f% for %value0.1f%s", "every %value0.0f%", [10f, 2f], [3f]), Kind.Effect("Glows %value0.0f%", "for %value0.0f%", [1f], [1f])).Effects(Kind.Effect("Armor %value0.0f%%", "by %value0.0f%", [5f], [8f])).In(world);
        string[] flags = ["3 Not Tradable True", "3 Temporary True", "3 Unique True", "3 Not Storable True", "3 Not Destroyable True", "3 Not Manufacturable True"];
        string[] All(params string[] rest) => [.. s_head, .. rest, .. flags];
        Assert.Equal(All("110 Manufactured by: *Acme* True", "5 Damage: 10 units Same 0", "6 Energy Use: 4.0 units Same 0", "100 *Effect: *Heals 10 for 2.0s True", "100 *Effect: *Glows 1 True", "100 *Effect: *Armor 5% True"), Read(world, item, data, 0));

        var picture = item.GetIconTexture()!;
        int held = picture.RefCount;
        List<string> all = [];
        var tooltips = new Tips(all);
        new EnbItemPropertyBuilder(world, item, data, 0).Enumerate(ref tooltips);
        Assert.Equal(("This item was manufactured by a corporation.", held), (all[5], picture.RefCount));
        picture.ReleaseRef();

        // The numbers of this one, and who made it.
        Put(&world.Cargo(0)->BuilderName, "Ann");
        Put(&world.Cargo(0)->InstanceInfo, "5:12^9:3.5e0^24:7");
        Put(&world.Cargo(0)->InstanceActivatedEffectInfo, "11,2.5^4#3^4");
        Put(&world.Cargo(0)->InstanceEquipEffectInfo, "6^9");
        Assert.Empty(rig.Said);
        var lines = Read(world, item, data, 0);
        Assert.Equal(All("110 Manufactured by: *Ann* True", "5 Damage: 12 units Better 0", "6 Energy Use: 3.5 units Better 0", "100 *Effect: *Heals 11 for 2.5s True", "100 *Effect: *Glows 3 True", "100 *Effect: *Armor 6% True"), lines);

        // The quality and the state it is in.
        foreach (var (quality, structure, a, b) in ((float, float, string, string?)[])[(0.5f, 1f, "50% Worse", "100% Better"), (1f, 0.75f, "100% Same", "75% Same"), (1.5f, 0.5f, "150% Better", "50% Worse"), (1f, 0f, "100% Same", "0% Worse"), (2f, -1f, "200% Better", null)])
        {
            EnbItemsTestWorld.Set(&world.Cargo(0)->Quality, quality);
            EnbItemsTestWorld.Set(&world.Cargo(0)->Structure, structure);
            lines = Read(world, item, data, 0);
            List<string> tips = [];
            var teller = new Tips(tips);
            new EnbItemPropertyBuilder(world, item, data, 0).Enumerate(ref teller);
            Assert.Equal(structure switch
            {
                1f => "This item is functioning perfectly.",
                0.75f => "This item has taken damage but is still functioning.",
                0.5f => "This item has been severely damaged but is still functioning.",
                0f => "This item is no longer operational and must be repaired.",
                _ => "This item was manufactured by a player.",
            }, tips[6]);
            Assert.Equal($"0 Quality: {a.Replace(" ", "  ")} 0", lines[5]);
            Assert.Equal(b is null ? "110 Manufactured by: *Ann* True" : $"6 Structure: {b.Replace(" ", "  ")} 0", lines[6]);
        }
        EnbItemsTestWorld.Set(&world.Cargo(0)->Quality, -1f);

        // Texts without sense: said where retail says it, and the numbers of the kind stay.
        rig.Said.Clear();
        foreach (var (text, says) in ((string, int[])[])[("5", [0x21F]), ("-1:4", [0x22B]), ("38:4", [0x22F]), ("99999999999:4", [0x22F]), ("5:", []), ("5:0^9:0.00005", []), ("^^", [0x21F, 0x21F]), (":", [])])
        {
            Put(&world.Cargo(0)->InstanceInfo, text);
            lines = Read(world, item, data, 0);
            Assert.Equal((text, "5 Damage: 10 units Same 0", "6 Energy Use: 4.0 units Same 0"), (text, lines[6], lines[7]));
            Assert.Equal((text, string.Join(' ', says)), (text, string.Join(' ', rig.Said)));
            rig.Said.Clear();
        }
        // An empty text is none.
        var own = EnbItemInfo.Create();
        EnbItemInfo.ApplyDelta(own, "1:^27:Ab^1:"u8);
        Assert.Equal((false, "Ab", 1), (EnbItemInfo.Has(own, 1), Encoding.ASCII.GetString(EnbGadget.TextOf(EnbItemInfo.FindText(own, 27))), own->Fields.Count));
        // A place behind the list: reported, and the field is not there; one written then is made anew.
        Assert.Empty(rig.Said);
        own->FieldIndex[5] = 9;
        int none = 77;
        Assert.Equal((false, false, 77), (EnbItemInfo.Has(own, 5), EnbItemInfo.TryGetNumber(own, 5, ref none), none));
        Assert.Equal([$"{0xDF}", $"{0xDF}"], rig.Said);
        EnbItemInfo.ApplyDelta(own, "5:7"u8);
        Assert.Equal(3, rig.Said.Count);
        Assert.Equal((true, 7, 2), (EnbItemInfo.TryGetNumber(own, 5, ref none), none, own->Fields.Count));
        Assert.Equal(3, rig.Said.Count);
        rig.Said.Clear();
        EnbHeapRefCountClass.ReleaseRef(&own->Counted);
        Put(&world.Cargo(0)->InstanceInfo, "5:11^5:13");
        Assert.Equal("5 Damage: 13 units Better 0", Read(world, item, data, 0)[6]);
        Put(&world.Cargo(0)->InstanceInfo, "");
        foreach (var (text, first, says) in ((string, string, int[])[])
            [("9", "Heals 10 for 2.0s", [0xCC, 0x150]), ("9,8^7", "Heals 9 for 8.0s", [0xCC]), ("9^7#1^1", "Heals 9 for 2.0s", [0x15B, 0x13E]), ("9,8,7^#1^1", "Heals 10 for 2.0s", [0x150]), ("9,8^7^6#1^1", "Heals 10 for 2.0s", [0x150]),
            ("9,8,7^6,5#1^1", "Heals 9 for 8.0s", [0x15B, 0x15C, 0x13E, 0x13E]), ("a,b^c#1^1", "Heals 0 for 0.0s", [])])
        {
            Put(&world.Cargo(0)->InstanceActivatedEffectInfo, text);
            lines = Read(world, item, data, 0);
            Assert.Equal((text, "100 *Effect: *" + first + " True"), (text, lines[8]));
            Assert.Equal((text, string.Join(' ', says)), (text, string.Join(' ', rig.Said)));
            rig.Said.Clear();
        }
        data.ReleaseRef();
    });

    internal static Net7CDataCatalog Installed() => Net7CDataCatalog.Decode(File.ReadAllBytes(Path.Combine(EnbNext.Installation.EnbInstallDiscovery.RequireLauncher(), "bin", "cdata.dat")));

    internal static EnbItemDefinition Insert(EnbItemsTestWorld world, Net7CDataCatalog catalog, int index)
    {
        Assert.True(catalog.TryGetRecord(catalog.RecordIdAt(index), out var record));
        return Insert(world, new EnbPacketTestFrame().Byte(record!.Payload.ToArray()).Make<EnbItemBasePacket>(0x25));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void EveryInstalledItemHasItsPropertiesAndLeavesNothing() => EnbItemPropertyTests.With((rig, world) =>
    {
        world.AddPlayer();
        for (int i = 0; i < 64; i++) EnbItemsTestWorld.Set(&((EnbSkillAuxData*)world.Rpg->Skills.Begin[i])->Level, 10);
        EnbItemsTestWorld.Set(&world.Rpg->CombatLevel, 50);
        EnbItemsTestWorld.Set(&world.Rpg->ExploreLevel, 50);
        EnbItemsTestWorld.Set(&world.Rpg->TradeLevel, 50);
        var catalog = Installed();
        var data = Cargo(world);
        SortedDictionary<string, int> said = [];
        int items = 0, properties = 0;
        for (int i = 0; i < catalog.RecordCount; i++)
        {
            var item = Insert(world, catalog, i);
            rig.Said.Clear();
            int barred = 0, races = 0, lore = 0;
            EnbItemInfo.TryGetNumber(item.Info5C, 3, ref barred);
            EnbItemInfo.TryGetNumber(item.Info5C, 0x12, ref races);
            EnbItemInfo.TryGetNumber(item.Info5C, 0x11, ref lore);
            if (races != 0 && lore is 1 or 2) races |= lore == 1 ? 4 : 2;
            // Each of the nine classes.
            for (int of = 0; of < 9; of++)
            {
                world.Rpg->Race.Value = (EnbPlayerRace)(of / 3);
                world.Rpg->Profession.Value = (EnbPlayerProfession)(of % 3);
                var visitor = new Count { Met = true };
                new EnbItemPropertyBuilder(world, item, data, 0).Enumerate(ref visitor);
                Assert.Equal((item.Id00, of, (races >> of / 3 & 1) == 0 && (barred >> of % 3 & 1) == 0), (item.Id00, of, visitor.Met));
                properties += visitor.Properties;
                if (of == 0) foreach (string line in rig.Said) said[line] = said.GetValueOrDefault(line) + 1;
                rig.Said.Clear();
            }
            items++;
        }
        // Eight have no icon (line 0x1C), and the effects have numbers their texts have no place for (0x10A); both are said by retail too.
        Assert.Equal((5530, "266 x5546, 28 x8"), (items, string.Join(", ", said.Select(p => p.Key + " x" + p.Value)) + (properties < 9 * 7 * items ? " few" : "")));
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePropertiesOfTwoHundredKindsLeaveNoBlockAndNoHandle() => EnbItemPropertyTests.With((rig, world) =>
    {
        world.AddPlayer();
        var catalog = Installed();
        var data = Cargo(world);
        Put(&world.Cargo(0)->BuilderName, "Ann");
        EnbItemsTestWorld.Set(&world.Cargo(0)->Quality, 1.5f);
        EnbItemsTestWorld.Set(&world.Cargo(0)->Structure, 0.5f);
        var items = new EnbItemDefinition[200];
        for (int i = 0; i < items.Length; i++) items[i] = Insert(world, catalog, i * (catalog.RecordCount / items.Length));
        int at = 0;
        void Next()
        {
            var visitor = new Count { Met = true };
            new EnbItemPropertyBuilder(world, items[at], data, 0).Enumerate(ref visitor);
            at = (at + 1) % items.Length;
        }
        var report = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = null;
        try
        {
            for (int i = 0; i < items.Length; i++) Next();
            var (used, handles) = (Used, EnbManagedHandles.Live);
            for (int i = 0; i < items.Length; i++)
            {
                Next();
                Assert.Equal((i, used, handles), (i, Used, EnbManagedHandles.Live));
            }
            EnbAllocations.None(items.Length, Next);
            Assert.Equal((used, handles), (Used, EnbManagedHandles.Live));
        }
        finally { EnbRetailReport.DiagnosticManager = report; }

        // The making stops halfway: nothing is left either.
        int live = EnbManagedHandles.Live;
        for (int stop = 0; stop < 12; stop++)
        {
            var visitor = new Stops { After = stop };
            try { new EnbItemPropertyBuilder(world, items[0], data, 0).Enumerate(ref visitor); }
            catch (InvalidOperationException) { }
            Assert.True(live == EnbManagedHandles.Live, stop.ToString());
        }
        data.ReleaseRef();
    });

    private struct Stops : IEnbItemPropertyVisitor
    {
        public int After;

        public void Take(EnbItemProperty* p)
        {
            if (After-- == 0) throw new InvalidOperationException();
        }
    }
}
