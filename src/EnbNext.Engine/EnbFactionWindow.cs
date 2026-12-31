using System.Globalization;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A row of the factions (0x7C bytes, vtable 00AF1820; ui_faction.cpp, 0058E210..0058E950): a button with the name, and two gauges, how much that faction likes the player and how much it hates him. Type: base +0x64, +0x7C.</summary>
public sealed unsafe class EnbFactionRowGadget : EnbUiButtonGadget
{
    /// <summary>00AF18E4: what the server says, 10,000 at most, as a part of 1; 00AE74F8 and 00AE9AE4: so near to nothing both gauges show it, half of that each.</summary>
    private const float Scale = 0.0001f, Neutral = 0.1f, HalfNeutral = 0.05f;

    /// <summary>+0x64: the key of the faction.</summary>
    private EnbHeapString _key64;
    /// <summary>+0x74 / +0x78; none without the row in the model.</summary>
    public EnbGaugeGadget? Love74 { get; private set; }
    /// <inheritdoc cref="Love74"/>
    public EnbGaugeGadget? Hate78 { get; private set; }

    /// <summary>0058E210(mesh, number) (RET 8): without its part in the model reported (line 0x157), and the row is on nothing.</summary>
    public EnbFactionRowGadget(EnbBridgeInterfaceMesh mesh, int number) : base(null, 5, 5)
    {
        _key64.Construct();
        var model = mesh.Model1C!;
        if (model.GetSubObjectByName(EnbSlotRenders.PartName("HIGHLIGHT%02d", number)) is not { } part)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F1BC, EnbFactionWindow.File, 0x157);
            return;
        }
        SetObject(part);
        Love74 = new EnbGaugeGadget(model, EnbSlotRenders.PartName("LOVE_BAR%02d", number));
        Love74.ResetValue(0f);
        Hate78 = new EnbGaugeGadget(model, EnbSlotRenders.PartName("HATE_BAR%02d", number));
        Hate78.ResetValue(0f);
        Span<byte> name = stackalloc byte[0x10];
        "NAME00_TSI30A\0"u8.CopyTo(name);
        name[5] += (byte)number;
        SetTextElement(EnbAttachedTexts.Instance!.Get(name, model));
        part.ReleaseRef();
    }

    /// <summary>vt+0 0058E5F0 -> 0058E620.</summary>
    protected override void Destruct()
    {
        Destroy(Love74);
        Love74 = null;
        Destroy(Hate78);
        Hate78 = null;
        _key64.Destruct();
        base.Destruct();
    }

    /// <summary>vt+0x40 0058E6F0(on) (RET 4): the gauges go with it; the button itself stays as it is, and so does its text.</summary>
    public override void SetEnabled(bool on)
    {
        Love74?.SetHidden(!on);
        Hate78?.SetHidden(!on);
        SetEnabledBase(on);
    }

    /// <summary>SetFactionRowFactionAndReaction 0058E740(key, what the server says) (RET 8; raw): from -1 to 1. Between -0.1 and 0.1 both gauges show a part.</summary>
    public void SetFaction(ReadOnlySpan<byte> key, float reaction)
    {
        fixed (byte* text = key) _key64.Assign(text, (uint)key.Length);
        fixed (EnbHeapString* own = &_key64)
        {
            var name = EnbFactionNames.FindName(own);
            Text34?.SetTextWidgetText(new ReadOnlySpan<byte>(name->CStr(), (int)name->Length + 1), 0);
        }
        float value = reaction * Scale;
        if (value < -1f) value = -1f;
        else if (value > 1f) value = 1f;
        float love, hate;
        if (MathF.Abs(value) < Neutral) (love, hate) = (value + HalfNeutral, HalfNeutral - value);
        else (love, hate) = value < 0f ? (0f, -value) : (value, 0f);
        Love74?.ResetValue(love);
        Hate78?.ResetValue(hate);
    }

    /// <summary>What is said of its faction, in that window.</summary>
    public void ShowIn(EnbFactionPanelWindow panel)
    {
        fixed (EnbHeapString* own = &_key64) panel.Show(own);
    }
}

/// <summary>What the factions think of the player (0xE4 bytes, vtable 00AF1774; ui_faction.cpp, 0058D080..0058E210): the third page of the window of the character, six at once in the order the server says, with a scroll bar, and beside it what a faction is about.
/// The model is tsi30a. Managed with the other windows. Type: base +0xAC, +0xE4.</summary>
public sealed unsafe class EnbFactionWindow : EnbMeshWindow
{
    /// <summary>00B7F120: ui_faction.cpp.</summary>
    internal const uint File = 0x00B7F120;
    private const uint NoSClient = 0x00B766B4;

    public const int Rows = 6;
    private const int SliderId = 8, BackId = 9, Orders = 0x16, None = -1;

    internal static ReadOnlySpan<byte> LayoutFile => "fa_tsi30a.ini\0"u8;

    /// <summary>+0xAC: what is beside it, counted.</summary>
    public EnbFactionPanelWindow? PanelAC { get; private set; }
    /// <summary>+0xB0 / +0xB4: the picture behind a row and the one of a chosen row, counted. Nothing is done with them, as in retail.</summary>
    private EnbTextureClass? _plainB0, _chosenB4;
    /// <summary>+0xB8: whom the player belongs to, counted.</summary>
    private EnbInterfaceTextElementRenderObj? _affiliationB8;
    /// <summary>+0xBC.</summary>
    public EnbSliderGadget? SliderBC { get; private set; }
    /// <summary>+0xC0: the first that is shown.</summary>
    public int FirstC0 { get; private set; }
    /// <summary>+0xC4: the row whose faction is beside it; -1 none.</summary>
    public int ChosenC4 { get; private set; } = None;
    /// <summary>+0xC8.</summary>
    private readonly EnbFactionRowGadget?[] _rowsC8 = new EnbFactionRowGadget?[Rows];

    public EnbFactionRowGadget? GetRow(int row) => _rowsC8[row];

    /// <summary>ConstructCharacterFactionPanel 0058D080(sclient) (RET 4). (The names of the factions are read at the first question, <see cref="EnbFactionNames"/>.)</summary>
    public EnbFactionWindow(IEnbInterfaceClient? client) : base(new EnbBridgeInterfaceMesh("tsi30a", 2), client, 0xE4) => EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);

    /// <summary>vt+0 0058D1B0 -> 0058D1E0.</summary>
    protected override void Destruct()
    {
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        SliderBC?.Detach();
        PanelAC?.Release();
        PanelAC = null;
        _affiliationB8?.ReleaseRef();
        _affiliationB8 = null;
        _chosenB4?.ReleaseRef();
        _plainB0?.ReleaseRef();
        _chosenB4 = _plainB0 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 0058D400: without the model reported (line 0x78), and no more is made. A picture that is not there is asserted (lines 0x8B and 0x8F).</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F118, File, 0x78);
            return;
        }
        PanelAC = new EnbFactionPanelWindow(Client40?.GetSClient());
        PanelAC.Load();
        EnbAttachedTexts.Instance!.Add(model);
        _affiliationB8 = EnbAttachedTexts.Instance.Hold("AFFILIATED_TSI30A\0"u8, model);
        for (int i = 0; i < Rows; i++)
        {
            var row = _rowsC8[i] = new EnbFactionRowGadget(Mesh84, i);
            Gadgets64.Add(row, i + 1, View48);
            AddMeshGadget(row);
        }
        _plainB0 = _rowsC8[Rows - 1]!.GetTexture();
        _plainB0?.AddRef();
        if (_plainB0 is null) EnbRetailReport.ReportAssertionFailure(0x00B7F0E8, File, 0x8B);
        _chosenB4 = EnbW3DAssetManager.Instance!.GetTexture("I_blank_SEL.tga", 1, 0, true);
        if (_chosenB4 is null) EnbRetailReport.ReportAssertionFailure(0x00B7F0BC, File, 0x8F);
        var back = model.GetSubObjectByName("new_frame");
        Gadgets64.Add(new EnbWindowBackGadget(back), BackId, View48);
        SliderBC = new EnbSliderGadget(false);
        SliderBC.Attach(model, false, 0);
        Gadgets64.Add(SliderBC, SliderId, View48);
        back?.ReleaseRef();
    }

    /// <summary>vt+0x7C 0058D3C0(view, open) (RET 8).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        PanelAC?.SetView(view, false);
        base.SetView(view, open);
    }

    /// <summary>vt+0x58 0058D9F0, on its own layer.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            ShowList(true);
            base.Open();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0058DA80. (Which row was chosen is kept, so that a press on it does nothing but forget it the next time.)</summary>
    public override void Close()
    {
        if (!Open7C) return;
        PanelAC!.Close();
        base.Close();
    }

    /// <summary>vt+0x60 0058DAB0: no sclient (line 0xB6) and no tree of the player (0xB9) are reported, and no more.</summary>
    public override void Step()
    {
        if (Client40?.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSClient, File, 0xB6);
            return;
        }
        if (client.PlayerTree12C0 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F154, File, 0xB9);
            return;
        }
        ShowList(false);
        base.Step();
    }

    /// <summary>vt+0x68 0058DB30(id) (RET 4): 1 to 6 a row, a second time none; 8 the scroll bar, which others hear too; 9 the back.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case >= 1 and <= Rows:
                if (ChosenC4 != None) PanelAC!.Close();
                ChosenC4 = id - 1 == ChosenC4 ? None : id - 1;
                if (ChosenC4 != None) _rowsC8[ChosenC4]!.ShowIn(PanelAC!);
                return true;
            case SliderId:
                int first = (int)EnbX87.Ftol(SliderBC!.Value_D4);
                if (FirstC0 != first)
                {
                    FirstC0 = first;
                    ShowList(true);
                }
                return false;
            default:
                return id == BackId;
        }
    }

    // The factions the server has told of, or, without "all", when something of them is new.
    private EnbReputationAuxData* FindReputation(bool all)
    {
        if (Client40 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7DB1C, File, 0xE9);
            return null;
        }
        if (Client40.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSClient, File, 0xEB);
            return null;
        }
        if (client.PlayerTree12C0 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78154, File, 0xEE);
            return null;
        }
        var reputation = &((EnbLocalPlayerAuxData*)client.PlayerTree12C0)->Reputation;
        uint state = reputation->Object.Property.State;
        return (all ? state == 0 : state < 2) ? null : reputation;
    }

    /// <summary>RefreshCharacterFactionPanel 0058DC20(all) (RET 4; raw): the first faction for each number of the server's order, 0 to 21, those that have a name; from <see cref="FirstC0"/> on, counted with those without, six. Behind the last one the rows are off.
    /// When the bar stands behind the end, all from the first one.</summary>
    private void ShowList(bool all)
    {
        while (true)
        {
            var reputation = FindReputation(all);
            if (reputation == null) return;
            var affiliation = EnbGadget.TextOf(reputation->Affiliation.Value);
            _affiliationB8!.SetTextWidgetText(new ReadOnlySpan<byte>(reputation->Affiliation.Value, affiliation.Length + 1), 0);
            var factions = &reputation->Faction;
            int count = factions->Count, order = 0, named = 0, shown = 0;
            for (int n = 0; n < count; n++)
            {
                EnbFactionAuxData* found = null;
                for (; found == null && order < Orders; order++)
                    for (int i = 0; i < count && found == null; i++)
                        if (((EnbFactionAuxData*)factions->Begin[i])->Order.Value == order) found = (EnbFactionAuxData*)factions->Begin[i];
                if (found == null) break;
                var name = EnbGadget.TextOf(found->Name.Value);
                if (name.IsEmpty) continue;
                named++;
                if (n < FirstC0 || shown >= Rows) continue;
                ShowRow(_rowsC8[shown++]!, name, found->Reaction.Value);
            }
            for (; shown < Rows; shown++) _rowsC8[shown]!.SetEnabled(false);
            if (FirstC0 == 0 || FirstC0 + Rows <= named)
            {
                SliderBC!.SetRange(named, Rows, true);
                if ((int)EnbX87.Ftol(SliderBC.Value_D4) != FirstC0) SliderBC.SetValue(FirstC0, false);
                return;
            }
            FirstC0 = 0;
            all = true;
        }
    }

    private static void ShowRow(EnbFactionRowGadget row, ReadOnlySpan<byte> name, float reaction)
    {
        row.SetFaction(name, reaction);
        row.SetEnabled(true);
        Span<byte> text = stackalloc byte[0x40];
        "Reaction : "u8.CopyTo(text);
        ((double)reaction).TryFormat(text[11..], out int length, "F1", CultureInfo.InvariantCulture);
        row.SetTooltip(text[..Math.Min(11 + length, 0x1F)]);
    }
}

/// <summary>What a faction is about, beside the factions (0xC8 bytes, vtable 00AF1988; ui_faction_panel.cpp, 0058EB50..0058F050): the model TSI30B with its name and its description. (+0xAC, a text, is used by nobody.) Managed with the other windows. Type:
/// base +0xC0, +0xC8.</summary>
public sealed unsafe class EnbFactionPanelWindow : EnbMeshWindow
{
    /// <summary>00B7F1F8: ui_faction_panel.cpp.</summary>
    private const uint File = 0x00B7F1F8;
    private const int ExitId = 1, BackId = 2;

    /// <summary>+0xC0.</summary>
    public EnbUiButtonGadget? ExitC0 { get; private set; }
    /// <summary>+0xC4: the texts of the model.</summary>
    private EnbAttachedTextSet? _textsC4;

    /// <summary>0058EB50(sclient) (RET 4).</summary>
    public EnbFactionPanelWindow(IEnbInterfaceClient? client) : base(new EnbBridgeInterfaceMesh("TSI30B", 1), client, 0xC8)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, EnbFactionWindow.LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
    }

    /// <summary>vt+0 0058EC80 -> 0058ECB0.</summary>
    protected override void Destruct()
    {
        _textsC4 = null;
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, EnbFactionWindow.LayoutFile);
        base.Destruct();
    }

    /// <summary>vt+0x54 0058EDC0: a model without texts is asserted (line 0x51).</summary>
    public override void Load()
    {
        ExitC0 = new EnbUiButtonGadget(Mesh84, "EXIT01", 0x55, 3);
        Gadgets64.Add(ExitC0, ExitId, View48);
        _textsC4 = EnbAttachedTexts.Instance!.Peek(Mesh84.Model1C);
        if (_textsC4 is null) EnbRetailReport.ReportAssertionFailure(0x00B7F1EC, File, 0x51);
        Gadgets64.Add(new EnbWindowBackGadget(Mesh84.Model1C), BackId, View48);
    }

    /// <summary>vt+0x68 0058EF80(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        if (id != ExitId) return false;
        EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
        Close();
        return true;
    }

    /// <summary>0058EFC0(key) (RET 4): it opens with that faction.</summary>
    public void Show(EnbHeapString* key)
    {
        if (_textsC4 is { } texts)
        {
            var name = EnbFactionNames.FindName(key);
            texts.SetLines("WRAP_NAME_TSI30B\0"u8, new ReadOnlySpan<byte>(name->CStr(), (int)name->Length + 1));
            var about = EnbFactionNames.FindDescription(key);
            texts.SetLines("WRAP_DESC_TSI30B\0"u8, new ReadOnlySpan<byte>(about->CStr(), (int)about->Length + 1));
        }
        Open();
    }
}
