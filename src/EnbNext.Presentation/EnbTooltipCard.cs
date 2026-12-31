using System.Collections.Immutable;
using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Presentation;

/// <summary>
/// Next Modern UI rich tooltip: what a hovered thing is, laid out as a small card instead of lines of text: an icon,
/// a title and subtitle, then sections of label/value rows or text, and a footer. The owner of the hovered thing
/// builds it from the same data its details window shows (an item's examination, a skill's details).
/// </summary>
public sealed record EnbTooltipCard(string Title)
{
    public EnbRgb TitleColor { get; init; } = new(1, 1, 1);
    public string? Subtitle { get; init; }
    public EnbRgb SubtitleColor { get; init; } = new(.55f, 1, .55f);
    public EnbTextureImage? Icon { get; init; }
    public EnbTextureImage? IconFrame { get; init; }
    public ImmutableArray<EnbTooltipCardSection> Sections { get; init; } = [];
    public string? Footer { get; init; }
    /// <summary>Next: the equipped items this one would replace, shown as cards beside it.</summary>
    public ImmutableArray<EnbTooltipCard> Compare { get; init; } = [];

    /// <summary>Whether two cards show the same thing (every word, colour, picture and compared card), so a layout
    /// can be kept while an equal card is asked for again. Compared in place; nothing is built to compare.</summary>
    public static bool SameContent(EnbTooltipCard? a, EnbTooltipCard? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;
        if (a.Title != b.Title || a.TitleColor != b.TitleColor || a.Subtitle != b.Subtitle || a.SubtitleColor != b.SubtitleColor ||
            a.Footer != b.Footer || !Equals(a.Icon, b.Icon) || !Equals(a.IconFrame, b.IconFrame) ||
            a.Sections.Length != b.Sections.Length || a.Compare.Length != b.Compare.Length) return false;
        for (int i = 0; i < a.Sections.Length; i++)
        {
            var s = a.Sections[i]; var t = b.Sections[i];
            if (ReferenceEquals(s, t)) continue;
            if (s.Heading != t.Heading || s.Text != t.Text || s.TextColor != t.TextColor ||
                !s.Rows.AsSpan().SequenceEqual(t.Rows.AsSpan()) || !s.Lines.AsSpan().SequenceEqual(t.Lines.AsSpan())) return false;
        }
        for (int i = 0; i < a.Compare.Length; i++)
            if (!SameContent(a.Compare[i], b.Compare[i])) return false;
        return true;
    }
}

/// <summary>One part of a tooltip card: a heading (may be empty), label/value rows, wrapped text and coloured lines.</summary>
public sealed record EnbTooltipCardSection(string Heading)
{
    public ImmutableArray<EnbTooltipCardRow> Rows { get; init; } = [];
    public string? Text { get; init; }
    public EnbRgb TextColor { get; init; } = new(.9f, .93f, 1);
    public ImmutableArray<EnbTooltipCardLine> Lines { get; init; } = [];
}

/// <summary>A wrapped line of its own colour; a detail line explains the line above it, indented.</summary>
public readonly record struct EnbTooltipCardLine(string Text, EnbRgb Color, bool Detail = false);

public readonly record struct EnbTooltipCardRow(string Label, string Value);
