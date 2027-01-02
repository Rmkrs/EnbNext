using System.Collections.Immutable;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Engine;

/// <summary>
/// Next Modern UI tooltips: the text an in-game tooltip asked for (EnbTooltipContent), laid out again in the Modern UI
/// style: the clear Modern UI font at a fixed size, a dark rounded panel with a thin rim, the first paragraph of a
/// longer tooltip as its title. A tooltip that carries a card (an item, a skill) is drawn as that card instead: icon,
/// title, sections and footer. It stands where the retail tooltip would (at the pointer, or above its gadget) and
/// follows the fixed tooltip position like the retail one. Text is drawn once per content and screen size; moving the
/// pointer only moves the panel.
/// </summary>
internal sealed partial class EnbModernTooltip
{
    // What the kept layout shows: a card, or else a text; compared in place against each request.
    private EnbTooltipCard? _card;
    private string? _text, _hint;
    private bool _laidOut;
    private EnbUiSize _viewport;
    private double _scale, _width, _height;
    private IReadOnlyList<EnbInterfaceTextElement> _lines = [];
    private EnbTextureImage? _background;
    // Next: an item card with equipped items to compare lays those cards out beside it.
    private EnbModernTooltip[]? _compare;


    /// <summary>What was laid out last: its size, its panel, and its lines from its top left corner.</summary>
    internal double Width => _width;
    internal double Height => _height;
    internal EnbTextureImage? Background => _background;
    internal IReadOnlyList<EnbInterfaceTextElement> Lines => _lines;

    /// <summary>Lays out the card, or else the text; what stands already is kept. False: there is nothing to show.</summary> <param name="hint">Stands under the text, in the grey of what is said beside; then the text has no title.</param>
    internal bool Lay(EnbTooltipCard? card, string text, EnbUiSize viewport, double scale, IEnbModernTextRenderer renderer, string? hint = null)
    {
        if (Holds(card, text, viewport, scale, hint)) return true;
        _laidOut = false;
        Share = 1;
        for (int i = 0; ; i++)
        {
            bool laidOut = card is not null ? LayoutCard(card, viewport, scale, renderer) : Layout(text, hint, viewport, scale, renderer);
            if (!laidOut) return false;
            if (card is { Compare.Length: > 0 }) AddCompared(card, viewport, scale);
            double over = Math.Max(_width / viewport.Width, _height / viewport.Height);
            if (i == 3 || over <= 1 || Factor * Share <= 1) break;
            Share = Math.Max(1 / Factor, Share * .99 / over);
        }

        Keep(card, text, viewport, scale, hint);
        return true;
    }

    /// <summary>How much larger than by itself the player wants it.</summary>
    internal double Factor
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            _laidOut = false;
        }
    } = 1;

    /// <summary>What of that it has: 1, or less when it would be larger than the screen, or than the window it is a part of.</summary>
    internal double Share
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            _laidOut = false;
        }
    } = 1;

    /// <summary>So many pixels of the screen it reaches below the tip of the pointer: it touches it, and no letter lies under it.</summary>
    internal const int Touch = 2;

    /// <summary>Where that goes: over its gadget, or at the pointer; always on the screen. At the pointer it stands as retail's (006ABE90, 00517C50), but for its lower edge, which there lies three of 480 lines below the tip, so that the pointer covers the first letters of
    /// the last line (a tiny nudge, still touching the pointer).</summary>
    internal EnbUiPoint PlaceFor(EnbUiPoint pointer, EnbUiRect? over, bool card, EnbUiSize viewport, double scale)
    {
        double u = Unit(viewport), x, y;
        if (over is { } gadget) (x, y) = (gadget.Center.X - _width / 2, gadget.Top - _height - 4 * u);
        else
        {
            double nudge = 3 * viewport.Height / 480 - Touch / scale, above = pointer.Y - _height + Touch / scale;
            (x, y) = EnbCurrentRetailTooltipLayout.Place(pointer.X, pointer.Y - nudge, _width, _height, viewport.Width, viewport.Height);
            // A tall card pushed back on the screen must not cover what it describes: it goes below the pointer.
            if (card && y > above + .001) y = pointer.Y + 24 * u;
        }
        return new(Math.Round(Math.Clamp(x, 0, Math.Max(0, viewport.Width - _width)) * scale) / scale, Math.Round(Math.Clamp(y, 0, Math.Max(0, viewport.Height - _height)) * scale) / scale);
    }

    private bool Holds(EnbTooltipCard? card, string? text, EnbUiSize viewport, double scale, string? hint = null)
        => _laidOut && viewport == _viewport && scale == _scale &&
           (card is not null ? EnbTooltipCard.SameContent(card, _card) : _card is null && text == _text && hint == _hint);

    private void Keep(EnbTooltipCard? card, string? text, EnbUiSize viewport, double scale, string? hint = null)
    {
        _card = card; (_text, _hint) = card is null ? (text, hint) : (null, null); _laidOut = true; _viewport = viewport; _scale = scale;
    }

    private double Unit(EnbUiSize viewport) => EnbOwnDesk.UnitOf(viewport, Factor) * Share;

    /// <summary>The compared cards to the right of the main one, each on its own panel, under one transparent backdrop.</summary>
    private void AddCompared(EnbTooltipCard card, EnbUiSize viewport, double scale)
    {
        double gap = Math.Round(6 * Unit(viewport)), x = _width, height = _height;
        var lines = new List<EnbInterfaceTextElement>();
        if (_background is { } main) lines.Add(new(main, new(0, 0, _width, _height)));
        lines.AddRange(_lines);
        _compare ??= [new(), new()];
        for (int i = 0; i < Math.Min(_compare.Length, card.Compare.Length); i++)
        {
            (_compare[i].Factor, _compare[i].Share) = (Factor, Share);
            if (_compare[i].CardLayout(card.Compare[i], viewport, scale) is not { } other) continue;
            x += gap;
            if (other.Background is { } panel) lines.Add(new(panel, new(x, 0, other.Width, other.Height)));
            foreach (var draw in other.Lines) lines.Add(new(draw.Texture, draw.Bounds with { X = draw.Bounds.X + x }) { Clip = draw.Clip is { } c ? c with { X = c.X + x } : null, Opacity = draw.Opacity, Brightness = draw.Brightness, Fill = draw.Fill });
            x += other.Width; height = Math.Max(height, other.Height);
        }
        _width = x; _height = height;
        _lines = lines;
        _background = EnbModernIcons.Fill(new(0, 0, 0), 0);
    }

    /// <summary>A card laid out on its own (the item catalogue's details): its text and pictures from its top left
    /// corner, its panel and its size; laid out again only when the card or the screen changes.</summary>
    internal (IReadOnlyList<EnbInterfaceTextElement> Lines, EnbTextureImage? Background, double Width, double Height)? CardLayout(EnbTooltipCard card, EnbUiSize viewport, double scale)
    {
        if (EnbModernText.Renderer is not { } renderer || scale <= 0) return null;
        if (!Holds(card, null, viewport, scale))
        {
            _laidOut = false;
            if (!LayoutCard(card, viewport, scale, renderer)) return null;
            Keep(card, null, viewport, scale);
        }
        return (_lines, _background, _width, _height);
    }

    // The line being wrapped (and a truncated text with its ellipsis), measured in place: a string is made only for a
    // finished line, not for every candidate word run.
    private char[] _line = new char[128];
    // The tooltip's text elements, kept from layout to layout: each line is laid out into the storage of the element
    // that shows it.
    private readonly EnbTextElements _textElements = new();
    private Span<char> Line(int length)
    {
        if (_line.Length < length) Array.Resize(ref _line, Math.Max(length, _line.Length * 2));
        return _line;
    }

    internal List<string> Wrap(IEnbModernTextRenderer renderer, ReadOnlySpan<char> text, float px, double scale, double width)
    {
        var lines = new List<string>();
        if (text.Contains('\r') || text.IndexOf("\\n", StringComparison.Ordinal) >= 0)
            text = text.ToString().Replace("\r", "", StringComparison.Ordinal).Replace("\\n", "\n", StringComparison.Ordinal);
        while (true)
        {
            int end = text.IndexOf('\n');
            var paragraph = end < 0 ? text : text[..end];
            // Words are separated by single spaces in the line, however many stood between them.
            int length = 0;
            while (paragraph.Length > 0)
            {
                int space = paragraph.IndexOf(' ');
                var word = space < 0 ? paragraph : paragraph[..space];
                paragraph = space < 0 ? default : paragraph[(space + 1)..];
                if (word.Length == 0) continue;
                int candidate = length == 0 ? word.Length : length + 1 + word.Length;
                var line = Line(candidate);
                if (length > 0) { line[length] = ' '; word.CopyTo(line[(length + 1)..]); }
                else word.CopyTo(line);
                if (length > 0 && renderer.Measure(line[..candidate], px) / scale > width)
                {
                    lines.Add(new string(line[..length]));
                    word.CopyTo(line);
                    length = word.Length;
                }
                else length = candidate;
            }
            lines.Add(length == 0 ? "" : new string(_line, 0, length));
            if (end < 0) break;
            text = text[(end + 1)..];
        }
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    private bool Layout(string text, string? hint, EnbUiSize viewport, double scale, IEnbModernTextRenderer renderer)
    {
        double u = Unit(viewport), size = 14 * u, pad = Math.Round(9 * u * scale) / scale, maxText = Math.Round(380 * u);
        float px = (float)(size * scale);
        _textElements.Begin();
        // Wrapped to the widest line that fits; the retail tooltip shows at most twenty lines.
        ReadOnlySpan<char> rest = text.Contains('\r') ? text.Replace("\r", "", StringComparison.Ordinal) : text;
        var lines = new List<string>();
        int titleLines = 0, paragraphs = 0;
        bool emptyTitle = false;
        while (true)
        {
            int end = rest.IndexOf('\n');
            var paragraph = end < 0 ? rest : rest[..end];
            var wrapped = Wrap(renderer, paragraph, px, scale, maxText);
            if (wrapped.Count == 0) lines.Add(""); else lines.AddRange(wrapped);
            if (paragraphs++ == 0) { titleLines = lines.Count; emptyTitle = paragraph.Trim().Length == 0; }
            if (end < 0) break;
            rest = rest[(end + 1)..];
        }
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        if (lines.Count > 20) lines.RemoveRange(20, lines.Count - 20);
        if (lines.Count == 0) return false;
        // A one-paragraph tooltip is all body text; a longer one has its first paragraph as the title.
        if (paragraphs < 2 || titleLines >= lines.Count || emptyTitle || hint is not null) titleLines = 0;
        int hinted = lines.Count;
        if (hint is not null) lines.AddRange(Wrap(renderer, hint, px, scale, maxText));
        double lineHeight = Math.Round(19 * u * scale) / scale, textWidth = 0;
        foreach (string line in lines) textWidth = Math.Max(textWidth, renderer.Measure(line, px) / scale);
        _width = Math.Ceiling((textWidth + pad * 2) * scale) / scale;
        _height = Math.Ceiling((lines.Count * lineHeight + pad * 2 - Math.Round(2 * u)) * scale) / scale;
        double padding = renderer.Padding(px) / scale, ink = renderer.InkCenterOffset("H", px) / scale;
        var draws = new List<EnbInterfaceTextElement>(lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Length == 0) continue;
            var color = i < titleLines ? new EnbRgb(1, .85f, .3f) : i >= hinted ? new EnbRgb(.62f, .67f, .78f) : new EnbRgb(.9f, .93f, 1);
            if (renderer.Render(_textElements.UpcomingText(), lines[i], px, color) is not { } texture) continue;
            double width = texture.Width / scale, height = texture.Height / scale;
            double centre = pad - Math.Round(u) + i * lineHeight + lineHeight / 2;
            draws.Add(_textElements.NextText(texture, new(Math.Round((pad - padding) * scale) / scale, Math.Round((centre - height / 2 - ink) * scale) / scale, width, height)));
        }
        _lines = draws;
        _background = EnbModernIcons.TooltipPanel((int)Math.Round(_width * scale), (int)Math.Round(_height * scale));
        return true;
    }

    /// <summary>A card: icon and title at the top, then each section (a thin rule, its heading, rows, text), then the footer.</summary>
    private bool LayoutCard(EnbTooltipCard card, EnbUiSize viewport, double scale, IEnbModernTextRenderer renderer)
    {
        double u = Unit(viewport), pad = Math.Round(11 * u), gap = Math.Round(6 * u), width = Math.Round(360 * u), inner = width - pad * 2;
        double line = Math.Round(18 * u), titleLine = Math.Round(21 * u), small = Math.Round(16 * u);
        float body = (float)(13 * u * scale), titlePx = (float)(16 * u * scale), headPx = (float)(12 * u * scale), footPx = (float)(12 * u * scale);
        var draws = new List<EnbInterfaceTextElement>();
        _textElements.Begin();
        double Snap(double v) => Math.Round(v * scale) / scale;
        // One line of text, its capitals centred on centreY; align 0 left, 2 right within [x, x + area].
        void Text(string text, float px, EnbRgb color, double x, double centreY, double area, int align = 0)
        {
            if (text.Length == 0) return;
            // Shortened with its ellipsis when it does not fit, in the text element's own storage.
            var storage = _textElements.UpcomingText();
            if (renderer.Render(storage, storage.Fit(renderer, text, px, area * scale), px, color) is not { } texture) return;
            double w = texture.Width / scale, h = texture.Height / scale, padding = renderer.Padding(px) / scale;
            double left = align == 2 ? x + area - (w - padding * 2) - padding : x - padding;
            draws.Add(_textElements.NextText(texture, new(Snap(left), Snap(centreY - h / 2 - renderer.InkCenterOffset("H", px) / scale), w, h)));
        }
        void Rule(double y) => draws.Add(new(EnbModernIcons.Fill(new(.45f, .55f, .85f), 70), new(pad, Snap(y), inner, Math.Max(1, Math.Round(scale)) / scale)));

        // The header: icon in its frame, title (up to two lines) and subtitle.
        double y = pad, icon = card.Icon is null && card.IconFrame is null ? 0 : Math.Round(42 * u);
        if (icon > 0)
        {
            if (card.IconFrame is { } frame) draws.Add(new(frame, new(pad, y, icon, icon)));
            if (card.Icon is { } picture) draws.Add(new(picture, new(Snap(pad + 2 * u), Snap(y + 3 * u), icon - 4 * u, icon - 6 * u)));
        }
        double tx = pad + (icon > 0 ? icon + gap + 2 * u : 0), tw = width - pad - tx;
        var titleLines = Wrap(renderer, card.Title, titlePx, scale, tw);
        if (titleLines.Count > 2) titleLines.RemoveRange(2, titleLines.Count - 2);
        double textBlock = titleLines.Count * titleLine + (card.Subtitle is { Length: > 0 } ? line : 0);
        double ty = y + Math.Max(0, (icon - textBlock) / 2);
        foreach (string title in titleLines) { Text(title, titlePx, card.TitleColor, tx, ty + titleLine / 2, tw); ty += titleLine; }
        if (card.Subtitle is { Length: > 0 } subtitle) Text(subtitle, body, card.SubtitleColor, tx, ty + line / 2, tw);
        y += Math.Max(icon, textBlock) + gap;

        // The sections.
        var muted = new EnbRgb(.76f, .8f, .9f);
        foreach (var section in card.Sections)
        {
            var textLines = section.Text is { Length: > 0 } sectionText ? Wrap(renderer, sectionText, body, scale, inner) : [];
            if (textLines.Count > 16) { textLines.RemoveRange(16, textLines.Count - 16); textLines[^1] = textLines[^1] + "..."; }
            if (section.Rows.Length == 0 && textLines.Count == 0 && section.Lines.Length == 0) continue;
            Rule(y); y += gap;
            if (section.Heading.Length > 0) { Text(section.Heading, headPx, new(.7f, .8f, 1), pad, y + small / 2, inner); y += small; }
            foreach (var row in section.Rows)
            {
                double labelWidth = inner * .58;
                Text(row.Label, body, muted, pad, y + line / 2, labelWidth - 4 * u);
                Text(row.Value, body, new(1, 1, 1), pad + labelWidth, y + line / 2, inner - labelWidth, 2);
                y += line;
            }
            foreach (string text in textLines) { Text(text, body, section.TextColor, pad, y + line / 2, inner); y += line; }
            double indent = Math.Round(12 * u);
            foreach (var entry in section.Lines)
            {
                double at = entry.Detail ? pad + indent : pad, room = entry.Detail ? inner - indent : inner;
                foreach (string text in Wrap(renderer, entry.Text, body, scale, room)) { Text(text, body, entry.Color, at, y + line / 2, room); y += line; }
            }
            y += Math.Round(gap / 2);
        }
        if (card.Footer is { Length: > 0 } footer)
        {
            Rule(y); y += gap;
            foreach (string text in Wrap(renderer, footer, footPx, scale, inner)) { Text(text, footPx, new(.62f, .67f, .78f), pad, y + small / 2, inner); y += small; }
        }
        _width = width;
        _height = Math.Ceiling((y + pad - Math.Round(gap / 2)) * scale) / scale;
        _lines = draws;
        _background = EnbModernIcons.TooltipPanel((int)Math.Round(_width * scale), (int)Math.Round(_height * scale));
        return true;
    }
}
