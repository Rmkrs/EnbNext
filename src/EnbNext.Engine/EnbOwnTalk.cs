using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the talks of the Modern UI on the ported client: with somebody in space or in a station, and with who asks what can be done for a ship that is out of order.</summary>
internal sealed class EnbOwnTalks
{
    /// <summary>How large the text of a talk can be; the second one is the usual.</summary>
    private static readonly double[] s_sizes = [1, 1.15, 1.3, 1.5];

    internal readonly EnbOwnTalk Talk;
    internal readonly EnbOwnRescue Rescue;
    internal readonly EnbOwnVendor Vendor;

    public EnbOwnTalks(EnbOwnDesk desk, EnbSClient client) : this(desk, () => client.CurrentTalk1298 as EnbTalkWindow, () => client.RescueDialog) { }

    internal EnbOwnTalks(EnbOwnDesk desk, Func<EnbTalkWindow?> talk, Func<EnbAvatarDialog?> rescue)
    {
        Talk = new(desk, this, talk);
        Rescue = new(desk, this, rescue);
        Vendor = new(desk, () => talk() is { IsVendorOpen: true } window ? window.Vendor15C : null, () => talk() is { } window ? System.Text.Encoding.Latin1.GetString(window.NameNow).Trim() : "");
    }

    /// <summary>How large the text is; an option of the player's.</summary>
    public double TextSize
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Talk.Changed();
            Rescue.Changed();
        }
    } = s_sizes[1];

    /// <summary>The player has chosen another size in the menu: the options keep it.</summary>
    public Action<double>? TextSizeChosen;

    /// <summary>The hold beside the vendor: a click there says what is to be sold, and it has a red edge.</summary>
    internal void Serve(EnbOwnInventory hold) => (hold.ToSell, hold.ChosenToSell) = (() => Vendor.ToSell, Vendor.ChooseToSell);

    internal void Follow()
    {
        Talk.Follow();
        Rescue.Follow();
        Vendor.Follow();
    }

    internal void Leave()
    {
        Talk.Leave();
        Rescue.Leave();
        Vendor.Leave();
    }

    /// <summary>The menu of the right button.</summary>
    internal IReadOnlyList<EnbModernMenuItem> Entries()
    {
        int now = Math.Max(0, Array.FindLastIndex(s_sizes, s => s <= TextSize + 1e-6));
        void Choose(int to)
        {
            TextSize = s_sizes[to];
            TextSizeChosen?.Invoke(TextSize);
        }

        return
        [
            EnbModernMenuItem.Heading("Text size " + Math.Round(s_sizes[now] * 100).ToString(CultureInfo.InvariantCulture) + "%"),
            new("Larger text", () => Choose(now + 1), Enabled: now < s_sizes.Length - 1),
            new("Smaller text", () => Choose(now - 1), Enabled: now > 0),
            new("Default size", () => Choose(1), Enabled: now != 1),
        ];
    }
}

/// <summary>What the windows of a talk have in common: who speaks, his face, what he says, the answers in full, a few buttons. The client's window stays open behind it: it has the pages and the answers, and sends what is chosen.</summary>
internal abstract unsafe class EnbOwnDialogue(EnbOwnDesk desk, EnbOwnTalks all) : EnbOwnPage(desk)
{
    /// <summary>Its places: an answer, by its number; a button, by its id in the client's window.</summary>
    internal const int Reply = 1, Press = 2;

    private static readonly EnbRgb s_reply = new(.55f, .82f, 1), s_number = new(.6f, .66f, .78f);

    // What it shows, read when it is laid out.
    protected readonly StringBuilder Said = new();
    protected readonly List<string> Replies = [];
    protected readonly List<(int Id, string Label)> Buttons = [];
    protected string Speaker = "";
    /// <summary>The title.</summary>
    internal string Named => Speaker;
    private readonly List<string> _speech = [];
    private readonly List<List<string>> _wrapped = [];
    private object _about = new();

    /// <summary>Both stand at the same place, where the player left the last one.</summary>
    public override string Name => "Talk";

    /// <summary>The picture of who speaks; none while nobody is there.</summary>
    protected abstract EnbAvatarPip? Face { get; }

    /// <summary>What is said now into <see cref="Said"/>, <see cref="Replies"/>, <see cref="Buttons"/> and <see cref="Speaker"/>.</summary>
    protected abstract void Read();

    /// <summary>As the cross and Escape of the client's window, which closes when it wants to.</summary>
    protected abstract void Exit();

    protected override void CloseTheirs() => Exit();
    internal void Changed() => Dirty();

    /// <summary>Something else is said: what was pressed before is not what stands there now.</summary>
    protected void SomethingElse() => _about = new();
    protected override object? About => _about;

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (e.Key != EnbInventoryKeys.Escape || (e.Flags & 0x700) != 0) return base.Key(in e);
        Exit();
        return true;
    }

    // The lines the client has, as one text: an empty line begins a paragraph.
    protected void Say(EnbTextWrap lines, int first, int count)
    {
        for (int i = Math.Max(0, first); i < Math.Min(lines.LineCount, first + count); i++)
        {
            string line = EnbStationDialogueText.Display(Encoding.Latin1.GetString(EnbGadget.TextOf(lines.Line(i)))).Trim();
            if (Said.Length > 0 && Said[^1] != '\n') Said.Append(line.Length == 0 ? '\n' : ' ');
            Said.Append(line);
        }
    }

    // ---- how it looks

    protected override void Build()
    {
        Said.Clear();
        Replies.Clear();
        Buttons.Clear();
        Speaker = "";
        Read();
        double u = Unit, k = Math.Clamp(all.TextSize, 1, 2), pad = Math.Round(14 * u), gap = Math.Round(10 * u), text = 14 * u * k, title = 17 * u * k;
        double line = Math.Round(20 * u * k), head = Math.Round(28 * u * k), button = Math.Round(30 * u * k), close = Math.Round(22 * u);
        // With larger letters it is wider, up to the screen, so that a page has about as many lines.
        double width = Math.Round(Math.Min(640 * u * k, Math.Max(640 * u, Desk.Size.Width - 2 * pad)));
        var face = Face;
        double faceWidth = face is null ? 0 : Math.Round(136 * u), faceHeight = face is null ? 0 : Math.Round(164 * u), column = width - pad * 2 - (face is null ? 0 : faceWidth + gap);
        Wrap(Said.ToString(), column, text, _speech);
        int shown = 0;
        double replies = 0;
        for (int i = 0; i < Replies.Count; i++)
        {
            if (_wrapped.Count == i) _wrapped.Add([]);
            Wrap(Replies[i], column - 30 * u, text, _wrapped[i]);
            if (_wrapped[i].Count == 0) continue;
            shown++;
            replies += _wrapped[i].Count * line + 8 * u;
        }
        if (shown > 0) replies += gap;
        double content = Math.Max(faceHeight, _speech.Count * line + replies), height = pad + head + gap + content + (Buttons.Count > 0 ? gap + button : 0) + pad;
        var at = PlaceAt(width, height, (Desk.Size.Width - width) / 2, Math.Max(0, Desk.Size.Height * .1));
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        Text(Cut(Speaker, width - pad * 2 - close - GearRoom(close) - gap, title), new(x, y, width - pad * 2 - close - GearRoom(close) - gap, head), Title, title);
        Cross(new(at.X + width - pad - close, y + (head - close) / 2, close, close));
        y += head + gap;
        if (face is not null)
        {
            var box = new EnbUiRect(x, y, faceWidth, faceHeight);
            Frame(EnbOwnFrameKind.Info, box);
            var inner = Inset(box, 3 * u);
            face.Fit((float)inner.Width, (float)inner.Height);
            SceneView(face.Scene0C!, face.Camera08!, inner, EnbOwnView.FullDetail);
            x += faceWidth + gap;
        }
        for (int i = 0; i < _speech.Count; i++) Text(_speech[i], new(x, y + i * line, column, line), new(.92f, .94f, 1), text);
        y += _speech.Count * line;
        if (shown > 0) y += gap;
        Span<char> number = stackalloc char[4];
        for (int i = 0, n = 0; i < Replies.Count; i++)
        {
            var words = _wrapped[i];
            if (words.Count == 0) continue;
            double high = words.Count * line + 4 * u;
            var row = new EnbUiRect(x - 4 * u, y, column + 8 * u, high);
            Place(Reply, i, row);
            Light(Reply, i, row);
            (++n).TryFormat(number, out int length, default, CultureInfo.InvariantCulture);
            number[length++] = '.';
            Text(number[..length], new(x, y + 2 * u, 24 * u, line), s_number, text);
            for (int w = 0; w < words.Count; w++) Text(words[w], new(x + 26 * u, y + 2 * u + w * line, column - 26 * u, line), Hover == (Reply, i) ? Hot : s_reply, text);
            y += high + 4 * u;
        }
        double right = at.X + width - pad;
        foreach (var (id, label) in Buttons)
        {
            double wide = Math.Round(Math.Max(96 * u, Measure(label, text) + 28 * u));
            right -= wide;
            Button(Press, id, label, new(right, at.Y + height - pad - button, wide, button), text, "");
            right -= gap;
        }
    }

    // ---- what a click does

    // The right button has the menu, wherever on the window; and the cross asks the client's window, which closes when the server says so.
    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (part is ScrollThumb or ScrollTrack || part != CloseButton && !PressedRight) return false;
        for (int i = Hits.Count - 1; i >= 0; i--)
        {
            if (!Hits[i].Bounds.Contains(at)) continue;
            if ((Hits[i].Part, Hits[i].Index) != (part, index)) break;
            if (PressedRight) Desk.Menu.Show("talk/menu", "Dialogue", all.Entries(), at);
            else Exit();
            break;
        }
        return true;
    }
}

/// <summary>The talk with somebody in space or in a station, over <see cref="EnbTalkWindow"/>.</summary>
internal sealed unsafe class EnbOwnTalk(EnbOwnDesk desk, EnbOwnTalks all, Func<EnbTalkWindow?> find) : EnbOwnDialogue(desk, all)
{
    private readonly record struct State(EnbTalkWindow? Window, int Changes, int Answers, int Buttons, EnbRenderObjClass? Face);
    private State _state;

    private EnbTalkWindow? Theirs => find() is { Open7C: true } window ? window : null;

    protected override bool Stands => Theirs is not null;
    public override bool Replaces(nuint window) => Theirs?.Key == window;
    protected override EnbAvatarPip? Face => (_inStation ?? Theirs?.Picture) is { Shown30: not null, IsAlone: true } picture ? picture : null;
    protected override void Exit() => Act(EnbTalkWindow.ExitId);

    // In a station the client's window has no picture. Next's shows one there too when the server names somebody and the client knows how he looks, as it always did.
    private EnbAvatarPip? _inStation;
    private uint _named;

    private void StepInStation(EnbTalkWindow? window)
    {
        var client = window is null or EnbSpaceTalkWindow ? null : window.Client40?.GetSClient();
        uint named = client is null ? 0 : EnbAvatarPip.Wanted(client);
        if (named == 0 || named != _named) LetFaceGo();
        if (named == 0) return;
        if (_inStation is null)
        {
            if (client!.TakeAvatar(named) is not { } person) return;
            (_inStation, _named) = (new(), named);
            _inStation.InitAlone(client, false);
            _inStation.SetPerson(person);
            person.ReleaseRef();
        }

        _inStation.Show(window!.Spoken, named, null);
        window.Spoken = null;
    }

    private void LetFaceGo()
    {
        _inStation?.Release();
        _inStation = null;
    }

    protected override void Closed()
    {
        base.Closed();
        LetFaceGo();
    }

    private void Act(int id)
    {
        if (Theirs is not { } window) return;
        var sort = new EnbLocalInterfaceSort(window);
        try { window.OnAction(id); }
        finally { sort.Close(); }
        Dirty();
    }

    private static int Bit(EnbGadget? gadget, int bit) => gadget?.IsEnabled() == true ? bit : 0;

    protected override bool HasChanged()
    {
        var window = Theirs;
        StepInStation(window);
        int answers = 0;
        for (int i = 0; window is not null && i < EnbTalkWindow.Answers; i++) answers |= Bit(window.GetAnswer(i), 1 << i);
        var state = new State(window, window?.Changes ?? 0, answers, Bit(window?.MoreDC, 1) | Bit(window?.TradeE4, 2) | Bit(window?.SkillE0, 4), Face?.Shown30);
        if (state == _state) return false;
        if ((state.Window, state.Changes) != (_state.Window, _state.Changes)) SomethingElse();
        _state = state;
        return true;
    }

    protected override void Read()
    {
        if (Theirs is not { } window) return;
        // The name the server gives with the words; without one that of the person who is shown; empty only when neither has one.
        Speaker = Encoding.Latin1.GetString(window.NameNow).Trim();
        if (Speaker.Length == 0 && Face?.Person2C is { } shown)
        {
            byte* name = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
            Speaker = Encoding.Latin1.GetString(name, EnbClientAvatarData.FullName(shown.AvatarData, name)).Trim();
        }

        Say(window.Said118, window.NextLineF4 - EnbTalkWindow.Pages, EnbTalkWindow.Pages);
        for (int i = 0; i < Math.Min(window.ResponseCount, EnbTalkWindow.Answers) && Bit(window.GetAnswer(i), 1) != 0; i++) Replies.Add(Encoding.Latin1.GetString(window.AnswerText(i)));
        // With nothing on the page the server has been told, and the talk waits for it.
        if (Bit(window.MoreDC, 1) != 0 && window.NextLineF4 - EnbTalkWindow.Pages < window.Said118.LineCount) Buttons.Add((EnbTalkWindow.MoreId, window.NextLineF4 < window.Said118.LineCount ? "More" : window.SaysDone ? "Done" : "Continue"));
        if (Bit(window.TradeE4, 1) != 0) Buttons.Add((EnbTalkWindow.TradeId, "Trade"));
        if (Bit(window.SkillE0, 1) != 0) Buttons.Add((EnbTalkWindow.SkillId, "Skill"));
    }

    protected override void Click(int part, int index, bool right)
    {
        if (Theirs is not { } window) return;
        switch (part)
        {
            case Reply when Bit(window.GetAnswer(index), 1) != 0: Act(index + 1); break;
            // The button of the skills is the eighth answer, when there is one (0064D400).
            case Press when index != EnbTalkWindow.SkillId || window.ResponseCount >= EnbTalkWindow.SkillId: Act(index); break;
        }
    }
}

/// <summary>Who asks what can be done for a ship that is out of order, over <see cref="EnbAvatarDialog"/>.</summary>
internal sealed unsafe class EnbOwnRescue(EnbOwnDesk desk, EnbOwnTalks all, Func<EnbAvatarDialog?> find) : EnbOwnDialogue(desk, all)
{
    private (EnbAvatarDialog? Dialog, int Changes, EnbRenderObjClass? Face) _state;

    private EnbAvatarDialog? Theirs => find() is { Open7C: true } dialog ? dialog : null;

    protected override bool Stands => Theirs is not null;
    public override bool Replaces(nuint window) => Theirs?.Key == window;
    protected override EnbAvatarPip? Face => Theirs?.PictureD4 is { Shown30: not null, IsAlone: true } picture ? picture : null;
    protected override void Exit() => Theirs?.OnAction(EnbAvatarDialog.ExitId);

    protected override bool HasChanged()
    {
        var dialog = Theirs;
        var state = (dialog, dialog?.Changes ?? 0, Face?.Shown30);
        if (state == _state) return false;
        if ((state.dialog, state.Item2) != (_state.Dialog, _state.Changes)) SomethingElse();
        _state = state;
        return true;
    }

    protected override void Read()
    {
        if (Theirs is not { } dialog) return;
        Speaker = dialog.NameNow;
        Say(dialog.SaidE8, 0, dialog.SaidE8.LineCount);
        // One without words keeps its place and is not offered.
        if (dialog.GetAnswer() < 0) for (int i = 0; i < EnbAvatarDialog.Answers; i++) Replies.Add(Encoding.Latin1.GetString(dialog.AnswerText(i)));
    }

    protected override void Click(int part, int index, bool right)
    {
        if (part == Reply && Theirs is { } dialog && dialog.GetAnswer() < 0) dialog.OnAction(EnbAvatarDialog.FirstAnswerId + index);
        Dirty();
    }
}
