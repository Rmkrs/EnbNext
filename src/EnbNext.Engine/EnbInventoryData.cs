using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Whose items a window shows (+0x50 of <see cref="EnbInventoryData"/>).</summary>
public enum EnbInventoryKind
{
    Cargo = 1, Equipped = 2, Vault = 3, Vendor = 4, TargetEquipped = 5, TargetCargo = 6, ManufactureTarget = 0xC, ManufactureComponents = 0xD, ManufactureOverride = 0xE, Trade = 0x10, PartnerTrade = 0x11, Harvestable = 0x12,
    Reward = 0x13, Overflow = 0x14,
}

/// <summary>The items of a window (inv_data.cpp; 0x18C bytes, vtable 00AFC9B0, over <see cref="EnbSlotDataBase"/>): the list of its kind, the ammunition beside the ship's equipment, and which of the items are shown. Type: +0x18C. </summary>
public sealed unsafe class EnbInventoryData : EnbSlotDataBase
{
    /// <summary>00B8FDC4: inv_data.cpp.</summary>
    private const uint File = 0x00B8FDC4;

    /// <summary>+0x50</summary>
    public readonly EnbInventoryKind Kind50;
    /// <summary>+0x54: the items; +0xD8: the ammunition of the weapons, a slot for each of the equipment.</summary>
    public EnbInventoryPeek Items54, AmmoD8;
    /// <summary>+0x15C: the types of items that are shown, a bit for each; -1 all.</summary>
    public uint Filter15C = uint.MaxValue;
    /// <summary>+0x160: the types there are among those that were looked at.</summary>
    public uint Types160;
    /// <summary>+0x164: when there are any, only these kinds of items are shown.</summary>
    private EnbHeapHashSet _only164;
    // +0x180: which slots could be used when the lists were made.
    private EnbHeapVector<byte> _usable180;

    private static readonly byte* s_none = EnbInternedText.Empty;
    private static readonly byte*[] s_names = MakeNames();

    private static byte*[] MakeNames()
    {
        var names = new byte*[0x15];
        names[1] = EnbInternedText.Intern("Inventory.Cargo"u8);
        names[2] = EnbInternedText.Intern("Inventory.Equipped"u8);
        names[3] = EnbInternedText.Intern("SecureInventory"u8);
        names[4] = EnbInternedText.Intern("VendorInventory"u8);
        names[5] = EnbInternedText.Intern("Equipped"u8);
        names[6] = EnbInternedText.Intern("Cargo"u8);
        names[0xC] = EnbInternedText.Intern("ManufactureTarget"u8);
        names[0xD] = EnbInternedText.Intern("ManufactureComponents"u8);
        names[0xE] = EnbInternedText.Intern("ManufactureOverride"u8);
        names[0x10] = names[0x11] = EnbInternedText.Intern("Inventory.PlayerTrade"u8);
        names[0x12] = EnbInternedText.Intern("HarvestableResources"u8);
        names[0x13] = EnbInternedText.Intern("RewardInventory"u8);
        names[0x14] = EnbInternedText.Intern("OverflowInventory"u8);
        return names;
    }

    /// <summary>The name of the hold in the tree of the ship.</summary>
    internal static byte* NameOfHold => s_names[(int)EnbInventoryKind.Cargo];

    private static readonly byte* s_ammo = EnbInternedText.Intern("Inventory.Ammo"u8);

    /// <summary>GetInventoryAuxDataCollectionName 00689100(kind, 0 the items or 1 the ammunition) (cdecl): "" for a list that kind has not; no such kind is asserted (line 0x157).</summary>
    private static byte* NameOf(EnbInventoryKind kind, bool ammo)
    {
        var name = (uint)kind < (uint)s_names.Length ? s_names[(int)kind] : null;
        if (name == null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x157);
            return s_none;
        }
        return !ammo ? name : kind == EnbInventoryKind.Equipped ? s_ammo : s_none;
    }

    /// <summary>ConstructInventoryCollectionBinding 00688410(kind, client) (RET 8).</summary>
    public EnbInventoryData(EnbInventoryKind kind, IEnbInterfaceClient? client) : base(client, 0x18C)
    {
        Kind50 = kind;
        Items54.Construct(client, NameOf(kind, false), kind == EnbInventoryKind.Equipped);
        AmmoD8.Construct(client, NameOf(kind, true), false);
        _only164.Construct(100);
        _usable180.Construct();
    }

    /// <summary>006886D0.</summary>
    protected override void Destruct()
    {
        _usable180.Destruct();
        _only164.Destruct();
        AmmoD8.Destruct();
        Items54.Destruct();
        base.Destruct();
    }

    /// <summary>00688870(types, only these) (RET 8): what is shown from now on, looked at anew at once. <paramref name="only"/> null: every kind; an empty one: none.</summary>
    public void SetFilter(uint types, EnbHeapHashSet* only)
    {
        Filter15C = types;
        if (only == null) _only164.Clear();
        else
        {
            _only164.Assign(in *only);
            if (_only164.Count == 0) _only164.Insert(uint.MaxValue);
        }
        Refresh();
    }

    /// <summary>vt+0x18 00688B50.</summary>
    public override bool IsNew18() => Items54.IsNew() || AmmoD8.IsNew();

    /// <summary>vt+0x1C 006889F0 (raw): the tree of the kind: the player's own, or that of an object, which it then listens to: the ship's, the target's, the manufacturing lab's, the trade partner's. An object it still has is asserted
    /// (line 0x61), so is no such kind (0x8F). A tree without the list is an answer too, one without items.</summary>
    protected override EnbAuxDataObject* Find1C()
    {
        if (Object04 is not null) EnbRetailReport.ReportAssertionFailure(0x00B8FDB0, File, 0x61);
        EnbAuxDataObject* tree = null;
        EnbClientGameObject? obj = null;
        var client = Client20;
        switch (Kind50)
        {
            case EnbInventoryKind.Cargo:
            case EnbInventoryKind.Equipped:
            case EnbInventoryKind.Trade:
                obj = client?.GetObject1130();
                break;
            case EnbInventoryKind.Vault:
            case EnbInventoryKind.Vendor:
            case EnbInventoryKind.Reward:
            case EnbInventoryKind.Overflow:
                if (client is not null) tree = client.PlayerTree12C0;
                break;
            case EnbInventoryKind.TargetEquipped:
            case EnbInventoryKind.TargetCargo:
            case EnbInventoryKind.Harvestable:
                obj = client?.GetCurrentTarget00744FE0();
                break;
            case EnbInventoryKind.ManufactureTarget:
            case EnbInventoryKind.ManufactureComponents:
            case EnbInventoryKind.ManufactureOverride:
                obj = client?.GetManufacturingLab0074BF80();
                break;
            case EnbInventoryKind.PartnerTrade:
                obj = client?.GetObject1134();
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x8F);
                return null;
        }
        if (obj is not null)
        {
            tree = obj.AuxDataTree;
            if (tree != null) Listen(obj);
        }
        Items54.Bind(tree);
        AmmoD8.Bind(tree);
        return tree;
    }

    // 00688F70 (decompile): other slots can be used than when it was looked at last; what can be used is kept.
    private bool TakeUsable()
    {
        EnbHeapVector<byte> now = default;
        now.Construct();
        for (int i = 0; i < Items54.Count44; i++) now.Append((byte)(Items54.GetItemId(i) != -2 ? 1 : 0));
        bool same = now.Entries.SequenceEqual(_usable180.Entries);
        if (same) now.Destruct();
        else
        {
            _usable180.Destruct();
            _usable180 = now;
        }
        return !same;
    }

    /// <summary>vt+0x20 00688B90 (raw up to the insert at 00688CC0): the lists made anew when other slots can be used than before; what is shown is chosen then, so a new item in a slot is not looked at with the filter before that or <see cref="EnbSlotDataBase.Refresh"/>.
    /// A slot that cannot be used, and one the filter leaves out, is an empty place in <see cref="EnbSlotDataBase.Items30"/> and is not in <see cref="EnbSlotDataBase.Keys40"/>.</summary>
    protected override bool Fill20()
    {
        if (!TakeUsable()) return false;
        base.Clear();
        Types160 = 0;
        int shown = 0;
        for (int i = 0; i < Items54.Count44; i++)
        {
            int id = Items54.GetItemId(i);
            bool show = id != -2 && Filter15C == uint.MaxValue;
            if (id != -2 && id != -1 && Items54.FindItem(i, true) is { } item && Items54.State80 != EnbPeekState.None)
            {
                uint type = item.ItemType0C == -1 ? 0 : 1u << (item.ItemType0C & 0x1F);
                Types160 |= type;
                if ((Filter15C & type) == type) show = _only164.Count == 0 || _only164.Contains((uint)id);
            }
            if (!show)
            {
                Items30.Append(-1);
                continue;
            }
            Keys40.Append(i);
            Items30.Append(shown++);
        }
        return true;
    }

    /// <summary>vt+0x24 00688EF0 (raw): the lists of the tree there is, which is none when this is called.</summary>
    public override void Clear()
    {
        Types160 = 0;
        _usable180.Clear();
        Items54.Bind(AuxData24);
        AmmoD8.Bind(AuxData24);
        base.Clear();
    }
}
