using System.Collections.Immutable;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Net7.Tests;

public sealed class EnbTooltipCardContentTests
{
    private static readonly EnbTextureImage Icon = EnbTextureImage.CreateRuntimeArgb8(2, 2, [new(1, 2, 3, 4), new(5, 6, 7, 8), new(9, 10, 11, 12), new(13, 14, 15, 16)]);
    private static readonly EnbTextureImage Frame = EnbTextureImage.CreateRuntimeArgb8(2, 2, [new(16, 15, 14, 13), new(12, 11, 10, 9), new(8, 7, 6, 5), new(4, 3, 2, 1)]);

    // Built afresh each call, as a hovered item's owner builds its card again for each request.
    private static EnbTooltipCard Card(string title = "Beam") => new(title)
    {
        Subtitle = "Level 3",
        Icon = Icon,
        IconFrame = Frame,
        Footer = "Price 10",
        Sections =
        [
            new("Stats") { Rows = [new("Damage", "12"), new("Range", "3000")], Text = "Fires", Lines = [new("Bonus", new(1, 0, 0)), new("why", new(1, 1, 1), true)] },
        ],
        Compare = [new("Equipped") { Subtitle = "Slot 1" }],
    };

    [Fact]
    public void EqualCardsBuiltSeparatelyAreTheSameContent()
    {
        Assert.True(EnbTooltipCard.SameContent(Card(), Card()));
        Assert.True(EnbTooltipCard.SameContent(null, null));
        Assert.False(EnbTooltipCard.SameContent(Card(), null));
    }

    [Fact]
    public void EveryShownPartChangesTheContent()
    {
        var card = Card();
        var section = card.Sections[0];
        EnbTooltipCard[] changed =
        [
            Card("Missile"),
            card with { TitleColor = new(0, 0, 1) },
            card with { Subtitle = "Level 4" },
            card with { SubtitleColor = new(1, 0, 0) },
            card with { Footer = null },
            card with { Icon = Frame },
            card with { IconFrame = Icon },
            card with { IconFrame = null },
            card with { Sections = [] },
            card with { Sections = [section with { Heading = "Other" }] },
            card with { Sections = [section with { Text = "Hits" }] },
            card with { Sections = [section with { TextColor = new(0, 0, 0) }] },
            card with { Sections = [section with { Rows = [new("Damage", "13"), new("Range", "3000")] }] },
            card with { Sections = [section with { Lines = [new("Bonus", new(0, 1, 0)), new("why", new(1, 1, 1), true)] }] },
            card with { Sections = [section with { Lines = [new("Bonus", new(1, 0, 0)), new("why", new(1, 1, 1))] }] },
            card with { Compare = [] },
            card with { Compare = [new("Equipped") { Subtitle = "Slot 2" }] },
        ];
        foreach (var other in changed)
        {
            Assert.False(EnbTooltipCard.SameContent(Card(), other));
            Assert.False(EnbTooltipCard.SameContent(other, Card()));
        }
    }
}
