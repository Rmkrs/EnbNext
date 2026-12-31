using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The numbers of the ship beside its picture (0xCC bytes; ship_stats_display.cpp) as the equipment window uses them.</summary>
public interface IEnbShipStatsDisplay
{
    /// <summary>006A33B0, with the memory.</summary>
    void Destroy();
    /// <summary>006A34E0(anew) (RET 4): the numbers that are new, or all.</summary>
    void Refresh(bool anew);
    /// <summary>006A3C10: a click on them.</summary>
    void OnClick();
}

/// <summary>The equipment of the ship: six slots for weapons, six for devices, the shield, the power and the engine, as the mounts of the ship say, with the ship and its numbers (0x154 bytes, vtable 00AF4C74; ui_pda_equip.cpp,
/// 005D10C0..005D3300; "raw" stands where it was read). Type: +0x154.</summary>
public sealed unsafe class EnbEquipmentWindow : EnbInventoryWindow
{
    /// <summary>00B83B00: ui_pda_equip.cpp.</summary>
    private const uint File = 0x00B83B00;
    private const uint NoModel = 0x00B7A284, NoClient = 0x00B7DB1C, WeaponsFull = 0x00B83C04, SystemsFull = 0x00B83BE0;

    /// <summary>The places in the window: the first weapon, the first device, and behind them.</summary>
    private const int Weapons = 0, Systems = 6, Shield = 12, Power = 13, Engine = 14, Places = 15;
    /// <summary>The kinds of mounts for weapons; 4, 0x40 and 0x80 are the shield, the engine and the power, 0 is none, all others are devices.</summary>
    private const uint WeaponMounts = 0x1C022;

    private static ReadOnlySpan<byte> LayoutFile => "fa_tsi07a.ini\0"u8;
    private static readonly byte* s_mounts = EnbInternedText.Intern("Inventory.Mounts"u8);
    private static readonly byte* s_futureWeapons = EnbInternedText.Intern("Inventory.FutureWeapons"u8);
    private static readonly byte* s_futureDevices = EnbInternedText.Intern("Inventory.FutureDevices"u8);

    /// <summary>A mount of the ship (0x10 bytes on retail's heap, by its address; here the block has them one behind the other). Only the kind and the slot are read.</summary>
    private struct Mount
    {
        public int Kind0, Value4, Value8, SlotC;
    }

    /// <summary>+0xD0: its model, counted.</summary>
    public EnbRenderObjClass? ModelD0 { get; private set; }
    /// <summary>+0xD4: the ship; there after <see cref="Load"/>.</summary>
    public IEnbShipEquipPip? ShipD4 { get; private set; }
    /// <summary>+0xD8: the mounts as they were read last.</summary>
    private EnbHeapVector<Mount> _mountsD8;
    /// <summary>+0xE8: the frame of each place, counted.</summary>
    private readonly EnbRenderObjClass?[] _framesE8 = new EnbRenderObjClass?[Places];
    /// <summary>+0x14C: the numbers of the ship; there after <see cref="Load"/>.</summary>
    public IEnbShipStatsDisplay? Stats14C { get; private set; }
    /// <summary>+0x150: the button that closes it, which it destroys itself. (+0x148, a counted object, is set by nothing.)</summary>
    public EnbUiButtonGadget? Exit150 { get; private set; }

    /// <summary>The frame at a place.</summary>
    public EnbRenderObjClass? GetFrame(int place) => _framesE8[place];

    /// <summary>ConstructEquipmentView 005D10C0(client) (RET 4; decompile).</summary>
    public EnbEquipmentWindow(IEnbInterfaceClient? client) : base(client, EnbInventoryWindowKind.PdaEquip, 0x154)
    {
        _mountsD8.Construct();
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    /// <summary>vt+0 005D1220 -&gt; 005D1A00 (decompile).</summary>
    protected override void Destruct()
    {
        Stats14C?.Destroy();
        Stats14C = null;
        ShipD4?.Destroy();
        ShipD4 = null;
        for (int i = 0; i < Places; i++)
        {
            _framesE8[i]?.ReleaseRef();
            _framesE8[i] = null;
        }
        if (Exit150 is not null) EnbGadget.Destroy(Exit150);
        Exit150 = null;
        EnbAttachedTexts.Instance?.Remove(ModelD0);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        _mountsD8.Destruct();
        ModelD0?.ReleaseRef();
        ModelD0 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 005D1250 (raw), on its own layer: the model tsi07a, its slots "w00".."w05", "s00".."s05" and "c00".."c02" with their frames, the field of the numbers "skills01", the button "exit", the texts, the numbers and the
    /// ship with its gadget. No model: reported (line 0x6E), and nothing more; without all slots nothing more either. (There retail lets go of the model twice.)</summary>
    public override void Load()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            base.Load();
            ModelD0 = EnbW3DAssetManager.Instance!.CreateRenderObj("tsi07a");
            if (ModelD0 is not { } model)
            {
                EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0x6E);
                return;
            }
            bool all = AddSlots(model, "w%02d", 6);
            all &= AddSlots(model, "s%02d", 6);
            all &= AddSlots(model, "c%02d", 3);
            if (!all || GetGadget(0) is not { } first)
            {
                model.ReleaseRef();
                ModelD0 = null;
                return;
            }
            for (int i = 0; i < Places; i++) _framesE8[i] = model.GetSubObjectByName(i < Systems ? $"w{i:00}f" : i < Shield ? $"s{i - Systems:00}f" : $"c{i - Shield:00}f");
            var part = model.GetSubObjectByName("skills01");
            var numbers = new EnbWindowPartGadget(part, 0x11);
            part?.ReleaseRef();
            numbers.SetSortFrom(1, first);
            Gadgets64.Add(numbers, 0x10, View48);
            numbers.Flags5C &= 0xF7;
            numbers.SetLocalizedTooltip("UI_PDA_EQUIP\0"u8, "STATS_PANEL\0"u8);
            part = model.GetSubObjectByName("exit");
            Exit150 = new EnbUiButtonGadget(part, 0x55, 3);
            part?.ReleaseRef();
            Exit150.SetSortFrom(1, first);
            Exit150.SetLocalizedTooltip("UI_PDA_EQUIP\0"u8, "EXIT\0"u8);
            Gadgets64.Add(Exit150, 0x11, View48, true, true);
            AddBackground(model, 0xFFF);
            Objects58.Add(model, null);
            EnbAttachedTexts.Instance!.Add(model);
            Stats14C = Client40?.GetSClient()?.MakeShipStats(model);
            ShipD4 = Client40?.GetSClient()?.MakeShipEquipPip();
            // 0066DA50; a client that makes no ship (that of a test) gets no gadget, which would report it with every look at the mouse.
            if (ShipD4 is null) return;
            var ship = new EnbShipEquipGadget(ShipD4);
            Gadgets64.Add(ship, 0x12, View48);
            ship.SetSortFrom(1, first);
        }
        finally { sort.Close(); }
    }

    // vt+0x7C 005D1C60(view, open) (RET 8; raw): the base's; then it asks its model for the part "ship", and forgets the count it got. Left out.

    /// <summary>vt+0x58 005D1CA0 (raw): opened with the numbers, the ship on the part "ship" (none: asserted, "attach" 00B83B48, line 0xEB) with 2500 polygons, one level behind it, and its name. No model: reported (line 0xDD).</summary>
    public override void Open()
    {
        if (ModelD0 is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0xDD);
            return;
        }
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            base.Open();
            Stats14C?.Refresh(true);
            Exit150!.SetEnabled(true);
            PutShip(model);
            if (Client40 is not { } client) return;
            if (client.GetObject1130() is { } ship)
            {
                // 006D2700 and 005D1F60: a copy of the ship's name (+0xD8).
                EnbAttachedTexts.Instance!.Get("Ship_Name\0"u8, model).SetTextWidgetText(EnbItemExaminationWindow.TextOf(ref ship.Text0D8), 0);
            }
            client.GetSClient()?.Gadgets1278?.BringToFront(Key);
        }
        finally { sort.Close(); }
    }

    /// <summary>What the view may draw of the ship, in polygons.</summary>
    internal const int ShipPolygons = 0x9C4;

    // In 005D1CA0.
    private void PutShip(EnbRenderObjClass model)
    {
        _shipIsAlone = false;
        var place = model.GetSubObjectByName("ship");
        if (place is null) EnbRetailReport.ReportAssertionFailure(0x00B83B48, File, 0xEB);
        else
        {
            ShipD4?.Configure(place, false);
            ShipD4?.Show(View48, ShipPolygons, (uint)(place.GetStaticSortLevel() + 1));
            place.ReleaseRef();
        }
    }

    // Not in retail: Next's own window over this one shows the ship itself; the view would draw it behind that, or beside it.
    private bool _shipIsAlone;

    private void LetTheShipGo()
    {
        if (!Open7C || EnbOwnInterface.Replaces(Key) == _shipIsAlone) return;
        if (_shipIsAlone)
        {
            var sort = new EnbLocalInterfaceSort(this);
            try { PutShip(ModelD0!); }
            finally { sort.Close(); }
            return;
        }
        ShipD4?.Hide();
        _shipIsAlone = true;
    }

    /// <summary>vt+0x5C 005D20E0 (raw): no model: reported (line 0x104).</summary>
    public override void Close()
    {
        if (ModelD0 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0x104);
            return;
        }
        if (!Open7C) return;
        ShipD4?.Hide();
        base.Close();
    }

    /// <summary>vt+0x60 005D2150 (raw), with 005D2B90: the ship as it looks now.</summary>
    public override void Step()
    {
        base.Step();
        Stats14C?.Refresh(false);
        LetTheShipGo();
        ShipD4?.SetShip(Client40!.GetObject1130()?.RenderObject);
    }

    /// <summary>vt+0x68 005D2180(id) (RET 4; raw): a click on the numbers, and the button that closes it. No model: reported (line 0x115).</summary>
    public override bool OnAction(int id)
    {
        if (ModelD0 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0x115);
            return false;
        }
        switch (id)
        {
            case 0x10:
                Stats14C?.OnClick();
                return true;
            case 0x11:
                Client40!.GetSClient()?.PlayerWindows1284?.Close(1, true);
                return true;
            case 0xFFF:
                return true;
            default:
                return base.OnAction(id);
        }
    }

    /// <summary>vt+0xB0 005D2210 (raw): each mount in the next place for its kind. One more than there are places is reported (lines 0x154 and 0x158) and left out. Then the places that the ship gets with its next levels, empty and with a
    /// tooltip of their own; a number of them that is not there is reported (lines 0x16B and 0x16F), more than there are places too (0x175 and 0x182). The other places are not shown.</summary>
    protected override void ShowSlotsB0()
    {
        if (ModelD0 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0x12A);
            return;
        }
        ReadMounts();
        for (int i = 0; i < Places; i++)
        {
            SetSlotB4(-1, i);
            _framesE8[i]?.SetHidden(true);
        }
        int weapon = Weapons, system = Systems;
        foreach (ref readonly var mount in _mountsD8.Entries)
        {
            int place;
            switch (mount.Kind0)
            {
                case 0: continue;
                case 4: place = Shield; break;
                case 0x40: place = Engine; break;
                case 0x80: place = Power; break;
                default:
                    if ((mount.Kind0 & WeaponMounts) != 0)
                    {
                        if (weapon >= Systems)
                        {
                            EnbRetailReport.ReportFailIfTriggered(WeaponsFull, File, 0x154);
                            continue;
                        }
                        place = weapon++;
                    }
                    else
                    {
                        if (system >= Shield)
                        {
                            EnbRetailReport.ReportFailIfTriggered(SystemsFull, File, 0x158);
                            continue;
                        }
                        place = system++;
                    }
                    break;
            }
            SetSlotB4(mount.SlotC, place);
            _framesE8[place]?.SetHidden(false);
        }
        if (Client40!.GetObject1130() is not { } ship || ship.AuxDataTree == null) return;
        if (!GetNumber(ship, s_futureWeapons, out int weapons))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B83BB0, File, 0x16B);
            return;
        }
        if (!GetNumber(ship, s_futureDevices, out int systems))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B83B80, File, 0x16F);
            return;
        }
        var blank = EnbW3DAssetManager.Instance!.GetTexture("im_blank.tga", 0, 0, true);
        ShowFuture(weapon, weapons, Systems, blank, "FUTURE_WEAPON\0"u8, WeaponsFull, 0x175);
        ShowFuture(system, systems + Systems, Shield, blank, "FUTURE_DEVICE\0"u8, SystemsFull, 0x182);
        blank?.ReleaseRef();
    }

    // In line, once for each of both: the places from the next one on, as many as are missing to that number.
    private void ShowFuture(int place, int to, int end, EnbTextureClass? blank, ReadOnlySpan<byte> tooltip, uint full, int line)
    {
        for (; place < to; place++)
        {
            if (place >= end)
            {
                EnbRetailReport.ReportFailIfTriggered(full, File, line);
                return;
            }
            if (_framesE8[place] is not { } frame) continue;
            frame.SetHidden(false);
            var gadget = GetGadget(place)!;
            EnbClientAvatarObject.ReplaceMaterialTexture(gadget.Object30, blank, 0); // 0066C470 itself: vt+0x90 of a slot asserts
            gadget.SetHidden(false);
            gadget.SetLocalizedTooltip("UI_PDA_EQUIP\0"u8, tooltip);
        }
    }

    private static bool GetNumber(EnbClientGameObject ship, byte* name, out int number)
    {
        EnbAuxDataName key = default;
        key.Construct(name);
        var found = EnbAuxDataTrees.FindValidValue<int>(ship.AuxDataTree, &key);
        number = found == null ? 0 : found->Value;
        return found != null;
    }

    /// <summary>vt+0xA4 005D2850(text, slot, place) (RET 0xC; decompile): "WEAPON_SLOT_3" and "SYSTEM_SLOT_7" by the slot of the ship; "SHIELD_SLOT", "POWER_SLOT", "ENGINE_SLOT". Another place is asserted (00B83C68, line 0x1A1).</summary>
    protected override void GetSlotName(ref EnbHeapString text, int slot, int place)
    {
        switch (place)
        {
            case Shield: Set(ref text, "SHIELD_SLOT\0"u8); return;
            case Power: Set(ref text, "POWER_SLOT\0"u8); return;
            case Engine: Set(ref text, "ENGINE_SLOT\0"u8); return;
        }
        if (place is >= Weapons and < Systems) Set(ref text, "WEAPON_SLOT\0"u8);
        else
        {
            if (place is < Systems or >= Shield) EnbRetailReport.ReportAssertionFailure(0x00B83C68, File, 0x1A1);
            Set(ref text, "SYSTEM_SLOT\0"u8);
        }
        Span<byte> number = stackalloc byte[0x20];
        var format = new EnbCrtSnprintf(number, "_%d\0"u8);
        format.Int(slot);
        fixed (byte* p = number) text.Append(p, (uint)format.End());
    }

    private static void Set(ref EnbHeapString text, ReadOnlySpan<byte> to)
    {
        fixed (byte* p = to) text.Assign(p, (uint)to.Length - 1);
    }

    /// <summary>005D2C50 (raw): the mounts of a ship that has a render object and its data: their kind and their place in the ship's list. No client: reported (line 0x1C3).</summary>
    private void ReadMounts()
    {
        _mountsD8.Clear();
        if (Client40 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0x1C3);
            return;
        }
        if (client.GetObject1130() is not { RenderObject: not null } ship || ship.AuxDataTree == null) return;
        EnbAuxDataName name = default;
        name.Construct(s_mounts);
        var mounts = EnbAuxDataTrees.FindArray<EnbShipMount>(ship.AuxDataTree, &name);
        if (mounts == null || mounts->Property.State == 0) return;
        int count = (int)(mounts->End - mounts->Begin);
        for (int i = 0; i < count; i++)
        {
            var value = ((EnbAuxDataValue<EnbShipMount>*)mounts->Begin[i])->Value;
            _mountsD8.Append(new Mount { Kind0 = value.Value0, Value4 = value.Value8, Value8 = value.Value4, SlotC = i });
        }
    }
}
