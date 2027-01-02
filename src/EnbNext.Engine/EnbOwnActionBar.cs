using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the action bar: all twelve places of the client's shortcuts at once, those of the bank it does not show too, or six of them as the original client has them (<see cref="EnbOwnHud.OneBank"/>), and over it the bar of what the player prepares. What lies in a place, what it can do and what is
/// sent are the client's (<see cref="EnbShortcutBarWindow"/>), which stays open behind it.</summary>
internal sealed unsafe class EnbOwnActionBar(EnbOwnDesk desk, Func<IEnbInterfaceClient?> client, Func<EnbShortcutBarWindow?> bars) : EnbOwnHud(desk)
{
    internal const int Shortcut = 1, BankButton = 2, Count = 12;
    private const int InBank = Count / 2;

    public override string Name => "ActionBar";
    protected override EnbUiGroup Part => EnbUiGroup.ActionBar;
    protected override int Arrangement => BarArrangement;

    /// <summary>What lies over a picture.</summary>
    [Flags]
    internal enum Signs { None = 0, CannotUse = 1, Prepared = 2, NoAmmo = 4, Dark = 8, WrongTarget = 16, On = 32, Range = 64, NotReady = 128 }

    private struct Seen
    {
        public EnbSlotGadget? Gadget;
        public EnbTextureClass? Icon;
        public EnbRgb Colour;
        public Signs Signs;
        public int Skill, Ring;
        public float Angle;
        public uint Key;
        public string Label;
    }

    private readonly Seen[] _places = new Seen[Count];
    private bool _isThere;
    private int _prepares = -1, _tenths;
    private float _progress;
    private string _preparing = "";

    /// <summary>Hears of what the player used from here or by its key, for the buffs that come of it.</summary>
    public EnbOwnBuffGivers? Gave;

    private static EnbShortcutBar BarOf(EnbShortcutBarWindow window, int i) => window.BarsAC[i % InBank / EnbShortcutBar.PlaceCount];
    private EnbSlotGadget? Contents(int i) => bars() is { } window ? BarOf(window, i).GetContents(i / InBank, i % EnbShortcutBar.PlaceCount) as EnbSlotGadget : null;

    // ---- one bank at a time

    // Which sides the player has switched to their second bank; Alt is held, and each side shows the other one than that.
    private readonly bool[] _second = new bool[2];
    private bool _alt;

    private static int SideOf(int i) => i % InBank / EnbShortcutBar.PlaceCount;
    private bool IsSecond(int side) => _second[side] != _alt;

    /// <summary>Alt shows the other six.</summary>
    internal bool Swaps => HasOneBank;

    private void SayBank(int side) => Desk.Sound?.Invoke(IsSecond(side) ? "bank_toggle_a_sn_1.wav" : "bank_toggle_b_sn_1.wav");

    private Action<int>[]? _shows;

    // The client has put something into that bank by itself: the side goes there, as in the original. While Alt is held both are seen, one now and one when it goes up, and nothing is switched.
    private void ShowBank(int side, int group)
    {
        bool second = group == 1;
        if (!HasOneBank || _alt || _second[side] == second) return;
        _second[side] = second;
        SayBank(side);
        LookAgain();
        Dirty();
    }

    private bool ReadBanks(EnbShortcutBarWindow window)
    {
        bool one = HasOneBank, alt = one && _isThere && EnbInputHandlers.Keyboard is not null && EnbInputHandlers.KeyboardQuery(0x12, 0), changed = alt != _alt;
        if (changed)
        {
            _alt = alt;
            // Something else lies under the mouse.
            LookAgain();
            if (one && _isThere)
            {
                SayBank(0);
                if (IsSecond(0) != IsSecond(1)) SayBank(1);
            }
        }

        // The keys of the first six are the client's: its bar behind this one has the bank that is shown without Alt. One that is held hears its end first.
        if (!window.IsUnseen) return changed;
        for (int side = 0; side < _second.Length; side++)
        {
            var bar = window.BarsAC[side];
            int bank = one && _second[side] ? 1 : 0;
            if (bar.Group4C != bank && !bar.IsEmpty && !Array.Exists(bar.Places10, static p => p.KeyHeld6C)) bar.SetGroup(bank, false);
        }

        return changed;
    }

    // ---- what is there

    protected override bool Read()
    {
        var theirs = client();
        var window = bars();
        bool changed = Keep(ref _isThere, theirs is not null && window is not null && theirs.View1350 is not EnbStationView);
        if (window is null || theirs is null) return changed;
        foreach (var bar in window.BarsAC) bar.Used ??= Uses;
        _shows ??= [group => ShowBank(0, group), group => ShowBank(1, group)];
        for (int side = 0; side < _shows.Length; side++) window.BarsAC[side].Shows = window.IsUnseen ? _shows[side] : null;
        changed |= ReadBanks(window);
        var keys = EnbControlKeysManager.Find(theirs.GetSClient());
        for (int i = 0; i < Count; i++)
        {
            ref var seen = ref _places[i];
            var gadget = Contents(i);
            // The client looks after those of the bank it shows.
            if (gadget is not null && BarOf(window, i).Group4C != i / InBank) gadget.Step(false);
            // The picture of a skill is asked for by its name, once.
            int skill = gadget?.Render64 is EnbSkillRender { Slot20: not -1 } render ? render.Slot20 : -1;
            var icon = skill != -1 && seen.Gadget == gadget && seen.Skill == skill ? seen.Icon : null;
            changed |= seen.Gadget != gadget;
            (seen.Gadget, seen.Skill) = (gadget, skill);
            Look(gadget?.Render64, ref icon, out var colour, out var signs, out int ring, out float angle);
            changed |= seen.Icon != icon | Keep(ref seen.Colour, colour) | signs != seen.Signs | Keep(ref seen.Ring, ring) | Keep(ref seen.Angle, angle);
            (seen.Icon, seen.Signs) = (icon, signs);
            uint key = KeyOf(keys, i);
            if (seen.Label is not null && seen.Key == key) continue;
            (seen.Key, seen.Label, changed) = (key, LabelOf(key), true);
        }
        changed |= ReadPreparing(theirs);
        if (Hover.Part == Shortcut) LookAtTip(Hover.Index, theirs);
        return changed;
    }

    private static bool IsOn(EnbRenderObjClass? sign) => sign?.GetContainer() is not null;

    // As its picture in the client's bar has it. Not counted: what draws it there holds it.
    private static void Look(IEnbSlotRender? render, ref EnbTextureClass? icon, out EnbRgb colour, out Signs signs, out int ring, out float angle)
    {
        (colour, signs, ring, angle) = (new(1, 1, 1), Signs.None, 0, 0);
        if (render is null || render.Slot20 == -1) return;
        EnbShortcutRangeGauge? gauge = null;
        if (render is EnbSkillRender skill)
        {
            if (icon is null)
            {
                icon = EnbSkillNames.GetIcon(skill.Slot20);
                icon?.ReleaseRef();
            }
            signs = (IsOn(skill.Powerup2C) ? Signs.Prepared : 0) | (IsOn(skill.Dark3C) ? Signs.Dark : 0) | (IsOn(skill.Wrong40) ? Signs.WrongTarget : 0) | (IsOn(skill.Timer44) ? Signs.NotReady : 0);
            gauge = skill.Gauge48;
        }
        else if (render is EnbInventoryRender { Data08: EnbInventoryData data } item)
        {
            // An empty place of the ship or the hold keeps its shortcut, and shows nothing.
            if (data.Items54.GetItemId(item.Slot20) is -1 or -2 || data.Items54.FindItem(item.Slot20, false) is not { } thing) return;
            icon = thing.GetIconTexture();
            icon?.ReleaseRef();
            if (IsOn(item.CannotUse40)) signs = Signs.CannotUse;
            if (item is EnbInventoryActionRender action)
            {
                signs |= (IsOn(action.NoAmmo5C) ? Signs.NoAmmo : 0) | (IsOn(action.Dark60) ? Signs.Dark : 0) | (IsOn(action.Wrong64) ? Signs.WrongTarget : 0) | (IsOn(action.On58) ? Signs.On : 0) | (IsOn(action.Timer68) ? Signs.NotReady : 0);
                gauge = action.Gauge6C;
            }
        }
        var own = Vector3.One;
        if (render.GetColour(ref own)) colour = new(own.X, own.Y, own.Z);
        if (gauge?.Ring00 is not { } shown || shown.IsHidden()) return;
        signs |= Signs.Range;
        (ring, angle) = (gauge.Picture08, gauge.Angle0C);
    }

    // ---- its keys

    // Each has its own; without those of Next's own the other six have those of the first with Alt.
    private static uint KeyOf(EnbClientKeys? keys, int i)
    {
        if (keys is null) return 0;
        Span<byte> name = stackalloc byte[12];
        "Use Slot "u8.CopyTo(name);
        (i + 1).TryFormat(name[9..], out int digits, default, System.Globalization.CultureInfo.InvariantCulture);
        var definition = EnbControlKeysManager.FindDefinition(name[..(9 + digits)]);
        bool own = definition != null;
        if (!own)
        {
            name[9] = (byte)('1' + i % InBank);
            definition = EnbControlKeysManager.FindDefinition(name[..10]);
        }
        if (definition == null || definition->Index >= (uint)keys.Keys.Length) return 0;
        ref var mapping = ref keys.Keys[(int)definition->Index];
        var chord = mapping.First.Key != 0 ? mapping.First : mapping.Second;
        if (chord.Key == 0) return 0;
        if (!own)
        {
            if ((chord.Flags & 0x400) != 0) return 0;
            chord.Flags |= 0x400;
        }
        return chord.Value;
    }

    /// <summary>The key that is written at that place.</summary>
    internal string LabelAt(int i) => _places[i].Label ?? "";

    private static string LabelOf(uint key)
    {
        if (key == 0) return "";
        uint flags = key >> 16;
        return ((flags & 0x200) != 0 ? "C" : "") + ((flags & 0x400) != 0 ? "A" : "") + ((flags & 0x100) != 0 ? "S" : "") + EnbRetailKeyIdentity.Name((ushort)key);
    }

    // ---- what is being prepared

    private static readonly byte* s_powerup = EnbInternedText.Intern("RPGInfo.SkillPowerupAbilityNumber"u8), s_start = EnbInternedText.Intern("RPGInfo.SkillPowerupStart"u8), s_end = EnbInternedText.Intern("RPGInfo.SkillPowerupEnd"u8),
        s_race = EnbInternedText.Intern("RPGInfo.Race"u8), s_profession = EnbInternedText.Intern("RPGInfo.Profession"u8);

    private static int Find(EnbAuxDataObject* tree, byte* name, int none)
    {
        if (tree == null) return none;
        EnbAuxDataName key = default;
        key.Construct(name);
        var found = EnbAuxDataTrees.FindValidValue<int>(tree, &key);
        return found == null ? none : found->Value;
    }

    private static long? FindTime(EnbAuxDataObject* tree, byte* name)
    {
        EnbAuxDataName key = default;
        key.Construct(name);
        var found = EnbAuxDataTrees.FindTime(tree, &key);
        return found == null || found->Property.State == 0 ? null : Math.Clamp(found->Value, int.MinValue, int.MaxValue);
    }

    private bool ReadPreparing(IEnbInterfaceClient theirs)
    {
        var tree = theirs.GetSClient() is { } sclient ? sclient.PlayerTree12C0 : null;
        int ability = Find(tree, s_powerup, -1), tenths = 0;
        float progress = 0;
        if (ability >= 0 && FindTime(tree, s_start) is { } start && FindTime(tree, s_end) is { } end)
        {
            // As the client's own gauge (006A4C20).
            uint from = (uint)(int)start, to = (uint)(int)end, now = theirs.FrameTime10BC;
            if (now < to && from < now) progress = Math.Clamp((float)((double)(now - from) / (int)(to - from)), 0, 1);
            tenths = (int)Math.Min(int.MaxValue, (Math.Max(0, end - (int)now) + 99) / 100);
        }
        if (progress <= 0) (ability, tenths) = (-1, 0);
        if (ability != _prepares && ability >= 0)
        {
            var known = EnbSkillAbilities.Get(ability);
            _preparing = known.Skill14 < 0 ? "Powering up" : Encoding.Latin1.GetString(known.Name00.Span);
        }
        return Keep(ref _prepares, ability) | Keep(ref _progress, progress) | Keep(ref _tenths, tenths);
    }

    // ---- how it looks

    private static readonly (Signs Sign, string File)[] s_signs =
    [
        (Signs.CannotUse, "item_noskill"), (Signs.Prepared, "itemon01"), (Signs.NoAmmo, "item_noammo"), (Signs.Dark, "item_dark"), (Signs.WrongTarget, "item_noskill"), (Signs.On, "itemon"), (Signs.Range, "if_targ"), (Signs.NotReady, "item_timer"),
    ];

    // A part of a model at its place in the housing it belongs to.
    internal static EnbUiRect Map(EnbUiRect design, EnbUiRect housing, EnbUiRect target)
    {
        double sx = target.Width / housing.Width, sy = target.Height / housing.Height;
        return new(target.X + (design.X - housing.X) * sx, target.Y + (design.Y - housing.Y) * sy, design.Width * sx, design.Height * sy);
    }

    protected override void Put()
    {
        if (!_isThere || Desk.Models["tsi01a_short", "BTTN_0_00"] is not { } button || Desk.Models["invitem"] is not { } picture) return;
        Bounds = Up(SlotAt(0).Union(SlotAt(Count - 1)));
        // The picture of a slot stands on the bone of its button.
        ref readonly var bone = ref button.Model.Transform;
        var iconDesign = picture.Design with { X = bone.M14 + picture.Design.X, Y = picture.Design.Y - bone.M24 };
        bool one = HasOneBank;
        if (one) for (int side = 0; side < _second.Length; side++) PutBank(side);
        for (int place = 0; place < (one ? InBank : Count); place++)
        {
            int i = one && IsSecond(SideOf(place)) ? place + InBank : place;
            var r = SlotAt(i);
            bool hovered = Hover == (Shortcut, i) || IsAimedAt(Shortcut, i), dragged = Desk.DraggedShortcut.Shows(this, i);
            ref var seen = ref _places[i];
            Model(button, Up(r)).Lit = hovered;
            if (!dragged && seen.Icon is { } icon)
            {
                var at = Up(Map(iconDesign, button.Design, r));
                Icon(icon, at, seen.Colour);
                if (hovered) Icon(icon, at);
            }
            if (!dragged && seen.Signs != 0) PutSigns(in seen, r);
            Say(one ? _places[_alt ? place + InBank : place].Label : seen.Label, new(r.X + 3, r.Bottom - 13, r.Width - 6, 11), new(1, .93f, .55f), 12, 2);
            Spot(Shortcut, i, r);
        }
        if (_prepares >= 0) PutPreparing();
    }

    private void PutBank(int side)
    {
        var r = BankAt(side);
        Bounds = Bounds.Union(Up(r));
        bool held = Held == (BankButton, side) && PressedButton == 1, lit = !held && Hover == (BankButton, side);
        foreach (string part in (ReadOnlySpan<string>)["BANK_0", IsSecond(side) ? "BANK_0_1" : "BANK_0_0"])
        {
            if (Piece("tsi01a_short", part, r) is not { } model) continue;
            if (held) model.Colour = EnbOwnModel.Dim;
            model.Lit = lit;
        }

        Spot(BankButton, side, r);
    }

    private void PutSigns(in Seen seen, EnbUiRect r)
    {
        // Each is as large as it is beside the light of one that is on.
        if (Desk.Models["itemon"] is not { } light) return;
        foreach (var (sign, file) in s_signs)
        {
            if ((seen.Signs & sign) == 0 || Desk.Models[file] is not { } art) continue;
            var model = Model(art, Up(Map(art.Design, light.Design, r)));
            model.Runs = true;
            if (sign == Signs.Range) model.Range = (seen.Ring, seen.Angle);
        }
    }

    private void PutPreparing()
    {
        const double width = 220, height = 18;
        // Over the engine, when that stands between the halves and is higher than the slots.
        var r = new EnbUiRect(Room.Width / 2 - width / 2, SlotAt(0).Y - (IsHalved ? EngineHigh - Slot : 0) - 6 - height, width, height);
        Box(EnbOwnFrameKind.Info, r);
        Gauge("tsi01a", "REACTOR_BAR0", new(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8), _progress);
        var line = new EnbUiRect(r.X + 6, r.Y, r.Width - 12, r.Height);
        Say(_preparing, line, new(1, 1, 1), 10, 0, true);
        Span<char> left = stackalloc char[16];
        (_tenths / 10.0).TryFormat(left, out int length, "0.0", CultureInfo.InvariantCulture);
        Say(left[..length], line, new(1, 1, 1), 10, 2, true);
    }

    // ---- what is said about a place

    private EnbSlotGadget? _tipOf;
    private int _tipSlot;
    private string _raw = "";
    private string? _tip;
    private EnbTooltipCard? _card;

    // The client's tooltip of it, and its card, made anew when the client says something else.
    private void LookAtTip(int i, IEnbInterfaceClient theirs)
    {
        var gadget = Contents(i);
        if (gadget?.Render64 is not { } render)
        {
            (_tipOf, _tip, _card) = (gadget, null, null);
            return;
        }
        EnbHeapString text = default;
        text.Construct();
        byte* key = render.GetTooltip(ref text);
        bool other = gadget != _tipOf || render.Slot20 != _tipSlot || EnbOwnCards.IsNew(theirs.GetSClient());
        if (Keep(ref _raw, text.Span) | other)
        {
            (_tipOf, _tipSlot) = (gadget, render.Slot20);
            _tip = key == null ? null : EnbGadget.LocalizedText("GD_SLOT_DATA\0"u8, EnbGadget.TextOf(key), new EnbTooltipArgument(text.CStr())).Replace("\\n", "\n", StringComparison.Ordinal);
            _card = CardOf(render, theirs);
        }
        text.Destruct();
    }

    private EnbTooltipCard? CardOf(IEnbSlotRender render, IEnbInterfaceClient theirs)
    {
        if (render is EnbSkillRender skill)
        {
            if (skill.Slot20 == -1 || skill.Data08 is not EnbSkillData data) return null;
            var tree = theirs.GetSClient() is { } sclient ? sclient.PlayerTree12C0 : null;
            return Desk.Cards.Ability(skill.Ability34, data.Skills50.GetLevel(skill.Slot20), EnbSkillNames.KindOf((uint)Find(tree, s_race, 0), (uint)Find(tree, s_profession, 0)), (data.Skills50.GetAvailability(skill.Slot20).Value4 & 0x40) != 0);
        }
        return render is EnbInventoryRender { Data08: EnbInventoryData items } && items.Items54.GetItemId(render.Slot20) is not (-1 or -2) && items.Items54.FindItem(render.Slot20, false) is { } item ? Desk.Cards.Item(item, items, render.Slot20, _tip) : null;
    }

    protected override void Hovers(int part, int index) => _tipOf = null;
    protected override string? Says(int part, int index) => part == BankButton ? s_banks[index * 2 + (IsSecond(index) ? 1 : 0)] : part == Shortcut && _tipOf is not null ? _tip : null;

    private static readonly string[] s_banks =
    [
        "Slots 1-3: first set\nClick to switch to the second set.", "Slots 1-3: second set\nClick to switch to the first set.",
        "Slots 4-6: first set\nClick to switch to the second set.", "Slots 4-6: second set\nClick to switch to the first set.",
    ];

    protected override EnbTooltipCard? CardOf(int part, int index) => part == Shortcut && _tipOf is not null ? _card : null;

    // ---- the mouse

    private EnbSlotGadget? _pressed;

    // Something that can be used or dragged.
    private bool HasSomething(int i) => (uint)i < Count && _places[i].Icon is not null;

    protected override void Down(int part, int index, bool right)
    {
        _pressed = part == Shortcut && PressedButton != 4 && HasSomething(index) ? Contents(index) : null;
        if (_pressed is null) return;
        if (!right) Desk.Sound?.Invoke("TextClick03.wav");
        _pressed.Render64?.OnPress();
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part != Shortcut || PressedRight || _pressed is null || Desk.DraggedShortcut.IsOpen || Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) <= 4 || Contents(index) != _pressed || !HasSomething(index)) return;
        Desk.DraggedShortcut.Begin(this, index, _places[index].Icon!, _places[index].Colour, _pressed.Render64 is EnbInventoryRender { Data08: EnbInventoryData items } render ? items.Items54.FindItem(render.Slot20, false) : null, client()?.GetSClient()?.Mouse1274);
        Desk.Sound?.Invoke("SR_ziprollover02.wav");
        Dirty();
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (!Desk.DraggedShortcut.Shows(this, index)) return false;
        Desk.DraggedShortcut.End();
        Desk.Sound?.Invoke("TextClick02.wav");
        // Something else lies there now.
        if (bars() is { } window && _pressed is { Render64: { } render } gadget && Contents(index) == gadget && gadget.Listener60 is EnbSlotWindow { Shortcuts84: EnbShortcutSection shortcuts })
        {
            int slot = gadget.GetSlot();
            // It goes out of its place and is made anew where it is let go, as retail does; beside the bar it is gone.
            BarOf(window, index).Set(null, index % EnbShortcutBar.PlaceCount, index / InBank, false);
            if (PlaceAt(at) is { } to) Add(window, shortcuts, slot, to, render as EnbSkillRender);
            else shortcuts.SaveNow();
        }
        _pressed = null;
        return true;
    }

    protected override void Click(int part, int index, bool right)
    {
        var gadget = _pressed;
        _pressed = null;
        if (part == BankButton && !right)
        {
            _second[index] = !_second[index];
            Desk.Sound?.Invoke("SR_generalclick04.wav");
            SayBank(index);
            LookAgain(); // what is said about it changes at once
            return;
        }

        if (part != Shortcut || gadget is null || Contents(index) != gadget || bars() is not { } window || client()?.GetSClient() is not { } theirs) return;
        if (right)
        {
            if (gadget.Render64 is EnbSkillRender) Desk.Abilities.Show(this, index, gadget);
            else if (gadget.GetData() is EnbInventoryData data)
            {
                Desk.Details.Show(data, gadget.GetSlot(), PressPoint);
                theirs.SendUiTrigger(0xE);
            }
            return;
        }
        // What of the skills can be used all the same is said by the client's window of the skills.
        if (gadget.Render64 is not EnbSkillRender && theirs.IsPlayerIncapacitated())
        {
            fixed (byte* text = "Cannot perform action while incapacitated.\0"u8) theirs.AddChatMessage(0x11, text, false);
            return;
        }
        BarOf(window, index).ReleaseContents(index / InBank, index % EnbShortcutBar.PlaceCount);
    }

    /// <summary>The key of that place: what lies there is used as with a key of the client's own bar. Where one bank is shown the last six keys are for what Alt would show.</summary>
    internal void Use(int index)
    {
        if (HasOneBank && _second[SideOf(index)]) index = (index + InBank) % Count;
        if (!_isThere || Contents(index) is not { } gadget || bars() is not { } window || client()?.GetSClient() is not { } theirs) return;
        if (theirs.IsPlayerIncapacitated())
        {
            fixed (byte* text = "Cannot perform action while incapacitated.\0"u8) theirs.AddChatMessage(0x11, text, false);
            return;
        }
        var bar = BarOf(window, index);
        if (bar.PressContents(index / InBank, index % EnbShortcutBar.PlaceCount)) bar.Used?.Invoke(gadget);
    }

    private readonly EnbOwnItemFacts _facts = new();

    // It was let go, by the mouse or by its key.
    private void Uses(EnbRenderObjectGadget gadget)
    {
        if (Gave is not { } gave || client() is not { } theirs || (gadget as EnbSlotGadget)?.Render64 is not { } render) return;
        if (render is EnbSkillRender skill) gave.UsedAbility(skill.Ability34, theirs.FrameTime10BC);
        else if (render is EnbInventoryRender { Data08: EnbInventoryData data } && data.Items54.FindItem(render.Slot20, false) is { } item)
        {
            _facts.Read(theirs.GetSClient(), item, data, render.Slot20);
            gave.UsedItem(_facts.Name, _facts.Specials.Where(s => s.IsEffect).Select(s => s.Special), theirs.FrameTime10BC);
        }
    }

    // ---- what is let go here

    /// <summary>The place there; null beside them.</summary>
    internal int? PlaceAt(EnbUiPoint at)
    {
        foreach (var hit in Hits) if (hit.Part == Shortcut && IsOver(Shortcut, hit.Index, at)) return hit.Index;
        return null;
    }

    internal override (int Part, int Index)? ShortcutPlace(EnbSlotWindow from, int slot, EnbUiPoint at) => PlaceAt(at) is { } to && bars() is not null && from.Shortcuts84 is EnbShortcutSection && from.CanHaveShortcut9C(slot, false) ? (Shortcut, to) : null;

    /// <summary>A thing or a skill of a window of the client's into that place, when that window has shortcuts.</summary>
    internal override bool TakeShortcut(EnbSlotWindow from, int slot, EnbSkillRender? skill, EnbUiPoint at)
    {
        if (PlaceAt(at) is not { } to || bars() is not { } window || from.Shortcuts84 is not EnbShortcutSection shortcuts) return false;
        Add(window, shortcuts, slot, to, skill);
        return true;
    }

    /// <summary>The skill becomes a shortcut there that stands for this ability of it, as from the client's own page.</summary>
    internal override bool TakeAbility(EnbSkillWindow from, int ability, EnbUiPoint at)
    {
        if (PlaceAt(at) is not { } to || bars() is not { } window || from.Shortcuts84 is not EnbShortcutSection shortcuts) return false;
        Add(window, shortcuts, EnbSkillAbilities.Get(ability).Skill14, to, null);
        if (Contents(to)?.Render64 is not EnbSkillRender made) return false;
        made.SetAbility(ability, true);
        shortcuts.SaveNow();
        return true;
    }

    private static void Add(EnbShortcutBarWindow window, EnbShortcutSection shortcuts, int slot, int to, EnbSkillRender? skill)
    {
        var layer = new EnbRenderLayer();
        var place = new EnbShortcutGadget(new Bank(BarOf(window, to), to / InBank), null, in layer, 0, to % EnbShortcutBar.PlaceCount);
        layer.Release();
        try
        {
            if (skill is not null) shortcuts.AddAndSave(slot, place, skill);
            else shortcuts.AddAndSave(slot, place);
        }
        finally { EnbGadget.Destroy(place); }
    }

    // A place of retail's puts it into the bank that is shown; this one into its own, and shows no other.
    private sealed class Bank(EnbShortcutBar bar, int group) : IEnbShortcutBar
    {
        public void SetActiveShortcut(EnbShortcutGadget? shortcut) { }
        public void SetGadgetAtGroupButton(EnbRenderObjectGadget? gadget, int button, int any, bool tell) => bar.Set(gadget, button, group, false);
    }

    internal EnbUiRect SlotBounds(int i) => Up(SlotAt(i));
    internal EnbSlotGadget? ContentsOf(int i) => Contents(i);

    protected override void Closed()
    {
        if (Desk.DraggedShortcut.IsOf(this)) Desk.DraggedShortcut.End();
        if (bars() is { } window) foreach (var bar in window.BarsAC) (bar.Used, bar.Shows) = (null, null);
        (_pressed, _tipOf, _card) = (null, null, null);
        foreach (ref var place in _places.AsSpan()) (place.Gadget, place.Icon) = (null, null);
    }
}

/// <summary>Not in the original client: the shortcut that goes with the mouse, as large as retail has it; the mouse finds nothing on it and has no picture of its own meanwhile.</summary>
internal sealed class EnbOwnShortcutDrag(EnbOwnDesk desk) : EnbOwnWindow(desk)
{
    private EnbOwnWindow? _from;
    private double? _side;
    private int _index;
    private EnbTextureClass? _icon;
    private EnbRgb _colour;
    private EnbItemDefinition? _item;
    private EnbUiPoint _at;
    private IEnbInterfaceMouse? _mouse;

    public override string Name => "DraggedShortcut";
    protected internal override int Layer => OverAll;
    protected override bool ClosesWithEscape => false;
    internal override bool Contains(EnbUiPoint point) => false;

    public bool IsOf(EnbOwnWindow window) => _from == window;
    public bool Shows(EnbOwnWindow window, int index) => _from == window && _index == index;

    /// <param name="side">How large it is, a square around the mouse; null: as retail has a shortcut.</param>
    public void Begin(EnbOwnWindow from, int index, EnbTextureClass icon, EnbRgb colour, EnbItemDefinition? item, IEnbInterfaceMouse? mouse, double? side = null)
    {
        icon.AddRef();
        _icon?.ReleaseRef();
        (_from, _index, _icon, _colour, _item, _mouse, _side) = (from, index, icon, colour, item, mouse, side);
        if (!Open()) End();
    }

    public void End()
    {
        _icon?.ReleaseRef();
        (_from, _icon, _item) = (null, null, null);
        Close();
        _mouse?.Restore00515400();
        _mouse = null;
    }

    internal override void Rest(bool first)
    {
        base.Rest(first);
        if (first) End();
    }

    /// <summary>Closed from without (a fault, another sector): the mouse gets its picture back.</summary>
    internal void Look()
    {
        if (_from is not null && !IsOpen) End();
    }

    protected override bool HasChanged()
    {
        _mouse?.Hide005153B0();
        var at = Desk.Pointer;
        if (at == _at) return false;
        _at = at;
        return true;
    }

    protected override void Build()
    {
        if (_icon is not { } icon) return;
        if (_side is { } side)
        {
            Icon(icon, new(Snap(_at.X - side / 2), Snap(_at.Y - side / 2), side, side), _colour);
            return;
        }

        if (Desk.Models["invitem"] is not { } picture) return;
        double sx = Desk.Size.Width / 640, sy = Desk.Size.Height / 480;
        var r = new EnbUiRect(_at.X + picture.Design.X * sx, _at.Y + picture.Design.Y * sy, picture.Design.Width * sx, picture.Design.Height * sy);
        Icon(icon, r, _colour);
        if (_item is { TechLevel48: > 0 } item) EnbOwnItemWindow.Level(this, item, new(r.X, r.Y, r.Width, r.Height * .2), new(0, 1, 0), r.Height * .22);
    }
}
