using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the examination of an item says, as texts: from the client's own <see cref="EnbItemPropertyBuilder"/>, in the order of its window.</summary>
internal sealed unsafe class EnbOwnItemFacts
{
    public string Name = "", Description = "";
    public int Level, Subcategory;

    /// <summary>It is a weapon on the ship that can fire by itself.</summary>
    public bool HasAutoFire;

    /// <summary>A name with its value and unit, and what it means.</summary>
    public readonly List<(string Name, string Value, string Help, int Order)> Attributes = [];

    // Without a client nobody is there to meet what is asked.
    private bool _asks;

    /// <summary>What is asked of the player, what cannot be done with it, what it does, who made it.</summary>
    public readonly List<(EnbItemSpecial Special, bool IsEffect, int Order)> Specials = [];

    private readonly struct Reader(EnbOwnItemFacts to) : IEnbItemPropertyVisitor
    {
        public void Take(EnbItemProperty* property) => to.Take(property);
    }

    public EnbOwnItemFacts Read(IEnbInterfaceClient? client, EnbItemDefinition item, EnbInventoryData data, int slot, bool ofAmmunition = false)
    {
        (Name, Description, Level, Subcategory, HasAutoFire) = ("", "", 0, 0, false);
        Attributes.Clear();
        Specials.Clear();
        _asks = client is not null;
        var reader = new Reader(this);
        new EnbItemPropertyBuilder(client, item, data, slot) { WithoutIcon = true, OfAmmunition = ofAmmunition }.Enumerate(ref reader);
        return this;
    }

    private static string Text(ref EnbHeapString text) => Encoding.Latin1.GetString(text.Span);

    // Those with the same number stay as they came.
    private static void Put<T>(List<T> to, T one, int order, Func<T, int> orderOf)
    {
        int at = to.Count;
        while (at > 0 && orderOf(to[at - 1]) > order) at--;
        to.Insert(at, one);
    }

    private void Take(EnbItemProperty* property)
    {
        if (property == null) return;
        switch (property->Kind)
        {
            case EnbItemPropertyKind.Name: Name = Text(ref property->Text); break;
            case EnbItemPropertyKind.Description: Description = Text(ref property->Text); break;
            case EnbItemPropertyKind.Level: (Level, Subcategory) = (property->Order08, property->Category10); break;
            case EnbItemPropertyKind.Option: HasAutoFire = true; break;
            case EnbItemPropertyKind.Attribute:
                EnbHeapString value, help;
                EnbItemProperty.GetValue(property, &value);
                EnbItemProperty.GetTooltip(property, &help);
                string units = Text(ref property->Units);
                Put(Attributes, (Text(ref property->Text), units.Length > 0 ? Text(ref value) + " " + units : Text(ref value), Text(ref help), property->Order08), property->Order08, a => a.Item4);
                value.Destruct();
                help.Destruct();
                break;
            case EnbItemPropertyKind.Special:
                EnbHeapVector<EnbItemPropertyText> texts;
                EnbItemProperty.GetTexts(property, &texts);
                string line = "";
                for (int i = 0; i < texts.Count; i++) line += Text(ref texts[i].Text00);
                EnbItemProperty.FreeTexts(&texts);
                EnbHeapString tooltip;
                EnbItemProperty.GetTooltip(property, &tooltip);
                Put(Specials, (new EnbItemSpecial(line, Text(ref tooltip), _asks && !EnbItemProperty.IsMet(property)), EnbItemProperty.IsEffect(property), property->Order08), property->Order08, s => s.Item3);
                tooltip.Destruct();
                break;
        }
    }

    /// <summary>"Level 3 Beam Weapon".</summary>
    public string Kind => $"Level {Level.ToString(CultureInfo.InvariantCulture)} {EnbItemInformation.TypeName((uint)Subcategory)}";
}

/// <summary>The pictures of the client on a card. A card has pictures of Next's (<see cref="EnbTextureImage"/>); for one of the client's textures it gets one of these few that stand for it, and the tooltip draws the texture in its place.</summary>
internal sealed class EnbOwnCardPictures
{
    /// <summary>A card and the two it is compared with, each with its ring and its icon.</summary>
    private const int Most = 6;

    private readonly EnbTextureImage[] _standing = new EnbTextureImage[Most];
    private readonly EnbOwnIcon[] _icons = new EnbOwnIcon[Most];
    private int _count;

    public EnbOwnCardPictures()
    {
        for (int i = 0; i < Most; i++) (_standing[i], _icons[i]) = (EnbTextureImage.CreateRuntimeArgb8(1, 1, new EnbColor32[1]), new());
    }

    /// <summary>Another card is made: what the last one had is let go.</summary>
    public void Begin()
    {
        for (int i = 0; i < _count; i++) _icons[i].LetGo();
        _count = 0;
    }

    /// <summary>What stands for that texture on the card; it is counted until the next card.</summary>
    public EnbTextureImage? For(EnbTextureClass? texture)
    {
        if (texture is null || _count == Most) return null;
        _icons[_count].Show(texture, default);
        return _standing[_count++];
    }

    /// <summary>The texture an element of the card stands for, at its place; none for one that shows itself.</summary>
    public EnbOwnIcon? Of(EnbInterfaceTextElement element)
    {
        for (int i = 0; i < _count; i++)
            if (ReferenceEquals(_standing[i], element.Texture) && _icons[i].Texture is { } texture) return _icons[i].Show(texture, element.Bounds, null, element.Opacity, element.Brightness);
        return null;
    }
}

/// <summary>Not in the original client: the cards of an item, a skill and an ability, out of what the ported client knows.</summary>
internal sealed unsafe class EnbOwnCards(EnbOwnDesk desk)
{
    private static readonly EnbRgb s_green = new(.6f, 1, .6f), s_orange = new(1, .78f, .45f), s_words = new(.86f, .9f, 1), s_better = new(.45f, 1, .45f), s_worse = new(1, .45f, .45f), s_quiet = new(.75f, .8f, .92f);

    public readonly EnbOwnCardPictures Pictures = new();
    private readonly EnbOwnItemFacts _facts = new(), _worn = new();

    /// <summary>What is on the ship, which an item is compared with.</summary>
    private static EnbInventoryData? Worn(IEnbInterfaceClient? client) => (client?.PlayerWindows1284 as EnbPlayerWindows)?.Equipment98?.Data98 as EnbInventoryData;

    /// <summary>What a card of an item says is not what it said: something on the ship is new.</summary>
    public static bool IsNew(IEnbInterfaceClient? client) => Worn(client) is { } worn && worn.IsNew18();

    /// <summary>The item in that slot. <paramref name="said"/>: the client's tooltip of it, of which what the card does not say otherwise stays (the price, the range, the time until it is ready).</summary>
    public EnbTooltipCard Item(EnbItemDefinition item, EnbInventoryData data, int slot, string? said, string? footer = null, IEnbInterfaceClient? client = null, bool ofAmmunition = false)
    {
        Pictures.Begin();
        client ??= data.Client20?.GetSClient();
        var card = Make(_facts.Read(client, item, data, slot, ofAmmunition), item, said, out var sections) with { Footer = footer };
        // At most two of its kind that are on the ship stand beside it.
        var compared = ImmutableArray.CreateBuilder<EnbTooltipCard>();
        if (data.Kind50 != EnbInventoryKind.Equipped && item.ItemType0C != -1 && Worn(client) is { } worn)
            for (int i = 0; i < worn.GetSlotCount() && compared.Count < 2; i++)
            {
                int other = worn.GetKey(i);
                if (worn.Items54.FindItem(other, false) is not { } has || has.ItemType0C != item.ItemType0C || has.Subcategory08 != item.Subcategory08) continue;
                _worn.Read(client, has, worn, other);
                var changes = EnbItemInformation.Compare(Rows(_facts), Rows(_worn), Effects(_facts), Effects(_worn));
                if (changes.Length > 0) sections.Add(new("Instead of " + _worn.Name) { Lines = [.. changes.Select(c => new EnbTooltipCardLine(c.Name + "  " + c.Change, c.Better ? s_better : s_worse))] });
                compared.Add(Make(_worn, has, null, out var theirs) with { Sections = theirs.ToImmutable(), Subtitle = "Equipped  " + _worn.Kind, SubtitleColor = s_quiet });
            }
        return card with { Sections = sections.ToImmutable(), Compare = compared.ToImmutable() };
    }

    private static List<(string Name, string Value)> Rows(EnbOwnItemFacts of) => [.. of.Attributes.Select(a => (a.Name, a.Value))];
    private static List<EnbItemSpecial> Effects(EnbOwnItemFacts of) => [.. of.Specials.Where(s => s.IsEffect).Select(s => s.Special)];

    private EnbTooltipCard Make(EnbOwnItemFacts facts, EnbItemDefinition item, string? said, out ImmutableArray<EnbTooltipCardSection>.Builder sections)
    {
        sections = ImmutableArray.CreateBuilder<EnbTooltipCardSection>();
        var more = new List<string>();
        foreach (string part in (said ?? "").Split('\n'))
        {
            string line = part.Trim();
            // What begins with the name of an attribute is that one, which has its row.
            if (line.Length == 0 || line == facts.Name || facts.Attributes.Exists(a => line.Length > a.Name.Length && line[a.Name.Length] == ' ' && line.StartsWith(a.Name, StringComparison.OrdinalIgnoreCase))) continue;
            more.Add(line.StartsWith("Avg. Cost", StringComparison.Ordinal) ? "Average cost" + line[9..] : line);
        }
        if (more.Count > 0) sections.Add(new("") { Text = string.Join('\n', more), TextColor = s_green });
        if (facts.Attributes.Count > 0) sections.Add(new("Attributes") { Rows = [.. facts.Attributes.Select(a => new EnbTooltipCardRow(a.Name, a.Value))] });
        if (facts.Specials.Count > 0)
        {
            // What an effect does has the numbers of this item, so it stands under it; the others are only explained by theirs.
            var lines = ImmutableArray.CreateBuilder<EnbTooltipCardLine>();
            foreach (var (special, isEffect, _) in facts.Specials)
            {
                lines.Add(new(special.Text, s_orange));
                if (isEffect && special.Tooltip.Length > 0 && special.Tooltip != special.Text) lines.Add(new(special.Tooltip, s_words, true));
            }
            sections.Add(new("Specials") { Lines = lines.ToImmutable() });
        }
        if (facts.Description.Length > 0) sections.Add(new("Description") { Text = facts.Description });
        var texture = item.GetIconTexture();
        var card = new EnbTooltipCard(facts.Name) { Subtitle = facts.Kind, IconFrame = item.ItemType0C != -1 ? Pictures.For(desk.Rings.Of(item)) : null, Icon = Pictures.For(texture) };
        texture?.ReleaseRef();
        return card;
    }

    // ---- skills

    private static string Text(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text);
    private static string Text(byte* text) => text == null ? "" : Text(EnbGadget.TextOf(text));

    private EnbTextureImage? SkillPicture(int skill)
    {
        var texture = EnbSkillNames.GetIcon(skill);
        var picture = Pictures.For(texture);
        texture?.ReleaseRef();
        return picture;
    }

    /// <summary>The colour of a skill's kind: green to fight, purple to trade, blue to explore, else cyan.</summary>
    public static EnbRgb SkillColour(int skill) => Text(EnbSkillNames.GetCategory(skill)) switch { "Combat" => new(.5f, 1, .5f), "Trade" => new(.75f, .25f, 1), "Explore" => new(.2f, .5f, 1), _ => new(0, 1, 1) };

    /// <summary>A skill at the level the player has it, 0 not at all. <paramref name="most"/>: he can have no higher one; <paramref name="kind"/>: what the player is (<see cref="EnbSkillNames.KindOf(uint, uint)"/>);
    /// <paramref name="highest"/>: the highest level as the server says it, else that of his kind.</summary>
    public EnbTooltipCard Skill(int skill, int level, uint kind, bool most, string? footer = null, int? highest = null)
    {
        Pictures.Begin();
        var sections = ImmutableArray.CreateBuilder<EnbTooltipCardSection>();
        sections.Add(new("Description") { Text = Text(EnbSkillNames.GetDescription(skill)) });
        Levels(sections, skill, level, kind, most);
        return new(Text(EnbSkillNames.GetName(skill)))
        {
            TitleColor = SkillColour(skill), Subtitle = level > 0 ? $"Level {level} of {highest ?? EnbSkillNames.GetMostLevel(skill, kind)}" : "Not trained", SubtitleColor = s_quiet, Icon = SkillPicture(skill), Sections = sections.ToImmutable(), Footer = footer,
        };
    }

    private static void Levels(ImmutableArray<EnbTooltipCardSection>.Builder sections, int skill, int level, uint kind, bool most)
    {
        if (level == 0) sections.Add(new("Not acquired") { Text = Text(EnbSkillNames.GetTrainer(skill, kind)) });
        else sections.Add(new("Current level") { Text = Text(EnbSkillNames.GetLevelText(skill, (uint)level)) });
        sections.Add(new("Next level") { Text = most ? "You have already attained the maximum level for this skill." : Text(EnbSkillNames.GetLevelText(skill, (uint)level + 1)) });
    }

    /// <summary>What a skill can do: what it costs, how far it reaches at that level of the skill, and the skill's levels. None for a number that is none.</summary>
    public EnbTooltipCard? Ability(int number, int level, uint kind, bool most, string? footer = null)
    {
        var ability = EnbSkillAbilities.Get(number);
        int skill = ability.Skill14, needed = (int)ability.MinLevel18;
        if (skill < 0) return null;
        Pictures.Begin();
        string name = Text(EnbSkillNames.GetName(skill));
        var sections = ImmutableArray.CreateBuilder<EnbTooltipCardSection>();
        sections.Add(new("")
        {
            Rows = [new("Energy cost", ability.Cost2C < 0 ? "Variable" : ability.Cost2C.ToString(CultureInfo.InvariantCulture)), new("Range", (EnbSkillNames.GetRange(skill, (uint)Math.Max(level, needed)) / 1000.0).ToString("F2", CultureInfo.InvariantCulture) + "k units")],
        });
        sections.Add(new("Ability") { Text = Text(ability.Description30.Span) });
        if (level < needed) sections.Add(new("") { Text = $"Requires level {needed.ToString(CultureInfo.InvariantCulture)} of {name}", TextColor = new(1, .55f, .3f) });
        Levels(sections, skill, level, kind, most);
        return new(Text(ability.Name00.Span)) { TitleColor = new(1, .85f, .3f), Subtitle = $"{name} level {level.ToString(CultureInfo.InvariantCulture)}", SubtitleColor = s_quiet, Icon = SkillPicture(skill), Sections = sections.ToImmutable(), Footer = footer };
    }
}
