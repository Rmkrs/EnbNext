using System.Globalization;
using System.Numerics;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a page of Next's options in the client's menu of the options, on the model of retail's sliders (OPT04A): one switch below the other, those that hang on another one set in, and sliders, as many as retail's page has tracks (5) at most. What stands there holds at
/// once; "Ok" keeps it, and every other way out gives back what was.</summary>
internal sealed unsafe class EnbOptionNextWindow : EnbOptionPage
{
    /// <summary>The pages, as the menu brings them.</summary>
    internal const int Social = 0, Navigation = 1, Quality = 2, Modern = 3, Labels = 4;
    internal const int Ok = 2, Cancel = 3, Resolution = 4, SliderId = 6, FirstRow = 0x20;

    // How far what hangs on another one is set in, how much shorter the slider is than retail's, which has its name beside it, and what is left below the last line.
    private const float SetIn = 24f, Shorter = 40f, Foot = 10f;

    /// <summary>A slider of whole numbers.</summary>
    internal sealed record Range(int Least, int By, int Count, Func<EnbNextChoices, int> Is, Func<EnbNextChoices, int, EnbNextChoices> Set, string Unit, string[]? Words = null);

    /// <summary>A line of a page. <paramref name="Needs"/>: it can be changed only then.</summary>
    internal sealed record Row(string Text, int In, Func<EnbNextChoices, bool> Is, Func<EnbNextChoices, EnbNextChoices> Turn, Func<EnbNextChoices, bool>? Needs = null, Range? Slides = null)
    {
        public string Says(EnbNextChoices now) => Slides is { } range ? string.Create(CultureInfo.InvariantCulture, $"{Text} ({(range.Words is { } words ? words[range.Is(now)] : range.Is(now))}{range.Unit})") : Text;
    }

    internal static Row Q(string text, int @in, Func<EnbQualityOfLifeOptions, bool> @is, Func<EnbQualityOfLifeOptions, EnbQualityOfLifeOptions> turn, Func<EnbQualityOfLifeOptions, bool>? needs = null)
        => new(text, @in, c => @is(c.Quality), c => c with { Quality = turn(c.Quality) }, needs is null ? null : c => needs(c.Quality));

    internal static Row Slider(string text, Func<EnbNextChoices, bool> needs, Range range) => new(text, 1, static _ => false, static c => c, needs, range);

    /// <summary>How far control and the mouse turn the camera in space. The Modern UI has it on its page of the camera.</summary>
    internal static readonly Row TurnSpeed = new("Camera turn speed", 0, static _ => false, static c => c, null, new(EnbQualityOfLifeOptions.TurnSpeedMinimum, EnbQualityOfLifeOptions.TurnSpeedStep,
        (EnbQualityOfLifeOptions.TurnSpeedMaximum - EnbQualityOfLifeOptions.TurnSpeedMinimum) / EnbQualityOfLifeOptions.TurnSpeedStep + 1, static c => c.Quality.TurnSpeedPercent, static (c, now) => c with { Quality = c.Quality with { CameraTurnSpeed = now } }, "%"));

    private static readonly Row[] s_social =
    [
        Q("Auto-accept group invites", 0, static q => q.AutoAcceptGroupInvites, static q => q with { AutoAcceptGroupInvites = !q.AutoAcceptGroupInvites }),
        new("Tell my group when my reactor is low", 0, static c => c.Multibox.ReactorMessage, static c => c with { Multibox = c.Multibox with { ReactorMessage = !c.Multibox.ReactorMessage } }),
        Slider("Reactor level", static c => c.Multibox.ReactorMessage, new(EnbMultiboxOptions.ReactorMessageLeast, EnbMultiboxOptions.ReactorMessageStep, (EnbMultiboxOptions.ReactorMessageMost - EnbMultiboxOptions.ReactorMessageLeast) / EnbMultiboxOptions.ReactorMessageStep + 1,
            static c => c.Multibox.ReactorMessageLevel, static (c, now) => c with { Multibox = c.Multibox with { ReactorMessagePercent = now } }, "%")),
        new("Discord Rich Presence", 0, static c => c.Discord.Enabled, static c => c with { Discord = c.Discord with { Enabled = !c.Discord.Enabled } }),
        new("Share character name", 1, static c => c.Discord.IncludeCharacterName, static c => c with { Discord = c.Discord with { IncludeCharacterName = !c.Discord.IncludeCharacterName } }, static c => c.Discord.Enabled),
    ];

    private static readonly Row[] s_navigation =
    [
        new("Enable Route Planner", 0, static c => c.RoutePlanner, static c => c with { RoutePlanner = !c.RoutePlanner }),
        new("Enable Auto Pilot", 1, static c => c.AutoPilot, static c => c with { AutoPilot = !c.AutoPilot }, static c => c.RoutePlanner),
        new("Autopilot prefers my routes", 1, static c => c.Quality.PreferSavedRoutes, static c => c with { Quality = c.Quality with { PreferSavedRoutes = !c.Quality.PreferSavedRoutes } }, static c => c.RoutePlanner && c.AutoPilot),
        new("Use wormholes in routes", 1, static c => c.Quality.RouteWormholes, static c => c with { Quality = c.Quality with { RouteWormholes = !c.Quality.RouteWormholes } }, static c => c.RoutePlanner),
        Slider("Warp route", static _ => true, new(0, 1, EnbWarpPlanner.Names.Length, static c => c.Quality.WarpRoute is var kind && kind >= 0 && kind < EnbWarpPlanner.Names.Length ? kind : 0, static (c, now) => c with { Quality = c.Quality with { WarpRoute = now } }, "", EnbWarpPlanner.Names)),
        Q("Shade map outside the sector", 0, static q => q.MapSectorShading, static q => q with { MapSectorShading = !q.MapSectorShading }),
        Q("Enable map markers", 0, static q => q.MapMarkers, static q => q with { MapMarkers = !q.MapMarkers }),
        Q("Enable waypoint arrow", 0, static q => q.WaypointArrow, static q => q with { WaypointArrow = !q.WaypointArrow }),
        Slider("Arrow size", static c => c.Quality.WaypointArrow, new(EnbQualityOfLifeOptions.ArrowSizeMinimum, EnbQualityOfLifeOptions.ArrowSizeStep, (EnbQualityOfLifeOptions.ArrowSizeMaximum - EnbQualityOfLifeOptions.ArrowSizeMinimum) / EnbQualityOfLifeOptions.ArrowSizeStep + 1,
            static c => c.Quality.ArrowSizePercent, static (c, now) => c with { Quality = c.Quality with { WaypointArrowSize = now } }, "%")),
        Q("Show distance", 1, static q => q.WaypointArrowDistance, static q => q with { WaypointArrowDistance = !q.WaypointArrowDistance }, static q => q.WaypointArrow),
        Q("Always show height difference", 1, static q => q.WaypointArrowHeight, static q => q with { WaypointArrowHeight = !q.WaypointArrowHeight }, static q => q.WaypointArrow),
    ];

    private static readonly Row[] s_quality =
    [
        Q("Auto-accept trade", 0, static q => q.AutoAcceptTrade, static q => q with { AutoAcceptTrade = !q.AutoAcceptTrade }),
        Q("Auto form up", 0, static q => q.AutoFormUp, static q => q with { AutoFormUp = !q.AutoFormUp }),
        new("Enable damage meter", 0, static c => c.Multibox.EnableDamageMeter, static c => c with { Multibox = c.Multibox with { EnableDamageMeter = !c.Multibox.EnableDamageMeter } }),
        Slider("Encounter pause", static c => c.Multibox.EnableDamageMeter, new(1, 1, 60, static c => Math.Clamp(c.Multibox.EncounterPauseSeconds, 1, 60), static (c, now) => c with { Multibox = c.Multibox with { EncounterPauseSeconds = now } }, "s")),
        Q("Enable Loot all button", 0, static q => q.LootAll, static q => q with { LootAll = !q.LootAll }),
        new("Enable local multiboxing", 0, static c => c.Multibox.Enabled, static c => c with { Multibox = c.Multibox with { Enabled = !c.Multibox.Enabled } }),
        Q("Enable mission tracker", 0, static q => q.MissionTracker, static q => q with { MissionTracker = !q.MissionTracker }),
        Q("Track new missions automatically", 1, static q => q.MissionTrackerAutoTrack, static q => q with { MissionTrackerAutoTrack = !q.MissionTrackerAutoTrack }, static q => q.MissionTracker),
        Q("Show in stations", 1, static q => q.MissionTrackerStations, static q => q with { MissionTrackerStations = !q.MissionTrackerStations }, static q => q.MissionTracker),
        Q("Tracker background", 1, static q => q.MissionTrackerBackground, static q => q with { MissionTrackerBackground = !q.MissionTrackerBackground }, static q => q.MissionTracker),
        Q("Show clock", 0, static q => q.Clock, static q => q with { Clock = !q.Clock }),
        Q("Show stopwatch", 0, static q => q.Stopwatch, static q => q with { Stopwatch = !q.Stopwatch }),
        Q("Tooltips in a fixed position", 0, static q => q.FixedTooltips, static q => q with { FixedTooltips = !q.FixedTooltips }),
        Q("Mouse look and strafing in stations", 0, static q => q.StationFreeMovement, static q => q with { StationFreeMovement = !q.StationFreeMovement }),
        Q("Walk with W, A, S and D", 1, static q => q.StationLetterKeys, static q => q with { StationLetterKeys = !q.StationLetterKeys }, static q => q.StationFreeMovement),
        TurnSpeed,
        Q("Strict targeting", 0, static q => q.StrictTargeting, static q => q with { StrictTargeting = !q.StrictTargeting }),
        Q("Separate types of harvestables", 1, static q => q.StrictHarvestTypes, static q => q with { StrictHarvestTypes = !q.StrictHarvestTypes }, static q => q.StrictTargeting),
        Q("Same kind of enemy only", 1, static q => q.StrictEnemyNames, static q => q with { StrictEnemyNames = !q.StrictEnemyNames }, static q => q.StrictTargeting),
        Q("Hide warp tunnel", 0, static q => q.HideWarpTunnel, static q => q with { HideWarpTunnel = !q.HideWarpTunnel }),
        Q("Offer to send lag reports to the developer", 0, static q => q.LagReports, static q => q with { LagReports = !q.LagReports }),
        Q("Send them without asking", 1, static q => q.LagReportsAutomatic, static q => q with { LagReportsAutomatic = !q.LagReportsAutomatic }, static q => q.LagReports),
        Q("Keep the last 10 minutes for a black box file", 0, static q => q.BlackBox, static q => q with { BlackBox = !q.BlackBox }),
        Q("Send it with lag reports sent without asking", 1, static q => q.BlackBoxAutomatic, static q => q with { BlackBoxAutomatic = !q.BlackBoxAutomatic }, static q => q.LagReports && q.LagReportsAutomatic && q.BlackBox),
    ];

    private static readonly Row[] s_modern =
    [
        Q("Enable Modern UI", 0, static q => q.ModernUi, static q => q with { ModernUi = !q.ModernUi }),
        Slider("Chat text size", static c => c.Quality.ModernUi, new(EnbQualityOfLifeOptions.ChatTextMinimum, 1, EnbQualityOfLifeOptions.ChatTextMaximum - EnbQualityOfLifeOptions.ChatTextMinimum + 1,
            static c => c.Quality.ChatTextSize, static (c, now) => c with { Quality = c.Quality with { ModernChatTextSize = now } }, "")),
        Q("Percentages on hull, shield and energy bars", 1, static q => q.BarPercentages, static q => q with { BarPercentages = !q.BarPercentages }, static q => q.ModernUi),
        Q("Portrait on your own frame", 1, static q => q.OwnPortrait, static q => q with { OwnPortrait = !q.OwnPortrait }, static q => q.ModernUi),
        Q("Percentages on experience bars", 1, static q => q.ExperiencePercentages, static q => q with { ExperiencePercentages = !q.ExperiencePercentages }, static q => q.ModernUi),
        Q("Experience values on experience bars", 1, static q => q.ExperienceValues, static q => q with { ExperienceValues = !q.ExperienceValues }, static q => q.ModernUi),
        Q("Right-click on target to cancel targeting", 1, static q => q.RightClickCancelsTarget, static q => q with { RightClickCancelsTarget = !q.RightClickCancelsTarget }, static q => q.ModernUi),
        Q("Hide corpses in space (loot them from Local)", 1, static q => q.HideCorpses, static q => q with { HideCorpses = !q.HideCorpses }, static q => q.ModernUi),
        Q("Hide harvestables you cannot mine", 1, static q => q.HideHarvestables, static q => q with { HideHarvestables = !q.HideHarvestables }, static q => q.ModernUi),
        Q("Keep the Local window open on Escape", 1, static q => q.KeepLocalOnEscape, static q => q with { KeepLocalOnEscape = !q.KeepLocalOnEscape }, static q => q.ModernUi),
        Q("Connection indicator in the button bar", 1, static q => q.ConnectionIndicator, static q => q with { ConnectionIndicator = !q.ConnectionIndicator }, static q => q.ModernUi),
        Q("Attacker names on damage you take", 1, static q => q.AttackerNames, static q => q with { AttackerNames = !q.AttackerNames }, static q => q.ModernUi),
    ];

    private static readonly Row[] s_labels =
    [
        Q("Always show labels on objects in view", 0, static q => q.AlwaysShowLabels, static q => q with { AlwaysShowLabels = !q.AlwaysShowLabels }),
        .. Enumerable.Range(0, EnbObjectLabels.Count).Select(static kind => Q(EnbObjectLabels.Names[kind], 1, q => EnbObjectLabels.Shows(q.LabelKinds, kind), q => q with { LabelKinds = q.LabelKinds ^ 1 << kind }, static q => q.AlwaysShowLabels)),
    ];

    /// <summary>The pages by their number, with what the menu and the page call them.</summary>
    internal static readonly (string Button, string Title, Row[] Rows)[] Pages =
        [("Social", "Social Options", s_social), ("Navigation", "Navigation Options", s_navigation), ("Quality of Life", "Quality of Life", s_quality), ("Modern UI", "Modern UI", s_modern), ("Labels", "Object Labels", s_labels)];

    private readonly int _what;
    private readonly bool _fromChat;
    internal int What => _what;
    private readonly EnbNextOptions _own;
    private readonly Row[] _rows;
    private readonly EnbCheckGadget?[] _switches;
    private readonly EnbInterfaceTextElementRenderObj?[] _words;
    private readonly List<EnbRenderObjClass> _parts = [];
    private readonly List<(int Row, EnbSliderGadget Gadget)> _sliders = [];
    private EnbNextChoices _first, _now;            // as it opened, and as it stands there
    private bool _holds;

    /// <summary>What stands there now.</summary>
    internal EnbNextChoices Now => _now;
    internal Row[] Rows => _rows;
    internal EnbCheckGadget? Switch(int row) => _switches[row];
    internal EnbInterfaceTextElementRenderObj? Word(int row) => _words[row];
    internal EnbSliderGadget? Slide(int row)
    {
        foreach (var (at, slider) in _sliders) if (at == row) return slider;
        return null;
    }

    public EnbOptionNextWindow(EnbSClient sclient, EnbNextOptions own, int what, bool fromChat = false) : base(sclient, 0xE4, Resolution)
    {
        (_what, _own, _rows, _fromChat) = (what, own, Pages[what].Rows, fromChat);
        (_switches, _words) = (new EnbCheckGadget?[_rows.Length], new EnbInterfaceTextElementRenderObj?[_rows.Length]);
        _first = _now = own.Kept;
    }

    // As retail's page: the sliders let go of their parts before the model goes.
    protected override void Destruct()
    {
        CloseBase();
        foreach (var (_, slider) in _sliders) slider.Detach();
        base.Destruct();
        foreach (var part in _parts) part.ReleaseRef();
        _parts.Clear();
    }

    public override void Load()
    {
        if (!LoadModel("opt04a\0"u8, "fa_opt04a-interface.ini\0"u8)) return;
        var tooltips = "UI_OPTION_SLIDER\0"u8;
        AddPageButton(ExitId, "exit", null, tooltips);
        AddPageButton(Ok, "ok", "ok_opt04a", tooltips);
        AddPageButton(Cancel, "cancel", "cancel_opt04a", tooltips);
        AddPageButton(Resolution, "resolution", null, tooltips);
        Button(Resolution)?.SetEnabled(false);
        Button(Resolution)?.SetHidden(true);

        var model = Model84!;
        var texts = EnbAttachedTexts.Instance!.Peek(model)!;
        texts.SetText("title_opt04a\0"u8, EnbOwnParts.Named(Pages[_what].Title), 0);
        foreach (string name in (string[])["text00", "text01", "text02", "text03", "text04", "text05", "low", "high"]) texts.SetHidden(EnbOwnParts.Named(name + "_opt04a"), true);

        // The first line stands where retail's switch does, and all lie as far below each other as its sliders.
        var (check, ok, frame) = (EnbOwnParts.BoxOf(model, "check00"), EnbOwnParts.BoxOf(model, "ok"), EnbOwnParts.BoxOf(model, "frame"));
        var first = model.GetBoneTransform(model.GetBoneIndex("slider_00_min"));
        float down = first.M24 - model.GetBoneTransform(model.GetBoneIndex("slider_01_min")).M24;
        float text = model.GetBoneTransform(model.GetBoneIndex("text00")).M14 - check.Center.X;
        float longer = Math.Max(0f, MathF.Ceiling(EnbOwnParts.Top(ok) - (EnbOwnParts.Bottom(check) - (_rows.Length - 1) * down) + Foot));
        float up = longer > 0f ? longer / 2 - frame.Center.Y : 0f;
        int tracks = 0;
        for (int i = 0; i < _rows.Length; i++)
        {
            if (_rows[i].Slides is null) continue;
            string number = tracks++.ToString("00", CultureInfo.InvariantCulture);
            float y = check.Center.Y - i * down - model.GetBoneTransform(model.GetBoneIndex("slider_" + number + "_min")).M24;
            EnbOwnParts.Shorten(model, "track" + number, Shorter, y);
            EnbOwnParts.Move(model, "slider_" + number + "_min", Shorter, y);
            EnbOwnParts.Move(model, "slider_" + number + "_max", 0f, y);
        }

        if (longer > 0f)
        {
            EnbOwnParts.Lengthen(model, "frame", longer);
            EnbOwnParts.Move(model, "ok", 0f, -longer);
            EnbOwnParts.Move(model, "cancel", 0f, -longer);
            // Then it lies in the middle of the screen.
            model.SetPosition(new Vector3(0f, up, 0f));
            model.UpdateSubObjectTransforms();
        }

        for (int i = tracks; i < 5; i++) Hide(model, string.Create(CultureInfo.InvariantCulture, $"track{i:00}"));
        for (int i = 0; i < _rows.Length; i++)
        {
            var row = _rows[i];
            float x = row.In * SetIn, y = -i * down;
            if (row.Slides is null)
            {
                var part = EnbOwnParts.Copy(model, "check00", x, y);
                _parts.Add(part);
                Objects58.Add(part, null);
                var its = _switches[i] = new EnbCheckGadget(part, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
                Gadgets64.Add(its, FirstRow + i, View48);
                its.SetSort(-1);
            }

            var word = _words[i] = EnbOwnParts.Word(model, "text00_opt04a\0"u8, "text01_opt04a\0"u8, row.Says(_now));
            word.SetStaticSortLevel(EnbAttachedTexts.Instance.Get("ok_opt04a\0"u8, model).GetStaticSortLevel());
            _parts.Add(word);
            Objects58.Add(word, null);
            EnbOwnParts.Put(word, check.Center.X + x + text, check.Center.Y + y + up);
        }

        Hide(model, "check00");
        for (int i = 0; i < _rows.Length; i++)
        {
            if (_rows[i].Slides is null) continue;
            var slider = AddSlider(SliderId + _sliders.Count, false);
            slider.Attach(model, true, _sliders.Count);
            WheelOnItsLine(slider, model, down);
            _sliders.Add((i, slider));
        }

        AddBack(false, default);
    }

    private static void Hide(EnbRenderObjClass model, string name)
    {
        var part = model.GetSubObjectByName(name);
        part?.SetHidden(true);
        part?.ReleaseRef();
    }

    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _first = _now = _own.Kept;
            _holds = true;
            OpenPanel();
            for (int i = 0; i < _rows.Length; i++) _switches[i]?.SetOn(_rows[i].Is(_now));
            foreach (var (row, slider) in _sliders)
            {
                var range = _rows[row].Slides!;
                slider.SetRange(range.Count, 1f, true);
                slider.SetValue((range.Is(_now) - range.Least) / range.By, true);
            }

            Show();
        }
        finally { sort.Close(); }
    }

    /// <summary>However it closes: what was not kept holds no longer.</summary>
    public override void Close()
    {
        if (_holds) _own.Show(null);
        _holds = false;
        base.Close();
    }

    // Which lines can be changed, and what is written beside them.
    private void Show()
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            bool on = _rows[i].Needs?.Invoke(_now) != false;
            if (_switches[i] is { } its && its.IsEnabled() != on) its.SetEnabled(on);
            if (Slide(i) is { } slider && slider.IsEnabled() != on) slider.SetEnabled(on);
            if (_words[i] is not { } word) continue;
            word.Field2FC = on ? 1f : 0.33f;
            word.Byte4C5 = 0;
        }
    }

    // What the player changed here, over what is kept by now: another way (the button of the damage meter, another client) may have changed the rest.
    internal static EnbNextChoices Changed(IEnumerable<Row> rows, EnbNextChoices first, EnbNextChoices now, EnbNextChoices kept)
    {
        foreach (var row in rows)
            if (row.Slides is { } range)
            {
                if (range.Is(now) != range.Is(first)) kept = range.Set(kept, range.Is(now));
            }
            else if (row.Is(now) != row.Is(first) && row.Is(kept) != row.Is(now)) kept = row.Turn(kept);
        return kept;
    }

    private void Take(EnbNextChoices now)
    {
        if (now.Quality != _now.Quality) _own.Show(now.Quality);
        _now = now;
        Show();
    }

    public override void Step()
    {
        base.Step();
        if (Value98 != 0) return;
        foreach (var (at, slider) in _sliders)
        {
            if (!slider.IsEnabled() || _rows[at] is not { Slides: { } range } row) continue;
            int now = range.Least + (int)MathF.Round(slider.Value_D4) * range.By;
            if (now == range.Is(_now)) continue;
            Take(range.Set(_now, now));
            _words[at]!.SetTextWidgetText(EnbOwnParts.Named(row.Says(_now)), 0);
        }
    }

    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId or Ok or Cancel:
                PlayClick();
                if (id == Ok)
                {
                    _own.Keep(Changed(_rows, _first, _now, _own.Kept));
                    _holds = false;
                }

                // From the menu of the chat there is no way back, as with retail's pages.
                if (id == ExitId || _fromChat) Finish();
                else Finish(1);
                return true;
            default:
                if (id < FirstRow || id >= FirstRow + _rows.Length || _switches[id - FirstRow] is null) return false;
                PlaySwitch();
                Take(_rows[id - FirstRow].Turn(_now));
                return true;
        }
    }
}
