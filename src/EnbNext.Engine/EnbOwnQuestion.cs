using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: whatever the client asks (<see cref="EnbQuestionWindow"/>: an invitation, whether something is thrown away, what the server says, whether to quit) in one window of the Modern UI in the middle of the screen. The client's stays open behind it, unseen: it has the words of
/// dialogbox.ini, the next questions that wait, and the answer for whoever asked. The question of a vendor stands in his own window, those about a guild have theirs (<see cref="EnbOwnGuildQuestion"/>).</summary>
internal sealed partial class EnbOwnQuestion(EnbOwnDesk desk, Func<EnbQuestionWindow?> shown, Func<bool> leads) : EnbOwnPage(desk)
{
    /// <summary>Its places: an answer, and everything else, on the screen too.</summary>
    internal const int Answer = 1, Behind = 2;
    private static ReadOnlySpan<byte> OfTheVendor => "BUY_CONFIRMATION"u8;
    private static ReadOnlySpan<byte> ThrowAway => "UI_TRANSACTION_DUMP_ITEM"u8;

    private readonly List<string> _lines = [];
    private int _seen;
    private EnbUiRect _area;
    private readonly List<EnbUiRect> _over = [];

    /// <summary>That of the view that is shown.</summary>
    public EnbOwnQuestion(EnbOwnDesk desk, EnbSClient client) : this(desk, () => client.ShownQuestion, client.IsGroupLeader) { }

    public override string Name => "Question";
    protected override bool HasSettings => false;
    protected internal override int Layer => OverAll;
    internal EnbQuestionWindow? Theirs => shown() is { Open7C: true } question && !question.Name18C.SequenceEqual(OfTheVendor) && !question.Name18C.StartsWith("GUILD_"u8) ? question : null;

    // That question, and no other one: the client's window is the same for all, and nobody has said yes to the next.
    private object Which
    {
        get
        {
            if (_which == (Theirs?.Changes ?? 0)) return _one;
            _which = Theirs?.Changes ?? 0;
            return _one = new();
        }
    }
    private object _one = new();
    private int _which;

    protected override object? About => Which;
    protected override bool Stands => Theirs is not null;
    protected override void CloseTheirs() { }
    protected override bool ClosesWithEscape => false;
    public override bool Replaces(nuint window) => Theirs?.Key == window;

    protected override bool HasChanged()
    {
        int changes = Theirs?.Changes ?? 0;
        if (changes == _seen) return false;
        _seen = changes;
        _over.Clear();
        return true;
    }

    internal override void Draw()
    {
        base.Draw();
        if (Theirs is { HasPage: true }) Desk.ShowPage(this, EnbQuestionWindow.Page, _area, _over);
    }

    protected override void Closed()
    {
        base.Closed();
        _over.Clear();
    }

    // ---- what it says

    private static string WordsOf(EnbDynamicObject? line) => line?.RenderObject08 is EnbInterfaceTextElementRenderObj text ? Encoding.Latin1.GetString(text.Text.Text).TrimEnd('\0').Trim() : "";

    [GeneratedRegex("<(br|p|/p|/tr|/div)[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Ends();
    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();
    [GeneratedRegex(" *\n *")]
    private static partial Regex Beside();

    /// <summary>A page of the browser as plain words: its lines, without what it looks like there.</summary>
    internal static string WordsOfPage(string page) => Beside().Replace(WebUtility.HtmlDecode(Tags().Replace(Ends().Replace(page.ReplaceLineEndings(" "), "\n"), "")), "\n").Trim();

    /// <summary>The lines of the client's as one text, an empty one between two begins a paragraph.</summary>
    internal string Asks
    {
        get
        {
            if (Theirs is not { } question) return "";
            if (question.PageWords is { } page) return WordsOfPage(page);
            if (question.Nexts is { } own) return own.Words;
            var all = new StringBuilder();
            bool gap = false;
            for (int i = 0; i < EnbQuestionWindow.MostLines; i++)
            {
                if (question.Line(i) is not { } line) continue;
                string words = WordsOf(line);
                if (words.Length == 0)
                {
                    gap = true;
                    continue;
                }
                if (all.Length > 0) all.Append(gap ? '\n' : ' ');
                all.Append(words);
                gap = false;
            }
            return all.ToString();
        }
    }

    private string TitleOf(EnbQuestionWindow question)
    {
        if (question.Nexts is { } own) return own.Title;
        var name = question.Name18C;
        if (name.SequenceEqual("GROUP_INVITE"u8)) return "Group invitation";
        if (name.StartsWith("GROUP_"u8)) return leads() ? "Disband group" : "Leave group";
        // What is thrown away.
        return name.SequenceEqual(ThrowAway) && Desk.InTransaction(2) is { } window && window.Items.Items54.FindItem(window.TransactionC4!.FromSlot, false) is { } item ? Encoding.Latin1.GetString(item.Name14.Span) : "";
    }

    // ---- how it looks

    protected override void Build()
    {
        if (Theirs is not { } question) return;
        double u = Unit, text = Letters, gap = Gap, pad = 12 * u, head = Head, line = Math.Round(20 * u), high = Math.Round(28 * u), width = 0, height = 0;
        string title = TitleOf(question), asks = Asks;
        // A long one is wider, so that it is not higher than the screen.
        foreach (int wide in (ReadOnlySpan<int>)[420, 640, 900])
        {
            width = Math.Round(wide * u);
            Wrap(asks, width - pad * 2, text, _lines);
            height = pad * 2 + (title.Length > 0 ? head + gap : 0) + _lines.Count * line + gap * 3 + high;
            if (height <= Desk.Size.Height * .8) break;
        }
        // The page itself, in the browser: its letters are larger than these, and it may have pictures. What is too much it scrolls.
        bool page = question.HasPage;
        double pageHigh = 0;
        if (page)
        {
            width = Math.Min(Math.Max(width, Math.Round(640 * u)), Desk.Size.Width);
            double most = Math.Floor(Desk.Size.Height * .7);
            pageHigh = Math.Min(most, Math.Max(Math.Round(200 * u), _lines.Count * line * 2));
            height = pad * 2 + pageHigh + gap * 3 + high;
        }
        double room = width - pad * 2;
        Bounds = new(Snap((Desk.Size.Width - width) / 2), Snap(Math.Max(0, (Desk.Size.Height - height) * .4)), width, height);
        // Nothing behind it can be pressed before it is answered.
        Place(Behind, 0, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        Frame(EnbOwnFrameKind.Window, Bounds, Behind, 1);
        double x = Bounds.X + pad, y = Bounds.Y + pad;
        if (title.Length > 0)
        {
            Text(Cut(title, room, 16 * u), new(x, y, room, head), Title, 16 * u);
            y += head + gap;
        }
        if (page)
        {
            _area = new(x, y, room, pageHigh);
            Picture(EnbModernIcons.Fill(new(0, 0, 0), 150), _area);
        }
        else for (int i = 0; i < _lines.Count; i++) Text(_lines[i], new(x, y + i * line, room, line), Plain, text);
        double right = Bounds.Right - pad;
        y = Bounds.Bottom - pad - high;
        for (int i = question.AnswerCountAC - 1; i >= 0; i--)
        {
            string words = WordsOf(question.AnswerText(i));
            if (words.Length == 0) words = question.AnswerCountAC == 1 ? "OK" : i == 0 ? "Yes" : "No";
            double wide = Math.Max(Math.Round(90 * u), Math.Ceiling(Measure(words, text) + 32 * u));
            right -= wide;
            Button(Answer, i, words, new(right, y, wide, high), text, "");
            right -= gap * 2;
        }
    }

    // ---- what a click and a key do

    protected override void Click(int part, int index, bool right)
    {
        if (part == Answer && Theirs is { } question && index < question.AnswerCountAC) question.OnAction(index + 1);
    }

    /// <summary>The keys of dialogbox.ini, as the client's window has them. Escape, when it is none of them, gives the only answer there is, and closes nothing that lies behind. Whether something is thrown away: then it is a no, for in the original
    /// Escape closes the hold, and the question goes with it.</summary>
    protected internal override bool Key(in EnbInputEvent e)
    {
        if (Theirs is not { } question) return false;
        int answer = question.AnswerOf(in e);
        bool leaves = e.Key == EnbInventoryKeys.Escape && (e.Flags & 0x700) == 0;
        if (answer == 0 && !leaves) return false;
        if (answer == 0 && (question.AnswerCountAC == 1 || question.Name18C.SequenceEqual(ThrowAway))) answer = 1;
        if (answer != 0) question.OnAction(answer);
        return true;
    }
}
