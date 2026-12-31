using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine.Packets;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the trade between two players in the Modern UI on the ported client: what each lays down, the credits, what the other one says. The client's own window (<see cref="EnbPlayerTradeWindow"/>) stays open behind it, with the two
/// of its slots and the one that asks for the credits: they say, send and type everything.</summary>
internal sealed unsafe class EnbOwnTrade(EnbOwnDesk desk, Func<EnbPlayerTradeWindow?> find, EnbOwnInventory hold) : EnbOwnItemWindow(desk)
{
    /// <summary>Its places: a button of the trade and one of the credits, each by its number in the client's window; the ground of the credits, and their frame.</summary>
    internal const int Press = 2, Answer = 3, Asked = 4;
    private const int Each = 6;

    private static readonly EnbRgb s_blue = new(.6f, .8f, 1), s_green = new(.45f, 1, .45f);

    private readonly record struct State(EnbPlayerTradeWindow? Trade, int Changes, bool Active, bool Asks, ulong Money, long Received, long Offer, ulong Typed, int Caret, bool Insert, double Slot);

    private State _state;
    private object _about = new();

    /// <summary>The trade of the view that is shown: that of the station or of the sector.</summary>
    public EnbOwnTrade(EnbOwnDesk desk, EnbSClient client, EnbOwnInventory hold) : this(desk, () => Of(client), hold) { }

    private static EnbPlayerTradeWindow? Of(IEnbPacketSClient client) => IEnbPacketSClient.IsInAvatarPresentationMode(client) ? (client.CockpitView135C as EnbStationView)?.Trade1A4 : client.MainView1354?.Interface1E4 as EnbPlayerTradeWindow;

    public override string Name => "Trade";
    private EnbPlayerTradeWindow? Theirs => find() is { Open7C: true } window ? window : null;
    protected override bool Stands => Theirs is not null;
    protected override object? About => _about;

    public override bool Replaces(nuint window) => Theirs is { } trade && (trade.Key == window || trade.MineAC?.Key == window || trade.TheirsB0?.Key == window || trade.AmountB4?.Key == window);

    protected override int Inventories => 2;
    protected override EnbInventoryWindow? InventoryOf(int which) => which == 0 ? Theirs?.MineAC : Theirs?.TheirsB0;

    private void Act(int id)
    {
        if (Theirs is not { IsActive: true } window) return;
        var sort = new EnbLocalInterfaceSort(window);
        try { window.OnAction(id); }
        finally { sort.Close(); }
    }

    // The cross is that of the credits while they are asked. The trade itself is ended by the server.
    protected override void CloseTheirs()
    {
        if (Theirs is { AmountB4: { Open7C: true } asked }) asked.OnAction(EnbTextEntryWindow.CancelId);
        else Act(EnbPlayerTradeWindow.CancelId);
    }

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (Theirs is not { } trade) return base.Key(in e);
        if (trade.AmountB4 is { Open7C: true } asked)
        {
            // Escape is no; the client's line would take it for a yes. It has the others, of which it hears none by itself while Next's window stands for its own; Enter and Tab offer.
            var key = e;
            if (e.Key == EnbInventoryKeys.Escape) asked.OnAction(EnbTextEntryWindow.CancelId);
            else asked.LineAC!.OnEvent(ref key, e.X, e.Y, 0x100);
            return true;
        }
        if (e.Key != EnbInventoryKeys.Escape || (e.Flags & 0x700) != 0 || !trade.IsActive) return false;
        Act(EnbPlayerTradeWindow.CancelId);
        return true;
    }

    // ---- what changed

    protected override bool HasChanged()
    {
        var state = default(State);
        if (Theirs is { } trade)
        {
            var tree = trade.Client40?.GetSClient() is { } client ? client.PlayerTree12C0 : null;
            state = new(trade, trade.Changes, trade.IsActive, trade.AmountB4 is { Open7C: true }, EnbCargoWindow.CreditsOf(tree), trade.Received, trade.OfferE0, 0, 0, true, hold.SlotCount);
            if (state.Asks)
            {
                var line = trade.AmountB4!.LineAC!.Text30;
                ulong typed = 0;
                for (byte* p = line->Text00; *p != 0; p++) typed = typed * 257 + *p;
                state = state with { Typed = typed, Caret = (int)(line->Cursor18 - line->Text00), Insert = line->Insert1C };
            }
        }
        bool changed = state != _state;
        // What was pressed before is not there any more.
        if ((state.Active, state.Asks) != (_state.Active, _state.Asks)) _about = new();
        _state = state;
        return LookAtItems() | changed;
    }

    // ---- how it looks

    private static string Credits(long value) => "Credits: " + value.ToString("N0", CultureInfo.InvariantCulture);

    protected override void Build()
    {
        if (Theirs is not { } trade) return;
        double u = Unit, text = 14 * u, small = 13 * u, title = 16 * u, gap = 4 * u, pad = 12 * u, row = 24 * u, button = 28 * u, slot = hold.Measured().Slot, between = 18 * u;
        // Wide enough for the longest line of credits.
        double column = Math.Max(3 * slot + 2 * gap, Math.Max(Measure("Credits: 4,294,967,295", text) + 28 * u, Measure("Credits: 9,999,999,999", text)));
        double content = column * 2 + between, wide = Math.Round(Math.Max(96 * u, Measure("Confirm", text) + 28 * u));
        double width = content + pad * 2, height = pad + row + gap * 2 + row + 2 * slot + gap + gap * 2 + button + gap + row + gap + row + gap + button + pad;
        var at = PlaceAt(width, height, (Desk.Size.Width - width) / 2, Math.Max(0, Desk.Size.Height * .18));
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad, right = x + column + between;
        bool active = _state.Active;
        string partner = trade.PartnerName;
        Text(Cut(partner.Length > 0 ? "Trade with " + partner : "Trade", content - row - gap, title), new(x, y, content - row - gap, row), Title, title);
        if (active) Cross(new(at.X + width - pad - row, y, row, row), 1, "Cancel the trade");
        y += row + gap * 2;

        Text("You give", new(x, y, column, row), s_blue, text);
        Text(Cut(partner.Length > 0 ? partner + " gives" : "They give", column, text), new(right, y, column, row), s_blue, text);
        y += row;
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < Each; i++)
            {
                var place = new EnbUiRect(Snap((side == 0 ? x : right) + i % 3 * (slot + gap)), Snap(y + i / 3 * (slot + gap)), slot, slot);
                if (active) Slot(Nth(side, i), place, false, empty: side == 0 ? "Drag an item from your inventory here to offer it" : "");
                // While the credits are asked, and when it is done, the client's slots are closed.
                else if (Desk.Models["tsi04a", "FRAME00"] is { } box) Model(box, place);
            }
        y += 2 * slot + gap + gap * 2;

        Button(Press, EnbPlayerTradeWindow.MoneyId, Credits(_state.Offer), new(x, y, column, button), text, "Change the credits you offer", active);
        var theirs = new EnbUiRect(right, y, column, button);
        Frame(EnbOwnFrameKind.Info, theirs);
        Text(Credits(_state.Received), theirs, Plain, text, 1);
        y += button + gap;
        Text("You have " + _state.Money.ToString("N0", CultureInfo.InvariantCulture) + " credits", new(x, y, column, row), new(.7f, .75f, .85f), small);
        y += row + gap;
        Text(trade.Told switch { 1 => "Awaiting Trade Confirmation", 2 => "Trade has been confirmed", 3 => "Trading has successfully completed.", _ => "" }, new(x, y, content, row), trade.Told >= 2 ? s_green : Title, text, 1);
        y += row + gap;
        double next = at.X + width - pad - wide;
        Button(Press, EnbPlayerTradeWindow.ConfirmId, "Confirm", new(next, y, wide, button), text, "Confirm the trade", active);
        Button(Press, EnbPlayerTradeWindow.CancelId, "Cancel", new(next - gap * 2 - wide, y, wide, button), text, "Cancel the trade", active);
        if (_state.Asks) Ask(trade.AmountB4!.LineAC!.Text30);
    }

    // How much: the client's own line has the keys and what is typed.
    private void Ask(EnbStringEditor* line)
    {
        double u = Unit, text = 14 * u, title = 16 * u, gap = 4 * u, pad = 12 * u, row = 24 * u, button = 28 * u;
        double wide = Math.Round(Math.Max(96 * u, Measure("Cancel", text) + 28 * u));
        double width = Math.Max(Math.Max(wide * 2 + gap * 2, Measure("999,999,999|", text) + 40 * u) + pad * 2, Measure("Offer credits", title) + row + gap + pad * 2), height = pad + row + gap * 2 + button + gap * 3 + button + pad, content = width - pad * 2;
        double left = Snap(Bounds.X + (Bounds.Width - width) / 2), top = Snap(Bounds.Y + (Bounds.Height - height) / 2);
        Place(Asked, 0, Bounds);
        Frame(EnbOwnFrameKind.Window, new(left, top, width, height));
        double x = left + pad, y = top + pad;
        Text("Offer credits", new(x, y, content - row - gap, row), Title, title);
        Cross(new(left + width - pad - row, y, row, row), 1, "Keep the current offer");
        y += row + gap * 2;
        var field = new EnbUiRect(x, y, content, button);
        Frame(EnbOwnFrameKind.Info, field);
        string typed = Encoding.Latin1.GetString(line->Text00, EnbStringEditor.StrLen(line->Text00));
        Text(typed.Insert(Math.Clamp(_state.Caret, 0, typed.Length), _state.Insert ? "|" : "_"), field, Plain, text, 1);
        y += button + gap * 3;
        double next = left + width - pad - wide;
        Button(Answer, EnbTextEntryWindow.ConfirmId, "Offer", new(next, y, wide, button), text, "Offer this many credits");
        Button(Answer, EnbTextEntryWindow.CancelId, "Cancel", new(next - gap * 2 - wide, y, wide, button), text, "Keep the current offer");
    }

    // When it is done the slots are gone from under the mouse.
    protected override string? Says(int part, int index) => part == ItemSlot && !_state.Active ? "" : base.Says(part, index);
    protected override EnbTooltipCard? CardOf(int part, int index) => part == ItemSlot && !_state.Active ? null : base.CardOf(part, index);

    // ---- what a click does

    protected override void Click(int part, int index, bool right)
    {
        Dirty();
        if (part == ItemSlot)
        {
            ClickedItem(index, right);
            return;
        }
        // About the credits either button answers, as in retail.
        if (part == Answer && Theirs is { AmountB4: { Open7C: true } asked }) asked.OnAction(index);
        else if (part == Press && !right) Act(index);
    }
}
