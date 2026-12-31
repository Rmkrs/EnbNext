using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The fields of an item in a slot (inv_data_peek.cpp), the items of a window (inv_data.cpp) and the kinds of items the client knows (00831340).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInventoryDataTests : IDisposable
{
    private sealed class Client : IEnbInterfaceClient
    {
        public EnbClientGameObject? Ship, Partner, Target, Lab;
        public EnbAuxDataObject* Tree;
        public EnbClientBase? World;
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => null!;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public EnbClientGameObject? GetObject1130() => Ship;
        public EnbClientGameObject? GetObject1134() => Partner;
        public EnbClientGameObject? GetCurrentTarget00744FE0() => Target;
        public EnbClientGameObject? GetManufacturingLab0074BF80() => Lab;
        public EnbAuxDataObject* PlayerTree12C0 => Tree;
        public EnbItemDefinition? FindItem(uint id) => World!.FindItem(id);
    }

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _filesBefore = EnbClientGameObject.Files;
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly List<int> _lines = [], _told = [];
    private readonly Client _client = new();
    private readonly EnbClientBase _world;

    public EnbInventoryDataTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbItemsTestWorld.ForgetBasset();
        EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles("[BASE-7]\r\nIcon=strip.tga\r\nWidth=32\r\nHeight=16\r\n[BASE-8]\r\nIcon=strip.tga\r\n[BASE-9]\r\nWidth=3\r\n[BASE-11]\r\nIcon=strip.tga\r\nWidth=64\r\nHeight=8\r\n[BASE-12]\r\nIcon=strip.tga\r\nWidth=0\r\nHeight=100000\r\n");
        _world = _client.World = new EnbClientBase();
        _lines.Clear(); // no splines there
    }

    public void Dispose()
    {
        _world.Destroy();
        EnbItemsTestWorld.ForgetBasset();
        EnbClientGameObject.Files = _filesBefore;
        _setup.Dispose();
        EnbRetailReport.DiagnosticManager = _reportBefore;
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static EnbHeapString Text(string value)
    {
        EnbHeapString text = default;
        fixed (byte* p = Encoding.Latin1.GetBytes(value + "\0")) text.Construct(p);
        return text;
    }

    private EnbItemDefinition AddItem(uint id, int type, int icon = -1, string name = "", EnbItemInfo* info = null)
    {
        EnbHeapString a = Text(name), b = Text("what it is"), c = Text("who makes it");
        var item = new EnbItemDefinition(id, 1, 2, info, 3, icon, type, 4, 5, 6, 7, 8, in a, in b, in c);
        a.Destruct();
        b.Destruct();
        c.Destruct();
        Assert.Equal(icon, item.IconAsset);
        _world.Items.Insert(item, id);
        return item;
    }

    private EnbClientGameObject NewShip()
    {
        var ship = new EnbClientGameObject(_world, 0, 1);
        Assert.True(ship.AuxDataTree != null);
        return ship;
    }

    // A ship without bones says so when it goes (0072CC10, line 0x27B).
    private void Remove(EnbClientGameObject ship)
    {
        ship.Destroy();
        _lines.RemoveAll(line => line == 0x27B);
    }

    private static EnbInventoryAuxData* InventoryOf(EnbClientGameObject ship) => &((EnbShipAuxData*)ship.AuxDataTree)->Inventory;

    private static EnbItemAuxData* Cargo(EnbClientGameObject ship, int slot) => (EnbItemAuxData*)InventoryOf(ship)->Cargo.Begin[slot];
    private static EnbEquippedItemAuxData* Equipped(EnbClientGameObject ship, int slot) => (EnbEquippedItemAuxData*)InventoryOf(ship)->Equipped.Begin[slot];

    // The value came with an update: it and all above it are new.
    private static void Set<T>(EnbAuxDataValue<T>* value, T to) where T : unmanaged
    {
        value->Value = to;
        value->Property.Vt->FinalizeIncomingUpdate(&value->Property, &value->Property);
    }

    private static void Known(EnbClientGameObject ship) => ship.NormalizeAuxData();

    private delegate void Reader(EnbHeapString* into, int slot);

    private static string Read(Reader read, int slot)
    {
        EnbHeapString text = default;
        read(&text, slot);
        string s = text.ToString();
        text.Destruct();
        return s;
    }

    // ---- the fields of an item ----

    [Fact]
    public void TheFieldsOfAnItemAreFoundByTheirNames()
    {
        var ship = NewShip();
        EnbInventoryPeek peek = default;
        peek.Construct(_client, EnbInternedText.Intern("Inventory.Equipped"u8), true);
        Assert.Equal((EnbPeekState.None, 0, -2), (peek.State80, peek.Count44, peek.GetItemId(0)));
        InventoryOf(ship)->Mounts.Property.State = 1;
        peek.Bind(ship.AuxDataTree);
        Assert.Equal(20, peek.Count44);
        Assert.Empty(_lines);
        Assert.False(peek.IsNew());

        var slot = Equipped(ship, 3);
        Set(&slot->Item.ItemTemplateID, 77);
        Set(&slot->Item.StackCount, 9);
        Set(&slot->Item.AveCost, 1.5f);
        Set(&slot->Item.Structure, 0.25f);
        Set(&slot->Item.Quality, 1.25f);
        Set(&slot->TargetRange, 900f);
        Set(&slot->ItemState, (EnbItemState)4);
        slot->Item.Price.Value = 0x123456789A;
        slot->Item.Price.Property.State = 2;
        slot->ReadyTime.Value = 0x1000000001;
        slot->ReadyTime.Property.State = 2;
        Set(&slot->Effects.Range, 400f);
        Set(&slot->Effects.Usage, (EnbAbilityUsage)2);
        Set(&slot->Effects.Targets, (EnbAbilityTargets)3);
        Set(&slot->Effects.Validity, (EnbAbilityValidity)5);
        Assert.Equal((77, 9, 0x123456789AUL, 1.5f, 0.25f), (peek.GetItemId(3), peek.GetStackCount(3), peek.GetPrice(3), peek.GetAverageCost(3), peek.GetStructure(3)));
        Assert.Equal((1.25f, 900f, (EnbItemState)4, 0x1000000001L), (peek.GetQuality(3), peek.GetTargetRange(3), peek.GetItemState(3), peek.GetReadyTime(3)));
        Assert.Equal((400f, (EnbAbilityUsage)2, (EnbAbilityTargets)3, (EnbAbilityValidity)5), (peek.GetEffectRange(3), peek.GetEffectUsage(3), peek.GetEffectTargets(3), peek.GetEffectValidity(3)));

        // New, known, not valid: the value is the same, what is said of it is not.
        Assert.Equal((77, EnbPeekState.New, true, true, false), (peek.GetItemId(3), peek.State80, peek.IsNew(), peek.IsNew(3), peek.IsNew(4)));
        Known(ship);
        Assert.Equal((77, EnbPeekState.Known, false, false), (peek.GetItemId(3), peek.State80, peek.IsNew(), peek.IsNew(3)));
        slot->Item.ItemTemplateID.Property.State = 0;
        Assert.Equal((77, EnbPeekState.None), (peek.GetItemId(3), peek.State80));

        // Behind the end, and no list.
        Assert.Equal((-2, 0, 0UL, 0f, 0L), (peek.GetItemId(20), peek.GetStackCount(-1), peek.GetPrice(20), peek.GetQuality(20), peek.GetReadyTime(20)));
        Assert.Equal(EnbPeekState.None, peek.State80);
        Assert.Equal(((EnbAbilityUsage)0, (EnbAbilityTargets)0, (EnbAbilityValidity)0x100), (peek.GetEffectUsage(20), peek.GetEffectTargets(20), peek.GetEffectValidity(20)));
        Assert.Empty(_lines);
        Assert.Equal(0f, peek.GetEffectRange(20));
        Assert.Equal([0xB8], _lines);
        _lines.Clear();
        peek.Bind(null);
        Assert.Equal((-2, 0, false, false), (peek.GetItemId(3), peek.Count44, peek.IsNew(), peek.IsNew(3)));
        peek.Destruct();
        Remove(ship);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheTextsOfAnItem()
    {
        var ship = NewShip();
        EnbInventoryPeek peek = default;
        peek.Construct(_client, EnbInternedText.Intern("Inventory.Cargo"u8), false);
        peek.Bind(ship.AuxDataTree);
        Assert.Equal(("", "", "", ""), (Read(peek.GetInstanceInfo, 0), Read(peek.GetActivatedEffectInfo, 0), Read(peek.GetEquipEffectInfo, 0), Read(peek.GetBuilderName, 0)));
        Assert.Empty(_lines);
        fixed (byte* info = "7:3\0"u8, use = "1^2\0"u8, equip = "4^5\0"u8, name = "Maker\0"u8)
        {
            var item = Cargo(ship, 2);
            byte*[] before = [item->InstanceInfo.Value, item->InstanceActivatedEffectInfo.Value, item->InstanceEquipEffectInfo.Value, item->BuilderName.Value];
            item->InstanceInfo.Value = info;
            item->InstanceActivatedEffectInfo.Value = use;
            item->InstanceEquipEffectInfo.Value = equip;
            item->BuilderName.Value = name;
            Assert.Equal(("7:3", "1^2", "4^5", "Maker"), (Read(peek.GetInstanceInfo, 2), Read(peek.GetActivatedEffectInfo, 2), Read(peek.GetEquipEffectInfo, 2), Read(peek.GetBuilderName, 2)));
            item->InstanceInfo.Value = before[0];
            item->InstanceActivatedEffectInfo.Value = before[1];
            item->InstanceEquipEffectInfo.Value = before[2];
            item->BuilderName.Value = before[3];
        }
        // Not there: asserted and reported, and an empty text where retail reads one at 0.
        Assert.Equal(("", "", "", ""), (Read(peek.GetInstanceInfo, 40), Read(peek.GetActivatedEffectInfo, 40), Read(peek.GetEquipEffectInfo, 40), Read(peek.GetBuilderName, 40)));
        Assert.Equal([0x20, 0xA0, 0x20, 0xA8, 0x20, 0xB0, 0x20, 0x10A], _lines);
        _lines.Clear();

        // The cargo has none of what only equipment has.
        Assert.Equal((0f, 0L, (EnbItemState)0), (peek.GetTargetRange(2), peek.GetReadyTime(2), peek.GetItemState(2)));
        Assert.Empty(_lines);
        // Fields of another class than their names say: asserted, and the default.
        for (int i = 0; i < EnbInventoryPeek.FieldCount; i++) peek.Fields48[i] = i is EnbInventoryPeek.BuilderName or EnbInventoryPeek.InstanceInfo ? 0 : 9;
        Assert.Equal((-2, 0, 0UL, 0f, 0L), (peek.GetItemId(2), peek.GetStackCount(2), peek.GetPrice(2), peek.GetQuality(2), peek.GetReadyTime(2)));
        Assert.Equal([0xC3, 0xC3, 0xD1, 0xC3, 0xF7], _lines);
        Assert.Equal(EnbPeekState.None, peek.State80);
        _lines.Clear();
        Assert.Equal("", Read(peek.GetInstanceInfo, 2));
        Assert.Equal([0xA0], _lines);
        _lines.Clear();
        // An item with fewer fields than the first one.
        peek.Fields48[EnbInventoryPeek.StackCount] = 1;
        Set(&Cargo(ship, 2)->StackCount, 5);
        Assert.Equal(5, peek.GetStackCount(2));
        Cargo(ship, 2)->Object.End -= 9;
        Assert.Equal((0, 0x174), (peek.GetStackCount(2), Assert.Single(_lines)));
        Cargo(ship, 2)->Object.End += 9;
        peek.Destruct();
        Remove(ship);
    }

    [Fact]
    public void ASlotOfTheShipHasItsMount()
    {
        var ship = NewShip();
        EnbInventoryPeek peek = default;
        peek.Construct(_client, EnbInternedText.Intern("Inventory.Equipped"u8), true);
        peek.Bind(ship.AuxDataTree); // mounts that are not valid yet
        Assert.Equal([0x68], _lines);
        Assert.True(peek.Mounts40 == null);
        Set(&Equipped(ship, 1)->Item.ItemTemplateID, -2);
        Set(&Equipped(ship, 2)->Item.ItemTemplateID, 77);
        Assert.Equal((-1, -1, 0, 0), (peek.GetMount(0), peek.GetMount(2), peek.GetMount(1), peek.GetMount(20)));
        Assert.Equal(EnbPeekState.None, peek.State80);
        _lines.Clear();

        var mount = (EnbAuxDataValue<EnbShipMount>*)InventoryOf(ship)->Mounts.Begin[5];
        Set(mount, new EnbShipMount { Value0 = 6, Value4 = 7, Value8 = 8 });
        peek.Bind(ship.AuxDataTree);
        Assert.Empty(_lines);
        Assert.Equal((6, EnbPeekState.New), (peek.GetMount(5), peek.State80));
        Known(ship);
        Assert.Equal((6, EnbPeekState.Known), (peek.GetMount(5), peek.State80));
        // More slots than mounts.
        InventoryOf(ship)->Mounts.End -= 2;
        Assert.Equal((-1, 0x5D), (peek.GetMount(19), Assert.Single(_lines)));
        InventoryOf(ship)->Mounts.End += 2;
        _lines.Clear();

        // A list without a slot, where retail reads its first.
        var cargo = &InventoryOf(ship)->Cargo;
        var end = cargo->End;
        cargo->End = cargo->Begin;
        EnbInventoryPeek none = default;
        none.Construct(_client, EnbInternedText.Intern("Inventory.Cargo"u8), false);
        none.Bind(ship.AuxDataTree);
        Assert.Equal((0, -1), (none.Count44, none.Fields48[0]));
        cargo->End = end;
        peek.Destruct();
        Remove(ship);
        Assert.Empty(_lines);
    }

    // ---- the kinds of items ----

    [Fact]
    public void TheClientKnowsTheKindsOfItems()
    {
        var nothing = _world.FindItem(uint.MaxValue)!;
        Assert.Equal(("Null Item", "", "", null), (nothing.Name14.ToString(), nothing.Text24.ToString(), nothing.Text34.ToString(), nothing.Icon10));
        Assert.Equal((uint.MaxValue, -1, -1, -1, -1, 0, 0, 1, 0, 0), (nothing.Id00, nothing.Category04, nothing.Subcategory08, nothing.ItemType0C, nothing.GameBasset44, nothing.TechLevel48, nothing.Cost4C, nothing.MaxStack50, nothing.EffectUsage54, nothing.Flags58));
        Assert.True(nothing.Info5C != null);
        Assert.Null(nothing.GetIconTexture());
        Assert.Null(_world.FindItem(5));

        // basset.ini stays once it is read.
        if (EnbItemDefinition.Basset.IsNull)
        {
            EnbItemDefinition.Basset = new EnbIniClass();
            EnbItemDefinition.Basset.LoadFile(EnbClientGameObject.Files!, "basset.ini");
        }
        uint before = Used;
        var info = EnbItemInfo.Create();
        var item = AddItem(5, 10, 7, "A thing", info);
        Assert.Equal((item, "A thing", "what it is", "who makes it"), (_world.FindItem(5), item.Name14.ToString(), item.Text24.ToString(), item.Text34.ToString()));
        Assert.Equal((5u, 1, 2, 10, 3, 4, 5, 6, 7, 8), (item.Id00, item.Category04, item.Subcategory08, item.ItemType0C, item.GameBasset44, item.TechLevel48, item.Cost4C, item.MaxStack50, item.EffectUsage54, item.Flags58));
        Assert.Equal((true, 2), (item.Info5C == info, info->Counted.RefCount));
        EnbHeapRefCountClass.ReleaseRef(&info->Counted);
        int held = EnbRenderObjFunctions.GetTexture(item.Icon10, 0)!.RefCount;
        var texture = item.GetIconTexture()!;
        Assert.Equal(held + 1, texture.RefCount); // counted for the caller
        Assert.Same(EnbRenderObjFunctions.GetTexture(item.Icon10, 0), texture);
        texture.ReleaseRef();
        Assert.Null(AddItem(6, 10, 9).Icon10); // no "Icon"
        Assert.Null(AddItem(7, 10, 10).Icon10); // no section
        var wide = AddItem(5 + 0x101, 10, 8); // the size of the picture; in the same bucket
        Assert.NotNull(wide.Icon10);
        Assert.NotEqual(PlaceOf(item), PlaceOf(wide));
        Assert.Equal(PlaceOf(AddItem(8, 10, 11)), PlaceOf(wide)); // the texture of strip.tga is 64 x 8
        Assert.Empty(_lines);
        Assert.Equal((PlaceOf(wide), 2), (PlaceOf(AddItem(9, 10, 12)), _lines.Count)); // no size at all, and a senseless one
        _lines.Clear();
        Assert.Equal((item, wide), (_world.FindItem(5), _world.FindItem(5 + 0x101)));
        var icon = item.Icon10!;
        _world.DeleteItems();
        Assert.Equal((true, null, null), (icon.Freed, _world.FindItem(5), _world.FindItem(uint.MaxValue)));
        Assert.True(Used < before);
        Assert.Empty(_lines);

        // A client takes its items along.
        before = Used;
        var other = new EnbClientBase();
        Assert.NotNull(other.FindItem(uint.MaxValue));
        other.Destroy();
        Assert.Equal(before, Used);
        _lines.Clear();
    }

    private static System.Numerics.Vector3 PlaceOf(EnbItemDefinition item)
    {
        ref readonly var box = ref item.Icon10!.GetBoundingBox();
        return box.Extent;
    }

    [Fact]
    public void TheItemOfASlot()
    {
        var ship = NewShip();
        var item = AddItem(77, 3);
        EnbInventoryPeek peek = default;
        peek.Construct(_client, EnbInternedText.Intern("Inventory.Cargo"u8), false);
        peek.Bind(ship.AuxDataTree);
        Set(&Cargo(ship, 0)->ItemTemplateID, 77);
        Set(&Cargo(ship, 1)->ItemTemplateID, -1);
        Set(&Cargo(ship, 2)->ItemTemplateID, -2);
        Assert.Equal((item, item), (peek.FindItem(0, false), peek.FindItem(0, true)));
        Assert.Equal((null, _world.FindItem(uint.MaxValue)), (peek.FindItem(1, false), peek.FindItem(1, true)));
        Assert.Equal((null, null, null), (peek.FindItem(2, true), peek.FindItem(3, true), peek.FindItem(40, true)));
        Assert.Empty(_lines);
        Set(&Cargo(ship, 3)->ItemTemplateID, 78); // one the client has not heard of
        Assert.Same(_world.FindItem(uint.MaxValue), peek.FindItem(3, false));
        Assert.Equal([0x122], _lines);
        Remove(ship);
    }

    // ---- the items of a window ----

    private static int[] Shown(EnbInventoryData data) => [.. Enumerable.Range(0, data.Items30.Count).Select(data.GetItem)];
    private static int[] Keys(EnbInventoryData data) => [.. Enumerable.Range(0, data.GetSlotCount()).Select(data.GetKey)];

    private static void OnTold(object target, ref EnbSlotDataChangeEvent e, nuint key, object? sender) => ((EnbInventoryDataTests)target)._told.Add(e.Kind);

    private int[] Told()
    {
        int[] told = [.. _told];
        _told.Clear();
        return told;
    }

    [Fact]
    public void AWindowShowsTheSlotsThatCanBeUsed()
    {
        var ship = _client.Ship = NewShip();
        for (int i = 0; i < 40; i++) Set(&Cargo(ship, i)->ItemTemplateID, i < 6 ? -1 : -2);
        var weapon = AddItem(70, 3);
        AddItem(71, 5);
        AddItem(72, -1);
        Set(&Cargo(ship, 1)->ItemTemplateID, 70);
        Set(&Cargo(ship, 2)->ItemTemplateID, 71);
        Set(&Cargo(ship, 4)->ItemTemplateID, 72);
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, _client);
        EnbSlotSignals.Map.Connect<EnbSlotDataChangeEvent>(data.SignalKey, this, OnTold);
        Assert.True(data.Step());
        Assert.Equal([2], Told());
        Assert.Equal((ship, (1u << 3) | (1u << 5)), (data.Object04, data.Types160));
        Assert.Equal([0, 1, 2, 3, 4, 5], Keys(data));
        Assert.Equal([0, 1, 2, 3, 4, 5, .. Enumerable.Repeat(-1, 34)], Shown(data));

        // Another item in a slot is new contents; another number of slots is new slots.
        Known(ship);
        Assert.False(data.Step());
        Set(&Cargo(ship, 0)->ItemTemplateID, 70);
        Assert.True(data.Step());
        Assert.Equal([1], Told());
        Set(&Cargo(ship, 6)->ItemTemplateID, -1);
        Set(&Cargo(ship, 1)->ItemTemplateID, -2);
        Assert.True(data.Step());
        Assert.Equal([2], Told());
        Assert.Equal([0, 2, 3, 4, 5, 6], Keys(data));
        Assert.Equal([0, -1, 1, 2, 3, 4, 5, -1], Shown(data)[..8]);
        Assert.Same(weapon, data.Items54.FindItem(data.GetKey(0), false));

        // Only a type: the empty slots go too; an item without a type is of every type.
        data.SetFilter(1u << 5, null);
        Assert.Equal([2], Told());
        Assert.Equal([2, 4], Keys(data));
        Assert.Equal([-1, -1, 0, -1, 1, -1, -1, -1], Shown(data)[..8]);
        // Only some kinds of a type, all of them, and none.
        EnbHeapHashSet only = default;
        only.Construct(3);
        only.Insert(72);
        only.Insert(70);
        data.SetFilter(1u << 5, &only);
        Assert.Equal([4], Keys(data));
        data.SetFilter(uint.MaxValue, &only);
        Assert.Equal([0, 3, 4, 5, 6], Keys(data)); // the empty slots are shown, for no type is asked for
        only.Clear();
        data.SetFilter(1u << 5, &only);
        Assert.Empty(Keys(data));
        data.SetFilter(uint.MaxValue, null);
        Assert.Equal([0, 2, 3, 4, 5, 6], Keys(data));
        only.Destruct();
        Told();

        // The ship goes.
        _client.Ship = null;
        Remove(ship);
        Assert.Equal([2], Told());
        Assert.Equal((0, 0, 0u, false), (data.GetSlotCount(), data.Items54.Count44, data.Types160, data.Step()));
        EnbSlotSignals.Map.Disconnect<EnbSlotDataChangeEvent>(data.SignalKey, this, OnTold);
        data.ReleaseRef();
        Assert.Empty(_lines);
    }

    [Fact]
    public void EachKindHasItsListAndItsObject()
    {
        var ship = _client.Ship = NewShip();
        var other = NewShip();
        var player = EnbRetailHeap.AllocateMemory<EnbLocalPlayerAuxData>();
        EnbLocalPlayerAuxData.Construct(player, 0);
        _client.Tree = &player->Object;
        var lab = _client.Lab = new EnbClientGameObject(_world, 0x27, 9);
        var hulk = new EnbClientGameObject(_world, 0x19, 10);
        var rock = new EnbClientGameObject(_world, 0x26, 11);
        InventoryOf(ship)->Mounts.Property.State = 1;
        (EnbInventoryKind Kind, EnbClientGameObject? Target, EnbClientGameObject? Object)[] all =
        [
            (EnbInventoryKind.Cargo, null, ship), (EnbInventoryKind.Equipped, null, ship), (EnbInventoryKind.Vault, null, null), (EnbInventoryKind.Vendor, null, null), (EnbInventoryKind.TargetEquipped, hulk, hulk),
            (EnbInventoryKind.TargetCargo, hulk, hulk), (EnbInventoryKind.ManufactureTarget, null, lab), (EnbInventoryKind.ManufactureComponents, null, lab), (EnbInventoryKind.ManufactureOverride, null, lab),
            (EnbInventoryKind.Trade, null, ship), (EnbInventoryKind.PartnerTrade, null, other), (EnbInventoryKind.Harvestable, rock, rock), (EnbInventoryKind.Reward, null, null), (EnbInventoryKind.Overflow, null, null),
        ];
        _client.Partner = other;
        foreach (var (kind, target, obj) in all)
        {
            _client.Target = target;
            var data = new EnbInventoryData(kind, _client);
            Assert.True(data.Step(), kind.ToString());
            Assert.Equal((kind, obj), (kind, data.Object04));
            Assert.True(data.Items54.List38 != null && data.Items54.Count44 > 0, kind + " has no list");
            Assert.Equal((kind, kind == EnbInventoryKind.Equipped), (kind, data.AmmoD8.List38 != null));
            Assert.Equal((kind, kind == EnbInventoryKind.Equipped), (kind, data.Items54.Mounts40 != null));
            data.ReleaseRef();
        }
        Assert.Empty(_lines);

        // The ammunition alone is news as well.
        var equipment = new EnbInventoryData(EnbInventoryKind.Equipped, _client);
        Assert.True(equipment.Step());
        Known(ship);
        Assert.False(equipment.Step());
        InventoryOf(ship)->Ammo.Property.State = 2;
        Assert.True(equipment.Step());
        equipment.ReleaseRef();

        // Nobody there, an object without a tree, and no such kind.
        _client.Ship = null;
        _client.Tree = null;
        foreach (var kind in (EnbInventoryKind[])[EnbInventoryKind.Cargo, EnbInventoryKind.Vault])
        {
            var data = new EnbInventoryData(kind, _client);
            Assert.False(data.Step());
            data.ReleaseRef();
        }
        _client.Ship = new EnbClientGameObject();
        var bare = new EnbInventoryData(EnbInventoryKind.Cargo, _client);
        Assert.Equal((false, null), (bare.Step(), bare.Object04));
        bare.ReleaseRef();
        Assert.Empty(_lines);
        var wrong = new EnbInventoryData((EnbInventoryKind)7, _client);
        Assert.False(wrong.Step());
        Assert.Equal([0x157, 0x157, 0x8F], _lines);
        wrong.ReleaseRef();
        foreach (var obj in (EnbClientGameObject[])[ship, other, lab, hulk, rock, _client.Ship]) obj.Destroy();
        EnbAuxDataTrees.Delete(&player->Object);
    }

    [Fact]
    public void AHundredLeaveNothingBehindAndAFrameNothingAtAll()
    {
        var ship = _client.Ship = NewShip();
        Set(&Cargo(ship, 0)->ItemTemplateID, -1);
        EnbHeapHashSet only = default;
        only.Construct(10);
        for (uint i = 0; i < 9; i++) only.Insert(i);
        void Round()
        {
            var data = new EnbInventoryData(EnbInventoryKind.Cargo, _client);
            data.Step();
            var local = only;
            data.SetFilter(4, &local);
            data.ReleaseRef();
        }
        Round();
        var (used, handles) = (Used, EnbManagedHandles.Live);
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal((used, handles), (Used, EnbManagedHandles.Live));
        only.Destruct();

        var frame = new EnbInventoryData(EnbInventoryKind.Cargo, _client);
        frame.Step();
        EnbAllocations.None(200, () =>
        {
            frame.Step(); // new contents each time
            frame.Items54.GetPrice(0);
        });
        frame.ReleaseRef();
        Remove(ship);
    }

    [Fact]
    public void ASetOfNumbersGrows()
    {
        uint before = Used;
        EnbHeapHashSet set = default, copy = default;
        set.Construct(100);
        copy.Construct(1);
        Assert.Equal((193, 53), (set.Buckets.Count, copy.Buckets.Count));
        copy.Insert(12345);
        for (uint i = 0; i < 193; i++) Assert.True(set.Insert(i * 193 + 1)); // all in one bucket
        Assert.False(set.Insert(1));
        Assert.Equal((193, 389), (set.Count, set.Buckets.Count)); // the question for one more grew it
        Assert.True(set.Insert(uint.MaxValue));
        copy.Assign(in set);
        for (uint i = 0; i < 193; i++) Assert.True(set.Contains(i * 193 + 1) && copy.Contains(i * 193 + 1));
        Assert.Equal((true, false, false, 194, 389), (copy.Contains(uint.MaxValue), copy.Contains(2), copy.Contains(12345), copy.Count, copy.Buckets.Count));
        set.Clear();
        Assert.Equal((0, false, 389), (set.Count, set.Contains(1), set.Buckets.Count));
        set.Destruct();
        set.Construct(1);
        foreach (uint value in (uint[])[1, 54, 107]) set.Insert(value); // one bucket of 53
        copy.Assign(in set);
        Assert.Equal((true, true, true, 3), (copy.Contains(1), copy.Contains(54), copy.Contains(107), copy.Count));
        Assert.Equal(107u, ((EnbHeapHashSetNode*)copy.Buckets[1])->Value); // in the same order
        set.Destruct();
        copy.Destruct();
        Assert.Equal((false, before), (set.Contains(1), Used));
    }
}
