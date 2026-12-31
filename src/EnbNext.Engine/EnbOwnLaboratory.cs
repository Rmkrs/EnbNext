using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what the three terminals of the laboratory have in common in the Modern UI, over the client's windows: the wait for their data, the list with its rows, the slots, two numbers in a line, how it went, a button of the client.</summary>
internal abstract unsafe class EnbOwnLaboratory(EnbOwnDesk desk, EnbSClient client) : EnbOwnTerminal(desk, client)
{
    /// <summary>Their places: a row by its place in the window, a button by its action.</summary>
    internal const int Row = 2, Press = 3;

    protected static readonly EnbRgb Label = new(.7f, .75f, .85f), Gold = new(1, .85f, .45f), Bad = new(1, .45f, .45f), Good = new(.6f, 1, .6f), Waiting = new(.75f, .8f, .92f);

    // What is laid on it, the components, what is laid over it.
    protected const int Target = 0, Components = 1, Override = 2;

    private readonly List<string> _lines = [];
    private readonly Dictionary<string, EnbTextureClass?> _pictures = [];
    private EnbInterfaceWindow? _seen;
    private int _listsRead, _pressed;

    /// <summary>The row of the list that is seen first; and what it was when the rows were laid out, for the wheel may have moved it before a click.</summary>
    protected int First;
    private int _top;
    internal int FirstSeen => First;

    protected override int Inventories => 3;

    /// <summary>The data of the laboratory; null before the server has given it.</summary>
    protected abstract EnbManufacturingLabAuxData* Lab { get; }

    // Everything that is asked in each frame beside the data themselves.
    protected readonly record struct State(int A, int B, int C, int D, int E, int F, ulong Money);
    private State _state;
    protected abstract State Now();

    /// <summary>Another window of the client than before.</summary>
    protected virtual void Begins() => First = 0;

    protected override bool HasChanged()
    {
        if (Window is not { } window) return false;
        bool changed = false;
        if (window != _seen)
        {
            _seen = window;
            _listsRead = -1;
            Begins();
            if (Desk.Places is not null) PlacesChanged();
            changed = true;
        }
        var state = Now();
        changed |= state != _state;
        _state = state;
        var lab = Lab;
        return LookAtItems() | changed | (lab != null && lab->Object.Property.State > 1);
    }

    protected override void Closed()
    {
        _seen = null;
        foreach (var picture in _pictures.Values) picture?.ReleaseRef();
        _pictures.Clear();
        base.Closed();
    }

    protected ulong Credits => EnbCargoWindow.CreditsOf(((IEnbInterfaceClient)SClient).PlayerTree12C0);

    // ---- what they look like

    /// <summary>The frame; false: the data are not there yet, which it says.</summary>
    protected bool Begin(uint terminal, double wide, double high, out EnbUiRect page)
    {
        _said = "";
        page = Frame(terminal, wide, high);
        if (Lab != null) return true;
        Text("Waiting for terminal data...", new(page.X, page.Y + page.Height / 2 - Head / 2, page.Width, Head), Waiting, Letters, 1);
        return false;
    }

    /// <summary>A picture of the client by its file; null when it is not installed.</summary>
    protected EnbTextureClass? PictureOf(string file)
    {
        if (_pictures.TryGetValue(file, out var known)) return known;
        var texture = EnbW3DAssetManager.Instance!.GetTexture(file, 0, 0, true);
        if (texture is not null)
        {
            if (!texture.Loaded) texture.LoadForeground();
            if (ReferenceEquals(texture.Surface, texture.Dx8.MissingTexture))
            {
                texture.ReleaseRef();
                texture = null;
            }
        }
        return _pictures[file] = texture;
    }

    protected static string Latin(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text);
    protected static string Number(ulong number) => number.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>What it costs; 0 while the server has not said it, as in the original.</summary>
    internal static ulong CostOf(EnbManufacturingLabAuxData* lab) => lab != null && lab->NegotiatedCost is { Property.State: not 0, Value: not ulong.MaxValue } cost ? cost.Value : 0;

    /// <summary>How many rows the list has, the name of one, whether it is the chosen one, and its picture.</summary>
    protected abstract int Rows { get; }
    protected abstract string NameOf(int row);
    protected abstract bool IsChosen(int row);
    protected virtual EnbTextureClass? PictureOf(int row) => null;

    /// <summary>Other rows are seen than before.</summary>
    protected virtual void Moved() { }

    /// <summary>The list with its heading and what stands there while it is empty. <paramref name="read"/>: how often the client has read its list; after each time the chosen row is brought into sight, and <paramref name="toTop"/>: without one the list goes to its first row.</summary>
    protected void List(EnbUiRect list, string heading, string empty, bool pictures, bool opens, int read, int chosen, bool toTop)
    {
        double u = Unit, text = Letters, height = Math.Round((pictures ? 28 : 24) * u);
        Frame(EnbOwnFrameKind.Info, list);
        Text(heading, new(list.X + 8 * u, list.Y + 4 * u, list.Width - 16 * u, Head), Label, Small);
        double top = list.Y + 4 * u + Head;
        int visible = Math.Max(1, (int)((list.Bottom - 6 * u - top) / height)), rows = Rows;
        if (read != _listsRead)
        {
            _listsRead = read;
            if (chosen >= 0 || toTop)
            {
                if (chosen < First) First = chosen;
                else if (chosen > First + visible - 1) First = chosen - (visible - 1);
            }
        }
        First = Math.Clamp(First, 0, Math.Max(0, rows - visible));
        if (_top != First) Moved();
        _top = First;
        double room = rows > visible ? BarRoom : 0;
        if (rows == 0)
        {
            Wrap(empty, list.Width - 16 * u, text, _lines);
            for (int n = 0; n < _lines.Count; n++) Text(_lines[n], new(list.X + 8 * u, top + n * height, list.Width - 16 * u, height), Waiting, text);
        }
        for (int n = 0; n < visible && First + n < rows; n++)
        {
            int index = First + n;
            string name = NameOf(index);
            var row = new EnbUiRect(list.X + 4 * u, top + n * height, list.Width - 8 * u - room, height);
            Place(Row, n, row, TipNow(Row, n, name + (opens ? "\nClick to open it" : "\nClick to choose it")));
            bool on = IsChosen(index);
            if (on) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 60), row);
            else if (n % 2 == 1) Picture(EnbModernIcons.Fill(new(0, 0, 0), 56), row);
            Light(Row, n, row);
            double x = row.X + 6 * u;
            if (pictures && PictureOf(index) is { } picture)
            {
                double side = height - 4 * u;
                Icon(picture, new(Snap(x), Snap(row.Y + 2 * u), side, side));
                x += side + 6 * u;
            }
            Text(Cut(name, row.Right - x - 6 * u, text), new(x, row.Y, row.Right - x, row.Height), on ? Hot : new(.92f, .94f, 1), text);
        }
        ScrollBar(0, new(list.X, top, list.Width, visible * height), rows, visible, First);
    }

    /// <summary>The row of the whole list that was pressed, as it was seen; -1 none, or another list by now.</summary>
    protected int PressedRow(int index) => _listsRead == _pressed && _top + index < Rows ? _top + index : -1;

    protected override void Down(int part, int index, bool right)
    {
        base.Down(part, index, right);
        _pressed = _listsRead;
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part is Row or Press or ItemSlot or CloseButton or ScrollTrack or ScrollThumb) First -= by;
    }

    protected override void Scroll(int bar, int first) => First = first;

    protected void Heading(string words, double x, double y, double width, int align = 0) => Text(words, new(x, y, width, Head), Label, Small, align);

    protected EnbUiRect Big(double x, double y) => new(Snap(x), Snap(y), Math.Round(64 * Unit), Math.Round(64 * Unit));

    /// <summary>What lies in the first slot by its name, two lines at most, beside it; or these words while nothing does.</summary>
    protected void Named(double x, double y, double width, string? empty)
    {
        var items = ItemsOf(Target);
        bool there = items.Length > 0 && items[0].IsThere;
        string words = !there ? empty ?? "" : items[0].Item is { } item ? Latin(item.Name14.Span) : "Null Item";
        if (words.Length == 0) return;
        double height = Math.Round(24 * Unit);
        Wrap(words, width, Letters, _lines);
        for (int n = 0; n < Math.Min(2, _lines.Count); n++) Text(_lines[n], new(x, y + 8 * Unit + n * height, width, height), there ? Gold : Waiting, Letters);
    }

    protected void Six(double x, double y, double size, double gap)
    {
        for (int i = 0; i < 6; i++) Slot(Nth(Components, i), new(Snap(x + i * (size + gap)), Snap(y), size, size), false, empty: "");
    }

    protected void Pair(string label, string value, double x, double y, double width)
    {
        var line = new EnbUiRect(x, y, width, Math.Round(24 * Unit));
        Text(label, line, Label, Letters);
        Text(value, line, Plain, Letters, 2);
    }

    /// <summary>What the server says went wrong, as long as the laboratory has it; else none.</summary>
    protected string Failure => Lab != null && Latin(EnbGadget.TextOf(Lab->FailureMessage.Value)) is { } words && !string.IsNullOrWhiteSpace(words) ? words : "";

    // By how it went and not by the words: the server's say that something succeeded, too.
    protected bool Failed => Lab == null || (int)Lab->Validity.Value is not (0x10 or 0x11);

    /// <summary>One thing that is said, in as many lines as it needs and there is room for; where the next one goes.</summary>
    protected double Say(string words, bool bad, double x, double y, double width, double end)
    {
        double height = Math.Round(24 * Unit);
        Wrap(words, width, Letters, _lines);
        foreach (string line in _lines)
        {
            if (y + height > end) break;
            Text(line, new(x, y, width, height), bad ? Bad : Good, Letters);
            y += height;
        }
        return y;
    }

    // What is said about a row or a tech level changes while the mouse stays there: another list, other rows, on or off.
    private string _said = "";
    protected string TipNow(int part, int index, string tip)
    {
        if (Hover == (part, index)) _said = tip;
        return tip;
    }

    protected override string? Says(int part, int index) => part is Row or EnbOwnMaking.TechLevel ? _said : base.Says(part, index);

    protected static string TipFrom(string section, string key, string other) => EnbOwnWords.Tip(section, key) is { Length: > 0 } words ? words : other;
}

/// <summary>Refining: what can be made of the resources in the hold, what that needs, once or as often as it goes.</summary>
internal sealed unsafe class EnbOwnRefining(EnbOwnDesk desk, EnbSClient client) : EnbOwnLaboratory(desk, client)
{
    /// <summary>The actions of the client's window (its buttons): once, all of it.</summary>
    internal const int Once = 2, AllOfIt = 3;

    protected override EnbInterfaceWindow? Window => Page;
    private EnbRefineryWindow? Page => Station?.Refinery184 is { Open7C: true } page ? page : null;
    protected override void CloseTheirs() => Page!.OnAction(1);
    protected override EnbInventoryWindow? InventoryOf(int which) => which switch { Target => Page?.TargetB8, Components => Page?.ComponentsB4, _ => null };
    protected override EnbManufacturingLabAuxData* Lab => Page is { } page ? page.Lab : null;

    protected override State Now() => Page is { } page ? new(page.ListsRead, page.LitPlace, page.WaitsAF0, page.HasSucceeded ? 1 : 0, May(page, Once) ? 1 : 0, May(page, AllOfIt) ? 1 : 0, Credits) : default;

    // The client does nothing without a chosen one, and says so with nothing.
    private static bool May(EnbRefineryWindow page, int action) => page.ChosenAF8 >= 0 && page.GetButton(action - 1) is { } button && button.IsEnabled();

    protected override int Rows => Page?.CountAE4 ?? 0;
    protected override string NameOf(int row) => Latin(Page!.GetName(row));
    protected override bool IsChosen(int row) => Page!.LitPlace == row;
    protected override void Moved() => Page!.WriteLines();

    protected override void Build()
    {
        if (Page is not { } page || !Begin(0, 720, 420, out var area)) return;
        double u = Unit, gap = 8 * u, row = Math.Round(24 * u), wide = Math.Round(area.Width * .45);
        List(new(area.X, area.Y, wide, area.Height), "Choose resource to create", "Nothing in your cargo can be refined here.", false, false, page.ListsRead, page.ChosenAF8, true);
        var box = new EnbUiRect(area.X + wide + gap, area.Y, area.Width - wide - gap, area.Height);
        Frame(EnbOwnFrameKind.Info, box);
        double x = box.X + 12 * u, width = box.Width - 24 * u, y = box.Y + 4 * u;
        Heading("Result", x, y, width);
        y += Head;
        var big = Big(x, y);
        Slot(Nth(Target, 0), big, false, empty: "The refined item appears here");
        Named(x + big.Width + 12 * u, y, width - big.Width - 12 * u, null);
        y += big.Height + gap;
        Heading("Required", x, y, width);
        y += Head;
        double slot = Math.Round(48 * u);
        Six(x, y, slot, Math.Round(6 * u));
        y += slot + gap * 2;
        double half = width / 2;
        Pair("Cost", Number(CostOf(Lab)), x, y, half);
        Pair("Your credits", Number(Credits), x + half + gap, y, half - gap);
        y += row + gap;
        double high = Math.Round(30 * u), buttons = box.Bottom - 10 * u - high;
        if (Failure is { Length: > 0 } failure) Say(failure, Failed, x, y, width, buttons - gap);
        else if (page.WaitsForResult) Say("Refining Resource", false, x, y, width, buttons - gap);
        else if (page.HasSucceeded) Say("Attempt Succeeded", false, x, y, width, buttons - gap);
        double button = Math.Floor((width - gap) / 2);
        Button(Press, Once, "Refine", new(x, buttons, button, high), Letters, "Begin refining.", May(page, Once));
        Button(Press, AllOfIt, "Refine Stack", new(x + button + gap, buttons, button, high), Letters, "Refine stack", May(page, AllOfIt));
    }

    protected override void Click(int part, int index, bool right)
    {
        if (part == ItemSlot && ClickedItem(index, right) || right || Page is not { } page) return;
        if (part == Row && PressedRow(index) is >= 0 and var row) page.ChoosePlace(row);
        else if (part == Press && May(page, index)) page.OnAction(index);
    }
}

/// <summary>Analysing and dismantling: the thing, the control interface, what comes out, how likely it works.</summary>
internal sealed unsafe class EnbOwnAnalysing(EnbOwnDesk desk, EnbSClient client) : EnbOwnLaboratory(desk, client)
{
    /// <summary>The actions of the client's window (its buttons): begin; all back into the hold.</summary>
    internal const int Go = 5, Back = 6;
    private const int Dismantles = 3, WentWrong = 0xE, Damaged = 0xF, Succeeded = 0x10, Critical = 0x11;

    protected override EnbInterfaceWindow? Window => Page;
    private EnbAnalyzeWindow? Page => Station?.Analyze188 is { Open7C: true } page ? page : null;
    protected override bool MayClose => Page is not { Works110: true };
    protected override void CloseTheirs() => Page!.OnAction(1);
    protected override EnbInventoryWindow? InventoryOf(int which) => which switch { Target => Page?.TargetD8, Components => Page?.ComponentsD4, _ => Page?.OverrideDC };
    protected override EnbManufacturingLabAuxData* Lab => Page is { } page ? page.Lab : null;

    protected override State Now() => Page is { } page ? new(page.Works110 ? 1 : 0, page.Outcome.Validity, page.Outcome.Mode, May(page, Go) ? 1 : 0, page.Time114 > 0f ? 1 : 0, 0, Credits) : default;

    // While it works the client takes nothing.
    private static bool May(EnbAnalyzeWindow page, int action) => !page.Works110 && page.GetButton(action - 1) is { } button && button.IsEnabled();

    protected override int Rows => 0;
    protected override string NameOf(int row) => "";
    protected override bool IsChosen(int row) => false;

    protected override void Build()
    {
        if (Page is not { } page || !Begin(1, 560, 380, out var box)) return;
        double u = Unit, gap = 8 * u, row = Math.Round(24 * u);
        Frame(EnbOwnFrameKind.Info, box);
        double x = box.X + 12 * u, width = box.Width - 24 * u, y = box.Y + 4 * u, side = Math.Round(64 * u);
        Heading("Item", x, y, width);
        Heading("Control interface", x + width - 2 * side, y, 2 * side, 2);
        y += Head;
        Slot(Nth(Target, 0), Big(x, y), false, empty: "Drag an item here to analyze or dismantle it");
        Slot(Nth(Override, 0), Big(x + width - side, y), false, empty: "");
        Named(x + side + 12 * u, y, width - 2 * side - 24 * u, "Place item here");
        y += side + gap;
        Heading("Components", x, y, width);
        y += Head;
        double slot = Math.Round(52 * u);
        Six(x, y, slot, Math.Round(8 * u));
        y += slot + gap * 2;
        var lab = Lab;
        bool dismantles = (int)lab->Mode.Value == Dismantles;
        double half = (width - gap) / 2;
        Pair("Cost", Number(CostOf(lab)), x, y, half);
        Pair("Your credits", Number(Credits), x + half + gap, y, half);
        y += row;
        Pair(dismantles ? "Recover one" : "Success", Percent(in lab->SuccessProbability), x, y, half);
        Pair(dismantles ? "Recover all" : "Critical", Percent(in lab->CriticalSuccessProbability), x + half + gap, y, half);
        y += row + gap;
        double high = Math.Round(30 * u), buttons = box.Bottom - 10 * u - high, end = buttons - gap;
        string failure = Failure;
        if (failure.Length > 0) y = Say(failure, Failed, x, y, width, end);
        var (validity, mode) = page.Outcome;
        if (validity != 0)
        {
            y = Say(validity switch { WentWrong => "Attempt Failed", Damaged => "Attempt Failed.  Item Damaged", Critical => "Critical Success!", _ => "Attempt Succeeded" }, validity is WentWrong or Damaged, x, y, width, end);
            if (failure.Length == 0 && validity is Succeeded or Critical) Say(mode == Dismantles ? "Target Dismantled" : "Formula Added", false, x, y, width, end);
        }
        else if (page is { Works110: true, Time114: > 0f } && (int)lab->Mode.Value is 2 or 3) Say(dismantles ? "Dismantling Target" : "Analyzing Target", false, x, y, width, end);
        double button = Math.Floor((width - gap) / 2);
        Button(Press, Go, dismantles ? "Dismantle" : "Analyze", new(x, buttons, button, high), Letters, TipFrom("UI_ANALYZE", "ICON_GO", "Begin Analyze/Dismantle"), May(page, Go));
        Button(Press, Back, "Inventory", new(x + button + gap, buttons, button, high), Letters, TipFrom("UI_ANALYZE", "ICON_INV", "Inventory"), May(page, Back));
    }

    private static string Percent(in EnbAuxDataValue<float> chance) => EnbManufacturingLabelText.Probability(chance.Property.State != 0 ? chance.Value : 0f, false);

    protected override void Click(int part, int index, bool right)
    {
        if (part == ItemSlot && ClickedItem(index, right) || right || Page is not { } page) return;
        if (part == Press && May(page, index)) page.OnAction(index);
    }
}

/// <summary>Making: the way to a kind of thing in three steps, the formulas of it or the last ones, and what making one needs and gives.</summary>
internal sealed unsafe class EnbOwnMaking(EnbOwnDesk desk, EnbSClient client) : EnbOwnLaboratory(desk, client)
{
    /// <summary>Its places beside those of all three: a step of the way (the last formulas are <see cref="Recent"/>), a tech level from 1 on, 10 for all.</summary>
    internal const int Step = 4, TechLevel = 5, Recent = 3;

    /// <summary>The actions of the client's window: back to the first step, the last formulas, make it.</summary>
    private const int FirstStep = 2, LastOnes = 5, Go = 6, Levels = 10;

    private static readonly string[] s_levels = ["I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "All"], s_unnamed = ["Browse", "Category", "Type"], s_stepTips = ["Choose the kind of item", "Choose the category", "Choose the type"];
    private static readonly EnbRgb s_line = new(1, .85f, .3f);

    private readonly List<int> _choices = [];

    protected override EnbInterfaceWindow? Window => Page;
    private EnbManufacturingWindow? Page => Station?.Manufacturing18C is { Open7C: true } page ? page : null;
    protected override bool MayClose => Page is not { TimeBA8: not 0f };
    protected override void CloseTheirs() => Page!.OnAction(1);
    protected override EnbInventoryWindow? InventoryOf(int which) => which switch { Target => Page?.TargetB8, Components => Page?.ComponentsB4, _ => Page?.OverrideBC };
    protected override EnbManufacturingLabAuxData* Lab => Page is { } page ? page.Lab : null;

    protected override void Begins()
    {
        base.Begins();
        Page!.AskForAllLevels();
    }

    protected override State Now()
    {
        if (Page is not { } page) return default;
        int levels = 0;
        for (int i = 1; i <= Levels; i++) if (page.GetLevel(i) is { } box) levels |= (box.On64 ? 1 : 0) << i | (box.IsEnabled() ? 1 : 0) << i + 16;
        var quality = new HashCode();
        quality.AddBytes(page.Expected);
        quality.AddBytes(page.Range);
        return new(page.ListsRead, page.ChosenB8C, page.StepB98 + 1 << 2 | (page.RecentBAD ? 1 : 0) | (MayMake(page) ? 2 : 0), levels, quality.ToHashCode(), HashCode.Combine(page.WaitsBA4, page.HasSucceeded, page.TimeBA8 != 0f, page.GetChosen(0), page.GetChosen(1), page.GetChosen(2)), Credits);
    }

    // The client does nothing without a chosen one.
    private static bool MayMake(EnbManufacturingWindow page) => page.ChosenB8C >= 0 && page.TimeBA8 == 0f && page.GetButton(Go - 1) is { } button && button.IsEnabled();

    // Where the player is: 0 to 2 a step, 3 the formulas. Before he has begun he is at the first step, where nothing is listed.
    private static int DepthOf(EnbManufacturingWindow page) => Math.Max(0, page.StepB98);
    private static bool Chooses(EnbManufacturingWindow page) => !page.RecentBAD && page.StepB98 < EnbManufacturingWindow.Steps;

    private void FindChoices(EnbManufacturingWindow page)
    {
        _choices.Clear();
        if (!Chooses(page) || page.StepB98 < 0 || page.GetChoices(page.StepB98) is not { } choices) return;
        for (int i = 0; i < EnbManufacturingChoices.Count; i++)
            if (choices.GetChoice(i) is >= 0 and var choice && !string.IsNullOrWhiteSpace(Latin(page.GetName(page.StepB98, choice)))) _choices.Add(choice);
    }

    protected override int Rows => Page is not { } page ? 0 : Chooses(page) ? _choices.Count : page.CountB94;
    protected override string NameOf(int row) => Latin(Chooses(Page!) ? Page!.GetName(Page.StepB98, _choices[row]) : Page!.GetName(row));
    protected override bool IsChosen(int row) => !Chooses(Page!) && Page!.ChosenB8C == row;
    protected override EnbTextureClass? PictureOf(int row)
    {
        var page = Page!;
        return PictureOf("IM_" + (page.StepB98 > 0 ? page.GetChosen(0).ToString(CultureInfo.InvariantCulture) : "") + (page.StepB98 > 1 ? page.GetChosen(1).ToString(CultureInfo.InvariantCulture) : "") + _choices[row].ToString(CultureInfo.InvariantCulture) + ".tga");
    }

    // On the steps and the tech levels, too.
    protected override void Wheel(int part, int index, int by)
    {
        if (part is Step or TechLevel) First -= by;
        else base.Wheel(part, index, by);
    }

    private double _at;

    private readonly string[] _ways = new string[EnbManufacturingWindow.Steps];
    private double WayWidth(string words) => Math.Round(Measure(words, Letters) + 24 * Unit);

    // A step as a button; the one he is in has a line under it.
    private void Way(int index, string words, string tip, bool on, EnbUiRect area, double most)
    {
        double u = Unit, wide = Math.Min(WayWidth(words), most);
        var r = new EnbUiRect(Snap(_at), area.Y, wide, Head);
        Button(Step, index, Cut(words, wide - 12 * u, Letters), r, Letters, tip, Page!.TimeBA8 == 0f);
        if (on) Picture(EnbModernIcons.Fill(s_line, 200), new(r.X + 4 * u, r.Bottom - 2 * u, r.Width - 8 * u, 2 * u));
        _at += wide + 4 * u;
    }

    protected override void Build()
    {
        if (Page is not { } page || !Begin(2, 860, 520, out var area)) return;
        double u = Unit, text = Letters, gap = 8 * u, row = Math.Round(24 * u), wide = Math.Round(area.Width * .48);
        int depth = DepthOf(page);
        bool recent = page.RecentBAD;
        FindChoices(page);
        _at = area.X;
        Way(Recent, "Recent", TipFrom("UI_MANUFACTURE", "ICON_RECENT", "Recall recent formula list."), recent, area, wide / 2);
        int steps = 0;
        for (; steps < EnbManufacturingWindow.Steps && depth >= steps && (steps == 0 || page.GetChosen(steps - 1) >= 0); steps++)
        {
            string name = page.GetChosen(steps) >= 0 ? Latin(page.GetName(steps, page.GetChosen(steps))) : "";
            if (string.IsNullOrWhiteSpace(name)) name = s_unnamed[steps];
            _ways[steps] = steps > 0 ? "› " + name : name;
        }

        // All of them end with the list below: the longest are cut first.
        double most = wide / 2, room = area.X + wide - _at - Math.Max(0, steps - 1) * 4 * u;
        while (most > 40 * u)
        {
            double all = 0;
            for (int step = 0; step < steps; step++) all += Math.Min(WayWidth(_ways[step]), most);
            if (all <= room) break;
            most -= u;
        }

        for (int step = 0; step < steps; step++) Way(step, _ways[step], s_stepTips[step], !recent && depth == step, area, most);
        double top = area.Y + Head + gap;
        if (depth == EnbManufacturingWindow.Steps && !recent)
        {
            double label = Math.Round(Measure("Tech level", text) + 10 * u), each = Math.Floor((wide - label - 9 * 3 * u) / 10);
            Text("Tech level", new(area.X, top, label, Head), Label, text);
            for (int i = 1; i <= Levels; i++)
            {
                var box = page.GetLevel(i);
                bool on = box is { On64: true };
                var r = new EnbUiRect(Snap(area.X + label + (i - 1) * (each + 3 * u)), top, each, Head);
                Button(TechLevel, i, s_levels[i - 1], r, text, TipNow(TechLevel, i, i == Levels ? on ? "Hide every tech level" : "Show every tech level" : (on ? "Hide" : "Show") + " tech level " + s_levels[i - 1] + " formulas"), box is not null && box.IsEnabled());
                if (on) Picture(EnbModernIcons.Fill(s_line, 200), new(r.X + 3 * u, r.Bottom - 2 * u, r.Width - 6 * u, 2 * u));
            }
            top += Head + gap;
        }
        string heading = recent ? "Recent formulas" : depth switch { 0 => "Kinds of item", 1 => "Categories", 2 => "Types", _ => "Formulas" };
        string empty = recent ? "No recent formulas." : depth switch { 0 => "Click Browse to choose the kind of item.", 3 => "No formulas at the chosen tech levels.", _ => "Nothing here." };
        List(new(area.X, top, wide, area.Bottom - top), heading, empty, Chooses(page), Chooses(page), page.ListsRead, page.ChosenB8C, false);

        var side = new EnbUiRect(area.X + wide + gap, area.Y, area.Width - wide - gap, area.Height);
        Frame(EnbOwnFrameKind.Info, side);
        double x = side.X + 12 * u, width = side.Width - 24 * u, y = side.Y + 4 * u, big = Math.Round(64 * u);
        Heading("Result", x, y, width);
        Heading("Control interface", x + width - 2 * big, y, 2 * big, 2);
        y += Head;
        Slot(Nth(Target, 0), Big(x, y), false, empty: "The manufactured item appears here");
        Slot(Nth(Override, 0), Big(x + width - big, y), false, empty: "");
        Named(x + big + 12 * u, y, width - 2 * big - 24 * u, null);
        y += big + gap;
        Heading("Required items", x, y, width);
        y += Head;
        double slot = Math.Round(48 * u), half = (width - gap) / 2;
        Six(x, y, slot, Math.Round(6 * u));
        y += slot + gap * 2;
        Pair("Cost", Number(CostOf(Lab)), x, y, half);
        Pair("Your credits", Number(Credits), x + half + gap, y, half);
        y += row;
        Pair("Expected quality", Latin(page.Expected), x, y, half);
        Pair("Quality range", Latin(page.Range), x + half + gap, y, half);
        y += row + gap;
        double high = Math.Round(30 * u), buttons = side.Bottom - 10 * u - high, button = Math.Round(160 * u);
        if (Failure is { Length: > 0 } failure) Say(failure, Failed, x, y, width, buttons - gap);
        else if (page.WaitsForResult) Say("Manufacturing Target", false, x, y, width, buttons - gap);
        else if (page.HasSucceeded) Say("Attempt Succeeded", false, x, y, width, buttons - gap);
        Button(Press, Go, "Manufacture", new(side.Right - 12 * u - button, buttons, button, high), text, TipFrom("UI_MANUFACTURE", "ICON_GO", "Begin manufacturing."), MayMake(page));
    }

    protected override void Click(int part, int index, bool right)
    {
        if (part == ItemSlot && ClickedItem(index, right) || right || Page is not { } page || page.TimeBA8 != 0f && part != TechLevel) return;
        switch (part)
        {
            case Row when PressedRow(index) is >= 0 and var row:
                if (!Chooses(page)) page.ChoosePlace(row);
                else
                {
                    page.Pick(_choices[row]);
                    First = 0;
                }
                break;
            case Step:
                page.OnAction(index == Recent ? LastOnes : FirstStep + index);
                if (index != Recent) First = 0;
                break;
            case TechLevel when page.GetLevel(index) is { } box && box.IsEnabled():
                page.PressLevel(index);
                First = 0;
                break;
            case Press when MayMake(page): page.OnAction(Go); break;
        }
    }
}
