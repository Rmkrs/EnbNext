using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the equipment in the Modern UI on the ported client: the weapons with their ammunition beside them, the devices, the ship over its shield, reactor and engine, and its numbers. The client's own window
/// (<see cref="EnbEquipmentWindow"/>) stays open behind it: it reads the mounts, has the ship, and sends what is moved.</summary>
internal sealed unsafe class EnbOwnEquipment : EnbOwnItemWindow
{
    /// <summary>Its places: the ship; a mount that comes with a later level; a number, by its place in the client's list.</summary>
    internal const int Ship = 2, Later = 3, Number = 4;
    private const string Layout = "fa_tsi07a.ini";
    private const int Weapons = 0, Devices = 6, Cores = 12, Places = 15, Column = 6, Missiles = 0xF, Projectiles = 0x10;

    private static readonly EnbRgb s_quiet = new(.75f, .8f, .92f), s_usual = new(.78f, .84f, 1), s_worse = new(1, .45f, .45f), s_better = new(0, 1, 0);
    private static readonly (string Title, string Other)[] s_numbers =
    [
        ("HullTitle", "Hull Strength"), ("DefenseTitle", "Defense"), ("MissileTitle", "Missile Defense"), ("SpeedTitle", "Speed"), ("WarpTitle", "Warp Speed"), ("TurnTitle", "Turn Rate"), ("ScanRangeTitle", "Scan Range"), ("VisibilityTitle", "Visibility"),
        ("ResistImpactTitle", "Impact"), ("ResistExplosiveTitle", "Explosive"), ("ResistPlasmaTitle", "Plasma"), ("ResistEnergyTitle", "Energy"), ("ResistEMPTitle", "EMP"), ("ResistChemicalTitle", "Chemical"), ("ResistPsionicTitle", "Psionic"),
    ];
    private const int FirstDeflect = 8;

    // A place of the client's window: the slot of the ship, or one that comes later, or none.
    private readonly record struct Mount(int Slot, bool Later);
    private readonly record struct Value(bool Is, int Now, int Made);

    private readonly Func<EnbPlayerWindows?> _windows;
    private readonly EnbOwnInventory _hold;
    private readonly Mount[] _mounts = new Mount[Places];
    private readonly Value[] _values = new Value[EnbShipStatsDisplay.Fields];
    private EnbEquipmentWindow? _seen;
    private EnbTextureClass? _blank;
    private int _slots;
    private string _name = "";
    private EnbUiPoint _turned;
    private bool _turns;
    // The weapon that follows its ammunition into the hold or the vault.
    private (int Slot, int Id, int To, int ToSlot, long Until)? _follows;

    public EnbOwnEquipment(EnbOwnDesk desk, Func<EnbPlayerWindows?> windows, EnbOwnInventory hold) : base(desk) => (_windows, _hold) = (windows, hold);

    public override string Name => "Equipment";
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.ModernEquipment;
    private EnbEquipmentWindow? Theirs => _windows()?.Equipment98;
    protected override EnbInventoryWindow? Client => Theirs;

    // The items of the mounts, and the ammunition in them.
    protected override int Inventories => 2;
    protected override EnbInventoryWindow? InventoryOf(int which) => Theirs;
    protected override bool IsAmmunition(int which) => which == 1;

    protected override void CloseTheirs() => _windows()!.Close(EnbPlayerWindows.Equipment, true);
    protected override void Crossed() => Desk.Sound?.Invoke("TextClick01.wav");

    protected override void Closed()
    {
        base.Closed();
        _blank?.ReleaseRef();
        _blank = null;
        (_seen, _turns) = (null, false);
    }

    // ---- what changed

    protected override bool HasChanged()
    {
        SendTheWeapon();
        var window = Theirs;
        bool changed = window != _seen || _slots != _hold.SlotCount;
        (_seen, _slots) = (window, _hold.SlotCount);
        if (window is null) return changed;
        for (int i = 0; i < Places; i++)
        {
            bool stands = window.GetFrame(i) is { } frame && !frame.IsHidden();
            int slot = window.GetGadget(i)?.GetSlot() ?? -1;
            var mount = new Mount(slot, stands && slot == -1);
            changed |= mount != _mounts[i];
            _mounts[i] = mount;
        }
        var ship = window.Client40?.GetObject1130();
        var tree = ship is null ? null : ship.AuxDataTree;
        for (int i = 0; i < _values.Length; i++)
        {
            bool stands = EnbShipStatsDisplay.Read(tree, i, out int now, out int made);
            var value = new Value(stands, now, made);
            changed |= value != _values[i];
            _values[i] = value;
        }
        var name = ship is null ? default : EnbItemExaminationWindow.TextOf(ref ship.Text0D8);
        if (name.IndexOf((byte)0) is var end and >= 0) name = name[..end];
        if (!IsSameText(name, _name))
        {
            _name = Encoding.Latin1.GetString(name);
            changed = true;
        }
        return LookAtItems() | changed;
    }

    private static bool IsSameText(ReadOnlySpan<byte> bytes, string text)
    {
        if (bytes.Length != text.Length) return false;
        for (int i = 0; i < bytes.Length; i++) if (bytes[i] != text[i]) return false;
        return true;
    }

    private int PlaceOf(int slot)
    {
        for (int i = 0; i < Places; i++) if (_mounts[i].Slot == slot) return i;
        return -1;
    }

    // ---- how it looks

    private static string Title_(int number) => EnbOwnWords.Label(Layout, s_numbers[number].Title, s_numbers[number].Other);
    private static bool IsFar(int number) => number is EnbShipStatsDisplay.ScanRange or EnbShipStatsDisplay.Visibility;
    private static string Far(double value) => (value / 1000).ToString("0.0", CultureInfo.InvariantCulture) + "k";

    private string Said(int number)
    {
        var value = _values[number];
        if (!value.Is) return "";
        return number == EnbShipStatsDisplay.Hull ? string.Create(CultureInfo.InvariantCulture, $"{value.Now}/{value.Made}") : IsFar(number) ? Far(value.Now) : value.Now.ToString(CultureInfo.InvariantCulture);
    }

    // As in 006A34E0, but that the usual blue is lighter, to be read on this ground.
    private EnbRgb ColourOf(int number)
    {
        var value = _values[number];
        if (!value.Is) return s_usual;
        if (number == EnbShipStatsDisplay.Hull) return value.Now < value.Made / 2 ? s_worse : s_usual;
        return value.Now == value.Made ? s_usual : value.Now > value.Made == (number != EnbShipStatsDisplay.Visibility) ? s_better : s_worse;
    }

    // What the ship has by itself, and what is added to it.
    private string About_(int number, string title)
    {
        var value = _values[number];
        if (!value.Is || number == EnbShipStatsDisplay.Hull) return title;
        int added = value.Now - value.Made;
        string Write(int v) => IsFar(number) ? Far(v) : v.ToString(CultureInfo.InvariantCulture);
        return $"{title}\nShip: {Write(value.Made)}\nEquipment, skills and buffs: {(added >= 0 ? "+" : "-")}{Write(Math.Abs(added))}\nTotal: {Write(value.Now)}";
    }

    protected override void Build()
    {
        if (Theirs is not { } window) return;
        double u = Unit, text = 14 * u, small = 13 * u, gap = 4 * u, pad = 10 * u, row = 24 * u, header = 20 * u, line = 19 * u, slot = _hold.Measured().Slot;
        double labels = 0;
        for (int i = 0; i < s_numbers.Length; i++) labels = Math.Max(labels, Measure(Title_(i), small));
        double numbers = Math.Ceiling(labels + Math.Max(Measure("999999/999999", small), Measure(Said(EnbShipStatsDisplay.Hull), small)) + 30 * u);
        // The ship stands over the three cores, and is as high as the columns beside it; its picture is 4 to 3.
        double columnHeight = Column * slot + (Column - 1) * gap, shipHeight = Math.Floor(columnHeight - gap * 2 - slot - header), shipWidth = Math.Floor(shipHeight * 4 / 3), cores = (shipWidth - (3 * slot + 2 * gap)) / 2;
        double numbersHeight = Math.Max(header + columnHeight, 8 * u + (header + 2 * u) * 2 + 15 * line + line * .6 + 8 * u);
        double content = slot * 2 + gap + gap * 2 + shipWidth + gap * 2 + slot + gap * 3 + numbers, width = pad * 2 + content, height = pad * 2 + row + gap + numbersHeight;
        var at = PlaceAt(width, height, (Desk.Size.Width - width) / 2, Desk.Size.Height * .14);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        string name = _name.Trim();
        Text(name.Length > 0 ? name : "Equipment", new(x, y, content - row, row), Title, 16 * u);
        Cross(new(at.X + width - pad - row, y, row, row));
        y += row + gap;
        double ammoX = x + slot + gap, shipX = ammoX + slot + gap * 2, devicesX = shipX + shipWidth + gap * 2, numbersX = devicesX + slot + gap * 3, top = y + header;
        void Over(string label, double left, double above) => Text(label, new(left - gap, above, slot + gap * 2, header), s_quiet, small, 1);
        Over(EnbOwnWords.Label(Layout, "Title_Weapons", "Weapons"), x, y);
        Over("Ammo", ammoX, y);
        Over(EnbOwnWords.Label(Layout, "Title_Devices", "Devices"), devicesX, y);

        var ground = new EnbUiRect(shipX, top, shipWidth, shipHeight);
        Frame(EnbOwnFrameKind.Info, ground, Ship);
        if (window.ShipD4 is EnbShipEquipPip { Scene08: { } scene, Camera0C: { } camera } picture)
        {
            var inner = Inset(ground, 3 * u);
            picture.Fit((float)inner.Width, (float)inner.Height);
            SceneView(scene, camera, inner, EnbEquipmentWindow.ShipPolygons);
        }

        EnbUiRect At(int i)
        {
            double left = i < Devices ? x : i < Cores ? devicesX : shipX + cores + (i - Cores) * (slot + gap), above = i < Cores ? top + i % Column * (slot + gap) : top + shipHeight + gap * 2;
            return new(Snap(left), Snap(above), slot, slot);
        }

        for (int index = 0; index < ItemsOf(0).Length; index++)
        {
            var item = ItemsOf(0)[index];
            int i = PlaceOf(item.Slot);
            if (i < 0) continue;
            var place = At(i);
            Slot(Nth(0, index), place, false, light: false);
            if (!item.IsThere) Symbol(place, i);
            Light(ItemSlot, Nth(0, index), place);
            DropLight(Nth(0, index), place);
            // Both are the same mount: what is let go on either goes there.
            if (i < Devices && item.Item is { ItemType0C: Missiles or Projectiles } weapon) Slot(Nth(1, index), place with { X = Snap(ammoX) }, false, empty: "Drop ammunition here to load " + Encoding.Latin1.GetString(weapon.Name14.Span) + ".");
        }

        for (int i = 0; i < Places; i++)
        {
            if (!_mounts[i].Later) continue;
            var place = At(i);
            Box(place, (Later, i));
            Place(Later, i, place, EnbOwnWords.Tip("UI_PDA_EQUIP", i < Devices ? "FUTURE_WEAPON" : "FUTURE_DEVICE"));
            if ((_blank ??= EnbW3DAssetManager.Instance!.GetTexture("im_blank.tga", 1, 0, true)) is { } blank) Icon(blank, Inner(place, Desk.Size), new(0, 0, 0));
        }

        double under = top + shipHeight + gap * 2 + slot;
        Over(EnbOwnWords.Label(Layout, "Title_Shields", "Shields"), shipX + cores, under);
        Over(EnbOwnWords.Label(Layout, "Title_Reactor", "Reactor"), shipX + cores + slot + gap, under);
        Over(EnbOwnWords.Label(Layout, "Title_Engines", "Engines"), shipX + cores + 2 * (slot + gap), under);

        Frame(EnbOwnFrameKind.Info, new(numbersX, y, numbers, numbersHeight));
        double nx = numbersX + 12 * u, nw = numbers - 24 * u, ny = y + 8 * u;
        for (int i = 0; i < s_numbers.Length; i++)
        {
            if (i is 0 or FirstDeflect)
            {
                if (i != 0) ny += line * .6;
                Text(i == 0 ? EnbOwnWords.Label(Layout, "TITLE00_TSI07A", "Ship Stats") : EnbOwnWords.Label(Layout, "TITLE01_TSI07A", "Deflects"), new(nx, ny, nw, header), Title, text);
                ny += header + 2 * u;
            }
            string title = Title_(i);
            Text(title, new(nx, ny, nw, line), s_quiet, small);
            Text(Said(i), new(nx, ny, nw, line), ColourOf(i), small, 2);
            Place(Number, i, new(nx - 4 * u, ny, nw + 8 * u, line), About_(i, title));
            ny += line;
        }
    }

    // The frame of a slot without anything in it.
    private void Box(EnbUiRect place, (int, int) of)
    {
        if (Desk.Models["tsi04a", "FRAME00"] is not { } box) return;
        var frame = Model(box, place);
        if (Held == of) frame.Colour = EnbOwnModel.Dim;
        else frame.Lit = Hover == of;
    }

    // What belongs there, as the client's window has it, in its own shape.
    private void Symbol(EnbUiRect place, int at)
    {
        string part = at < Devices ? "W" : at < Cores ? "S" : "C";
        if (Desk.Models["tsi07a", part + (at < Cores ? at % Column : at - Cores).ToString("00", CultureInfo.InvariantCulture)] is not { } art) return;
        double across = 640 / Desk.Size.Width, down = 480 / Desk.Size.Height, scale = Math.Min(place.Width * across * .7 / Math.Max(1e-6, art.Design.Width), place.Height * down * .7 / Math.Max(1e-6, art.Design.Height));
        double w = art.Design.Width * scale / across, h = art.Design.Height * scale / down;
        Model(art, new(place.Center.X - w / 2, place.Center.Y - h / 2, w, h));
    }

    // ---- the mouse on the ship

    protected override void Down(int part, int index, bool right)
    {
        base.Down(part, index, right);
        _turns = false;
        if (part == Ship) Theirs?.Client40?.GetSClient()?.Mouse1274?.SetPicture00515120(right ? EnbPipSceneGadget.ZoomInPicture : EnbPipSceneGadget.DragPicture);
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part != Ship)
        {
            base.Dragged(part, index, from, to);
            return;
        }
        if (Theirs?.ShipD4 is not { } ship || _turns && to == _turned) return;
        if (!PressedRight) ship.Turn(new Vector2((float)(to.X / Desk.Size.Width), (float)(to.Y / Desk.Size.Height)), !_turns);
        else if (_turns)
        {
            double way = Inside(to).Y - Inside(_turned).Y; // as far on the picture of the ship, however large the player has it
            if (Find(Ship) is { Height: > 0 } ground) ship.Zoom((float)(way / ground.Height));
            Theirs?.Client40?.GetSClient()?.Mouse1274?.SetPicture00515120(way < 0 ? EnbPipSceneGadget.ZoomInPicture : EnbPipSceneGadget.ZoomOutPicture);
        }
        (_turned, _turns) = (to, true);
    }

    private EnbUiRect Find(int part)
    {
        for (int i = 0; i < Hits.Count; i++) if (Hits[i].Part == part) return Hits[i].Bounds;
        return default;
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part == Ship) Theirs?.ShipD4?.Zoom(by * .05f);
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (part == Ship)
        {
            Theirs?.Client40?.GetSClient()?.Mouse1274?.SetPicture00515120(EnbPipSceneGadget.UsualPicture);
            return true;
        }
        if (part == ItemSlot && index >> 16 == 0 && Theirs is { } window && Taken is { } weapon && IsSame(index) && window.Items.AmmoD8.GetStackCount(weapon.Slot) is var rounds and > 0
            && Desk.WindowAt(at)?.SlotAt(at) is { Inventory: EnbInventoryKind.Cargo or EnbInventoryKind.Vault } to && Has(to.Inventory, to.Slot) is var there && (there < 0 || there == window.Items.AmmoD8.GetItemId(weapon.Slot)))
        {
            // A weapon that is taken off brings its ammunition along: first that, as in retail, and when the server has it there, the weapon.
            EndDrag();
            if (window.DropInto(weapon.Slot, EnbInventoryWindow.PressedWith(0x100), false, (int)to.Inventory, to.Slot)) _follows = (weapon.Slot, weapon.Id, (int)to.Inventory, to.Slot, Environment.TickCount64 + 30000);
            return true;
        }
        return base.Dropped(part, index, at);
    }

    // ---- the weapon behind its ammunition

    private EnbInventoryWindow? Of(EnbInventoryKind inventory) => inventory == EnbInventoryKind.Vault ? _windows()?.VaultA0 : _windows()?.Cargo9C;
    private int Has(EnbInventoryKind inventory, int slot) => Of(inventory) is { } window ? window.Items.Items54.GetItemId(slot) : -1;

    private void SendTheWeapon()
    {
        if (_follows is not { } next || Theirs is not { IsMoving: false } window) return;
        ref var items = ref window.Items.Items54;
        if (Environment.TickCount64 > next.Until || items.GetItemId(next.Slot) != next.Id)
        {
            _follows = null;
            return;
        }
        if (window.Items.AmmoD8.GetStackCount(next.Slot) > 0) return;
        _follows = null;
        var inventory = (EnbInventoryKind)next.To;
        if (Of(inventory) is not { } into) return;
        int to = into.Items.Items54.GetItemId(next.ToSlot) == -1 ? next.ToSlot : -1;
        for (int i = 0; i < into.Items.GetSlotCount() && to < 0; i++) if (into.Items.GetKey(i) is var key && into.Items.Items54.GetItemId(key) == -1) to = key;
        if (to >= 0) window.DropInto(next.Slot, EnbInventoryWindow.PressedWith(0x100), false, next.To, to);
    }

    // ---- what a click does

    protected override void Click(int part, int index, bool right)
    {
        Dirty();
        if (part == ItemSlot) ClickedItem(index, right);
    }
}
