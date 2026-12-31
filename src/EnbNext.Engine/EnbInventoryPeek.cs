using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What is known of the value that was read last (+0x80 of <see cref="EnbInventoryPeek"/>).</summary>
public enum EnbPeekState
{
    /// <summary>It came with the last update.</summary>
    New = 0,
    /// <summary>It was there before.</summary>
    Known = 1,
    /// <summary>There is none: the answer is the default.</summary>
    None = 2,
}

/// <summary>One list of items in the AuxData of an object, and the way to the fields of the item in each slot (inv_data_peek.cpp / .h; 0x84 bytes, constructor 00689A80). The windows of items have two of them, others one on the
/// stack. It owns nothing. A slot that is not there, or an item without the field, gives the default and <see cref="EnbPeekState.None"/>. Type: +0x84.</summary>
public unsafe struct EnbInventoryPeek
{
    /// <summary>00B8FFCC: inv_data_peek.cpp; 00B90004: inv_data_peek.h.</summary>
    private const uint File = 0x00B8FFCC, Header = 0x00B90004, False = 0x00B6F5E0, NoItem = 0x00B90088, NoContainer = 0x00B90080;

    /// <summary>The fields it looks for (00B8FEB4), the numbers of <see cref="Fields48"/>.</summary>
    public const int ItemTemplateId = 0, StackCount = 1, Price = 2, AveCost = 3, Structure = 4, ReadyTime = 5, TargetRange = 6, ItemState = 7, Quality = 8, InstanceInfo = 9, ActivatedEffectInfo = 10, EquipEffectInfo = 11,
        BuilderName = 12, Effects = 13, FieldCount = 14;

    private static readonly byte*[] s_names =
    [
        EnbInternedText.Intern("ItemTemplateID"u8), EnbInternedText.Intern("StackCount"u8), EnbInternedText.Intern("Price"u8), EnbInternedText.Intern("AveCost"u8), EnbInternedText.Intern("Structure"u8),
        EnbInternedText.Intern("ReadyTime"u8), EnbInternedText.Intern("TargetRange"u8), EnbInternedText.Intern("ItemState"u8), EnbInternedText.Intern("Quality"u8), EnbInternedText.Intern("InstanceInfo"u8),
        EnbInternedText.Intern("InstanceActivatedEffectInfo"u8), EnbInternedText.Intern("InstanceEquipEffectInfo"u8), EnbInternedText.Intern("BuilderName"u8), EnbInternedText.Intern("Effects"u8),
    ];
    private static readonly byte* s_mounts = EnbInternedText.Intern("Inventory.Mounts"u8);

    /// <summary>+0</summary>
    public IEnbInterfaceClient? Client00;
    /// <summary>+4: the name of the list in the tree; an empty one is never there.</summary>
    public EnbAuxDataName Name04;
    /// <summary>+0x38: the list, null until <see cref="Bind"/> finds it.</summary>
    public EnbAuxDataObject* List38;
    /// <summary>+0x3C: the list has the mounts of the ship beside it; +0x40: those.</summary>
    public bool HasMounts3C;
    public EnbAuxDataObject* Mounts40;
    /// <summary>+0x44: how many slots.</summary>
    public int Count44;
    /// <summary>+0x48: where each field lies in an item of this list, -1 without it.</summary>
    public fixed int Fields48[FieldCount];
    /// <summary>+0x80</summary>
    public EnbPeekState State80;

    /// <summary>ConstructInventoryAuxDataBinding 00689A80(client, name, mounts) (RET 0xC; raw).</summary>
    public void Construct(IEnbInterfaceClient? client, byte* name, bool hasMounts)
    {
        Client00 = client;
        Name04.Construct(name);
        List38 = null;
        HasMounts3C = hasMounts;
        Mounts40 = null;
        Count44 = 0;
        State80 = EnbPeekState.None;
        FindFields();
    }

    /// <summary>00689AD0 (raw).</summary>
    public void Destruct()
    {
        Client00 = null;
        List38 = null;
        Count44 = 0;
        FindFields();
    }

    private static int CountOf(EnbAuxDataObject* list) => (int)(list->End - list->Begin);

    /// <summary>00689AF0(tree) (RET 4; raw): the list in that tree, or none. A list with mounts whose tree has none that are valid is asserted ("Mounts" 00B8FFC4, line 0x68).</summary>
    public void Bind(EnbAuxDataObject* tree)
    {
        List38 = null;
        Count44 = 0;
        Mounts40 = null;
        if (tree != null && *Name04.Text != 0)
        {
            EnbAuxDataProperty* list;
            fixed (EnbAuxDataName* name = &Name04) list = EnbAuxDataLookup.Of(tree)->Find(name);
            if (list != null)
            {
                List38 = list->Vt->AsObject(list);
                if (List38 != null) Count44 = CountOf(List38);
            }
            if (HasMounts3C)
            {
                EnbAuxDataName name = default;
                name.Construct(s_mounts);
                var mounts = EnbAuxDataTrees.FindArray<EnbShipMount>(tree, &name);
                Mounts40 = mounts != null && mounts->Property.State != 0 ? mounts : null;
                if (Mounts40 == null) EnbRetailReport.ReportAssertionFailure(0x00B8FFC4, File, 0x68);
            }
        }
        FindFields();
    }

    /// <summary>BuildInventoryItemFieldIndexCache 0068B0C0 (raw): the first item of the list tells where the fields are. Reported: a list without a first item (line 0x18D) or one that is no object (0x190), a field that is not
    /// there (0x196) or has no name (0x19B). Not as in retail: a list without any slot has no fields, where retail reads its first slot.</summary>
    private void FindFields()
    {
        for (int i = 0; i < FieldCount; i++) Fields48[i] = -1;
        if (List38 == null || Count44 == 0) return;
        var first = *List38->Begin;
        if (first == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoItem, File, 0x18D);
            return;
        }
        var item = first->Vt->AsObject(first);
        if (item == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoContainer, File, 0x190);
            return;
        }
        int count = CountOf(item);
        for (int i = 0; i < count; i++)
        {
            var field = item->Begin[i];
            if (field == null) EnbRetailReport.ReportFailIfTriggered(NoItem, File, 0x196);
            else if (field->Name.Text == null) EnbRetailReport.ReportFailIfTriggered(0x00B90090, File, 0x19B);
            else
            {
                for (int k = 0; k < FieldCount; k++)
                {
                    if (!Same(field->Name.Text, s_names[k])) continue;
                    Fields48[k] = i;
                    break;
                }
            }
        }
    }

    private static bool Same(byte* a, byte* b)
    {
        while (*a == *b)
        {
            if (*a == 0) return true;
            a++;
            b++;
        }
        return false;
    }

    /// <summary>00689C30 (raw): something in the list came with the last update.</summary>
    public readonly bool IsNew() => List38 != null && List38->Property.State > 1;

    /// <summary>00689C60(slot) (RET 4; raw): something in that slot did.</summary>
    public bool IsNew(int slot)
    {
        var item = FindSlot(slot);
        return item != null && item->Property.State > 1;
    }

    // The state of a property that is there: 1 for one that was there before.
    private static EnbPeekState StateOf(uint state) => state < 2 ? EnbPeekState.Known : EnbPeekState.New;

    /// <summary>0068AF20(slot) (RET 4; raw): the item of the slot; null behind the end, and reported for a slot that holds none (line 0x15B) or no object (0x15E).</summary>
    private EnbAuxDataObject* FindSlot(int slot)
    {
        State80 = EnbPeekState.None;
        if (List38 == null || (uint)slot >= (uint)Count44) return null;
        var property = List38->Begin[slot];
        if (property == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoItem, File, 0x15B);
            return null;
        }
        var item = property->Vt->AsObject(property);
        if (item == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoContainer, File, 0x15E);
            return null;
        }
        if (item->Property.State != 0) State80 = StateOf(item->Property.State);
        return item;
    }

    /// <summary>0068AFF0(slot, field) (RET 8; raw): that field of the item in the slot; one that is not valid is given all the same, with the state None. Not there: reported (line 0x174). Not as in retail: an item with fewer
    /// fields than the first one has no field there, where retail reads behind its list.</summary>
    private EnbAuxDataProperty* FindField(int slot, int field)
    {
        State80 = EnbPeekState.None;
        int place = Fields48[field];
        if (place == -1) return null;
        var item = FindSlot(slot);
        if (item == null) return null;
        var property = place < CountOf(item) ? item->Begin[place] : null;
        if (property == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoItem, File, 0x174);
            State80 = EnbPeekState.None;
            return null;
        }
        State80 = property->State != 0 ? StateOf(property->State) : EnbPeekState.None;
        return property;
    }

    // inv_data_peek.h: the value of a field of the class T, or the default; one of another class is asserted (line 0xC3).
    private T Read<T>(int slot, int field, T none, uint file = Header, int line = 0xC3) where T : unmanaged
    {
        var property = FindField(slot, field);
        if (property != null)
        {
            if (property->TypeTag == EnbAuxDataValue<T>.Tag) return ((EnbAuxDataValue<T>*)property)->Value;
            EnbRetailReport.ReportAssertionFailure(False, file, line);
        }
        State80 = EnbPeekState.None;
        return none;
    }

    /// <summary>ReadItemTemplateIdForSlot 00689CA0: the kind of the item; -1 for an empty slot, -2 for one that cannot be used.</summary>
    public int GetItemId(int slot) => Read(slot, ItemTemplateId, -2);

    /// <summary>00689D20: how many there are; 0.</summary>
    public int GetStackCount(int slot) => Read(slot, StackCount, 0);

    /// <summary>00689DA0 with ReadInventoryUInt64PropertyOrDefault 00689E20 (raw): the price; 0. Another class is asserted (00B7FF70, line 0xD1).</summary>
    public ulong GetPrice(int slot)
    {
        var property = FindField(slot, Price);
        if (property != null)
        {
            if (property->TypeTag == EnbAuxDataUInt64.Tag) return ((EnbAuxDataUInt64*)property)->Value;
            EnbRetailReport.ReportAssertionFailure(0x00B7FF70, Header, 0xD1);
        }
        State80 = EnbPeekState.None;
        return 0;
    }

    /// <summary>00689F10: what one cost on average; 0.</summary>
    public float GetAverageCost(int slot) => Read(slot, AveCost, 0f);

    /// <summary>00689F90: how whole it is; 0.</summary>
    public float GetStructure(int slot) => Read(slot, Structure, 0f);

    /// <summary>Not in the original client: an item that lies in no slot, of the catalogue of all items: it is as its kind is, without a quality, and nobody made it.</summary>
    internal const int NoSlot = int.MinValue;

    /// <summary>0068A010: its quality; 0.</summary>
    public float GetQuality(int slot) => slot == NoSlot ? -1f : Read(slot, Quality, 0f);

    /// <summary>InventoryItem_GetTargetRange 0068A7C0; 0.</summary>
    public float GetTargetRange(int slot) => Read(slot, TargetRange, 0f);

    /// <summary>InventoryItem_GetItemState 0068A840; the first state.</summary>
    public EnbItemState GetItemState(int slot) => Read(slot, ItemState, default(EnbItemState));

    /// <summary>InventoryItem_GetReadyTime 0068A720: when it can be used again; 0. Another class is asserted (line 0xF7).</summary>
    public long GetReadyTime(int slot)
    {
        var property = FindField(slot, ReadyTime);
        if (property != null)
        {
            if (property->TypeTag == EnbAuxDataTime.Tag) return ((EnbAuxDataTime*)property)->Value;
            EnbRetailReport.ReportAssertionFailure(False, File, 0xF7);
        }
        State80 = EnbPeekState.None;
        return 0;
    }

    // A text of the item for the caller to free. Without the field it is asserted (rtti.h, line 0x20), and reported as one of another class is. Not as in retail: the text is empty then, where retail reads one at 0.
    private void ReadText(EnbHeapString* into, int slot, int field, uint text, int line)
    {
        if (slot == NoSlot)
        {
            into->Construct();
            return;
        }

        var property = FindField(slot, field);
        if (property == null) EnbRetailReport.ReportAssertionFailure(0x00B78524, 0x00B78528, 0x20);
        else if (property->TypeTag == EnbAuxDataString.Tag)
        {
            into->Construct(((EnbAuxDataString*)property)->Value);
            return;
        }
        EnbRetailReport.ReportFailIfTriggered(text, File, line);
        into->Construct();
    }

    private const uint NoInfo = 0x00B90038, NoEffect = 0x00B90058;

    /// <summary>InventoryItem_GetEncodedInfoDeltaString 0068A090(into, slot): what this one has other than its kind.</summary>
    public void GetInstanceInfo(EnbHeapString* into, int slot) => ReadText(into, slot, InstanceInfo, NoInfo, 0xA0);

    /// <summary>InventoryItem_GetActivatedEffectInfoString 0068A270(into, slot): the same of what it does when used.</summary>
    public void GetActivatedEffectInfo(EnbHeapString* into, int slot) => ReadText(into, slot, ActivatedEffectInfo, NoEffect, 0xA8);

    /// <summary>InventoryItem_GetEquipEffectInfoString 0068A450(into, slot): the same of what it does while it is on the ship.</summary>
    public void GetEquipEffectInfo(EnbHeapString* into, int slot) => ReadText(into, slot, EquipEffectInfo, NoEffect, 0xB0);

    /// <summary>0068A8C0(into, slot): who made it.</summary>
    public void GetBuilderName(EnbHeapString* into, int slot) => ReadText(into, slot, BuilderName, NoInfo, 0x10A);

    // Its class is not looked at in retail; the name of the field says it.
    private EnbItemEffectsAuxData* FindEffects(int slot) => (EnbItemEffectsAuxData*)FindField(slot, Effects);

    /// <summary>InventoryItem_GetEffectRange 0068A630 (raw): none is reported (line 0xB8); 0.</summary>
    public float GetEffectRange(int slot)
    {
        var effects = FindEffects(slot);
        if (effects != null) return effects->Range.Value;
        EnbRetailReport.ReportFailIfTriggered(0x00B9007C, File, 0xB8);
        return 0f;
    }

    /// <summary>InventoryItem_GetEffectUsage 0068A680 (raw).</summary>
    public EnbAbilityUsage GetEffectUsage(int slot)
    {
        var effects = FindEffects(slot);
        return effects != null ? effects->Usage.Value : default;
    }

    /// <summary>InventoryItem_GetEffectTargets 0068A6B0 (raw).</summary>
    public EnbAbilityTargets GetEffectTargets(int slot)
    {
        var effects = FindEffects(slot);
        return effects != null ? effects->Targets.Value : default;
    }

    /// <summary>InventoryItem_GetEffectValidity 0068A6E0 (raw); 0x100 without effects.</summary>
    public EnbAbilityValidity GetEffectValidity(int slot)
    {
        var effects = FindEffects(slot);
        return effects != null ? effects->Validity.Value : (EnbAbilityValidity)0x100;
    }

    /// <summary>0068AAA0(slot, empty too) (RET 8; raw): the kind of the item in the slot; null when there is none. For an empty slot null as well, or, with <paramref name="emptyToo"/>, the client's "Null Item". A kind the client does
    /// not know is asserted (line 0x122) and is the "Null Item".</summary>
    public EnbItemDefinition? FindItem(int slot, bool emptyToo)
    {
        int id = GetItemId(slot);
        if (State80 == EnbPeekState.None || id == -2 || id == -1 && !emptyToo) return null;
        var item = Client00?.FindItem((uint)id);
        if (item is not null) return item;
        EnbRetailReport.ReportAssertionFailure(False, File, 0x122);
        return Client00?.FindItem(uint.MaxValue);
    }

    /// <summary>0068AC50(slot) (RET 4; raw): the first number of the slot's mount on the ship. A list without mounts, and a slot behind them: 0 for a slot that cannot be used or is not there, -1 for any other. Not as in retail: a mount
    /// that is not there is asserted as in retail (delta_array.h, line 0x5D) and then none, where retail reads behind the list.</summary>
    public int GetMount(int slot)
    {
        State80 = EnbPeekState.None;
        if ((uint)slot < (uint)Count44)
        {
            if (Mounts40 == null) State80 = EnbPeekState.Known;
            else if (slot >= CountOf(Mounts40)) EnbRetailReport.ReportAssertionFailure(0x00B80078, 0x00B80094, 0x5D);
            else
            {
                var mount = (EnbAuxDataValue<EnbShipMount>*)Mounts40->Begin[slot];
                State80 = StateOf(mount->Property.State);
                return mount->Value.Value0;
            }
        }
        var property = FindField(slot, ItemTemplateId);
        if (property != null)
        {
            if (property->TypeTag == EnbAuxDataValue<int>.Tag) return ((EnbAuxDataValue<int>*)property)->Value == -2 ? 0 : -1;
            EnbRetailReport.ReportAssertionFailure(False, Header, 0xC3);
        }
        State80 = EnbPeekState.None;
        return 0;
    }
}
