using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the skills in the Modern UI on the ported client: each in one line with its levels as dots, what can be done with it, and the sign that the next level can be learned. A click opens what it brings beside the list; only the
/// button "Upgrade" there trains.</summary>
internal sealed unsafe class EnbOwnSkills(EnbOwnDesk desk, EnbOwnCharacter all) : EnbOwnCharacterPage(desk, all)
{
    /// <summary>Its places: the line of a skill, by its number; one of its dots (<see cref="RankOf"/>); the sign of the next level; an ability he has, and one he has not yet, by their numbers; the button that trains; one of the three bars at the top; the station he is registered at, when it is cut.</summary>
    internal const int Row = 1, Rank = 2, Up = 3, Ability = 4, Locked = 5, Upgrade = 6, Learning = 7, Station = 8;
    private const int MostRanks = 11, MostAbilities = 7;

    /// <summary>The place of a dot: 0 for the first level.</summary>
    internal static int RankOf(int skill, int rank) => skill * 16 + rank;

    /// <summary>What the player has of a skill he can have.</summary>
    private readonly record struct Skill(int Id, int Level, int Most, int OnlyByMission, EnbSkillAvailability Can)
    {
        private bool IsElsewhere => Can.Value0 == 3 || Level >= OnlyByMission;
        public bool IsAtTheTop => (Can.Value4 & 0x40) != 0;
        public bool CanTrain => Can.Value4 == 0 && !IsElsewhere;
        public bool HasSign => Can is { Value0: 4, Value4: 0 };
        public bool HidesCost => IsElsewhere || IsAtTheTop;

        /// <summary>What is missing for the next level (00548D60).</summary>
        public string Reason(string onlyFor) => IsAtTheTop ? "Maximum Level Attained" : (Can.Value4 & 0x80) != 0 ? onlyFor + " Only." : IsElsewhere ? "" :
            (Can.Value4 & 1) != 0 ? Needs("Upgrade requires level ") : (Can.Value4 & 8) != 0 ? Needs("Requires combat level ") : (Can.Value4 & 0x10) != 0 ? Needs("Requires trade level ") :
            (Can.Value4 & 0x20) != 0 ? Needs("Requires explore level ") : (Can.Value4 & 2) != 0 ? "Insufficient skill points" : "";

        private string Needs(string what) => what + ((int)Can.Value8).ToString(CultureInfo.InvariantCulture);
    }

    private readonly List<Skill> _skills = [];
    private readonly List<EnbSkillAbility> _abilities = [];
    private (nint Tree, uint Kind, int Points, int Combat, int Explore, int Trade) _state;
    private int _chosen = -1;
    private (int Part, int Index) _cardOf;
    private EnbTooltipCard? _card;

    public override string Name => "Skills";
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.ModernSkills;
    internal override int Trigger => 4;

    /// <summary>The skill that stands beside the list, -1 none.</summary>
    public int Chosen => _chosen;

    // The cross and "Upgrade" take the right button too.
    protected override bool OnlyLeft => false;

    protected override void Forget() => _chosen = -1;

    protected override bool StepBack()
    {
        if (_chosen < 0) return false;
        _chosen = -1;
        return true;
    }

    protected override void Closed()
    {
        base.Closed();
        _face.Release();
        _person = null;
        if (Desk.DraggedShortcut.IsOf(this)) Desk.DraggedShortcut.End();
        if (_card is null) return;
        _card = null;
        Desk.Cards.Pictures.Begin();
    }

    // While the client loads nothing of it is drawn, and whoever is in the next sector is another object.
    internal override void Rest(bool first)
    {
        base.Rest(first);
        if (first) _face.Leave();
    }

    // ---- what the player has

    private EnbRpgInfoAuxData* Learned => Client.PlayerTree12C0 == null ? null : &((EnbLocalPlayerAuxData*)Client.PlayerTree12C0)->RPGInfo;

    private static int ValueOf(EnbAuxDataValue<int>* value) => value->Property.State != 0 ? value->Value : 0;

    protected override bool HasChanged()
    {
        var learned = Learned;
        // (A race or a profession that is none is a kind that has no skills: 9.)
        uint race = learned == null ? 9 : (uint)learned->Race.Value, profession = learned == null ? 9 : (uint)learned->Profession.Value;
        var state = ((nint)learned, race < 3 && profession < 3 ? race * 3 + profession : EnbSkillNames.PlayerKinds, learned == null ? 0 : ValueOf(&learned->SkillPoints),
            learned == null ? 0 : ValueOf(&learned->CombatLevel), learned == null ? 0 : ValueOf(&learned->ExploreLevel), learned == null ? 0 : ValueOf(&learned->TradeLevel));
        bool changed = state != _state || learned != null && learned->Skills.Property.State > 1;
        _state = state;
        if (changed) _card = null;
        return changed | (ShowsPerson && (ReadPerson() | ReadRegistration()));
    }

    // ---- who he is

    /// <summary>The earlier client's window does not have the top, and has the points in one colour: a test that compares both leaves that out.</summary>
    internal bool ShowsPerson = true;

    private readonly EnbOwnFace _face = new();
    private readonly EnbOwnLearned _learned = new();
    private EnbClientAvatarObject? _person;
    private bool _hasFace;
    private string _name = "", _kind = "";
    private uint _kindOf = uint.MaxValue;

    private bool ReadPerson()
    {
        bool changed = _learned.Read(Client.PlayerTree12C0) | EnbOwnHud.Keep(ref _hasFace, Client.PlayerId112C is var id and not 0 && _face.Read(Client, id));
        if (_face.Person is { } person && person != _person)
        {
            byte* name = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
            EnbClientAvatarData.FullName(person.AvatarData, name);
            changed |= EnbOwnHud.Keep(ref _name, EnbGadget.TextOf(name));
        }

        _person = _face.Person;
        if (!EnbOwnHud.Keep(ref _kindOf, _state.Kind)) return changed;
        _kind = _kindOf < EnbSkillNames.PlayerKinds ? Encoding.Latin1.GetString(EnbSkillNames.RaceName(_kindOf / 3)) + " " + Encoding.Latin1.GetString(EnbSkillNames.KindName((int)_kindOf)) : "";
        return true;
    }

    // ---- where he is registered

    private string _station = "", _sector = "";

    private bool ReadRegistration()
    {
        var all = (EnbLocalPlayerAuxData*)Client.PlayerTree12C0;
        return EnbOwnHud.Keep(ref _station, Said(all == null ? null : &all->RegistrationStarbase)) | EnbOwnHud.Keep(ref _sector, Said(all == null ? null : &all->RegistrationStarbaseSector));
    }

    private static ReadOnlySpan<byte> Said(EnbAuxDataString* text) => text == null || text->Property.State == 0 || text->Value == null ? default : EnbGadget.TextOf(text->Value);

    /// <summary>The station the server brings him to, as it says it; empty while it has not.</summary>
    private string Registration => !ShowsPerson || _station.Length == 0 ? "" : _station + (_sector.Length == 0 ? "" : ", " + _sector);
    private const string RegistrationLabel = "Registered at: ";

    private void PutRegistration(string where, EnbUiRect at, double size)
    {
        double label = Measure(RegistrationLabel, size);
        var rest = at with { X = at.X + label, Width = Math.Max(0, at.Width - label) };
        string shown = Cut(where, rest.Width, size);
        Text(RegistrationLabel, at, Muted, size);
        Text(shown, rest, Title, size);
        if (shown != where) Place(Station, 0, at, where);
    }

    private string LevelText() => Of("Level ", _state.Combat + _state.Explore + _state.Trade);
    private double PersonHeight => ShowsPerson ? 60 * Unit : 0;

    // What the top needs beside each other.
    private double PersonWidth()
    {
        if (!ShowsPerson) return 0;
        double u = Unit, face = 68 * u, name = Measure(_name, 16 * u), kind = Measure(_kind, 14 * u), level = Measure(LevelText(), 14 * u);
        return Math.Ceiling(face + Math.Max(name, Math.Max(kind, level)) + 16 * u + LabelWidth() + 8 * u + 190 * u);
    }

    private double LabelWidth()
    {
        double wide = 0;
        foreach (string level in Levels) wide = Math.Max(wide, Measure(level, 14 * Unit));
        return wide;
    }

    private void BuildPerson(EnbUiRect r)
    {
        double u = Unit, text = 14 * u, large = 16 * u, side = r.Height, left = r.X + side + 8 * u, wide = r.Right - left;
        var lining = new EnbUiRect(Snap(r.X), Snap(r.Y), side, side);
        Frame(EnbOwnFrameKind.Info, lining);
        if (_hasFace) _face.Put(this, Inset(lining, 2 * u));
        var levels = Levels;
        double column = Math.Max(Measure(_name, large), Math.Max(Measure(_kind, text), Measure(LevelText(), text))) + 16 * u, label = LabelWidth() + 8 * u;
        Text(_name, new(left, r.Y, column, 21 * u), Title, large);
        Text(_kind, new(left, r.Y + 21 * u, column, 19 * u), Muted, text);
        Text(LevelText(), new(left, r.Y + 40 * u, column, 19 * u), Title, text);
        for (int i = 0; i < 3; i++)
        {
            var part = new EnbUiRect(left + column, r.Y + i * 20 * u, wide - column, 20 * u);
            Text(levels[i], part with { Width = label }, EnbOwnLearned.Colours[i], text);
            PutBar(i, part, new(part.X + label, part.Center.Y - 6 * u, part.Width - label - 4 * u, 12 * u));
        }
    }

    private void PutBar(int i, EnbUiRect part, EnbUiRect bar)
    {
        Place(Learning, i, part);
        if (_learned.Put(this, i, bar)) Text(_learned.OnTheBar(this, i, bar.Width, 11 * Unit, true, true), bar, Plain, 11 * Unit, 1);
    }

    private void Read()
    {
        _skills.Clear();
        var learned = Learned;
        if (learned == null) return;
        int count = Math.Min(EnbSkillNames.Count, (int)(learned->Skills.End - learned->Skills.Begin));
        for (int i = 0; i < count; i++)
        {
            var skill = (EnbSkillAuxData*)learned->Skills.Begin[i];
            if (skill->Availability.Property.State == 0 || skill->Availability.Value.Value0 is 0 or 1) continue;
            _skills.Add(new(i, ValueOf(&skill->Level), ValueOf(&skill->MaxSkillLevels), ValueOf(&skill->QuestOnlyLevels), skill->Availability.Value));
        }
    }

    private bool Find(int id, out Skill skill)
    {
        foreach (var one in _skills)
        {
            if (one.Id != id) continue;
            skill = one;
            return true;
        }
        skill = default;
        return false;
    }

    // What the player of this kind can do with it one day, the first level first.
    private List<EnbSkillAbility> AbilitiesOf(int skill)
    {
        _abilities.Clear();
        if (_state.Kind >= EnbSkillNames.PlayerKinds) return _abilities;
        uint most = (uint)EnbSkillNames.GetMostLevel(skill, _state.Kind);
        foreach (var ability in EnbSkillAbilities.OfSkill(skill).Abilities) if (ability.IsActivated1C && ability.MinLevel18 <= most) _abilities.Add(ability);
        return _abilities;
    }

    private static string TextOf(byte* text) => text == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));
    private static string NameOf(int skill) => TextOf(EnbSkillNames.GetName(skill));
    private static string LevelText(int skill, int level) => level is >= 1 and <= EnbSkillNames.MostLevel ? Encoding.Latin1.GetString(EnbSkillNames.GetLevelText(skill, (uint)level)).Replace("\\n", "\n", StringComparison.Ordinal) : "";
    private static string Points(uint points) => points.ToString(CultureInfo.InvariantCulture) + (points == 1 ? " skill point" : " skill points");

    // ---- how it looks

    // The names and levels of the bars.
    private string[] Levels => [Of("Combat ", _state.Combat), Of("Exploration ", _state.Explore), Of("Trade ", _state.Trade)];
    private static string Of(string name, int level) => name + level.ToString(CultureInfo.InvariantCulture);

    private const string PointsLabel = "Skill points available: ";
    private static readonly EnbRgb s_points = new(1, .82f, .35f);
    private string PointsText => PointsLabel + _state.Points.ToString(CultureInfo.InvariantCulture);

    // How many there are, in a colour of its own.
    private void PointsLine(EnbUiRect at, double size)
    {
        if (!ShowsPerson)
        {
            Text(PointsText, at, Muted, size);
            return;
        }

        double label = Measure(PointsLabel, size);
        Text(PointsLabel, at, Muted, size);
        Text(_state.Points.ToString(CultureInfo.InvariantCulture), at with { X = at.X + label, Width = Math.Max(0, at.Width - label) }, s_points, size);
    }

    protected override void Build()
    {
        Read();
        double u = Unit, text = 14 * u, title = 16 * u, gap = 4 * u, pad = 10 * u, head = 24 * u, column = 14 * u;
        double rowHeight = Math.Round(26 * u), pip = Math.Round(11 * u), pipGap = Math.Round(4 * u), icon = Math.Round(22 * u), iconGap = Math.Round(3 * u), arrow = Math.Round(16 * u);
        // As wide as the widest of each column.
        double names = 0;
        int pips = 0, icons = 0;
        foreach (var skill in _skills)
        {
            names = Math.Max(names, Measure(NameOf(skill.Id), text));
            pips = Math.Max(pips, Math.Min(MostRanks, skill.Most));
            icons = Math.Max(icons, Math.Min(MostAbilities, AbilitiesOf(skill.Id).Count));
        }
        double pipsWidth = pips * pip + Math.Max(0, pips - 1) * pipGap, iconsWidth = icons * icon + Math.Max(0, icons - 1) * iconGap;
        double rowWidth = Math.Ceiling(8 * u + names + column + pipsWidth + (icons > 0 ? column + iconsWidth : 0) + column + arrow + 8 * u);
        double content = Math.Max(rowWidth, Math.Max(Measure("Skills", title) + head + 40 * u, Measure(PointsText, text) + 16 * u));
        content = Math.Max(content, PersonWidth());
        string registration = Registration;
        double person = PersonHeight, above = gap, where = registration.Length > 0 ? 22 * u : 0, under = person > 0 ? 2 * gap : 0, width = pad * 2 + content, height = pad * 2 + head + above + person + under + _skills.Count * rowHeight + gap + head;
        // Where the screen has no line for it, it stands beside the points.
        bool isBeside = where > 0 && height + where - above - under > Desk.Size.Height;
        if (isBeside) where = 0;
        height += where;
        // On a small screen the room around the top gives way first, that under it before that over it.
        if (person > 0 && height > Desk.Size.Height)
        {
            double less = Math.Min(height - Desk.Size.Height, above + under), lower = Math.Min(less, under);
            (above, under, height) = (above - (less - lower), under - lower, height - less);
        }

        var at = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .4);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        Text("Skills", new(x, y, content - head, head), Title, title);
        Cross(new(at.X + width - pad - head, y, head, head));
        y += head + above;
        if (person > 0)
        {
            BuildPerson(new(x, y, content, person));
            if (where > 0) PutRegistration(registration, new(x + 2 * u, y + person + 2 * u, content - 4 * u, where - 2 * u), text);
            y += person + where + under;
        }

        Frame(EnbOwnFrameKind.Info, new(x, y, content, _skills.Count * rowHeight));
        double namesX = x + 8 * u, pipsX = namesX + names + column, iconsX = pipsX + pipsWidth + column, arrowX = x + content - 8 * u - arrow;
        int lit = Hover.Part switch { Row or Up => Hover.Index, Rank => Hover.Index / 16, Ability or Locked => EnbSkillAbilities.Get(Hover.Index).Skill14, _ => -1 };
        for (int i = 0; i < _skills.Count; i++)
        {
            var skill = _skills[i];
            var row = new EnbUiRect(x, Snap(y + i * rowHeight), content, rowHeight);
            Place(Row, skill.Id, row);
            bool chosen = skill.Id == _chosen;
            Band(Row, skill.Id, row, i % 2 == 1, chosen, false);
            if (chosen || skill.Id == lit) Picture(EnbModernIcons.SlotHighlight((int)Math.Round(row.Width * Desk.Scale), (int)Math.Round(row.Height * Desk.Scale)), row);
            var colour = EnbOwnCards.SkillColour(skill.Id);
            // One he does not have yet is dark.
            if (skill.Level <= 0) colour = new(colour.R * .5f + .1f, colour.G * .5f + .1f, colour.B * .5f + .12f);
            Text(NameOf(skill.Id), new(namesX, row.Y, names, row.Height), colour, text);
            int pixels = (int)Math.Round(pip * Desk.Scale);
            for (int rank = 0; rank < Math.Min(MostRanks, skill.Most); rank++)
            {
                double dotX = Snap(pipsX + rank * (pip + pipGap));
                Picture(EnbModernIcons.Pip(pixels, rank < skill.Level), new(dotX, Snap(row.Center.Y - pip / 2), pixels / Desk.Scale, pixels / Desk.Scale));
                Place(Rank, RankOf(skill.Id, rank), new(dotX - pipGap / 2, row.Y, pip + pipGap, row.Height), LevelText(skill.Id, rank + 1));
            }
            BuildAbilities(skill, row, iconsX, icon, iconGap);
            if (!skill.HasSign) continue;
            int arrowPixels = (int)Math.Round(arrow * Desk.Scale);
            var sign = new EnbUiRect(Snap(arrowX), Snap(row.Center.Y - arrow / 2), arrow, arrow);
            Picture(EnbModernIcons.UpArrow(arrowPixels, Hover == (Up, skill.Id) || chosen), new(sign.X, sign.Y, arrowPixels / Desk.Scale, arrowPixels / Desk.Scale));
            Place(Up, skill.Id, sign, skill.CanTrain ? $"Level {skill.Level + 1} available: {Points(skill.Can.ValueC)}\nClick for details and the Upgrade button." : "Upgrade available.");
        }
        y += _skills.Count * rowHeight + gap;
        PointsLine(new(x + 8 * u, y, content - 16 * u, head), text);
        if (isBeside)
        {
            double points = Measure(PointsText, text) + 32 * u;
            PutRegistration(registration, new(x + points, y, content - points - 8 * u, head), text);
        }

        if (Find(_chosen, out var beside)) BuildPane(beside);
        else _chosen = -1;
    }

    private void BuildAbilities(in Skill skill, EnbUiRect row, double x, double size, double gap)
    {
        var abilities = AbilitiesOf(skill.Id);
        if (abilities.Count == 0) return;
        var picture = EnbSkillNames.GetIcon(skill.Id);
        for (int i = 0; i < Math.Min(MostAbilities, abilities.Count); i++)
        {
            var ability = abilities[i];
            var place = new EnbUiRect(Snap(x + i * (size + gap)), Snap(row.Center.Y - size / 2), size, size);
            bool has = skill.Level >= (int)ability.MinLevel18;
            var own = ability.Colour20;
            // Dark while it cannot be used, as it is under the mouse, else in its own colour.
            EnbRgb? colour = !has ? new(.2f, .2f, .2f) : Hover == (Ability, ability.Id10) || own == System.Numerics.Vector3.One ? null : new(own.X, own.Y, own.Z);
            if (picture is not null) Icon(picture, place, colour);
            Place(has ? Ability : Locked, ability.Id10, place);
        }
        picture?.ReleaseRef();
    }

    // Beside the list and as high: what the skill is about, what it gives now and what the next level does; at the bottom the points, what it costs, and the button or what is missing for it.
    private void BuildPane(in Skill skill)
    {
        double u = Unit, text = 14 * u, small = 13 * u, gap = 4 * u, pad = 12 * u, head = 24 * u, line = Math.Round(18 * u), width = Math.Round(320 * u);
        var pane = new EnbUiRect(Snap(BesideX(width)), Bounds.Y, width, Bounds.Height);
        Frame(EnbOwnFrameKind.Window, pane, Pane);
        double x = pane.X + pad, wide = width - pad * 2, y = pane.Y + pad;
        Text(NameOf(skill.Id), new(x, y, wide - head, head), EnbOwnCards.SkillColour(skill.Id), 16 * u);
        ClosePane(new(pane.Right - pad - head, y, head, head));
        y += head;
        Text(skill.Level > 0 ? $"Level {skill.Level} of {skill.Most}" : "Not trained", new(x, y, wide, line), Muted, small);
        y += line + gap * 2;
        double foot = pane.Bottom - pad - head - gap - line * 2;
        void Part(string heading, string words)
        {
            if (words.Length == 0 || y + line * 2 > foot) return;
            Text(heading, new(x, y, wide, line), Title, small);
            y += line;
            foreach (string one in Wrapped(words, wide, text))
            {
                if (y + line > foot) break;
                Text(one, new(x, y, wide, line), Plain, text);
                y += line;
            }
            y += gap * 2;
        }

        Part("Description", TextOf(EnbSkillNames.GetDescription(skill.Id)));
        if (skill.Level == 0) Part("Not acquired", _state.Kind < EnbSkillNames.PlayerKinds ? Encoding.Latin1.GetString(EnbSkillNames.GetTrainer(skill.Id, _state.Kind)) : "");
        else Part("Current level", LevelText(skill.Id, skill.Level));
        Part("Next level", skill.IsAtTheTop ? "You have already attained the maximum level for this skill." : LevelText(skill.Id, skill.Level + 1));
        PointsLine(new(x, foot, wide, line), small);
        if (!skill.HidesCost) Text("Upgrade costs " + Points(skill.Can.ValueC), new(x, foot + line, wide, line), Muted, small);
        double low = foot + line * 2 + gap;
        if (skill.CanTrain)
        {
            double button = Math.Ceiling(Measure("Upgrade", text) + 40 * u);
            Button(Upgrade, skill.Id, "Upgrade", new(pane.Right - pad - button, low, button, head), text, $"Train {NameOf(skill.Id)} to level {skill.Level + 1}.");
        }
        else Text(skill.Reason(TextOf(OnlyFor(skill.Id))), new(x, low, wide, head), Refused, text);
    }

    private byte* OnlyFor(int skill) => ((EnbSkillAuxData*)Learned->Skills.Begin[skill])->Affiliations.Value;

    // ---- what is said about a place

    protected override EnbTooltipCard? CardOf(int part, int index)
    {
        if (part is not (Row or Ability or Locked)) return null;
        if (_card is not null && _cardOf == (part, index)) return _card;
        _cardOf = (part, index);
        int number = part == Row ? index : EnbSkillAbilities.Get(index).Skill14;
        Find(number, out var skill);
        return _card = part == Row ? Desk.Cards.Skill(number, skill.Level, _state.Kind, skill.IsAtTheTop, "Click for details.", skill.Most)
            : Desk.Cards.Ability(index, skill.Level, _state.Kind, skill.IsAtTheTop, part == Ability ? "Drag this icon to your shortcut bar to activate or configure." : null);
    }

    protected override string? Says(int part, int index) => part == Learning ? _learned.Tip(index) : base.Says(part, index);

    // ---- what a click does

    protected override void Down(int part, int index, bool right)
    {
        if (part == Ability && PressedButton == 1) Desk.Sound?.Invoke("TextClick03.wav");
    }

    // The page of the skills of the client: the shortcuts of the skills are its.
    private EnbSkillPage? Page => ((Client.PlayerWindows1284 as EnbPlayerWindows)?.CharacterA4 as EnbCharacterWindow)?.SkillsB4;

    // As far as his level goes now; the server may have taken it since it was drawn.
    private bool Has(int ability) => Find(EnbSkillAbilities.Get(ability).Skill14, out var skill) && skill.Level >= (int)EnbSkillAbilities.Get(ability).MinLevel18;

    /// <summary>An ability he has goes with the mouse to the action bar; one of a later level does not.</summary>
    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part != Ability || PressedButton != 1 || Desk.DraggedShortcut.IsOpen || Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) <= 4 || Page is null || !Has(index)) return;
        var ability = EnbSkillAbilities.Get(index);
        if (EnbSkillNames.GetIcon(ability.Skill14) is not { } icon) return;
        double side = Desk.ShortcutsAt?.Invoke() is { } place ? Math.Min(place.Width, place.Height) : 40 * Unit;
        Desk.DraggedShortcut.Begin(this, index, icon, new(ability.Colour20.X, ability.Colour20.Y, ability.Colour20.Z), null, Client.GetSClient()?.Mouse1274, side);
        icon.ReleaseRef();
        Desk.Sound?.Invoke("SR_ziprollover02.wav");
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (part != Ability || !Desk.DraggedShortcut.Shows(this, index)) return false;
        Desk.DraggedShortcut.End();
        Desk.Sound?.Invoke("TextClick02.wav");
        Read();
        if (Page is { } page && Has(index)) Desk.WindowAt(at)?.TakeAbility(page, index, at); // the client says it with its sound
        return true;
    }

    protected override void Click(int part, int index, bool right)
    {
        if (part == Upgrade)
        {
            // What the server said last counts, and not what is still on the screen.
            Read();
            Dirty();
            if (!Find(index, out var skill) || !skill.CanTrain) return;
            Desk.Sound?.Invoke("skill_train_1.wav");
            Client.SendTrainSkill(index);
            return;
        }
        if (right) return;
        switch (part)
        {
            case PaneCross:
                _chosen = -1;
                Desk.Sound?.Invoke("Roll_Select02b.wav");
                break;
            case Row or Rank or Up or Locked:
                int one = part switch { Rank => index / 16, Locked => EnbSkillAbilities.Get(index).Skill14, _ => index };
                _chosen = _chosen == one ? -1 : one;
                Desk.Sound?.Invoke("fontclick.wav");
                break;
        }
    }
}
