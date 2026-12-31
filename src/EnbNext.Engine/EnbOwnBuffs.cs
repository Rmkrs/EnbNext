using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What gives a buff: who, with what, how much of it, until when, and whether it counts now.</summary>
internal readonly record struct EnbOwnBuffPart(string Who, string What, int Much, long Until, bool Counts);

/// <summary>Not in the original client: one of the fifteen buffs of a ship as the Modern UI shows it: what the server says of it (<see cref="EnbBuffAuxData"/>) and what buffdef.ini says of its kind.</summary>
internal sealed unsafe class EnbOwnBuff(int slot)
{
    private const int MostParts = 5;

    public readonly int Slot = slot;
    public string Kind = "", Scrub = "";
    public bool IsPermanent;
    public long Until;

    /// <summary>Those that count first, then the strongest: the order of the client's own (<see cref="EnbBuffSource.IsBefore"/>).</summary>
    public readonly List<EnbOwnBuffPart> Parts = [];

    /// <summary>From buffdef.ini; not known: it is not shown.</summary>
    public string File = "", Called = "", Description = "";
    public bool IsKnown, IsGood;

    /// <summary>Counts what the server said of it.</summary>
    public int Version { get; private set; }

    /// <summary>It has not ended, and what stands under it: whole hours, minutes or seconds.</summary>
    public bool IsSeen;
    public int Left;
    public char LeftUnit;

    // As the server has them, in its order.
    private readonly string[] _who = ["", "", "", "", ""], _what = ["", "", "", "", ""];
    private readonly int[] _much = new int[MostParts];
    private readonly long[] _until = new long[MostParts];
    private readonly bool[] _counts = new bool[MostParts];

    private static ReadOnlySpan<byte> TextOf(EnbAuxDataString* text) => text->Value == null ? default : EnbGadget.TextOf(text->Value);

    /// <summary>What the server says now; none: there is no such place. True: it is something else.</summary>
    public bool Read(EnbBuffAuxData* buff)
    {
        bool another = EnbOwnHud.Keep(ref Kind, buff == null ? default : TextOf(&buff->BuffType));
        if (another) Look();
        if (Kind.Length == 0)
        {
            if (another) Version++;
            return another;
        }
        bool changed = another | EnbOwnHud.Keep(ref Scrub, TextOf(&buff->ScrubTypeName)) | EnbOwnHud.Keep(ref IsPermanent, buff->IsPermanent.Value != 0) | EnbOwnHud.Keep(ref Until, buff->BuffRemovalTime.Value);
        bool parts = false;
        int count = (int)Math.Min(MostParts, buff->Elements.End - buff->Elements.Begin);
        for (int i = 0; i < count; i++)
        {
            var part = (EnbBuffElementAuxData*)buff->Elements.Begin[i];
            parts |= EnbOwnHud.Keep(ref _who[i], TextOf(&part->SourceEntity)) | EnbOwnHud.Keep(ref _what[i], TextOf(&part->SourceObject)) | EnbOwnHud.Keep(ref _much[i], part->Magnitude.Value)
                | EnbOwnHud.Keep(ref _until[i], part->ExpirationTime.Value) | EnbOwnHud.Keep(ref _counts[i], part->IsActive.Value != 0);
        }
        if (another || parts) Order(count);
        if (changed || parts) Version++;
        return changed | parts;
    }

    /// <summary>One that nobody gave, for Edit mode.</summary>
    public void Show(string kind, long until)
    {
        (Kind, Scrub, IsPermanent, Until) = (kind, "", false, until);
        Parts.Clear();
        Look();
        Version++;
    }

    /// <summary>What the server says next is something else, whatever it is.</summary>
    public void Forget() => Kind = "\0";

    private void Order(int count)
    {
        Parts.Clear();
        for (int i = 0; i < count; i++)
        {
            // What nothing gives is no part of it.
            if (_what[i].Length == 0) continue;
            var part = new EnbOwnBuffPart(_who[i], _what[i], _much[i], _until[i], _counts[i]);
            int at = Parts.Count;
            while (at > 0 && IsBefore(part, Parts[at - 1])) at--;
            Parts.Insert(at, part);
        }
    }

    private static bool IsBefore(in EnbOwnBuffPart a, in EnbOwnBuffPart b)
    {
        if (a.Counts != b.Counts) return a.Counts;
        if (a.Much != b.Much) return b.Much < a.Much;
        if (a.Until != b.Until) return b.Until < a.Until;
        int way = string.CompareOrdinal(a.Who.ToLowerInvariant(), b.Who.ToLowerInvariant());
        return way != 0 ? way < 0 : string.CompareOrdinal(a.What.ToLowerInvariant(), b.What.ToLowerInvariant()) < 0;
    }

    private void Look()
    {
        (IsKnown, File, Called, Description, IsGood) = (false, "", "", "", false);
        if (Kind.Length == 0) return;
        EnbBuffInfo* info;
        fixed (byte* name = Encoding.Latin1.GetBytes(Kind + "\0")) info = EnbBuffDatabase.Find(name);
        if (info == null) return;
        (IsKnown, File, Called, Description, IsGood) = (true, Text(info->Model04), Text(info->Text08), Text(info->LongText0C).Trim(), info->Good10);
    }

    private static string Text(byte* text) => text == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(text)).Replace("\\n", "\n", StringComparison.Ordinal);

    /// <summary>What of it is seen at this time. True: it is something else.</summary>
    public bool Pass(long now)
    {
        bool changed = EnbOwnHud.Keep(ref IsSeen, IsKnown && (IsPermanent || Until > 0 && Until >= now));
        if (!IsSeen || IsPermanent) return changed;
        var (left, unit) = EnbBuffTexts.Remaining(Until - now);
        return changed | EnbOwnHud.Keep(ref Left, left) | EnbOwnHud.Keep(ref LeftUnit, unit);
    }
}

/// <summary>Not in the original client: the buffs of a ship, and the card of one.</summary>
internal sealed unsafe class EnbOwnBuffs
{
    public readonly EnbOwnBuff[] All = [.. Enumerable.Range(0, 15).Select(i => new EnbOwnBuff(i))];

    /// <summary>The time of the client when they were read.</summary>
    public long Now { get; private set; }

    private bool _samples;

    /// <summary>Instead of <see cref="Read"/> while Edit mode is open: a buff in each place, with its time.</summary>
    public bool ReadSamples(long now)
    {
        Now = now;
        bool changed = !_samples;
        if (!_samples)
        {
            _samples = true;
            var kinds = EnbBuffDatabase.Kinds;
            for (int i = 0; i < All.Length; i++) All[i].Show(i < kinds.Count ? kinds[i] : "", now + 30_000 + i * 97_000L);
        }

        foreach (var buff in All) changed |= buff.Pass(now);
        return changed;
    }

    /// <summary>Once in each frame. True: something else is seen.</summary>
    public bool Read(EnbAuxDataObject* tree, long now)
    {
        Now = now;
        if (_samples)
        {
            _samples = false;
            foreach (var buff in All) buff.Forget();
        }

        EnbAuxDataObject* list = null;
        if (tree != null)
        {
            EnbAuxDataName key = default;
            key.Construct(EnbAuxDataNames.BuffArray);
            list = EnbAuxDataTrees.FindArray<EnbBuffAuxData>(tree, &key);
        }
        bool changed = false;
        for (int i = 0; i < All.Length; i++) changed |= All[i].Read(list != null && i < list->Count ? (EnbBuffAuxData*)list->Begin[i] : null) | All[i].Pass(now);
        return changed;
    }

    private EnbTooltipCard? _card;
    private (int Slot, int Version, long Seconds, EnbOwnBuffGivers.Giver? Giver) _cardOf;

    /// <summary>What a buff is, how long it lasts and what gives it. <paramref name="givers"/>: of the player's own, what he did for it. The same object as long as it says the same.</summary>
    public EnbTooltipCard? Card(int slot, EnbOwnBuffGivers? givers)
    {
        if ((uint)slot >= (uint)All.Length || All[slot] is not { IsKnown: true } buff) return null;
        var of = (slot, buff.Version, buff.IsPermanent ? -1 : Math.Max(0, (buff.Until - Now + 999) / 1000), givers?.Of(buff));
        if (_card is not null && _cardOf == of) return _card;
        _cardOf = of;
        var sections = ImmutableArray.CreateBuilder<EnbTooltipCardSection>();
        if (buff.Description.Length > 0) sections.Add(new("") { Text = buff.Description });
        if (buff.Scrub.Length > 0) sections.Add(new("") { Text = "(" + buff.Scrub + ")", TextColor = new(.7f, .75f, .85f) });
        if (buff.Parts.Count > 0)
            sections.Add(new("Sources") { Lines = [.. buff.Parts.Select(p => new EnbTooltipCardLine((p.Who.Length == 0 ? "" : p.Who + ": ") + p.What, p.Counts ? new(.86f, .9f, 1) : new(.55f, .58f, .65f)))] });
        if ((of.Item4 ?? givers?.Passive(buff)) is { } giver) sections.Add(new(giver.Heading) { Lines = [new(giver.Line, new(1, .78f, .45f)), new(giver.Detail, new(.86f, .9f, 1), true)] });
        return _card = new(buff.Called)
        {
            TitleColor = buff.IsGood ? new(.55f, 1, .55f) : new(1, .5f, .45f), Subtitle = buff.IsPermanent ? null : EnbBuffTexts.TimeLeft(buff.Until - Now), SubtitleColor = new(.75f, .8f, .9f), Sections = sections.ToImmutable(),
        };
    }
}

/// <summary>Not in the original client: what the player did that gave him a buff. The server does not say it: one that comes soon after he used an item from the action bar, and lasts as long as one of the item's effects, is that item's; one
/// called like an ability he used just before is that ability's; one called like a passive skill of his is that skill's. Where two would fit, none is named.</summary>
internal sealed unsafe class EnbOwnBuffGivers(Func<int, int> level)
{
    internal readonly record struct Giver(string Heading, string Line, string Detail);

    /// <summary>Milliseconds a buff may come after what gave it, and how much shorter or longer it may be than the effect says.</summary>
    private const long Window = 15_000, Tolerance = 15_000;

    private (string Item, List<EnbItemSpecial> Effects, long Time)? _item;
    private (int Ability, long Time)? _ability;
    private readonly Dictionary<(int Slot, string Kind, long Until), Giver?> _known = [];
    private readonly List<(int Slot, string Kind, long Until)> _over = [];

    /// <summary>He used an item from the action bar, with these effects.</summary>
    public void UsedItem(string item, IEnumerable<EnbItemSpecial> effects, long now)
    {
        var timed = effects.Where(e => EnbBuffTexts.Seconds(e.Tooltip) is not null).ToList();
        if (timed.Count > 0) _item = (item, timed, now);
    }

    /// <summary>He used an ability from the action bar.</summary>
    public void UsedAbility(int ability, long now)
    {
        if (EnbSkillAbilities.Get(ability).Skill14 >= 0) _ability = (ability, now);
    }

    /// <summary>Once in each frame: each new one is looked at once, when it is first seen.</summary>
    public void Look(EnbOwnBuffs buffs)
    {
        foreach (var buff in buffs.All)
        {
            // Also one whose kind is not known; it is never asked for.
            if (buff.Kind.Length == 0 || buff.IsPermanent || !(buff.Until > 0 && buff.Until >= buffs.Now)) continue;
            var key = (buff.Slot, buff.Kind, buff.Until);
            if (!_known.ContainsKey(key)) _known[key] = OfItem(buff, buffs.Now) ?? OfAbility(buff, buffs.Now);
        }
        if (_known.Count <= 64) return;
        foreach (var key in _known.Keys) if (key.Until < buffs.Now) _over.Add(key);
        foreach (var key in _over) _known.Remove(key);
        _over.Clear();
    }

    public Giver? Of(EnbOwnBuff buff) => _known.GetValueOrDefault((buff.Slot, buff.Kind, buff.Until));

    private Giver? OfItem(EnbOwnBuff buff, long now)
    {
        if (_item is not { } used) return null;
        if (now - used.Time > Window || used.Effects.Count == 0)
        {
            _item = null;
            return null;
        }
        if (now < used.Time) return null;
        long left = buff.Until - now;
        int fit = -1, fits = 0;
        for (int i = 0; i < used.Effects.Count; i++)
            if (Math.Abs(left - (long)(EnbBuffTexts.Seconds(used.Effects[i].Tooltip)!.Value * 1000)) <= Tolerance) (fit, fits) = (i, fits + 1);
        // Two effects as long as each other could each be this one.
        if (fits != 1) return null;
        var effect = used.Effects[fit];
        used.Effects.RemoveAt(fit);
        return new("From " + used.Item, effect.Text.StartsWith("Effect: ", StringComparison.Ordinal) ? effect.Text[8..] : effect.Text, effect.Tooltip);
    }

    private static string Text(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text).Replace("\\n", "\n", StringComparison.Ordinal);
    private static string NameOf(int skill) => Text(EnbGadget.TextOf(EnbSkillNames.GetName(skill)));

    // What a skill with its name would be called (Firing_Tactics: Firing Tactics).
    private static string[] Names(EnbOwnBuff buff) => buff.IsKnown ? [buff.Kind.Replace('_', ' ').Trim(), buff.Called.Trim()] : [buff.Kind.Replace('_', ' ').Trim()];

    private Giver? OfAbility(EnbOwnBuff buff, long now)
    {
        if (_ability is not { } used) return null;
        if (now - used.Time > Window)
        {
            _ability = null;
            return null;
        }
        if (now < used.Time) return null;
        var ability = EnbSkillAbilities.Get(used.Ability);
        string name = Text(ability.Name00.Span), skill = NameOf(ability.Skill14);
        if (!Names(buff).Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase) || n.Equals(skill, StringComparison.OrdinalIgnoreCase))) return null;
        _ability = null;
        int has = level(ability.Skill14);
        return new("From your " + name, has > 0 ? $"{skill} level {has.ToString(CultureInfo.InvariantCulture)}" : skill, Text(ability.Description30.Span));
    }

    /// <summary>A skill of the player's that works by itself and is called like the buff.</summary>
    public Giver? Passive(EnbOwnBuff buff)
    {
        foreach (string name in Names(buff))
        {
            int skill;
            fixed (byte* text = Encoding.Latin1.GetBytes(name + "\0")) skill = EnbSkillNames.Find(text);
            if (skill < 0 || level(skill) is not (> 0 and var has) || EnbSkillAbilities.OfSkill(skill).ActivatedCount10 > 0) continue;
            return new("From your " + NameOf(skill) + " skill", "Level " + has.ToString(CultureInfo.InvariantCulture), Text(has <= EnbSkillNames.MostLevel ? EnbSkillNames.GetLevelText(skill, (uint)has) : EnbGadget.TextOf(EnbSkillNames.GetDescription(skill))));
        }
        return null;
    }
}
