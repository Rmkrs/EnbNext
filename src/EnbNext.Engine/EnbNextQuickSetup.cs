using System.Text;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: asks how the player wants to play (<see cref="EnbNextQuickSetup"/>); the menu of the options has the button "Quick Setup" then.</summary>
    internal Action? AskSetup { get; set; }
}

/// <summary>What <see cref="EnbNextQuickSetup"/> wants of the host.</summary>
internal interface IEnbQuickSetupHost
{
    /// <summary>For all characters and all clients of the player: another object only when it is another.</summary>
    EnbQuickSetup Kept { get; set; }
    /// <summary>Who plays, as a word for <see cref="EnbQuickSetup.Characters"/>.</summary>
    string Character { get; }
    /// <summary>This client may ask by itself: it is in front, and not one that only follows in a group of the player's own.</summary>
    bool MayAsk { get; }
    /// <summary>That section (<see cref="IEnbOwnScopes"/>) is the same for all his characters.</summary>
    bool IsForAll(string section);
}

/// <summary>Not in the original client: "Quick Setup". The player chooses with one press between the game as it always was, which it is until he says so, and all that makes it a modern one. Asked with the button in the options, with "/modern" and "/original", and by itself once, in a quiet moment
/// after somebody comes into the game for the first time. Modern switches on what is off of its list and remembers it; Original switches that off again and nothing else, so what the player had chosen himself is as it was, and what he changes meanwhile stays his. <para>Two of the options are each
/// character's own (the route planner and the damage meter): the others get them when they come into the game, and give them back in the same way.</para></summary>
internal sealed unsafe class EnbNextQuickSetup(EnbSClient client, IEnbQuickSetupHost host, Func<bool> isBusy) : IEnbOwnCommands
{
    internal const string Name = "NEXT_SETUP", Title = "Quick Setup";
    /// <summary>So long nothing happens before it asks by itself (milliseconds).</summary>
    internal const uint Quiet = 4000;
    private const int Notice = 0x13;

    private enum Asks { Nothing, Which, Modern, Original }

    /// <summary>An option of the list. <paramref name="Section"/>: each character has his own, unless the player has made that section the same for all; null: always for all. <paramref name="IsOnAnyway"/>: it is on with the game as it was too, for it hangs on another one.</summary>
    internal sealed record Item(string Name, Func<EnbNextChoices, bool> Is, Func<EnbNextChoices, bool, EnbNextChoices> Put, string? Section = null, bool IsOnAnyway = false);

    private static Item Q(string name, Func<EnbQualityOfLifeOptions, bool> @is, Func<EnbQualityOfLifeOptions, bool, EnbQualityOfLifeOptions> put, bool isOnAnyway = false)
        => new(name, c => @is(c.Quality), (c, on) => c with { Quality = put(c.Quality, on) }, IsOnAnyway: isOnAnyway);

    /// <summary>All that Modern switches on, with the better graphics, which are kept elsewhere (<see cref="Better"/>).</summary>
    internal static readonly Item[] Items =
    [
        Q("ModernUi", static q => q.ModernUi, static (q, on) => q with { ModernUi = on }),
        Q("BarPercentages", static q => q.BarPercentages, static (q, on) => q with { BarPercentages = on }),
        Q("ExperiencePercentages", static q => q.ExperiencePercentages, static (q, on) => q with { ExperiencePercentages = on }),
        Q("AttackerNames", static q => q.AttackerNames, static (q, on) => q with { AttackerNames = on }),
        Q("ConnectionIndicator", static q => q.ConnectionIndicator, static (q, on) => q with { ConnectionIndicator = on }),
        Q("AlwaysShowLabels", static q => q.AlwaysShowLabels, static (q, on) => q with { AlwaysShowLabels = on }),
        Q("MapMarkers", static q => q.MapMarkers, static (q, on) => q with { MapMarkers = on }),
        Q("WaypointArrow", static q => q.WaypointArrow, static (q, on) => q with { WaypointArrow = on }),
        Q("WaypointArrowDistance", static q => q.WaypointArrowDistance, static (q, on) => q with { WaypointArrowDistance = on }, true),
        Q("MapSectorShading", static q => q.MapSectorShading, static (q, on) => q with { MapSectorShading = on }),
        Q("LootAll", static q => q.LootAll, static (q, on) => q with { LootAll = on }),
        Q("MissionTracker", static q => q.MissionTracker, static (q, on) => q with { MissionTracker = on }),
        Q("MissionTrackerAutoTrack", static q => q.MissionTrackerAutoTrack, static (q, on) => q with { MissionTrackerAutoTrack = on }),
        Q("StationFreeMovement", static q => q.StationFreeMovement, static (q, on) => q with { StationFreeMovement = on }),
        new("RoutePlanner", static c => c.RoutePlanner, static (c, on) => c with { RoutePlanner = on }, IEnbOwnScopes.Navigation),
        new("DamageMeter", static c => c.Multibox.EnableDamageMeter, static (c, on) => c with { Multibox = c.Multibox with { EnableDamageMeter = on } }, IEnbOwnScopes.Multibox),
    ];

    // The better graphics as a whole and the sharper textures; and what lies ready under them and would come with them, which it shall not.
    private const string Better = "Better", Sharper = "Sharper", Glow = "-Glow", Range = "-Range", Double = "-Double";

    private Asks _wants, _asked;
    private EnbQuestionWindow? _question;
    private EnbQuickSetup? _seen;
    private (bool, bool) _shared;
    private uint _since;
    private bool _waits, _byItself;

    /// <summary>"Quick Setup" in the options.</summary>
    public void Ask() => _wants = Asks.Which;

    public bool Run(ReadOnlySpan<byte> line)
    {
        line = line.Trim(" \t\r\n"u8);
        bool modern = Ascii.EqualsIgnoreCase(line, "/modern"u8);
        if (!modern && !Ascii.EqualsIgnoreCase(line, "/original"u8)) return false;
        _wants = modern ? Asks.Modern : Asks.Original;
        return true;
    }

    /// <summary>Once a frame.</summary>
    public void Step()
    {
        if (client.OwnOptions is not { } options) return;
        var shared = (host.IsForAll(IEnbOwnScopes.Navigation), host.IsForAll(IEnbOwnScopes.Multibox));
        if (!ReferenceEquals(_seen, host.Kept) || _shared != shared) Follow(options);
        _shared = shared;
        if (_asked != Asks.Nothing)
        {
            Hear(options);
            return;
        }

        if (_wants == Asks.Nothing && !host.Kept.Asked) AskByItself(options);
        if (_wants == Asks.Nothing || client.IsLoading || client.ShownQuestion is not { Open7C: false } question) return;
        bool isOpen = question.Ask(_wants switch
        {
            Asks.Modern => new(Name, Title, "Do you want to play with Modern? " + About, ["Yes", "No"]),
            Asks.Original => new(Name, Title, "Do you want to go back to Original? The game looks and plays as it always did. What you have changed yourself stays.", ["Yes", "No"]),
            _ => new(Name, Title, "How do you want to play?\n\nOriginal: The game looks and plays as it always did.\n\nModern: " + About + "\n\nYou can choose again at any time in the options.", ["Original", "Modern"]),
        });
        if (isOpen) (_asked, _question) = (_wants, question);
        _wants = Asks.Nothing;
        if (isOpen && _byItself) host.Kept = host.Kept with { Asked = true }; // it was seen: never again, whatever becomes of it
        _seen = host.Kept;
    }

    private const string About = "It has a new look, more help on the screen and sharper graphics.";

    // The answer; one that was closed without it (the way to another place, Escape) changes nothing.
    private void Hear(EnbNextOptions options)
    {
        var question = _question!;
        bool isOurs = question.Open7C && question.Name18C.SequenceEqual("NEXT_SETUP"u8);
        int answer = isOurs ? question.TakeAnswer("NEXT_SETUP"u8) : 3;
        if (answer == 0) return;
        var asked = _asked;
        bool byItself = _byItself;
        (_asked, _question, _byItself) = (Asks.Nothing, null, false);
        if (isOurs) question.Close();
        host.Kept = host.Kept with { Asked = true };
        if (asked == Asks.Which ? answer == 2 : asked == Asks.Modern && answer == 1) PutModern(options);
        else if (asked != Asks.Modern && answer == 1) PutOriginal(options);
        else if (isOurs && byItself) Say("Nothing was changed. You find Quick Setup in the options.");
        _seen = host.Kept;
    }

    private void Say(string text) => client.AddChatMessage(Notice, Encoding.Latin1.GetBytes(text), false);

    // Loaded, nobody attacks, nothing is open and nothing is typed, for some seconds.
    private void AskByItself(EnbNextOptions options)
    {
        if (options.Kept.Quality.ModernUi)
        {
            host.Kept = host.Kept with { Asked = true }; // he knows it
            _seen = host.Kept;
            return;
        }

        if (!host.MayAsk || !IsQuiet())
        {
            _waits = false;
            return;
        }

        if (!_waits) (_waits, _since) = (true, client.FrameTime);
        else if (client.FrameTime - _since >= Quiet) (_wants, _byItself, _waits) = (Asks.Which, true, false);
    }

    private bool IsQuiet()
    {
        if (client.IsLoading || client.IsConnectionLost || client.PlayerObjectId == 0 || client.ActiveView1350 is null || client.ScriptedFilmView is not null || client.ShownQuestion is not { Open7C: false, WaitingCount: 0 } || isBusy()) return false;
        for (var node = client.GameObjects.First; node is not null; node = EnbClientRegistry<EnbClientGameObject>.Next(node)) if (node.NodeObject!.Relationship.IsAttacking != 0) return false;
        return true;
    }

    // ---- what is chosen

    private static HashSet<string> SetOf(string? names) => [.. (names ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)];
    private static string NamesOf(IEnumerable<string> names) => string.Join(',', names.Order(StringComparer.Ordinal));

    // Those of the list that are off go on; what was off is in the names from then on.
    private static EnbNextChoices SwitchOn(EnbNextChoices now, Func<Item, bool> which, HashSet<string> names)
    {
        foreach (var item in Items)
            if (which(item) && !item.Is(now))
            {
                now = item.Put(now, true);
                names.Add(item.Name);
            }

        return now;
    }

    private static EnbNextChoices SwitchOff(EnbNextChoices now, Func<Item, bool> which)
    {
        foreach (var item in Items) if (which(item) && item.Is(now)) now = item.Put(now, false);
        return now;
    }

    /// <summary>What was chosen before EnbNext was there (<see cref="EnbQuickSetup.Wish"/>), done before the first picture, so that the login and the making of a character have it too. What is each character's own he gets when he comes into the game (<see cref="Follow"/>).</summary>
    internal static (EnbQuickSetup Kept, EnbQualityOfLifeOptions Quality, EnbEnhancedGraphicsOptions Graphics) Fulfil(EnbQuickSetup kept, EnbQualityOfLifeOptions quality, EnbEnhancedGraphicsOptions graphics)
    {
        if (kept.Wish != "Modern") return (kept with { Asked = true, Wish = null }, quality, graphics);
        var names = new HashSet<string>();
        var now = SwitchOn(new EnbNextChoices(quality, new(), new(), false, false), static item => item.Section is null, names);
        Enhance(ref graphics, names);
        return (new(true, true, NamesOf(names)), now.Quality, graphics);
    }

    // The better graphics, and the names of what that switches on. False: they were as they shall be.
    private static bool Enhance(ref EnbEnhancedGraphicsOptions graphics, HashSet<string> names)
    {
        var before = graphics;
        if (!graphics.Enabled)
        {
            names.Add(Better);
            if (graphics.Bloom) names.Add(Glow);
            if (graphics.Hdr) names.Add(Range);
            if (graphics.Supersampling) names.Add(Double);
            graphics = graphics with { Enabled = true, Bloom = false, Hdr = false, Supersampling = false };
        }

        if (!before.AnisotropicFiltering) names.Add(Sharper);
        graphics = graphics with { AnisotropicFiltering = true };
        return graphics != before;
    }

    private void PutModern(EnbNextOptions options)
    {
        var kept = host.Kept;
        // Chosen once more: what the first time switched on still goes back.
        var names = SetOf(kept.IsModern ? kept.Set : "");
        var characters = EnbQuickSetup.Of(kept.Characters);
        var his = SetOf(characters.GetValueOrDefault(host.Character));
        var now = SwitchOn(SwitchOn(options.Kept, IsForAll, names), item => !IsForAll(item), his);
        NoteShared(names, his);
        if (client.OwnDisplay is { } display)
        {
            var graphics = display.Enhanced;
            if (Enhance(ref graphics, names)) display.Enhanced = graphics;
        }

        characters[host.Character] = NamesOf(his);
        host.Kept = new(true, true, NamesOf(names), EnbQuickSetup.TextOf(characters));
        if (now != options.Kept) options.Keep(now);
        Say("Modern is on. You can choose again with Quick Setup in the options, or type /original.");
    }

    private void PutOriginal(EnbNextOptions options)
    {
        var kept = host.Kept;
        var names = SetOf(kept.Set);
        var characters = EnbQuickSetup.Of(kept.Characters);
        bool isKnown = characters.Remove(host.Character, out string? its);
        var his = SetOf(its);
        // Never chosen here: the whole list, for him who asks. The other characters have what they chose themselves.
        var now = SwitchOff(options.Kept, item => IsForAll(item) ? kept.IsModern ? names.Contains(item.Name) : !item.IsOnAnyway : isKnown ? his.Contains(item.Name) : !kept.IsModern);
        if (client.OwnDisplay is { } display)
        {
            var graphics = display.Enhanced;
            if (!kept.IsModern) graphics = graphics with { Enabled = false, AnisotropicFiltering = false };
            else
            {
                if (names.Contains(Sharper)) graphics = graphics with { AnisotropicFiltering = false };
                if (names.Contains(Better)) graphics = graphics with { Enabled = false, Bloom = graphics.Bloom || names.Contains(Glow), Hdr = graphics.Hdr || names.Contains(Range), Supersampling = graphics.Supersampling || names.Contains(Double) };
            }

            if (graphics != display.Enhanced) display.Enhanced = graphics;
        }

        host.Kept = new(true, false, "", EnbQuickSetup.TextOf(characters));
        if (now != options.Kept) options.Keep(now);
        Say("The game is as it was. You can choose again with Quick Setup in the options, or type /modern.");
    }

    // Another character of his, or another client has chosen: this one gets his two, or gives them back.
    private void Follow(EnbNextOptions options)
    {
        var kept = _seen = host.Kept;
        var characters = EnbQuickSetup.Of(kept.Characters);
        bool isKnown = characters.TryGetValue(host.Character, out string? its);
        if (!kept.IsModern && !isKnown) return;
        var his = SetOf(its);
        var now = options.Kept;
        if (kept.IsModern)
        {
            if (!isKnown) now = SwitchOn(now, item => !IsForAll(item), his);
            NoteShared(SetOf(kept.Set), his);
            string noted = NamesOf(his);
            if (noted == its) return;
            characters[host.Character] = noted;
        }
        else
        {
            now = SwitchOff(now, item => !IsForAll(item) && his.Contains(item.Name));
            characters.Remove(host.Character);
        }

        host.Kept = _seen = kept with { Characters = EnbQuickSetup.TextOf(characters) };
        if (now != options.Kept) options.Keep(now);
    }

    private bool IsForAll(Item item) => item.Section is null || host.IsForAll(item.Section);

    // While a section is the same for all, what stands in it is in each character's file too: when each has his own again, he gives back what Modern had switched on for all.
    private void NoteShared(HashSet<string> names, HashSet<string> his)
    {
        foreach (var item in Items)
        {
            if (item.Section is null || !IsForAll(item)) continue;
            if (names.Contains(item.Name)) his.Add(item.Name);
            else his.Remove(item.Name);
        }
    }

    /// <summary>The player has just made that section the same for all: it is as this character had it, and so is what Modern had switched on of it.</summary>
    public void Share(string section)
    {
        var kept = host.Kept;
        if (!kept.IsModern || !EnbQuickSetup.Of(kept.Characters).TryGetValue(host.Character, out string? its)) return;
        var (names, his) = (SetOf(kept.Set), SetOf(its));
        foreach (var item in Items)
        {
            if (item.Section != section) continue;
            if (his.Contains(item.Name)) names.Add(item.Name);
            else names.Remove(item.Name);
        }

        host.Kept = kept with { Set = NamesOf(names) };
    }

    /// <summary>The session ends: a question that is open goes with its view.</summary>
    public void Leave() => (_asked, _wants, _question) = (Asks.Nothing, Asks.Nothing, null);
}
