using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the others of the group: each with his name over hull and shield, and the sign he sent last; no buttons. A click chooses him as the target, the right button opens what can be done with him and with the group.
/// Who is not in the sector is dim and has empty bars, who asks for help lights up. What it shows and does is that of the client's own window of the group, in space or in the station, which stays as it is behind it.</summary>
internal sealed unsafe partial class EnbOwnGroup(EnbOwnDesk desk, Func<EnbSClient?> client, Func<EnbGroupWindow?> window) : EnbOwnHud(desk)
{
    internal const int Member = 1, Sign = 2, Hull = 3, Shield = 4, Formation = 5, Reactor = 7;

    /// <summary>The option of the layout: the names stand beside the bars, in one row.</summary>
    internal const string NameBeside = "ModernGroup/NameBeside";

    private const double Wide1 = 200, WideBeside = 270, Low = 24, Plate = 18, Pad = 6, Thick = 13, High = Plate + Thick + 9, Between = 4, NameRoom = 100, Letters = 13.5;

    public override string Name => "Group";
    protected override EnbUiGroup Part => EnbUiGroup.ModernGroup;
    protected override int Arrangement => IsChosen(NameBeside) ? 1 : 0;

    // Where the whole group would cover another part at its first place it stands beside or over that, and where there is no room for all over each other in two columns.
    private (double Right, double Bottom, int Rows) Columns(double width, double step)
    {
        var (right, bottom) = Desk.IsAtFirst ? Corner(window()) : _corner;
        if (Desk.IsAtFirst || Desk.IsPut(Part)) return (right, bottom, _all.Length);
        double high = _all.Length * step - Between, top = _beside.ClockBottom / Zoom;
        // The round buttons of the player's other characters stand at its left, and can be higher than a row.
        int circles = Math.Clamp(Circles?.Invoke()?.Count ?? 0, 0, Most);
        double aside = circles == 0 ? 0 : RoomOf(circles), deep = circles == 0 ? 0 : Math.Max(0, (_retailHigh * Room.Height / 480 - step + Between) / 2);
        if (bottom - high < top) bottom = top + Between + high;
        if (_beside.Buttons is { } buttons && buttons.Y / Zoom < bottom && buttons.X / Zoom < right) right = buttons.X / Zoom - Between;
        if (_beside.Target is not { } target || right - width - aside >= target.Right / Zoom || bottom + deep <= target.Y / Zoom) return (right, bottom, _all.Length);
        bottom = target.Y / Zoom - 2 * Between - deep;
        return (right, bottom, bottom - high >= top ? _all.Length : (_all.Length + 1) / 2);
    }

    private double RoomOf(int circles) => Between + Math.Min(circles, 6) * (circles > 6 ? 21 : 16.5) * Room.Width / 640;

    private EnbOwnDesk.Others _beside;
    private EnbUiRect _whole;
    protected override EnbUiRect WholeOf(EnbUiGroup part) => _whole;
    public override bool Replaces(nuint key) => window()?.Key == key;

    /// <summary>Next's option: how full the bars are stands on them.</summary>
    public bool ShowsPercent
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Dirty();
        }
    }

    /// <summary>The player's other clients, who may share how full their reactors are; null: none.</summary>
    public IEnbOwnFarHarvests? Others { get; set; }

    // One of the others, as he was in the last frame.
    private sealed class One
    {
        public string Name = "", Model = "";
        public uint Id;
        public bool IsThere, Asks, AboutTarget;
        public float HullNow, HullMost, ShieldPart, ShieldMost;
        public float SignLeft;
        /// <summary>In whole percent; -1: he does not share it.</summary>
        public int Reactor = -1;
        public uint SignSince;
        public readonly EnbRetailGaugeTrail HullTrail = new(), ShieldTrail = new();
        public string? Said;
        public (int Part, int Now, int Most) SaidOf;
        public float HullPart => HullMost >= 1 ? Math.Clamp(HullNow / HullMost, 0, 1) : 0;
        public float ShieldFull => Math.Clamp(ShieldPart, 0, 1);
    }

    private readonly One[] _all = [.. Enumerable.Range(0, EnbGroupWindow.Most).Select(_ => new One())];
    private int _count;
    private bool _inStation, _calls, _lights;
    private uint _time;
    private (double Right, double Bottom) _corner;

    protected override bool Read()
    {
        uint now = Desk.Clock(), passed = Math.Min(1000, unchecked(now - _time));
        _time = now;
        var theirs = client();
        var group = window();
        if (Keep(ref _beside, Desk.OthersNow)) Dirty();
        if (Desk.Samples(Part)) return ReadSamples(group);
        bool sampled = _samples;
        if (sampled)
        {
            _samples = false;
            foreach (var one in _all) one.Id = uint.MaxValue; // whoever comes is another one
        }

        int count = theirs is null || group is null || !theirs.IsInGroup() ? 0 : group.Count;
        bool changed = Keep(ref _count, count) | sampled;
        if (count == 0) return changed | ReadCircles(theirs);
        changed |= Keep(ref _inStation, group!.WithoutButtonsF1) | Keep(ref _calls, group.CallsEC > 0f) | Keep(ref _corner, Corner(group));
        bool asks = false;
        for (int i = 0; i < count; i++)
        {
            var (his, one) = (group.Member(i), _all[i]);
            bool another = Keep(ref one.Id, his.Id14);
            changed |= another | ReadName(theirs!, his, one) | Keep(ref one.Asks, his.Offers20 > 0f);
            asks |= one.Asks;
            // The sign; it moves from when it came, and so does the same one sent again.
            float left = his.Sign28 == null || his.SignObject38 is null ? 0f : his.SignLeft24;
            bool shown = left > 0f;
            if (Keep(ref one.Model, shown ? EnbGadget.TextOf(his.Sign28) : default) | (shown && left > one.SignLeft))
            {
                one.SignSince = now;
                changed = true;
            }
            one.SignLeft = left;
            changed |= Keep(ref one.AboutTarget, shown && his.AboutTarget1D);
            // What the bars show.
            var obj = one.Id == 0 ? null : theirs!.FindClientObjectByObjectId(one.Id);
            var tree = obj is null ? null : obj.AuxDataTree;
            // He came into the sector or left it: at once, as in retail, whose gauges are made anew then, empty without his ship (00595530, 005DC390).
            bool moved = Keep(ref one.IsThere, obj is not null);
            changed |= moved;
            // His reactor is known from his own client wherever he is, but goes with the other two.
            changed |= Keep(ref one.Reactor, one.Id == 0 || Others?.ReactorOf(one.Id) is not { } reactor ? -1 : one.IsThere ? reactor : 0);
            changed |= Keep(ref one.HullNow, tree == null ? 0 : EnbShipHealthGauges.GetNumber(tree, EnbAuxDataNames.HullPoints)) | Keep(ref one.HullMost, tree == null ? 0 : EnbShipHealthGauges.GetNumber(tree, EnbAuxDataNames.MaxHullPoints))
                | Keep(ref one.ShieldPart, tree == null ? 0 : EnbShipHealthGauges.GetFraction(tree, EnbAuxDataNames.ShieldPercent, theirs!.FrameTime)) | Keep(ref one.ShieldMost, tree == null ? 0 : EnbShipHealthGauges.GetNumber(tree, EnbAuxDataNames.MaxShieldPower));
            if (another || moved)
            {
                one.HullTrail.Reset(one.HullPart);
                one.ShieldTrail.Reset(one.ShieldFull);
                continue;
            }
            changed |= one.HullTrail.Active | one.ShieldTrail.Active;
            one.HullTrail.Update(one.HullPart, passed);
            one.ShieldTrail.Update(one.ShieldFull, passed);
        }
        return changed | ReadCircles(theirs) | Keep(ref _lights, asks && now / 400 % 2 == 0);
    }

    private bool _samples;

    // Edit mode: a whole group, all in the sector.
    private bool ReadSamples(EnbGroupWindow? group)
    {
        bool changed = Keep(ref _corner, Corner(group));
        if (_samples) return changed;
        (_samples, _count, _inStation, _calls, _lights, _circles) = (true, _all.Length, false, false, false, 0);
        for (int i = 0; i < _count; i++)
        {
            var one = _all[i];
            (one.Name, one.Model, one.Id, one.IsThere, one.Asks, one.AboutTarget, one.Reactor) = ("Member " + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "", uint.MaxValue, true, false, false, -1);
            (one.HullNow, one.HullMost, one.ShieldPart, one.ShieldMost, one.SignLeft) = (100, 100, 1, 100, 0);
            one.HullTrail.Reset(1);
            one.ShieldTrail.Reset(1);
        }

        return true;
    }

    // The first name of the person when the client knows him, else as the group has him.
    private static bool ReadName(EnbSClient theirs, EnbGroupMember his, One one)
    {
        if (theirs.FindAvatarData(his.Id14) is not { } person) return Keep(ref one.Name, his.Name04.Span);
        var bytes = person.Bytes.AsSpan(0xD4, EnbClientAvatarData.NameSize);
        int end = bytes.IndexOf((byte)0);
        return Keep(ref one.Name, end < 0 ? bytes : bytes[..end]);
    }

    /// <summary>Where the client's window has its first row: ours stand on it and grow upwards, as its do.</summary>
    private (double Right, double Bottom) Corner(EnbGroupWindow? group)
    {
        double zoom = Desk.Zoom;
        if (group?.Mesh84?.Model1C is not { } model || Desk.Models["tsi03a_frame", "GROUP"] is not { } art)
            return (Desk.Size.Width / zoom * (1 - EnbModernMeasures.GutterDesign / 640), Math.Round(Desk.Size.Height / zoom * .64));
        var bone = model.GetBoneTransform("GROUP00");
        double depth = bone.M34 + art.Model.Transform.M34, near = 320 / (320 - depth);
        _retailHigh = art.Design.Height * near;
        return (Math.Round((320 + (art.Design.Right + bone.M14) * near) * Desk.Size.Width / 640 / zoom), Math.Round((240 + (art.Design.Bottom - bone.M24) * near) * Desk.Size.Height / 480 / zoom));
    }

    // ---- how it looks

    protected override void Put()
    {
        if (_count == 0) return;
        bool beside = IsChosen(NameBeside);
        double width = beside ? WideBeside : Wide1, height = beside || _inStation ? Low : High, step = height + Between, room = beside ? NameRoom : width - 2 * Pad;
        var (right, bottom, rows) = Columns(width, step);
        // Beside each row of the right column the circles have room, also while nobody is there to have them.
        int circles = Math.Clamp(Circles?.Invoke()?.Count ?? 0, 0, Most);
        double apart = Between + (circles == 0 ? 0 : Between + RoomOf(circles));
        EnbUiRect At(int i) => new(right - width - i / rows * (width + apart), bottom - (i % rows + 1) * step + Between, width, height);
        var last = At(_all.Length - 1);
        _whole = Up(new(last.X, At(rows - 1).Y, right - last.X, bottom - At(rows - 1).Y));
        double top = At(Math.Min(_count, rows) - 1).Y, x = At(_count - 1).X;
        Bounds = Up(new(x, top, right - x, bottom - top));
        if (_calls)
        {
            // The leader has chosen a formation, and the player does not fly in it.
            var line = new EnbUiRect(right - width, top - Plate - 2, width, Plate);
            Say("Formation ready", line, new(1, .85f, .3f), Letters);
            Spot(Formation, 0, line);
        }
        for (int i = 0; i < _count; i++) PutOne(i, At(i), beside, room);
        for (int i = 0; i < _count; i++) PutCircles(i, At(i));
    }

    private void PutOne(int i, EnbUiRect box, bool beside, double room)
    {
        var one = _all[i];
        Box(EnbOwnFrameKind.Window, box);
        bool lights = one.Asks && _lights;
        if (lights || Hover.Part is Member or Sign or Hull or Shield or Reactor && Hover.Index == i)
            Picture(lights ? EnbModernIcons.Fill(new(1, .8f, .3f), 46) : EnbModernIcons.Fill(new(.6f, .75f, 1), 26), Up(new(box.X + 3, box.Y + 3, box.Width - 6, box.Height - 6)));
        Spot(Member, i, box);
        var name = new EnbRgb(.92f, .94f, 1);
        if (_inStation)
        {
            // No ships there.
            double wide = box.Width - 2 * Pad - 2;
            Say(Fit(one.Name, wide, Letters), new(box.X + Pad + 1, box.Y, wide, box.Height), name, Letters);
            return;
        }
        var art = one.Model.Length == 0 ? null : Desk.Models[one.Model];
        double sign = art is null ? 0 : (beside ? Low : Plate) - 4;
        var area = beside ? new EnbUiRect(box.X + Pad + 1, box.Y, room - sign - 4, box.Height) : new EnbUiRect(box.X + Pad + 1, box.Y + 2, room - sign - 2, Plate);
        Say(Fit(one.Name, area.Width, Letters), area, one.IsThere ? name : new(.58f, .62f, .7f), Letters);
        if (art is not null)
        {
            var r = new EnbUiRect(box.X + Pad + room - sign - (beside ? 2 : 0), area.Y + (area.Height - sign) / 2, sign, sign);
            var model = Model(art, Up(r));
            (model.Runs, model.Since) = (true, one.SignSince);
            if (one.AboutTarget) Spot(Sign, i, r);
        }
        PutBars(i, one, beside ? new(box.X + Pad + room, box.Y + (Low - Thick) / 2, box.Width - 2 * Pad - room, Thick) : new(box.X + Pad, box.Bottom - Pad - Thick, box.Width - 2 * Pad, Thick));
    }

    private void PutBars(int i, One one, EnbUiRect r)
    {
        // One of the player's own who shares it has his reactor first; the hull keeps its length, and the shield gives up the room.
        double inner = r.Width - 4 * Stop, first = one.Reactor < 0 ? 0 : Math.Round(inner * (1 - HullShare) * .45), left = first > 0 ? r.X + first + 2 * Stop : r.X;
        var hull = new EnbUiRect(left + Stop, r.Y, inner * HullShare, r.Height);
        var shield = new EnbUiRect(hull.Right + 2 * Stop, r.Y, r.Right - Stop - hull.Right - 2 * Stop, r.Height);
        Gauge("tsi08a", "HULL_BAR1", hull, one.HullTrail.Trail);
        Gauge("tsi01a", "HULL_BAR0", hull, one.HullPart);
        Gauge("tsi01a", "SHIELD_BAR1", shield, one.ShieldTrail.Trail);
        Gauge("tsi01a", "SHIELD_BAR0", shield, one.ShieldFull);
        Stops(hull);
        Stops(shield);
        if (ShowsPercent && one.IsThere)
        {
            Percent(one.HullPart, hull, 10);
            Percent(one.ShieldFull, shield, 10);
        }
        double middle = hull.Right + Stop;
        Spot(Hull, i, new(left, r.Y, middle - left, r.Height));
        Spot(Shield, i, new(middle, r.Y, r.Right - middle, r.Height));
        if (first <= 0) return;
        var reactor = new EnbUiRect(r.X + Stop, r.Y, first, r.Height);
        float full = one.Reactor / 100f;
        Gauge("tsi01a", "REACTOR_BAR1", reactor, full);
        Gauge("tsi01a", "REACTOR_BAR0", reactor, full);
        Stops(reactor);
        if (ShowsPercent && one.IsThere) Percent(full, reactor, 10);
        Spot(Reactor, i, new(r.X, r.Y, left - r.X, r.Height));
    }

    // ---- what is said about it

    protected override string? Says(int part, int index)
    {
        if (part == Formation) return "Your group leader has chosen a formation.\nClick here, or right-click a group member, then Form up.";
        if (part is not (Hull or Shield or Reactor) || (uint)index >= (uint)_count) return null;
        var one = _all[index];
        if (part == Reactor)
        {
            if (one.Said is not null && one.SaidOf == (Reactor, one.Reactor, 0)) return one.Said;
            one.SaidOf = (Reactor, one.Reactor, 0);
            return one.Said = "Reactor: " + one.Reactor.ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
        }

        float most = part == Hull ? one.HullMost : one.ShieldMost, now = part == Hull ? one.HullNow : one.ShieldPart * most;
        if (part == Hull && !(most >= 1)) (now, most) = (0, 0);
        now = !(now >= 0) ? 0 : now > most ? most : now;
        var of = (part, (int)now, (int)most);
        if (one.Said is not null && one.SaidOf == of) return one.Said;
        one.SaidOf = of;
        return one.Said = (part == Shield && !(most > 0) ? EnbGadget.LocalizedText("UI_POWER\0"u8, "NO_SHIELDS\0"u8)
            : EnbGadget.LocalizedText("UI_POWER\0"u8, part == Hull ? "HULL\0"u8 : "SHIELDS\0"u8, of.Item2, of.Item3)).Replace("\\n", "\n");
    }

    // ---- what is done with it

    // The press and the release of the button of the client's window that has this number.
    private void Do(int id)
    {
        if (window() is not { } group) return;
        uint flags = EnbGadget.EventFlags;
        EnbGadget.EventFlags = 0;
        group.OnAction(id);
        EnbGadget.EventFlags = flags;
    }

    // (The client's own row asks for the one who has its number in the data of the group, who is another one when somebody before him has left.)
    private void Target(uint id)
    {
        if (id == 0 || client() is not { Targeting12A4: { } targeting } theirs || theirs.FindGroup() is var group && group == null) return;
        for (int i = 0; i < group->Members.End - group->Members.Begin; i++)
        {
            if ((uint)((EnbGroupMemberAuxData*)group->Members.Begin[i])->GameID.Value != id) continue;
            targeting.SelectGroupMember((uint)i);
            Desk.Sound?.Invoke("fontclick.wav");
            return;
        }
    }

    protected override void Click(int part, int index, bool right)
    {
        if (part == Circle) ClickCircle(index, right);
        else if (part == Formation) OpenMenu(0);
        else if ((uint)index >= (uint)_count) return;
        else if (right) OpenMenu(index);
        else if (_inStation) return;
        else if (part == Sign) Do(EnbGroupWindow.SignId + index);
        else Target(_all[index].Id);
    }

    /// <summary>What he and the group can be asked, in one list. Everybody may have left or moved up while it is open: it goes by his name.</summary>
    private void OpenMenu(int index)
    {
        if (client() is not { } theirs || window() is not { } group || (uint)index >= (uint)_count) return;
        var (his, name) = (_all[index], _all[index].Name);
        uint id = his.Id;
        bool leads = theirs.IsGroupLeader(), known = id != 0, free = theirs.ShownQuestion is not { Open7C: true };
        string own = Encoding.Latin1.GetString(group.Member(index).Name04.Span);
        void His(int first)
        {
            if (window() is not { } now) return;
            for (int i = 0; i < now.Count; i++) if (Encoding.Latin1.GetString(now.Member(i).Name04.Span) == own) { Do(first + i); return; }
        }
        var entries = new List<EnbModernMenuItem>();
        if (!_inStation)
        {
            entries.Add(new("Target", () => Target(id), Enabled: known));
            entries.Add(new("Assist", () => His(EnbGroupWindow.AssistId), Enabled: free && known));
            entries.Add(new("Ask for help", () => His(EnbGroupWindow.HelpHimId), Enabled: free && known));
        }
        if (leads) entries.Add(new("Remove from group", () => His(EnbGroupWindow.BootId), Enabled: free));
        if (!_inStation)
        {
            var data = theirs.FindGroup();
            bool flies = data != null && data->Formation.Value != 0, chosen = data != null && EnbGadget.TextOf(data->FormationName.Value).Length != 0;
            entries.Add(EnbModernMenuItem.Heading("Formation"));
            if (leads)
            {
                entries.Add(new("Slot formation", () => Do(EnbGroupWindow.SlotBackId), Enabled: free));
                entries.Add(new("Pipe formation", () => Do(EnbGroupWindow.PipeId), Enabled: free));
                entries.Add(new("Block formation", () => Do(EnbGroupWindow.BlockId), Enabled: free));
                entries.Add(new("Break formation", () => Do(EnbGroupWindow.DisbandId), Enabled: free && flies));
            }
            else
            {
                entries.Add(new("Form up", () => Do(EnbGroupWindow.FormUpId), Enabled: free && !flies && chosen));
                entries.Add(new("Leave formation", () => Do(EnbGroupWindow.BreakAwayId), Enabled: free && flies));
            }
        }
        entries.Add(EnbModernMenuItem.Heading("Group"));
        if (!_inStation) entries.Add(new("Ask group for help", () => Do(EnbGroupWindow.HelpId), Enabled: free));
        entries.Add(new(leads ? "Disband group" : "Leave group", () => Do(EnbGroupWindow.LeaveId), Enabled: free));
        if (!_inStation) AddSigns(entries, free);
        Desk.Menu.Show("group/member", name, entries, PressPoint);
    }

    /// <summary>The signs one can send to the group, as the file has them.</summary>
    private void AddSigns(List<EnbModernMenuItem> entries, bool free)
    {
        using var ini = new EnbIniClass();
        if (!ini.LoadFile(EnbClientGameObject.Files!, "symbolchatdef.ini")) return;
        foreach (var (kind, title) in new[] { ("GENERIC", "General symbols"), ("TEAM", "Team symbols"), ("CONTEXT", "Context symbols") })
        {
            bool headed = false;
            for (int i = 0; ini.FindSection(Encoding.Latin1.GetBytes($"{kind}_INFO_{i}")) is { } section; i++)
            {
                if (EnbIniClass.FindEntry(section, "SymbolString"u8) is not { } words || words.Value.Length == 0) continue;
                if (!headed) entries.Add(EnbModernMenuItem.Heading(title));
                headed = true;
                byte[] sign = EnbIniClass.FindEntry(section, "SymbolAsset"u8) is { } asset ? [.. asset.Value, 0] : [0];
                bool context = kind == "CONTEXT";
                entries.Add(new(Encoding.Latin1.GetString(words.Value), () =>
                {
                    window()?.SendOwnSign(sign, context);
                    Desk.Sound?.Invoke("fontclick.wav");
                }, Enabled: free));
            }
        }
    }
}
