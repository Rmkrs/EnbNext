using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What draws an item in a slot (inv_render.cpp; 0x58 bytes, vtable 00AFCBD8, constructor 0068BF10): its icon, or that of its ammunition; the level in Roman numbers, how many there are, a ring in the colour of its kind, and a mask
/// under it when the window shows another kind. Managed as its base. Type: +0x58.</summary>
public unsafe class EnbInventoryRender : EnbSlotRenderBase
{
    /// <summary>00B90220: inv_render.cpp.</summary>
    private protected new const uint File = 0x00B90220;
    private protected const uint NoData = 0x00B900C8, OtherData = 0x00B900C4, NoClient = 0x00B90264, NoString = 0x00B90128, False = 0x00B6E944;
    private const uint UnknownNumber = 0x00B90588, LargeNumber = 0x00B90324;

    /// <summary>+0x2C: the level ("INVENTORY_LEVEL"), counted; none for one made without. +0x30: how many ("INVENTORY_COUNT"), counted.</summary>
    public EnbInterfaceTextElementRenderObj? Level2C, Count30;
    /// <summary>+0x40: the player cannot use it ("item_noskill"), counted.</summary>
    public EnbRenderObjClass? CannotUse40;
    /// <summary>+0x44: the kind of items the window shows: "All", or one of the names in <see cref="ShowKind"/>.</summary>
    public EnbHeapString Kind44;

    /// <summary>0068BF10(with a level) (thunk, RET 4; decompile).</summary>
    public EnbInventoryRender(bool level = true)
    {
        fixed (byte* all = "All\0"u8) Kind44.Construct(all);
        if (level) Level2C = new EnbInterfaceTextElementRenderObj("INVENTORY_LEVEL\0"u8, null, null);
        Count30 = new EnbInterfaceTextElementRenderObj("INVENTORY_COUNT\0"u8, null, null);
    }

    private protected static void Drop<T>(ref T? robj) where T : EnbRenderObjClass
    {
        if (robj is null) return;
        robj.RemoveFromScene();
        robj.ReleaseRef();
        robj = null;
    }

    /// <summary>0068C190 (decompile).</summary>
    protected override void Destruct()
    {
        Drop(ref Count30);
        Drop(ref Level2C);
        Drop(ref CannotUse40);
        Kind44.Destruct();
        base.Destruct();
    }

    /// <summary>0068D620 and in many places: the list as one of items. None is reported (line 0x15C), one of skills asserted (0x15F). Not as in retail: nothing is done then, where retail reads through the null.</summary>
    protected EnbInventoryData? GetItems()
    {
        if (Data08 is null) EnbRetailReport.ReportFailIfTriggered(NoData, File, 0x15C);
        else if (Data08 is EnbInventoryData items) return items;
        else EnbRetailReport.ReportAssertionFailure(OtherData, File, 0x15F);
        return null;
    }

    // A picture of its own, asserted when there is none.
    private protected static void Make(ref EnbRenderObjClass? robj, string name)
    {
        var made = EnbW3DAssetManager.Instance!.CreateRenderObj(name);
        robj?.ReleaseRef();
        robj = made;
    }

    /// <summary>vt+8 0068C2D0(list, mesh) (RET 8; decompile): the picture for what the player cannot use (asserted, line 0x77), then the base's.</summary>
    public override bool Init(IEnbSlotData? data, EnbRenderObjClass? mesh)
    {
        Make(ref CannotUse40, "item_noskill");
        if (CannotUse40 is null) EnbRetailReport.ReportAssertionFailure(0x00B90208, File, 0x77);
        return base.Init(data, mesh);
    }

    /// <summary>vt+0x2C RefreshInventoryItemRendererCommon 0068C6B0(anew) (RET 4; raw). Anew also when the item, how many there are, or its ammunition came with the last update: the level, the number (that of the ammunition when it has
    /// some), the picture for what cannot be used, the ring; then the base's. A list without a client is reported (line 0xB6). Retail works out in every frame whether the player can use the item (its time +0x38 is always 3 seconds ahead),
    /// but looks at the answer only when it shows all anew; here it is asked only then.</summary>
    public override void Step(bool anew)
    {
        if (GetItems() is not { } data) return;
        if (data.Client20 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0xB6);
            return;
        }
        var sclient = client.GetSClient();
        EnbItemDefinition? item = null;
        int count = 0, slot = Slot20;
        if (slot != -1)
        {
            ref var items = ref data.Items54;
            item = items.FindItem(slot, false);
            anew |= items.State80 == EnbPeekState.New;
            if (item is not null)
            {
                count = items.GetStackCount(slot);
                anew |= items.State80 == EnbPeekState.New;
                ref var ammo = ref data.AmmoD8;
                var loaded = ammo.FindItem(slot, false);
                anew |= ammo.State80 == EnbPeekState.New;
                if (loaded is not null)
                {
                    count = ammo.GetStackCount(slot);
                    anew |= ammo.State80 == EnbPeekState.New;
                }
            }
        }
        if (anew)
        {
            if (Level2C is not null) ShowLevel(item is null ? 0 : item.TechLevel48);
            SetCount(count);
            Show(item is not null && !CanUse(sclient, item, data, slot), CannotUse40);
            ShowKind(item);
        }
        base.Step(anew);
    }

    /// <summary>The visitor of 0068C6B0 (tables 00AFCC68 and 00AFCC3C): all that the item asks of the player is met.</summary>
    private struct Requirements : IEnbItemPropertyVisitor
    {
        public bool Met;

        /// <summary>0068C610 with 0068C680 (raw). None is reported (line 0xA7), and nothing more; retail reads through the null.</summary>
        public void Take(EnbItemProperty* property)
        {
            if (property == null) EnbRetailReport.ReportFailIfTriggered(0x00B78AA4, File, 0xA7);
            else if (property->Kind == EnbItemPropertyKind.Special && !EnbItemProperty.IsMet(property)) Met = false;
        }
    }

    internal static bool CanUse(IEnbInterfaceClient? client, EnbItemDefinition item, EnbInventoryData data, int slot)
    {
        var visitor = new Requirements { Met = true };
        new EnbItemPropertyBuilder(client, item, data, slot).Enumerate(ref visitor);
        return visitor.Met;
    }

    private protected void ShowLevel(int level)
    {
        if (level < 1)
        {
            Detach(Level2C);
            return;
        }
        Level2C!.SetTextWidgetText(ToRoman(level), 0);
        Attach(Level2C);
    }

    /// <summary>0068EAE0(on, object) (RET 8; raw).</summary>
    private protected void Show(bool on, EnbRenderObjClass? robj)
    {
        if (on) Attach(robj);
        else Detach(robj);
    }

    /// <summary>vt+0x50 0068D790(how many) (RET 4; raw): the number, for two and more.</summary>
    protected virtual void SetCount(int count) => ShowCount(count);

    private protected void ShowCount(int count)
    {
        if (count <= 1)
        {
            Detach(Count30);
            return;
        }
        Span<byte> text = stackalloc byte[12];
        text.Clear();
        var line = new EnbCrtSnprintf(text, "%d"u8);
        line.Int(count);
        line.End();
        Count30!.SetTextWidgetText(text, 0);
        Attach(Count30);
    }

    /// <summary>0068EB10(item) (RET 4; decompile): the ring in the colour of its type, and the mask when the window shows neither all nor its kind. A type without a colour has no ring and no mask.</summary>
    private void ShowKind(EnbItemDefinition? item)
    {
        SetMask(false);
        string ring;
        ReadOnlySpan<byte> kind;
        switch (item?.ItemType0C ?? -1)
        {
            case 2:
                ring = "icon_grey.tga";
                kind = "Shields"u8;
                break;
            case 6:
                ring = "icon_grey.tga";
                kind = "Engines"u8;
                break;
            case 7:
                ring = "icon_grey.tga";
                kind = "Reactors"u8;
                break;
            case 0xA:
                ring = "icon_red.tga";
                kind = "Ammo"u8;
                break;
            case 0xB:
                ring = "icon_grey.tga";
                kind = "Devices"u8;
                break;
            case 0xD:
                if (item!.Flags58 == 0x88) { ring = "icon_green.tga"; kind = "Trade Goods"u8; }
                else if (item.Flags58 == 0x80 && (item.Category04 == 0x50 || item.Category04 == -1 && item.Subcategory08 == -1)) { ring = "icon_yellow.tga"; kind = "Resources"u8; }
                else { ring = "icon_brown.tga"; kind = "Components"u8; }
                break;
            case 0xE:
                ring = "icon_red.tga";
                kind = "Beams"u8;
                break;
            case 0xF:
                ring = "icon_red.tga";
                kind = "Missile Launchers"u8;
                break;
            case 0x10:
                ring = "icon_red.tga";
                kind = "Projectile Launchers"u8;
                break;
            case 0x12:
                ring = "icon_blue.tga";
                kind = "Overrides"u8;
                break;
            default:
                SetRing(null);
                return;
        }
        var texture = EnbW3DAssetManager.Instance!.GetTexture(ring, 1, 0, true);
        if (!Kind44.Span.SequenceEqual("All"u8) && !Kind44.Span.SequenceEqual(kind)) SetMask(true);
        SetRing(texture);
        texture?.ReleaseRef();
    }

    /// <summary>vt+0x34 0068CBA0 (decompile): the icon of the ammunition, or without any that of the item.</summary>
    protected override EnbTextureClass? GetIcon() => Slot20 == -1 || GetItems() is not { } data ? null : IconOf(data, Slot20);

    internal static EnbTextureClass? IconOf(EnbInventoryData data, int slot)
        => (data.AmmoD8.FindItem(slot, false) ?? data.Items54.FindItem(slot, false))?.GetIconTexture();

    internal static void Append(ref EnbHeapString text, ReadOnlySpan<byte> more)
    {
        fixed (byte* p = more) text.Append(p, (uint)more.Length);
    }

    // "%0.0f" of a hundred times the value. Retail's 0x20 bytes are overrun by a number no item has; here the rest of it is left out.
    internal static void AppendPercent(ref EnbHeapString text, ReadOnlySpan<byte> format, float value)
    {
        Span<byte> into = stackalloc byte[0x20];
        var line = new EnbCrtSnprintf(into, format);
        line.Float(value * 100f);
        int length = line.End();
        Append(ref text, into[..(length < 0 ? into.Length : length)]);
    }

    /// <summary>vt+0x28 0068CCC0(text) (RET 4; raw but the texts of the slots): the name of the item, how whole it is and its quality (neither with the structure -1), its price when it has one, and what one cost on average for goods and
    /// ore; for an empty slot what can go into it. No text is reported in retail (line 0x106); here there always is one.</summary>
    public override byte* GetTooltip(ref EnbHeapString text)
    {
        base.GetTooltip(ref text);
        return GetItems() is { } data ? Describe(data, Slot20, ref text) : null;
    }

    /// <summary>The same for a slot of a list, for Next's own windows, which have no gadgets.</summary>
    internal static byte* Describe(EnbInventoryData data, int slot, ref EnbHeapString text) => Describe(ref data.Items54, slot, ref text);

    /// <summary>The same for the ammunition in it (<see cref="EnbInventoryData.AmmoD8"/>), which has a slot of its own there.</summary>
    internal static byte* Describe(ref EnbInventoryPeek items, int slot, ref EnbHeapString text)
    {
        if (items.FindItem(slot, false) is not { } item)
        {
            int mount = items.GetMount(slot);
            Append(ref text, mount switch
            {
                0 => "Unused Slot\n"u8,
                -1 => "Empty Slot\n"u8,
                4 => "Shields Slot\n"u8,
                0x40 => "Engine Slot\n"u8,
                0x80 => "Reactor Slot\n"u8,
                _ when (mount & 0x1C022) != 0 => "Weapon Slot\n"u8,
                _ when (mount & 0x20809) != 0 => "Device Slot\n"u8,
                _ => "Empty Slot\n"u8,
            });
            return s_normalSlot;
        }
        text.Append(in item.Name14);
        Append(ref text, "\n"u8);
        float structure = items.GetStructure(slot);
        if (structure != -1f) AppendPercent(ref text, "Structure %0.0f%%\n"u8, structure);
        float quality = items.GetQuality(slot);
        if (structure != -1f) AppendPercent(ref text, "Quality %0.0f%%\n"u8, quality);
        ulong price = items.GetPrice(slot);
        if (price != ulong.MaxValue && price != 0)
        {
            Span<byte> number = stackalloc byte[EnbNumberText.Size];
            int length = EnbNumberText.Write((long)price, true, number);
            Append(ref text, "Price "u8);
            Append(ref text, number[..length]);
            Append(ref text, "\n"u8);
        }
        if (item.ItemType0C == 0xD)
        {
            float cost = items.GetAverageCost(slot);
            if (cost != 0f)
            {
                Span<byte> into = stackalloc byte[0x20];
                var line = new EnbCrtSnprintf(into, "Avg. Cost %1.1f\n"u8);
                line.Float(cost);
                int length = line.End();
                Append(ref text, into[..(length < 0 ? into.Length : length)]);
            }
        }
        return s_normalSlot;
    }

    internal static readonly byte* s_normalSlot = EnbInternedText.Intern("NORMAL_SLOT"u8);

    /// <summary>vt+0x30 0068D690(level) (RET 4; raw): the base's; the texts and the picture for what cannot be used beside the mesh in the order of drawing.</summary>
    public override void Slot30(uint value)
    {
        base.Slot30(value);
        int level = (int)value;
        if (level != 0) level--;
        EnbRenderObjFunctions.SetSortLevel(Level2C, level, false);
        EnbRenderObjFunctions.SetSortLevel(Count30, level, false);
        EnbRenderObjFunctions.SetSortLevel(CannotUse40, level, false);
    }

    /// <summary>0068D7E0(slot) (RET 4; raw): how many of the item in that slot go into one; 1 without an item.</summary>
    protected int GetMaxStack(int slot) => GetItems()?.Items54.FindItem(slot, false)?.MaxStack50 ?? 1;

    /// <summary>0068FA30(number) (thunk 00410924, cdecl; decompile): 0 is a space, 1 to 20 in Roman numbers; below 0 (line 0x452) and above 20 (0x453) reported and "?".</summary>
    public static ReadOnlySpan<byte> ToRoman(int number)
    {
        if (number is >= 0 and <= 20)
        {
            return number switch
            {
                1 => "I\0"u8, 2 => "II\0"u8, 3 => "III\0"u8, 4 => "IV\0"u8, 5 => "V\0"u8, 6 => "VI\0"u8, 7 => "VII\0"u8, 8 => "VIII\0"u8, 9 => "IX\0"u8, 10 => "X\0"u8, 11 => "XI\0"u8, 12 => "XII\0"u8, 13 => "XIII\0"u8,
                14 => "XIV\0"u8, 15 => "XV\0"u8, 16 => "XVI\0"u8, 17 => "XVII\0"u8, 18 => "XVIII\0"u8, 19 => "XIX\0"u8, 20 => "XX\0"u8, _ => " \0"u8,
            };
        }
        EnbRetailReport.ReportFailIfTriggered(number < 0 ? UnknownNumber : LargeNumber, File, number < 0 ? 0x452 : 0x453);
        return "?\0"u8;
    }
}

/// <summary>An item of the hold in the shortcut bar (inv_render.cpp; 0x60 bytes, vtable 00AFCCA0, constructor 0068D870): it stands for all slots of the list with that kind of item; the number is that of all together. Type: +0x60.</summary>
public sealed unsafe class EnbInventoryTotalRender : EnbInventoryRender
{
    /// <summary>+0x58: how many there are in all slots; +0x5C: the kind of item, -1 none: then nothing is looked at.</summary>
    public int Total58, Item5C = -1;

    /// <summary>vt+0x50 0068D900 (RET 4; raw).</summary>
    protected override void SetCount(int count) => ShowCount(Total58);

    /// <summary>vt+0x40 0068D950(slot) (RET 4; raw): the kind of item in that slot from now on.</summary>
    public override void SetSlot(int slot)
    {
        Item5C = GetItems() is { } data ? data.Items54.GetItemId(slot) : -1;
        base.SetSlot(slot);
    }

    /// <summary>vt+0x2C RefreshInventoryItemRenderer 0068D9E0(anew) (RET 4; decompile).</summary>
    public override void Step(bool anew)
    {
        if (Item5C != -1) base.Step(Recount(anew) || anew);
    }

    /// <summary>0068DA20(anew) (RET 4; raw): counted when something in the list is new; the last slot with that kind is the slot from now on, -1 when there is none any more. True: another number or another slot.</summary>
    private bool Recount(bool anew)
    {
        if (GetItems() is not { } data) return false;
        ref var items = ref data.Items54;
        if (!anew && !items.IsNew()) return false;
        int before = Total58, slot = -1;
        Total58 = 0;
        int count = data.GetSlotCount();
        for (int i = 0; i < count; i++)
        {
            int key = data.GetKey(i);
            if (items.GetItemId(key) != Item5C) continue;
            Total58 = unchecked(Total58 + items.GetStackCount(key));
            slot = key;
        }
        if (Total58 == before && slot == Slot20) return false;
        base.SetSlot(slot);
        return true;
    }
}

/// <summary>A weapon or device of the ship in a slot of the cockpit (inv_render.cpp; 0x90 bytes, vtable 00AFCD04, constructor 0068DC20): is it on, out of ammunition, usable, how long until it can be used again, and how far the target is
/// from its range. Type: +0x90.</summary>
public sealed unsafe class EnbInventoryActionRender : EnbInventoryRender
{
    /// <summary>+0x58: it is on ("itemon"); +0x5C: out of ammunition ("item_noammo"); +0x60: it cannot be used now ("item_dark"); +0x64: not on this target ("item_noskill"); +0x68: not ready yet ("item_timer"). All counted.</summary>
    public EnbRenderObjClass? On58, NoAmmo5C, Dark60, Wrong64, Timer68;
    /// <summary>+0x6C: the ring that shows the range.</summary>
    public EnbShortcutRangeGauge? Gauge6C;
    /// <summary>+0x70: its range; +0x74: how far the target is, -1 without one.</summary>
    public float Range70, Distance74 = -1f;
    /// <summary>+0x78: the milliseconds until it can be used again, 0 when it can.</summary>
    public long Ready78;
    /// <summary>+0x80 / +0x84: its state and what it is not good for, as they were shown last.</summary>
    public uint State80, Validity84 = 0x100;
    /// <summary>+0x88: the next change between on and off is heard.</summary>
    public bool Sounds88 = true;

    public EnbInventoryActionRender() : base(false) { }

    /// <summary>0068E120 (decompile).</summary>
    protected override void Destruct()
    {
        Gauge6C?.Destroy();
        Gauge6C = null;
        Drop(ref On58);
        Drop(ref NoAmmo5C);
        Drop(ref Dark60);
        Drop(ref Wrong64);
        Drop(ref Timer68);
        base.Destruct();
    }

    /// <summary>vt+8 0068DCC0(list, mesh) (RET 8; raw up to the first picture): after the base's the five pictures, each asserted when there is none (lines 0x215, 0x218, 0x21B, 0x21E, 0x221; the fourth looks at the third, as in retail), and
    /// the ring of the range.</summary>
    public override bool Init(IEnbSlotData? data, EnbRenderObjClass? mesh)
    {
        if (!base.Init(data, mesh)) return false;
        Make(ref On58, "itemon");
        if (On58 is null) EnbRetailReport.ReportAssertionFailure(0x00B903D8, File, 0x215);
        Make(ref NoAmmo5C, "item_noammo");
        if (NoAmmo5C is null) EnbRetailReport.ReportAssertionFailure(0x00B903B0, File, 0x218);
        Make(ref Dark60, "item_dark");
        if (Dark60 is null) EnbRetailReport.ReportAssertionFailure(0x00B9038C, File, 0x21B);
        Make(ref Wrong64, "item_noskill");
        if (Dark60 is null) EnbRetailReport.ReportAssertionFailure(0x00B9038C, File, 0x21E);
        Make(ref Timer68, "item_timer");
        if (Timer68 is null) EnbRetailReport.ReportAssertionFailure(0x00B90364, File, 0x221);
        if (Mesh0C is not null)
        {
            Gauge6C?.Destroy();
            Gauge6C = null;
            Gauge6C = new EnbShortcutRangeGauge(Mesh0C);
        }
        return true;
    }

    /// <summary>vt+0x3C 0068E340.</summary>
    public override void OnPress() => Sounds88 = true;

    /// <summary>vt+0x2C RefreshInventoryActionSlotState 0068E360(anew) (RET 4; raw), once a frame. Reported: a list without a client (line 0x280), no sclient (0x282); asserted: a type that is neither a weapon nor a device (0x2DD).</summary>
    public override void Step(bool anew)
    {
        long before = Ready78;
        Ready78 = 0;
        Distance74 = -1f;
        if (GetItems() is not { } data) return;
        if (data.Client20 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0x280);
            return;
        }
        if (client.GetSClient() is not { } sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x282);
            return;
        }
        base.Step(anew);
        int slot = Slot20;
        if (slot == -1)
        {
            if (!anew) return;
            Detach(On58);
            Detach(Dark60);
            Detach(NoAmmo5C);
            Detach(Wrong64);
            Detach(Timer68);
            return;
        }
        bool tell = false;
        if (sclient.GetCurrentTarget00744FE0() is { } target)
        {
            if (sclient.GetPlayerObject() is { } player) Distance74 = EnbClientDistance.BetweenSurfaces(target, player);
            tell = target.IsShip() && !target.IsActivePlayerType();
        }
        ref var items = ref data.Items54;
        uint state = (uint)items.GetItemState(slot);
        uint validity = (uint)items.GetEffectValidity(slot);
        uint targets = (uint)items.GetEffectTargets(slot);
        int type = items.FindItem(slot, true) is { } item ? item.ItemType0C : -1;
        bool weapon = false, device = false;
        int works = 0;
        switch (type)
        {
            case -1:
                break;
            case 1 or 5 or 0xE or 0xF or 0x10 or 0x11:
                weapon = true;
                Range70 = items.GetTargetRange(slot);
                if ((state & 0x36) == 0) works = (state & 0x800) != 0 ? 1 : 2;
                break;
            case 0 or 2 or 6 or 7 or 8 or 0xB or 0xC:
                if (((uint)items.GetEffectUsage(slot) & 5) == 0) break;
                device = true;
                if ((targets & 0x44) != 0) Range70 = items.GetEffectRange(slot);
                if ((validity & 0x3F8) == 0) works = (targets & 0x34) != 0 ? 2 : 0;
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(False, File, 0x2DD);
                break;
        }
        Gauge6C?.Update(Distance74, Range70, works, tell);

        long ready = items.GetReadyTime(slot);
        uint now = sclient.FrameTime10BC;
        bool isReady = ready <= now;
        if (!isReady) Ready78 = ready - now;
        if (isReady != (before == 0)) anew = true;
        if (State80 != state) anew = true;
        if (!anew && !(device && Validity84 != validity)) return;

        bool on = (state & 1) != 0;
        if (Sounds88 && (State80 & 1) != 0 != on)
        {
            Sounds88 = false;
            if (weapon) EnbRslSoundSystem.LoadAudioResource(on ? "shortcut_activate_weapon.wav"u8 : "shortcut_deactivate_weapon.wav"u8, 2);
            else if (type is 0 or 0xC) EnbRslSoundSystem.LoadAudioResource(on ? "shortcut_activate_ability_sn_1.wav"u8 : "shortcut_deactivate_ability.wav"u8, 2);
        }
        State80 = state;
        Validity84 = validity;
        Show(on, On58);
        Show((state & 8) != 0, NoAmmo5C);
        Show(!isReady, Timer68);
        bool usable = false, wrong = false;
        if (weapon) (usable, wrong) = ((state & 0x680) == 0, (state & 2) != 0);
        else if (device) (usable, wrong) = (validity == 0 && Ready78 == 0, (validity & 0x70) != 0);
        Show(!usable, Dark60);
        Show(wrong, Wrong64);
    }

    private static readonly byte* s_weaponOn = EnbInternedText.Intern("WEAPON_ON"u8);

    /// <summary>vt+0x28 0068F510(text) (RET 4; raw): the item's, then how far the target is from its range, in thousands, and the time until it can be used again: hours, minutes and seconds with retail's "%d:02%d" (5:0230 for
    /// five and a half minutes); less than a second is one. More than fits is reported (duration.h, line 0xBE).</summary>
    public override byte* GetTooltip(ref EnbHeapString text)
    {
        base.GetTooltip(ref text);
        Span<byte> into = stackalloc byte[0x100];
        int length;
        if (Distance74 > 0f)
        {
            var range = new EnbCrtSnprintf(into, "Range: %.2fk / %.2fk\n"u8);
            range.Float(Distance74 * 0.001f);
            range.Float(Range70 * 0.001f);
            length = range.End();
            Append(ref text, into[..(length < 0 ? into.Length : length)]);
        }
        if (Ready78 == 0) return s_weaponOn;
        long rest = (Ready78 < 1000 ? 1 : Ready78 / 1000) * 1000;
        long hours = rest / 3600000;
        rest -= hours * 3600000;
        long minutes = rest / 60000;
        rest -= minutes * 60000;
        int s = ToInt(rest / 1000), m = ToInt(minutes), h = ToInt(hours);
        var line = new EnbCrtSnprintf(into, h != 0 ? "Time: %d:02%d:02%d\n"u8 : m != 0 ? "Time: %d:02%d\n"u8 : s == 1 ? "Time: 1 second\n"u8 : "Time: %d seconds\n"u8);
        if (h != 0) line.Int(h);
        if (h != 0 || m != 0) line.Int(m);
        if (h != 0 || m != 0 || s != 1) line.Int(s);
        length = line.End();
        Append(ref text, into[..length]);
        return s_weaponOn;
    }

    private static int ToInt(long time)
    {
        if (time <= int.MaxValue) return time < int.MinValue ? int.MinValue : (int)time;
        EnbRetailReport.ReportFailIfTriggered(0x00B73118, 0x00B7312C, 0xBE);
        return int.MaxValue;
    }
}
