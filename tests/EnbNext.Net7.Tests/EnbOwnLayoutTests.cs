using System.Runtime.CompilerServices;
using EnbNext.Engine;
using EnbNext.Presentation;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>Edit mode moves and scales the parts of the interface. Each window of the Modern UI on the ported client names its part, or stands here with the reason why it has none: who makes a new one decides it, for without a part
/// nothing moves or scales it, and nobody would see that before he tries.</summary>
public sealed class EnbOwnLayoutTests(ITestOutputHelper output)
{
    private const string AtTheMouse = "stands at the mouse or at what it was opened from, for a moment", NoneToday = "no part of the layout is its own (EnbUiGroup), today as here: it is moved by its title";

    private static readonly (string Name, string Why)[] Without =
    [
        ("EnbOwnAbilities", AtTheMouse),
        ("EnbOwnAnalysing", NoneToday),
        ("EnbOwnArrow", "stands at the waypoint"),
        ("EnbOwnCatalogueWindow", NoneToday),
        ("EnbOwnChatDialog", NoneToday),
        ("EnbOwnChatReplies", AtTheMouse),
        ("EnbOwnChatWindow", "moves and sizes itself; the layout has its first place (EnbUiGroup.ModernChat)"),
        ("EnbOwnCircleChoice", AtTheMouse),
        ("EnbOwnDamageMeter", "takes its part itself, as it is drawn and dragged (EnbUiGroup.DamageMeter)"),
        ("EnbOwnDetails", NoneToday),
        ("EnbOwnFinder", NoneToday),
        ("EnbOwnFound", NoneToday),
        ("EnbOwnFriends", NoneToday),
        ("EnbOwnGalaxyMap", NoneToday),
        ("EnbOwnGuild", NoneToday),
        ("EnbOwnGuildQuestion", "a question in the middle of the screen, until it is answered"),
        ("EnbOwnGuildTexts", NoneToday),
        ("EnbOwnHowMany", "a question in the middle of the screen, until it is answered"),
        ("EnbOwnItemDrag", AtTheMouse),
        ("EnbOwnJobs", NoneToday),
        ("EnbOwnLayoutEditor", "Edit mode itself"),
        ("EnbOwnLocal", NoneToday),
        ("EnbOwnLog", NoneToday),
        ("EnbOwnLoot", NoneToday),
        ("EnbOwnMaking", NoneToday),
        ("EnbOwnMarkerDialog", NoneToday),
        ("EnbOwnMenu", AtTheMouse),
        ("EnbOwnMissionTracker", "no part of the layout is its own, today as here: it is dragged where the player wants it"),
        ("EnbOwnMultiboxMenu", AtTheMouse),
        ("EnbOwnMusicWindow", NoneToday),
        ("EnbOwnMyCharacters", "no part of the layout is its own, today as here: it is dragged where the player wants it"),
        ("EnbOwnNet", NoneToday),
        ("EnbOwnOptions", NoneToday),
        ("EnbOwnQuestion", "a question in the middle of the screen, until it is answered"),
        ("EnbOwnQuit", "the way out of the game, in the middle of the screen until it is answered"),
        ("EnbOwnRefining", NoneToday),
        ("EnbOwnRescue", NoneToday),
        ("EnbOwnSectorMap", NoneToday),
        ("EnbOwnShortcutDrag", AtTheMouse),
        ("EnbOwnStationMap", NoneToday),
        ("EnbOwnTalk", NoneToday),
        ("EnbOwnTooltip", "the place of the fixed tooltips is the part (EnbUiGroup.Tooltip), the others stand at the mouse"),
        ("EnbOwnTrade", NoneToday),
        ("EnbOwnVault", NoneToday),
        ("EnbOwnVendor", NoneToday),
        ("EnbOwnWebPage", NoneToday),
        ("EnbOwnWiki", NoneToday),
        ("EnbOwnDatabase", NoneToday),
    ];

    private static IEnumerable<Type> Windows => typeof(EnbOwnWindow).Assembly.GetTypes().Where(static t => !t.IsAbstract && t.IsSubclassOf(typeof(EnbOwnWindow)));

    [Fact]
    public void EachWindowHasItsPartOfTheLayout()
    {
        // The bars and frames that always stand on the screen say it as they are laid out (EnbOwnHud.Part, abstract: none can forget it).
        var parts = Windows.Where(static t => !t.IsSubclassOf(typeof(EnbOwnHud))).ToDictionary(static t => t.Name, static t => ((EnbOwnWindow)RuntimeHelpers.GetUninitializedObject(t)).AsAWhole);
        output.WriteLine(string.Join('\n', parts.Select(static p => p.Key + " " + p.Value)));
        Assert.True(parts.Count > 20, parts.Count.ToString());
        string unnamed = string.Join(", ", parts.Where(p => p.Value == EnbUiGroup.None && !Without.Any(w => w.Name == p.Key)).Select(static p => p.Key).Order(StringComparer.Ordinal));
        Assert.True(unnamed.Length == 0, "Edit mode does not reach: " + unnamed);
        string idle = string.Join(", ", Without.Select(static w => w.Name).Where(n => !parts.TryGetValue(n, out var part) || part != EnbUiGroup.None));
        Assert.True(idle.Length == 0, "named here without need: " + idle);
        // Two windows of one part would lie over each other in Edit mode.
        Assert.Empty(parts.Values.Where(static p => p != EnbUiGroup.None).GroupBy(static p => p).Where(static g => g.Count() > 1).Select(static g => g.Key));
    }
}
