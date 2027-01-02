using System.Globalization;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What another client of the player mines, for the window of the one that leads: its name, the asteroid, and what is in its window. The same one as long as nothing of it is new.</summary>
internal sealed record EnbOwnFarHarvest(string Pilot, uint Target, EnbOwnFarItem[] Items);

/// <summary>One thing in it; <paramref name="Icon"/>: the number of its icon in basset.ini, -1 none; <paramref name="Fits"/>: it goes into the hold there.</summary>
internal readonly record struct EnbOwnFarItem(int Slot, int Id, string Name, int Category, int Subcategory, int Type, int Level, int Icon, int Count, bool Fits = true);

/// <summary>One of them that knows an asteroid this client looks at: his button "Prospect" as his scanner has it (0: none; its low bits: not now), the level and what is in it; and whether something of that goes into his hold, null: he does not say.</summary>
internal sealed record EnbOwnFarPilot(Guid Client, string Name, uint Verb, int Level, string[] Contents, bool? HasRoom = null);

/// <summary>What the Modern UI knows of the player's other clients (NextMultibox): for the window of the loot, the frame of the target (<see cref="EnbOwnTarget"/>) and that of the group (<see cref="EnbOwnGroup"/>).</summary>
internal interface IEnbOwnFarHarvests
{
    /// <summary>The window of the first of them that mines what this client looks at; null: none.</summary>
    EnbOwnFarHarvest? Open { get; }
    void Take(EnbOwnFarHarvest harvest, int slot);
    void Close(EnbOwnFarHarvest harvest);

    /// <summary>One of them still has that asteroid for himself: the server has not closed his window.</summary>
    bool IsHeld(uint target) => false;

    /// <summary>Those that know that asteroid, the best at mining first, and behind them those whose hold is full. The same array as long as nothing of it is new.</summary>
    EnbOwnFarPilot[] At(uint target);
    /// <summary>He presses his own button "Prospect" for it.</summary>
    void Prospect(EnbOwnFarPilot pilot, uint target);
    /// <summary>The same, but for one who has the window open by now: that stays.</summary>
    void ProspectAgain(EnbOwnFarPilot pilot, uint target) => Prospect(pilot, target);
    /// <summary>The reactor of that member of the group in whole percent; null: he is none of them, or does not share it.</summary>
    int? ReactorOf(uint avatar);
}

/// <summary>The window of the cockpit that is open, what is mined before a wreck, and what it is about.</summary>
internal readonly record struct EnbOwnFinds(EnbCockpitItemsWindow? Window, EnbClientGameObject? Of, bool IsMined, bool HasCockpit)
{
    public static EnbOwnFinds In(EnbCockpitWindow? cockpit) => cockpit switch
    {
        null => default,
        { HarvestCC: { Open7C: true } harvest } => new(harvest, cockpit.CurrentHarvest114, true, true),
        { HulkC8: { Open7C: true } hulk } => new(hulk, cockpit.CurrentHulkF8, false, true),
        _ => new(null, null, false, true),
    };
}

/// <summary>Not in the original client: what is in a wreck or is mined, in the Modern UI on the ported client: all of it at once, in rows of four. The cockpit's own window (<see cref="EnbCockpitItemsWindow"/>) stays open behind it and sends what is taken. The
/// leader of the player's own group, who mines nothing himself, sees there what another of his clients mines.</summary>
internal sealed unsafe class EnbOwnLoot(EnbOwnDesk desk, Func<EnbOwnFinds> find, Func<uint, EnbClientGameObject?> objects, EnbOwnInventory hold) : EnbOwnItemWindow(desk)
{
    /// <summary>Its places: the button "Loot all", and a slot of the other client's window.</summary>
    internal const int All = 2, Far = 3;
    private const int Columns = 4;

    private readonly record struct State(EnbCockpitItemsWindow? Window, uint Target, EnbOwnFarHarvest? Far, bool Mines, bool Offers, bool Runs, int Slots);

    private readonly EnbNextLootAll _all = new();
    private readonly List<int> _filled = [];
    private EnbItemDefinition[] _kinds = [];
    private EnbOwnFarHarvest? _kindsOf;
    private State _state;
    private (uint Target, int Rows) _rows;
    private string _name = "", _cross = "";

    /// <summary>Next's option "Enable Loot all button"; off at first.</summary>
    public bool OffersAll { get; set; }
    /// <summary>The player's other clients; null: none.</summary>
    public IEnbOwnFarHarvests? Others { get; set; }

    public override string Name => "Loot";

    public EnbOwnLoot(EnbOwnDesk desk, EnbSClient client, EnbOwnInventory hold) : this(desk, () => EnbOwnFinds.In(client.MainView1354?.Interface1D0 as EnbCockpitWindow), client.FindClientObjectByObjectId, hold) { }

    private EnbCockpitItemsWindow? Theirs => find().Window;
    private EnbOwnFarHarvest? FarNow => find() is { Window: null, HasCockpit: true } ? Others?.Open : null;

    protected override EnbInventoryWindow? Client => Theirs;
    protected override bool Stands => Theirs is not null || FarNow is not null;
    protected override object? About => _state.Window ?? (object?)_state.Far?.Pilot;

    protected override void CloseTheirs()
    {
        if (Theirs is { } window) window.OnAction(EnbCockpitItemsWindow.ButtonNumber);
        else if (FarNow is { } far) Others!.Close(far);
    }

    // The cross of the other client's window is heard, that of one's own is not.
    protected override void Crossed()
    {
        if (Theirs is null) Desk.Sound?.Invoke("TextClick01.wav");
    }

    protected override void Closed()
    {
        base.Closed();
        _all.Stop();
        LetGoOfKinds();
    }

    // ---- what changed

    protected override bool HasChanged()
    {
        var (window, of, mines, _) = find();
        uint target = window is null ? 0 : of?.ObjectId ?? 0;
        _all.Step(window, target, Desk.Clock());
        var state = new State(window, target, FarNow, mines, OffersAll, _all.IsRunning, hold.SlotCount);
        bool changed = state != _state;
        _state = state;
        if (changed) _name = NameOf(window is not null ? of : state.Far is { } far ? objects(far.Target) : null);
        return LookAtItems() | changed;
    }

    private static string NameOf(EnbClientGameObject? obj)
    {
        var name = obj is null ? null : obj.FindAuxDataText("Name"u8);
        return name == null ? "" : System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(name->Value));
    }

    // ---- how it looks

    protected override void Build()
    {
        var far = _state.Far;
        bool mines = far is not null || _state.Mines;
        _filled.Clear();
        if (far is null) for (int i = 0; i < Items.Length; i++) if (Items[i].IsThere) _filled.Add(i);
        int count = far?.Items.Length ?? _filled.Count;
        double u = Unit, text = 14 * u, title = 16 * u, gap = 4 * u, pad = 12 * u, row = 24 * u, button = 28 * u, slot = hold.Measured().Slot; // of the size the hold has
        int rows = Math.Max(1, (count + Columns - 1) / Columns);
        if (far is null)
        {
            // It keeps the rows it opened with while things are taken out.
            if (_rows.Target != _state.Target || rows > _rows.Rows) _rows = (_state.Target, rows);
            rows = _rows.Rows;
        }
        string heading = (mines ? "Harvest" : "Loot") + (_name.Length > 0 ? ": " + _name : "");
        double grid = Columns * slot + (Columns - 1) * gap, content = Math.Round(Math.Clamp(Measure(heading, title) + row + GearRoom(row) + gap, grid, grid * (far is null ? 1.7 : 1.9)));
        bool all = far is null && _state.Offers;
        double width = content + pad * 2, height = pad + row + gap * 2 + rows * slot + (rows - 1) * gap + (all ? gap * 2 + button : 0) + pad;
        var at = PlaceAt(width, height, Desk.Size.Width * .5 + 160 * u, Desk.Size.Height * .32);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        Text(Cut(heading, content - row - GearRoom(row) - gap, title), new(x, y, content - row - GearRoom(row) - gap, row), Title, title);
        _cross = far is not null ? "Stop harvesting (" + far.Pilot + ")" : mines ? "Stop harvesting" : "Close";
        Cross(new(at.X + width - pad - row, y, row, row), 1, _cross);
        y += row + gap * 2;
        for (int i = 0; i < rows * Columns; i++)
        {
            var place = new EnbUiRect(Snap(x + (content - grid) / 2 + i % Columns * (slot + gap)), Snap(y + i / Columns * (slot + gap)), slot, slot);
            if (i >= count) { if (Desk.Models["tsi04a", "FRAME00"] is { } box) Model(box, place); }
            else if (far is null) Slot(_filled[i], place, false);
            else FarSlot(far, i, place);
        }
        if (count == 0) Text(mines ? "Nothing left to harvest" : "Nothing left to loot", new(x, y, content, slot), new(.7f, .75f, .85f), text, 1);
        if (!all) return;
        y += rows * slot + (rows - 1) * gap + gap * 2;
        double wide = Math.Round(Math.Max(96 * u, Measure("Loot all", text) + 28 * u));
        Button(All, 0, "Loot all", new(at.X + width - pad - wide, y, wide, button), text, mines ? "Harvest everything" : "Take every item", count > 0 && !_state.Runs);
    }

    // One window can take the place of another while the mouse stands on the cross.
    protected override string? Says(int part, int index) => part == CloseButton ? _cross : base.Says(part, index);

    private void FarSlot(EnbOwnFarHarvest far, int index, EnbUiRect bounds)
    {
        ref readonly var item = ref far.Items[index];
        if (Desk.Models["tsi04a", "FRAME00"] is { } box)
        {
            var frame = Model(box, bounds);
            if (Held == (Far, index)) frame.Colour = EnbOwnModel.Dim;
            else frame.Lit = Hover == (Far, index);
        }
        Place(Far, index, bounds, item.Name + (item.Count > 1 ? " (" + item.Count.ToString(CultureInfo.InvariantCulture) + ")" : "") + "\n" + far.Pilot);
        var kind = KindOf(far, index);
        var icon = kind.GetIconTexture();
        icon?.ReleaseRef();
        Contents(this, kind, new() { Slot = item.Slot, Id = item.Id, Count = item.Count, Item = kind, Icon = icon, Usable = true }, bounds, 1, 1);
        var green = new EnbRgb(0, 1, 0);
        double size = bounds.Height * .22, line = bounds.Height * .26;
        Level(this, kind, new(bounds.X, bounds.Y, bounds.Width, bounds.Height * .2), green, size);
        Many(this, item.Count, new(bounds.X, bounds.Bottom - line - bounds.Height * .04, bounds.Width, line), green, size);
        Light(Far, index, bounds);
    }

    // This client may never have heard of what the other one mines: it has said how it looks.
    private EnbItemDefinition KindOf(EnbOwnFarHarvest far, int index)
    {
        if (_kindsOf != far)
        {
            LetGoOfKinds();
            _kinds = new EnbItemDefinition[far.Items.Length];
            for (int i = 0; i < _kinds.Length; i++)
            {
                ref readonly var item = ref far.Items[i];
                EnbHeapString none = default;
                none.Construct();
                _kinds[i] = new(unchecked((uint)item.Id), item.Category, item.Subcategory, null, -1, item.Icon, item.Type, item.Level, 0, 1, 0, 0, in none, in none, in none);
                none.Destruct();
            }
            _kindsOf = far;
        }
        return _kinds[index];
    }

    private void LetGoOfKinds()
    {
        foreach (var kind in _kinds) kind.Destroy();
        (_kinds, _kindsOf) = ([], null);
    }

    // ---- what a click does

    protected override void Click(int part, int index, bool right)
    {
        Dirty();
        if (part == Far && _state.Far is { } far && !right && index < far.Items.Length)
        {
            Others?.Take(far, far.Items[index].Slot);
            Desk.Sound?.Invoke("fontclick.wav");
        }
        else if (part == All && !right && Theirs is { } window) _all.Begin(window, _state.Target, Desk.Clock());
        else if (part == ItemSlot && !ClickedItem(index, right) && !right && IsSame(index)) Theirs?.TakeOut(Items[index].Slot);
    }
}
