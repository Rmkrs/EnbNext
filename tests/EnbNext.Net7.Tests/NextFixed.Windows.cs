using System.Globalization;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.Rendering;
using Rect = EnbNext.Presentation.EnbUiRect;

namespace EnbNext.Net7.Tests;

// The windows of Next's own, as lines: what each is laid out of, in the order in which it is drawn, the places the mouse finds, what is said about them, and the card of the one under it.
internal static partial class NextFixed
{
    public static void Window(string what, params IEnumerable<EnbOwnWindow> windows)
    {
        List<object?> lines = [];
        foreach (var window in windows)
        {
            lines.Add(new Line($"{window.GetType().Name} {(window.IsOpen ? At(window.Bounds) : "closed")}"));
            if (!window.IsOpen) continue;
            foreach (object element in window.Elements) lines.Add(Element(element));
            foreach (var hit in window.Hits) lines.Add(new Line($"place {hit.Part}/{hit.Index} {At(hit.Bounds)} {hit.Group}{(hit.Tip is { } tip ? " " + Say(tip, 0) : "")}"));
            if (window.Hover.Part == EnbOwnWindow.Nothing) continue;
            lines.Add(new Line($"mouse on {window.Hover.Part}/{window.Hover.Index}{(window.Tip is { } about ? " " + Say(about, 0) : "")}"));
            if (window.CardNow is { } card) lines.AddRange(Card(card));
        }

        Shown(what, lines);
    }

    /// <summary>A card, line by line.</summary>
    public static IEnumerable<object?> Card(EnbTooltipCard card)
    {
        yield return new Line($"card {Say(card.Title, 0)} {Colour(card.TitleColor)}, {Say(card.Subtitle, 0)} {Colour(card.SubtitleColor)}, {Say(card.Footer, 0)}{(card.Icon is null ? "" : ", with its picture")}{(card.IconFrame is null ? "" : " in a frame")}");
        foreach (var s in card.Sections)
        {
            yield return new Line($"  [{Say(s.Heading, 0)}] {Say(s.Text, 0)} {Colour(s.TextColor)}");
            if (!s.Rows.IsDefault) foreach (var row in s.Rows) yield return new Line($"    {Say(row.Label, 0)}: {Say(row.Value, 0)}");
            if (!s.Lines.IsDefault) foreach (var line in s.Lines) yield return new Line($"    {Say(line.Text, 0)} {Colour(line.Color)}{(line.Detail ? " small" : "")}");
        }

        foreach (var beside in card.Compare) foreach (object? line in Card(beside)) yield return line;
    }

    private static object? Element(object element) => element switch
    {
        EnbOwnFrame f => new Line($"frame {f.Kind} {At(f.Bounds)}{(f.Shines ? " lit" : "")}{(f.Unit == 1 ? "" : " by " + Number(f.Unit))}"),
        EnbOwnModel m => new Line($"model {At(m.Design)} at {At(m.Bounds)}{(m.Lit ? " lit" : "")}{(m.Runs ? " runs" : "")}{(m.Colour is { } c ? $" colour {Number(c.X)} {Number(c.Y)} {Number(c.Z)}" : "")}{(m.Filled is { } part ? " filled " + Number(part) : "")}{(m.Range is { } r ? $" range {r.Picture} {Number(r.Angle)}" : "")}"),
        EnbOwnView v => new Line($"scene {At(v.Bounds)} {Number(v.Polygons)}{(v.Scene is null ? " empty" : "")}"),
        EnbOwnIcon i => new Line($"icon {Say(i.Texture?.Name.ToString(), 0)} {At(i.Bounds)}{Look(i.Fill, i.Opacity, i.Brightness, i.Clip)}"),
        EnbOwnLine l => new Line($"line {string.Join(' ', l.Corners.Select(static p => Number(p.X) + "," + Number(p.Y)))} in {At(l.Clip)} {(l.Fill is { } fill ? Say(fill, 0) : "none")}"),
        EnbInterfaceTextElement t => new Line($"{Say(t.Texture, 0)} {At(t.Bounds)}{Look(t.Fill, t.Opacity, t.Brightness, t.Clip)}{(t.VerticalScale == 1 ? "" : " high " + Number(t.VerticalScale))}{(t.Highlight is { } h ? " over it " + Say(h, 0) : "")}"),
        _ => new Line(element.GetType().Name),
    };

    private static string Look(EnbRgb? fill, float opacity, float brightness, Rect? clip) => $"{(fill is { } f ? " " + Colour(f) : "")}{(opacity == 1 ? "" : " opacity " + Number(opacity))}{(brightness == 1 ? "" : " light " + Number(brightness))}{(clip is { } c ? " in " + At(c) : "")}";
    private static string At(Rect r) => $"{Number(r.X)},{Number(r.Y)} {Number(r.Width)}x{Number(r.Height)}";
    private static string Colour(EnbRgb? c) => c is { } v ? string.Create(CultureInfo.InvariantCulture, $"#{(int)MathF.Round(v.R * 255):X2}{(int)MathF.Round(v.G * 255):X2}{(int)MathF.Round(v.B * 255):X2}") : "no colour";

    /// <summary>A line as it is.</summary>
    private readonly record struct Line(string Text);
}
